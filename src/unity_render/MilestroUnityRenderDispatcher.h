#ifndef MILESTRO_UNITY_RENDER_DISPATCHER_H
#define MILESTRO_UNITY_RENDER_DISPATCHER_H

#include <Milestro/common/milestro_export_macros.h>
#include <Milestro/game/milestro_game_types.h>

#include <IUnityInterface.h>

#include <cstdint>

namespace milestro::unity_render {

void Load(IUnityInterfaces* unityInterfaces);
void Unload();

void* GetRenderEventFuncForExport();
int64_t GetMetalRenderEventIdForExport(int32_t& eventId);
int64_t GetRenderTextureEventIdForExport(int32_t graphicsBackend, int32_t& eventId);
int64_t GetVulkanRenderEventIdsForExport(int32_t vulkanBackend, int32_t& firstEventId, int32_t& secondEventId);
int64_t EnqueueSubmissionForExport(int32_t graphicsBackend, void* submission);
int64_t CreateDrainForExport(int32_t graphicsBackend, int32_t vulkanBackend, uint64_t batchToken, void*& drain);
int64_t GetDrainStateForExport(void* drain, int32_t& queuePopped, int32_t& completed);
int64_t ReleaseDrainForExport(void*& drain);
int64_t CancelUnissuedDrainForExport(void*& drain);
int64_t RecordDrawCommandsForExport(milestro::skia::PictureDrawSnapshot*& snapshot, void* commands, int32_t commandCount);
int64_t CreateVulkanTargetForExport(void* nativeTexture,
                                    int32_t width,
                                    int32_t height,
                                    int32_t vulkanBackend,
                                    uint64_t deviceEpoch,
                                    void*& target,
                                    uint64_t& generation);
int64_t
DestroyVulkanTargetForExport(void*& target, uint64_t generation, uint64_t deviceEpoch, int32_t& retirementPending);
int64_t GetPayloadAbiInfoForExport(uint32_t& abiVersion,
                                   uint64_t& layoutFingerprint,
                                   uint32_t& targetSize,
                                   uint32_t& submissionSize,
                                   uint32_t& targetEffectiveScaleOffset,
                                   uint32_t& targetDeviceEpochOffset,
                                   uint32_t& submissionTargetOffset,
                                   uint32_t& submissionCompletedOffset);
int64_t GetDeviceEpochForExport(uint64_t& deviceEpoch);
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
                                        uint64_t& currentDeviceEpoch);
int64_t CreateD3D12ExternalTextureForExport(int32_t width,
                                            int32_t height,
                                            int32_t storageSrgb,
                                            int32_t preferredFormat,
                                            void*& texture);
int64_t DestroyD3D12ExternalTextureForExport(void*& texture);
int64_t DestroyD3D11TargetForExport(void* nativeTexture);

MILESTRO_API int64_t GetAllocatedDrainCountForTesting() noexcept;
MILESTRO_API int32_t GetDrainPhaseForTesting(void* drain) noexcept;

} // namespace milestro::unity_render

#endif // MILESTRO_UNITY_RENDER_DISPATCHER_H
