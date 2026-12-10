using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Runtime.ExceptionServices;
using System.Threading;
using Milestro.Binding;
using Milestro.Components.Internal;
using Milestro.Configuration;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Milestro.Skia
{
    public sealed class UnitySkiaRenderTextureSurface : IDisposable
    {
        private enum RenderTextureHandleKind
        {
            RenderBuffer = 1,
            NativeTexture = 2
        }

        internal enum RenderSubmissionStatus
        {
            Failed = -1,
            Pending = 0,
            Drawn = 1,
            Skipped = 2
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct RenderTargetPayload
        {
            public uint AbiVersion;
            public uint StructSize;
            public int GraphicsBackend;
            public int HandleKind;
            public IntPtr ColorRenderBufferHandle;
            public IntPtr NativeTextureHandle;
            public int Width;
            public int Height;
            public int ColorSpace;
            public int StorageSrgb;
            public int ClearBeforeDraw;
            public int MsaaSamples;
            public int ResolveStrategy;
            public int PreferredFormat;
            public int VulkanBackend;
            public IntPtr VulkanTarget;
            public ulong VulkanTargetGeneration;
            public float EffectiveScale;
            public ulong DeviceEpoch;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct RevealPauseSegment : IEquatable<RevealPauseSegment>
        {
            public float Boundary;
            public float ExtraFade;

            public RevealPauseSegment(float boundary, float extraFade)
            {
                Boundary = boundary;
                ExtraFade = extraFade;
            }

            public bool Equals(RevealPauseSegment other)
            {
                return BitConverter.SingleToInt32Bits(Boundary) == BitConverter.SingleToInt32Bits(other.Boundary) &&
                       BitConverter.SingleToInt32Bits(ExtraFade) == BitConverter.SingleToInt32Bits(other.ExtraFade);
            }

            public override bool Equals(object? obj) => obj is RevealPauseSegment other && Equals(other);

            public override int GetHashCode() => HashCode.Combine(Boundary, ExtraFade);
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct RevealPauseBuffer
        {
            internal const int MaxCount = 8;

            public RevealPauseSegment Slot0;
            public RevealPauseSegment Slot1;
            public RevealPauseSegment Slot2;
            public RevealPauseSegment Slot3;
            public RevealPauseSegment Slot4;
            public RevealPauseSegment Slot5;
            public RevealPauseSegment Slot6;
            public RevealPauseSegment Slot7;

            public RevealPauseSegment Get(int index) => index switch
            {
                0 => Slot0,
                1 => Slot1,
                2 => Slot2,
                3 => Slot3,
                4 => Slot4,
                5 => Slot5,
                6 => Slot6,
                7 => Slot7,
                _ => default
            };

            public void Set(int index, RevealPauseSegment value)
            {
                switch (index)
                {
                    case 0: Slot0 = value; break;
                    case 1: Slot1 = value; break;
                    case 2: Slot2 = value; break;
                    case 3: Slot3 = value; break;
                    case 4: Slot4 = value; break;
                    case 5: Slot5 = value; break;
                    case 6: Slot6 = value; break;
                    case 7: Slot7 = value; break;
                }
            }

            public static RevealPauseBuffer Shift(in RevealPauseBuffer source,
                int sourceCount,
                float offset,
                out int shiftedCount)
            {
                var result = default(RevealPauseBuffer);
                shiftedCount = 0;
                var clamped = Mathf.Clamp(sourceCount, 0, MaxCount);
                for (var i = 0; i < clamped; ++i)
                {
                    var seg = source.Get(i);
                    var localBoundary = seg.Boundary - offset;
                    if (localBoundary > 0f && float.IsFinite(seg.ExtraFade) && seg.ExtraFade > 0f)
                    {
                        result.Set(shiftedCount++, new RevealPauseSegment(localBoundary, seg.ExtraFade));
                    }
                }

                return result;
            }

            public static bool SequenceEquals(in RevealPauseBuffer a, int countA, in RevealPauseBuffer b, int countB)
            {
                if (countA != countB)
                {
                    return false;
                }

                var clamped = Mathf.Clamp(countA, 0, MaxCount);
                for (var i = 0; i < clamped; ++i)
                {
                    if (!a.Get(i).Equals(b.Get(i)))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct DrawCommandPayload
        {
            public int Kind;
            public IntPtr Resource;
            public float X;
            public float Y;
            public float Width;
            public float Height;
            public float ClipX;
            public float ClipY;
            public float ClipWidth;
            public float ClipHeight;
            public float VisualOffsetX;
            public float VisualOffsetY;
            public int ResourceOwnership;
            public float ContentScale;
            public float RevealedGraphemes;
            public float FadeGraphemes;
            public float FadeOffsetY;
            public float SettledGraphemes;
            public int RevealPauseCount;
            public RevealPauseBuffer RevealPauses;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RenderSubmissionPayload
        {
            public uint AbiVersion;
            public uint StructSize;
            public RenderTargetPayload Target;
            public IntPtr Commands;
            public int CommandCount;
            public int Completed;
        }

        internal readonly struct RenderPayloadAbiInfo
        {
            internal RenderPayloadAbiInfo(uint abiVersion,
                ulong layoutFingerprint,
                uint targetSize,
                uint submissionSize,
                uint targetEffectiveScaleOffset,
                uint targetDeviceEpochOffset,
                uint submissionTargetOffset,
                uint submissionCompletedOffset)
            {
                AbiVersion = abiVersion;
                LayoutFingerprint = layoutFingerprint;
                TargetSize = targetSize;
                SubmissionSize = submissionSize;
                TargetEffectiveScaleOffset = targetEffectiveScaleOffset;
                TargetDeviceEpochOffset = targetDeviceEpochOffset;
                SubmissionTargetOffset = submissionTargetOffset;
                SubmissionCompletedOffset = submissionCompletedOffset;
            }

            internal uint AbiVersion { get; }
            internal ulong LayoutFingerprint { get; }
            internal uint TargetSize { get; }
            internal uint SubmissionSize { get; }
            internal uint TargetEffectiveScaleOffset { get; }
            internal uint TargetDeviceEpochOffset { get; }
            internal uint SubmissionTargetOffset { get; }
            internal uint SubmissionCompletedOffset { get; }
        }

        internal sealed class PendingRenderEvent
        {
            public long Serial;
            public int GraphicsBackend;
            public int VulkanBackend;
            public IntPtr SubmissionPtr;
            public IntPtr CommandsPtr;
            public Texture? Texture;
            public object[] Resources = Array.Empty<object>();
            public IDisposable[] OwnedResources = Array.Empty<IDisposable>();
            public UnitySkiaRenderTextureSurface? Owner;
            public bool Reusable;
            public bool InUse;

            public void KeepAlive()
            {
                if (Texture != null)
                {
                    GC.KeepAlive(Texture);
                }

                foreach (var resource in Resources)
                {
                    if (resource != null)
                    {
                        GC.KeepAlive(resource);
                    }
                }
            }

            public void DisposeOwnedResources()
            {
                DisposeResources(OwnedResources);
            }
        }

        private readonly struct NativeOwnedResource
        {
            public NativeOwnedResource(IntPtr ptr, UnitySkiaRenderCommandList.ResourceOwnership ownership)
            {
                Ptr = ptr;
                Ownership = ownership;
            }

            public readonly IntPtr Ptr;
            public readonly UnitySkiaRenderCommandList.ResourceOwnership Ownership;
        }

        private sealed class UnityTextureTarget
        {
            private int released;
            private int vulkanTargetRetired;

            internal UnityTextureTarget(UnitySkiaRenderTextureDescriptor descriptor,
                UnitySkiaGraphicsBackend backend,
                Texture texture,
                RenderTexture? renderTexture,
                IntPtr d3d12ExternalTexture,
                RenderTextureHandleKind handleKind,
                IntPtr colorRenderBufferHandle,
                IntPtr nativeTextureHandle,
                IntPtr vulkanTarget,
                ulong vulkanTargetGeneration,
                float effectiveScale,
                ulong deviceEpoch)
            {
                Descriptor = descriptor;
                Backend = backend;
                Texture = texture;
                RenderTexture = renderTexture;
                D3D12ExternalTexture = d3d12ExternalTexture;
                HandleKind = handleKind;
                ColorRenderBufferHandle = colorRenderBufferHandle;
                NativeTextureHandle = nativeTextureHandle;
                VulkanTarget = vulkanTarget;
                VulkanTargetGeneration = vulkanTargetGeneration;
                EffectiveScale = effectiveScale;
                DeviceEpoch = deviceEpoch;
            }

            internal UnitySkiaRenderTextureDescriptor Descriptor { get; }
            internal UnitySkiaGraphicsBackend Backend { get; }
            internal Texture Texture { get; }
            internal RenderTexture? RenderTexture { get; }
            internal IntPtr D3D12ExternalTexture { get; }
            internal RenderTextureHandleKind HandleKind { get; }
            internal IntPtr ColorRenderBufferHandle { get; }
            internal IntPtr NativeTextureHandle { get; }
            internal IntPtr VulkanTarget { get; }
            internal ulong VulkanTargetGeneration { get; }
            internal float EffectiveScale { get; set; }
            internal ulong DeviceEpoch { get; }

            internal bool IsUsable => Texture != null &&
                                      (RenderTexture == null || RenderTexture.IsCreated()) &&
                                      (ColorRenderBufferHandle != IntPtr.Zero || NativeTextureHandle != IntPtr.Zero);

            internal void Release()
            {
                if (Interlocked.Exchange(ref released, 1) != 0)
                {
                    return;
                }

                if (D3D12ExternalTexture != IntPtr.Zero)
                {
                    ReleaseD3D12Texture(Texture, D3D12ExternalTexture);
                }
                else if (RenderTexture != null)
                {
                    try
                    {
                        if (Backend == UnitySkiaGraphicsBackend.Direct3D11)
                        {
                            DestroyD3D11Target(NativeTextureHandle);
                        }
                        RetireNativeVulkanTarget();
                    }
                    finally
                    {
                        ReleaseRenderTexture(RenderTexture);
                    }
                }
            }

            internal void RetireNativeVulkanTarget()
            {
                if (VulkanTarget == IntPtr.Zero || Interlocked.Exchange(ref vulkanTargetRetired, 1) != 0)
                {
                    return;
                }

                ReleaseVulkanTarget(VulkanTarget, VulkanTargetGeneration, DeviceEpoch);
            }
        }

        private sealed unsafe class TextLabelRenderSlot : IDisposable
        {
            private bool disposed;

            public readonly ReusableTextDrawSnapshot Snapshot;
            public readonly IntPtr SubmissionPtr;
            public readonly IntPtr CommandsPtr;
            public readonly PendingRenderEvent PendingEvent;

            public TextLabelRenderSlot(ReusableTextDrawSnapshot snapshot, int slotIndex)
            {
                Snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
                SubmissionPtr = Marshal.AllocHGlobal(sizeof(RenderSubmissionPayload));
                CommandsPtr = Marshal.AllocHGlobal(sizeof(DrawCommandPayload));
                PendingEvent = new PendingRenderEvent
                {
                    SubmissionPtr = SubmissionPtr,
                    CommandsPtr = CommandsPtr,
                    Resources = new object[] { Snapshot },
                    OwnedResources = Array.Empty<IDisposable>(),
                    Reusable = true
                };
            }

            public bool InUse => PendingEvent.InUse;

            public void CopyTextFrom(ReusableTextDrawSnapshot source)
            {
                ThrowIfDisposed();
                Snapshot.CopyTextFrom(source);
            }

            public void WritePayload(RenderTargetPayload target, Vector2 baseline, bool drawText)
            {
                ThrowIfDisposed();
                var command = (DrawCommandPayload*)CommandsPtr;
                command->Kind = (int)UnitySkiaRenderCommandList.CommandKind.TextLine;
                command->Resource = Snapshot.NativePtr;
                command->X = baseline.x;
                command->Y = baseline.y;
                command->Width = 0f;
                command->Height = 0f;
                command->ClipX = 0f;
                command->ClipY = 0f;
                command->ClipWidth = 0f;
                command->ClipHeight = 0f;
                command->VisualOffsetX = 0f;
                command->VisualOffsetY = 0f;
                command->ResourceOwnership = 0;
                command->ContentScale = 1f;
                command->RevealedGraphemes = -1f;
                command->FadeGraphemes = 0f;
                command->FadeOffsetY = 0f;
                command->SettledGraphemes = 0f;
                command->RevealPauseCount = 0;
                command->RevealPauses = default;

                var submission = (RenderSubmissionPayload*)SubmissionPtr;
                submission->AbiVersion = RenderPayloadAbiVersion;
                submission->StructSize = RenderSubmissionPayloadSize;
                submission->Target = target;
                submission->Commands = drawText ? CommandsPtr : IntPtr.Zero;
                submission->CommandCount = drawText ? 1 : 0;
                submission->Completed = 0;
            }

            public void Dispose()
            {
                if (disposed)
                {
                    return;
                }

                disposed = true;
                Snapshot.Dispose();
                if (CommandsPtr != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(CommandsPtr);
                }

                if (SubmissionPtr != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(SubmissionPtr);
                }
            }

            private void ThrowIfDisposed()
            {
                if (disposed)
                {
                    throw new ObjectDisposedException(nameof(TextLabelRenderSlot));
                }
            }
        }

        internal sealed class TextLabelNoAllocSubmission : IDisposable
        {
            private readonly ReusableTextDrawSnapshot stagingSnapshot;
            private readonly TextLabelRenderSlot[] slots;
            private bool retired;
            private bool disposed;

            public TextLabelNoAllocSubmission(Font font, int capacity, Color32 color, int slotCount = 3)
            {
                if (font == null)
                {
                    throw new ArgumentNullException(nameof(font));
                }

                if (capacity < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(capacity));
                }

                slotCount = Math.Max(2, slotCount);
                Capacity = capacity;
                stagingSnapshot = new ReusableTextDrawSnapshot(font, capacity, color);
                slots = new TextLabelRenderSlot[slotCount];
                for (var i = 0; i < slots.Length; ++i)
                {
                    slots[i] = new TextLabelRenderSlot(new ReusableTextDrawSnapshot(font, capacity, color), i);
                }

                EnsurePendingEventCapacity(slotCount);
            }

            public int Capacity { get; }

            internal ReusableTextDrawSnapshot StagingSnapshot => stagingSnapshot;

            public void UpdateText(byte[] buffer, int offset, int length)
            {
                ThrowIfDisposed();
                stagingSnapshot.UpdateText(buffer, offset, length);
            }

            internal void CopyTextFrom(TextLabelNoAllocSubmission source)
            {
                ThrowIfDisposed();
                if (source == null)
                {
                    throw new ArgumentNullException(nameof(source));
                }

                stagingSnapshot.CopyTextFrom(source.stagingSnapshot);
            }

            public Rect MeasureBounds()
            {
                ThrowIfDisposed();
                return stagingSnapshot.MeasureBounds();
            }

            internal FontTextMeasurement MeasureText()
            {
                ThrowIfDisposed();
                return stagingSnapshot.MeasureTextBoundsAndAdvance();
            }

            internal bool TryBeginRetire()
            {
                if (retired || disposed)
                {
                    return false;
                }

                retired = true;
                return true;
            }

            private TextLabelRenderSlot? TryAcquireSlot()
            {
                for (var i = 0; i < slots.Length; ++i)
                {
                    var slot = slots[i];
                    if (!slot.InUse)
                    {
                        return slot;
                    }
                }

                return null;
            }

            private bool TryPrepareSlot(RenderTargetPayload target,
                Vector2 baseline,
                bool drawText,
                out PendingRenderEvent pendingEvent)
            {
                ThrowIfDisposed();
                var slot = TryAcquireSlot();
                if (slot == null)
                {
                    pendingEvent = null!;
                    return false;
                }

                slot.CopyTextFrom(stagingSnapshot);
                slot.WritePayload(target, baseline, drawText);
                pendingEvent = slot.PendingEvent;
                return true;
            }

            internal bool TryPrepareAndSubmit(RenderTargetPayload target,
                Vector2 baseline,
                bool drawText,
                IntPtr renderEventFunc,
                int firstRenderEventId,
                int secondRenderEventId,
                Texture texture,
                UnitySkiaRenderTextureSurface owner)
            {
                if (!TryPrepareSlot(target, baseline, drawText, out var pendingEvent))
                {
                    return false;
                }

                var enqueued = false;
                try
                {
                    AddReusablePendingEvent(pendingEvent, texture, owner);
                    ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderEnqueueSubmission(target.GraphicsBackend,
                        pendingEvent.SubmissionPtr));
                    enqueued = true;
                    ScheduleRenderDrain((UnitySkiaGraphicsBackend)target.GraphicsBackend,
                        target.VulkanBackend,
                        renderEventFunc,
                        firstRenderEventId,
                        secondRenderEventId);
                }
                catch (RetryableNativeException)
                {
                    if (!enqueued)
                    {
                        CancelPendingEvent(pendingEvent);
                    }
                    return false;
                }
                catch
                {
                    if (!enqueued)
                    {
                        CancelPendingEvent(pendingEvent);
                    }
                    throw;
                }

                return true;
            }

            public void Dispose()
            {
                if (disposed)
                {
                    return;
                }

                disposed = true;
                stagingSnapshot.Dispose();
                for (var i = 0; i < slots.Length; ++i)
                {
                    slots[i].Dispose();
                }
            }

            private void ThrowIfDisposed()
            {
                if (disposed)
                {
                    throw new ObjectDisposedException(nameof(TextLabelNoAllocSubmission));
                }
            }
        }

        private sealed class DeferredRelease
        {
            public long WaitForSerial;
            public Action Release;
        }

        private sealed class PendingRenderDrain
        {
            public int GraphicsBackend;
            public int VulkanBackend;
            public ulong BatchToken;
            public IntPtr DrainPtr;
            public IntPtr RenderEventFunc;
            public int FirstRenderEventId;
            public int SecondRenderEventId;
        }

        private readonly struct CompletedRenderEventNotification
        {
            public CompletedRenderEventNotification(UnitySkiaRenderTextureSurface owner, RenderSubmissionStatus status)
            {
                Owner = owner;
                Status = status;
            }

            public readonly UnitySkiaRenderTextureSurface Owner;
            public readonly RenderSubmissionStatus Status;
        }

        private const uint RenderPayloadAbiVersion = 4;
        private static readonly object PendingLock = new object();
        private static readonly List<PendingRenderEvent> PendingEvents = new List<PendingRenderEvent>();
        private static readonly List<DeferredRelease> DeferredReleases = new List<DeferredRelease>();
        private static readonly Dictionary<long, PendingRenderDrain> PendingDrains =
            new Dictionary<long, PendingRenderDrain>();
        private static readonly List<PendingRenderDrain> RetiringDrains = new List<PendingRenderDrain>();
        private static readonly int CompletedOffset =
            (int)Marshal.OffsetOf<RenderSubmissionPayload>(nameof(RenderSubmissionPayload.Completed));
        private static readonly uint RenderTargetPayloadSize = checked((uint)Marshal.SizeOf<RenderTargetPayload>());
        private static readonly uint RenderSubmissionPayloadSize =
            checked((uint)Marshal.SizeOf<RenderSubmissionPayload>());
        private static readonly RenderSurfaceBudgetLedger SharedBudgetLedger = new RenderSurfaceBudgetLedger();
        private static readonly RenderSurfaceConfiguration LegacyUnboundedConfiguration =
            new RenderSurfaceConfiguration
            {
                MaxScreenSpaceRasterScale = 1f,
                MinimumFallbackScale = 1f,
                ScaleQuantum = 1f,
                ScaleHysteresis = 0f,
                ConservativeMaxTextureEdge = int.MaxValue,
                MaxPixelsPerSurface = long.MaxValue,
                MaxBytesPerSurface = long.MaxValue,
                MaxGlobalBytes = long.MaxValue,
                MaxTransitionBytes = long.MaxValue,
                MaxAttemptsPerRequestAndEpoch = 1
            };
        private static long nextSerial;
        private static long nextDirectBatchToken;
        private static MilestroRenderEventLifetimePump? lifetimePump;
#if UNITY_EDITOR
        private static bool editorLifetimePumpRegistered;
        private static bool editorViewRepaintQueued;
#endif

        private readonly RenderSurfaceReplacement<UnityTextureTarget> replacement;
        private readonly RenderSurfaceCounters counters = new RenderSurfaceCounters();
        private UnitySkiaRenderTextureDescriptor requestedDescriptor;
        private RenderSurfaceConfiguration requestedConfiguration = LegacyUnboundedConfiguration;
        private float requestedEffectiveScale = 1f;
        private IntPtr renderEventFunc;
        private int renderEventId;
        private int secondRenderEventId = -1;
        private ulong deviceEpoch;
#if MILESTRO_RENDER_DEBUG_LOG
        private bool warnedMissingNativeTarget;
#endif
        private bool disposed;

        internal event Action<RenderSubmissionStatus>? RenderEventCompleted;
        internal static RenderSurfaceBudgetLedger BudgetLedger => SharedBudgetLedger;
        internal static RenderPayloadAbiInfo ManagedPayloadAbiInfo => CreateManagedPayloadAbiInfo();
        internal RenderSurfaceCounterSnapshot CounterSnapshot => counters.Snapshot();
        internal RenderSurfaceDiagnosticsSnapshot DiagnosticsSnapshot => new RenderSurfaceDiagnosticsSnapshot(
            ReadNativeDiagnostics(),
            counters.Snapshot(),
            SharedBudgetLedger.Snapshot(),
            requestedEffectiveScale,
            EffectiveRasterScale,
            deviceEpoch);
        internal ulong DeviceEpoch => deviceEpoch;
        internal float EffectiveRasterScale => replacement.CurrentTarget?.EffectiveScale ?? requestedEffectiveScale;

        public UnitySkiaGraphicsBackend Backend { get; }
        public UnitySkiaVulkanBackend VulkanBackend => requestedDescriptor.VulkanBackend;
        public UnityEngine.ColorSpace ColorSpace => requestedDescriptor.ColorSpace;
        public bool UseSrgbStorage => requestedDescriptor.UseSrgbStorage;

        public Rect DisplayUvRect => DisplayUvRectForBackend(Backend);

        /// <summary>
        /// Assigned by Resize before construction returns and null after Dispose. A failed resize keeps the prior target.
        /// </summary>
        public Texture? Texture => replacement.CurrentTarget?.Texture;

        /// <summary>
        /// Null on Direct3D12, which uses an external Texture2D; non-null on Metal, Direct3D11, Vulkan, OpenGL, and OpenGLES.
        /// </summary>
        public RenderTexture? RenderTexture => replacement.CurrentTarget?.RenderTexture;

        public int Width => replacement.CurrentTarget?.Descriptor.Width ?? requestedDescriptor.Width;
        public int Height => replacement.CurrentTarget?.Descriptor.Height ?? requestedDescriptor.Height;

        public UnitySkiaRenderTextureSurface(UnitySkiaGraphicsBackend backend, int width, int height)
            : this(backend, new UnitySkiaRenderTextureDescriptor(width, height))
        {
        }

        public UnitySkiaRenderTextureSurface(UnitySkiaGraphicsBackend backend, int width, int height, bool srgb)
            : this(backend, new UnitySkiaRenderTextureDescriptor(width, height, srgb))
        {
        }

        public UnitySkiaRenderTextureSurface(UnitySkiaGraphicsBackend backend,
            int width,
            int height,
            UnityEngine.ColorSpace colorSpace)
            : this(backend, new UnitySkiaRenderTextureDescriptor(width, height, colorSpace))
        {
        }

        public UnitySkiaRenderTextureSurface(UnitySkiaGraphicsBackend backend,
            UnitySkiaRenderTextureDescriptor descriptor)
            : this(backend, descriptor, true)
        {
        }

        private UnitySkiaRenderTextureSurface(UnitySkiaGraphicsBackend backend,
            UnitySkiaRenderTextureDescriptor descriptor,
            bool createImmediately)
        {
            Backend = backend;
            EnsureBackendSupported(backend);
            ValidateNativePayloadAbi();
            deviceEpoch = ReadDeviceEpoch();
            replacement = new RenderSurfaceReplacement<UnityTextureTarget>(SharedBudgetLedger);
            requestedDescriptor = NormalizeDescriptor(descriptor);
            renderEventFunc = BindingC.UnityRenderGetRenderEventAndDataFunc();
            if (Backend == UnitySkiaGraphicsBackend.Vulkan)
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderGetVulkanRenderEventIds(
                    (int)requestedDescriptor.VulkanBackend,
                    out renderEventId,
                    out secondRenderEventId));
            }
            else
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderGetRenderTextureEventId((int)Backend,
                    out renderEventId));
            }
            if (createImmediately)
            {
                Resize(requestedDescriptor.Width, requestedDescriptor.Height);
            }
        }

        internal static bool TryCreate(UnitySkiaGraphicsBackend backend,
            RenderSurfaceCandidate candidate,
            UnityEngine.ColorSpace colorSpace,
            RenderSurfaceConfiguration configuration,
            out UnitySkiaRenderTextureSurface? surface,
            out RenderSurfaceFailureReason failureReason)
        {
            surface = null;
            UnitySkiaRenderTextureSurface? candidateSurface = null;
            try
            {
                candidateSurface = new UnitySkiaRenderTextureSurface(backend,
                    new UnitySkiaRenderTextureDescriptor(candidate.RasterWidth,
                        candidate.RasterHeight,
                        colorSpace)
                    {
                        VulkanBackend = configuration.VulkanBackend
                    },
                    false);
                if (!candidateSurface.TryResize(candidate, colorSpace, configuration, out failureReason))
                {
                    candidateSurface.Dispose();
                    return false;
                }

                surface = candidateSurface;
                return true;
            }
            catch
            {
                candidateSurface?.Dispose();
                failureReason = RenderSurfaceFailureReason.Allocation;
                return false;
            }
        }

        internal static ulong ReadCurrentDeviceEpoch()
        {
            return ReadDeviceEpoch();
        }

        internal static NativeRenderDiagnosticsSnapshot ReadNativeDiagnostics()
        {
            ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderGetDiagnosticsSnapshot(out var abiVersion,
                out var structSize,
                out var acceptedSubmissionCount,
                out var rejectedSubmissionCount,
                out var hasLastAcceptedSubmission,
                out var lastAcceptedGraphicsBackend,
                out var lastAcceptedRasterWidth,
                out var lastAcceptedRasterHeight,
                out var lastAcceptedEffectiveScale,
                out var lastAcceptedDeviceEpoch,
                out var currentDeviceEpoch));

            var snapshot = new NativeRenderDiagnosticsSnapshot(abiVersion,
                structSize,
                acceptedSubmissionCount,
                rejectedSubmissionCount,
                hasLastAcceptedSubmission,
                lastAcceptedGraphicsBackend,
                lastAcceptedRasterWidth,
                lastAcceptedRasterHeight,
                lastAcceptedEffectiveScale,
                lastAcceptedDeviceEpoch,
                currentDeviceEpoch);
            if (!snapshot.HasExpectedAbi)
            {
                throw new InvalidOperationException(
                    "Milestro Unity render diagnostics ABI does not match the loaded native plugin.");
            }
            return snapshot;
        }

        public void Resize(int width, int height)
        {
            ThrowIfDisposed();
            RefreshDeviceEpoch();
            CollectCompletedEvents();

            var nextDescriptor = NormalizeDescriptor(new UnitySkiaRenderTextureDescriptor(width,
                height,
                requestedDescriptor.ColorSpace)
            {
                UseSrgbStorage = requestedDescriptor.UseSrgbStorage,
                ClearBeforeDraw = requestedDescriptor.ClearBeforeDraw,
                MsaaSamples = requestedDescriptor.MsaaSamples,
                ResolveStrategy = requestedDescriptor.ResolveStrategy,
                PreferredFormat = requestedDescriptor.PreferredFormat,
                VulkanBackend = requestedDescriptor.VulkanBackend
            });
            requestedDescriptor = nextDescriptor;

            if (!TryComputeByteCount(nextDescriptor, out var byteCount))
            {
                throw new InvalidOperationException("Milestro RenderTexture dimensions overflow checked byte accounting.");
            }

            requestedConfiguration = LegacyUnboundedConfiguration;
            requestedEffectiveScale = 1f;
            if (TryReplaceTarget(nextDescriptor,
                    byteCount,
                    requestedEffectiveScale,
                    requestedConfiguration,
                    out var failureReason))
            {
                return;
            }

            if (replacement.CurrentTarget == null)
            {
                throw new InvalidOperationException("Milestro failed to create its initial RenderTexture target: " +
                                                    failureReason + ".");
            }
        }

        internal bool TryResize(RenderSurfaceCandidate candidate,
            RenderSurfaceConfiguration configuration,
            out RenderSurfaceFailureReason failureReason)
        {
            return TryResize(candidate,
                requestedDescriptor.ColorSpace,
                configuration,
                out failureReason);
        }

        internal bool TryResize(RenderSurfaceCandidate candidate,
            UnityEngine.ColorSpace colorSpace,
            RenderSurfaceConfiguration configuration,
            out RenderSurfaceFailureReason failureReason)
        {
            ThrowIfDisposed();
            RefreshDeviceEpoch();
            CollectCompletedEvents();

            if (candidate.RasterWidth <= 0 ||
                candidate.RasterHeight <= 0 ||
                float.IsNaN(candidate.EffectiveScale) ||
                float.IsInfinity(candidate.EffectiveScale) ||
                candidate.EffectiveScale <= 0f)
            {
                failureReason = RenderSurfaceFailureReason.InvalidRequest;
                return false;
            }

            if (configuration == null)
            {
                failureReason = RenderSurfaceFailureReason.InvalidConfiguration;
                return false;
            }

            var nextDescriptor = NormalizeDescriptor(new UnitySkiaRenderTextureDescriptor(candidate.RasterWidth,
                candidate.RasterHeight,
                colorSpace)
            {
                UseSrgbStorage = requestedDescriptor.UseSrgbStorage,
                ClearBeforeDraw = requestedDescriptor.ClearBeforeDraw,
                MsaaSamples = requestedDescriptor.MsaaSamples,
                ResolveStrategy = requestedDescriptor.ResolveStrategy,
                PreferredFormat = requestedDescriptor.PreferredFormat,
                VulkanBackend = requestedDescriptor.VulkanBackend
            });
            if (!TryComputeByteCount(nextDescriptor, out var checkedByteCount) ||
                checkedByteCount != candidate.ByteCount)
            {
                failureReason = RenderSurfaceFailureReason.InvalidRequest;
                return false;
            }

            requestedDescriptor = nextDescriptor;
            requestedConfiguration = CopyConfiguration(configuration);
            requestedEffectiveScale = candidate.EffectiveScale;
            return TryReplaceTarget(nextDescriptor,
                checkedByteCount,
                requestedEffectiveScale,
                requestedConfiguration,
                out failureReason);
        }

        /// <summary>
        /// Disposes a resource only after all render events queued before this call have completed.
        /// </summary>
        public void DisposeResourceAfterPendingDraws(IDisposable resource)
        {
            if (resource == null)
            {
                return;
            }

            DeferReleaseAfterCurrentEvents(resource.Dispose);
        }

        public void Submit(UnitySkiaRenderCommandList commands, bool? clearBeforeDraw = null)
        {
            TrySubmit(commands, clearBeforeDraw);
        }

        public bool TrySubmit(UnitySkiaRenderCommandList commands, bool? clearBeforeDraw = null)
        {
            var profiling = TextLabelPipelineProfiler.Enabled;
            var phaseStart = profiling ? TextLabelPipelineProfiler.Timestamp : 0;
            if (profiling)
            {
                TextLabelPipelineProfiler.SubmitCalls++;
            }

            ThrowIfDisposed();
            RefreshDeviceEpoch();
            CollectCompletedEvents();

            if (commands == null)
            {
                throw new ArgumentNullException(nameof(commands));
            }

            if (renderEventFunc == IntPtr.Zero)
            {
                throw new InvalidOperationException("Milestro Unity render event callback is unavailable.");
            }

            if (!TryGetUsableTarget(out var textureTarget))
            {
                if (!TryRestoreRequestedTarget() || !TryGetUsableTarget(out textureTarget))
                {
                    return false;
                }
            }

            if (!TryGetNativeTargetHandles(textureTarget,
                    out var handleKind,
                    out var colorRenderBufferHandle,
                    out var nativeTextureHandle))
            {
                return false;
            }
#if MILESTRO_RENDER_DEBUG_LOG
            warnedMissingNativeTarget = false;
#endif

            var target = CreateRenderTargetPayload(textureTarget,
                handleKind,
                colorRenderBufferHandle,
                nativeTextureHandle,
                clearBeforeDraw);

            var submissionPtr = IntPtr.Zero;
            var commandsPtr = IntPtr.Zero;
            object[] resources = Array.Empty<object>();
            IDisposable[] ownedResources = Array.Empty<IDisposable>();
            NativeOwnedResource[] nativeOwnedResources = Array.Empty<NativeOwnedResource>();
            PendingRenderEvent? pendingEvent = null;
            var enqueued = false;
            if (profiling)
            {
                TextLabelPipelineProfiler.SubmitPrepareMs += TextLabelPipelineProfiler.ElapsedMs(phaseStart);
                phaseStart = TextLabelPipelineProfiler.Timestamp;
            }

            try
            {
                commandsPtr = MarshalCommands(commands,
                    out var marshaledCommandCount,
                    out resources,
                    out ownedResources,
                    out nativeOwnedResources);
                if (profiling)
                {
                    TextLabelPipelineProfiler.SubmitMarshalMs += TextLabelPipelineProfiler.ElapsedMs(phaseStart);
                    phaseStart = TextLabelPipelineProfiler.Timestamp;
                }

                var submission = new RenderSubmissionPayload
                {
                    AbiVersion = RenderPayloadAbiVersion,
                    StructSize = RenderSubmissionPayloadSize,
                    Target = target,
                    Commands = commandsPtr,
                    CommandCount = marshaledCommandCount,
                    Completed = 0
                };

                submissionPtr = Marshal.AllocHGlobal(Marshal.SizeOf<RenderSubmissionPayload>());
                Marshal.StructureToPtr(submission, submissionPtr, false);

                // The target snapshot and checked handles above guarantee a live texture for this event.
                pendingEvent = AddPendingEvent((int)Backend,
                    target.VulkanBackend,
                    submissionPtr,
                    commandsPtr,
                    textureTarget.Texture,
                    resources,
                    ownedResources,
                    this);
                ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderEnqueueSubmission((int)Backend, submissionPtr));
                enqueued = true;
                ScheduleRenderDrain(Backend,
                    target.VulkanBackend,
                    renderEventFunc,
                    renderEventId,
                    secondRenderEventId);
                if (profiling)
                {
                    TextLabelPipelineProfiler.SubmitEnqueueMs += TextLabelPipelineProfiler.ElapsedMs(phaseStart);
                }
            }
            catch (RetryableNativeException)
            {
                if (pendingEvent != null && !enqueued)
                {
                    CancelPendingEvent(pendingEvent);
                    DisposeNativeOwnedResources(nativeOwnedResources);
                }
                else if (pendingEvent == null)
                {
                    FreeSubmission(submissionPtr, commandsPtr);
                    KeepAliveResources(resources);
                    DisposeResources(ownedResources);
                    DisposeNativeOwnedResources(nativeOwnedResources);
                }
                return false;
            }
            catch
            {
                if (pendingEvent != null && !enqueued)
                {
                    CancelPendingEvent(pendingEvent);
                    DisposeNativeOwnedResources(nativeOwnedResources);
                }
                else if (pendingEvent == null)
                {
                    FreeSubmission(submissionPtr, commandsPtr);
                    KeepAliveResources(resources);
                    DisposeResources(ownedResources);
                    DisposeNativeOwnedResources(nativeOwnedResources);
                }
                throw;
            }

            return true;
        }

        internal bool TrySubmitTextLabelNoAlloc(TextLabelNoAllocSubmission submission,
            Vector2 baseline,
            bool drawText,
            bool? clearBeforeDraw = null)
        {
            ThrowIfDisposed();
            RefreshDeviceEpoch();
            CollectCompletedEvents();

            if (submission == null)
            {
                throw new ArgumentNullException(nameof(submission));
            }

            if (renderEventFunc == IntPtr.Zero)
            {
                throw new InvalidOperationException("Milestro Unity render event callback is unavailable.");
            }

            if (!TryGetUsableTarget(out var textureTarget))
            {
                if (!TryRestoreRequestedTarget() || !TryGetUsableTarget(out textureTarget))
                {
                    return false;
                }
            }

            if (!TryGetNativeTargetHandles(textureTarget,
                    out var handleKind,
                    out var colorRenderBufferHandle,
                    out var nativeTextureHandle))
            {
                return false;
            }
#if MILESTRO_RENDER_DEBUG_LOG
            warnedMissingNativeTarget = false;
#endif

            var target = CreateRenderTargetPayload(textureTarget,
                handleKind,
                colorRenderBufferHandle,
                nativeTextureHandle,
                clearBeforeDraw);

            var queued = submission.TryPrepareAndSubmit(target,
                baseline,
                drawText,
                renderEventFunc,
                renderEventId,
                secondRenderEventId,
                textureTarget.Texture,
                this);
            return queued;
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            replacement.Clear(RetireTarget);
            CollectCompletedEvents();
        }

        private static RenderTextureHandleKind HandleKindForBackend(UnitySkiaGraphicsBackend backend)
        {
            switch (backend)
            {
                case UnitySkiaGraphicsBackend.Metal:
                    return RenderTextureHandleKind.RenderBuffer;
                case UnitySkiaGraphicsBackend.Direct3D12:
                case UnitySkiaGraphicsBackend.Direct3D11:
                case UnitySkiaGraphicsBackend.Vulkan:
                case UnitySkiaGraphicsBackend.OpenGL:
                case UnitySkiaGraphicsBackend.OpenGLES:
                    return RenderTextureHandleKind.NativeTexture;
                default:
                    throw new ArgumentOutOfRangeException(nameof(backend), backend, "Unknown Milestro Unity Skia RenderTexture backend.");
            }
        }

        private static IntPtr MarshalCommands(UnitySkiaRenderCommandList commandList,
            out int marshaledCommandCount,
            out object[] keepAliveResources,
            out IDisposable[] ownedResources,
            out NativeOwnedResource[] nativeOwnedResources)
        {
            marshaledCommandCount = 0;
            keepAliveResources = Array.Empty<object>();
            ownedResources = Array.Empty<IDisposable>();
            nativeOwnedResources = Array.Empty<NativeOwnedResource>();
            if (commandList.Count == 0)
            {
                return IntPtr.Zero;
            }

            var commands = commandList.Commands;
            var outputCount = CountCoalescedCommands(commands);
            if (outputCount == 0)
            {
                return IntPtr.Zero;
            }

            var commandSize = Marshal.SizeOf<DrawCommandPayload>();
            var commandsPtr = Marshal.AllocHGlobal(commandSize * outputCount);
            var keepAliveList = new List<object>(outputCount);
            var ownedList = new List<IDisposable>();
            var nativeOwnedList = new List<NativeOwnedResource>();
            try
            {
                var writeIndex = 0;
                for (var i = 0; i < commands.Count;)
                {
                    if (commands[i].Kind == UnitySkiaRenderCommandList.CommandKind.Paragraph)
                    {
                        var end = UnitySkiaRenderCommandList.FindParagraphRunEnd(commands, i);
                        var picturePtr = UnitySkiaRenderCommandList.RecordParagraphRangeAsPicture(commands, i, end);
                        i = end;
                        if (picturePtr == IntPtr.Zero)
                        {
                            continue;
                        }

                        nativeOwnedList.Add(new NativeOwnedResource(picturePtr,
                            UnitySkiaRenderCommandList.ResourceOwnership.Picture));
                        var picturePayload = new DrawCommandPayload
                        {
                            Kind = (int)UnitySkiaRenderCommandList.CommandKind.Picture,
                            Resource = picturePtr,
                            ResourceOwnership = (int)UnitySkiaRenderCommandList.ResourceOwnership.Picture,
                            ContentScale = 1f,
                            RevealedGraphemes = -1f
                        };
                        Marshal.StructureToPtr(picturePayload,
                            IntPtr.Add(commandsPtr, writeIndex * commandSize),
                            false);
                        ++writeIndex;
                        continue;
                    }

                    var command = commands[i];
                    ++i;
                    var resource = command.Resource;
                    var keepAlive = command.KeepAlive;
                    var ownership = command.Ownership;
                    if (command.Kind == UnitySkiaRenderCommandList.CommandKind.Picture &&
                        resource != IntPtr.Zero && ownership == UnitySkiaRenderCommandList.ResourceOwnership.None)
                    {
                        ExitCodeUtil.ThrowIfFailed(BindingC.SkiaPictureDrawSnapshotRetain(resource));
                        ownership = UnitySkiaRenderCommandList.ResourceOwnership.Picture;
                        keepAlive = null;
                        nativeOwnedList.Add(new NativeOwnedResource(resource, ownership));
                    }
                    else if (command.SnapshotEditableText)
                    {
                        if (!(command.KeepAlive is TextLayout.EditableText editableText))
                        {
                            throw new InvalidOperationException("Milestro EditableText draw command is missing its editor model.");
                        }

                        var snapshot = editableText.CreateDrawSnapshot();
                        resource = snapshot.DetachNativePtr();
                        ownership = UnitySkiaRenderCommandList.ResourceOwnership.EditableTextSnapshot;
                        keepAlive = null;
                        nativeOwnedList.Add(new NativeOwnedResource(resource, ownership));
                    }
                    else if (command.SnapshotTextLine)
                    {
                        if (!(command.KeepAlive is Font font))
                        {
                            throw new InvalidOperationException("Milestro text line draw command is missing its font.");
                        }

                        var snapshot = new TextDrawSnapshot(font, command.Text, command.Color);
                        resource = snapshot.NativePtr;
                        keepAlive = snapshot;
                        ownedList.Add(snapshot);
                    }

                    var payload = new DrawCommandPayload
                    {
                        Kind = (int)command.Kind,
                        Resource = resource,
                        X = command.X,
                        Y = command.Y,
                        Width = command.Width,
                        Height = command.Height,
                        ClipX = command.ClipX,
                        ClipY = command.ClipY,
                        ClipWidth = command.ClipWidth,
                        ClipHeight = command.ClipHeight,
                        VisualOffsetX = command.VisualOffsetX,
                        VisualOffsetY = command.VisualOffsetY,
                        ResourceOwnership = (int)ownership,
                        ContentScale = command.ContentScale <= 0f || !float.IsFinite(command.ContentScale)
                            ? 1f
                            : command.ContentScale,
                        RevealedGraphemes = -1f,
                        FadeGraphemes = float.IsFinite(command.FadeGraphemes) && command.FadeGraphemes > 0f
                            ? command.FadeGraphemes
                            : 0f,
                        FadeOffsetY = float.IsFinite(command.FadeOffsetY) ? command.FadeOffsetY : 0f,
                        SettledGraphemes = 0f,
                        RevealPauseCount = 0,
                        RevealPauses = default
                    };
                    Marshal.StructureToPtr(payload, IntPtr.Add(commandsPtr, writeIndex * commandSize), false);
                    ++writeIndex;
                    if (keepAlive != null)
                    {
                        keepAliveList.Add(keepAlive);
                    }
                }

                marshaledCommandCount = writeIndex;
                keepAliveResources = keepAliveList.ToArray();
                ownedResources = ownedList.ToArray();
                nativeOwnedResources = nativeOwnedList.ToArray();
            }
            catch
            {
                try
                {
                    DisposeResources(ownedList);
                    DisposeNativeOwnedResources(nativeOwnedList);
                }
                finally
                {
                    Marshal.FreeHGlobal(commandsPtr);
                }
                throw;
            }

            return commandsPtr;
        }

        private static int CountCoalescedCommands(IReadOnlyList<UnitySkiaRenderCommandList.Command> commands)
        {
            var outputCount = 0;
            for (var i = 0; i < commands.Count;)
            {
                if (commands[i].Kind == UnitySkiaRenderCommandList.CommandKind.Paragraph)
                {
                    var end = UnitySkiaRenderCommandList.FindParagraphRunEnd(commands, i);
                    if (UnitySkiaRenderCommandList.HasNonEmptyParagraphInRange(commands, i, end))
                    {
                        ++outputCount;
                    }

                    i = end;
                    continue;
                }

                ++outputCount;
                ++i;
            }

            return outputCount;
        }

        private static void KeepAliveResources(object[] resources)
        {
            if (resources == null)
            {
                return;
            }

            foreach (var resource in resources)
            {
                if (resource != null)
                {
                    GC.KeepAlive(resource);
                }
            }
        }

        private static void DisposeResources(IDisposable[] resources)
        {
            if (resources == null)
            {
                return;
            }

            for (var i = 0; i < resources.Length; ++i)
            {
                var resource = resources[i];
                resource?.Dispose();
            }
        }

        private static void DisposeNativeOwnedResources(IEnumerable<NativeOwnedResource> resources)
        {
            if (resources == null)
            {
                return;
            }

            foreach (var resource in resources)
            {
                var ptr = resource.Ptr;
                if (ptr == IntPtr.Zero)
                {
                    continue;
                }

                switch (resource.Ownership)
                {
                    case UnitySkiaRenderCommandList.ResourceOwnership.Paragraph:
                        ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphDestroy(out ptr));
                        break;
                    case UnitySkiaRenderCommandList.ResourceOwnership.EditableTextSnapshot:
                        ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextDrawSnapshotDestroy(ref ptr));
                        break;
                    case UnitySkiaRenderCommandList.ResourceOwnership.Picture:
                        ExitCodeUtil.ThrowIfFailed(BindingC.SkiaPictureDrawSnapshotDestroy(ref ptr));
                        break;
                }
            }
        }

        private static void DisposeResources(List<IDisposable> resources)
        {
            if (resources == null)
            {
                return;
            }

            for (var i = 0; i < resources.Count; ++i)
            {
                resources[i]?.Dispose();
            }
        }

        private static void FreeSubmission(IntPtr submissionPtr, IntPtr commandsPtr)
        {
            if (commandsPtr != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(commandsPtr);
            }

            if (submissionPtr != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(submissionPtr);
            }
        }

        private static UnitySkiaRenderTextureDescriptor NormalizeDescriptor(UnitySkiaRenderTextureDescriptor descriptor)
        {
            descriptor.Width = Math.Max(1, descriptor.Width);
            descriptor.Height = Math.Max(1, descriptor.Height);
            descriptor.MsaaSamples = Math.Max(1, descriptor.MsaaSamples);
            if (descriptor.MsaaSamples != 1)
            {
                throw new NotSupportedException("Milestro Unity RenderTexture surface does not support MSAA yet.");
            }
            if ((int)descriptor.VulkanBackend == 0)
            {
                descriptor.VulkanBackend = UnitySkiaVulkanBackend.Direct;
            }
            if (descriptor.VulkanBackend != UnitySkiaVulkanBackend.Direct &&
                descriptor.VulkanBackend != UnitySkiaVulkanBackend.StagingCopy)
            {
                throw new ArgumentOutOfRangeException(nameof(descriptor.VulkanBackend),
                    descriptor.VulkanBackend,
                    "Unknown Milestro Unity Vulkan backend.");
            }
            return descriptor;
        }

        private static RenderSurfaceConfiguration CopyConfiguration(RenderSurfaceConfiguration configuration)
        {
            return new RenderSurfaceConfiguration
            {
                MaxScreenSpaceRasterScale = configuration.MaxScreenSpaceRasterScale,
                MinimumFallbackScale = configuration.MinimumFallbackScale,
                ScaleQuantum = configuration.ScaleQuantum,
                ScaleHysteresis = configuration.ScaleHysteresis,
                ConservativeMaxTextureEdge = configuration.ConservativeMaxTextureEdge,
                MaxPixelsPerSurface = configuration.MaxPixelsPerSurface,
                MaxBytesPerSurface = configuration.MaxBytesPerSurface,
                MaxGlobalBytes = configuration.MaxGlobalBytes,
                MaxTransitionBytes = configuration.MaxTransitionBytes,
                MaxAttemptsPerRequestAndEpoch = configuration.MaxAttemptsPerRequestAndEpoch,
                VulkanBackend = configuration.VulkanBackend,
                EnableAtlas = configuration.EnableAtlas,
                AtlasPageSize = configuration.AtlasPageSize
            };
        }

        private static Rect DisplayUvRectForBackend(UnitySkiaGraphicsBackend backend)
        {
            return new Rect(0f, 1f, 1f, -1f);
        }

        private bool TryGetUsableTarget([NotNullWhen(true)] out UnityTextureTarget? target)
        {
            target = replacement.CurrentTarget;
            return target != null && target.IsUsable && target.DeviceEpoch == deviceEpoch;
        }

        private bool TryRestoreRequestedTarget()
        {
            if (!TryComputeByteCount(requestedDescriptor, out var byteCount))
            {
                return false;
            }

            return TryReplaceTarget(requestedDescriptor,
                byteCount,
                requestedEffectiveScale,
                requestedConfiguration,
                out _);
        }

        private static void ConfigureDisplayTexture(Texture texture)
        {
            if (texture == null)
            {
                return;
            }

            texture.wrapMode = TextureWrapMode.Clamp;
        }

        private bool TryGetNativeTargetHandles(UnityTextureTarget target,
            out RenderTextureHandleKind handleKind,
            out IntPtr colorRenderBufferHandle,
            out IntPtr nativeTextureHandle)
        {
            handleKind = target.HandleKind;
            colorRenderBufferHandle = target.ColorRenderBufferHandle;
            nativeTextureHandle = target.NativeTextureHandle;
            if (target.IsUsable)
            {
                return true;
            }

            WarnMissingNativeTarget();
            return false;
        }

        private RenderTargetPayload CreateRenderTargetPayload(UnityTextureTarget textureTarget,
            RenderTextureHandleKind handleKind,
            IntPtr colorRenderBufferHandle,
            IntPtr nativeTextureHandle,
            bool? clearBeforeDraw)
        {
            return new RenderTargetPayload
            {
                AbiVersion = RenderPayloadAbiVersion,
                StructSize = RenderTargetPayloadSize,
                GraphicsBackend = (int)Backend,
                HandleKind = (int)handleKind,
                ColorRenderBufferHandle = colorRenderBufferHandle,
                NativeTextureHandle = nativeTextureHandle,
                Width = textureTarget.Descriptor.Width,
                Height = textureTarget.Descriptor.Height,
                ColorSpace = (int)textureTarget.Descriptor.ColorSpace,
                StorageSrgb = textureTarget.Descriptor.UseSrgbStorage ? 1 : 0,
                ClearBeforeDraw = (clearBeforeDraw ?? textureTarget.Descriptor.ClearBeforeDraw) ? 1 : 0,
                MsaaSamples = textureTarget.Descriptor.MsaaSamples,
                ResolveStrategy = (int)textureTarget.Descriptor.ResolveStrategy,
                PreferredFormat = (int)textureTarget.Descriptor.PreferredFormat,
                VulkanBackend = Backend == UnitySkiaGraphicsBackend.Vulkan
                    ? (int)textureTarget.Descriptor.VulkanBackend
                    : 0,
                VulkanTarget = Backend == UnitySkiaGraphicsBackend.Vulkan
                    ? textureTarget.VulkanTarget
                    : IntPtr.Zero,
                VulkanTargetGeneration = Backend == UnitySkiaGraphicsBackend.Vulkan
                    ? textureTarget.VulkanTargetGeneration
                    : 0,
                EffectiveScale = textureTarget.EffectiveScale,
                DeviceEpoch = textureTarget.DeviceEpoch
            };
        }

        private static void ValidateNativePayloadAbi()
        {
            ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderGetPayloadAbiInfo(out var abiVersion,
                out var layoutFingerprint,
                out var targetSize,
                out var submissionSize,
                out var targetEffectiveScaleOffset,
                out var targetDeviceEpochOffset,
                out var submissionTargetOffset,
                out var submissionCompletedOffset));

            var nativeAbi = new RenderPayloadAbiInfo(abiVersion,
                layoutFingerprint,
                targetSize,
                submissionSize,
                targetEffectiveScaleOffset,
                targetDeviceEpochOffset,
                submissionTargetOffset,
                submissionCompletedOffset);
            if (!PayloadAbiMatches(nativeAbi))
            {
                throw new InvalidOperationException(
                    "Milestro Unity render payload ABI does not match the loaded native plugin.");
            }
        }

        internal static bool PayloadAbiMatches(RenderPayloadAbiInfo nativeAbi)
        {
            var managedAbi = CreateManagedPayloadAbiInfo();
            return nativeAbi.AbiVersion == managedAbi.AbiVersion &&
                   nativeAbi.LayoutFingerprint == managedAbi.LayoutFingerprint &&
                   nativeAbi.TargetSize == managedAbi.TargetSize &&
                   nativeAbi.SubmissionSize == managedAbi.SubmissionSize &&
                   nativeAbi.TargetEffectiveScaleOffset == managedAbi.TargetEffectiveScaleOffset &&
                   nativeAbi.TargetDeviceEpochOffset == managedAbi.TargetDeviceEpochOffset &&
                   nativeAbi.SubmissionTargetOffset == managedAbi.SubmissionTargetOffset &&
                   nativeAbi.SubmissionCompletedOffset == managedAbi.SubmissionCompletedOffset;
        }

        private static RenderPayloadAbiInfo CreateManagedPayloadAbiInfo()
        {
            var targetEffectiveScaleOffset = LayoutOffset<RenderTargetPayload>(
                nameof(RenderTargetPayload.EffectiveScale));
            var targetDeviceEpochOffset = LayoutOffset<RenderTargetPayload>(nameof(RenderTargetPayload.DeviceEpoch));
            var submissionTargetOffset = LayoutOffset<RenderSubmissionPayload>(nameof(RenderSubmissionPayload.Target));
            var submissionCompletedOffset = LayoutOffset<RenderSubmissionPayload>(
                nameof(RenderSubmissionPayload.Completed));
            return new RenderPayloadAbiInfo(RenderPayloadAbiVersion,
                ComputeManagedPayloadLayoutFingerprint(),
                RenderTargetPayloadSize,
                RenderSubmissionPayloadSize,
                targetEffectiveScaleOffset,
                targetDeviceEpochOffset,
                submissionTargetOffset,
                submissionCompletedOffset);
        }

        private static ulong ComputeManagedPayloadLayoutFingerprint()
        {
            const ulong offsetBasis = 14695981039346656037UL;
            var hash = offsetBasis;
            hash = MixLayoutValue(hash, RenderTargetPayloadSize);
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.AbiVersion));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.StructSize));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.GraphicsBackend));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.HandleKind));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.ColorRenderBufferHandle));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.NativeTextureHandle));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.Width));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.Height));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.ColorSpace));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.StorageSrgb));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.ClearBeforeDraw));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.MsaaSamples));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.ResolveStrategy));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.PreferredFormat));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.VulkanBackend));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.VulkanTarget));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.VulkanTargetGeneration));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.EffectiveScale));
            hash = MixLayoutMember<RenderTargetPayload>(hash, nameof(RenderTargetPayload.DeviceEpoch));
            hash = MixLayoutValue(hash, RenderSubmissionPayloadSize);
            hash = MixLayoutMember<RenderSubmissionPayload>(hash, nameof(RenderSubmissionPayload.AbiVersion));
            hash = MixLayoutMember<RenderSubmissionPayload>(hash, nameof(RenderSubmissionPayload.StructSize));
            hash = MixLayoutMember<RenderSubmissionPayload>(hash, nameof(RenderSubmissionPayload.Target));
            hash = MixLayoutMember<RenderSubmissionPayload>(hash, nameof(RenderSubmissionPayload.Commands));
            hash = MixLayoutMember<RenderSubmissionPayload>(hash, nameof(RenderSubmissionPayload.CommandCount));
            hash = MixLayoutMember<RenderSubmissionPayload>(hash, nameof(RenderSubmissionPayload.Completed));
            return hash;
        }

        private static ulong MixLayoutMember<T>(ulong hash, string memberName) where T : struct
        {
            return MixLayoutValue(hash, LayoutOffset<T>(memberName));
        }

        private static ulong MixLayoutValue(ulong hash, ulong value)
        {
            unchecked
            {
                return (hash ^ value) * 1099511628211UL;
            }
        }

        private static uint LayoutOffset<T>(string memberName) where T : struct
        {
            return checked((uint)Marshal.OffsetOf<T>(memberName).ToInt64());
        }

        private static ulong ReadDeviceEpoch()
        {
            ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderGetDeviceEpoch(out var epoch));
            if (epoch == 0)
            {
                throw new InvalidOperationException("Milestro Unity render device epoch must be nonzero.");
            }

            return epoch;
        }

        private void RefreshDeviceEpoch()
        {
            var nextEpoch = ReadDeviceEpoch();
            if (nextEpoch == deviceEpoch)
            {
                return;
            }

            deviceEpoch = nextEpoch;
            AbandonPendingLifetimeWorkForDeviceEpochChange();
        }

        private void WarnMissingNativeTarget()
        {
#if MILESTRO_RENDER_DEBUG_LOG
            if (warnedMissingNativeTarget)
            {
                return;
            }

            warnedMissingNativeTarget = true;
            Debug.LogWarning(
                "Milestro skipped a RenderTexture draw because Unity did not expose a native render target handle for the current RenderTexture yet.");
#endif
        }

        private bool TryReplaceTarget(UnitySkiaRenderTextureDescriptor nextDescriptor,
            long byteCount,
            float effectiveScale,
            RenderSurfaceConfiguration configuration,
            out RenderSurfaceFailureReason failureReason)
        {
            if (float.IsNaN(effectiveScale) || float.IsInfinity(effectiveScale) || effectiveScale <= 0f)
            {
                failureReason = RenderSurfaceFailureReason.InvalidRequest;
                return false;
            }

            var current = replacement.CurrentTarget;
            if (current != null &&
                current.IsUsable &&
                current.DeviceEpoch == deviceEpoch &&
                DescriptorsEqual(current.Descriptor, nextDescriptor))
            {
                current.EffectiveScale = effectiveScale;
                failureReason = RenderSurfaceFailureReason.None;
                return true;
            }

            var replaced = replacement.TryReplace(byteCount,
                configuration,
                () =>
                {
                    counters.RecordAllocationAttempt();
                    var allocation = AllocateTarget(nextDescriptor, effectiveScale, deviceEpoch);
                    if (allocation.Success)
                    {
                        counters.RecordAllocationSuccess();
                    }
                    else if (allocation.FailureReason == RenderSurfaceFailureReason.TextureValidation ||
                             allocation.FailureReason == RenderSurfaceFailureReason.NativeHandle)
                    {
                        counters.RecordValidationFailure();
                    }
                    else
                    {
                        counters.RecordAllocationFailure();
                    }

                    return allocation;
                },
                target => target.Release(),
                RetireTarget,
                out failureReason);
            if (replaced)
            {
                counters.RecordAtomicSwap();
            }

            return replaced;
        }

        private RenderSurfaceAllocationResult<UnityTextureTarget> AllocateTarget(
            UnitySkiaRenderTextureDescriptor nextDescriptor,
            float effectiveScale,
            ulong targetDeviceEpoch)
        {
            if (Backend == UnitySkiaGraphicsBackend.Direct3D12)
            {
                return AllocateD3D12Target(nextDescriptor, effectiveScale, targetDeviceEpoch);
            }

            RenderTexture? renderTexture = null;
            var vulkanTarget = IntPtr.Zero;
            ulong vulkanTargetGeneration = 0;
            try
            {
                var unityDescriptor = new RenderTextureDescriptor(nextDescriptor.Width,
                    nextDescriptor.Height,
                    RenderTextureFormat.ARGB32,
                    0)
                {
                    msaaSamples = 1,
                    useMipMap = false,
                    autoGenerateMips = false,
                    sRGB = nextDescriptor.UseSrgbStorage
                };
                renderTexture = new RenderTexture(unityDescriptor)
                {
                    name = "Milestro " + Backend + " RenderTexture PoC"
                };
                ConfigureDisplayTexture(renderTexture);
                if (!renderTexture.Create() || !renderTexture.IsCreated())
                {
                    return RenderSurfaceAllocationResult<UnityTextureTarget>.Failed(
                        RenderSurfaceFailureReason.TextureCreation,
                        new UnityTextureTarget(nextDescriptor,
                            Backend,
                            renderTexture,
                            renderTexture,
                            IntPtr.Zero,
                            HandleKindForBackend(Backend),
                            IntPtr.Zero,
                            IntPtr.Zero,
                            IntPtr.Zero,
                            0,
                            effectiveScale,
                            targetDeviceEpoch));
                }

                var handleKind = HandleKindForBackend(Backend);
                var colorRenderBufferHandle = IntPtr.Zero;
                var nativeTextureHandle = IntPtr.Zero;
                if (handleKind == RenderTextureHandleKind.RenderBuffer)
                {
                    colorRenderBufferHandle = renderTexture.colorBuffer.GetNativeRenderBufferPtr();
                    if (colorRenderBufferHandle == IntPtr.Zero)
                    {
                        nativeTextureHandle = renderTexture.GetNativeTexturePtr();
                        if (nativeTextureHandle != IntPtr.Zero)
                        {
                            handleKind = RenderTextureHandleKind.NativeTexture;
                        }
                    }
                }
                else
                {
                    nativeTextureHandle = renderTexture.GetNativeTexturePtr();
                }

                if (Backend == UnitySkiaGraphicsBackend.Vulkan && nativeTextureHandle != IntPtr.Zero)
                {
                    vulkanTarget = CreateVulkanTargetHandle(nativeTextureHandle,
                        nextDescriptor.Width,
                        nextDescriptor.Height,
                        nextDescriptor.VulkanBackend,
                        targetDeviceEpoch,
                        out vulkanTargetGeneration);
                }

                var target = new UnityTextureTarget(nextDescriptor,
                    Backend,
                    renderTexture,
                    renderTexture,
                    IntPtr.Zero,
                    handleKind,
                    colorRenderBufferHandle,
                    nativeTextureHandle,
                    vulkanTarget,
                    vulkanTargetGeneration,
                    effectiveScale,
                    targetDeviceEpoch);
                return target.IsUsable
                    ? RenderSurfaceAllocationResult<UnityTextureTarget>.Succeeded(target)
                    : RenderSurfaceAllocationResult<UnityTextureTarget>.Failed(
                        RenderSurfaceFailureReason.NativeHandle,
                        target);
            }
            catch
            {
                if (vulkanTarget != IntPtr.Zero)
                {
                    ReleaseVulkanTarget(vulkanTarget, vulkanTargetGeneration, targetDeviceEpoch);
                }
                if (renderTexture != null)
                {
                    ReleaseRenderTexture(renderTexture);
                }

                return RenderSurfaceAllocationResult<UnityTextureTarget>.Failed(
                    RenderSurfaceFailureReason.Allocation);
            }
        }

        private RenderSurfaceAllocationResult<UnityTextureTarget> AllocateD3D12Target(
            UnitySkiaRenderTextureDescriptor nextDescriptor,
            float effectiveScale,
            ulong targetDeviceEpoch)
        {
            var nativeTexture = IntPtr.Zero;
            Texture? texture = null;
            try
            {
                nativeTexture = CreateD3D12ExternalTextureHandle(nextDescriptor.Width,
                    nextDescriptor.Height,
                    nextDescriptor.UseSrgbStorage ? 1 : 0,
                    (int)nextDescriptor.PreferredFormat);
                if (nativeTexture == IntPtr.Zero)
                {
                    return RenderSurfaceAllocationResult<UnityTextureTarget>.Failed(
                        RenderSurfaceFailureReason.TextureCreation);
                }

                texture = Texture2D.CreateExternalTexture(nextDescriptor.Width,
                    nextDescriptor.Height,
                    TextureFormatForDescriptor(nextDescriptor),
                    false,
                    !nextDescriptor.UseSrgbStorage,
                    nativeTexture);
                if (texture == null)
                {
                    DestroyD3D12ExternalTextureHandle(nativeTexture);
                    return RenderSurfaceAllocationResult<UnityTextureTarget>.Failed(
                        RenderSurfaceFailureReason.TextureCreation);
                }

                texture.name = "Milestro " + Backend + " ExternalTexture PoC";
                ConfigureDisplayTexture(texture);
                var target = new UnityTextureTarget(nextDescriptor,
                    Backend,
                    texture,
                    null,
                    nativeTexture,
                    RenderTextureHandleKind.NativeTexture,
                    IntPtr.Zero,
                    nativeTexture,
                    IntPtr.Zero,
                    0,
                    effectiveScale,
                    targetDeviceEpoch);
                return target.IsUsable
                    ? RenderSurfaceAllocationResult<UnityTextureTarget>.Succeeded(target)
                    : RenderSurfaceAllocationResult<UnityTextureTarget>.Failed(
                        RenderSurfaceFailureReason.NativeHandle,
                        target);
            }
            catch
            {
                if (nativeTexture != IntPtr.Zero)
                {
                    ReleaseD3D12Texture(texture, nativeTexture);
                }

                return RenderSurfaceAllocationResult<UnityTextureTarget>.Failed(
                    RenderSurfaceFailureReason.Allocation);
            }
        }

        private static IntPtr CreateD3D12ExternalTextureHandle(int width, int height, int storageSrgb, int preferredFormat)
        {
            IntPtr texture;
            ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderCreateD3D12ExternalTexture(width,
                height,
                storageSrgb,
                preferredFormat,
                out texture));
            return texture;
        }

        private static void DestroyD3D12ExternalTextureHandle(IntPtr texture)
        {
            if (texture == IntPtr.Zero)
            {
                return;
            }

            var textureToRelease = texture;
            BindingC.UnityRenderDestroyD3D12ExternalTexture(ref textureToRelease);
        }

        private static void DestroyD3D11Target(IntPtr nativeTexture)
        {
            if (nativeTexture != IntPtr.Zero)
            {
                BindingC.UnityRenderDestroyD3D11Target(nativeTexture);
            }
        }

        private static IntPtr CreateVulkanTargetHandle(IntPtr nativeTexture,
            int width,
            int height,
            UnitySkiaVulkanBackend backend,
            ulong targetDeviceEpoch,
            out ulong generation)
        {
            ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderCreateVulkanTarget(nativeTexture,
                width,
                height,
                (int)backend,
                targetDeviceEpoch,
                out var target,
                out generation));
            if (target == IntPtr.Zero || generation == 0)
            {
                throw new InvalidOperationException("Milestro failed to register its Vulkan texture target.");
            }
            return target;
        }

        private static void ReleaseVulkanTarget(IntPtr target, ulong generation, ulong targetDeviceEpoch)
        {
            if (target == IntPtr.Zero)
            {
                return;
            }

            var targetToRelease = target;
            ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderDestroyVulkanTarget(ref targetToRelease,
                generation,
                targetDeviceEpoch,
                out var retirementPending));
            if (retirementPending == 0)
            {
                return;
            }

            var callback = BindingC.UnityRenderGetRenderEventAndDataFunc();
            ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderGetVulkanRenderEventIds(
                (int)UnitySkiaVulkanBackend.StagingCopy,
                out var collectorEventId,
                out _));
            ScheduleRenderDrain(UnitySkiaGraphicsBackend.Vulkan,
                0,
                callback,
                collectorEventId,
                -1);
        }

        private static TextureFormat TextureFormatForDescriptor(UnitySkiaRenderTextureDescriptor descriptor)
        {
            switch (descriptor.PreferredFormat)
            {
                case UnitySkiaRenderTextureFormat.Rgba32:
                    return TextureFormat.RGBA32;
                case UnitySkiaRenderTextureFormat.Auto:
                case UnitySkiaRenderTextureFormat.Bgra32:
                    return TextureFormat.BGRA32;
                default:
                    throw new ArgumentOutOfRangeException(nameof(descriptor.PreferredFormat),
                        descriptor.PreferredFormat,
                        "Unknown Milestro Unity Skia RenderTexture format.");
            }
        }

        private static void EnsureBackendSupported(UnitySkiaGraphicsBackend backend)
        {
            switch (backend)
            {
                case UnitySkiaGraphicsBackend.Metal:
                    if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Metal)
                    {
                        throw new NotSupportedException("Milestro Unity Skia RenderTexture Metal backend requires Unity Metal.");
                    }
                    return;
                case UnitySkiaGraphicsBackend.Direct3D12:
                    if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D12)
                    {
                        throw new NotSupportedException("Milestro Unity Skia RenderTexture Direct3D12 backend requires Unity D3D12.");
                    }
                    return;
                case UnitySkiaGraphicsBackend.Direct3D11:
                    if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11)
                    {
                        throw new NotSupportedException("Milestro Unity Skia RenderTexture Direct3D11 backend requires Unity D3D11.");
                    }
                    return;
                case UnitySkiaGraphicsBackend.OpenGL:
                    if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.OpenGLCore)
                    {
                        throw new NotSupportedException("Milestro Unity Skia RenderTexture OpenGL backend requires Unity OpenGLCore.");
                    }
                    return;
                case UnitySkiaGraphicsBackend.OpenGLES:
                    if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.OpenGLES3)
                    {
                        throw new NotSupportedException("Milestro Unity Skia RenderTexture OpenGLES backend requires Unity OpenGLES3.");
                    }
                    return;
                case UnitySkiaGraphicsBackend.Vulkan:
                    if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Vulkan)
                    {
                        throw new NotSupportedException("Milestro Unity Skia RenderTexture Vulkan backend requires Unity Vulkan.");
                    }
                    return;
                default:
                    throw new ArgumentOutOfRangeException(nameof(backend), backend, "Unknown Milestro Unity Skia RenderTexture backend.");
            }
        }

        private void ThrowIfDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(UnitySkiaRenderTextureSurface));
            }
        }

        private bool TryComputeByteCount(UnitySkiaRenderTextureDescriptor textureDescriptor, out long byteCount)
        {
            byteCount = 0;
            var surfaceDescriptor = new RenderSurfaceDescriptor(Backend, textureDescriptor, 1);
            if (!RenderSurfaceDescriptorAccounting.TryResolveBytesPerPixel(surfaceDescriptor,
                    out var bytesPerPixel) ||
                textureDescriptor.Width <= 0 ||
                textureDescriptor.Height <= 0 ||
                textureDescriptor.Width > long.MaxValue / textureDescriptor.Height)
            {
                return false;
            }

            var pixels = (long)textureDescriptor.Width * textureDescriptor.Height;
            if (pixels > long.MaxValue / bytesPerPixel)
            {
                return false;
            }

            byteCount = pixels * bytesPerPixel;
            return byteCount > 0;
        }

        private static bool DescriptorsEqual(UnitySkiaRenderTextureDescriptor left,
            UnitySkiaRenderTextureDescriptor right)
        {
            return left.Width == right.Width &&
                   left.Height == right.Height &&
                   left.ColorSpace == right.ColorSpace &&
                   left.UseSrgbStorage == right.UseSrgbStorage &&
                   left.ClearBeforeDraw == right.ClearBeforeDraw &&
                   left.MsaaSamples == right.MsaaSamples &&
                   left.ResolveStrategy == right.ResolveStrategy &&
                   left.PreferredFormat == right.PreferredFormat &&
                   left.VulkanBackend == right.VulkanBackend;
        }

        private void RetireTarget(UnityTextureTarget target,
            RenderSurfaceBudgetLedger.RenderSurfaceBudgetLease lease)
        {
            counters.RecordRetirement();
            // Native cancellation must not wait behind a render event that Unity may never deliver.
            try
            {
                target.RetireNativeVulkanTarget();
            }
            catch
            {
                try
                {
                    target.Release();
                }
                catch
                {
                    // Keep the native retirement failure as the primary exception.
                }
                throw;
            }
            DeferReleaseAfterCurrentEvents(() =>
            {
                try
                {
                    target.Release();
                }
                finally
                {
                    lease.Dispose();
                }
            });
        }

        private static PendingRenderEvent AddPendingEvent(int graphicsBackend,
            int vulkanBackend,
            IntPtr submissionPtr,
            IntPtr commandsPtr,
            Texture texture,
            object[] resources,
            IDisposable[] ownedResources,
            UnitySkiaRenderTextureSurface owner)
        {
            EnsureLifetimePump();
            lock (PendingLock)
            {
                var pendingEvent = new PendingRenderEvent
                {
                    Serial = ++nextSerial,
                    GraphicsBackend = graphicsBackend,
                    VulkanBackend = vulkanBackend,
                    SubmissionPtr = submissionPtr,
                    CommandsPtr = commandsPtr,
                    Texture = texture,
                    Resources = resources,
                    OwnedResources = ownedResources,
                    Owner = owner
                };
                PendingEvents.Add(pendingEvent);
                return pendingEvent;
            }
        }

        private static void ScheduleRenderDrain(UnitySkiaGraphicsBackend backend,
            int vulkanBackend,
            IntPtr renderEventFunc,
            int firstRenderEventId,
            int secondRenderEventId)
        {
            if (renderEventFunc == IntPtr.Zero)
            {
                throw new InvalidOperationException("Milestro Unity render event callback is unavailable.");
            }

            if (firstRenderEventId < 0)
            {
                throw new InvalidOperationException("Milestro Unity render event id is unavailable.");
            }

            PendingRenderDrain? pendingDrain = null;
            var graphicsBackend = (int)backend;
            var routeKey = RenderRouteKey(graphicsBackend, vulkanBackend);
            lock (PendingLock)
            {
                if (PendingDrains.TryGetValue(routeKey, out var activeDrain))
                {
                    ReadDrainState(activeDrain.DrainPtr, out var queuePopped, out var completed);
                    if (queuePopped == 0 && completed == 0)
                    {
                        return;
                    }

                    PendingDrains.Remove(routeKey);
                    RetiringDrains.Add(activeDrain);
                }

                EnsureLifetimePump();
                var batchToken = backend == UnitySkiaGraphicsBackend.Vulkan &&
                                 vulkanBackend == (int)UnitySkiaVulkanBackend.Direct
                    ? NextDirectBatchToken()
                    : 0;
                ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderCreateDrain(graphicsBackend,
                    vulkanBackend,
                    batchToken,
                    out var drainPtr));
                pendingDrain = new PendingRenderDrain
                {
                    GraphicsBackend = graphicsBackend,
                    VulkanBackend = vulkanBackend,
                    BatchToken = batchToken,
                    DrainPtr = drainPtr,
                    RenderEventFunc = renderEventFunc,
                    FirstRenderEventId = firstRenderEventId,
                    SecondRenderEventId = secondRenderEventId
                };
                PendingDrains.Add(routeKey, pendingDrain);
            }

            try
            {
                IssueRenderDrain(pendingDrain);
            }
            catch
            {
                lock (PendingLock)
                {
                    if (PendingDrains.TryGetValue(routeKey, out var current) && current == pendingDrain)
                    {
                        PendingDrains.Remove(routeKey);
                    }
                    else
                    {
                        RetiringDrains.Remove(pendingDrain);
                    }
                }

                CancelUnissuedDrain(ref pendingDrain.DrainPtr);
                throw;
            }
        }

        private static ulong NextDirectBatchToken()
        {
            long token;
            do
            {
                token = Interlocked.Increment(ref nextDirectBatchToken) & int.MaxValue;
            } while (token == 0);
            return unchecked((ulong)token);
        }

        private static void IssueRenderDrain(PendingRenderDrain pendingDrain)
        {
            CommandBuffer? cmd = null;
            try
            {
                cmd = new CommandBuffer();
                cmd.name = "Milestro Queued Native Render Drain";
                cmd.IssuePluginEventAndData(pendingDrain.RenderEventFunc,
                    pendingDrain.FirstRenderEventId,
                    pendingDrain.DrainPtr);
                if (pendingDrain.SecondRenderEventId >= 0)
                {
                    cmd.IssuePluginEventAndData(pendingDrain.RenderEventFunc,
                        pendingDrain.SecondRenderEventId,
                        new IntPtr(unchecked((long)pendingDrain.BatchToken)));
                }
                Graphics.ExecuteCommandBuffer(cmd);
            }
            finally
            {
                cmd?.Release();
            }
        }

        private static void ScheduleVulkanLifetimeSweep(IntPtr renderEventFunc)
        {
            ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderGetVulkanRenderEventIds(
                (int)UnitySkiaVulkanBackend.StagingCopy,
                out var sweepEventId,
                out _));
            ScheduleRenderDrain(UnitySkiaGraphicsBackend.Vulkan,
                0,
                renderEventFunc,
                sweepEventId,
                -1);
        }

        private static void AddReusablePendingEvent(PendingRenderEvent pendingEvent,
            Texture texture,
            UnitySkiaRenderTextureSurface owner)
        {
            EnsureLifetimePump();
            lock (PendingLock)
            {
                if (pendingEvent.InUse)
                {
                    throw new InvalidOperationException("Milestro reusable render event slot is already pending.");
                }

                pendingEvent.Serial = ++nextSerial;
                pendingEvent.GraphicsBackend = (int)owner.Backend;
                pendingEvent.VulkanBackend = owner.Backend == UnitySkiaGraphicsBackend.Vulkan
                    ? (int)owner.VulkanBackend
                    : 0;
                pendingEvent.Texture = texture;
                pendingEvent.Owner = owner;
                pendingEvent.InUse = true;
                PendingEvents.Add(pendingEvent);
            }
        }

        private static void CancelPendingEvent(PendingRenderEvent pendingEvent)
        {
            var removed = false;
            lock (PendingLock)
            {
                removed = PendingEvents.Remove(pendingEvent);
            }

            if (removed)
            {
                pendingEvent.InUse = false;
                if (!pendingEvent.Reusable)
                {
                    FreeSubmission(pendingEvent.SubmissionPtr, pendingEvent.CommandsPtr);
                }

                pendingEvent.KeepAlive();
                pendingEvent.Texture = null;
                pendingEvent.Owner = null;
                pendingEvent.DisposeOwnedResources();
            }
        }

        private static void DeferReleaseAfterCurrentEvents(Action release)
        {
            CollectCompletedEvents();

            var runImmediately = false;
            lock (PendingLock)
            {
                var waitForSerial = nextSerial;
                if (!HasPendingEventAtOrBefore(waitForSerial))
                {
                    runImmediately = true;
                }
                else
                {
                    EnsureLifetimePump();
                    DeferredReleases.Add(new DeferredRelease
                    {
                        WaitForSerial = waitForSerial,
                        Release = release
                    });
                }
            }

            if (runImmediately)
            {
                release();
            }
        }

        private static void CollectCompletedEvents()
        {
            List<Action>? releases = null;
            List<PendingRenderDrain>? completedDrains = null;
            List<PendingRenderDrain>? drainsToReschedule = null;
            List<CompletedRenderEventNotification>? notifications = null;
            PendingRenderDrain? directDrainNeedingSweep = null;

            lock (PendingLock)
            {
                for (var i = PendingEvents.Count - 1; i >= 0; i--)
                {
                    var pendingEvent = PendingEvents[i];
                    if (Marshal.ReadInt32(pendingEvent.SubmissionPtr, CompletedOffset) == 0)
                    {
                        continue;
                    }

                    var completedStatus = CompletedStatus(pendingEvent.SubmissionPtr);
                    var owner = pendingEvent.Owner;
                    pendingEvent.InUse = false;
                    if (!pendingEvent.Reusable)
                    {
                        FreeSubmission(pendingEvent.SubmissionPtr, pendingEvent.CommandsPtr);
                    }

                    pendingEvent.KeepAlive();
                    pendingEvent.Texture = null;
                    pendingEvent.DisposeOwnedResources();
                    pendingEvent.Owner = null;
                    PendingEvents.RemoveAt(i);
                    if (owner != null)
                    {
                        if (notifications == null)
                        {
                            notifications = new List<CompletedRenderEventNotification>();
                        }
                        notifications.Add(new CompletedRenderEventNotification(owner, completedStatus));
                    }
                }

                foreach (var pendingDrain in PendingDrains.Values)
                {
                    ReadDrainState(pendingDrain.DrainPtr, out _, out var completed);
                    if (completed == 0)
                    {
                        continue;
                    }

                    ReleaseDrain(ref pendingDrain.DrainPtr);
                    if (completedDrains == null)
                    {
                        completedDrains = new List<PendingRenderDrain>();
                    }
                    completedDrains.Add(pendingDrain);
                    if (completed == 2 || HasPendingEventForRoute(pendingDrain.GraphicsBackend,
                            pendingDrain.VulkanBackend))
                    {
                        AddDrainToReschedule(ref drainsToReschedule, pendingDrain);
                    }
                }

                if (completedDrains != null)
                {
                    foreach (var pendingDrain in completedDrains)
                    {
                        PendingDrains.Remove(RenderRouteKey(pendingDrain.GraphicsBackend,
                            pendingDrain.VulkanBackend));
                    }
                }

                for (var i = RetiringDrains.Count - 1; i >= 0; i--)
                {
                    var retiringDrain = RetiringDrains[i];
                    ReadDrainState(retiringDrain.DrainPtr, out _, out var completed);
                    if (completed == 0)
                    {
                        continue;
                    }

                    ReleaseDrain(ref retiringDrain.DrainPtr);
                    RetiringDrains.RemoveAt(i);
                    var routeKey = RenderRouteKey(retiringDrain.GraphicsBackend, retiringDrain.VulkanBackend);
                    if (!PendingDrains.ContainsKey(routeKey) &&
                        (completed == 2 || HasPendingEventForRoute(retiringDrain.GraphicsBackend,
                            retiringDrain.VulkanBackend)))
                    {
                        AddDrainToReschedule(ref drainsToReschedule, retiringDrain);
                    }
                }

                if (!PendingDrains.ContainsKey(RenderRouteKey((int)UnitySkiaGraphicsBackend.Vulkan, 0)))
                {
                    foreach (var pendingDrain in PendingDrains.Values)
                    {
                        if (pendingDrain.GraphicsBackend == (int)UnitySkiaGraphicsBackend.Vulkan &&
                            pendingDrain.VulkanBackend == (int)UnitySkiaVulkanBackend.Direct)
                        {
                            directDrainNeedingSweep = pendingDrain;
                            break;
                        }
                    }

                    if (directDrainNeedingSweep == null)
                    {
                        for (var i = 0; i < RetiringDrains.Count; ++i)
                        {
                            var retiringDrain = RetiringDrains[i];
                            if (retiringDrain.GraphicsBackend == (int)UnitySkiaGraphicsBackend.Vulkan &&
                                retiringDrain.VulkanBackend == (int)UnitySkiaVulkanBackend.Direct)
                            {
                                directDrainNeedingSweep = retiringDrain;
                                break;
                            }
                        }
                    }
                }

                for (var i = DeferredReleases.Count - 1; i >= 0; i--)
                {
                    var deferredRelease = DeferredReleases[i];
                    if (HasPendingEventAtOrBefore(deferredRelease.WaitForSerial))
                    {
                        continue;
                    }

                    if (releases == null)
                    {
                        releases = new List<Action>();
                    }
                    releases.Add(deferredRelease.Release);
                    DeferredReleases.RemoveAt(i);
                }
            }

            if (drainsToReschedule != null)
            {
                foreach (var pendingDrain in drainsToReschedule)
                {
                    ScheduleRenderDrain((UnitySkiaGraphicsBackend)pendingDrain.GraphicsBackend,
                        pendingDrain.VulkanBackend,
                        pendingDrain.RenderEventFunc,
                        pendingDrain.FirstRenderEventId,
                        pendingDrain.SecondRenderEventId);
                }
            }

            if (directDrainNeedingSweep != null)
            {
                ScheduleVulkanLifetimeSweep(directDrainNeedingSweep.RenderEventFunc);
            }

            if (notifications != null)
            {
                for (var i = notifications.Count - 1; i >= 0; i--)
                {
                    var notification = notifications[i];
                    notification.Owner.NotifyRenderEventCompleted(notification.Status);
                }
            }

            if (releases == null)
            {
                return;
            }

            foreach (var release in releases)
            {
                release();
            }
        }

        private static void AbandonPendingLifetimeWorkForDeviceEpochChange()
        {
            PendingRenderEvent[] pendingEvents;
            PendingRenderDrain[] pendingDrains;
            Action[] deferredReleases;
            lock (PendingLock)
            {
                pendingEvents = PendingEvents.ToArray();
                PendingEvents.Clear();
                pendingDrains = new PendingRenderDrain[PendingDrains.Count + RetiringDrains.Count];
                PendingDrains.Values.CopyTo(pendingDrains, 0);
                RetiringDrains.CopyTo(pendingDrains, PendingDrains.Count);
                PendingDrains.Clear();
                RetiringDrains.Clear();
                deferredReleases = new Action[DeferredReleases.Count];
                for (var i = 0; i < DeferredReleases.Count; ++i)
                {
                    deferredReleases[i] = DeferredReleases[i].Release;
                }
                DeferredReleases.Clear();
            }

            var notifications = new List<CompletedRenderEventNotification>(pendingEvents.Length);
            foreach (var pendingEvent in pendingEvents)
            {
                var owner = pendingEvent.Owner;
                pendingEvent.InUse = false;
                if (!pendingEvent.Reusable)
                {
                    FreeSubmission(pendingEvent.SubmissionPtr, pendingEvent.CommandsPtr);
                }

                pendingEvent.KeepAlive();
                pendingEvent.Texture = null;
                pendingEvent.DisposeOwnedResources();
                pendingEvent.Owner = null;
                if (owner != null)
                {
                    notifications.Add(new CompletedRenderEventNotification(owner,
                        RenderSubmissionStatus.Failed));
                }
            }

            foreach (var pendingDrain in pendingDrains)
            {
                ReleaseDrain(ref pendingDrain.DrainPtr);
            }

            Exception? firstException = null;
            foreach (var release in deferredReleases)
            {
                try
                {
                    release();
                }
                catch (Exception exception)
                {
                    if (firstException == null)
                    {
                        firstException = exception;
                    }
                }
            }

            foreach (var notification in notifications)
            {
                try
                {
                    notification.Owner.NotifyRenderEventCompleted(notification.Status);
                }
                catch (Exception exception)
                {
                    if (firstException == null)
                    {
                        firstException = exception;
                    }
                }
            }

            if (firstException != null)
            {
                ExceptionDispatchInfo.Capture(firstException).Throw();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetForSubsystemRegistration()
        {
            CollectCompletedEvents();
#if UNITY_EDITOR
            EditorApplication.delayCall -= ExecuteQueuedEditorViewRepaint;
            editorViewRepaintQueued = false;
            if (!HasPendingLifetimeWork())
            {
                EditorApplication.update -= CollectCompletedEventsFromEditorPump;
                editorLifetimePumpRegistered = false;
            }
#endif
            if (lifetimePump != null)
            {
                var pumpGameObject = lifetimePump.gameObject;
                lifetimePump = null;
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(pumpGameObject);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(pumpGameObject);
                }
            }
        }

        internal static void CollectCompletedEventsFromPump()
        {
            CollectCompletedEvents();
        }

#if UNITY_EDITOR
        internal static void QueueEditorViewRepaint()
        {
            if (Application.isPlaying || editorViewRepaintQueued)
            {
                return;
            }

            editorViewRepaintQueued = true;
            EditorApplication.delayCall += ExecuteQueuedEditorViewRepaint;
        }

        private static void ExecuteQueuedEditorViewRepaint()
        {
            editorViewRepaintQueued = false;
            if (!Application.isPlaying)
            {
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            }
        }

        private static void CollectCompletedEventsFromEditorPump()
        {
            CollectCompletedEvents();
            if (HasPendingLifetimeWork())
            {
                return;
            }

            EditorApplication.update -= CollectCompletedEventsFromEditorPump;
            editorLifetimePumpRegistered = false;
        }
#endif

        private static bool HasPendingEventAtOrBefore(long serial)
        {
            foreach (var pendingEvent in PendingEvents)
            {
                if (pendingEvent.Serial <= serial)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasPendingLifetimeWork()
        {
            lock (PendingLock)
            {
                return PendingEvents.Count != 0 ||
                       PendingDrains.Count != 0 ||
                       RetiringDrains.Count != 0 ||
                       DeferredReleases.Count != 0;
            }
        }

        private static void AddDrainToReschedule(ref List<PendingRenderDrain>? drainsToReschedule,
            PendingRenderDrain candidate)
        {
            if (drainsToReschedule == null)
            {
                drainsToReschedule = new List<PendingRenderDrain> { candidate };
                return;
            }

            var candidateKey = RenderRouteKey(candidate.GraphicsBackend, candidate.VulkanBackend);
            for (var i = 0; i < drainsToReschedule.Count; ++i)
            {
                var existing = drainsToReschedule[i];
                if (RenderRouteKey(existing.GraphicsBackend, existing.VulkanBackend) == candidateKey)
                {
                    return;
                }
            }

            drainsToReschedule.Add(candidate);
        }

        private static void ReadDrainState(IntPtr drainPtr, out int queuePopped, out int completed)
        {
            if (drainPtr == IntPtr.Zero)
            {
                queuePopped = 1;
                completed = 1;
                return;
            }

            ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderGetDrainState(drainPtr, out queuePopped, out completed));
        }

        private static void ReleaseDrain(ref IntPtr drainPtr)
        {
            if (drainPtr == IntPtr.Zero)
            {
                return;
            }

            ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderReleaseDrain(ref drainPtr));
        }

        private static void CancelUnissuedDrain(ref IntPtr drainPtr)
        {
            if (drainPtr == IntPtr.Zero)
            {
                return;
            }

            ExitCodeUtil.ThrowIfFailed(BindingC.UnityRenderCancelUnissuedDrain(ref drainPtr));
        }

        private static bool HasPendingEventForRoute(int graphicsBackend, int vulkanBackend)
        {
            foreach (var pendingEvent in PendingEvents)
            {
                if (pendingEvent.GraphicsBackend == graphicsBackend &&
                    pendingEvent.VulkanBackend == vulkanBackend)
                {
                    return true;
                }
            }

            return false;
        }

        private static long RenderRouteKey(int graphicsBackend, int vulkanBackend)
        {
            return ((long)(uint)graphicsBackend << 32) | (uint)vulkanBackend;
        }

        private static RenderSubmissionStatus CompletedStatus(IntPtr submissionPtr)
        {
            var rawStatus = Marshal.ReadInt32(submissionPtr, CompletedOffset);
            if (rawStatus == (int)RenderSubmissionStatus.Pending)
            {
                return RenderSubmissionStatus.Drawn;
            }

            if (rawStatus == (int)RenderSubmissionStatus.Drawn)
            {
                return RenderSubmissionStatus.Drawn;
            }

            if (rawStatus == (int)RenderSubmissionStatus.Skipped)
            {
                return RenderSubmissionStatus.Skipped;
            }

            return RenderSubmissionStatus.Failed;
        }

        private void NotifyRenderEventCompleted(RenderSubmissionStatus status)
        {
            if (disposed)
            {
                return;
            }

            RenderEventCompleted?.Invoke(status);
        }

        private static void EnsurePendingEventCapacity(int additionalSlots)
        {
            lock (PendingLock)
            {
                var targetCapacity = PendingEvents.Capacity + Math.Max(0, additionalSlots);
                if (PendingEvents.Capacity < targetCapacity)
                {
                    PendingEvents.Capacity = targetCapacity;
                }
            }
        }

        private static void EnsureLifetimePump()
        {
#if UNITY_EDITOR
            if (Application.isEditor)
            {
                if (!editorLifetimePumpRegistered)
                {
                    EditorApplication.update += CollectCompletedEventsFromEditorPump;
                    editorLifetimePumpRegistered = true;
                }
                return;
            }
#endif

            if (lifetimePump != null || !Application.isPlaying)
            {
                return;
            }

            var gameObject = new GameObject("Milestro Render Event Lifetime Pump")
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            UnityEngine.Object.DontDestroyOnLoad(gameObject);
            lifetimePump = gameObject.AddComponent<MilestroRenderEventLifetimePump>();
        }

        private static void ReleaseRenderTexture(RenderTexture renderTexture)
        {
            renderTexture.Release();
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(renderTexture);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(renderTexture);
            }
        }

        private static void ReleaseD3D12Texture(Texture? texture, IntPtr nativeTexture)
        {
            DestroyD3D12ExternalTextureHandle(nativeTexture);

            if (texture == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(texture);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }
    }
}
