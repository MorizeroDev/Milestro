#include "Milestro/skia/FontRegistry.h"
#include "Milestro/log/log.h"
#include "Milestro/common/milestro_platform.h"
#include "Milestro/util/milestro_env.h"
#include <cassert>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <exception>
#include <filesystem>
#include <memory>
#include <string>

#if MILESTRO_PLATFORM_MAC || MILESTRO_PLATFORM_IOS
#include "include/ports/SkFontMgr_mac_ct.h"
#elif MILESTRO_PLATFORM_WINDOWS
#include "include/ports/SkTypeface_win.h"
#elif defined(__ANDROID__)
#include "include/ports/SkFontMgr_android.h"
#include "include/ports/SkFontScanner_FreeType.h"
#elif defined(__linux__)
#include "include/ports/SkFontMgr_directory.h"
#include "include/ports/SkFontScanner_FreeType.h"
#if defined(MILESTRO_USE_FONTCONFIG)
#include "include/ports/SkFontMgr_fontconfig.h"
#endif
#endif

namespace fs = std::filesystem;

namespace milestro::skia {

namespace {

#if defined(__linux__) && !defined(__ANDROID__)
// Standard system and per-user font directories, used when Fontconfig is unavailable or empty.
std::vector<std::string> LinuxFontDirectories() {
    std::vector<std::string> directories = {"/usr/share/fonts", "/usr/local/share/fonts"};
    if (const char *dataHome = std::getenv("XDG_DATA_HOME"); dataHome != nullptr && dataHome[0] != '\0') {
        directories.push_back(std::string(dataHome) + "/fonts");
    } else if (const char *home = std::getenv("HOME"); home != nullptr && home[0] != '\0') {
        directories.push_back(std::string(home) + "/.local/share/fonts");
    }
    if (const char *home = std::getenv("HOME"); home != nullptr && home[0] != '\0') {
        directories.push_back(std::string(home) + "/.fonts");
    }
    return directories;
}

sk_sp<SkFontMgr> MakeLinuxSystemFontMgr() {
#if defined(MILESTRO_USE_FONTCONFIG)
    try {
        auto fontconfigMgr = SkFontMgr_New_FontConfig(nullptr, SkFontScanner_Make_FreeType());
        if (fontconfigMgr && fontconfigMgr->countFamilies() > 0) {
            return fontconfigMgr;
        }
        MILESTROLOG_WARN("Fontconfig FontMgr has no families; scanning font directories instead");
    } catch (const std::exception &error) {
        MILESTROLOG_WARN("Fontconfig FontMgr initialization failed: {}", error.what());
    }
#endif
    std::error_code ec;
    for (const auto &directory: LinuxFontDirectories()) {
        if (!fs::is_directory(directory, ec)) {
            continue;
        }
        auto directoryMgr = SkFontMgr_New_Custom_Directory(directory.c_str());
        if (directoryMgr && directoryMgr->countFamilies() > 0) {
            MILESTROLOG_INFO("Linux system fonts loaded from directory scan: {}", directory);
            return directoryMgr;
        }
    }
    return nullptr;
}
#endif

sk_sp<SkFontMgr> MakePlatformSystemFontMgr() {
#if MILESTRO_PLATFORM_MAC || MILESTRO_PLATFORM_IOS
    return SkFontMgr_New_CoreText(nullptr);
#elif MILESTRO_PLATFORM_WINDOWS
    return SkFontMgr_New_DirectWrite();
#elif defined(__ANDROID__)
    // Registered asset fonts remain usable if the device font configuration fails.
    try {
        return SkFontMgr_New_Android(nullptr, SkFontScanner_Make_FreeType());
    } catch (const std::exception& error) {
        MILESTROLOG_WARN("Android system FontMgr initialization failed: {}", error.what());
        return nullptr;
    }
#elif defined(__linux__)
    return MakeLinuxSystemFontMgr();
#else
    return nullptr;
#endif
}

} // namespace

static std::unique_ptr<FontRegistry> FontRegistryInstance = nullptr;

Result<void, std::string> InitialFontRegistry() {
    auto registeredFontMgr = sk_make_sp<MilestroRegisteredFontMgr>();
    if (registeredFontMgr == nullptr) {
        return Err(std::string("fail to create MilestroRegisteredFontMgr"));
    }

    auto systemFontMgr = MakePlatformSystemFontMgr();
    if (systemFontMgr) {
        MILESTROLOG_INFO("Milestro system FontMgr ready, families: {}", systemFontMgr->countFamilies());
    } else {
        MILESTROLOG_WARN("Milestro system FontMgr unavailable on this platform/build; registered asset fonts remain available.");
    }

    FontRegistryInstance = std::make_unique<FontRegistry>(
        std::move(registeredFontMgr),
        std::move(systemFontMgr)
    );
    return Ok();
}

FontRegistry *GetFontRegistry() {
    if (FontRegistryInstance == nullptr) {
        auto result = InitialFontRegistry();
        if (result.isErr()) {
            MILESTROLOG_CRITICAL("{}", result.unwrapErr());
        }
    }

    assert(FontRegistryInstance != nullptr && "FontRegistryInstance is null");
    return FontRegistryInstance.get();
}

MilestroRegisteredFontMgr::RegisterResult FontRegistry::RegisterFontFromFile(const char *path) {
#if MILESTRO_PLATFORM_IOS
    fs::path homeDir(milestro::util::env::getenv("HOME"));
    fs::path filename((std::string(path)));
    fs::path filePath = homeDir / filename;
#elif MILESTRO_PLATFORM_WINDOWS
    std::string filePathString(path);
#else
    fs::path filePath((std::string(path)));
#endif

#if !MILESTRO_PLATFORM_WINDOWS
    auto filePathString = filePath.string();
#endif
    MILESTROLOG_DEBUG("try to register font from file, path: {}", filePathString);

    auto stream = SkStream::MakeFromFile(filePathString.c_str());
    if (!stream) {
        MILESTROLOG_DEBUG("failed to open: {}", filePathString);
        return MilestroRegisteredFontMgr::RegisterResult::Failed;
    }
    return registeredFontMgr->registerFont(std::move(stream), SkString(filePathString.c_str()));
}

MilestroRegisteredFontMgr::RegisterResult FontRegistry::RegisterFontFromMemory(const uint8_t *data,
                                                                               size_t size,
                                                                               const char *alias) {
    if (data == nullptr || size == 0) {
        return MilestroRegisteredFontMgr::RegisterResult::Failed;
    }

    std::string key;
    if (alias != nullptr && alias[0] != '\0') {
        key = std::string("memory:") + alias;
    } else {
        uint64_t hash = 14695981039346656037ull; // FNV-1a
        for (size_t i = 0; i < size; ++i) {
            hash = (hash ^ data[i]) * 1099511628211ull;
        }
        char buffer[48];
        std::snprintf(buffer, sizeof(buffer), "memory:%016llx:%zu", static_cast<unsigned long long>(hash), size);
        key = buffer;
    }

    auto skData = SkData::MakeWithCopy(data, size);
    return registeredFontMgr->registerFont(SkMemoryStream::Make(skData), SkString(key.c_str()), skData);
}
} // namespace milestro::skia
