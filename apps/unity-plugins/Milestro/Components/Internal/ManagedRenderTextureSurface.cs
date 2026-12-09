using System;
using System.Collections.Generic;
using Milestro.Configuration;
using Milestro.Skia;
using UnityEngine;

namespace Milestro.Components.Internal
{
    internal sealed class ManagedRenderTextureSurface : IDisposable
    {
        private static readonly HashSet<ManagedRenderTextureSurface> ActiveStandaloneSurfaces =
            new HashSet<ManagedRenderTextureSurface>();
        private static readonly List<ManagedRenderTextureSurface> StandaloneHealthScratch =
            new List<ManagedRenderTextureSurface>();
        private static bool checkingStandaloneHealth;

        private readonly RenderSurfaceRecoveryController recoveryController = new RenderSurfaceRecoveryController();
        private readonly RenderSurfaceDiagnosticDeduplicator diagnosticDeduplicator =
            new RenderSurfaceDiagnosticDeduplicator();
        private UnityAutoRenderTextureSurface? surface;
        private RenderTextureAtlas.Lease? atlasLease;
        private float stableDesiredScale;
        private ulong attemptTick;
        private bool hasPresentableOutput;
        private bool hasEverDrawnCurrentAllocation;
        private bool latestSubmissionCompletedDrawn;
        private int currentAllocationInFlightCount;
        private int staleStandaloneCallbacksToIgnore;
        private bool standaloneLossNotified;
        private bool hasScreenSpaceRequest;
        private Vector2Int screenSpaceLogicalSize;
        private float screenSpaceScale;
        private ColorSpace screenSpaceColorSpace;
        private UnitySkiaGraphicsBackend screenSpaceBackend;
        private ulong screenSpaceDeviceEpoch;
        private ulong screenSpaceConfigurationFingerprint;

        internal event Action<UnitySkiaRenderTextureSurface.RenderSubmissionStatus>? RenderEventCompleted;
        internal event Action? BeforeAtlasRelease;
        internal event Action? SurfaceLost;

        internal bool AllowAtlas { get; set; } = true;
        internal UnitySkiaGraphicsBackend Backend => atlasLease?.Backend ?? surface?.Backend ??
                                                     UnityAutoRenderTextureSurface.SelectBackendForCurrentGraphicsDevice();
        internal ColorSpace ColorSpace => atlasLease?.ColorSpace ?? surface?.ColorSpace ?? UnitySkiaRenderTextureDescriptor.DefaultColorSpace;
        internal Rect DisplayUvRect => atlasLease?.DisplayUvRect ?? surface?.DisplayUvRect ?? new Rect(0f, 0f, 1f, 1f);
        internal Texture? Texture => atlasLease?.Texture ?? surface?.Texture;
        internal bool HasPresentableOutput => hasPresentableOutput && HasLiveOutput;
        internal bool HasCompletedOutput => latestSubmissionCompletedDrawn &&
                                            !HasPendingWorkOnCurrentAllocation &&
                                            HasLiveOutput;
        internal int Width => atlasLease?.Content.width ?? surface?.Width ?? 0;
        internal int Height => atlasLease?.Content.height ?? surface?.Height ?? 0;
        internal float EffectiveRasterScale => atlasLease?.Scale ?? surface?.EffectiveRasterScale ?? 1f;
        internal bool HasSurface => atlasLease != null
            ? atlasLease.IsLive
            : surface != null && IsTextureLive(surface.Texture);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetForSubsystemRegistration()
        {
            ActiveStandaloneSurfaces.Clear();
            StandaloneHealthScratch.Clear();
            checkingStandaloneHealth = false;
        }

        internal static bool IsTextureLive(Texture? texture)
        {
            if (texture == null)
            {
                return false;
            }

            return !(texture is RenderTexture renderTexture) || renderTexture.IsCreated();
        }

        internal static void CheckActiveStandaloneSurfacesHealth()
        {
            if (checkingStandaloneHealth || ActiveStandaloneSurfaces.Count == 0)
            {
                return;
            }

            checkingStandaloneHealth = true;
            StandaloneHealthScratch.AddRange(ActiveStandaloneSurfaces);
            try
            {
                for (var i = 0; i < StandaloneHealthScratch.Count; ++i)
                {
                    StandaloneHealthScratch[i].CheckStandaloneHealth();
                }
            }
            finally
            {
                StandaloneHealthScratch.Clear();
                checkingStandaloneHealth = false;
            }
        }

        internal bool EnsureExact(Vector2Int sizePixels, ColorSpace colorSpace, out bool changed)
        {
            changed = false;
            sizePixels = NormalizeSize(sizePixels);
            hasScreenSpaceRequest = false;
            stableDesiredScale = 0f;
            var configuration = MilestroConfiguration.Configuration?.RenderSurface;
            var pixels = (long)sizePixels.x * sizePixels.y;
            var candidate = new RenderSurfaceCandidate(sizePixels.x, sizePixels.y, sizePixels.x, sizePixels.y,
                1f, pixels, pixels * 4);
            if (configuration != null && TryEnsureAtlas(candidate, colorSpace, configuration, out changed))
            {
                return true;
            }
            var releasedAtlas = ReleaseAtlas();
            changed |= releasedAtlas;
            if (surface == null || surface.ColorSpace != colorSpace)
            {
                var descriptor = new UnitySkiaRenderTextureDescriptor(sizePixels.x, sizePixels.y, colorSpace)
                {
                    VulkanBackend = MilestroConfiguration.Configuration?.RenderSurface?.VulkanBackend ??
                                    UnitySkiaVulkanBackend.Direct
                };
                var next = new UnityAutoRenderTextureSurface(descriptor);
                SwapSurface(next);
                changed = true;
                return true;
            }

            var previousTexture = surface.Texture;
            var wasLive = IsTextureLive(previousTexture);
            var previousWidth = surface.Width;
            var previousHeight = surface.Height;
            var previousScale = surface.EffectiveRasterScale;
            var previousEpoch = surface.DeviceEpoch;
            surface.Resize(sizePixels.x, sizePixels.y);
            var standaloneChanged = !wasLive ||
                                    previousTexture != surface.Texture ||
                                    previousWidth != surface.Width ||
                                    previousHeight != surface.Height ||
                                    !Mathf.Approximately(previousScale, surface.EffectiveRasterScale) ||
                                    previousEpoch != surface.DeviceEpoch;
            if (standaloneChanged)
            {
                ResetStandaloneAllocationOutputState();
            }
            else if (IsTextureLive(surface.Texture))
            {
                standaloneLossNotified = false;
            }
            changed = releasedAtlas || standaloneChanged;
            return true;
        }

        internal bool TryEnsureScreenSpace(Vector2Int logicalSize,
            float desiredScale,
            ColorSpace colorSpace,
            UnityEngine.Object? logContext,
            out bool changed)
        {
            changed = false;
            AdvanceAttemptTick();
            var configuration = MilestroConfiguration.Configuration?.RenderSurface;
            UnitySkiaGraphicsBackend backend;
            try
            {
                backend = Backend;
            }
            catch
            {
                return false;
            }

            if (configuration == null)
            {
                EmitDiagnostic(RenderSurfaceFailureReason.InvalidConfiguration,
                    backend,
                    desiredScale,
                    0f,
                    0f,
                    -1,
                    0,
                    logContext);
                return false;
            }

            if (!RenderSurfacePolicy.TryQuantizeDesiredScale(desiredScale,
                    configuration.ScaleQuantum,
                    configuration.ScaleHysteresis,
                    configuration.MaxScreenSpaceRasterScale,
                    stableDesiredScale,
                    out var quantizedScale))
            {
                EmitDiagnostic(RenderSurfaceFailureReason.InvalidRequest,
                    backend,
                    desiredScale,
                    0f,
                    0f,
                    -1,
                    0,
                    logContext);
                return false;
            }

            logicalSize = NormalizeSize(logicalSize);
            var configurationFingerprint = RenderSurfaceConfigurationFingerprint.Compute(configuration);
            ulong deviceEpoch;
            try
            {
                deviceEpoch = UnityAutoRenderTextureSurface.ReadCurrentDeviceEpoch();
            }
            catch
            {
                EmitDiagnostic(RenderSurfaceFailureReason.DeviceEpoch,
                    backend,
                    quantizedScale,
                    0f,
                    0f,
                    -1,
                    0,
                    logContext);
                return false;
            }

            if (MatchesScreenSpaceRequest(logicalSize,
                    quantizedScale,
                    colorSpace,
                    backend,
                    deviceEpoch,
                    configurationFingerprint))
            {
                return true;
            }

            var request = new RenderSurfaceRasterRequest(logicalSize.x, logicalSize.y, quantizedScale);
            var textureDescriptor = new UnitySkiaRenderTextureDescriptor(logicalSize.x,
                logicalSize.y,
                colorSpace)
            {
                VulkanBackend = configuration.VulkanBackend
            };
            var descriptor = new RenderSurfaceDescriptor(backend, textureDescriptor, 1);
            if (!RenderSurfacePolicy.TryBuildCandidatePlan(request,
                    ResolveRuntimeCaps(backend),
                    configuration,
                    descriptor,
                    out var plan,
                    out var planFailure))
            {
                EmitDiagnostic(planFailure,
                    backend,
                    quantizedScale,
                    0f,
                    0f,
                    -1,
                    0,
                    logContext);
                return false;
            }

            var budget = UnitySkiaRenderTextureSurface.BudgetLedger.Snapshot();
            var recoveryKey = new RenderSurfaceRecoveryKey(request,
                descriptor,
                deviceEpoch,
                budget.Generation,
                configurationFingerprint);
            if (!recoveryController.TryBeginAttempt(recoveryKey,
                    attemptTick,
                    configuration.MaxAttemptsPerRequestAndEpoch,
                    out var recoveryAttempt,
                    out _))
            {
                return false;
            }

            var lastFailure = RenderSurfaceFailureReason.RetryExhausted;
            for (var index = 0; index < plan.Candidates.Count; ++index)
            {
                var candidate = plan.Candidates[index];
                var applied = TryApplyCandidate(candidate,
                    colorSpace,
                    configuration,
                    out var candidateChanged,
                    out lastFailure);
                changed |= candidateChanged;
                if (applied)
                {
                    stableDesiredScale = quantizedScale;
                    RememberScreenSpaceRequest(logicalSize,
                        quantizedScale,
                        colorSpace,
                        backend,
                        deviceEpoch,
                        configurationFingerprint);
                    recoveryController.RecordSuccess(recoveryAttempt);
                    return true;
                }

                EmitDiagnostic(lastFailure,
                    backend,
                    plan.RequestedScale,
                    plan.ClampedScale,
                    candidate.EffectiveScale,
                    index,
                    candidate.ByteCount,
                    logContext);
            }

            recoveryController.RecordFailure(recoveryAttempt, lastFailure, attemptTick);
            return false;
        }

        internal bool SupportsTextLabelFastSubmit => atlasLease != null;

        internal bool CanSubmitTextLabelFast()
        {
            return atlasLease != null && atlasLease.TryBeginSubmit();
        }

        internal bool TrySubmitTextLabelFast(ReusableTextDrawSnapshot snapshot, Vector2 baseline)
        {
            return TrySubmitTextLabelFast(snapshot, baseline, out _);
        }

        internal bool TrySubmitTextLabelFast(ReusableTextDrawSnapshot snapshot,
            Vector2 baseline,
            out bool replacedPending)
        {
            replacedPending = false;
            if (atlasLease == null || !atlasLease.TrySubmitTextLabel(snapshot, baseline, out replacedPending))
            {
                return false;
            }

            RecordAcceptedAtlasSubmission();
            return true;
        }

        internal bool TrySubmitEmptyFast()
        {
            return TrySubmitEmptyFast(out _);
        }

        internal bool TrySubmitEmptyFast(out bool replacedPending)
        {
            replacedPending = false;
            if (atlasLease == null || !atlasLease.TrySubmitEmpty(out replacedPending))
            {
                return false;
            }

            RecordAcceptedAtlasSubmission();
            return true;
        }

        internal bool TrySubmit(UnitySkiaRenderCommandList commands)
        {
            return TrySubmit(commands, out _);
        }

        internal bool TrySubmit(UnitySkiaRenderCommandList commands, out bool replacedPending)
        {
            replacedPending = false;
            if (atlasLease != null)
            {
                if (!atlasLease.TrySubmit(commands, out replacedPending))
                {
                    return false;
                }

                RecordAcceptedAtlasSubmission();
                return true;
            }

            if (surface == null)
            {
                return false;
            }

            var previousTexture = surface.Texture;
            if (!surface.TrySubmit(commands))
            {
                return false;
            }

            RecordAcceptedStandaloneSubmission(previousTexture != surface.Texture);
            return true;
        }

        internal bool TrySubmitTextLabelNoAlloc(UnitySkiaRenderTextureSurface.TextLabelNoAllocSubmission submission,
            Vector2 baseline,
            bool drawText)
        {
            if (surface == null)
            {
                return false;
            }

            var previousTexture = surface.Texture;
            if (!surface.TrySubmitTextLabelNoAlloc(submission, baseline, drawText))
            {
                return false;
            }

            RecordAcceptedStandaloneSubmission(previousTexture != surface.Texture);
            return true;
        }

        internal void DisposeResourceAfterPendingDraws(IDisposable resource)
        {
            if (atlasLease != null)
            {
                atlasLease.DisposeResourceAfterPendingDraws(resource);
            }
            else if (surface != null)
            {
                surface.DisposeResourceAfterPendingDraws(resource);
            }
            else
            {
                resource?.Dispose();
            }
        }

        public void Dispose()
        {
            ReleaseAtlas();
            DisposeStandaloneSurface();
            stableDesiredScale = 0f;
            hasScreenSpaceRequest = false;
            ResetOutputFlags();
        }

        private bool TryApplyCandidate(RenderSurfaceCandidate candidate,
            ColorSpace colorSpace,
            RenderSurfaceConfiguration configuration,
            out bool changed,
            out RenderSurfaceFailureReason failureReason)
        {
            changed = false;
            failureReason = RenderSurfaceFailureReason.None;
            if (TryEnsureAtlas(candidate, colorSpace, configuration, out changed))
            {
                return true;
            }
            var releasedAtlas = ReleaseAtlas();
            changed |= releasedAtlas;
            if (surface == null)
            {
                if (!UnityAutoRenderTextureSurface.TryCreate(candidate,
                        colorSpace,
                        configuration,
                        out var created,
                        out failureReason))
                {
                    return false;
                }

                SwapSurface(created!);
                changed = true;
                return true;
            }

            var previousTexture = surface.Texture;
            var wasLive = IsTextureLive(previousTexture);
            var previousWidth = surface.Width;
            var previousHeight = surface.Height;
            var previousScale = surface.EffectiveRasterScale;
            var previousEpoch = surface.DeviceEpoch;
            if (!surface.TryResize(candidate, colorSpace, configuration, out failureReason))
            {
                return false;
            }

            var standaloneChanged = !wasLive ||
                                    previousTexture != surface.Texture ||
                                    previousWidth != surface.Width ||
                                    previousHeight != surface.Height ||
                                    !Mathf.Approximately(previousScale, surface.EffectiveRasterScale) ||
                                    previousEpoch != surface.DeviceEpoch;
            if (standaloneChanged)
            {
                ResetStandaloneAllocationOutputState();
            }
            else if (IsTextureLive(surface.Texture))
            {
                standaloneLossNotified = false;
            }
            changed = releasedAtlas || standaloneChanged;
            return true;
        }

        private bool TryEnsureAtlas(RenderSurfaceCandidate candidate,
            ColorSpace colorSpace,
            RenderSurfaceConfiguration configuration,
            out bool changed)
        {
            changed = false;
            if (!AllowAtlas || !configuration.EnableAtlas)
            {
                return false;
            }
            var epoch = UnityAutoRenderTextureSurface.ReadCurrentDeviceEpoch();
            if (atlasLease != null && atlasLease.Matches(candidate, colorSpace, epoch, configuration))
            {
                return true;
            }
            if (!RenderTextureAtlas.TryAllocate(candidate, colorSpace, configuration, epoch, out var next))
            {
                return false;
            }
            ReleaseAtlas();
            DisposeStandaloneSurface();
            atlasLease = next;
            atlasLease!.Completed += HandleAtlasRenderEventCompleted;
            atlasLease.SurfaceLost += HandleAtlasLeaseSurfaceLost;
            atlasLease.PageClearReset += HandleAtlasPageClearReset;
            ResetOutputFlags();
            changed = true;
            return true;
        }

        private bool ReleaseAtlas()
        {
            if (atlasLease == null)
            {
                return false;
            }
            BeforeAtlasRelease?.Invoke();
            atlasLease.Completed -= HandleAtlasRenderEventCompleted;
            atlasLease.SurfaceLost -= HandleAtlasLeaseSurfaceLost;
            atlasLease.PageClearReset -= HandleAtlasPageClearReset;
            atlasLease.Dispose();
            atlasLease = null;
            hasScreenSpaceRequest = false;
            ResetOutputFlags();
            return true;
        }

        private void SwapSurface(UnityAutoRenderTextureSurface next)
        {
            var previous = surface;
            if (previous != null)
            {
                previous.RenderEventCompleted -= HandleStandaloneRenderEventCompleted;
            }

            surface = next;
            surface.RenderEventCompleted += HandleStandaloneRenderEventCompleted;
            ActiveStandaloneSurfaces.Add(this);
            RenderTextureAtlas.EnsureRegistered();
            ResetOutputFlags();
            previous?.Dispose();
        }

        private void DisposeStandaloneSurface()
        {
            ActiveStandaloneSurfaces.Remove(this);
            if (surface == null)
            {
                return;
            }

            surface.RenderEventCompleted -= HandleStandaloneRenderEventCompleted;
            surface.Dispose();
            surface = null;
        }

        private void RecordAcceptedAtlasSubmission()
        {
            hasPresentableOutput = true;
            latestSubmissionCompletedDrawn = false;
        }

        private void RecordAcceptedStandaloneSubmission(bool targetRestoredDuringSubmit)
        {
            if (targetRestoredDuringSubmit)
            {
                staleStandaloneCallbacksToIgnore += currentAllocationInFlightCount;
                currentAllocationInFlightCount = 0;
                hasEverDrawnCurrentAllocation = false;
            }

            standaloneLossNotified = false;
            ++currentAllocationInFlightCount;
            hasPresentableOutput = true;
            latestSubmissionCompletedDrawn = false;
        }

        private void ResetStandaloneAllocationOutputState()
        {
            staleStandaloneCallbacksToIgnore += currentAllocationInFlightCount;
            currentAllocationInFlightCount = 0;
            standaloneLossNotified = false;
            hasPresentableOutput = false;
            hasEverDrawnCurrentAllocation = false;
            latestSubmissionCompletedDrawn = false;
        }

        private void ResetOutputFlags()
        {
            staleStandaloneCallbacksToIgnore = 0;
            currentAllocationInFlightCount = 0;
            standaloneLossNotified = false;
            hasPresentableOutput = false;
            hasEverDrawnCurrentAllocation = false;
            latestSubmissionCompletedDrawn = false;
        }

        private void HandleAtlasRenderEventCompleted(UnitySkiaRenderTextureSurface.RenderSubmissionStatus status)
        {
            var hasMorePending = atlasLease != null && atlasLease.Pending;
            if (status == UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn)
            {
                hasEverDrawnCurrentAllocation = true;
                if (!hasMorePending)
                {
                    latestSubmissionCompletedDrawn = true;
                }
            }
            else if (!hasMorePending)
            {
                latestSubmissionCompletedDrawn = false;
                if (!hasEverDrawnCurrentAllocation)
                {
                    hasPresentableOutput = false;
                }
            }

            RenderEventCompleted?.Invoke(status);
        }

        private void HandleStandaloneRenderEventCompleted(UnitySkiaRenderTextureSurface.RenderSubmissionStatus status)
        {
            if (staleStandaloneCallbacksToIgnore > 0)
            {
                --staleStandaloneCallbacksToIgnore;
                return;
            }

            if (currentAllocationInFlightCount > 0)
            {
                --currentAllocationInFlightCount;
            }

            var hasMorePending = currentAllocationInFlightCount > 0;
            if (status == UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn)
            {
                hasEverDrawnCurrentAllocation = true;
                if (!hasMorePending)
                {
                    latestSubmissionCompletedDrawn = true;
                }
            }
            else if (!hasMorePending)
            {
                latestSubmissionCompletedDrawn = false;
                if (!hasEverDrawnCurrentAllocation)
                {
                    hasPresentableOutput = false;
                }
            }

            RenderEventCompleted?.Invoke(status);
        }

        private void HandleAtlasLeaseSurfaceLost()
        {
            ReleaseAtlas();
            hasScreenSpaceRequest = false;
            SurfaceLost?.Invoke();
        }

        private void HandleAtlasPageClearReset()
        {
            hasEverDrawnCurrentAllocation = false;
            latestSubmissionCompletedDrawn = false;
            if (atlasLease == null || !atlasLease.Pending)
            {
                hasPresentableOutput = false;
            }
            SurfaceLost?.Invoke();
        }

        private void CheckStandaloneHealth()
        {
            if (surface == null || standaloneLossNotified || IsTextureLive(surface.Texture))
            {
                return;
            }

            standaloneLossNotified = true;
            hasPresentableOutput = false;
            hasEverDrawnCurrentAllocation = false;
            latestSubmissionCompletedDrawn = false;
            hasScreenSpaceRequest = false;
            SurfaceLost?.Invoke();
        }

        private void EmitDiagnostic(RenderSurfaceFailureReason reason,
            UnitySkiaGraphicsBackend backend,
            float requestedScale,
            float clampedScale,
            float effectiveScale,
            int attemptIndex,
            long requestedBytes,
            UnityEngine.Object? logContext)
        {
            var budget = UnitySkiaRenderTextureSurface.BudgetLedger.Snapshot();
            var epoch = surface?.DeviceEpoch ?? 0;
            var diagnostic = new RenderSurfaceDiagnostic(reason,
                backend,
                requestedScale,
                clampedScale,
                effectiveScale,
                attemptIndex,
                epoch,
                budget.Generation,
                requestedBytes,
                budget);
            if (!diagnosticDeduplicator.ShouldEmit(diagnostic))
            {
                return;
            }

            Debug.LogWarning("Milestro screen-space render surface rejected a raster candidate: " +
                             $"reason={reason} backend={backend} requestedScale={requestedScale:F4} " +
                             $"clampedScale={clampedScale:F4} effectiveScale={effectiveScale:F4} " +
                             $"attempt={attemptIndex} epoch={epoch} ledgerGeneration={budget.Generation} " +
                             $"requestedBytes={requestedBytes} committedBytes={budget.CommittedBytes} " +
                             $"reservedBytes={budget.ReservedBytes}.",
                logContext);
        }

        private static RenderSurfaceRuntimeCaps ResolveRuntimeCaps(UnitySkiaGraphicsBackend backend)
        {
            var backendEdge = backend == UnitySkiaGraphicsBackend.OpenGLES ? 8192 : 16384;
            return new RenderSurfaceRuntimeCaps(SystemInfo.maxTextureSize, backendEdge);
        }

        private bool MatchesScreenSpaceRequest(Vector2Int logicalSize,
            float scale,
            ColorSpace colorSpace,
            UnitySkiaGraphicsBackend backend,
            ulong deviceEpoch,
            ulong configurationFingerprint)
        {
            return hasScreenSpaceRequest &&
                   screenSpaceLogicalSize == logicalSize &&
                   screenSpaceScale == scale &&
                   screenSpaceColorSpace == colorSpace &&
                   screenSpaceBackend == backend &&
                   screenSpaceDeviceEpoch == deviceEpoch &&
                   screenSpaceConfigurationFingerprint == configurationFingerprint &&
                   HasLiveOutput;
        }

        private void RememberScreenSpaceRequest(Vector2Int logicalSize,
            float scale,
            ColorSpace colorSpace,
            UnitySkiaGraphicsBackend backend,
            ulong deviceEpoch,
            ulong configurationFingerprint)
        {
            screenSpaceLogicalSize = logicalSize;
            screenSpaceScale = scale;
            screenSpaceColorSpace = colorSpace;
            screenSpaceBackend = backend;
            screenSpaceDeviceEpoch = deviceEpoch;
            screenSpaceConfigurationFingerprint = configurationFingerprint;
            hasScreenSpaceRequest = true;
        }

        private bool HasPendingWorkOnCurrentAllocation => atlasLease != null
            ? atlasLease.Pending
            : currentAllocationInFlightCount > 0;

        private bool HasLiveOutput => atlasLease != null
            ? atlasLease.IsLive && IsTextureLive(atlasLease.Texture)
            : surface != null && IsTextureLive(surface.Texture);

        private void AdvanceAttemptTick()
        {
            if (attemptTick < ulong.MaxValue)
            {
                ++attemptTick;
            }
        }

        private static Vector2Int NormalizeSize(Vector2Int sizePixels)
        {
            return new Vector2Int(Mathf.Max(1, sizePixels.x), Mathf.Max(1, sizePixels.y));
        }
    }
}
