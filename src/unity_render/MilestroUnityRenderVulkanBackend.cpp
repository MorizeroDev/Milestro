#include "unity_render/MilestroUnityRenderVulkanBackend.h"

#include "game/milestro_game_retcode.h"
#include "unity_render/MilestroUnityGraphicsBackend.h"
#include "unity_render/MilestroUnityRenderTextureHandleKind.h"
#include "unity_render/MilestroUnityRenderVulkanAdapter.h"

#include <IUnityGraphicsVulkan.h>

#include <algorithm>
#include <cstddef>
#include <cstdint>
#include <limits>
#include <memory>
#include <mutex>
#include <new>
#include <vector>

#include "unity_render/MilestroUnityRenderLog.h"

namespace milestro::unity_render::vulkan {

namespace {

constexpr std::size_t kMaximumRegisteredTargets = 256;

IUnityGraphicsVulkan* gVulkan = nullptr;
UnityVulkanInstance gInstance{};
// Leaf lock protecting only gTargets and gNextTargetGeneration.
// Lock ordering: gRenderSystemMutex -> gSubmissionQueueMutex -> gTargetsMutex.
std::mutex gTargetsMutex;
std::vector<std::unique_ptr<VulkanTarget>> gTargets;
enum class DirectBatchPhase : uint8_t {
    Preparing,
    Prepared,
};
struct DirectPreparedBatch {
    uint64_t token = 0;
    DirectBatchPhase phase = DirectBatchPhase::Preparing;
    std::vector<PreparedVulkanSubmission> submissions;
};
std::vector<DirectPreparedBatch> gPreparedDirectBatches;
std::size_t gPreparedDirectSubmissionCount = 0;
uint64_t gNextTargetGeneration = 0;

bool ConfigureEvent(int eventId, UnityVulkanGraphicsQueueAccess queueAccess, uint32_t flags) {
    if (gVulkan == nullptr || gVulkan->ConfigureEvent == nullptr || eventId < 0) {
        return false;
    }

    UnityVulkanPluginEventConfig config{};
    config.renderPassPrecondition = kUnityVulkanRenderPass_EnsureOutside;
    config.graphicsQueueAccess = queueAccess;
    config.flags = flags;
    gVulkan->ConfigureEvent(eventId, &config);
    return true;
}

VulkanTarget* FindTargetLocked(void* handle) {
    const auto found = std::find_if(gTargets.begin(), gTargets.end(), [handle](const auto& target) {
        return target.get() == handle;
    });
    return found == gTargets.end() ? nullptr : found->get();
}

bool HasRegisteredTargets() {
    std::lock_guard targetsLock(gTargetsMutex);
    return !gTargets.empty();
}

auto FindDirectBatch(uint64_t token) {
    return std::find_if(gPreparedDirectBatches.begin(),
                        gPreparedDirectBatches.end(),
                        [token](const DirectPreparedBatch& batch) {
                            return batch.token == token;
                        });
}

VulkanTarget* ValidatedTarget(const MilestroUnityRenderSubmission& submission);

void CompleteDirectBatch(std::vector<DirectPreparedBatch>::iterator batch,
                         VulkanSubmissionCompletion complete,
                         bool submit) {
    for (PreparedVulkanSubmission& prepared: batch->submissions) {
        MilestroUnityRenderSubmissionStatus status = MilestroUnityRenderSubmissionStatus::Failed;
        if (submit && prepared.target != nullptr && prepared.submission != nullptr &&
            ValidatedTarget(*prepared.submission) == prepared.target) {
            status = DirectBackend().Submit(prepared);
        }
        if (complete != nullptr) {
            complete(prepared.submission, status);
        }
    }
    gPreparedDirectSubmissionCount -= batch->submissions.size();
    gPreparedDirectBatches.erase(batch);
}

bool TryPixelBytes(int32_t width, int32_t height, std::size_t& bytes) {
    bytes = 0;
    if (width <= 0 || height <= 0) {
        return false;
    }
    const auto unsignedWidth = static_cast<std::size_t>(width);
    const auto unsignedHeight = static_cast<std::size_t>(height);
    if (unsignedWidth > std::numeric_limits<std::size_t>::max() / unsignedHeight) {
        return false;
    }
    const std::size_t pixels = unsignedWidth * unsignedHeight;
    if (pixels > std::numeric_limits<std::size_t>::max() / 4U) {
        return false;
    }
    bytes = pixels * 4U;
    return bytes != 0;
}

VulkanTarget* ValidatedTarget(const MilestroUnityRenderSubmission& submission) {
    const MilestroUnityRenderTargetPayload& payload = submission.target;
    if (payload.graphicsBackend != static_cast<int32_t>(MilestroUnityGraphicsBackend::Vulkan) ||
        payload.handleKind != static_cast<int32_t>(MilestroUnityRenderTextureHandleKind::NativeTexture) ||
        payload.nativeTextureHandle == nullptr || payload.vulkanTarget == nullptr ||
        payload.vulkanTargetGeneration == 0 || payload.width <= 0 || payload.height <= 0 || payload.msaaSamples != 1) {
        return nullptr;
    }

    VulkanBackendKind kind = VulkanBackendKind::Direct;
    if (!VulkanBackendKindFromRaw(payload.vulkanBackend, kind)) {
        return nullptr;
    }

    std::lock_guard targetsLock(gTargetsMutex);
    VulkanTarget* target = FindTargetLocked(payload.vulkanTarget);
    if (target == nullptr || target->generation != payload.vulkanTargetGeneration ||
        target->deviceEpoch != payload.deviceEpoch || target->nativeTexture != payload.nativeTextureHandle ||
        target->width != payload.width || target->height != payload.height || !target->backend.Matches(kind)) {
        return nullptr;
    }
    return target;
}

void DestroyAllTargetsImmediately() {
    std::vector<std::unique_ptr<VulkanTarget>> targetsToDestroy;
    {
        std::lock_guard targetsLock(gTargetsMutex);
        targetsToDestroy.swap(gTargets);
    }

    for (auto& target: targetsToDestroy) {
        VulkanBackendKind kind = VulkanBackendKind::Direct;
        if (target->backend.Matches(VulkanBackendKind::StagingCopy)) {
            kind = VulkanBackendKind::StagingCopy;
        }
        BackendForKind(kind).DestroyTargetImmediately(std::move(target->state));
    }
}

VulkanSubmissionResult PrepareWithBackend(MilestroUnityRenderSubmission* submission, VulkanBackendKind expectedKind) {
    if (submission == nullptr) {
        return {};
    }
    VulkanTarget* target = ValidatedTarget(*submission);
    if (target == nullptr || !target->backend.Matches(expectedKind)) {
        MILESTROLOG_ERROR("Milestro Vulkan rejected a stale, mismatched, or invalid target registration.");
        return {submission, MilestroUnityRenderSubmissionStatus::Failed};
    }

    PreparedVulkanSubmission prepared;
    VulkanPrepareResult result = BackendForKind(expectedKind).Prepare(*target, *submission, prepared);
    return {submission, result.status};
}

} // namespace

void OnGraphicsDeviceEvent(UnityGfxDeviceEventType eventType,
                           IUnityInterfaces* unityInterfaces,
                           UnityGfxRenderer renderer,
                           int stagingEventId,
                           int directPrepareEventId,
                           int directSubmitEventId) {
    const bool shutdown = eventType == kUnityGfxDeviceEventShutdown || eventType == kUnityGfxDeviceEventBeforeReset;
    const bool initialize = eventType == kUnityGfxDeviceEventInitialize || eventType == kUnityGfxDeviceEventAfterReset;
    if (!shutdown && !initialize) {
        return;
    }

    if (shutdown || renderer != kUnityGfxRendererVulkan) {
        DestroyAllTargetsImmediately();
        DirectBackend().Shutdown();
        StagingCopyBackend().Shutdown();
        gPreparedDirectBatches.clear();
        gPreparedDirectSubmissionCount = 0;
        gVulkan = nullptr;
        gInstance = {};
        return;
    }

    if (gVulkan != nullptr || HasRegisteredTargets() || !gPreparedDirectBatches.empty()) {
        DestroyAllTargetsImmediately();
        DirectBackend().Shutdown();
        StagingCopyBackend().Shutdown();
        gPreparedDirectBatches.clear();
        gPreparedDirectSubmissionCount = 0;
        gVulkan = nullptr;
        gInstance = {};
    }

    gVulkan = unityInterfaces != nullptr ? unityInterfaces->Get<IUnityGraphicsVulkan>() : nullptr;
    if (gVulkan == nullptr || gVulkan->Instance == nullptr) {
        MILESTROLOG_ERROR("Unity Vulkan graphics interface is unavailable.");
        return;
    }

    gInstance = gVulkan->Instance();
    if (gInstance.instance == VK_NULL_HANDLE || gInstance.physicalDevice == VK_NULL_HANDLE ||
        gInstance.device == VK_NULL_HANDLE || gInstance.graphicsQueue == VK_NULL_HANDLE ||
        gInstance.getInstanceProcAddr == nullptr) {
        MILESTROLOG_ERROR("Unity Vulkan instance is incomplete.");
        gVulkan = nullptr;
        gInstance = {};
        return;
    }

    try {
        {
            std::lock_guard targetsLock(gTargetsMutex);
            gTargets.reserve(kMaximumRegisteredTargets);
        }
        gPreparedDirectBatches.reserve(kMaximumRegisteredTargets);
    } catch (const std::bad_alloc&) {
        MILESTROLOG_ERROR("Milestro Vulkan target registry allocation failed.");
        gVulkan = nullptr;
        gInstance = {};
        return;
    }

    const uint32_t prepareFlags = kUnityVulkanEventConfigFlag_EnsurePreviousFrameSubmission |
                                  kUnityVulkanEventConfigFlag_ModifiesCommandBuffersState;
    const uint32_t submitFlags = kUnityVulkanEventConfigFlag_EnsurePreviousFrameSubmission |
                                 kUnityVulkanEventConfigFlag_FlushCommandBuffers |
                                 kUnityVulkanEventConfigFlag_SyncWorkerThreads;
    if (!ConfigureEvent(stagingEventId, kUnityVulkanGraphicsQueueAccess_DontCare, prepareFlags) ||
        !ConfigureEvent(directPrepareEventId, kUnityVulkanGraphicsQueueAccess_DontCare, prepareFlags) ||
        !ConfigureEvent(directSubmitEventId, kUnityVulkanGraphicsQueueAccess_Allow, submitFlags)) {
        MILESTROLOG_ERROR("Milestro Vulkan event configuration failed.");
        gVulkan = nullptr;
        gInstance = {};
        return;
    }

    DirectBackend().Initialize(gVulkan, gInstance);
    StagingCopyBackend().Initialize(gVulkan, gInstance);
}

int64_t CreateTarget(void* nativeTexture,
                     int32_t width,
                     int32_t height,
                     int32_t backend,
                     uint64_t deviceEpoch,
                     void*& target,
                     uint64_t& generation) {
    target = nullptr;
    generation = 0;
    VulkanBackendKind kind = VulkanBackendKind::Direct;
    std::size_t pixelBytes = 0;
    if (gVulkan == nullptr || nativeTexture == nullptr || deviceEpoch == 0 ||
        !VulkanBackendKindFromRaw(backend, kind) || !TryPixelBytes(width, height, pixelBytes)) {
        return MILESTRO_API_RET_FAILED;
    }

    const std::size_t pendingRetirements =
            DirectBackend().PendingRetirementCount() + StagingCopyBackend().PendingRetirementCount();
    uint64_t nextGeneration = 0;
    {
        std::lock_guard targetsLock(gTargetsMutex);
        if (gTargets.size() + pendingRetirements >= kMaximumRegisteredTargets ||
            gNextTargetGeneration == std::numeric_limits<uint64_t>::max()) {
            return MILESTRO_API_RET_FAILED;
        }
        nextGeneration = gNextTargetGeneration + 1;
    }

    std::unique_ptr<VulkanTarget> registered;
    try {
        registered = std::make_unique<VulkanTarget>();
        if (!registered->backend.Bind(kind)) {
            return MILESTRO_API_RET_FAILED;
        }
        registered->nativeTexture = nativeTexture;
        registered->width = width;
        registered->height = height;
        registered->deviceEpoch = deviceEpoch;
        registered->generation = nextGeneration;
        registered->state = BackendForKind(kind).CreateTarget(registered->generation, pixelBytes);
        if (registered->state == nullptr) {
            return MILESTRO_API_RET_FAILED;
        }
    } catch (const std::bad_alloc&) {
        return MILESTRO_API_RET_FAILED;
    }

    VulkanTarget* created = nullptr;
    try {
        std::lock_guard targetsLock(gTargetsMutex);
        gTargets.push_back(std::move(registered));
        created = gTargets.back().get();
        gNextTargetGeneration = created->generation;
    } catch (const std::bad_alloc&) {
        if (registered != nullptr) {
            BackendForKind(kind).DestroyTargetImmediately(std::move(registered->state));
        }
        return MILESTRO_API_RET_FAILED;
    }

    target = created;
    generation = created->generation;
    return MILESTRO_API_RET_OK;
}

int64_t DestroyTarget(void*& target, uint64_t generation, uint64_t deviceEpoch, int32_t& retirementPending) {
    retirementPending = 0;
    if (target == nullptr) {
        return MILESTRO_API_RET_OK;
    }

    VulkanTarget* candidate = nullptr;
    VulkanBackendKind kind = VulkanBackendKind::Direct;
    {
        std::lock_guard targetsLock(gTargetsMutex);
        candidate = FindTargetLocked(target);
        if (candidate == nullptr || candidate->generation != generation || candidate->deviceEpoch != deviceEpoch) {
            target = nullptr;
            return MILESTRO_API_RET_OK;
        }
        kind = candidate->backend.Matches(VulkanBackendKind::StagingCopy) ? VulkanBackendKind::StagingCopy
                                                                          : VulkanBackendKind::Direct;
    }

    if (!BackendForKind(kind).RetireTarget(candidate->state)) {
        return MILESTRO_API_RET_FAILED;
    }

    {
        std::lock_guard targetsLock(gTargetsMutex);
        const auto found = std::find_if(gTargets.begin(), gTargets.end(), [candidate](const auto& item) {
            return item.get() == candidate;
        });
        if (found != gTargets.end()) {
            gTargets.erase(found);
        }
    }

    target = nullptr;
    retirementPending = HasPendingRetirements() ? 1 : 0;
    return MILESTRO_API_RET_OK;
}

bool IsSubmissionTargetValid(const MilestroUnityRenderSubmission& submission) {
    return ValidatedTarget(submission) != nullptr;
}

VulkanSubmissionResult RenderStaging(MilestroUnityRenderSubmission* submission) {
    return PrepareWithBackend(submission, VulkanBackendKind::StagingCopy);
}

bool BeginDirectBatch(uint64_t batchToken) {
    if (batchToken == 0 || gPreparedDirectBatches.size() >= kMaximumRegisteredTargets ||
        FindDirectBatch(batchToken) != gPreparedDirectBatches.end()) {
        return false;
    }
    try {
        DirectPreparedBatch batch;
        batch.token = batchToken;
        gPreparedDirectBatches.push_back(std::move(batch));
        return true;
    } catch (const std::bad_alloc&) {
        return false;
    }
}

VulkanSubmissionResult PrepareDirect(uint64_t batchToken, MilestroUnityRenderSubmission* submission) {
    if (submission == nullptr) {
        return {};
    }
    const auto batch = FindDirectBatch(batchToken);
    if (batch == gPreparedDirectBatches.end() || batch->phase != DirectBatchPhase::Preparing ||
        gPreparedDirectSubmissionCount >= kMaximumRegisteredTargets) {
        return {submission, MilestroUnityRenderSubmissionStatus::Failed};
    }

    VulkanTarget* target = ValidatedTarget(*submission);
    if (target == nullptr || !target->backend.Matches(VulkanBackendKind::Direct)) {
        return {submission, MilestroUnityRenderSubmissionStatus::Failed};
    }
    PreparedVulkanSubmission prepared;
    VulkanPrepareResult result = DirectBackend().Prepare(*target, *submission, prepared);
    if (!result.requiresSubmit) {
        return {submission, result.status};
    }
    try {
        batch->submissions.push_back(prepared);
        ++gPreparedDirectSubmissionCount;
    } catch (const std::bad_alloc&) {
        return {submission, MilestroUnityRenderSubmissionStatus::Failed};
    }
    return {nullptr, MilestroUnityRenderSubmissionStatus::Pending};
}

bool FinishDirectBatchPrepare(uint64_t batchToken) {
    const auto batch = FindDirectBatch(batchToken);
    if (batch == gPreparedDirectBatches.end() || batch->phase != DirectBatchPhase::Preparing) {
        return false;
    }
    batch->phase = DirectBatchPhase::Prepared;
    return true;
}

bool SubmitDirectPrepared(uint64_t batchToken, VulkanSubmissionCompletion complete) {
    const auto batch = FindDirectBatch(batchToken);
    if (batch == gPreparedDirectBatches.end() || batch->phase != DirectBatchPhase::Prepared) {
        return false;
    }
    CompleteDirectBatch(batch, complete, true);
    return true;
}

bool FailDirectPrepared(uint64_t batchToken, VulkanSubmissionCompletion complete) {
    const auto batch = FindDirectBatch(batchToken);
    if (batch == gPreparedDirectBatches.end()) {
        return false;
    }
    CompleteDirectBatch(batch, complete, false);
    return true;
}

void FailDirectPrepared(VulkanSubmissionCompletion complete) {
    while (!gPreparedDirectBatches.empty()) {
        CompleteDirectBatch(gPreparedDirectBatches.begin(), complete, false);
    }
}

void FailDirectPreparedForTarget(void* target,
                                 uint64_t generation,
                                 uint64_t deviceEpoch,
                                 VulkanSubmissionCompletion complete) {
    VulkanTarget* registered = nullptr;
    {
        std::lock_guard targetsLock(gTargetsMutex);
        registered = FindTargetLocked(target);
        if (registered == nullptr || registered->generation != generation || registered->deviceEpoch != deviceEpoch) {
            return;
        }
    }
    auto batch = gPreparedDirectBatches.begin();
    while (batch != gPreparedDirectBatches.end()) {
        auto prepared = batch->submissions.begin();
        while (prepared != batch->submissions.end()) {
            if (prepared->target != registered) {
                ++prepared;
                continue;
            }
            if (complete != nullptr) {
                complete(prepared->submission, MilestroUnityRenderSubmissionStatus::Failed);
            }
            prepared = batch->submissions.erase(prepared);
            --gPreparedDirectSubmissionCount;
        }
        if (batch->submissions.empty()) {
            batch = gPreparedDirectBatches.erase(batch);
        } else {
            ++batch;
        }
    }
}

bool HasDirectBatch(uint64_t batchToken) {
    return FindDirectBatch(batchToken) != gPreparedDirectBatches.end();
}

std::size_t PendingDirectBatchCount() {
    return gPreparedDirectBatches.size();
}

bool TryGetCurrentFrame(uint64_t& currentFrame) {
    currentFrame = 0;
    if (gVulkan == nullptr || gVulkan->CommandRecordingState == nullptr) {
        return false;
    }
    UnityVulkanRecordingState recording{};
    if (!gVulkan->CommandRecordingState(&recording, kUnityVulkanGraphicsQueueAccess_DontCare)) {
        return false;
    }
    currentFrame = recording.currentFrameNumber;
    return true;
}

bool CollectRetiredTargets() {
    if (gVulkan == nullptr || gVulkan->CommandRecordingState == nullptr) {
        return HasPendingRetirements();
    }
    UnityVulkanRecordingState recording{};
    if (!gVulkan->CommandRecordingState(&recording, kUnityVulkanGraphicsQueueAccess_DontCare)) {
        return HasPendingRetirements();
    }
    DirectBackend().CollectRetired(recording.safeFrameNumber, false);
    StagingCopyBackend().CollectRetired(recording.safeFrameNumber, false);
    return HasPendingRetirements();
}

bool HasPendingRetirements() {
    return DirectBackend().HasPendingRetirements() || StagingCopyBackend().HasPendingRetirements();
}

} // namespace milestro::unity_render::vulkan
