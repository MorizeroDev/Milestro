#include "unity_render/MilestroUnityRenderDispatcher.h"

#include "game/milestro_game_retcode.h"
#include "unity_render/MilestroUnityGraphicsBackend.h"
#include "unity_render/MilestroUnityRenderAtomic.h"
#include "unity_render/MilestroUnityRenderDiagnostics.h"
#include "unity_render/MilestroUnityRenderSubmission.h"
#include "unity_render/MilestroUnityRenderSubmissionDraw.h"
#include "unity_render/MilestroUnityVulkanBackendKind.h"

#include <IUnityGraphics.h>

#include <algorithm>
#include <array>
#include <atomic>
#include <cstring>
#include <limits>
#include <mutex>
#include <new>
#include <vector>

#include "unity_render/MilestroUnityRenderLog.h"

#if defined(__APPLE__)
#include "unity_render/MilestroUnityRenderMetalBackend.h"
#endif

#if defined(_WIN32)
#include "unity_render/MilestroUnityRenderD3D11Backend.h"
#include "unity_render/MilestroUnityRenderD3D12Backend.h"
#endif

#if defined(MILESTRO_ENABLE_UNITY_GL_RENDER)
#include "unity_render/MilestroUnityRenderGLBackend.h"
#endif

#if defined(MILESTRO_ENABLE_UNITY_VULKAN_RENDER)
#include "unity_render/MilestroUnityRenderVulkanBackend.h"
#include "unity_render/MilestroUnityRenderVulkanLifecycle.h"
#endif

namespace milestro::unity_render {

namespace {

constexpr int kMetalDrawEventOffset = 0;
constexpr int kD3D12DrawEventOffset = 1;
constexpr int kGLDrawEventOffset = 2;
constexpr int kVulkanStagingEventOffset = 3;
constexpr int kVulkanDirectPrepareEventOffset = 4;
constexpr int kVulkanDirectSubmitEventOffset = 5;
constexpr int kD3D11DrawEventOffset = 6;
constexpr int kReservedEventCount = 7;
constexpr int32_t kRenderDrainMagic = 0x4D524451; // MRDQ
constexpr int kSubmissionQueueCount = 6;
constexpr std::size_t kMaximumQueuedSubmissionsPerRoute = 256;

constexpr int32_t kDirectDrainPhaseCreated = 0;
constexpr int32_t kDirectDrainPhasePreparing = 1;
constexpr int32_t kDirectDrainPhasePrepared = 2;
constexpr int32_t kDirectDrainPhaseCompleted = 3;

IUnityInterfaces* gUnityInterfaces = nullptr;
IUnityGraphics* gUnityGraphics = nullptr;
UnityGfxRenderer gRenderer = kUnityGfxRendererNull;
int gEventBase = -1;
std::mutex gSubmissionQueueMutex;
bool gDeviceTransitionActive = false;
std::array<std::vector<MilestroUnityRenderSubmission*>, kSubmissionQueueCount> gSubmissionQueues;
std::mutex gRenderSystemMutex;
std::atomic<uint64_t> gDeviceEpoch{1};
std::atomic<int64_t> gAllocatedDrainCount{0};
MilestroUnityRenderDiagnostics gDiagnostics;

struct MilestroUnityRenderDrain {
    int32_t magic = kRenderDrainMagic;
    int32_t graphicsBackend = 0;
    int32_t vulkanBackend = 0;
    int32_t completed = 0;
    uint64_t batchToken = 0;
    int32_t phase = kDirectDrainPhaseCreated;
    int32_t queuePopped = 0;
    // Two initial references: 1 owned by managed tracking, 1 owned by the issued render-thread callback.
    std::atomic<int32_t> refCount{2};
    std::atomic<int32_t> managedReleased{0};
    std::atomic<int32_t> callbackConsumed{0};

    MilestroUnityRenderDrain() noexcept {
        gAllocatedDrainCount.fetch_add(1, std::memory_order_relaxed);
    }

    ~MilestroUnityRenderDrain() {
        gAllocatedDrainCount.fetch_sub(1, std::memory_order_relaxed);
    }
};

void ReleaseDrainRefs(MilestroUnityRenderDrain* drain, int32_t count) noexcept {
    if (drain == nullptr || count <= 0) {
        return;
    }

    if (drain->refCount.fetch_sub(count, std::memory_order_acq_rel) == count) {
        drain->magic = 0;
        delete drain;
    }
}

class CallbackDrainRefGuard {
public:
    explicit CallbackDrainRefGuard(MilestroUnityRenderDrain* drain) noexcept : drain_(drain) {}

    ~CallbackDrainRefGuard() {
        if (drain_ != nullptr) {
            ReleaseDrainRefs(drain_, 1);
        }
    }

    CallbackDrainRefGuard(const CallbackDrainRefGuard&) = delete;
    CallbackDrainRefGuard& operator=(const CallbackDrainRefGuard&) = delete;

    void transferOwnership() noexcept {
        drain_ = nullptr;
    }

private:
    MilestroUnityRenderDrain* drain_;
};

#if defined(MILESTRO_ENABLE_UNITY_VULKAN_RENDER)
// Managed lifetime polling issues the collector event while a direct drain is pending.
// Two render frames normally bound a missing submit; the sweep limit also bounds a stalled frame counter.
constexpr uint64_t kDirectDrainExpiryFrameDistance = 2;
constexpr uint32_t kDirectDrainMaximumSweepCount = 3;
constexpr std::size_t kMaximumDirectDrainRegistrations = 256;

struct DirectDrainRegistration {
    uint64_t batchToken = 0;
    uint64_t deviceEpoch = 0;
    uint64_t deadlineFrame = 0;
    uint32_t sweepCount = 0;
    bool hasFrameDeadline = false;
    MilestroUnityRenderDrain* drain = nullptr;
};

struct DirectSubmitTokenHistoryEntry {
    uint64_t batchToken = 0;
    uint64_t sequence = 0;
};

std::array<DirectDrainRegistration, kMaximumDirectDrainRegistrations> gDirectDrainRegistrations;
std::array<DirectSubmitTokenHistoryEntry, kMaximumDirectDrainRegistrations> gEarlyDirectSubmitTokens;
std::array<DirectSubmitTokenHistoryEntry, kMaximumDirectDrainRegistrations> gRetiredDirectSubmitTokens;
uint64_t gDirectSubmitTokenSequence = 0;
#endif

uint64_t CurrentDeviceEpoch() {
    return gDeviceEpoch.load(std::memory_order_acquire);
}

void AdvanceDeviceEpoch() {
    uint64_t current = CurrentDeviceEpoch();
    while (current != std::numeric_limits<uint64_t>::max()) {
        const uint64_t next = MilestroUnityRenderNextDeviceEpoch(current);
        if (gDeviceEpoch.compare_exchange_weak(current, next, std::memory_order_acq_rel, std::memory_order_acquire)) {
            return;
        }
    }
}

bool HasCurrentPayloadAbi(const MilestroUnityRenderSubmission* submission) {
    return MilestroUnityRenderSubmissionHasCurrentAbi(submission, CurrentDeviceEpoch());
}

void MarkSubmissionCompleted(MilestroUnityRenderSubmission* submission,
                             MilestroUnityRenderSubmissionStatus status = MilestroUnityRenderSubmissionStatus::Drawn) {
    if (submission == nullptr) {
        return;
    }

    ReleaseSubmissionOwnedResources(submission);
    AtomicStoreRelease(submission->completed, static_cast<int32_t>(status));
}

bool IsSameRenderTarget(const MilestroUnityRenderSubmission* lhs, const MilestroUnityRenderSubmission* rhs) {
    if (lhs == nullptr || rhs == nullptr) {
        return false;
    }

    const MilestroUnityRenderTargetPayload& left = lhs->target;
    const MilestroUnityRenderTargetPayload& right = rhs->target;
    if (left.graphicsBackend != right.graphicsBackend || left.handleKind != right.handleKind) {
        return false;
    }

    if (left.graphicsBackend == static_cast<int32_t>(MilestroUnityGraphicsBackend::Vulkan)) {
        return left.vulkanBackend == right.vulkanBackend && left.vulkanTarget != nullptr &&
               left.vulkanTarget == right.vulkanTarget && left.vulkanTargetGeneration == right.vulkanTargetGeneration;
    }

    if (left.colorRenderBufferHandle != nullptr || right.colorRenderBufferHandle != nullptr) {
        return left.colorRenderBufferHandle == right.colorRenderBufferHandle;
    }
    return left.nativeTextureHandle == right.nativeTextureHandle;
}

void DropSupersededQueuedSubmissionsLocked(int queueIndex,
                                           const MilestroUnityRenderSubmission* newer,
                                           std::vector<MilestroUnityRenderSubmission*>& superseded) {
    std::vector<MilestroUnityRenderSubmission*>& queue = gSubmissionQueues[queueIndex];
    auto write = queue.begin();
    for (auto read = queue.begin(); read != queue.end(); ++read) {
        MilestroUnityRenderSubmission* queued = *read;
        if (IsSameRenderTarget(queued, newer)) {
            superseded.push_back(queued);
            continue;
        }

        *write = queued;
        ++write;
    }
    queue.erase(write, queue.end());
}

void MarkDrainCompleted(MilestroUnityRenderDrain* drain, int32_t value = 1) {
    if (drain == nullptr) {
        return;
    }

    AtomicStoreRelease(drain->queuePopped, 1);
    AtomicStoreRelease(drain->completed, value);
}

#if defined(MILESTRO_ENABLE_UNITY_VULKAN_RENDER)
DirectDrainRegistration* FindDirectDrainRegistration(uint64_t batchToken) {
    const auto found = std::find_if(gDirectDrainRegistrations.begin(),
                                    gDirectDrainRegistrations.end(),
                                    [batchToken](const DirectDrainRegistration& registration) {
                                        return registration.batchToken == batchToken;
                                    });
    return found == gDirectDrainRegistrations.end() ? nullptr : &*found;
}

bool HasDirectSubmitToken(const std::array<DirectSubmitTokenHistoryEntry, kMaximumDirectDrainRegistrations>& history,
                          uint64_t batchToken) {
    return std::any_of(history.begin(), history.end(), [batchToken](const DirectSubmitTokenHistoryEntry& entry) {
        return entry.batchToken == batchToken;
    });
}

void ForgetDirectSubmitToken(std::array<DirectSubmitTokenHistoryEntry, kMaximumDirectDrainRegistrations>& history,
                             uint64_t batchToken) {
    for (DirectSubmitTokenHistoryEntry& entry: history) {
        if (entry.batchToken == batchToken) {
            entry = {};
        }
    }
}

void RememberDirectSubmitToken(std::array<DirectSubmitTokenHistoryEntry, kMaximumDirectDrainRegistrations>& history,
                               uint64_t batchToken) {
    if (batchToken == 0 || HasDirectSubmitToken(history, batchToken)) {
        return;
    }
    DirectSubmitTokenHistoryEntry* destination = nullptr;
    for (DirectSubmitTokenHistoryEntry& entry: history) {
        if (entry.batchToken == 0) {
            destination = &entry;
            break;
        }
        if (destination == nullptr || entry.sequence < destination->sequence) {
            destination = &entry;
        }
    }
    if (gDirectSubmitTokenSequence == std::numeric_limits<uint64_t>::max()) {
        gDirectSubmitTokenSequence = 0;
        for (DirectSubmitTokenHistoryEntry& entry: gEarlyDirectSubmitTokens) {
            entry.sequence = entry.batchToken == 0 ? 0 : ++gDirectSubmitTokenSequence;
        }
        for (DirectSubmitTokenHistoryEntry& entry: gRetiredDirectSubmitTokens) {
            entry.sequence = entry.batchToken == 0 ? 0 : ++gDirectSubmitTokenSequence;
        }
    }
    *destination = {batchToken, ++gDirectSubmitTokenSequence};
}

void RememberRetiredDirectSubmitToken(uint64_t batchToken) {
    ForgetDirectSubmitToken(gEarlyDirectSubmitTokens, batchToken);
    RememberDirectSubmitToken(gRetiredDirectSubmitTokens, batchToken);
}

bool ConsumeEarlyDirectSubmitToken(uint64_t batchToken) {
    if (!HasDirectSubmitToken(gEarlyDirectSubmitTokens, batchToken)) {
        return false;
    }
    ForgetDirectSubmitToken(gEarlyDirectSubmitTokens, batchToken);
    return true;
}

bool RegisterDirectDrain(MilestroUnityRenderDrain* drain) {
    if (drain == nullptr || drain->batchToken == 0 || FindDirectDrainRegistration(drain->batchToken) != nullptr) {
        return false;
    }
    const auto available = std::find_if(gDirectDrainRegistrations.begin(),
                                        gDirectDrainRegistrations.end(),
                                        [](const DirectDrainRegistration& registration) {
                                            return registration.batchToken == 0;
                                        });
    if (available == gDirectDrainRegistrations.end()) {
        return false;
    }

    uint64_t currentFrame = 0;
    available->batchToken = drain->batchToken;
    available->deviceEpoch = CurrentDeviceEpoch();
    available->drain = drain;
    available->hasFrameDeadline = vulkan::TryGetCurrentFrame(currentFrame);
    available->deadlineFrame = currentFrame + kDirectDrainExpiryFrameDistance;
    available->sweepCount = 0;
    return true;
}

void FinishRegisteredDirectDrain(DirectDrainRegistration& registration) {
    MilestroUnityRenderDrain* drain = registration.drain;
    RememberRetiredDirectSubmitToken(registration.batchToken);
    registration = {};
    if (drain != nullptr) {
        MarkDrainCompleted(drain);
        ReleaseDrainRefs(drain, 1);
    }
}

void CompleteDirectDrain(DirectDrainRegistration& registration, bool submit) {
    MilestroUnityRenderDrain* drain = registration.drain;
    const uint64_t batchToken = registration.batchToken;
    if (drain == nullptr) {
        FinishRegisteredDirectDrain(registration);
        return;
    }

    int32_t expected = kDirectDrainPhasePrepared;
    if (!AtomicCompareExchangeAcquireRelease(drain->phase, expected, kDirectDrainPhaseCompleted)) {
        vulkan::FailDirectPrepared(batchToken, MarkSubmissionCompleted);
        FinishRegisteredDirectDrain(registration);
        return;
    }

    if (submit) {
        if (!vulkan::SubmitDirectPrepared(batchToken, MarkSubmissionCompleted)) {
            vulkan::FailDirectPrepared(batchToken, MarkSubmissionCompleted);
        }
    } else {
        vulkan::FailDirectPrepared(batchToken, MarkSubmissionCompleted);
    }
    FinishRegisteredDirectDrain(registration);
}

bool SweepExpiredDirectDrains() {
    uint64_t currentFrame = 0;
    const bool hasCurrentFrame = vulkan::TryGetCurrentFrame(currentFrame);
    const uint64_t currentEpoch = CurrentDeviceEpoch();
    for (DirectDrainRegistration& registration: gDirectDrainRegistrations) {
        if (registration.batchToken == 0) {
            continue;
        }
        ++registration.sweepCount;
        const bool epochChanged = registration.deviceEpoch != currentEpoch;
        const bool deadlineReached = registration.hasFrameDeadline && hasCurrentFrame &&
                                     vulkan::SafeFrameHasReached(registration.deadlineFrame, currentFrame);
        const bool sweepLimitReached = registration.sweepCount >= kDirectDrainMaximumSweepCount;
        if (epochChanged || deadlineReached || sweepLimitReached) {
            CompleteDirectDrain(registration, false);
        }
    }

    return std::any_of(gDirectDrainRegistrations.begin(),
                       gDirectDrainRegistrations.end(),
                       [](const DirectDrainRegistration& registration) {
                           return registration.batchToken != 0;
                       });
}

void CancelAllDirectDrains() {
    for (DirectDrainRegistration& registration: gDirectDrainRegistrations) {
        if (registration.batchToken != 0) {
            CompleteDirectDrain(registration, false);
        }
    }
}

void CompleteOrphanedDirectDrains() {
    for (DirectDrainRegistration& registration: gDirectDrainRegistrations) {
        if (registration.batchToken != 0 && !vulkan::HasDirectBatch(registration.batchToken)) {
            MilestroUnityRenderDrain* drain = registration.drain;
            if (drain != nullptr) {
                int32_t expected = kDirectDrainPhasePrepared;
                AtomicCompareExchangeAcquireRelease(drain->phase, expected, kDirectDrainPhaseCompleted);
            }
            FinishRegisteredDirectDrain(registration);
        }
    }
}

void SubmitDirectTicket(uint64_t batchToken) {
    if (batchToken == 0) {
        return;
    }
    DirectDrainRegistration* registration = FindDirectDrainRegistration(batchToken);
    if (registration != nullptr) {
        CompleteDirectDrain(*registration, registration->deviceEpoch == CurrentDeviceEpoch());
        return;
    }
    if (HasDirectSubmitToken(gRetiredDirectSubmitTokens, batchToken)) {
        return;
    }
    if (HasDirectSubmitToken(gEarlyDirectSubmitTokens, batchToken)) {
        return;
    }
    // An unknown ticket may be early, or retired and evicted from the bounded history.
    // It owns no queued submissions: only a matching prepare may consume the early
    // marker and fail its batch. Never let a stale submit drain another batch's work.
    RememberDirectSubmitToken(gEarlyDirectSubmitTokens, batchToken);
}
#endif

bool IsRenderDrainPayload(void* data) {
    if (data == nullptr) {
        return false;
    }

    int32_t magic = 0;
    std::memcpy(&magic, data, sizeof(magic));
    return magic == kRenderDrainMagic;
}

int SubmissionQueueIndex(int32_t graphicsBackend, int32_t vulkanBackend = 0) {
    switch (static_cast<MilestroUnityGraphicsBackend>(graphicsBackend)) {
        case MilestroUnityGraphicsBackend::Metal:
            return 0;
        case MilestroUnityGraphicsBackend::Direct3D12:
            return 1;
        case MilestroUnityGraphicsBackend::OpenGL:
        case MilestroUnityGraphicsBackend::OpenGLES:
            return 2;
        case MilestroUnityGraphicsBackend::Vulkan:
            if (vulkanBackend == static_cast<int32_t>(vulkan::VulkanBackendKind::Direct)) {
                return 3;
            }
            if (vulkanBackend == static_cast<int32_t>(vulkan::VulkanBackendKind::StagingCopy)) {
                return 4;
            }
            return -1;
        case MilestroUnityGraphicsBackend::Direct3D11:
            return 5;
        default:
            return -1;
    }
}

std::vector<MilestroUnityRenderSubmission*> DrainQueuedSubmissions(MilestroUnityRenderDrain* drain) {
    std::lock_guard lock(gSubmissionQueueMutex);

    const int queueIndex = SubmissionQueueIndex(drain->graphicsBackend, drain->vulkanBackend);
    if (queueIndex < 0) {
        AtomicStoreRelease(drain->queuePopped, 1);
        MILESTROLOG_ERROR("Milestro Unity render drain received unknown backend {}.", drain->graphicsBackend);
        return {};
    }

    std::vector<MilestroUnityRenderSubmission*> drained;
    drained.swap(gSubmissionQueues[queueIndex]);
    AtomicStoreRelease(drain->queuePopped, 1);
    return drained;
}

#if defined(MILESTRO_ENABLE_UNITY_VULKAN_RENDER)
void CancelQueuedSubmissionsForVulkanTarget(void* target, uint64_t generation, uint64_t deviceEpoch) {
    if (target == nullptr) {
        return;
    }

    std::vector<MilestroUnityRenderSubmission*> cancelled;
    {
        std::lock_guard lock(gSubmissionQueueMutex);
        for (std::vector<MilestroUnityRenderSubmission*>& queue: gSubmissionQueues) {
            auto write = queue.begin();
            for (auto read = queue.begin(); read != queue.end(); ++read) {
                MilestroUnityRenderSubmission* submission = *read;
                const MilestroUnityRenderTargetPayload& payload = submission->target;
                if (payload.graphicsBackend == static_cast<int32_t>(MilestroUnityGraphicsBackend::Vulkan) &&
                    payload.vulkanTarget == target && payload.vulkanTargetGeneration == generation &&
                    payload.deviceEpoch == deviceEpoch) {
                    cancelled.push_back(submission);
                    continue;
                }
                *write = submission;
                ++write;
            }
            queue.erase(write, queue.end());
        }
    }

    for (MilestroUnityRenderSubmission* submission: cancelled) {
        MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
    }
}
#endif

void BeginDeviceEpochTransitionAndCompleteQueuedSubmissions() {
    std::array<std::vector<MilestroUnityRenderSubmission*>, kSubmissionQueueCount> drainedQueues;
    {
        std::lock_guard lock(gSubmissionQueueMutex);
        gDeviceTransitionActive = true;
        for (std::size_t i = 0; i < gSubmissionQueues.size(); ++i) {
            drainedQueues[i].swap(gSubmissionQueues[i]);
        }
    }

    for (std::vector<MilestroUnityRenderSubmission*>& submissions: drainedQueues) {
        for (MilestroUnityRenderSubmission* submission: submissions) {
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
        }
    }
#if defined(MILESTRO_ENABLE_UNITY_VULKAN_RENDER)
    CancelAllDirectDrains();
    vulkan::FailDirectPrepared(MarkSubmissionCompleted);
#endif
}

class ScopedDeviceEpochTransition {
public:
    explicit ScopedDeviceEpochTransition(bool active) : active_(active) {
        if (active_) {
            BeginDeviceEpochTransitionAndCompleteQueuedSubmissions();
        }
    }

    ~ScopedDeviceEpochTransition() {
        if (active_) {
            std::lock_guard lock(gSubmissionQueueMutex);
            AdvanceDeviceEpoch();
            gDeviceTransitionActive = false;
        }
    }

    ScopedDeviceEpochTransition(const ScopedDeviceEpochTransition&) = delete;
    ScopedDeviceEpochTransition& operator=(const ScopedDeviceEpochTransition&) = delete;

private:
    bool active_ = false;
};

int64_t EnqueueSubmission(int32_t graphicsBackend, MilestroUnityRenderSubmission* submission) {
    if (submission == nullptr) {
        gDiagnostics.RecordRejectedSubmission();
        MILESTROLOG_ERROR("Milestro Unity render enqueue received null submission.");
        return MILESTRO_API_RET_FAILED;
    }

    if (!HasCurrentPayloadAbi(submission)) {
        gDiagnostics.RecordRejectedSubmission();
        MILESTROLOG_ERROR("Milestro Unity render enqueue rejected an ABI, scale, or device-epoch mismatch.");
        return MILESTRO_API_RET_FAILED;
    }

    if (submission->target.graphicsBackend != graphicsBackend) {
        gDiagnostics.RecordRejectedSubmission();
        MILESTROLOG_ERROR("Milestro Unity render enqueue backend mismatch: requested={}, submission={}.",
                          graphicsBackend,
                          submission->target.graphicsBackend);
        return MILESTRO_API_RET_FAILED;
    }

#if defined(MILESTRO_ENABLE_UNITY_VULKAN_RENDER)
    if (static_cast<MilestroUnityGraphicsBackend>(graphicsBackend) == MilestroUnityGraphicsBackend::Vulkan &&
        !vulkan::IsSubmissionTargetValid(*submission)) {
        gDiagnostics.RecordRejectedSubmission();
        MILESTROLOG_ERROR("Milestro Unity render enqueue rejected an invalid Vulkan target registration.");
        return MILESTRO_API_RET_FAILED;
    }
#endif

    const int queueIndex = SubmissionQueueIndex(graphicsBackend, submission->target.vulkanBackend);
    if (queueIndex < 0) {
        gDiagnostics.RecordRejectedSubmission();
        MILESTROLOG_ERROR("Milestro Unity render enqueue received unknown backend {}.", graphicsBackend);
        return MILESTRO_API_RET_FAILED;
    }

    // Snapshot diagnostics fields before publishing submission to the render thread.
    const MilestroUnityRenderTargetPayload targetSnapshot = submission->target;

    std::vector<MilestroUnityRenderSubmission*> supersededSubmissions;
    try {
        supersededSubmissions.reserve(kMaximumQueuedSubmissionsPerRoute);
    } catch (const std::bad_alloc&) {
        gDiagnostics.RecordRejectedSubmission();
        return MILESTRO_API_RET_FAILED;
    }
    int64_t rejectionStatus = MILESTRO_API_RET_OK;
    try {
        std::lock_guard lock(gSubmissionQueueMutex);
        if (gDeviceTransitionActive || !HasCurrentPayloadAbi(submission)) {
            gDiagnostics.RecordRejectedSubmission();
            MILESTROLOG_ERROR("Milestro Unity render enqueue rejected a submission across a device-epoch transition.");
            return MILESTRO_API_RET_FAILED;
        }
#if defined(MILESTRO_ENABLE_UNITY_VULKAN_RENDER)
        if (static_cast<MilestroUnityGraphicsBackend>(graphicsBackend) == MilestroUnityGraphicsBackend::Vulkan &&
            !vulkan::IsSubmissionTargetValid(*submission)) {
            gDiagnostics.RecordRejectedSubmission();
            MILESTROLOG_ERROR("Milestro Unity render enqueue rejected a retired Vulkan target.");
            return MILESTRO_API_RET_FAILED;
        }
#endif
        const bool isMetal =
                static_cast<MilestroUnityGraphicsBackend>(graphicsBackend) == MilestroUnityGraphicsBackend::Metal;
        const bool isVulkanStaging =
                static_cast<MilestroUnityGraphicsBackend>(graphicsBackend) == MilestroUnityGraphicsBackend::Vulkan &&
                submission->target.vulkanBackend == static_cast<int32_t>(vulkan::VulkanBackendKind::StagingCopy);
        if ((isMetal || isVulkanStaging) && MilestroUnityRenderSubmissionCanReplaceQueuedContent(submission)) {
            DropSupersededQueuedSubmissionsLocked(queueIndex, submission, supersededSubmissions);
        }
        if (gSubmissionQueues[queueIndex].size() >= kMaximumQueuedSubmissionsPerRoute) {
            gDiagnostics.RecordRejectedSubmission();
            MILESTRO_RENDER_LOG_WARN("Milestro Unity render queue {} reached its fixed capacity; "
                                     "the submission will be retried.",
                                     queueIndex);
            rejectionStatus = MILESTRO_API_STATUS_MAKE(MILESTRO_API_STATUS_SEVERITY_FAILURE,
                                                       MILESTRO_API_STATUS_FLAG_DEFERRED |
                                                               MILESTRO_API_STATUS_FLAG_RETRYABLE,
                                                       MILESTRO_API_STATUS_DOMAIN_NATIVE,
                                                       MILESTRO_API_STATUS_OPERATION_ENQUEUE,
                                                       MILESTRO_API_STATUS_DETAIL_QUEUE_FULL);
        } else {
            gSubmissionQueues[queueIndex].push_back(submission);
        }
    } catch (const std::bad_alloc&) {
        gDiagnostics.RecordRejectedSubmission();
        rejectionStatus = MILESTRO_API_RET_FAILED;
    }
    for (MilestroUnityRenderSubmission* superseded: supersededSubmissions) {
        MILESTRO_RENDER_LOG_WARN("Dropping superseded Milestro render submission before queue drain.");
        MarkSubmissionCompleted(superseded, MilestroUnityRenderSubmissionStatus::Failed);
    }
    if (rejectionStatus != MILESTRO_API_RET_OK) {
        return rejectionStatus;
    }
    gDiagnostics.RecordAcceptedSubmission(graphicsBackend,
                                          targetSnapshot.width,
                                          targetSnapshot.height,
                                          targetSnapshot.effectiveScale,
                                          targetSnapshot.deviceEpoch);
    return MILESTRO_API_RET_OK;
}

void RenderQueuedSubmission(int eventOffset, MilestroUnityRenderSubmission* submission, uint64_t directBatchToken = 0) {
#if !defined(MILESTRO_ENABLE_UNITY_VULKAN_RENDER)
    (void) directBatchToken;
#endif
    if (submission == nullptr) {
        return;
    }

    if (!HasCurrentPayloadAbi(submission)) {
        MILESTROLOG_ERROR("Milestro Unity render event rejected a stale or incompatible submission payload.");
        MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
        return;
    }

    const MilestroUnityRenderTargetPayload& target = submission->target;
    if (eventOffset == kMetalDrawEventOffset) {
        if (target.graphicsBackend != static_cast<int32_t>(MilestroUnityGraphicsBackend::Metal)) {
            MILESTROLOG_ERROR("Milestro Metal render event received backend {}.", target.graphicsBackend);
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
            return;
        }

        if (gRenderer != kUnityGfxRendererMetal) {
            MILESTROLOG_ERROR("Milestro Metal render event invoked while Unity renderer is {}.",
                              static_cast<int>(gRenderer));
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
            return;
        }

#if defined(__APPLE__)
        const auto status = metal::Render(*submission);
        if (status == static_cast<int64_t>(MilestroUnityRenderSubmissionStatus::Skipped)) {
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Skipped);
            return;
        }

        if (status < 0) {
            MILESTROLOG_ERROR("Milestro Metal render event failed: {}", status);
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
            return;
        }
        MarkSubmissionCompleted(submission);
#else
        MILESTROLOG_ERROR("Milestro Metal render event is only available on Apple platforms.");
        MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
#endif
        return;
    }

    if (eventOffset == kD3D11DrawEventOffset) {
        if (target.graphicsBackend != static_cast<int32_t>(MilestroUnityGraphicsBackend::Direct3D11)) {
            MILESTROLOG_ERROR("Milestro D3D11 render event received backend {}.", target.graphicsBackend);
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
            return;
        }

        if (gRenderer != kUnityGfxRendererD3D11) {
            MILESTROLOG_ERROR("Milestro D3D11 render event invoked while Unity renderer is {}.",
                              static_cast<int>(gRenderer));
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
            return;
        }

#if defined(_WIN32)
        const auto status = d3d11::Render(*submission);
        if (status < 0) {
            MILESTROLOG_ERROR("Milestro D3D11 render event failed: {}", status);
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
            return;
        }
        MarkSubmissionCompleted(submission);
#else
        MILESTROLOG_ERROR("Milestro D3D11 render event is only available on Windows.");
        MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
#endif
        return;
    }

    if (eventOffset == kD3D12DrawEventOffset) {
        if (target.graphicsBackend != static_cast<int32_t>(MilestroUnityGraphicsBackend::Direct3D12)) {
            MILESTROLOG_ERROR("Milestro D3D12 render event received backend {}.", target.graphicsBackend);
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
            return;
        }

        if (gRenderer != kUnityGfxRendererD3D12) {
            MILESTROLOG_ERROR("Milestro D3D12 render event invoked while Unity renderer is {}.",
                              static_cast<int>(gRenderer));
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
            return;
        }

#if defined(_WIN32)
        const auto status = d3d12::Render(*submission);
        if (status < 0) {
            MILESTROLOG_ERROR("Milestro D3D12 render event failed: {}", status);
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
            return;
        }
        MarkSubmissionCompleted(submission);
#else
        MILESTROLOG_ERROR("Milestro D3D12 render event is only available on Windows.");
        MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
#endif
        return;
    }

    if (eventOffset == kGLDrawEventOffset) {
        if (target.graphicsBackend != static_cast<int32_t>(MilestroUnityGraphicsBackend::OpenGL) &&
            target.graphicsBackend != static_cast<int32_t>(MilestroUnityGraphicsBackend::OpenGLES)) {
            MILESTROLOG_ERROR("Milestro GL render event received backend {}.", target.graphicsBackend);
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
            return;
        }

        if (gRenderer != kUnityGfxRendererOpenGLES30 && gRenderer != kUnityGfxRendererOpenGLCore) {
            MILESTROLOG_ERROR("Milestro GL render event invoked while Unity renderer is {}.",
                              static_cast<int>(gRenderer));
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
            return;
        }

        if ((target.graphicsBackend == static_cast<int32_t>(MilestroUnityGraphicsBackend::OpenGLES) &&
             gRenderer != kUnityGfxRendererOpenGLES30) ||
            (target.graphicsBackend == static_cast<int32_t>(MilestroUnityGraphicsBackend::OpenGL) &&
             gRenderer != kUnityGfxRendererOpenGLCore)) {
            MILESTROLOG_ERROR("Milestro GL render event backend {} does not match Unity renderer {}.",
                              target.graphicsBackend,
                              static_cast<int>(gRenderer));
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
            return;
        }

#if defined(MILESTRO_ENABLE_UNITY_GL_RENDER)
        const auto status = gl::Render(*submission, gRenderer);
        if (status < 0) {
            MILESTROLOG_ERROR("Milestro GL render event failed: {}", status);
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
            return;
        }
        MarkSubmissionCompleted(submission);
#else
        MILESTROLOG_ERROR("Milestro GL render event is not enabled in this Milestro build.");
        MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
#endif
        return;
    }

    if (eventOffset == kVulkanStagingEventOffset) {
        if (target.graphicsBackend != static_cast<int32_t>(MilestroUnityGraphicsBackend::Vulkan)) {
            MILESTROLOG_ERROR("Milestro Vulkan render event received backend {}.", target.graphicsBackend);
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
            return;
        }

        if (gRenderer != kUnityGfxRendererVulkan) {
            MILESTROLOG_ERROR("Milestro Vulkan render event invoked while Unity renderer is {}.",
                              static_cast<int>(gRenderer));
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
            return;
        }

#if defined(MILESTRO_ENABLE_UNITY_VULKAN_RENDER)
        const vulkan::VulkanSubmissionResult result = vulkan::RenderStaging(submission);
        MarkSubmissionCompleted(result.submission, result.status);
#else
        MILESTROLOG_ERROR("Milestro Vulkan render backend is not enabled in this Milestro build.");
        MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
#endif
        return;
    }

    if (eventOffset == kVulkanDirectPrepareEventOffset) {
        if (target.graphicsBackend != static_cast<int32_t>(MilestroUnityGraphicsBackend::Vulkan) ||
            target.vulkanBackend != static_cast<int32_t>(vulkan::VulkanBackendKind::Direct) ||
            gRenderer != kUnityGfxRendererVulkan) {
            MILESTROLOG_ERROR("Milestro Vulkan direct prepare event received a mismatched target or renderer.");
            MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
            return;
        }
#if defined(MILESTRO_ENABLE_UNITY_VULKAN_RENDER)
        const vulkan::VulkanSubmissionResult result = vulkan::PrepareDirect(directBatchToken, submission);
        if (result.submission != nullptr) {
            MarkSubmissionCompleted(result.submission, result.status);
        }
#else
        MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
#endif
        return;
    }

    MILESTRO_RENDER_LOG_WARN("Ignoring unknown Milestro Unity render event offset: {}", eventOffset);
    MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
}

void DrainRenderQueue(int eventOffset, MilestroUnityRenderDrain* drain) {
    if (drain == nullptr || drain->magic != kRenderDrainMagic) {
        return;
    }

    int32_t expectedConsumed = 0;
    if (!drain->callbackConsumed.compare_exchange_strong(
                expectedConsumed, 1, std::memory_order_acq_rel, std::memory_order_acquire)) {
        return;
    }
    CallbackDrainRefGuard callbackRef(drain);

    std::lock_guard renderLock(gRenderSystemMutex);

#if defined(MILESTRO_ENABLE_UNITY_VULKAN_RENDER)
    if (eventOffset == kVulkanDirectPrepareEventOffset) {
        int32_t expected = kDirectDrainPhaseCreated;
        if (!AtomicCompareExchangeAcquireRelease(drain->phase, expected, kDirectDrainPhasePreparing)) {
            return;
        }

        std::vector<MilestroUnityRenderSubmission*> submissions = DrainQueuedSubmissions(drain);
        const bool validRoute = drain->graphicsBackend == static_cast<int32_t>(MilestroUnityGraphicsBackend::Vulkan) &&
                                drain->vulkanBackend == static_cast<int32_t>(vulkan::VulkanBackendKind::Direct) &&
                                drain->batchToken != 0 &&
                                drain->batchToken <= static_cast<uint64_t>(std::numeric_limits<uintptr_t>::max());
        const bool submittedBeforePrepare = validRoute && ConsumeEarlyDirectSubmitToken(drain->batchToken);
        if (!validRoute || submittedBeforePrepare ||
            HasDirectSubmitToken(gRetiredDirectSubmitTokens, drain->batchToken) ||
            !vulkan::BeginDirectBatch(drain->batchToken)) {
            for (MilestroUnityRenderSubmission* submission: submissions) {
                MarkSubmissionCompleted(submission, MilestroUnityRenderSubmissionStatus::Failed);
            }
            if (drain->batchToken != 0) {
                RememberRetiredDirectSubmitToken(drain->batchToken);
            }
            AtomicStoreRelease(drain->phase, kDirectDrainPhaseCompleted);
            MarkDrainCompleted(drain);
            return;
        }
        for (MilestroUnityRenderSubmission* submission: submissions) {
            RenderQueuedSubmission(eventOffset, submission, drain->batchToken);
        }
        if (!vulkan::FinishDirectBatchPrepare(drain->batchToken)) {
            vulkan::FailDirectPrepared(drain->batchToken, MarkSubmissionCompleted);
            AtomicStoreRelease(drain->phase, kDirectDrainPhaseCompleted);
            MarkDrainCompleted(drain);
            return;
        }
        if (!RegisterDirectDrain(drain)) {
            vulkan::FailDirectPrepared(drain->batchToken, MarkSubmissionCompleted);
            AtomicStoreRelease(drain->phase, kDirectDrainPhaseCompleted);
            MarkDrainCompleted(drain);
            return;
        }
        AtomicStoreRelease(drain->phase, kDirectDrainPhasePrepared);
        callbackRef.transferOwnership();
        return;
    }

    if (eventOffset == kVulkanStagingEventOffset &&
        drain->graphicsBackend == static_cast<int32_t>(MilestroUnityGraphicsBackend::Vulkan) &&
        drain->vulkanBackend == 0) {
        const bool directPending = SweepExpiredDirectDrains();
        const bool retirementPending = vulkan::CollectRetiredTargets();
        const bool pending = directPending || retirementPending;
        MarkDrainCompleted(drain, pending ? 2 : 1);
        return;
    }
#endif

    std::vector<MilestroUnityRenderSubmission*> submissions = DrainQueuedSubmissions(drain);
    for (MilestroUnityRenderSubmission* submission: submissions) {
        RenderQueuedSubmission(eventOffset, submission);
    }
    MarkDrainCompleted(drain);
}

void UNITY_INTERFACE_API OnGraphicsDeviceEvent(UnityGfxDeviceEventType eventType) {
    std::lock_guard renderLock(gRenderSystemMutex);

    const bool isEpochTransition = eventType == kUnityGfxDeviceEventInitialize ||
                                   eventType == kUnityGfxDeviceEventBeforeReset ||
                                   eventType == kUnityGfxDeviceEventShutdown;
    ScopedDeviceEpochTransition transition(isEpochTransition);

    if (eventType == kUnityGfxDeviceEventInitialize && gUnityGraphics != nullptr) {
        gRenderer = gUnityGraphics->GetRenderer();
    } else if (eventType == kUnityGfxDeviceEventShutdown) {
        gRenderer = kUnityGfxRendererNull;
    }

#if defined(__APPLE__)
    metal::OnGraphicsDeviceEvent(eventType, gUnityInterfaces, gRenderer);
#else
    (void) eventType;
#endif

#if defined(_WIN32)
    d3d11::OnGraphicsDeviceEvent(eventType, gUnityInterfaces, gRenderer);
    d3d12::OnGraphicsDeviceEvent(eventType,
                                 gUnityInterfaces,
                                 gRenderer,
                                 gEventBase >= 0 ? gEventBase + kD3D12DrawEventOffset : -1);
#endif

#if defined(MILESTRO_ENABLE_UNITY_GL_RENDER)
    gl::OnGraphicsDeviceEvent(eventType, gUnityInterfaces, gRenderer);
#endif

#if defined(MILESTRO_ENABLE_UNITY_VULKAN_RENDER)
    vulkan::OnGraphicsDeviceEvent(eventType,
                                  gUnityInterfaces,
                                  gRenderer,
                                  gEventBase >= 0 ? gEventBase + kVulkanStagingEventOffset : -1,
                                  gEventBase >= 0 ? gEventBase + kVulkanDirectPrepareEventOffset : -1,
                                  gEventBase >= 0 ? gEventBase + kVulkanDirectSubmitEventOffset : -1);
#endif
}

void UNITY_INTERFACE_API OnRenderEvent(int eventId, void* data) {
    if (gEventBase < 0) {
        MILESTRO_RENDER_LOG_WARN("Ignoring unknown Milestro Unity render event: {}", eventId);
        return;
    }

    if (data == nullptr) {
        MILESTROLOG_ERROR("Milestro Unity render event received null payload.");
        return;
    }

    const int eventOffset = eventId - gEventBase;
    if (eventOffset < 0 || eventOffset >= kReservedEventCount) {
        MILESTRO_RENDER_LOG_WARN("Ignoring out-of-range Milestro Unity render event: {}", eventId);
        return;
    }

    if (eventOffset == kVulkanDirectSubmitEventOffset) {
#if defined(MILESTRO_ENABLE_UNITY_VULKAN_RENDER)
        std::lock_guard renderLock(gRenderSystemMutex);
        SubmitDirectTicket(static_cast<uint64_t>(reinterpret_cast<uintptr_t>(data)));
#endif
        return;
    }

    if (!IsRenderDrainPayload(data)) {
        MILESTROLOG_ERROR("Milestro Unity render event received non-drain payload.");
        return;
    }

    DrainRenderQueue(eventOffset, static_cast<MilestroUnityRenderDrain*>(data));
}

void* RenderEventFunc() {
    return reinterpret_cast<void*>(&OnRenderEvent);
}

int64_t MetalRenderEventId(int32_t& eventId) {
    if (gEventBase < 0) {
        eventId = -1;
        return MILESTRO_API_RET_FAILED;
    }

    eventId = gEventBase + kMetalDrawEventOffset;
    return MILESTRO_API_RET_OK;
}

int64_t RenderTextureEventId(int32_t graphicsBackend, int32_t& eventId) {
    if (gEventBase < 0) {
        eventId = -1;
        return MILESTRO_API_RET_FAILED;
    }

    switch (static_cast<MilestroUnityGraphicsBackend>(graphicsBackend)) {
        case MilestroUnityGraphicsBackend::Metal:
            eventId = gEventBase + kMetalDrawEventOffset;
            return MILESTRO_API_RET_OK;
        case MilestroUnityGraphicsBackend::Direct3D12:
            eventId = gEventBase + kD3D12DrawEventOffset;
            return MILESTRO_API_RET_OK;
        case MilestroUnityGraphicsBackend::Direct3D11:
            eventId = gEventBase + kD3D11DrawEventOffset;
            return MILESTRO_API_RET_OK;
        case MilestroUnityGraphicsBackend::OpenGL:
        case MilestroUnityGraphicsBackend::OpenGLES:
#if defined(MILESTRO_ENABLE_UNITY_GL_RENDER)
            eventId = gEventBase + kGLDrawEventOffset;
            return MILESTRO_API_RET_OK;
#else
            eventId = -1;
            MILESTROLOG_ERROR("Milestro Unity GL render backend {} is not enabled in this build.", graphicsBackend);
            return MILESTRO_API_RET_FAILED;
#endif
        case MilestroUnityGraphicsBackend::Vulkan:
#if defined(MILESTRO_ENABLE_UNITY_VULKAN_RENDER)
            eventId = gEventBase + kVulkanDirectPrepareEventOffset;
            return MILESTRO_API_RET_OK;
#else
            eventId = -1;
            MILESTROLOG_ERROR("Milestro Unity Vulkan render backend is not enabled in this build.");
            return MILESTRO_API_RET_FAILED;
#endif
        default:
            eventId = -1;
            MILESTROLOG_ERROR("Milestro Unity render backend {} is unknown.", graphicsBackend);
            return MILESTRO_API_RET_FAILED;
    }
}

int64_t VulkanRenderEventIds(int32_t vulkanBackend, int32_t& firstEventId, int32_t& secondEventId) {
#if defined(MILESTRO_ENABLE_UNITY_VULKAN_RENDER)
    if (gEventBase < 0) {
        firstEventId = -1;
        secondEventId = -1;
        return MILESTRO_API_RET_FAILED;
    }
    switch (static_cast<vulkan::VulkanBackendKind>(vulkanBackend)) {
        case vulkan::VulkanBackendKind::Direct:
            firstEventId = gEventBase + kVulkanDirectPrepareEventOffset;
            secondEventId = gEventBase + kVulkanDirectSubmitEventOffset;
            return MILESTRO_API_RET_OK;
        case vulkan::VulkanBackendKind::StagingCopy:
            firstEventId = gEventBase + kVulkanStagingEventOffset;
            secondEventId = -1;
            return MILESTRO_API_RET_OK;
        default:
            firstEventId = -1;
            secondEventId = -1;
            return MILESTRO_API_RET_FAILED;
    }
#else
    (void) vulkanBackend;
    firstEventId = -1;
    secondEventId = -1;
    return MILESTRO_API_RET_FAILED;
#endif
}

} // namespace

void* GetRenderEventFuncForExport() {
    return RenderEventFunc();
}

int64_t GetMetalRenderEventIdForExport(int32_t& eventId) {
    return MetalRenderEventId(eventId);
}

int64_t GetRenderTextureEventIdForExport(int32_t graphicsBackend, int32_t& eventId) {
    return RenderTextureEventId(graphicsBackend, eventId);
}

int64_t GetVulkanRenderEventIdsForExport(int32_t vulkanBackend, int32_t& firstEventId, int32_t& secondEventId) {
    return VulkanRenderEventIds(vulkanBackend, firstEventId, secondEventId);
}

int64_t EnqueueSubmissionForExport(int32_t graphicsBackend, void* submission) {
    return EnqueueSubmission(graphicsBackend, static_cast<MilestroUnityRenderSubmission*>(submission));
}

int64_t CreateDrainForExport(int32_t graphicsBackend, int32_t vulkanBackend, uint64_t batchToken, void*& drain) {
    drain = nullptr;
    auto* created = new (std::nothrow) MilestroUnityRenderDrain();
    if (created == nullptr) {
        return MILESTRO_API_RET_FAILED;
    }

    created->graphicsBackend = graphicsBackend;
    created->vulkanBackend = vulkanBackend;
    created->batchToken = batchToken;
    drain = created;
    return MILESTRO_API_RET_OK;
}

int64_t GetDrainStateForExport(void* drain, int32_t& queuePopped, int32_t& completed) {
    queuePopped = 0;
    completed = 0;
    if (!IsRenderDrainPayload(drain)) {
        return MILESTRO_API_RET_FAILED;
    }

    auto* typed = static_cast<MilestroUnityRenderDrain*>(drain);
    completed = AtomicLoadAcquire(typed->completed);
    queuePopped = AtomicLoadAcquire(typed->queuePopped);
    return MILESTRO_API_RET_OK;
}

int64_t ReleaseDrainForExport(void*& drain) {
    void* raw = drain;
    drain = nullptr;
    if (raw == nullptr) {
        return MILESTRO_API_RET_OK;
    }
    if (!IsRenderDrainPayload(raw)) {
        return MILESTRO_API_RET_FAILED;
    }

    auto* typed = static_cast<MilestroUnityRenderDrain*>(raw);
    if (typed->managedReleased.exchange(1, std::memory_order_acq_rel) == 0) {
        ReleaseDrainRefs(typed, 1);
    }
    return MILESTRO_API_RET_OK;
}

int64_t CancelUnissuedDrainForExport(void*& drain) {
    void* raw = drain;
    drain = nullptr;
    if (raw == nullptr) {
        return MILESTRO_API_RET_OK;
    }
    if (!IsRenderDrainPayload(raw)) {
        return MILESTRO_API_RET_FAILED;
    }

    auto* typed = static_cast<MilestroUnityRenderDrain*>(raw);
    int32_t refsToRelease = 0;
    int32_t expectedConsumed = 0;
    if (typed->callbackConsumed.compare_exchange_strong(
                expectedConsumed, 1, std::memory_order_acq_rel, std::memory_order_acquire)) {
        ++refsToRelease;
    }
    if (typed->managedReleased.exchange(1, std::memory_order_acq_rel) == 0) {
        ++refsToRelease;
    }
    if (refsToRelease > 0) {
        ReleaseDrainRefs(typed, refsToRelease);
    }
    return MILESTRO_API_RET_OK;
}

int64_t RecordDrawCommandsForExport(milestro::skia::PictureDrawSnapshot*& snapshot,
                                    void* commands,
                                    int32_t commandCount) try {
    snapshot = RecordDrawCommands(static_cast<const MilestroUnityDrawCommand*>(commands), commandCount);
    return snapshot != nullptr ? MILESTRO_API_RET_OK : MILESTRO_API_RET_FAILED;
} catch (...) {
    snapshot = nullptr;
    return MILESTRO_API_RET_FAILED;
}

int64_t CreateVulkanTargetForExport(void* nativeTexture,
                                    int32_t width,
                                    int32_t height,
                                    int32_t vulkanBackend,
                                    uint64_t deviceEpoch,
                                    void*& target,
                                    uint64_t& generation) {
#if defined(MILESTRO_ENABLE_UNITY_VULKAN_RENDER)
    std::lock_guard renderLock(gRenderSystemMutex);
    if (gRenderer != kUnityGfxRendererVulkan || deviceEpoch != CurrentDeviceEpoch()) {
        target = nullptr;
        generation = 0;
        return MILESTRO_API_RET_FAILED;
    }
    return vulkan::CreateTarget(nativeTexture, width, height, vulkanBackend, deviceEpoch, target, generation);
#else
    (void) nativeTexture;
    (void) width;
    (void) height;
    (void) vulkanBackend;
    (void) deviceEpoch;
    target = nullptr;
    generation = 0;
    return MILESTRO_API_RET_FAILED;
#endif
}

int64_t
DestroyVulkanTargetForExport(void*& target, uint64_t generation, uint64_t deviceEpoch, int32_t& retirementPending) {
#if defined(MILESTRO_ENABLE_UNITY_VULKAN_RENDER)
    std::lock_guard renderLock(gRenderSystemMutex);
    void* const targetHandle = target;
    vulkan::FailDirectPreparedForTarget(targetHandle, generation, deviceEpoch, MarkSubmissionCompleted);
    CompleteOrphanedDirectDrains();
    const int64_t status = vulkan::DestroyTarget(target, generation, deviceEpoch, retirementPending);
    CancelQueuedSubmissionsForVulkanTarget(targetHandle, generation, deviceEpoch);
    return status;
#else
    (void) generation;
    (void) deviceEpoch;
    target = nullptr;
    retirementPending = 0;
    return MILESTRO_API_RET_OK;
#endif
}

int64_t GetPayloadAbiInfoForExport(uint32_t& abiVersion,
                                   uint64_t& layoutFingerprint,
                                   uint32_t& targetSize,
                                   uint32_t& submissionSize,
                                   uint32_t& targetEffectiveScaleOffset,
                                   uint32_t& targetDeviceEpochOffset,
                                   uint32_t& submissionTargetOffset,
                                   uint32_t& submissionCompletedOffset) {
    abiVersion = kMilestroUnityRenderPayloadAbiVersion;
    layoutFingerprint = kMilestroUnityRenderPayloadLayoutFingerprint;
    targetSize = kMilestroUnityRenderTargetPayloadSize;
    submissionSize = kMilestroUnityRenderSubmissionSize;
    targetEffectiveScaleOffset = kMilestroUnityRenderTargetEffectiveScaleOffset;
    targetDeviceEpochOffset = kMilestroUnityRenderTargetDeviceEpochOffset;
    submissionTargetOffset = kMilestroUnityRenderSubmissionTargetOffset;
    submissionCompletedOffset = kMilestroUnityRenderSubmissionCompletedOffset;
    return MILESTRO_API_RET_OK;
}

int64_t GetDeviceEpochForExport(uint64_t& deviceEpoch) {
    deviceEpoch = CurrentDeviceEpoch();
    return deviceEpoch == 0 ? MILESTRO_API_RET_FAILED : MILESTRO_API_RET_OK;
}

int64_t GetDiagnosticsSnapshotForExport(uint32_t& abiVersion,
                                        uint32_t& structSize,
                                        uint64_t& acceptedSubmissionCount,
                                        uint64_t& rejectedSubmissionCount,
                                        int32_t& hasLastAcceptedSubmission,
                                        int32_t& lastAcceptedGraphicsBackend,
                                        int32_t& lastAcceptedRasterWidth,
                                        int32_t& lastAcceptedRasterHeight,
                                        float& lastAcceptedEffectiveScale,
                                        uint64_t& lastAcceptedDeviceEpoch,
                                        uint64_t& currentDeviceEpoch) {
    const MilestroUnityRenderDiagnosticsSnapshot snapshot = gDiagnostics.Snapshot(CurrentDeviceEpoch());
    abiVersion = snapshot.abiVersion;
    structSize = snapshot.structSize;
    acceptedSubmissionCount = snapshot.acceptedSubmissionCount;
    rejectedSubmissionCount = snapshot.rejectedSubmissionCount;
    hasLastAcceptedSubmission = snapshot.hasLastAcceptedSubmission;
    lastAcceptedGraphicsBackend = snapshot.lastAcceptedGraphicsBackend;
    lastAcceptedRasterWidth = snapshot.lastAcceptedRasterWidth;
    lastAcceptedRasterHeight = snapshot.lastAcceptedRasterHeight;
    lastAcceptedEffectiveScale = snapshot.lastAcceptedEffectiveScale;
    lastAcceptedDeviceEpoch = snapshot.lastAcceptedDeviceEpoch;
    currentDeviceEpoch = snapshot.currentDeviceEpoch;
    return currentDeviceEpoch == 0 ? MILESTRO_API_RET_FAILED : MILESTRO_API_RET_OK;
}

int64_t CreateD3D12ExternalTextureForExport(int32_t width,
                                            int32_t height,
                                            int32_t storageSrgb,
                                            int32_t preferredFormat,
                                            void*& texture) {
#if defined(_WIN32)
    std::lock_guard renderLock(gRenderSystemMutex);

    if (gRenderer != kUnityGfxRendererD3D12) {
        texture = nullptr;
        MILESTROLOG_ERROR("Milestro D3D12 external texture requested while Unity renderer is {}.",
                          static_cast<int>(gRenderer));
        return MILESTRO_API_RET_FAILED;
    }

    return d3d12::CreateExternalTexture(width, height, storageSrgb, preferredFormat, texture);
#else
    (void) width;
    (void) height;
    (void) storageSrgb;
    (void) preferredFormat;
    texture = nullptr;
    MILESTROLOG_ERROR("Milestro D3D12 external texture is only available on Windows.");
    return MILESTRO_API_RET_FAILED;
#endif
}

int64_t DestroyD3D12ExternalTextureForExport(void*& texture) {
#if defined(_WIN32)
    std::lock_guard renderLock(gRenderSystemMutex);
    return d3d12::DestroyExternalTexture(texture);
#else
    texture = nullptr;
    MILESTROLOG_ERROR("Milestro D3D12 external texture is only available on Windows.");
    return MILESTRO_API_RET_FAILED;
#endif
}

int64_t DestroyD3D11TargetForExport(void* nativeTexture) {
#if defined(_WIN32)
    std::lock_guard renderLock(gRenderSystemMutex);
    return d3d11::DestroyTarget(nativeTexture);
#else
    (void) nativeTexture;
    return MILESTRO_API_RET_OK;
#endif
}

int64_t GetAllocatedDrainCountForTesting() noexcept {
    return gAllocatedDrainCount.load(std::memory_order_acquire);
}

int32_t GetDrainPhaseForTesting(void* drain) noexcept {
    if (!IsRenderDrainPayload(drain)) {
        return -1;
    }

    auto* typed = static_cast<MilestroUnityRenderDrain*>(drain);
    return AtomicLoadAcquire(typed->phase);
}

void Load(IUnityInterfaces* unityInterfaces) {
    gUnityInterfaces = unityInterfaces;
    gUnityGraphics = unityInterfaces != nullptr ? unityInterfaces->Get<IUnityGraphics>() : nullptr;
    if (gUnityGraphics == nullptr) {
        MILESTRO_RENDER_LOG_WARN("IUnityGraphics is unavailable; Unity render PoC is disabled.");
        return;
    }

    gEventBase = gUnityGraphics->ReserveEventIDRange(kReservedEventCount);
    gUnityGraphics->RegisterDeviceEventCallback(OnGraphicsDeviceEvent);
    OnGraphicsDeviceEvent(kUnityGfxDeviceEventInitialize);
}

void Unload() {
    if (gUnityGraphics != nullptr) {
        gUnityGraphics->UnregisterDeviceEventCallback(OnGraphicsDeviceEvent);
    }
    OnGraphicsDeviceEvent(kUnityGfxDeviceEventShutdown);
    gEventBase = -1;
    gUnityGraphics = nullptr;
    gUnityInterfaces = nullptr;
}

} // namespace milestro::unity_render
