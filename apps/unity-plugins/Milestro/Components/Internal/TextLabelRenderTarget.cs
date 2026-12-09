using System;
using System.Collections.Generic;
using System.Text;
using Milestro.Model;
using Milestro.Configuration;
using Milestro.Skia;
using Milestro.Util;
using UnityEngine;
using SkFont = Milestro.Skia.Font;

namespace Milestro.Components.Internal
{
    internal sealed class TextLabelRenderTarget : IDisposable
    {
        private static readonly Rect DefaultUvRect = new Rect(0f, 0f, 1f, 1f);

        private readonly UnitySkiaRenderCommandList reusableCommands = new UnitySkiaRenderCommandList();
        private readonly List<ReusableTextDrawSnapshot> fastSnapshots = new List<ReusableTextDrawSnapshot>(2);
        private ManagedRenderTextureSurface? surface;
        private Color32 fastSnapshotColor;
        private int inFlightSubmissions;
        private SkFont? font;
        private string resolvedFontFamily = "";
        private int resolvedFontWeight = FontWeight.Normal;
        private float resolvedFontSize = 16f;
        private bool resolvedFallbackToSystemFont = true;
        private bool styleChanged = true;
        private bool paintChanged = true;
        private bool noAllocMode;
        private bool noAllocCapacityConfigured;
        private bool noAllocTextChanged;
        private int noAllocTextLength;
        private int noAllocCapacity;
        private Color32 noAllocTextColor;
        private UnitySkiaRenderTextureSurface.TextLabelNoAllocSubmission? retiredNoAllocSubmission;
        private UnitySkiaRenderTextureSurface.TextLabelNoAllocSubmission? noAllocSubmission;
        private long outputVersion;
        internal TextPipelineFreshness Freshness;
        private long visualVersion;
        private Texture? visibleTexture;
        private Rect visibleUvRect = DefaultUvRect;
        private Vector2Int logicalSizePixels = Vector2Int.one;
        private TextLabelGlyphMeshOutput? glyphMeshOutput;
        private GlyphLayoutSnapshot? glyphLayout;
        private readonly TextGlyphMeshRun[] glyphMeshRuns = new TextGlyphMeshRun[1];
        private ReusableTextDrawSnapshot? glyphTextSnapshot;
        private string? glyphText;
        private float glyphRasterScale;
        private bool observedGlyphMeshEnabled;
        private int observedGlyphAtlasSize;
        private int observedGlyphLimit;
        private int observedGlyphPages;
        private Vector2Int glyphLogicalSize;

        internal TextLabelGlyphMeshOutput? GlyphMeshOutput => glyphMeshOutput;
        internal bool UsesManagedStringText => !noAllocMode;
        private bool GlyphMeshConfigurationChanged =>
            observedGlyphMeshEnabled != (MilestroConfiguration.Configuration?.RenderSurface?.EnableTextGlyphMesh ?? false) ||
            observedGlyphAtlasSize != (MilestroConfiguration.Configuration?.RenderSurface?.GlyphAtlasPageSize ?? 0) ||
            observedGlyphLimit != (MilestroConfiguration.Configuration?.RenderSurface?.MaxTextGlyphMeshGlyphs ?? 0) ||
            observedGlyphPages != (MilestroConfiguration.Configuration?.RenderSurface?.MaxGlyphAtlasPages ?? 0);

        public Texture? OutputTexture => glyphMeshOutput?.Output.Texture ?? surface?.Texture;
        public Rect OutputUvRect => glyphMeshOutput != null ? DefaultUvRect : surface?.DisplayUvRect ?? DefaultUvRect;
        public int OutputWidth => glyphMeshOutput != null ? logicalSizePixels.x : surface?.Width ?? 0;
        public int OutputHeight => glyphMeshOutput != null ? logicalSizePixels.y : surface?.Height ?? 0;
        public bool HasOutput => glyphMeshOutput?.IsValid == true || (surface?.HasPresentableOutput ?? false);
        public long OutputVersion => outputVersion;
        public long VisualVersion => visualVersion;
        internal bool HasPendingWork => !HasOutput || GlyphMeshConfigurationChanged ||
                                        styleChanged ||
                                        paintChanged ||
                                        noAllocMode && noAllocTextChanged;

        public event Action<UnitySkiaRenderTextureSurface.RenderSubmissionStatus>? RenderEventCompleted;
        public event Action? SurfaceLost;

        public void MarkPropertiesChanged()
        {
            styleChanged = true;
            paintChanged = true;
        }

        public void MarkPaintChanged()
        {
            paintChanged = true;
        }

        public bool UseManagedStringText()
        {
            var wasNoAllocMode = noAllocMode || noAllocCapacityConfigured || noAllocSubmission != null ||
                                 retiredNoAllocSubmission != null;
            noAllocMode = false;
            noAllocCapacityConfigured = false;
            noAllocTextChanged = false;
            noAllocTextLength = 0;
            noAllocCapacity = 0;
            DisposeNoAllocSubmission();
            DisposeNoAllocSubmission(ref retiredNoAllocSubmission);
            return wasNoAllocMode;
        }

        public void EnsureNoAllocCapacity(int capacity)
        {
            if (capacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity));
            }

            ClearGlyphMesh();
            DisposeFastSnapshot();
            noAllocMode = true;
            noAllocCapacityConfigured = true;
            if (capacity <= noAllocCapacity)
            {
                if (noAllocSubmission == null)
                {
                    paintChanged = true;
                }

                return;
            }

            noAllocCapacity = capacity;
            paintChanged = true;
        }

        public bool SetTextUtf8NoAlloc(Vector2Int sizePixels,
            ColorSpace colorSpace,
            TextLabelRenderTargetSettings settings,
            bool useScreenSpaceRasterization,
            float desiredRasterScale,
            UnityEngine.Object? logContext,
            byte[] buffer,
            int offset,
            int length)
        {
            ThrowIfNoAllocRangeInvalid(buffer, offset, length);
            ClearGlyphMesh();
            noAllocMode = true;
            EnsureNoAllocCapacityForText(buffer, offset, length);
            noAllocTextLength = length;
            noAllocTextChanged = true;

            logicalSizePixels = NormalizeSize(sizePixels);
            var surfaceReady = EnsureSurface(logicalSizePixels,
                colorSpace,
                useScreenSpaceRasterization,
                desiredRasterScale,
                logContext,
                out var surfaceChanged);
            var needsDraw = surfaceChanged;
            needsDraw |= EnsureFont(settings);
            needsDraw |= paintChanged;
            needsDraw |= noAllocTextChanged;

            if (font != null)
            {
                EnsureNoAllocSubmission(settings.TextColor);
                noAllocSubmission!.UpdateText(buffer, offset, length);
            }

            if (!surfaceReady)
            {
                styleChanged = false;
                paintChanged = true;
                return false;
            }

            return RebuildNoAlloc(settings, needsDraw);
        }

        public bool Rebuild(Vector2Int sizePixels,
            ColorSpace colorSpace,
            TextLabelRenderTargetSettings settings,
            bool useScreenSpaceRasterization,
            float desiredRasterScale,
            UnityEngine.Object? logContext,
            bool allowGlyphMesh = false)
        {
            using var measurement = TextPipelineDiagnostics.Measure(TextPipelineStage.TextLabelPreparation);
            Freshness.Prepare();
            TextPipelineDiagnostics.Record(TextPipelineCounter.TextLabelPreparations);
            var profiling = TextLabelPipelineProfiler.Enabled;
            long phaseStart = 0;
            if (profiling)
            {
                TextLabelPipelineProfiler.RebuildCalls++;
            }

            logicalSizePixels = NormalizeSize(sizePixels);
            settings = ResolveAutoFontSizeSettings(settings);
            var fontChanged = EnsureFont(settings);
            var configuration = MilestroConfiguration.Configuration?.RenderSurface;
            var configurationChanged = GlyphMeshConfigurationChanged;
            observedGlyphMeshEnabled = configuration?.EnableTextGlyphMesh ?? false;
            observedGlyphAtlasSize = configuration?.GlyphAtlasPageSize ?? 0;
            observedGlyphLimit = configuration?.MaxTextGlyphMeshGlyphs ?? 0;
            observedGlyphPages = configuration?.MaxGlyphAtlasPages ?? 0;
            if (allowGlyphMesh && !noAllocMode && observedGlyphMeshEnabled &&
                TryRebuildGlyphMesh(settings, fontChanged, configurationChanged,
                    useScreenSpaceRasterization ? desiredRasterScale : 1f))
            {
                return true;
            }
            var hadGlyphMesh = glyphMeshOutput != null;
            ClearGlyphMesh();
            paintChanged |= hadGlyphMesh;
            if (profiling)
            {
                phaseStart = TextLabelPipelineProfiler.Timestamp;
            }

            var surfaceReady = EnsureSurface(logicalSizePixels,
                colorSpace,
                useScreenSpaceRasterization,
                desiredRasterScale,
                logContext,
                out var surfaceChanged);
            if (profiling)
            {
                TextLabelPipelineProfiler.EnsureSurfaceMs += TextLabelPipelineProfiler.ElapsedMs(phaseStart);
                phaseStart = TextLabelPipelineProfiler.Timestamp;
            }

            var needsDraw = surfaceChanged;
            needsDraw |= fontChanged;
            if (profiling)
            {
                TextLabelPipelineProfiler.EnsureFontMs += TextLabelPipelineProfiler.ElapsedMs(phaseStart);
            }

            needsDraw |= paintChanged;
            needsDraw |= noAllocMode && noAllocTextChanged;
            if (!needsDraw)
            {
                if (profiling)
                {
                    TextLabelPipelineProfiler.RebuildSkippedNoDraw++;
                }

                return true;
            }

            if (!surfaceReady)
            {
                styleChanged = false;
                paintChanged = true;
                return false;
            }

            if (noAllocMode)
            {
                return RebuildNoAlloc(settings, needsDraw);
            }

            if (surface != null && surface.SupportsTextLabelFastSubmit)
            {
                return RebuildFastManaged(settings, fontChanged);
            }

            if (profiling)
            {
                phaseStart = TextLabelPipelineProfiler.Timestamp;
            }

            var commands = BuildRenderCommands(settings);
            if (profiling)
            {
                TextLabelPipelineProfiler.BuildCommandsMs += TextLabelPipelineProfiler.ElapsedMs(phaseStart);
                phaseStart = TextLabelPipelineProfiler.Timestamp;
            }

            if (!TrySubmit(commands))
            {
                paintChanged = true;
                return false;
            }

            if (profiling)
            {
                TextLabelPipelineProfiler.TrySubmitMs += TextLabelPipelineProfiler.ElapsedMs(phaseStart);
            }

            styleChanged = false;
            paintChanged = false;
            return true;
        }

        public void Dispose()
        {
            ClearGlyphMesh();
            DisposeFastSnapshot();
            DisposeFont();
            DisposeNoAllocSubmission();
            DisposeNoAllocSubmission(ref retiredNoAllocSubmission);
            DisposeSurface();
            styleChanged = true;
            paintChanged = true;
            noAllocMode = false;
            noAllocTextChanged = false;
            noAllocTextLength = 0;
            noAllocCapacity = 0;
            noAllocCapacityConfigured = false;
            logicalSizePixels = Vector2Int.one;
            MarkOutputChanged();
        }

        private bool TryRebuildGlyphMesh(TextLabelRenderTargetSettings settings, bool fontChanged,
            bool configurationChanged, float rasterScale)
        {
            if (font == null || !FloatUtil.IsFinite(rasterScale) || rasterScale <= 0f ||
                settings.Text.Length > observedGlyphLimit)
            {
                return false;
            }
            if (glyphMeshOutput?.IsValid == true && !styleChanged && !paintChanged &&
                !configurationChanged && glyphLogicalSize == logicalSizePixels &&
                glyphRasterScale.Equals(rasterScale))
            {
                return true;
            }

            if (glyphLayout?.IsValid != true || fontChanged || glyphText != settings.Text)
            {
                var byteCount = Encoding.UTF8.GetByteCount(settings.Text);
                if (glyphTextSnapshot == null || fontChanged || glyphTextSnapshot.Capacity < byteCount)
                {
                    glyphTextSnapshot?.Dispose();
                    glyphTextSnapshot = new ReusableTextDrawSnapshot(font, Math.Max(64, byteCount), Color.white);
                }
                if (byteCount <= 512)
                {
                    Span<byte> buffer = stackalloc byte[512];
                    var written = Encoding.UTF8.GetBytes(settings.Text.AsSpan(), buffer);
                    glyphTextSnapshot.UpdateText(buffer.Slice(0, written));
                }
                else
                {
                    var bytes = Encoding.UTF8.GetBytes(settings.Text);
                    glyphTextSnapshot.UpdateText(bytes, 0, bytes.Length);
                }
                glyphLayout ??= new GlyphLayoutSnapshot();
                if (!glyphLayout.RefreshAtlasView(glyphTextSnapshot)) { return false; }
                glyphText = settings.Text;
            }
            if (glyphLayout?.IsValid != true || glyphTextSnapshot == null)
            {
                return false;
            }

            var baseline = ResolveBaseline(settings, glyphTextSnapshot.MeasureTextBoundsAndAdvance());
            glyphMeshRuns[0] = new TextGlyphMeshRun(glyphLayout, baseline, 1f, settings.TextColor);
            if (!TextGlyphAtlas.TryBuild(glyphMeshRuns, rasterScale, logicalSizePixels,
                    new Rect(0, 0, logicalSizePixels.x, logicalSizePixels.y), out var next))
            {
                return false;
            }

            glyphMeshOutput?.Dispose();
            glyphMeshOutput = new TextLabelGlyphMeshOutput(next!);
            glyphRasterScale = rasterScale;
            glyphLogicalSize = logicalSizePixels;
            DisposeFastSnapshot();
            DisposeSurface();
            styleChanged = false;
            paintChanged = false;
            MarkOutputChanged();
            Freshness.Accept();
            Freshness.Complete(Time.frameCount);
            RenderEventCompleted?.Invoke(UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn);
            return true;
        }

        private void ClearGlyphMesh()
        {
            glyphMeshRuns[0] = default;
            glyphMeshOutput?.Dispose();
            glyphMeshOutput = null;
            glyphLayout?.Dispose();
            glyphLayout = null;
            glyphTextSnapshot?.Dispose();
            glyphTextSnapshot = null;
            glyphText = null;
        }

        private bool EnsureSurface(Vector2Int sizePixels,
            ColorSpace colorSpace,
            bool useScreenSpaceRasterization,
            float desiredRasterScale,
            UnityEngine.Object? logContext,
            out bool changed)
        {
            sizePixels = NormalizeSize(sizePixels);
            var currentSurface = surface;
            if (currentSurface == null)
            {
                currentSurface = new ManagedRenderTextureSurface();
                SetSurface(currentSurface);
            }

            currentSurface.AllowAtlas = !noAllocMode;
            var ready = useScreenSpaceRasterization
                ? currentSurface.TryEnsureScreenSpace(sizePixels,
                    desiredRasterScale,
                    colorSpace,
                    logContext,
                    out changed)
                : currentSurface.EnsureExact(sizePixels, colorSpace, out changed);
            if (changed)
            {
                inFlightSubmissions = 0;
                Freshness.DiscardAllPending();
                MarkOutputChanged();
            }

            return ready;
        }

        private TextLabelRenderTargetSettings ResolveAutoFontSizeSettings(TextLabelRenderTargetSettings settings)
        {
            if (settings.Sizing.HasValue)
            {
                var effectiveFontSize = settings.Sizing.Value.EffectiveFontSize;
                return Mathf.Approximately(effectiveFontSize, settings.FontSize)
                    ? settings
                    : settings.WithFontSize(effectiveFontSize);
            }

            if (!settings.AutoFontSize || noAllocMode || settings.Text.Length == 0)
            {
                return settings;
            }

            EnsureFont(settings);
            if (font == null)
            {
                return settings;
            }

            var measurement = font.MeasureText(settings.Text);
            var availableWidth = logicalSizePixels.x - settings.RectOffsetLeft - settings.RectOffsetRight;
            var availableHeight = logicalSizePixels.y - settings.RectOffsetTop - settings.RectOffsetBottom;
            var scale = TextAutoFontSizeScale.Resolve(MeasureContentWidth(measurement),
                MeasureContentHeight(measurement),
                availableWidth,
                availableHeight,
                settings.FontSize,
                settings.MinSize,
                settings.MaxSize);
            if (Mathf.Approximately(scale, 1f))
            {
                return settings;
            }

            return settings.WithFontSize(settings.FontSize * scale);
        }

        private bool EnsureFont(TextLabelRenderTargetSettings settings)
        {
            using var profilerScope = TextLabelPipelineProfiler.Enabled
                ? TextLabelPipelineProfiler.EnsureFontMarker.Auto()
                : default;
            var nextFontSize = NormalizeFontSize(settings.FontSize);
            var needsResolve = font == null ||
                               resolvedFontFamily != settings.FontFamily ||
                               resolvedFontWeight != settings.FontWeight ||
                               !Mathf.Approximately(resolvedFontSize, nextFontSize) ||
                               resolvedFallbackToSystemFont != settings.FallbackToSystemFont;
            if (!needsResolve)
            {
                return false;
            }

            DisposeFont();
            DisposeNoAllocSubmission(ref retiredNoAllocSubmission);
            retiredNoAllocSubmission = noAllocSubmission;
            noAllocSubmission = null;
            font = FontRegistry.ResolveFont(settings.FontFamily,
                settings.FontWeight,
                nextFontSize,
                settings.FallbackToSystemFont);
            resolvedFontFamily = settings.FontFamily;
            resolvedFontWeight = settings.FontWeight;
            resolvedFontSize = nextFontSize;
            resolvedFallbackToSystemFont = settings.FallbackToSystemFont;
            return true;
        }

        private bool RebuildNoAlloc(TextLabelRenderTargetSettings settings, bool needsDraw)
        {
            if (font == null)
            {
                if (!TrySubmit(new UnitySkiaRenderCommandList()))
                {
                    paintChanged = true;
                    return false;
                }

                styleChanged = false;
                paintChanged = false;
                noAllocTextChanged = false;
                return true;
            }

            EnsureNoAllocSubmission(settings.TextColor);
            if (!needsDraw && !noAllocTextChanged)
            {
                return true;
            }

            if (noAllocTextLength == 0)
            {
                if (!TrySubmitNoAlloc(noAllocSubmission!, Vector2.zero, false))
                {
                    paintChanged = true;
                    return false;
                }

                styleChanged = false;
                paintChanged = false;
                noAllocTextChanged = false;
                return true;
            }

            var measurement = noAllocSubmission!.MeasureText();
            var baseline = ResolveBaseline(settings, measurement);

            if (!TrySubmitNoAlloc(noAllocSubmission, baseline))
            {
                paintChanged = true;
                return false;
            }

            styleChanged = false;
            paintChanged = false;
            noAllocTextChanged = false;
            return true;
        }

        private void EnsureNoAllocSubmission(Color32 textColor)
        {
            if (font == null)
            {
                return;
            }

            if (noAllocSubmission != null &&
                noAllocSubmission.Capacity == noAllocCapacity &&
                ColorsEqual(noAllocTextColor, textColor))
            {
                return;
            }

            var oldSubmission = noAllocSubmission ?? retiredNoAllocSubmission;
            noAllocSubmission = new UnitySkiaRenderTextureSurface.TextLabelNoAllocSubmission(font,
                noAllocCapacity,
                textColor);
            noAllocTextColor = textColor;
            if (oldSubmission != null)
            {
                noAllocSubmission.CopyTextFrom(oldSubmission);
                RetireNoAllocSubmission(oldSubmission);
                if (oldSubmission == retiredNoAllocSubmission)
                {
                    retiredNoAllocSubmission = null;
                }
            }
        }

        private bool RebuildFastManaged(TextLabelRenderTargetSettings settings, bool fontChanged)
        {
            var profiling = TextLabelPipelineProfiler.Enabled;
            using var profilerScope = profiling
                ? TextLabelPipelineProfiler.RebuildFastManagedMarker.Auto()
                : default;
            var phaseStart = profiling ? TextLabelPipelineProfiler.Timestamp : 0;

            var text = settings.Text;
            if (font == null || text.Length == 0)
            {
                if (!surface!.TrySubmitEmptyFast(out var replacedEmptyPending))
                {
                    paintChanged = true;
                    return false;
                }

                if (!replacedEmptyPending || inFlightSubmissions == 0)
                {
                    ++inFlightSubmissions;
                }
                Freshness.Accept(true, replacedEmptyPending);
                MarkOutputChanged();
                styleChanged = false;
                paintChanged = false;
                return true;
            }

            if (!surface!.CanSubmitTextLabelFast())
            {
                Freshness.Defer();
                paintChanged = true;
                return false;
            }

            var byteCount = Encoding.UTF8.GetByteCount(text);
            ReusableTextDrawSnapshot snapshot;
            using (profiling ? TextLabelPipelineProfiler.EnsureSnapshotMarker.Auto() : default)
            {
                snapshot = AcquireFastSnapshot(settings, fontChanged, byteCount);
            }
            if (profiling)
            {
                TextLabelPipelineProfiler.EnsureSnapshotMs += TextLabelPipelineProfiler.ElapsedMs(phaseStart);
                phaseStart = TextLabelPipelineProfiler.Timestamp;
            }
            using (profiling ? TextLabelPipelineProfiler.EncodeUpdateTextMarker.Auto() : default)
            {
                if (byteCount <= 512)
                {
                    Span<byte> buffer = stackalloc byte[512];
                    var written = Encoding.UTF8.GetBytes(text.AsSpan(), buffer);
                    snapshot.UpdateText(buffer.Slice(0, written));
                }
                else
                {
                    var payload = Encoding.UTF8.GetBytes(text);
                    snapshot.UpdateText(payload, 0, payload.Length);
                }
            }
            if (profiling)
            {
                TextLabelPipelineProfiler.EncodeUpdateTextMs += TextLabelPipelineProfiler.ElapsedMs(phaseStart);
                phaseStart = TextLabelPipelineProfiler.Timestamp;
            }

            FontTextMeasurement measurement;
            using (profiling ? TextLabelPipelineProfiler.MeasureTextMarker.Auto() : default)
            {
                measurement = snapshot.MeasureText();
            }
            if (profiling)
            {
                TextLabelPipelineProfiler.FastPathCalls++;
                TextLabelPipelineProfiler.MeasureTextMs += TextLabelPipelineProfiler.ElapsedMs(phaseStart);
                phaseStart = TextLabelPipelineProfiler.Timestamp;
            }

            var baseline = ResolveBaseline(settings, measurement);
            bool submitted;
            bool replacedFastPending;
            using (profiling ? TextLabelPipelineProfiler.SubmitFastMarker.Auto() : default)
            {
                submitted = surface!.TrySubmitTextLabelFast(snapshot, baseline, out replacedFastPending);
            }
            if (!submitted)
            {
                paintChanged = true;
                return false;
            }

            if (!replacedFastPending || inFlightSubmissions == 0)
            {
                ++inFlightSubmissions;
            }
            Freshness.Accept(true, replacedFastPending);
            MarkOutputChanged();
            if (profiling)
            {
                TextLabelPipelineProfiler.TrySubmitMs += TextLabelPipelineProfiler.ElapsedMs(phaseStart);
            }

            styleChanged = false;
            paintChanged = false;
            return true;
        }

        private ReusableTextDrawSnapshot AcquireFastSnapshot(TextLabelRenderTargetSettings settings,
            bool fontChanged,
            int textByteCount)
        {
            var color = (Color32)settings.TextColor;
            if (fontChanged || (fastSnapshots.Count > 0 && !ColorsEqual(fastSnapshotColor, color)))
            {
                DisposeFastSnapshot();
            }

            fastSnapshotColor = color;
            for (var i = 0; i < fastSnapshots.Count; ++i)
            {
                var existing = fastSnapshots[i];
                if (existing.AtlasInFlightCount != 0)
                {
                    continue;
                }

                if (existing.Capacity >= textByteCount)
                {
                    return existing;
                }

                fastSnapshots.RemoveAt(i);
                DisposeSnapshotAfterPendingDraws(existing);
                break;
            }

            var capacity = Math.Max(64, Mathf.NextPowerOfTwo(Math.Max(1, textByteCount)));
            var created = new ReusableTextDrawSnapshot(font!, capacity, color);
            fastSnapshots.Add(created);
            return created;
        }

        private void DisposeFastSnapshot()
        {
            if (fastSnapshots.Count == 0)
            {
                return;
            }

            for (var i = 0; i < fastSnapshots.Count; ++i)
            {
                DisposeSnapshotAfterPendingDraws(fastSnapshots[i]);
            }
            fastSnapshots.Clear();
        }

        private void DisposeSnapshotAfterPendingDraws(ReusableTextDrawSnapshot snapshot)
        {
            if (surface != null)
            {
                surface.DisposeResourceAfterPendingDraws(snapshot);
            }
            else
            {
                snapshot.Dispose();
            }
        }

        private UnitySkiaRenderCommandList BuildRenderCommands(TextLabelRenderTargetSettings settings)
        {
            var commands = reusableCommands;
            commands.Clear();
            if (font == null || string.IsNullOrEmpty(settings.Text))
            {
                return commands;
            }

            var profiling = TextLabelPipelineProfiler.Enabled;
            var measureStart = profiling ? TextLabelPipelineProfiler.Timestamp : 0;
            var measurement = font.MeasureText(settings.Text);
            if (profiling)
            {
                TextLabelPipelineProfiler.MeasureTextMs += TextLabelPipelineProfiler.ElapsedMs(measureStart);
            }

            var baseline = ResolveBaseline(settings, measurement);
            commands.DrawString(settings.Text, font, baseline, settings.TextColor);
            return commands;
        }

        private bool TrySubmit(UnitySkiaRenderCommandList commands)
        {
            if (surface == null)
            {
                throw new InvalidOperationException("Milestro text label render target has no surface.");
            }

            if (!surface.TrySubmit(commands, out var replacedPending))
            {
                return false;
            }

            if (!replacedPending || inFlightSubmissions == 0)
            {
                ++inFlightSubmissions;
            }
            Freshness.Accept(surface.SupportsTextLabelFastSubmit, replacedPending);
            MarkOutputChanged();
            return true;
        }

        private bool TrySubmitNoAlloc(UnitySkiaRenderTextureSurface.TextLabelNoAllocSubmission submission,
            Vector2 baseline,
            bool drawText = true)
        {
            if (surface == null)
            {
                throw new InvalidOperationException("Milestro text label render target has no surface.");
            }

            if (!surface.TrySubmitTextLabelNoAlloc(submission, baseline, drawText))
            {
                return false;
            }

            ++inFlightSubmissions;
            Freshness.Accept(false);
            MarkOutputChanged();
            return true;
        }

        private void SetSurface(ManagedRenderTextureSurface nextSurface)
        {
            surface = nextSurface;
            surface.RenderEventCompleted += HandleRenderEventCompleted;
            surface.SurfaceLost += HandleSurfaceLost;
            surface.BeforeAtlasRelease += DisposeFastSnapshot;
        }

        private void DisposeSurface()
        {
            inFlightSubmissions = 0;
            Freshness.DiscardAllPending();
            if (surface == null)
            {
                return;
            }

            surface.RenderEventCompleted -= HandleRenderEventCompleted;
            surface.SurfaceLost -= HandleSurfaceLost;
            surface.Dispose();
            surface.BeforeAtlasRelease -= DisposeFastSnapshot;
            surface = null;
        }

        private void HandleSurfaceLost()
        {
            inFlightSubmissions = 0;
            Freshness.DiscardAllPending();
            paintChanged = true;
            noAllocTextChanged = noAllocMode || noAllocTextChanged;
            MarkOutputChanged();
            SurfaceLost?.Invoke();
        }

        private void HandleRenderEventCompleted(UnitySkiaRenderTextureSurface.RenderSubmissionStatus status)
        {
            var profiling = TextLabelPipelineProfiler.Enabled;
            var phaseStart = profiling ? TextLabelPipelineProfiler.Timestamp : 0;
            if (profiling)
            {
                TextLabelPipelineProfiler.CompletionCalls++;
            }

            if (inFlightSubmissions <= 0)
            {
                return;
            }

            --inFlightSubmissions;
            var isLatest = inFlightSubmissions == 0;
            if (status == UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn)
            {
                Freshness.Complete(Time.frameCount);
                RenderEventCompleted?.Invoke(status);
            }
            else
            {
                Freshness.DiscardPending();
                if (isLatest)
                {
                    if (status == UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Failed)
                    {
                        styleChanged = true;
                    }
                    paintChanged = true;
                    noAllocTextChanged = noAllocMode || noAllocTextChanged;
                    if (!HasOutput)
                    {
                        MarkOutputChanged();
                    }
                    RenderEventCompleted?.Invoke(status);
                }
            }

            if (profiling)
            {
                TextLabelPipelineProfiler.CompletionMs += TextLabelPipelineProfiler.ElapsedMs(phaseStart);
            }
        }

        private void DisposeFont()
        {
            font?.Dispose();
            font = null;
        }

        private void DisposeNoAllocSubmission()
        {
            DisposeNoAllocSubmission(ref noAllocSubmission);
        }

        private void DisposeNoAllocSubmission(
            ref UnitySkiaRenderTextureSurface.TextLabelNoAllocSubmission? submission)
        {
            RetireNoAllocSubmission(submission);
            submission = null;
        }

        private void RetireNoAllocSubmission(UnitySkiaRenderTextureSurface.TextLabelNoAllocSubmission? submission)
        {
            if (submission == null)
            {
                return;
            }

            if (!submission.TryBeginRetire())
            {
                return;
            }

            if (surface != null)
            {
                surface.DisposeResourceAfterPendingDraws(submission);
            }
            else
            {
                submission.Dispose();
            }
        }

        private void MarkOutputChanged()
        {
            unchecked
            {
                ++outputVersion;
                var nextTexture = OutputTexture;
                var nextUvRect = OutputUvRect;
                if (!ReferenceEquals(visibleTexture, nextTexture) || visibleUvRect != nextUvRect)
                {
                    visibleTexture = nextTexture;
                    visibleUvRect = nextUvRect;
                    ++visualVersion;
                }
            }
        }

        private static Vector2Int NormalizeSize(Vector2Int sizePixels)
        {
            return new Vector2Int(Mathf.Max(1, sizePixels.x), Mathf.Max(1, sizePixels.y));
        }

        private Vector2 ResolveBaseline(TextLabelRenderTargetSettings settings,
            FontTextMeasurement measurement)
        {
            var bounds = measurement.Bounds;
            var contentLeft = ResolveContentStart(settings.HorizontalAlign,
                logicalSizePixels.x,
                settings.RectOffsetLeft,
                settings.RectOffsetRight,
                MeasureContentWidth(measurement));
            var contentTop = ResolveContentStart(settings.VerticalAlign,
                logicalSizePixels.y,
                settings.RectOffsetTop,
                settings.RectOffsetBottom,
                MeasureContentHeight(measurement));
            return new Vector2(contentLeft - bounds.xMin, contentTop - bounds.yMin);
        }

        private static float ResolveContentStart(TextLabelHorizontalAlign align,
            float containerLength,
            float startInset,
            float endInset,
            float contentLength)
        {
            if (!FloatUtil.IsFinite(containerLength) ||
                !FloatUtil.IsFinite(contentLength) ||
                contentLength <= 0f)
            {
                return startInset;
            }

            var availableLength = Mathf.Max(0f, containerLength - startInset - endInset);
            var spare = Mathf.Max(0f, availableLength - contentLength);
            switch (align)
            {
                case TextLabelHorizontalAlign.Center:
                    return startInset + spare * 0.5f;
                case TextLabelHorizontalAlign.Right:
                    return containerLength - endInset - contentLength;
                default:
                    return startInset;
            }
        }

        private static float ResolveContentStart(TextLabelVerticalAlign align,
            float containerLength,
            float startInset,
            float endInset,
            float contentLength)
        {
            if (!FloatUtil.IsFinite(containerLength) ||
                !FloatUtil.IsFinite(contentLength) ||
                contentLength <= 0f)
            {
                return startInset;
            }

            var availableLength = Mathf.Max(0f, containerLength - startInset - endInset);
            var spare = Mathf.Max(0f, availableLength - contentLength);
            switch (align)
            {
                case TextLabelVerticalAlign.Center:
                    return startInset + spare * 0.5f;
                case TextLabelVerticalAlign.Bottom:
                    return containerLength - endInset - contentLength;
                default:
                    return startInset;
            }
        }

        private static float MeasureContentWidth(FontTextMeasurement measurement)
        {
            var bounds = measurement.Bounds;
            if (!FloatUtil.IsFinite(bounds.xMin) ||
                !FloatUtil.IsFinite(bounds.xMax) ||
                !FloatUtil.IsFinite(measurement.AdvanceX))
            {
                return 0f;
            }

            return Mathf.Max(0f, Mathf.Max(bounds.xMax, measurement.AdvanceX) - bounds.xMin);
        }

        private static float MeasureContentHeight(FontTextMeasurement measurement)
        {
            var bounds = measurement.Bounds;
            if (!FloatUtil.IsFinite(bounds.yMin) || !FloatUtil.IsFinite(bounds.yMax))
            {
                return 0f;
            }

            return Mathf.Max(0f, bounds.yMax - bounds.yMin);
        }

        private static float NormalizeFontSize(float fontSize)
        {
            return FloatUtil.IsFinite(fontSize) ? Mathf.Max(1f, fontSize) : 1f;
        }

        private void EnsureNoAllocCapacityForText(byte[] buffer, int offset, int length)
        {
            if (noAllocCapacityConfigured)
            {
                if (length > noAllocCapacity)
                {
                    throw new ArgumentOutOfRangeException(nameof(length),
                        "Text length exceeds the prepared WorldSpaceTextLabel no-GC UTF-8 capacity.");
                }

                return;
            }

            noAllocCapacityConfigured = true;
            noAllocCapacity = Math.Max(length, buffer.Length - offset);
            DisposeNoAllocSubmission();
            paintChanged = true;
        }

        private static bool ColorsEqual(Color32 a, Color32 b)
        {
            return a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
        }

        private static void ThrowIfNoAllocRangeInvalid(byte[] buffer, int offset, int length)
        {
            if (buffer == null)
            {
                throw new ArgumentNullException(nameof(buffer));
            }

            if (offset < 0 || offset > buffer.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(offset));
            }

            if (length < 0 || length > buffer.Length - offset)
            {
                throw new ArgumentOutOfRangeException(nameof(length));
            }
        }
    }
}
