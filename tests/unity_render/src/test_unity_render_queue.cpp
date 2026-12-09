#include "game/milestro_game_retcode.h"
#include "unity_render/MilestroUnityGraphicsBackend.h"
#include "unity_render/MilestroUnityRenderDiagnostics.h"
#include "unity_render/MilestroUnityRenderDispatcher.h"
#include "unity_render/MilestroUnityRenderSubmission.h"
#include "unity_render/MilestroUnityRenderTextureHandleKind.h"
#include <Milestro/game/milestro_game_interface.h>
#include <Milestro/skia/PictureDrawSnapshot.h>

#include <IUnityGraphics.h>
#if defined(_WIN32)
#ifndef WIN32_LEAN_AND_MEAN
#define WIN32_LEAN_AND_MEAN
#endif
#ifndef NOMINMAX
#define NOMINMAX
#endif
#include <d3d11.h>
#include <IUnityGraphicsD3D11.h>
#include <wrl/client.h>
#endif

#include <gtest/gtest.h>

#include <chrono>
#include <cstdint>
#include <future>
#include <memory>
#include <thread>
#include <vector>

extern "C" {
UNITY_INTERFACE_EXPORT void UNITY_INTERFACE_API UnityPluginLoad(IUnityInterfaces* unityInterfacesPtr);
UNITY_INTERFACE_EXPORT void UNITY_INTERFACE_API UnityPluginUnload();
}

namespace {

using milestro::unity_render::MilestroUnityRenderDiagnosticsSnapshot;

constexpr std::size_t kQueueCapacity = 256;

MilestroUnityRenderDiagnosticsSnapshot ReadProductionSnapshot() {
    MilestroUnityRenderDiagnosticsSnapshot snapshot;
    EXPECT_EQ(MilestroUnityRenderGetDiagnosticsSnapshot(snapshot.abiVersion,
                                                        snapshot.structSize,
                                                        snapshot.acceptedSubmissionCount,
                                                        snapshot.rejectedSubmissionCount,
                                                        snapshot.hasLastAcceptedSubmission,
                                                        snapshot.lastAcceptedGraphicsBackend,
                                                        snapshot.lastAcceptedRasterWidth,
                                                        snapshot.lastAcceptedRasterHeight,
                                                        snapshot.lastAcceptedEffectiveScale,
                                                        snapshot.lastAcceptedDeviceEpoch,
                                                        snapshot.currentDeviceEpoch),
              MILESTRO_API_RET_OK);
    return snapshot;
}

MilestroUnityRenderSubmission MakeValidSubmission(int32_t graphicsBackend, uint64_t deviceEpoch) {
    MilestroUnityRenderSubmission submission;
    submission.abiVersion = kMilestroUnityRenderPayloadAbiVersion;
    submission.structSize = kMilestroUnityRenderSubmissionSize;
    submission.target.abiVersion = kMilestroUnityRenderPayloadAbiVersion;
    submission.target.structSize = kMilestroUnityRenderTargetPayloadSize;
    submission.target.graphicsBackend = graphicsBackend;
    submission.target.handleKind = static_cast<int32_t>(MilestroUnityRenderTextureHandleKind::NativeTexture);
    submission.target.width = 16;
    submission.target.height = 16;
    submission.target.effectiveScale = 1.0f;
    submission.target.deviceEpoch = deviceEpoch;
    return submission;
}

MilestroUnityRenderSubmission& KeepAliveSubmission(int32_t graphicsBackend, uint64_t deviceEpoch) {
    static std::vector<std::unique_ptr<MilestroUnityRenderSubmission>> submissions;
    auto submission = std::make_unique<MilestroUnityRenderSubmission>(MakeValidSubmission(graphicsBackend, deviceEpoch));
    submissions.push_back(std::move(submission));
    return *submissions.back();
}

IUnityGraphics gTestGraphics{};
IUnityGraphicsDeviceEventCallback gTestDeviceEventCallback = nullptr;
UnityGfxRenderer gTestRenderer = kUnityGfxRendererD3D11;

#if defined(_WIN32)
IUnityGraphicsD3D11 gTestD3D11{};
ID3D11Device* gTestD3D11Device = nullptr;
ID3D11Resource* (UNITY_INTERFACE_API* gTextureFromRenderBufferHook)(UnityRenderBuffer buffer) = nullptr;

ID3D11Device* UNITY_INTERFACE_API FakeD3D11GetDevice() {
    return gTestD3D11Device;
}

ID3D11Resource* UNITY_INTERFACE_API FakeD3D11TextureFromRenderBuffer(UnityRenderBuffer buffer) {
    if (gTextureFromRenderBufferHook != nullptr) {
        return gTextureFromRenderBufferHook(buffer);
    }
    return nullptr;
}
#endif

void (*gGetRendererHook)() = nullptr;

UnityGfxRenderer UNITY_INTERFACE_API FakeGetRenderer() {
    if (gGetRendererHook != nullptr) {
        gGetRendererHook();
    }
    return gTestRenderer;
}

void UNITY_INTERFACE_API FakeRegisterDeviceEventCallback(IUnityGraphicsDeviceEventCallback callback) {
    gTestDeviceEventCallback = callback;
}

void UNITY_INTERFACE_API FakeUnregisterDeviceEventCallback(IUnityGraphicsDeviceEventCallback callback) {
    if (gTestDeviceEventCallback == callback) {
        gTestDeviceEventCallback = nullptr;
    }
}

int UNITY_INTERFACE_API FakeReserveEventIdRange(int count) {
    return count == 7 ? 200 : -1;
}

IUnityInterface* UNITY_INTERFACE_API FakeGetInterface(UnityInterfaceGUID guid) {
    if (guid == GetUnityInterfaceGUID<IUnityGraphics>()) {
        return &gTestGraphics;
    }
#if defined(_WIN32)
    if (guid == GetUnityInterfaceGUID<IUnityGraphicsD3D11>() && gTestD3D11Device != nullptr) {
        return &gTestD3D11;
    }
#endif
    return nullptr;
}

class ScopedUnityPluginSession {
public:
    explicit ScopedUnityPluginSession(UnityGfxRenderer renderer = kUnityGfxRendererD3D11,
                                      void* d3d11Device = nullptr) {
        gTestRenderer = renderer;
        gTestDeviceEventCallback = nullptr;
        gGetRendererHook = nullptr;
        gTestGraphics = {};
        gTestGraphics.GetRenderer = &FakeGetRenderer;
        gTestGraphics.RegisterDeviceEventCallback = &FakeRegisterDeviceEventCallback;
        gTestGraphics.UnregisterDeviceEventCallback = &FakeUnregisterDeviceEventCallback;
        gTestGraphics.ReserveEventIDRange = &FakeReserveEventIdRange;
#if defined(_WIN32)
        gTestD3D11Device = static_cast<ID3D11Device*>(d3d11Device);
        gTextureFromRenderBufferHook = nullptr;
        gTestD3D11 = {};
        gTestD3D11.GetDevice = &FakeD3D11GetDevice;
        gTestD3D11.TextureFromRenderBuffer = &FakeD3D11TextureFromRenderBuffer;
#else
        (void) d3d11Device;
#endif
        interfaces_.GetInterface = &FakeGetInterface;
        UnityPluginLoad(&interfaces_);
    }

    ~ScopedUnityPluginSession() {
        gGetRendererHook = nullptr;
        UnityPluginUnload();
#if defined(_WIN32)
        gTestD3D11Device = nullptr;
        gTextureFromRenderBufferHook = nullptr;
#endif
    }

private:
    IUnityInterfaces interfaces_{};
};

TEST(UnityRenderQueue, FullRouteDefersOnlyTheRejectedSubmission) {
    ScopedUnityPluginSession session;
    const auto before = ReadProductionSnapshot();
    const int32_t fullRoute = static_cast<int32_t>(MilestroUnityGraphicsBackend::OpenGL);
    for (std::size_t index = 0; index < kQueueCapacity; ++index) {
        auto& submission = KeepAliveSubmission(fullRoute, before.currentDeviceEpoch);
        ASSERT_EQ(MilestroUnityRenderEnqueueSubmission(fullRoute, &submission), MILESTRO_API_RET_OK);
    }

    auto& rejected = KeepAliveSubmission(fullRoute, before.currentDeviceEpoch);
    const int64_t status = MilestroUnityRenderEnqueueSubmission(fullRoute, &rejected);
    const auto raw = static_cast<uint64_t>(status);

    ASSERT_LT(status, 0);
    EXPECT_EQ((raw >> MILESTRO_API_STATUS_MAGIC_SHIFT) & MILESTRO_API_STATUS_MAGIC_MASK,
              MILESTRO_API_STATUS_MAGIC);
    EXPECT_EQ((raw >> MILESTRO_API_STATUS_SEVERITY_SHIFT) & MILESTRO_API_STATUS_SEVERITY_MASK,
              MILESTRO_API_STATUS_SEVERITY_FAILURE);
    EXPECT_EQ((raw >> MILESTRO_API_STATUS_FLAGS_SHIFT) & MILESTRO_API_STATUS_FLAGS_MASK,
              MILESTRO_API_STATUS_FLAG_DEFERRED | MILESTRO_API_STATUS_FLAG_RETRYABLE);
    EXPECT_EQ((raw >> MILESTRO_API_STATUS_OPERATION_SHIFT) & MILESTRO_API_STATUS_OPERATION_MASK,
              MILESTRO_API_STATUS_OPERATION_ENQUEUE);
    EXPECT_EQ(raw & MILESTRO_API_STATUS_DETAIL_MASK, MILESTRO_API_STATUS_DETAIL_QUEUE_FULL);
    EXPECT_EQ(rejected.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Pending));

    const int32_t independentRoute = static_cast<int32_t>(MilestroUnityGraphicsBackend::Direct3D11);
    auto& independent = KeepAliveSubmission(independentRoute, before.currentDeviceEpoch);
    EXPECT_EQ(MilestroUnityRenderEnqueueSubmission(independentRoute, &independent), MILESTRO_API_RET_OK);

    const auto after = ReadProductionSnapshot();
    EXPECT_EQ(after.acceptedSubmissionCount, before.acceptedSubmissionCount + kQueueCapacity + 1U);
    EXPECT_EQ(after.rejectedSubmissionCount, before.rejectedSubmissionCount + 1U);
}

TEST(UnityRenderQueue, PartialRegionMetalSubmissionsArePreservedUntilAFullClear) {
    ScopedUnityPluginSession session(kUnityGfxRendererMetal);
    uint64_t epoch = 0;
    ASSERT_EQ(MilestroUnityRenderGetDeviceEpoch(epoch), MILESTRO_API_RET_OK);

    const int32_t metalBackend = static_cast<int32_t>(MilestroUnityGraphicsBackend::Metal);
    auto makeMetalSubmission = [&](uintptr_t renderBufferHandle, int32_t clearBeforeDraw) {
        MilestroUnityRenderSubmission submission = MakeValidSubmission(metalBackend, epoch);
        submission.target.handleKind = static_cast<int32_t>(MilestroUnityRenderTextureHandleKind::RenderBuffer);
        submission.target.colorRenderBufferHandle = reinterpret_cast<void*>(renderBufferHandle);
        submission.target.clearBeforeDraw = clearBeforeDraw;
        return submission;
    };

    auto regionA = makeMetalSubmission(0x6101, 0);
    auto regionB = makeMetalSubmission(0x6101, 0);
    auto otherTarget = makeMetalSubmission(0x6102, 0);
    auto fullClear = makeMetalSubmission(0x6101, 1);
    auto regionAfterClear = makeMetalSubmission(0x6101, 0);

    ASSERT_EQ(MilestroUnityRenderEnqueueSubmission(metalBackend, &regionA), MILESTRO_API_RET_OK);
    ASSERT_EQ(MilestroUnityRenderEnqueueSubmission(metalBackend, &regionB), MILESTRO_API_RET_OK);
    ASSERT_EQ(MilestroUnityRenderEnqueueSubmission(metalBackend, &otherTarget), MILESTRO_API_RET_OK);

    // Partial-region atlas draws (clearBeforeDraw == 0) on the same Metal page must NOT drop each other!
    EXPECT_EQ(regionA.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Pending));
    EXPECT_EQ(regionB.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Pending));
    EXPECT_EQ(otherTarget.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Pending));

    // Only a full-clear submission (clearBeforeDraw != 0) can supersede earlier queued draws on that target.
    ASSERT_EQ(MilestroUnityRenderEnqueueSubmission(metalBackend, &fullClear), MILESTRO_API_RET_OK);
    EXPECT_EQ(regionA.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Failed));
    EXPECT_EQ(regionB.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Failed));
    EXPECT_EQ(otherTarget.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Pending));
    EXPECT_EQ(fullClear.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Pending));

    // A partial-region draw queued after the full clear must preserve both the clear and the partial draw.
    ASSERT_EQ(MilestroUnityRenderEnqueueSubmission(metalBackend, &regionAfterClear), MILESTRO_API_RET_OK);
    EXPECT_EQ(fullClear.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Pending));
    EXPECT_EQ(regionAfterClear.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Pending));
}

TEST(UnityRenderQueue, RefcountedDrainSurvivesManagedAbandonBeforeRenderEventAndBalancesAllPaths) {
    ScopedUnityPluginSession session(kUnityGfxRendererD3D11);
    ASSERT_NE(gTestDeviceEventCallback, nullptr);
    EXPECT_EQ(milestro::unity_render::GetAllocatedDrainCountForTesting(), 0);

    const int32_t d3d11Backend = static_cast<int32_t>(MilestroUnityGraphicsBackend::Direct3D11);
    int32_t eventId = -1;
    ASSERT_EQ(MilestroUnityRenderGetRenderTextureEventId(d3d11Backend, eventId), MILESTRO_API_RET_OK);
    auto renderEvent = reinterpret_cast<UnityRenderingEventAndData>(MilestroUnityRenderGetRenderEventAndDataFunc());
    ASSERT_NE(renderEvent, nullptr);

    // 1. Unissued cancel path (e.g. Graphics.ExecuteCommandBuffer throws before submission):
    void* cancelledDrain = nullptr;
    ASSERT_EQ(MilestroUnityRenderCreateDrain(d3d11Backend, 0, 0, cancelledDrain), MILESTRO_API_RET_OK);
    ASSERT_NE(cancelledDrain, nullptr);
    EXPECT_EQ(milestro::unity_render::GetAllocatedDrainCountForTesting(), 1);
    EXPECT_EQ(MilestroUnityRenderCancelUnissuedDrain(cancelledDrain), MILESTRO_API_RET_OK);
    EXPECT_EQ(cancelledDrain, nullptr);
    EXPECT_EQ(milestro::unity_render::GetAllocatedDrainCountForTesting(), 0);

    // 2. Normal completion path + duplicate callback guard:
    void* normalDrain = nullptr;
    ASSERT_EQ(MilestroUnityRenderCreateDrain(d3d11Backend, 0, 0, normalDrain), MILESTRO_API_RET_OK);
    ASSERT_NE(normalDrain, nullptr);
    int32_t popped = -1;
    int32_t completed = -1;
    ASSERT_EQ(MilestroUnityRenderGetDrainState(normalDrain, popped, completed), MILESTRO_API_RET_OK);
    EXPECT_EQ(popped, 0);
    EXPECT_EQ(completed, 0);

    renderEvent(eventId, normalDrain);
    EXPECT_EQ(milestro::unity_render::GetAllocatedDrainCountForTesting(), 1);
    ASSERT_EQ(MilestroUnityRenderGetDrainState(normalDrain, popped, completed), MILESTRO_API_RET_OK);
    EXPECT_EQ(popped, 1);
    EXPECT_EQ(completed, 1);

    // Duplicate callback while managed still holds its reference must NOT drop managed's reference!
    renderEvent(eventId, normalDrain);
    EXPECT_EQ(milestro::unity_render::GetAllocatedDrainCountForTesting(), 1);

    EXPECT_EQ(MilestroUnityRenderReleaseDrain(normalDrain), MILESTRO_API_RET_OK);
    EXPECT_EQ(normalDrain, nullptr);
    EXPECT_EQ(milestro::unity_render::GetAllocatedDrainCountForTesting(), 0);

    // 3. Managed DeviceEpoch abandonment BEFORE render thread executes OnRenderEvent (D09 UAF scenario):
    void* abandonedDrain = nullptr;
    ASSERT_EQ(MilestroUnityRenderCreateDrain(d3d11Backend, 0, 0, abandonedDrain), MILESTRO_API_RET_OK);
    void* renderThreadCopy = abandonedDrain;

    // Managed side abandons its tracking reference during DeviceEpoch reset before Gfx command buffer runs:
    EXPECT_EQ(MilestroUnityRenderReleaseDrain(abandonedDrain), MILESTRO_API_RET_OK);
    EXPECT_EQ(abandonedDrain, nullptr);
    // Native consumer reference keeps the drain alive!
    EXPECT_EQ(milestro::unity_render::GetAllocatedDrainCountForTesting(), 1);

    gTestDeviceEventCallback(kUnityGfxDeviceEventBeforeReset);
    gTestDeviceEventCallback(kUnityGfxDeviceEventAfterReset);

    // Late render-thread callback executes safely without UAF and drops the final consumer reference:
    renderEvent(eventId, renderThreadCopy);
    EXPECT_EQ(milestro::unity_render::GetAllocatedDrainCountForTesting(), 0);
}

TEST(UnityRenderQueue, DeviceEpochResetFlushesPictureResourcesAndRejectsOldEpochSubmissions) {
    ScopedUnityPluginSession session(kUnityGfxRendererD3D11);
    ASSERT_NE(gTestDeviceEventCallback, nullptr);
    const int64_t baselinePictures = milestro::skia::PictureDrawSnapshot::liveInstanceCount();

    uint64_t oldEpoch = 0;
    ASSERT_EQ(MilestroUnityRenderGetDeviceEpoch(oldEpoch), MILESTRO_API_RET_OK);
    const int32_t d3d11Backend = static_cast<int32_t>(MilestroUnityGraphicsBackend::Direct3D11);

    milestro::skia::PictureDrawSnapshot* picture = nullptr;
    ASSERT_EQ(MilestroUnityRenderRecordDrawCommands(picture, nullptr, 0), MILESTRO_API_RET_OK);
    ASSERT_NE(picture, nullptr);
    EXPECT_EQ(milestro::skia::PictureDrawSnapshot::liveInstanceCount(), baselinePictures + 1);

    MilestroUnityDrawCommand pictureCmd{};
    pictureCmd.kind = static_cast<int32_t>(MilestroUnityDrawCommandKind::Picture);
    pictureCmd.resource = picture;
    pictureCmd.resourceOwnership = static_cast<int32_t>(MilestroUnityDrawResourceOwnership::Picture);

    MilestroUnityRenderSubmission queued = MakeValidSubmission(d3d11Backend, oldEpoch);
    queued.commands = &pictureCmd;
    queued.commandCount = 1;
    ASSERT_EQ(MilestroUnityRenderEnqueueSubmission(d3d11Backend, &queued), MILESTRO_API_RET_OK);

    gTestDeviceEventCallback(kUnityGfxDeviceEventBeforeReset);
    EXPECT_EQ(queued.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Failed));
    EXPECT_EQ(milestro::skia::PictureDrawSnapshot::liveInstanceCount(), baselinePictures);

    uint64_t newEpoch = 0;
    ASSERT_EQ(MilestroUnityRenderGetDeviceEpoch(newEpoch), MILESTRO_API_RET_OK);
    EXPECT_GT(newEpoch, oldEpoch);

    MilestroUnityRenderSubmission staleEpochSubmission = MakeValidSubmission(d3d11Backend, oldEpoch);
    EXPECT_EQ(MilestroUnityRenderEnqueueSubmission(d3d11Backend, &staleEpochSubmission), MILESTRO_API_RET_FAILED);
}

TEST(UnityRenderQueue, TwoPhaseDeviceEpochTransitionBlocksSubmissionsAndHoldsNextEpochUntilComplete) {
    ScopedUnityPluginSession session(kUnityGfxRendererD3D11);
    ASSERT_NE(gTestDeviceEventCallback, nullptr);

    uint64_t initialEpoch = 0;
    ASSERT_EQ(MilestroUnityRenderGetDeviceEpoch(initialEpoch), MILESTRO_API_RET_OK);
    const int32_t d3d11Backend = static_cast<int32_t>(MilestroUnityGraphicsBackend::Direct3D11);

    // Queue an epoch-N submission before transition starts:
    MilestroUnityRenderSubmission queuedBeforeTransition = MakeValidSubmission(d3d11Backend, initialEpoch);
    ASSERT_EQ(MilestroUnityRenderEnqueueSubmission(d3d11Backend, &queuedBeforeTransition), MILESTRO_API_RET_OK);
    ASSERT_EQ(queuedBeforeTransition.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Pending));

    static std::promise<void>* gEnteredTransitionPromise = nullptr;
    static std::shared_future<void> gAllowTransitionFinishFuture;
    std::promise<void> enteredTransition;
    std::promise<void> allowTransitionFinish;
    auto enteredTransitionFuture = enteredTransition.get_future();
    gEnteredTransitionPromise = &enteredTransition;
    gAllowTransitionFinishFuture = allowTransitionFinish.get_future().share();

    gGetRendererHook = []() {
        if (gEnteredTransitionPromise != nullptr) {
            auto* promise = gEnteredTransitionPromise;
            gEnteredTransitionPromise = nullptr;
            promise->set_value();
            gAllowTransitionFinishFuture.wait();
        }
    };

    std::thread deviceEventThread([&]() {
        gTestDeviceEventCallback(kUnityGfxDeviceEventInitialize);
    });

    ASSERT_EQ(enteredTransitionFuture.wait_for(std::chrono::seconds(5)), std::future_status::ready);

    // OnGraphicsDeviceEvent is now paused mid-flight (after Phase 1 queue flush, before backends & Phase 2 finish):
    // 1. Queued old-epoch submission has already been flushed and failed:
    EXPECT_EQ(queuedBeforeTransition.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Failed));

    // 2. Next epoch (initialEpoch + 1) MUST NOT be published yet while backends are mid-transition:
    uint64_t midTransitionEpoch = 0;
    ASSERT_EQ(MilestroUnityRenderGetDeviceEpoch(midTransitionEpoch), MILESTRO_API_RET_OK);
    EXPECT_EQ(midTransitionEpoch, initialEpoch);

    // 3. Neither epoch N nor epoch N + 1 submissions may enter gSubmissionQueues during the transition window:
    MilestroUnityRenderSubmission oldEpochDuringTransition = MakeValidSubmission(d3d11Backend, initialEpoch);
    EXPECT_EQ(MilestroUnityRenderEnqueueSubmission(d3d11Backend, &oldEpochDuringTransition), MILESTRO_API_RET_FAILED);

    MilestroUnityRenderSubmission prematureNewEpochDuringTransition =
            MakeValidSubmission(d3d11Backend, initialEpoch + 1);
    EXPECT_EQ(MilestroUnityRenderEnqueueSubmission(d3d11Backend, &prematureNewEpochDuringTransition),
              MILESTRO_API_RET_FAILED);

    // Let OnGraphicsDeviceEvent finish backend callbacks and Phase 2 epoch publication:
    allowTransitionFinish.set_value();
    deviceEventThread.join();
    gGetRendererHook = nullptr;

    // 4. Now epoch N + 1 is published and accepts submissions, while epoch N remains rejected:
    uint64_t postTransitionEpoch = 0;
    ASSERT_EQ(MilestroUnityRenderGetDeviceEpoch(postTransitionEpoch), MILESTRO_API_RET_OK);
    EXPECT_EQ(postTransitionEpoch, initialEpoch + 1);

    EXPECT_EQ(MilestroUnityRenderEnqueueSubmission(d3d11Backend, &oldEpochDuringTransition), MILESTRO_API_RET_FAILED);

    MilestroUnityRenderSubmission postTransitionSubmission = MakeValidSubmission(d3d11Backend, postTransitionEpoch);
    EXPECT_EQ(MilestroUnityRenderEnqueueSubmission(d3d11Backend, &postTransitionSubmission), MILESTRO_API_RET_OK);
    EXPECT_EQ(postTransitionSubmission.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Pending));
}

#if defined(_WIN32)
TEST(UnityRenderQueue, EnqueueDoesNotBlockMidRenderAndQueuePoppedSignalsReplacementDrain) {
    Microsoft::WRL::ComPtr<ID3D11Device> warpDevice;
    Microsoft::WRL::ComPtr<ID3D11DeviceContext> warpContext;
    const HRESULT hr = D3D11CreateDevice(nullptr,
                                         D3D_DRIVER_TYPE_WARP,
                                         nullptr,
                                         D3D11_CREATE_DEVICE_BGRA_SUPPORT,
                                         nullptr,
                                         0,
                                         D3D11_SDK_VERSION,
                                         warpDevice.GetAddressOf(),
                                         nullptr,
                                         warpContext.GetAddressOf());
    if (FAILED(hr) || warpDevice == nullptr) {
        GTEST_SKIP() << "WARP D3D11 device is unavailable: " << static_cast<unsigned int>(hr);
    }

    ScopedUnityPluginSession session(kUnityGfxRendererD3D11, warpDevice.Get());
    uint64_t epoch = 0;
    ASSERT_EQ(MilestroUnityRenderGetDeviceEpoch(epoch), MILESTRO_API_RET_OK);

    const int32_t d3d11Backend = static_cast<int32_t>(MilestroUnityGraphicsBackend::Direct3D11);
    int32_t d3d11EventId = -1;
    ASSERT_EQ(MilestroUnityRenderGetRenderTextureEventId(d3d11Backend, d3d11EventId), MILESTRO_API_RET_OK);
    auto renderEvent = reinterpret_cast<UnityRenderingEventAndData>(MilestroUnityRenderGetRenderEventAndDataFunc());
    ASSERT_NE(renderEvent, nullptr);

    static std::promise<void>* gEnteredRenderPromise = nullptr;
    static std::shared_future<void> gAllowFinishFuture;
    std::promise<void> enteredRender;
    std::promise<void> allowFinish;
    auto enteredFuture = enteredRender.get_future();
    gEnteredRenderPromise = &enteredRender;
    gAllowFinishFuture = allowFinish.get_future().share();

    gTextureFromRenderBufferHook = [](UnityRenderBuffer buffer) -> ID3D11Resource* {
        if (buffer == reinterpret_cast<UnityRenderBuffer>(static_cast<uintptr_t>(0x7001)) &&
            gEnteredRenderPromise != nullptr) {
            auto* promise = gEnteredRenderPromise;
            gEnteredRenderPromise = nullptr;
            promise->set_value();
            gAllowFinishFuture.wait();
        }
        return nullptr;
    };

    MilestroUnityRenderSubmission firstSubmission = MakeValidSubmission(d3d11Backend, epoch);
    firstSubmission.target.handleKind = static_cast<int32_t>(MilestroUnityRenderTextureHandleKind::RenderBuffer);
    firstSubmission.target.colorRenderBufferHandle = reinterpret_cast<void*>(static_cast<uintptr_t>(0x7001));
    ASSERT_EQ(MilestroUnityRenderEnqueueSubmission(d3d11Backend, &firstSubmission), MILESTRO_API_RET_OK);

    void* firstDrain = nullptr;
    ASSERT_EQ(MilestroUnityRenderCreateDrain(d3d11Backend, 0, 0, firstDrain), MILESTRO_API_RET_OK);

    std::thread renderThread([&]() {
        renderEvent(d3d11EventId, firstDrain);
    });

    ASSERT_EQ(enteredFuture.wait_for(std::chrono::seconds(5)), std::future_status::ready);

    // Render thread is now paused inside DrainRenderQueue holding gRenderSystemMutex!
    // 1. firstDrain MUST report queuePopped == 1 while completed == 0 so ScheduleRenderDrain knows to issue a new drain:
    int32_t queuePopped = 0;
    int32_t completed = -1;
    ASSERT_EQ(MilestroUnityRenderGetDrainState(firstDrain, queuePopped, completed), MILESTRO_API_RET_OK);
    EXPECT_EQ(queuePopped, 1);
    EXPECT_EQ(completed, 0);

    // 2. Main-thread EnqueueSubmission MUST NOT block behind gRenderSystemMutex!
    MilestroUnityRenderSubmission secondSubmission = MakeValidSubmission(d3d11Backend, epoch);
    secondSubmission.target.handleKind = static_cast<int32_t>(MilestroUnityRenderTextureHandleKind::RenderBuffer);
    secondSubmission.target.colorRenderBufferHandle = reinterpret_cast<void*>(static_cast<uintptr_t>(0x7002));
    auto enqueueFuture = std::async(std::launch::async, [&]() {
        return MilestroUnityRenderEnqueueSubmission(d3d11Backend, &secondSubmission);
    });
    ASSERT_EQ(enqueueFuture.wait_for(std::chrono::seconds(2)), std::future_status::ready);
    EXPECT_EQ(enqueueFuture.get(), MILESTRO_API_RET_OK);
    EXPECT_EQ(secondSubmission.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Pending));

    // 3. Schedule replacement secondDrain while firstDrain is retiring:
    void* secondDrain = nullptr;
    ASSERT_EQ(MilestroUnityRenderCreateDrain(d3d11Backend, 0, 0, secondDrain), MILESTRO_API_RET_OK);
    EXPECT_EQ(milestro::unity_render::GetAllocatedDrainCountForTesting(), 2);

    // Unblock firstDrain on render thread:
    allowFinish.set_value();
    renderThread.join();

    ASSERT_EQ(MilestroUnityRenderGetDrainState(firstDrain, queuePopped, completed), MILESTRO_API_RET_OK);
    EXPECT_EQ(completed, 1);
    EXPECT_NE(firstSubmission.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Pending));
    // secondSubmission remained queued for secondDrain (was NOT lost or dropped):
    EXPECT_EQ(secondSubmission.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Pending));

    // Execute secondDrain and verify secondSubmission completes cleanly:
    renderEvent(d3d11EventId, secondDrain);
    EXPECT_NE(secondSubmission.completed, static_cast<int32_t>(MilestroUnityRenderSubmissionStatus::Pending));

    EXPECT_EQ(MilestroUnityRenderReleaseDrain(firstDrain), MILESTRO_API_RET_OK);
    EXPECT_EQ(MilestroUnityRenderReleaseDrain(secondDrain), MILESTRO_API_RET_OK);
    EXPECT_EQ(milestro::unity_render::GetAllocatedDrainCountForTesting(), 0);
}
#endif

} // namespace
