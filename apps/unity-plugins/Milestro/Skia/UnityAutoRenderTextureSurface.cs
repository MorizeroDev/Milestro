using System;
using Milestro.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace Milestro.Skia
{
    public sealed class UnityAutoRenderTextureSurface : IDisposable
    {
        private static ulong cachedDeviceEpoch;
        private static int cachedDeviceEpochFrame = int.MinValue;
        private readonly UnitySkiaRenderTextureSurface surface;

        public UnitySkiaGraphicsBackend Backend => surface.Backend;
        public UnitySkiaVulkanBackend VulkanBackend => surface.VulkanBackend;
        public UnityEngine.ColorSpace ColorSpace => surface.ColorSpace;
        public bool UseSrgbStorage => surface.UseSrgbStorage;

        public Rect DisplayUvRect => surface.DisplayUvRect;
        public Texture? Texture => surface.Texture;
        public RenderTexture? RenderTexture => surface.RenderTexture;

        internal event Action<UnitySkiaRenderTextureSurface.RenderSubmissionStatus> RenderEventCompleted
        {
            add => surface.RenderEventCompleted += value;
            remove => surface.RenderEventCompleted -= value;
        }

        public int Width => surface.Width;
        public int Height => surface.Height;
        internal float EffectiveRasterScale => surface.EffectiveRasterScale;
        internal ulong DeviceEpoch => surface.DeviceEpoch;
        internal RenderSurfaceCounterSnapshot CounterSnapshot => surface.CounterSnapshot;
        internal RenderSurfaceDiagnosticsSnapshot DiagnosticsSnapshot => surface.DiagnosticsSnapshot;

        public UnityAutoRenderTextureSurface(int width, int height)
        {
            surface = new UnitySkiaRenderTextureSurface(SelectBackendForCurrentGraphicsDevice(), width, height);
        }

        public UnityAutoRenderTextureSurface(int width, int height, bool srgb)
        {
            surface = new UnitySkiaRenderTextureSurface(SelectBackendForCurrentGraphicsDevice(), width, height, srgb);
        }

        public UnityAutoRenderTextureSurface(int width, int height, UnityEngine.ColorSpace colorSpace)
        {
            surface = new UnitySkiaRenderTextureSurface(SelectBackendForCurrentGraphicsDevice(), width, height, colorSpace);
        }

        public UnityAutoRenderTextureSurface(UnitySkiaRenderTextureDescriptor descriptor)
        {
            surface = new UnitySkiaRenderTextureSurface(SelectBackendForCurrentGraphicsDevice(), descriptor);
        }

        private UnityAutoRenderTextureSurface(UnitySkiaRenderTextureSurface surface)
        {
            this.surface = surface;
        }

        internal static bool TryCreate(RenderSurfaceCandidate candidate,
            UnityEngine.ColorSpace colorSpace,
            RenderSurfaceConfiguration configuration,
            out UnityAutoRenderTextureSurface? surface,
            out RenderSurfaceFailureReason failureReason)
        {
            surface = null;
            if (!UnitySkiaRenderTextureSurface.TryCreate(SelectBackendForCurrentGraphicsDevice(),
                    candidate,
                    colorSpace,
                    configuration,
                    out var skiaSurface,
                    out failureReason))
            {
                return false;
            }

            surface = new UnityAutoRenderTextureSurface(skiaSurface!);
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetForSubsystemRegistration()
        {
            cachedDeviceEpoch = 0;
            cachedDeviceEpochFrame = int.MinValue;
        }

        internal static ulong ReadCurrentDeviceEpoch()
        {
            var frame = Time.frameCount;
            if (cachedDeviceEpochFrame == frame)
            {
                return cachedDeviceEpoch;
            }

            var deviceEpoch = UnitySkiaRenderTextureSurface.ReadCurrentDeviceEpoch();
            cachedDeviceEpoch = deviceEpoch;
            cachedDeviceEpochFrame = frame;
            return deviceEpoch;
        }

        public static UnitySkiaGraphicsBackend SelectBackendForCurrentGraphicsDevice()
        {
            switch (SystemInfo.graphicsDeviceType)
            {
                case GraphicsDeviceType.Metal:
                    return UnitySkiaGraphicsBackend.Metal;
                case GraphicsDeviceType.Direct3D12:
                    return UnitySkiaGraphicsBackend.Direct3D12;
                case GraphicsDeviceType.Direct3D11:
                    return UnitySkiaGraphicsBackend.Direct3D11;
                case GraphicsDeviceType.Vulkan:
                    return UnitySkiaGraphicsBackend.Vulkan;
                case GraphicsDeviceType.OpenGLES3:
                    return UnitySkiaGraphicsBackend.OpenGLES;
                case GraphicsDeviceType.OpenGLCore:
                    return UnitySkiaGraphicsBackend.OpenGL;
                default:
                    throw new NotSupportedException(
                        "Milestro automatic RenderTexture surface supports Metal, Direct3D12, Direct3D11, Vulkan, OpenGLES3, and OpenGLCore. Current Unity graphics device is " +
                        SystemInfo.graphicsDeviceType + ".");
            }
        }

        public void Resize(int width, int height)
        {
            surface.Resize(width, height);
        }

        internal bool TryResize(RenderSurfaceCandidate candidate,
            RenderSurfaceConfiguration configuration,
            out RenderSurfaceFailureReason failureReason)
        {
            return surface.TryResize(candidate, configuration, out failureReason);
        }

        internal bool TryResize(RenderSurfaceCandidate candidate,
            UnityEngine.ColorSpace colorSpace,
            RenderSurfaceConfiguration configuration,
            out RenderSurfaceFailureReason failureReason)
        {
            return surface.TryResize(candidate, colorSpace, configuration, out failureReason);
        }

        public void DisposeResourceAfterPendingDraws(IDisposable resource)
        {
            surface.DisposeResourceAfterPendingDraws(resource);
        }

        public void Submit(UnitySkiaRenderCommandList commands, bool clearBeforeDraw = true)
        {
            surface.Submit(commands, clearBeforeDraw);
        }

        public bool TrySubmit(UnitySkiaRenderCommandList commands, bool clearBeforeDraw = true)
        {
            return surface.TrySubmit(commands, clearBeforeDraw);
        }

        internal bool TrySubmitTextLabelNoAlloc(UnitySkiaRenderTextureSurface.TextLabelNoAllocSubmission submission,
            Vector2 baseline,
            bool drawText,
            bool clearBeforeDraw = true)
        {
            return surface.TrySubmitTextLabelNoAlloc(submission, baseline, drawText, clearBeforeDraw);
        }

        public void Dispose()
        {
            surface.Dispose();
        }
    }
}
