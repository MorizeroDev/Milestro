// Windows release smoke host. It loads the installed libMilestro.dll the way Unity
// does (no import library), registers fake Unity interfaces, and checks that
//   1. the DLL loads without pulling in vulkan-1.dll (no Vulkan loader required),
//   2. the Vulkan backend was compiled in, by asking for its render event ids.
// Usage: windows_vulkan_smoke.exe <path to libMilestro.dll>
#include <windows.h>
#include <psapi.h>

#include <cstdint>
#include <cstdio>
#include <cwchar>
#include <vector>

#include <IUnityGraphics.h>
#include <IUnityInterface.h>
#include <IUnityLog.h>

#include "unity_render/MilestroUnityVulkanBackendKind.h"

namespace {

constexpr int kEventBase = 200;

IUnityGraphics gGraphics{};
IUnityLog gLog{};
int gReservedCount = 0;

UnityGfxRenderer UNITY_INTERFACE_API FakeGetRenderer() {
    return kUnityGfxRendererNull;
}

void UNITY_INTERFACE_API FakeRegisterDeviceEventCallback(IUnityGraphicsDeviceEventCallback) {}

void UNITY_INTERFACE_API FakeUnregisterDeviceEventCallback(IUnityGraphicsDeviceEventCallback) {}

int UNITY_INTERFACE_API FakeReserveEventIdRange(int count) {
    gReservedCount = count;
    return kEventBase;
}

void UNITY_INTERFACE_API FakeLog(UnityLogType type, const char* message, const char*, const int) {
    std::fprintf(stderr, "[plugin %d] %s\n", static_cast<int>(type), message);
}

IUnityInterface* UNITY_INTERFACE_API FakeGetInterface(UnityInterfaceGUID guid) {
    if (guid == GetUnityInterfaceGUID<IUnityGraphics>()) {
        return &gGraphics;
    }
    if (guid == GetUnityInterfaceGUID<IUnityLog>()) {
        return &gLog;
    }
    return nullptr;
}

bool ProcessHasModule(const wchar_t* name) {
    std::vector<HMODULE> modules(1024);
    DWORD needed = 0;
    if (!EnumProcessModules(GetCurrentProcess(), modules.data(),
                            static_cast<DWORD>(modules.size() * sizeof(HMODULE)), &needed)) {
        std::fprintf(stderr, "EnumProcessModules failed: %lu\n", GetLastError());
        return true;
    }
    const size_t count = needed / sizeof(HMODULE);
    for (size_t i = 0; i < count && i < modules.size(); ++i) {
        wchar_t path[MAX_PATH];
        if (GetModuleFileNameW(modules[i], path, MAX_PATH) == 0) {
            continue;
        }
        const wchar_t* file = std::wcsrchr(path, L'\\');
        file = file != nullptr ? file + 1 : path;
        if (_wcsicmp(file, name) == 0) {
            return true;
        }
    }
    return false;
}

int Fail(const char* message) {
    std::fprintf(stderr, "FAIL: %s\n", message);
    return 1;
}

using PluginLoad = void(UNITY_INTERFACE_API*)(IUnityInterfaces*);
using PluginUnload = void(UNITY_INTERFACE_API*)();
using GetVulkanEventIds = int64_t(__cdecl*)(int32_t, int32_t&, int32_t&);

} // namespace

int wmain(int argc, wchar_t** argv) {
    if (argc != 2) {
        return Fail("usage: windows_vulkan_smoke.exe <libMilestro.dll>");
    }
    if (ProcessHasModule(L"vulkan-1.dll")) {
        return Fail("vulkan-1.dll is already loaded before the plugin; the smoke host is not isolated");
    }

    // LOAD_WITH_ALTERED_SEARCH_PATH is only defined for absolute paths.
    wchar_t pluginPath[MAX_PATH];
    const DWORD pathLength = GetFullPathNameW(argv[1], MAX_PATH, pluginPath, nullptr);
    if (pathLength == 0 || pathLength >= MAX_PATH) {
        return Fail("could not resolve the plugin path");
    }
    HMODULE plugin = LoadLibraryExW(pluginPath, nullptr, LOAD_WITH_ALTERED_SEARCH_PATH);
    if (plugin == nullptr) {
        std::fprintf(stderr, "LoadLibrary failed: %lu\n", GetLastError());
        return Fail("libMilestro.dll did not load");
    }
    if (ProcessHasModule(L"vulkan-1.dll")) {
        return Fail("loading libMilestro.dll pulled in vulkan-1.dll (hard dependency)");
    }

    auto load = reinterpret_cast<PluginLoad>(GetProcAddress(plugin, "UnityPluginLoad"));
    auto unload = reinterpret_cast<PluginUnload>(GetProcAddress(plugin, "UnityPluginUnload"));
    auto eventIds = reinterpret_cast<GetVulkanEventIds>(
            GetProcAddress(plugin, "MilestroUnityRenderGetVulkanRenderEventIds"));
    if (load == nullptr || unload == nullptr || eventIds == nullptr) {
        return Fail("required plugin exports are missing");
    }

    gGraphics.GetRenderer = &FakeGetRenderer;
    gGraphics.RegisterDeviceEventCallback = &FakeRegisterDeviceEventCallback;
    gGraphics.UnregisterDeviceEventCallback = &FakeUnregisterDeviceEventCallback;
    gGraphics.ReserveEventIDRange = &FakeReserveEventIdRange;
    gLog.Log = &FakeLog;
    IUnityInterfaces interfaces{};
    interfaces.GetInterface = &FakeGetInterface;
    load(&interfaces);
    if (gReservedCount <= 0) {
        return Fail("the plugin did not reserve a render event id range");
    }

    namespace vulkan = milestro::unity_render::vulkan;
    int32_t first = 0;
    int32_t second = 0;
    if (eventIds(static_cast<int32_t>(vulkan::VulkanBackendKind::Direct), first, second) != 0 ||
        first != kEventBase + 4 || second != kEventBase + 5) {
        std::fprintf(stderr, "Direct ids: first=%d second=%d\n", first, second);
        return Fail("Vulkan Direct event ids are wrong; the Vulkan backend is not compiled in");
    }
    if (eventIds(static_cast<int32_t>(vulkan::VulkanBackendKind::StagingCopy), first, second) != 0 ||
        first != kEventBase + 3 || second != -1) {
        std::fprintf(stderr, "StagingCopy ids: first=%d second=%d\n", first, second);
        return Fail("Vulkan StagingCopy event ids are wrong");
    }
    if (ProcessHasModule(L"vulkan-1.dll")) {
        return Fail("vulkan-1.dll was loaded while the plugin initialised");
    }

    unload();
    std::puts("OK: libMilestro.dll loads without vulkan-1.dll and exposes the Vulkan backend");
    return 0;
}
