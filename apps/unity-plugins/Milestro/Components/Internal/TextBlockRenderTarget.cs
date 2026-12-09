using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Text;
using Milestro.Extensions;
using Milestro.Model;
using Milestro.Skia;
using Milestro.Skia.TextLayout;
using Milestro.Util;
using UnityEngine;

namespace Milestro.Components.Internal
{
    internal sealed partial class TextBlockRenderTarget : ITextBlockRenderTarget
    {
        private static readonly Rect DefaultUvRect = new Rect(0f, 0f, 1f, 1f);

        private ManagedRenderTextureSurface? surface;
        private readonly List<Paragraph> paragraphs = new List<Paragraph>();
        private readonly List<int> blockStartsUtf16 = new List<int>();
        private readonly List<string> blockPlainTexts = new List<string>();
        private readonly List<MarginValue> blockMarginTopValues = new List<MarginValue>();
        private readonly List<MarginValue> blockMarginRightValues = new List<MarginValue>();
        private readonly List<MarginValue> blockMarginBottomValues = new List<MarginValue>();
        private readonly List<MarginValue> blockMarginLeftValues = new List<MarginValue>();
        private readonly List<MarginValue?> blockWidthValues = new List<MarginValue?>();
        private readonly List<TextAlign> blockPhysicalAligns = new List<TextAlign>();
        private readonly List<bool> blockForcePageBreaks = new List<bool>();
        private readonly List<TextBlockPageInfo> pages = new List<TextBlockPageInfo>
        {
            new TextBlockPageInfo(0, 0, 0, 0, 0, 0f, 0f),
        };
        private float pagesViewportExtent = -1f;
        private int activePageIndex;
        private float revealGraphemes = -1f;
        private float revealFadeGraphemes;
        private float revealFadeOffsetY;
        private TextOverflow currentTextOverflow = TextOverflow.Clip;
        private long layoutGeneration;
        private readonly List<float> blockHeights = new List<float>();
        private readonly List<float> blockMarginTops = new List<float>();
        private readonly List<float> blockMarginRights = new List<float>();
        private readonly List<float> blockMarginBottoms = new List<float>();
        private readonly List<float> blockMarginLefts = new List<float>();
        private readonly List<float> blockWidths = new List<float>();
        private readonly List<float> blockLayoutWidths = new List<float>();
        private readonly List<float> blockTops = new List<float>();
        private readonly List<float> blockAlignmentOffsetsX = new List<float>();
        private readonly List<float> blockContentWidths = new List<float>();
        private readonly List<float> probeTops = new List<float>();
        private bool hasHeightDependentBlockMargins;
        private bool layoutChanged = true;
        private bool paintChanged = true;
        private int layoutWidth = 640;
        private int layoutHeight;
        private float paragraphHeight;
        private float paragraphContentWidth;
        private float paragraphVisualLeft;
        private float paragraphVisualWidth;
        private TextBlockHorizontalScrollState horizontalScrollState;
        private long outputVersion;
        internal TextPipelineFreshness Freshness;
        private Vector2 scrollOffset;
        private float fitScale = 1f;
        private Vector2 contentSize;
        private Vector2 viewportSize;
        private Vector2 maxScrollOffset;
        private Vector2Int outputVisibleSizePixels = Vector2Int.one;
        private IReadOnlyList<RichTextParser.LinkAnnotation> linkAnnotations =
            Array.Empty<RichTextParser.LinkAnnotation>();
        private IReadOnlyList<RichTextParser.ParagraphPayload.ElementAnnotation> elementAnnotations =
            Array.Empty<RichTextParser.ParagraphPayload.ElementAnnotation>();
        private IReadOnlyList<RichTextParser.PlaceholderAnnotation> placeholderAnnotations =
            Array.Empty<RichTextParser.PlaceholderAnnotation>();
        private IReadOnlyList<RichTextParser.NarrativeTimelineEvent> timelineEvents =
            Array.Empty<RichTextParser.NarrativeTimelineEvent>();
        private RichTextParser.ParagraphPayload? activePayload;
        private TextBlockContentSnapshot contentSnapshot;
        private bool hasContentSnapshot;
        private string contentSource = "";
        private long contentOverrideVersion;
        private bool contentDirty;
        private long contentVersion;
        private bool hasContentSource;
        private int cachedRichTextConfigVersion;
        private int cachedTagRegistryVersion;
        private int cachedInputPromptVersion;
        private TextBlockLinkGeometryPublication linkGeometryPublication;
        private ParagraphStyle? cachedParagraphStyle;
        private TextStyle? cachedTextStyle;
        private TextBlockRenderPreparation? cachedPreparation;
        private TextBlockRenderTargetSettings cachedRequestedSettings;
        private bool hasCachedRequestedSettings;
        private bool preparationDirty = true;
        private bool stylesChanged = true;
        private bool verticalLayoutActive;
        private bool hasVerticalLayoutMetrics;
        private TextBlockVerticalBlockLayout verticalLayoutMetrics;
        private Vector2[] verticalBlockMargins = Array.Empty<Vector2>();
        private Vector2[] verticalBlockSpacingMargins = Array.Empty<Vector2>();
        private WritingMode requestedWritingMode;
        private bool hasRequestedWritingMode;
        private ResolvedMargin verticalMargin;
        private bool verticalLeftAuto;
        private bool verticalTopAuto;
        private bool verticalRightAuto;
        private bool verticalBottomAuto;
        private float verticalContentViewportWidth;
        private float verticalContentViewportHeight;
        private Exception? lastLayoutError;
        private string? lastConfigurationDiagnosticKey;
        private bool configurationDegraded;
        private bool failedRebuildSuspended;
        private TextBlockRenderViewport failedViewport;
        private ColorSpace failedColorSpace;
        private long pendingCompletionToken;
        private TextBlockRenderViewport pendingViewport;
        private ColorSpace pendingColorSpace;

        public Texture? OutputTexture => glyphMeshOutput?.Texture ?? surface?.Texture;
        public Rect OutputUvRect => glyphMeshOutput != null ? DefaultUvRect : surface != null
            ? ResolveOutputUvRect(surface.DisplayUvRect,
                ScreenSpaceRasterMetrics.RasterizeVisibleSize(outputVisibleSizePixels,
                    surface.EffectiveRasterScale,
                    new Vector2Int(surface.Width, surface.Height)),
                new Vector2Int(surface.Width, surface.Height))
            : DefaultUvRect;
        public int OutputWidth => glyphMeshOutput != null ? Mathf.CeilToInt(glyphMeshOutput.LogicalSize.x) : surface?.Width ?? 0;
        public int OutputHeight => glyphMeshOutput != null ? Mathf.CeilToInt(glyphMeshOutput.LogicalSize.y) : surface?.Height ?? 0;
        public bool HasOutput => (glyphMeshOutput?.IsValid ?? false) || (surface?.HasCompletedOutput ?? false);
        public bool HasPendingWork => layoutChanged ||
                                      paintChanged ||
                                      linkGeometryPublication.HasPending ||
                                      !HasOutput || GlyphMeshConfigurationChanged;
        public long OutputVersion => outputVersion;
        public Vector2 ScrollOffset => scrollOffset;
        public Vector2 ContentSize => contentSize;
        public Vector2 ViewportSize => viewportSize;
        public Vector2 MaxScrollOffset => maxScrollOffset;
        public TextBlockHorizontalScrollState HorizontalScrollState => horizontalScrollState;
        public bool IsVertical => verticalLayoutActive;
        public bool IsVerticalRl => verticalLayoutActive && requestedWritingMode == WritingMode.VerticalRl;
        public Exception? LastLayoutError => lastLayoutError;
        public bool NeedsLayoutPreparation => preparationDirty || layoutChanged || !hasCachedRequestedSettings;
        public long LayoutGeneration => layoutGeneration;
        public IReadOnlyList<RichTextParser.NarrativeTimelineEvent> TimelineEvents => timelineEvents;
        public IReadOnlyList<TextBlockPageInfo> Pages => pages;
        public int ActivePageIndex => activePageIndex;
        public RichTextParser.ParagraphPayload? ActivePayload => activePayload;

        public int TotalGraphemeCount
        {
            get
            {
                var total = 0;
                for (var index = 0; index < paragraphs.Count; ++index)
                {
                    total += paragraphs[index].GetGraphemeCount();
                }

                return total;
            }
        }

        public event Action<UnitySkiaRenderTextureSurface.RenderSubmissionStatus>? RenderEventCompleted;

        public void MarkPropertiesChanged()
        {
            failedRebuildSuspended = false;
            preparationDirty = true;
            stylesChanged = true;
            layoutChanged = true;
            paintChanged = true;
            linkGeometryPublication.InvalidatePublished();
            linkGeometryPublication.RequestRebuild();
        }

        public void MarkContentChanged()
        {
            failedRebuildSuspended = false;
            contentDirty = true;
            preparationDirty = true;
            layoutChanged = true;
            paintChanged = true;
            linkGeometryPublication.InvalidatePublished();
            linkGeometryPublication.RequestRebuild();
        }

        public void MarkPaintChanged()
        {
            paintChanged = true;
            linkGeometryPublication.RequestRebuild();
        }

        public void SetRevealState(float nextRevealGraphemes,
            float nextRevealFadeGraphemes,
            float nextRevealFadeOffsetY)
        {
            var normalizedReveal = FloatUtil.IsFinite(nextRevealGraphemes) && nextRevealGraphemes >= 0f
                ? nextRevealGraphemes
                : -1f;
            var normalizedFade = FloatUtil.IsFinite(nextRevealFadeGraphemes)
                ? Mathf.Max(0f, nextRevealFadeGraphemes)
                : 0f;
            var normalizedOffsetY = FloatUtil.IsFinite(nextRevealFadeOffsetY)
                ? nextRevealFadeOffsetY
                : 0f;
            var revealSame = (revealGraphemes < 0f && normalizedReveal < 0f) ||
                             (revealGraphemes >= 0f && normalizedReveal >= 0f &&
                              BitConverter.SingleToInt32Bits(revealGraphemes) ==
                              BitConverter.SingleToInt32Bits(normalizedReveal));
            if (revealSame &&
                BitConverter.SingleToInt32Bits(revealFadeGraphemes) ==
                BitConverter.SingleToInt32Bits(normalizedFade) &&
                BitConverter.SingleToInt32Bits(revealFadeOffsetY) ==
                BitConverter.SingleToInt32Bits(normalizedOffsetY))
            {
                return;
            }

            revealGraphemes = normalizedReveal;
            revealFadeGraphemes = normalizedFade;
            revealFadeOffsetY = normalizedOffsetY;
            MarkPaintChanged();
        }

        public void SetActivePageIndex(int pageIndex)
        {
            var next = Math.Max(0, pageIndex);
            if (activePageIndex == next)
            {
                return;
            }

            activePageIndex = next;
            MarkPaintChanged();
        }

        public int GetGraphemeIndexAtUtf16(int globalUtf16Offset)
        {
            if (globalUtf16Offset <= 0 || paragraphs.Count == 0)
            {
                return 0;
            }

            var cumulative = 0;
            for (var index = 0; index < paragraphs.Count; ++index)
            {
                var blockStart = index < blockStartsUtf16.Count ? blockStartsUtf16[index] : 0;
                var blockLength = index < blockPlainTexts.Count ? blockPlainTexts[index].Length : 0;
                var blockEnd = blockStart + blockLength;
                var count = paragraphs[index].GetGraphemeCount();
                if (globalUtf16Offset <= blockStart)
                {
                    return cumulative;
                }

                if (globalUtf16Offset < blockEnd)
                {
                    var local = paragraphs[index].GetGraphemeIndexAtUtf16(globalUtf16Offset - blockStart);
                    return cumulative + Mathf.Clamp(local, 0, count);
                }

                cumulative += count;
            }

            return cumulative;
        }

        public bool TryGetGraphemeText(int globalGraphemeIndex, out string text)
        {
            text = string.Empty;
            if (globalGraphemeIndex < 0 || paragraphs.Count == 0)
            {
                return false;
            }

            var cumulative = 0;
            for (var index = 0; index < paragraphs.Count; ++index)
            {
                var count = paragraphs[index].GetGraphemeCount();
                if (globalGraphemeIndex < cumulative + count)
                {
                    var localIndex = globalGraphemeIndex - cumulative;
                    if (!paragraphs[index].TryGetGraphemeUtf16Range(localIndex, out var startUtf16, out var endUtf16))
                    {
                        return false;
                    }

                    var blockText = index < blockPlainTexts.Count ? blockPlainTexts[index] : string.Empty;
                    if (startUtf16 < 0 || endUtf16 < startUtf16 || endUtf16 > blockText.Length)
                    {
                        return false;
                    }

                    text = blockText.Substring(startUtf16, endUtf16 - startUtf16);
                    return true;
                }

                cumulative += count;
            }

            return false;
        }

        internal static float EvaluateRevealWeight(int globalGraphemeIndex,
            float revealGraphemes,
            float revealFadeGraphemes)
        {
            if (revealGraphemes < 0f)
            {
                return 1f;
            }

            if (revealFadeGraphemes <= 0f)
            {
                return globalGraphemeIndex + 1f <= revealGraphemes ? 1f : 0f;
            }

            return Mathf.Clamp01((revealGraphemes - globalGraphemeIndex) / revealFadeGraphemes);
        }

        public bool TryHitLink(Vector2 normalizedViewportPoint, out TextBlockLinkHit hit)
        {
            hit = default;
            if (!linkGeometryPublication.TryGetPublished(out var snapshot, out var generation) ||
                !FloatUtil.IsFinite(normalizedViewportPoint.x) ||
                !FloatUtil.IsFinite(normalizedViewportPoint.y) ||
                normalizedViewportPoint.x < 0f ||
                normalizedViewportPoint.x > 1f ||
                normalizedViewportPoint.y < 0f ||
                normalizedViewportPoint.y > 1f)
            {
                return false;
            }

            var outputPoint = new Vector2(normalizedViewportPoint.x * snapshot.VisibleOutputSize.x,
                normalizedViewportPoint.y * snapshot.VisibleOutputSize.y);
            if (!snapshot.ClipRect.Contains(outputPoint))
            {
                return false;
            }

            var fitScale = snapshot.FitScale > 0f && float.IsFinite(snapshot.FitScale) ? snapshot.FitScale : 1f;
            var paragraphPoint = (outputPoint - snapshot.PaintPosition) / fitScale;
            foreach (var annotation in snapshot.Links)
            {
                if (!snapshot.TryGetGeometry(annotation.Occurrence, out var geometry))
                {
                    continue;
                }

                foreach (var blockRange in geometry.BlockRanges)
                {
                    if (blockRange.BlockIndex < 0 || blockRange.BlockIndex >= snapshot.Paragraphs.Count)
                    {
                        continue;
                    }

                    var blockPoint = paragraphPoint - blockRange.FrameOffset;
                    if (!snapshot.Paragraphs[blockRange.BlockIndex].HitTestRange(blockRange.StartUtf16,
                            blockRange.EndUtf16,
                            blockPoint))
                    {
                        continue;
                    }

                    hit = new TextBlockLinkHit(annotation.Href,
                        annotation.Id,
                        annotation.Occurrence,
                        generation);
                    return true;
                }
            }

            return false;
        }

        public bool TryGetContentSnapshot(out TextBlockContentSnapshot snapshot)
        {
            snapshot = contentSnapshot;
            return hasContentSnapshot;
        }

        public bool TryGetLinkGeometrySnapshot(out TextBlockLinkGeometrySnapshot snapshot, out long generation)
        {
            return linkGeometryPublication.TryGetPublished(out snapshot, out generation);
        }

        public bool TryGetInlineImageGeometrySnapshot(out TextBlockLinkGeometrySnapshot snapshot)
        {
            return linkGeometryPublication.TryGetPresentation(out snapshot);
        }

        internal bool NeedsImmediatePresentationEvaluation =>
            preparationDirty ||
            contentDirty ||
            layoutChanged ||
            paintChanged ||
            !hasContentSnapshot ||
            !linkGeometryPublication.TryGetPresentation(out var presented) ||
            presented.ContentVersion != contentVersion;

        internal void EvaluateImmediatePresentationLayout(TextBlockRenderViewport viewport,
            TextBlockRenderTargetSettings settings)
        {
            ValidateMargin(settings.Margin);
            var shouldPrepare = preparationDirty ||
                                contentDirty ||
                                cachedPreparation == null ||
                                !PreparationMatchesRequest(settings);
            if (shouldPrepare)
            {
                cachedPreparation = TextBlockVerticalLayoutSupport.PrepareRenderConfiguration(settings);
                cachedRequestedSettings = settings;
                cachedRichTextConfigVersion = Configuration.MilestroConfiguration.Configuration.RichText.Version;
                cachedTagRegistryVersion = RichTextParser.RichTextTagRegistry.Version;
                cachedInputPromptVersion = ResourceManagement.InputPromptService.Version;
                hasCachedRequestedSettings = true;
                preparationDirty = false;
            }

            var prepared = cachedPreparation!;
            var effectiveSettings = prepared.Settings;
            currentTextOverflow = effectiveSettings.TextOverflow;
            var writingMode = effectiveSettings.ParagraphStyle?.writingMode ?? WritingMode.HorizontalTb;
            if (hasRequestedWritingMode && requestedWritingMode != writingMode)
            {
                ResetForWritingModeChange();
            }

            requestedWritingMode = writingMode;
            hasRequestedWritingMode = true;

            var layoutSizePixels = NormalizeSize(viewport.LayoutSizePixels);
            var outputSizePixels = NormalizeSize(viewport.OutputSizePixels);
            var visibleOutputSizePixels = ClampVisibleOutputSize(NormalizeSize(viewport.VisibleOutputSizePixels),
                outputSizePixels);
            outputVisibleSizePixels = visibleOutputSizePixels;

            if (TextBlockVerticalLayoutSupport.IsVertical(effectiveSettings))
            {
                verticalLayoutActive = true;
                var paragraphsRebuilt = false;
                if (shouldPrepare || paragraphs.Count == 0 || layoutChanged)
                {
                    var nextParagraphs = BuildParagraphs(effectiveSettings,
                        layoutSizePixels,
                        prepared.Payload,
                        ResolveVerticalInlineExtent(effectiveSettings, layoutSizePixels));
                    ReplaceParagraphs(nextParagraphs);
                    paragraphsRebuilt = true;
                }

                var verticalRelaid = ResolveVerticalParagraphs(paragraphs,
                    effectiveSettings,
                    layoutSizePixels,
                    paragraphsRebuilt);
                UpdateScrollMetrics(effectiveSettings, layoutSizePixels, visibleOutputSizePixels, viewport);
                if (paragraphsRebuilt || verticalRelaid || !Mathf.Approximately(pagesViewportExtent, viewportSize.x))
                {
                    RebuildVerticalPages(effectiveSettings, viewportSize.x);
                    AdvanceLayoutGeneration();
                }

                layoutChanged = false;
                return;
            }

            verticalLayoutActive = false;
            hasVerticalLayoutMetrics = false;
            var horizontalRebuilt = false;
            if (shouldPrepare || paragraphs.Count == 0 || layoutChanged)
            {
                var nextParagraphs = BuildParagraphs(effectiveSettings, layoutSizePixels, prepared.Payload);
                ReplaceParagraphs(nextParagraphs);
                horizontalRebuilt = true;
            }

            var resized = ResizeParagraphs(paragraphs, effectiveSettings, layoutSizePixels, horizontalRebuilt);
            if (resized)
            {
                InvalidateGlyphLayouts();
            }

            UpdateScrollMetrics(effectiveSettings, layoutSizePixels, visibleOutputSizePixels, viewport);
            var immediatePageHeight = (float)ContentViewportHeight(effectiveSettings, layoutSizePixels);
            if (horizontalRebuilt || resized || !Mathf.Approximately(pagesViewportExtent, immediatePageHeight))
            {
                RebuildHorizontalPages(immediatePageHeight);
                AdvanceLayoutGeneration();
            }

            layoutChanged = false;
        }

        internal bool TryBuildImmediatePresentationSnapshot(TextBlockRenderViewport viewport,
            TextBlockRenderTargetSettings settings,
            out TextBlockLinkGeometrySnapshot snapshot)
        {
            snapshot = default;
            EvaluateImmediatePresentationLayout(viewport, settings);
            if (paragraphs.Count == 0 || cachedPreparation == null)
            {
                return false;
            }

            var effectiveSettings = cachedPreparation.Settings;
            var layoutSizePixels = NormalizeSize(viewport.LayoutSizePixels);
            var outputSizePixels = NormalizeSize(viewport.OutputSizePixels);
            var visibleOutputSizePixels = ClampVisibleOutputSize(NormalizeSize(viewport.VisibleOutputSizePixels),
                outputSizePixels);

            if (verticalLayoutActive)
            {
                if (!hasVerticalLayoutMetrics)
                {
                    return false;
                }

                var verticalPaintPosition = ResolveVerticalPaintOrigin(effectiveSettings, viewport);
                var verticalClipRect = ResolveVerticalClipRect(effectiveSettings, viewport, outputSizePixels);
                if (verticalClipRect.width <= 0f || verticalClipRect.height <= 0f)
                {
                    return false;
                }

                CapturePaintGeometry(verticalPaintPosition, verticalClipRect, visibleOutputSizePixels,
                    0f, viewport.SliceOutput ? scrollOffset.y : float.NaN);
                snapshot = new TextBlockLinkGeometrySnapshot(contentVersion,
                    paragraphs.ToArray(),
                    linkAnnotations,
                    BuildVerticalLinkGeometry(paragraphs, linkAnnotations),
                    verticalPaintPosition,
                    verticalClipRect,
                    visibleOutputSizePixels,
                    fitScale,
                    BuildPlaceholderGeometry(verticalPaintPosition, verticalClipRect, viewport.VisualScrollOffset.x),
                    elementAnnotations,
                    BuildElementGeometry(paragraphs, elementAnnotations, 0f),
                    viewport.SliceOutput ? scrollOffset.y : float.NaN);
                return true;
            }

            ResolveHorizontalPaintGeometry(effectiveSettings,
                viewport,
                layoutSizePixels,
                visibleOutputSizePixels,
                out var paintPosition,
                out var clipRect);
            if (clipRect.width <= 0f || clipRect.height <= 0f)
            {
                return false;
            }

            CapturePaintGeometry(paintPosition, clipRect, visibleOutputSizePixels,
                viewport.VisualScrollOffset.x, viewport.SliceOutput ? scrollOffset.y : float.NaN);
            snapshot = new TextBlockLinkGeometrySnapshot(contentVersion,
                paragraphs.ToArray(),
                linkAnnotations,
                BuildLinkGeometry(paragraphs, linkAnnotations, viewport.VisualScrollOffset.x),
                paintPosition,
                clipRect,
                visibleOutputSizePixels,
                fitScale,
                BuildPlaceholderGeometry(paintPosition, clipRect, viewport.VisualScrollOffset.x),
                elementAnnotations,
                BuildElementGeometry(paragraphs, elementAnnotations, viewport.VisualScrollOffset.x),
                viewport.SliceOutput ? scrollOffset.y : float.NaN);
            return true;
        }

        public bool Rebuild(TextBlockRenderViewport viewport,
            ColorSpace colorSpace,
            TextBlockRenderTargetSettings settings,
            bool forceText,
            UnityEngine.Object? logContext)
        {
            using var measurement = TextPipelineDiagnostics.Measure(TextPipelineStage.ParagraphPreparation);
            Freshness.Prepare();
            TextPipelineDiagnostics.Record(TextPipelineCounter.ParagraphPreparations);
            if (failedRebuildSuspended &&
                failedViewport.Matches(viewport) &&
                failedColorSpace == colorSpace)
            {
                return false;
            }

            failedRebuildSuspended = false;
            try
            {
                var shouldPrepare = preparationDirty ||
                                    forceText ||
                                    cachedPreparation == null ||
                                    !PreparationMatchesRequest(settings);
                if (shouldPrepare)
                {
                    cachedPreparation = TextBlockVerticalLayoutSupport.PrepareRenderConfiguration(settings);
                    cachedRequestedSettings = settings;
                    cachedRichTextConfigVersion = Configuration.MilestroConfiguration.Configuration.RichText.Version;
                    cachedTagRegistryVersion = RichTextParser.RichTextTagRegistry.Version;
                    cachedInputPromptVersion = ResourceManagement.InputPromptService.Version;
                    hasCachedRequestedSettings = true;
                    preparationDirty = false;
                    if (cachedPreparation.Diagnostic != null || configurationDegraded)
                    {
                        InvalidateFailedOutput();
                    }
                }

                var prepared = cachedPreparation!;
                var effectiveSettings = prepared.Settings;
                currentTextOverflow = effectiveSettings.TextOverflow;
                var writingMode = effectiveSettings.ParagraphStyle?.writingMode ?? WritingMode.HorizontalTb;
                if (writingMode != WritingMode.HorizontalTb &&
                    writingMode != WritingMode.VerticalRl &&
                    writingMode != WritingMode.VerticalLr)
                {
                    throw new NotSupportedException(
                        $"TextBlock does not support writing mode value {(int)writingMode}.");
                }

                configurationDegraded = prepared.Diagnostic != null;

                if (hasRequestedWritingMode && requestedWritingMode != writingMode)
                {
                    ResetForWritingModeChange();
                }

                requestedWritingMode = writingMode;
                hasRequestedWritingMode = true;

                Exception? configurationDiagnostic = prepared.Diagnostic;
                var fallbackSettings = effectiveSettings;
                var usedLineHeightFallback = false;
                bool result;
                if (TextBlockVerticalLayoutSupport.IsVertical(effectiveSettings))
                {
                    result = RebuildVerticalWithFallback(viewport,
                        colorSpace,
                        effectiveSettings,
                        prepared.Payload,
                        forceText,
                        logContext,
                        ref configurationDiagnostic,
                        out fallbackSettings,
                        out usedLineHeightFallback);
                }
                else
                {
                    verticalLayoutActive = false;
                    hasVerticalLayoutMetrics = false;
                    result = RebuildHorizontal(viewport,
                        colorSpace,
                        effectiveSettings,
                        prepared.Payload,
                        forceText,
                        logContext);
                }

                if (usedLineHeightFallback)
                {
                    cachedPreparation = new TextBlockRenderPreparation(fallbackSettings,
                        prepared.Payload,
                        AsConfigurationDiagnostic(configurationDiagnostic),
                        prepared.UsesHorizontalFallback);
                    configurationDegraded = true;
                }

                lastLayoutError = null;
                ReportConfigurationDiagnostic(configurationDiagnostic, logContext);
                return result;
            }
            catch (Exception error)
            {
                InvalidateFailedOutput();
                lastLayoutError = error;
                failedRebuildSuspended = true;
                failedViewport = viewport;
                failedColorSpace = colorSpace;
                ReportConfigurationDiagnostic(error, logContext);
                return false;
            }
        }

        private bool RebuildVerticalWithFallback(TextBlockRenderViewport viewport,
            ColorSpace colorSpace,
            TextBlockRenderTargetSettings settings,
            RichTextParser.ParagraphPayload payload,
            bool forceText,
            UnityEngine.Object? logContext,
            ref Exception? diagnostic,
            out TextBlockRenderTargetSettings fallbackSettings,
            out bool usedFallback)
        {
            var lineHeight = settings.TextStyle.lineHeight;
            fallbackSettings = settings;
            usedFallback = false;
            if (viewport.LayoutSizePixels.x <= 0 || viewport.LayoutSizePixels.y <= 0)
            {
                return false;
            }
            var layoutSizePixels = NormalizeSize(viewport.LayoutSizePixels);
            var inlineExtent = ResolveVerticalInlineExtent(settings, layoutSizePixels);
            if (TextBlockVerticalLayoutSupport.HasUnrepresentableVerticalIndent(payload,
                    inlineExtent,
                    settings.TextStyle.size))
            {
                diagnostic = CombineDiagnostics(diagnostic,
                    new NotSupportedException(
                        "vertical text indent is not representable for the current content " +
                        "height; defaulted to 0"));
            }
            try
            {
                return RebuildVertical(viewport, colorSpace, settings, payload, forceText, logContext);
            }
            catch (Exception error) when (FloatUtil.IsFinite(lineHeight) && lineHeight > 0f)
            {
                InvalidateFailedOutput();
                var fallback = TextBlockVerticalLayoutSupport.WithNaturalLineHeight(settings);
                bool retryResult;
                try
                {
                    retryResult = RebuildVertical(viewport, colorSpace, fallback, payload, forceText, logContext);
                }
                catch
                {
                    usedFallback = false;
                    fallbackSettings = settings;
                    ExceptionDispatchInfo.Capture(error).Throw();
                    throw;
                }

                fallbackSettings = fallback;
                usedFallback = true;
                diagnostic = CombineDiagnostics(diagnostic,
                    new NotSupportedException(
                        $"lineHeight={lineHeight} could not produce a valid vertical layout; " +
                        $"defaulted to 0 (natural metrics). {error.Message}"));
                return retryResult;
            }
        }

        private static NotSupportedException AsConfigurationDiagnostic(Exception? diagnostic)
        {
            if (diagnostic == null)
            {
                return new NotSupportedException(
                    "Canvas TextBlock configuration was defaulted for rendering.");
            }

            return diagnostic as NotSupportedException ??
                   new NotSupportedException(diagnostic.Message);
        }

        private bool PreparationMatchesRequest(TextBlockRenderTargetSettings settings)
        {
            return hasCachedRequestedSettings &&
                   string.Equals(settings.Content,
                       cachedRequestedSettings.Content,
                       StringComparison.Ordinal) &&
                   string.Equals(settings.ParserId, cachedRequestedSettings.ParserId,
                       StringComparison.Ordinal) &&
                   TextBlockVerticalLayoutSupport.MarginsEqual(settings.Margin,
                       cachedRequestedSettings.Margin) &&
                   ReferenceEquals(settings.ParagraphStyle, cachedRequestedSettings.ParagraphStyle) &&
                   ReferenceEquals(settings.TextStyle, cachedRequestedSettings.TextStyle) &&
                   ReferenceEquals(settings.StyleSheet, cachedRequestedSettings.StyleSheet) &&
                   settings.StyleSheetVersion == cachedRequestedSettings.StyleSheetVersion &&
                   ReferenceEquals(settings.OverridePayload, cachedRequestedSettings.OverridePayload) &&
                   settings.OverridePayloadVersion == cachedRequestedSettings.OverridePayloadVersion &&
                   cachedRichTextConfigVersion == Configuration.MilestroConfiguration.Configuration.RichText.Version &&
                   cachedTagRegistryVersion == RichTextParser.RichTextTagRegistry.Version &&
                   cachedInputPromptVersion == ResourceManagement.InputPromptService.Version &&
                   settings.WrapMode == cachedRequestedSettings.WrapMode &&
                   settings.TextOverflow == cachedRequestedSettings.TextOverflow &&
                   settings.AutoFontSize == cachedRequestedSettings.AutoFontSize &&
                   settings.MinSize.Equals(cachedRequestedSettings.MinSize) &&
                   settings.MaxSize.Equals(cachedRequestedSettings.MaxSize) &&
                   Nullable.Equals(settings.Sizing, cachedRequestedSettings.Sizing) &&
                   settings.MarginReferenceSize == cachedRequestedSettings.MarginReferenceSize &&
                   Nullable.Equals(settings.VerticalHeightMode,
                       cachedRequestedSettings.VerticalHeightMode) &&
                   Nullable.Equals(settings.VerticalMarginContext,
                       cachedRequestedSettings.VerticalMarginContext) &&
                   settings.SizingUsesVerticalLayout ==
                   cachedRequestedSettings.SizingUsesVerticalLayout;
        }

        private static NotSupportedException CombineDiagnostics(Exception? first, Exception next)
        {
            if (first == null)
            {
                return AsConfigurationDiagnostic(next);
            }

            return new NotSupportedException($"{first.Message} {next.Message}");
        }

        private void ReportConfigurationDiagnostic(Exception? diagnostic,
            UnityEngine.Object? logContext)
        {
#if UNITY_EDITOR
            if (diagnostic == null)
            {
                lastConfigurationDiagnosticKey = null;
                return;
            }

            var key = $"{diagnostic.GetType().FullName}:{diagnostic.Message}";
            if (string.Equals(lastConfigurationDiagnosticKey, key, StringComparison.Ordinal))
            {
                return;
            }

            lastConfigurationDiagnosticKey = key;
            if (diagnostic.StackTrace == null)
            {
                try
                {
                    throw diagnostic;
                }
                catch (Exception logged)
                {
                    Debug.LogException(logged, logContext);
                }

                return;
            }

            Debug.LogException(diagnostic, logContext);
#endif
        }

        private void ResetForWritingModeChange()
        {
            ClearGlyphMeshOutput();
            fitScale = 1f;
            DisposeSurface();
            RetireParagraphs();
            cachedParagraphStyle?.Dispose();
            cachedTextStyle?.Dispose();
            cachedParagraphStyle = null;
            cachedTextStyle = null;
            stylesChanged = true;
            layoutChanged = true;
            paintChanged = true;
            verticalLayoutActive = false;
            hasVerticalLayoutMetrics = false;
            verticalLayoutMetrics = default;
            hasRequestedWritingMode = false;
            verticalMargin = default;
            ResetVerticalAutoMargins();
            verticalContentViewportWidth = 0;
            verticalContentViewportHeight = 0;
            paragraphHeight = 0f;
            paragraphContentWidth = 0f;
            paragraphVisualLeft = 0f;
            paragraphVisualWidth = 0f;
            horizontalScrollState = default;
            scrollOffset = Vector2.zero;
            contentSize = Vector2.zero;
            viewportSize = Vector2.zero;
            maxScrollOffset = Vector2.zero;
            MarkOutputChanged();
        }

        public void InvalidateFailedOutput()
        {
            ClearGlyphMeshOutput();
            fitScale = 1f;
            RetireParagraphs();
            DisposeSurface();
            cachedParagraphStyle?.Dispose();
            cachedTextStyle?.Dispose();
            cachedParagraphStyle = null;
            cachedTextStyle = null;
            stylesChanged = true;
            layoutChanged = true;
            paintChanged = true;
            verticalLayoutActive = false;
            hasVerticalLayoutMetrics = false;
            verticalLayoutMetrics = default;
            verticalMargin = default;
            ResetVerticalAutoMargins();
            verticalContentViewportWidth = 0;
            verticalContentViewportHeight = 0;
            paragraphHeight = 0f;
            paragraphContentWidth = 0f;
            paragraphVisualLeft = 0f;
            paragraphVisualWidth = 0f;
            horizontalScrollState = default;
            scrollOffset = Vector2.zero;
            contentSize = Vector2.zero;
            viewportSize = Vector2.zero;
            maxScrollOffset = Vector2.zero;
            linkAnnotations = Array.Empty<RichTextParser.LinkAnnotation>();
            elementAnnotations = Array.Empty<RichTextParser.ParagraphPayload.ElementAnnotation>();
            timelineEvents = Array.Empty<RichTextParser.NarrativeTimelineEvent>();
            activePayload = null;
            ResetPages();
            hasContentSnapshot = false;
            contentSnapshot = default;
            linkGeometryPublication.Reset();
            pendingCompletionToken = 0;
            pendingViewport = default;
            pendingColorSpace = default;
            MarkOutputChanged();
        }

        private bool RebuildHorizontal(TextBlockRenderViewport viewport,
            ColorSpace colorSpace,
            TextBlockRenderTargetSettings settings,
            RichTextParser.ParagraphPayload payload,
            bool forceText,
            UnityEngine.Object? logContext)
        {
            ValidateMargin(settings.Margin);
            if (forceText)
            {
                stylesChanged = true;
                layoutChanged = true;
                paintChanged = true;
                linkGeometryPublication.InvalidatePublished();
            }

            if (linkGeometryPublication.HasPending)
            {
                if (forceText || layoutChanged || paintChanged ||
                    !pendingViewport.Matches(viewport) || pendingColorSpace != colorSpace)
                {
                    linkGeometryPublication.RequestRebuild();
                }
                return false;
            }

            var profiling = TextBlockPipelineProfiler.Enabled;
            var layoutSizePixels = NormalizeSize(viewport.LayoutSizePixels);
            var outputSizePixels = NormalizeSize(viewport.OutputSizePixels);
            var visibleOutputSizePixels = ClampVisibleOutputSize(NormalizeSize(viewport.VisibleOutputSizePixels),
                outputSizePixels);
            outputVisibleSizePixels = visibleOutputSizePixels;

            var needsDraw = GlyphMeshConfigurationChanged || !HasOutput;

            var paragraphsRebuilt = false;
            if (forceText || paragraphs.Count == 0 || layoutChanged)
            {
                List<Paragraph> nextParagraphs;
                using (profiling ? TextBlockPipelineProfiler.BuildParagraphsMarker.Auto() : default)
                {
                    nextParagraphs = BuildParagraphs(settings, layoutSizePixels, payload);
                }
                using (profiling ? TextBlockPipelineProfiler.RetireParagraphsMarker.Auto() : default)
                {
                    ReplaceParagraphs(nextParagraphs);
                }
                paragraphsRebuilt = true;
                needsDraw = true;
            }
            if (linkAnnotations.Count > 0 || elementAnnotations.Count > 0 || placeholderAnnotations.Count > 0)
            {
                linkGeometryPublication.RequireControlledSubmission();
            }

            using (profiling ? TextBlockPipelineProfiler.ResizeParagraphsMarker.Auto() : default)
            {
                var resized = ResizeParagraphs(paragraphs, settings, layoutSizePixels, paragraphsRebuilt);
                if (resized)
                {
                    linkGeometryPublication.InvalidatePublished();
                    InvalidateGlyphLayouts();
                }
                needsDraw |= resized;
                needsDraw |= UpdateScrollMetrics(settings,
                    layoutSizePixels,
                    visibleOutputSizePixels,
                    viewport);
                var pageViewportHeight = (float)ContentViewportHeight(settings, layoutSizePixels);
                if (paragraphsRebuilt || resized || !Mathf.Approximately(pagesViewportExtent, pageViewportHeight))
                {
                    RebuildHorizontalPages(pageViewportHeight);
                    AdvanceLayoutGeneration();
                    needsDraw = true;
                }
            }
            needsDraw |= paintChanged;
            if (!viewport.DrawOutput)
            {
                ClearGlyphMeshOutput();
                ClearSurfaceOutput();
                linkGeometryPublication.InvalidatePublished();
                layoutChanged = false;
                paintChanged = false;
                return true;
            }

            needsDraw |= GlyphMeshViewportChanged(viewport);
            if (TryRebuildGlyphMesh(settings, viewport, layoutSizePixels, visibleOutputSizePixels, needsDraw))
            {
                layoutChanged = false;
                paintChanged = false;
                return true;
            }

            var surfaceReady = EnsureSurface(outputSizePixels,
                colorSpace,
                viewport.UseScreenSpaceRasterization,
                viewport.DesiredRasterScale,
                logContext,
                out var surfaceChanged);
            needsDraw |= surfaceChanged;
            if (!surfaceReady || surface == null || !surface.HasSurface)
            {
                layoutChanged = false;
                paintChanged = true;
                linkGeometryPublication.InvalidatePublished();
                return false;
            }

            if (!needsDraw)
            {
                return true;
            }

            if (linkGeometryPublication.RequiresControlledSubmission &&
                !linkGeometryPublication.CanBeginControlledSubmission)
            {
                layoutChanged = false;
                paintChanged = true;
                return false;
            }

            Vector2 paintPosition;
            Rect clipRect;
            UnitySkiaRenderCommandList commands;
            using (profiling ? TextBlockPipelineProfiler.BuildCommandsMarker.Auto() : default)
            {
                commands = BuildRenderCommands(settings,
                    viewport,
                    layoutSizePixels,
                    visibleOutputSizePixels,
                    logContext,
                    out paintPosition,
                    out clipRect);
                CapturePaintGeometry(paintPosition, clipRect, visibleOutputSizePixels,
                    viewport.VisualScrollOffset.x, viewport.SliceOutput ? scrollOffset.y : float.NaN);
            }
            var hasHitGeometry = paragraphs.Count > 0 &&
                                 (linkAnnotations.Count > 0 || elementAnnotations.Count > 0 ||
                                  placeholderAnnotations.Count > 0) &&
                                 clipRect.width > 0f &&
                                 clipRect.height > 0f;
            var hitGeometry = hasHitGeometry
                ? new TextBlockLinkGeometrySnapshot(contentVersion,
                    paragraphs.ToArray(),
                    linkAnnotations,
                    BuildLinkGeometry(paragraphs, linkAnnotations, viewport.VisualScrollOffset.x),
                    paintPosition,
                    clipRect,
                    visibleOutputSizePixels,
                    fitScale,
                    BuildPlaceholderGeometry(paintPosition, clipRect, viewport.VisualScrollOffset.x),
                    elementAnnotations,
                    BuildElementGeometry(paragraphs, elementAnnotations, viewport.VisualScrollOffset.x),
                    viewport.SliceOutput ? scrollOffset.y : float.NaN)
                : default;
            bool submitted;
            using (profiling ? TextBlockPipelineProfiler.SubmitMarker.Auto() : default)
            {
                submitted = TrySubmit(commands, hasHitGeometry, hitGeometry);
            }
            if (!submitted)
            {
                paintChanged = true;
                return false;
            }

            pendingViewport = viewport;
            pendingColorSpace = colorSpace;
            layoutChanged = false;
            paintChanged = false;
            return true;
        }

        public void Dispose()
        {
            hasPaintGeometry = false;
            ClearGlyphMeshOutput();
            RetireParagraphs();
            DisposeSurface();
            cachedParagraphStyle?.Dispose();
            cachedTextStyle?.Dispose();
            cachedParagraphStyle = null;
            cachedTextStyle = null;
            stylesChanged = true;
            cachedPreparation = null;
            hasCachedRequestedSettings = false;
            cachedRequestedSettings = default;
            preparationDirty = true;
            configurationDegraded = false;
            layoutChanged = true;
            paintChanged = true;
            verticalLayoutActive = false;
            hasVerticalLayoutMetrics = false;
            verticalLayoutMetrics = default;
            hasRequestedWritingMode = false;
            verticalMargin = default;
            ResetVerticalAutoMargins();
            verticalContentViewportWidth = 0;
            verticalContentViewportHeight = 0;
            lastLayoutError = null;
            paragraphHeight = 0f;
            paragraphContentWidth = 0f;
            paragraphVisualLeft = 0f;
            paragraphVisualWidth = 0f;
            horizontalScrollState = default;
            scrollOffset = Vector2.zero;
            contentSize = Vector2.zero;
            viewportSize = Vector2.zero;
            maxScrollOffset = Vector2.zero;
            outputVisibleSizePixels = Vector2Int.one;
            linkAnnotations = Array.Empty<RichTextParser.LinkAnnotation>();
            elementAnnotations = Array.Empty<RichTextParser.ParagraphPayload.ElementAnnotation>();
            timelineEvents = Array.Empty<RichTextParser.NarrativeTimelineEvent>();
            activePayload = null;
            ResetPages();
            linkGeometryPublication.Reset();
            pendingCompletionToken = 0;
            pendingViewport = default;
            pendingColorSpace = default;
            MarkOutputChanged();
        }

        private bool RebuildVertical(TextBlockRenderViewport viewport,
            ColorSpace colorSpace,
            TextBlockRenderTargetSettings settings,
            RichTextParser.ParagraphPayload payload,
            bool forceText,
            UnityEngine.Object? logContext)
        {
            ValidateMargin(settings.Margin);
            verticalLayoutActive = true;
            if (forceText)
            {
                stylesChanged = true;
                layoutChanged = true;
                paintChanged = true;
                linkGeometryPublication.InvalidatePublished();
            }

            if (linkGeometryPublication.HasPending)
            {
                if (forceText || layoutChanged || paintChanged ||
                    !pendingViewport.Matches(viewport) || pendingColorSpace != colorSpace)
                {
                    linkGeometryPublication.RequestRebuild();
                }
                return false;
            }

            var profiling = TextBlockPipelineProfiler.Enabled;
            var layoutSizePixels = NormalizeSize(viewport.LayoutSizePixels);
            var outputSizePixels = NormalizeSize(viewport.OutputSizePixels);
            var visibleOutputSizePixels = ClampVisibleOutputSize(
                NormalizeSize(viewport.VisibleOutputSizePixels), outputSizePixels);
            outputVisibleSizePixels = visibleOutputSizePixels;

            var needsDraw = false;
            var surfaceReady = true;
            if (viewport.DrawOutput)
            {
                surfaceReady = EnsureSurface(outputSizePixels,
                    colorSpace,
                    viewport.UseScreenSpaceRasterization,
                    viewport.DesiredRasterScale,
                    logContext,
                    out var surfaceChanged);
                if (!surfaceReady)
                {
                    needsDraw = true;
                }
                else
                {
                    needsDraw = surfaceChanged;
                }
            }
            else
            {
                ClearSurfaceOutput();
            }

            var paragraphsRebuilt = false;
            if (forceText || paragraphs.Count == 0 || layoutChanged)
            {
                List<Paragraph> nextParagraphs;
                using (profiling ? TextBlockPipelineProfiler.BuildParagraphsMarker.Auto() : default)
                {
                    nextParagraphs = BuildParagraphs(settings,
                        layoutSizePixels,
                        payload,
                        ResolveVerticalInlineExtent(settings, layoutSizePixels));
                }
                using (profiling ? TextBlockPipelineProfiler.RetireParagraphsMarker.Auto() : default)
                {
                    ReplaceParagraphs(nextParagraphs);
                }
                paragraphsRebuilt = true;
                needsDraw = true;
            }

            if (linkAnnotations.Count > 0 || elementAnnotations.Count > 0 || placeholderAnnotations.Count > 0)
            {
                linkGeometryPublication.RequireControlledSubmission();
            }

            var verticalRelaid = ResolveVerticalParagraphs(paragraphs, settings, layoutSizePixels,
                paragraphsRebuilt);
            if (verticalRelaid)
            {
                linkGeometryPublication.InvalidatePublished();
            }
            needsDraw |= verticalRelaid;
            needsDraw |= UpdateScrollMetrics(settings,
                layoutSizePixels,
                visibleOutputSizePixels,
                viewport);
            if (paragraphsRebuilt || verticalRelaid || !Mathf.Approximately(pagesViewportExtent, viewportSize.x))
            {
                RebuildVerticalPages(settings, viewportSize.x);
                AdvanceLayoutGeneration();
                needsDraw = true;
            }
            needsDraw |= paintChanged;

            if (!viewport.DrawOutput)
            {
                linkGeometryPublication.InvalidatePublished();
                layoutChanged = false;
                paintChanged = false;
                return true;
            }

            if (!surfaceReady || surface == null || !surface.HasSurface)
            {
                layoutChanged = false;
                paintChanged = true;
                linkGeometryPublication.InvalidatePublished();
                return false;
            }

            if (!needsDraw)
            {
                return true;
            }

            if (linkGeometryPublication.RequiresControlledSubmission &&
                !linkGeometryPublication.CanBeginControlledSubmission)
            {
                layoutChanged = false;
                paintChanged = true;
                return false;
            }

            Vector2 paintPosition;
            Rect clipRect;
            UnitySkiaRenderCommandList commands;
            using (profiling ? TextBlockPipelineProfiler.BuildCommandsMarker.Auto() : default)
            {
                commands = BuildVerticalRenderCommands(settings,
                    viewport,
                    outputSizePixels,
                    logContext,
                    out paintPosition,
                    out clipRect);
                CapturePaintGeometry(paintPosition, clipRect, visibleOutputSizePixels,
                    0f, viewport.SliceOutput ? scrollOffset.y : float.NaN);
            }
            var hasHitGeometry = paragraphs.Count > 0 &&
                                 (linkAnnotations.Count > 0 || elementAnnotations.Count > 0 ||
                                  placeholderAnnotations.Count > 0) &&
                                 clipRect.width > 0f &&
                                 clipRect.height > 0f;
            var hitGeometry = hasHitGeometry
                ? new TextBlockLinkGeometrySnapshot(contentVersion,
                    paragraphs.ToArray(),
                    linkAnnotations,
                    BuildVerticalLinkGeometry(paragraphs, linkAnnotations),
                    paintPosition,
                    clipRect,
                    visibleOutputSizePixels,
                    fitScale,
                    BuildPlaceholderGeometry(paintPosition, clipRect, viewport.VisualScrollOffset.x),
                    elementAnnotations,
                    BuildElementGeometry(paragraphs, elementAnnotations, 0f),
                    viewport.SliceOutput ? scrollOffset.y : float.NaN)
                : default;
            bool submitted;
            using (profiling ? TextBlockPipelineProfiler.SubmitMarker.Auto() : default)
            {
                submitted = TrySubmit(commands, hasHitGeometry, hitGeometry);
            }
            if (!submitted)
            {
                paintChanged = true;
                return false;
            }

            pendingViewport = viewport;
            pendingColorSpace = colorSpace;
            layoutChanged = false;
            paintChanged = false;
            return true;
        }

        private bool ResolveVerticalParagraphs(IReadOnlyList<Paragraph> targetParagraphs,
            TextBlockRenderTargetSettings settings,
            Vector2Int layoutSizePixels,
            bool force)
        {
            if (targetParagraphs.Count == 0)
            {
                hasVerticalLayoutMetrics = false;
                verticalLayoutMetrics = default;
                fitScale = 1f;
                paragraphContentWidth = 0f;
                paragraphHeight = 0f;
                ResetVerticalAutoMargins();
                return false;
            }

            var nextMargin = ResolveMargin(settings, layoutSizePixels);
            var contentWidth = ResolveVerticalContentWidth(settings, layoutSizePixels, nextMargin);
            var contentHeight = ResolveVerticalContentHeight(settings, layoutSizePixels, nextMargin);
            var marginChanged = !MarginsEqual(verticalMargin, nextMargin);
            var leftAuto = settings.Margin.Left.Auto;
            var topAuto = settings.Margin.Top.Auto;
            var rightAuto = settings.Margin.Right.Auto;
            var bottomAuto = settings.Margin.Bottom.Auto;
            var autoChanged = verticalLeftAuto != leftAuto ||
                              verticalTopAuto != topAuto ||
                              verticalRightAuto != rightAuto ||
                              verticalBottomAuto != bottomAuto;
            verticalMargin = nextMargin;
            verticalLeftAuto = leftAuto;
            verticalTopAuto = topAuto;
            verticalRightAuto = rightAuto;
            verticalBottomAuto = bottomAuto;
            var margins = TextBlockVerticalBlockLayout.ResolveMargins(blockMarginTopValues,
                blockMarginBottomValues, contentHeight, settings);
            var blockSpacingMargins = TextBlockVerticalBlockLayout.ResolveBlockMargins(
                blockMarginRightValues, blockMarginLeftValues, contentWidth, settings);
            var inlineWidths = TextBlockVerticalBlockLayout.ResolveInlineWidths(
                blockWidthValues, contentHeight, settings);
            var blockMarginsChanged = margins.Length != verticalBlockMargins.Length ||
                                      blockSpacingMargins.Length != verticalBlockSpacingMargins.Length;
            for (var index = 0; !blockMarginsChanged && index < margins.Length; ++index)
            {
                blockMarginsChanged = !margins[index].Equals(verticalBlockMargins[index]) ||
                                      !blockSpacingMargins[index].Equals(verticalBlockSpacingMargins[index]);
            }
            if (!force &&
                hasVerticalLayoutMetrics &&
                !blockMarginsChanged &&
                Mathf.Approximately(verticalContentViewportWidth, contentWidth) &&
                Mathf.Approximately(verticalContentViewportHeight, contentHeight))
            {
                return marginChanged || autoChanged;
            }

            var scale = settings.Sizing.HasValue
                ? settings.Sizing.Value.EffectiveFontSize / Mathf.Max(0.1f, settings.TextStyle.size)
                : 1f;
            if (!settings.Sizing.HasValue && ShouldApplyAutoFontSize(settings) &&
                settings.VerticalHeightMode != TextHeightMode.Auto)
            {
                var bounds = TextAutoFontSizeSettings.Default;
                bounds.fontSizeMin = settings.MinSize;
                bounds.fontSizeMax = settings.MaxSize;
                bounds.Normalize();
                scale = TextAutoFontSizeScale.SearchFit(candidate =>
                {
                    var virtualWidth = contentWidth / candidate;
                    var virtualHeight = contentHeight / candidate;
                    var measured = TextBlockVerticalBlockLayout.Layout(targetParagraphs,
                        UsesFiniteVerticalInlineExtent(settings)
                            ? virtualHeight
                            : float.PositiveInfinity,
                        settings.ParagraphStyle.paragraphSpacing, margins, blockSpacingMargins,
                        inlineWidths).PhysicalSize;
                    return measured.x <= virtualWidth && measured.y <= virtualHeight;
                },
                    bounds.fontSizeMin / settings.TextStyle.size,
                    bounds.fontSizeMax / settings.TextStyle.size);
            }
            var inlineExtent = UsesFiniteVerticalInlineExtent(settings)
                ? contentHeight / scale
                : float.PositiveInfinity;
            var metrics = TextBlockVerticalBlockLayout.Layout(targetParagraphs, inlineExtent,
                settings.ParagraphStyle.paragraphSpacing, margins, blockSpacingMargins, inlineWidths);

            verticalBlockMargins = margins;
            verticalBlockSpacingMargins = blockSpacingMargins;
            verticalContentViewportWidth = contentWidth;
            verticalContentViewportHeight = contentHeight;
            verticalLayoutMetrics = metrics;
            hasVerticalLayoutMetrics = true;
            verticalLayoutActive = true;
            fitScale = scale;
            paragraphContentWidth = metrics.PhysicalSize.x * scale;
            paragraphHeight = metrics.PhysicalSize.y * scale;
            layoutWidth = CeilToPositiveInt(contentWidth);
            layoutHeight = CeilToPositiveInt(contentHeight);
            return true;
        }

        private static bool MarginsEqual(ResolvedMargin left, ResolvedMargin right)
        {
            return Mathf.Approximately(left.Left, right.Left) &&
                   Mathf.Approximately(left.Top, right.Top) &&
                   Mathf.Approximately(left.Right, right.Right) &&
                   Mathf.Approximately(left.Bottom, right.Bottom);
        }

        private UnitySkiaRenderCommandList BuildVerticalRenderCommands(
            TextBlockRenderTargetSettings settings,
            TextBlockRenderViewport viewport,
            Vector2Int outputSizePixels,
            UnityEngine.Object? logContext,
            out Vector2 paintPosition,
            out Rect clipRect)
        {
            var commands = new UnitySkiaRenderCommandList();
            paintPosition = Vector2.zero;
            clipRect = default;
            if (!hasVerticalLayoutMetrics || paragraphs.Count == 0)
            {
#if MILESTRO_RENDER_DEBUG_LOG
                Debug.LogWarning("No vertical paragraph built", logContext);
#endif
                return commands;
            }

            paintPosition = ResolveVerticalPaintOrigin(settings, viewport);
            clipRect = ResolveVerticalClipRect(settings, viewport, outputSizePixels);
            if (revealGraphemes >= 0f)
            {
                var cumulativeGraphemes = 0;
                for (var index = 0; index < paragraphs.Count; ++index)
                {
                    var count = paragraphs[index].GetGraphemeCount();
                    var localReveal = Mathf.Max(0f, revealGraphemes - cumulativeGraphemes);
                    commands.DrawParagraphRevealed(paragraphs[index],
                        paintPosition + verticalLayoutMetrics.FrameOffsets[index] * fitScale,
                        clipRect,
                        fitScale,
                        localReveal,
                        revealFadeGraphemes,
                        revealFadeOffsetY);
                    cumulativeGraphemes += count;
                }
            }
            else
            {
                for (var index = 0; index < paragraphs.Count; ++index)
                {
                    commands.DrawParagraph(paragraphs[index],
                        paintPosition + verticalLayoutMetrics.FrameOffsets[index] * fitScale, clipRect, fitScale);
                }
            }
            return commands;
        }

        private Vector2 ResolveVerticalPaintOrigin(TextBlockRenderTargetSettings settings,
            TextBlockRenderViewport viewport)
        {
            var isLeftToRight = settings.ParagraphStyle.writingMode == WritingMode.VerticalLr;
            var offsetY = verticalMargin.Top +
                          ResolveVerticalAutoOffsetY(verticalTopAuto,
                              verticalBottomAuto,
                              verticalContentViewportHeight,
                              new Rect(verticalLayoutMetrics.ContentBounds.position * fitScale,
                                  verticalLayoutMetrics.ContentBounds.size * fitScale)) -
                          scrollOffset.y - viewport.VisualScrollOffset.y;

            if (IsPagedOverflow(settings.TextOverflow) && !viewport.SliceOutput)
            {
                var activePage = ResolveActivePage(settings.TextOverflow);
                var pageExtentScaled = activePage.ContentExtent * fitScale;
                if (isLeftToRight)
                {
                    var autoOffsetX = ResolveVerticalLrAutoOffsetX(verticalLeftAuto,
                        verticalRightAuto,
                        verticalContentViewportWidth,
                        pageExtentScaled);
                    return new Vector2(
                        verticalMargin.Left + autoOffsetX - activePage.ContentStart * fitScale,
                        offsetY);
                }
                else
                {
                    var totalWidthScaled = verticalLayoutMetrics.PhysicalSize.x * fitScale;
                    var autoOffsetX = ResolveVerticalAutoOffsetX(verticalLeftAuto,
                        verticalRightAuto,
                        verticalContentViewportWidth,
                        pageExtentScaled);
                    var rightEdgeInViewport = verticalMargin.Left + Mathf.Max(0f, autoOffsetX) +
                                              Mathf.Min(verticalContentViewportWidth, pageExtentScaled);
                    return new Vector2(
                        rightEdgeInViewport - (totalWidthScaled - activePage.ContentStart * fitScale),
                        offsetY);
                }
            }

            var paragraphWidth = verticalLayoutMetrics.PhysicalSize.x * fitScale;
            if (isLeftToRight)
            {
                return new Vector2(
                    verticalMargin.Left +
                    ResolveVerticalLrAutoOffsetX(verticalLeftAuto,
                        verticalRightAuto,
                        verticalContentViewportWidth,
                        paragraphWidth) -
                    scrollOffset.x - viewport.VisualScrollOffset.x,
                    offsetY);
            }

            return new Vector2(
                verticalMargin.Left +
                ResolveVerticalAutoOffsetX(verticalLeftAuto,
                    verticalRightAuto,
                    verticalContentViewportWidth,
                    paragraphWidth) +
                scrollOffset.x + viewport.VisualScrollOffset.x,
                offsetY);
        }

        private static float ResolveVerticalLrAutoOffsetX(bool leftAuto,
            bool rightAuto,
            float viewportWidth,
            float paragraphWidth)
        {
            if (!FloatUtil.IsFinite(viewportWidth) || !FloatUtil.IsFinite(paragraphWidth))
            {
                return 0f;
            }

            var spare = viewportWidth - paragraphWidth;
            if (spare <= 0f)
            {
                return 0f;
            }

            if (leftAuto && rightAuto)
            {
                return spare * 0.5f;
            }

            return leftAuto ? spare : 0f;
        }

        private static float ResolveVerticalAutoOffsetX(bool leftAuto,
            bool rightAuto,
            float viewportWidth,
            float paragraphWidth)
        {
            if (!FloatUtil.IsFinite(viewportWidth) || !FloatUtil.IsFinite(paragraphWidth))
            {
                return 0f;
            }

            var spare = viewportWidth - paragraphWidth;
            if (spare <= 0f)
            {
                return spare;
            }

            if (leftAuto && rightAuto)
            {
                return spare * 0.5f;
            }

            return rightAuto ? 0f : spare;
        }

        private static float ResolveVerticalAutoOffsetY(bool topAuto,
            bool bottomAuto,
            float viewportHeight,
            Rect contentBounds)
        {
            if ((!topAuto && !bottomAuto) ||
                !FloatUtil.IsFinite(viewportHeight) ||
                !FloatUtil.IsFinite(contentBounds.yMin) ||
                !FloatUtil.IsFinite(contentBounds.height) ||
                contentBounds.height <= 0f)
            {
                return 0f;
            }

            var spare = viewportHeight - contentBounds.height;
            if (spare <= 0f)
            {
                return 0f;
            }

            if (topAuto && bottomAuto)
            {
                return spare * 0.5f - contentBounds.yMin;
            }

            return topAuto ? spare - contentBounds.yMin : -contentBounds.yMin;
        }

        private void ResetVerticalAutoMargins()
        {
            verticalLeftAuto = false;
            verticalTopAuto = false;
            verticalRightAuto = false;
            verticalBottomAuto = false;
        }

        private Rect ResolveVerticalClipRect(TextBlockRenderTargetSettings settings,
            TextBlockRenderViewport viewport,
            Vector2Int outputSizePixels)
        {
            if (settings.TextOverflow == TextOverflow.Overflow || viewport.SliceOutput)
            {
                return new Rect(0f, 0f, outputSizePixels.x, outputSizePixels.y);
            }

            var clipHeight = Mathf.Max(0f,
                Mathf.Min(verticalContentViewportHeight, outputSizePixels.y - verticalMargin.Top));
            if (IsPagedOverflow(settings.TextOverflow))
            {
                var activePage = ResolveActivePage(settings.TextOverflow);
                var pageExtentScaled = Mathf.Max(0f, activePage.ContentExtent * fitScale);
                var isLeftToRight = settings.ParagraphStyle.writingMode == WritingMode.VerticalLr;
                var autoOffsetX = isLeftToRight
                    ? ResolveVerticalLrAutoOffsetX(verticalLeftAuto,
                        verticalRightAuto,
                        verticalContentViewportWidth,
                        pageExtentScaled)
                    : ResolveVerticalAutoOffsetX(verticalLeftAuto,
                        verticalRightAuto,
                        verticalContentViewportWidth,
                        pageExtentScaled);
                var clipX = verticalMargin.Left + Mathf.Max(0f, autoOffsetX);
                var maxWidth = Mathf.Max(0f,
                    Mathf.Min(verticalContentViewportWidth, outputSizePixels.x - clipX));
                return new Rect(clipX,
                    verticalMargin.Top,
                    Mathf.Min(maxWidth, pageExtentScaled),
                    clipHeight);
            }

            return new Rect(verticalMargin.Left,
                verticalMargin.Top,
                Mathf.Min(verticalContentViewportWidth, outputSizePixels.x - verticalMargin.Left),
                clipHeight);
        }

        private IReadOnlyList<TextBlockLinkGeometry> BuildVerticalLinkGeometry(
            IReadOnlyList<Paragraph> source,
            IReadOnlyList<RichTextParser.LinkAnnotation> links)
        {
            var isPaged = IsPagedOverflow(currentTextOverflow);
            var activePage = isPaged ? ResolveActivePage(currentTextOverflow) : default;
            var geometry = new List<TextBlockLinkGeometry>(links.Count);
            foreach (var link in links)
            {
                var linkStart = isPaged ? Math.Max(link.StartUtf16, activePage.StartUtf16) : link.StartUtf16;
                var linkEnd = isPaged ? Math.Min(link.EndUtf16, activePage.EndUtf16) : link.EndUtf16;
                var rects = new List<Rect>();
                var blockRanges = new List<TextBlockLinkBlockRange>();
                if (linkStart < linkEnd)
                {
                    for (var index = 0; index < source.Count; ++index)
                    {
                        var blockStart = blockStartsUtf16[index];
                        var blockEnd = blockStart + blockPlainTexts[index].Length;
                        var localStart = Math.Max(linkStart, blockStart);
                        var localEnd = Math.Min(linkEnd, blockEnd);
                        if (localStart < localEnd)
                        {
                            var offset = verticalLayoutMetrics.FrameOffsets[index];
                            foreach (var rect in source[index].GetRectsForRange(localStart - blockStart,
                                         localEnd - blockStart))
                            {
                                rects.Add(new Rect(rect.position + offset, rect.size));
                            }
                            blockRanges.Add(new TextBlockLinkBlockRange(index,
                                localStart - blockStart,
                                localEnd - blockStart,
                                offset));
                        }
                    }
                }

                geometry.Add(new TextBlockLinkGeometry(link.Occurrence, rects, blockRanges));
            }

            return geometry;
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

            var ready = useScreenSpaceRasterization
                ? currentSurface.TryEnsureScreenSpace(sizePixels,
                    desiredRasterScale,
                    colorSpace,
                    logContext,
                    out changed)
                : currentSurface.EnsureExact(sizePixels, colorSpace, out changed);
            if (changed)
            {
                MarkOutputChanged();
            }

            return ready;
        }

        private bool TrySubmit(UnitySkiaRenderCommandList commands,
            bool hasHitGeometry,
            TextBlockLinkGeometrySnapshot hitGeometry)
        {
            if (surface == null)
            {
                throw new InvalidOperationException("Milestro TextBlock render target has no surface.");
            }

            if (!linkGeometryPublication.RequiresControlledSubmission && !hasHitGeometry)
            {
                if (!surface.TrySubmit(commands))
                {
                    return false;
                }

                linkGeometryPublication.TrackOrdinarySubmission();
                Freshness.Accept(surface.SupportsTextLabelFastSubmit);
                return true;
            }

            if (!linkGeometryPublication.TryBegin(hasHitGeometry, hitGeometry, out var token))
            {
                throw new InvalidOperationException("Milestro TextBlock render target already has a pending submission.");
            }

            pendingCompletionToken = token;
            try
            {
                if (surface.TrySubmit(commands))
                {
                    Freshness.Accept(surface.SupportsTextLabelFastSubmit);
                    return true;
                }
            }
            catch
            {
                linkGeometryPublication.Cancel(token, out _);
                pendingCompletionToken = 0;
                throw;
            }

            linkGeometryPublication.Cancel(token, out _);
            pendingCompletionToken = 0;
            return false;
        }

        private void SetSurface(ManagedRenderTextureSurface nextSurface)
        {
            surface = nextSurface;
            surface.RenderEventCompleted += HandleRenderEventCompleted;
        }

        private void DisposeSurface()
        {
            Freshness.DiscardPending();
            if (surface == null)
            {
                return;
            }

            surface.RenderEventCompleted -= HandleRenderEventCompleted;
            surface.Dispose();
            surface = null;
            linkGeometryPublication.Reset();
            pendingCompletionToken = 0;
            pendingViewport = default;
            pendingColorSpace = default;
        }

        private void ClearSurfaceOutput()
        {
            if (surface == null)
            {
                return;
            }

            DisposeSurface();
            MarkOutputChanged();
        }

        private void HandleRenderEventCompleted(UnitySkiaRenderTextureSurface.RenderSubmissionStatus status)
        {
            if (!linkGeometryPublication.HasPending)
            {
                if (!linkGeometryPublication.CompleteOrdinarySubmission())
                {
                    return;
                }

                HandleCompletedOutput(status);
                RenderEventCompleted?.Invoke(status);
                return;
            }

            var token = pendingCompletionToken;
            if (!linkGeometryPublication.Complete(token, status, out var needsRebuild))
            {
                return;
            }

            pendingCompletionToken = 0;
            pendingViewport = default;
            pendingColorSpace = default;
            paintChanged |= needsRebuild;

            HandleCompletedOutput(status);
            RenderEventCompleted?.Invoke(status);
        }

        private void HandleCompletedOutput(UnitySkiaRenderTextureSurface.RenderSubmissionStatus status)
        {
            if (status == UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn)
            {
                Freshness.Complete(Time.frameCount);
                MarkOutputChanged();
            }
            else
            {
                Freshness.DiscardPending();
                paintChanged = true;
            }
        }

        private List<Paragraph> BuildParagraphs(TextBlockRenderTargetSettings settings,
            Vector2Int layoutSizePixels,
            RichTextParser.ParagraphPayload payload,
            float verticalInlineExtent = float.PositiveInfinity)
        {
            using var measurement = TextPipelineDiagnostics.Measure(TextPipelineStage.ParagraphBuild);
            TextPipelineDiagnostics.Record(TextPipelineCounter.ParagraphBuilds);
            var profiling = TextBlockPipelineProfiler.Enabled;
            var result = CreateParagraphs(settings, payload, verticalInlineExtent);
            string plainText;
            using (profiling ? TextBlockPipelineProfiler.PlainTextMarker.Auto() : default)
            {
                plainText = PlainText(payload);
            }
            activePayload = payload;
            linkAnnotations = payload.Links.Count == 0
                ? Array.Empty<RichTextParser.LinkAnnotation>()
                : new List<RichTextParser.LinkAnnotation>(payload.Links);
            elementAnnotations = payload.Elements.Count == 0
                ? Array.Empty<RichTextParser.ParagraphPayload.ElementAnnotation>()
                : new List<RichTextParser.ParagraphPayload.ElementAnnotation>(payload.Elements);
            placeholderAnnotations = new List<RichTextParser.PlaceholderAnnotation>(payload.Placeholders);
            timelineEvents = payload.TimelineEvents.Count == 0
                ? Array.Empty<RichTextParser.NarrativeTimelineEvent>()
                : new List<RichTextParser.NarrativeTimelineEvent>(payload.TimelineEvents);
            using (profiling ? TextBlockPipelineProfiler.BlockMetadataMarker.Auto() : default)
            {
                CaptureBlockMetadata(payload, settings);
            }
            using (profiling ? TextBlockPipelineProfiler.ContentSnapshotMarker.Auto() : default)
            {
                if (!hasContentSource ||
                    contentDirty ||
                    !string.Equals(contentSource, settings.Content, StringComparison.Ordinal) ||
                    contentOverrideVersion != settings.OverridePayloadVersion)
                {
                    unchecked
                    {
                        ++contentVersion;
                        if (contentVersion == 0)
                        {
                            ++contentVersion;
                        }
                    }
                    contentSource = settings.Content;
                    contentOverrideVersion = settings.OverridePayloadVersion;
                    contentDirty = false;
                    hasContentSource = true;
                }
                contentSnapshot = new TextBlockContentSnapshot(contentVersion, plainText, linkAnnotations);
                hasContentSnapshot = true;
            }
            return result;
        }

        private void CaptureBlockMetadata(RichTextParser.ParagraphPayload payload,
            TextBlockRenderTargetSettings settings)
        {
            blockStartsUtf16.Clear();
            blockPlainTexts.Clear();
            blockMarginTopValues.Clear();
            blockMarginRightValues.Clear();
            blockMarginBottomValues.Clear();
            blockMarginLeftValues.Clear();
            blockWidthValues.Clear();
            blockPhysicalAligns.Clear();
            blockForcePageBreaks.Clear();
            hasHeightDependentBlockMargins = false;
            foreach (var block in payload.Blocks)
            {
                blockStartsUtf16.Add(block.StartUtf16);
                blockPlainTexts.Add(payload.GetPlainText(block));
                blockMarginTopValues.Add(block.Style.MarginTop);
                blockMarginRightValues.Add(block.Style.MarginRight);
                blockMarginBottomValues.Add(block.Style.MarginBottom);
                blockMarginLeftValues.Add(block.Style.MarginLeft);
                blockWidthValues.Add(block.Style.Width);
                blockForcePageBreaks.Add(block.ForcePageBreak);
                hasHeightDependentBlockMargins |= IsHeightDependent(block.Style.MarginTop) ||
                                                  IsHeightDependent(block.Style.MarginBottom) ||
                                                  block.Style.MarginRight.Unit == MarginUnit.Vh ||
                                                  block.Style.MarginLeft.Unit == MarginUnit.Vh;

                var align = block.Style.TextAlign ??
                            payload.ParagraphStyle.TextAlign ??
                            settings.ParagraphStyle.textAlign;
                var direction = block.Style.TextDirection ??
                                payload.ParagraphStyle.TextDirection ??
                                settings.ParagraphStyle.textDirection;
                blockPhysicalAligns.Add(PhysicalAlign(align, direction));
            }
        }

        private static TextAlign PhysicalAlign(TextAlign align, TextDirection direction)
        {
            switch (align)
            {
                case TextAlign.Start:
                    return direction == TextDirection.Rtl ? TextAlign.Right : TextAlign.Left;
                case TextAlign.End:
                    return direction == TextDirection.Rtl ? TextAlign.Left : TextAlign.Right;
                case TextAlign.Justify:
                    return TextAlign.Left;
                default:
                    return align;
            }
        }

        private static bool IsHeightDependent(MarginValue value)
        {
            return !value.Auto &&
                   (value.Unit == MarginUnit.ContainerPercent || value.Unit == MarginUnit.Vh);
        }

        private IReadOnlyList<TextBlockElementGeometry> BuildElementGeometry(
            IReadOnlyList<Paragraph> source,
            IReadOnlyList<RichTextParser.ParagraphPayload.ElementAnnotation> elements,
            float visualScrollOffsetX)
        {
            var result = new List<TextBlockElementGeometry>(elements.Count);
            foreach (var element in elements)
            {
                var hasGeometry = false;
                var outputRect = default(Rect);
                for (var blockIndex = 0; blockIndex < source.Count; ++blockIndex)
                {
                    var blockStart = blockStartsUtf16[blockIndex];
                    var blockEnd = blockStart + blockPlainTexts[blockIndex].Length;
                    var localStart = Math.Max(element.StartUtf16, blockStart);
                    var localEnd = Math.Min(element.EndUtf16, blockEnd);
                    if (localStart >= localEnd)
                    {
                        continue;
                    }

                    var offset = ResolveElementFrameOffset(blockIndex, visualScrollOffsetX);
                    foreach (var rect in source[blockIndex].GetRectsForRange(localStart - blockStart,
                                 localEnd - blockStart))
                    {
                        var positioned = new Rect(rect.position + offset, rect.size);
                        outputRect = hasGeometry ? UnionRect(outputRect, positioned) : positioned;
                        hasGeometry = true;
                    }
                }

                if (!hasGeometry)
                {
                    var blockIndex = ResolveElementPositionBlock(element);
                    if (blockIndex >= 0 && blockIndex < source.Count &&
                        source[blockIndex].TryGetPositionAtUtf16(element.StartUtf16 - blockStartsUtf16[blockIndex],
                            out var position))
                    {
                        position += ResolveElementFrameOffset(blockIndex, visualScrollOffsetX);
                        outputRect = new Rect(position, Vector2.zero);
                        hasGeometry = true;
                    }
                }

                var contentRect = outputRect;
                if (hasGeometry && !verticalLayoutActive)
                {
                    var scale = fitScale > 0f && FloatUtil.IsFinite(fitScale) ? fitScale : 1f;
                    contentRect.x += (scrollOffset.x + visualScrollOffsetX) / scale;
                }

                result.Add(new TextBlockElementGeometry(element.Occurrence,
                    hasGeometry,
                    contentRect,
                    outputRect));
            }

            return result;
        }

        private int ResolveElementPositionBlock(RichTextParser.ParagraphPayload.ElementAnnotation element)
        {
            if (element.BlockIndex >= 0 && element.BlockIndex < blockStartsUtf16.Count)
            {
                return element.BlockIndex;
            }

            for (var index = 0; index < blockStartsUtf16.Count; ++index)
            {
                if (element.StartUtf16 >= blockStartsUtf16[index] &&
                    element.StartUtf16 <= blockStartsUtf16[index] + blockPlainTexts[index].Length)
                {
                    return index;
                }
            }

            return -1;
        }

        private Vector2 ResolveElementFrameOffset(int blockIndex, float visualScrollOffsetX)
        {
            if (verticalLayoutActive)
            {
                return verticalLayoutMetrics.FrameOffsets[blockIndex];
            }

            var paintOffsetX = TextBlockNoWrapHorizontalLayout.ResolvePaintOffsetX(
                blockIndex < blockAlignmentOffsetsX.Count ? blockAlignmentOffsetsX[blockIndex] : 0f,
                scrollOffset.x,
                visualScrollOffsetX);
            var blockLeft = blockIndex < blockMarginLefts.Count ? blockMarginLefts[blockIndex] : 0f;
            var top = blockIndex < blockTops.Count ? blockTops[blockIndex] : 0f;
            return new Vector2(blockLeft + paintOffsetX / fitScale, top);
        }

        private static Rect UnionRect(Rect left, Rect right)
        {
            return Rect.MinMaxRect(Mathf.Min(left.xMin, right.xMin),
                Mathf.Min(left.yMin, right.yMin),
                Mathf.Max(left.xMax, right.xMax),
                Mathf.Max(left.yMax, right.yMax));
        }

        private IReadOnlyList<TextBlockLinkGeometry> BuildLinkGeometry(
            IReadOnlyList<Paragraph> source,
            IReadOnlyList<RichTextParser.LinkAnnotation> links,
            float visualScrollOffsetX)
        {
            var isPaged = IsPagedOverflow(currentTextOverflow);
            var activePage = isPaged ? ResolveActivePage(currentTextOverflow) : default;
            var geometry = new List<TextBlockLinkGeometry>(links.Count);
            foreach (var link in links)
            {
                var linkStart = isPaged ? Math.Max(link.StartUtf16, activePage.StartUtf16) : link.StartUtf16;
                var linkEnd = isPaged ? Math.Min(link.EndUtf16, activePage.EndUtf16) : link.EndUtf16;
                var rects = new List<Rect>();
                var blockRanges = new List<TextBlockLinkBlockRange>();
                if (linkStart < linkEnd)
                {
                    for (var blockIndex = 0; blockIndex < source.Count; ++blockIndex)
                    {
                        var blockStart = blockStartsUtf16[blockIndex];
                        var blockEnd = blockStart + blockPlainTexts[blockIndex].Length;
                        var localStart = Math.Max(linkStart, blockStart);
                        var localEnd = Math.Min(linkEnd, blockEnd);
                        if (localStart >= localEnd)
                        {
                            continue;
                        }

                        var blockRects = source[blockIndex].GetRectsForRange(localStart - blockStart,
                            localEnd - blockStart);
                        var top = blockIndex < blockTops.Count ? blockTops[blockIndex] : 0f;
                        var paintOffsetX = TextBlockNoWrapHorizontalLayout.ResolvePaintOffsetX(
                            blockIndex < blockAlignmentOffsetsX.Count ? blockAlignmentOffsetsX[blockIndex] : 0f,
                            scrollOffset.x,
                            visualScrollOffsetX);
                        var blockLeft = blockIndex < blockMarginLefts.Count ? blockMarginLefts[blockIndex] : 0f;
                        var offsetX = blockLeft + paintOffsetX / fitScale;
                        foreach (var rect in blockRects)
                        {
                            rects.Add(new Rect(rect.x + offsetX, rect.y + top, rect.width, rect.height));
                        }
                        blockRanges.Add(new TextBlockLinkBlockRange(blockIndex,
                            localStart - blockStart,
                            localEnd - blockStart,
                            new Vector2(offsetX, top)));
                    }
                }

                geometry.Add(new TextBlockLinkGeometry(link.Occurrence, rects, blockRanges));
            }

            return geometry;
        }

        private List<Paragraph> CreateParagraphs(TextBlockRenderTargetSettings settings,
            RichTextParser.ParagraphPayload payload,
            float verticalInlineExtent)
        {
            var profiling = TextBlockPipelineProfiler.Enabled;
            if (stylesChanged || cachedParagraphStyle == null || cachedTextStyle == null)
            {
                using (profiling ? TextBlockPipelineProfiler.CreateBaseStylesMarker.Auto() : default)
                {
                    cachedParagraphStyle?.Dispose();
                    cachedTextStyle?.Dispose();
                    cachedParagraphStyle = settings.ParagraphStyle.ToParagraphStyle(
                        settings.TextOverflow == TextOverflow.Ellipsis);
                    cachedTextStyle = settings.TextStyle.ToTextStyle();
                }
                stylesChanged = false;
            }
            var paragraphStyle = cachedParagraphStyle!;
            var textStyle = cachedTextStyle!;

            TextBlockVerticalLayoutSupport.ValidatePayload(payload, settings);
            using (profiling ? TextBlockPipelineProfiler.CreateNativeParagraphsMarker.Auto() : default)
            {
                IDisposable? indentScope = null;
                if (TextBlockVerticalLayoutSupport.IsVertical(settings))
                {
                    indentScope = TextBlockVerticalLayoutSupport.UseRepresentableVerticalIndent(
                        payload,
                        verticalInlineExtent,
                        settings.TextStyle.size,
                        out _);
                }
                try
                {
                    return payload.ToParagraphs(paragraphStyle, textStyle);
                }
                finally
                {
                    indentScope?.Dispose();
                }
            }
        }

        private static void ValidateMargin(Margin margin)
        {
            margin.Normalize();
        }

        private bool ResizeParagraphs(IReadOnlyList<Paragraph> targetParagraphs,
            TextBlockRenderTargetSettings settings,
            Vector2Int layoutSizePixels,
            bool force = false)
        {
            if (targetParagraphs.Count == 0)
            {
                fitScale = settings.Sizing.HasValue
                    ? settings.Sizing.Value.EffectiveFontSize / Mathf.Max(0.1f, settings.TextStyle.size)
                    : 1f;
                paragraphContentWidth = 0f;
                paragraphHeight = 0f;
                return false;
            }

            if (settings.Sizing.HasValue)
            {
                return ResizeResolvedParagraphs(targetParagraphs, settings, layoutSizePixels, force);
            }

            if (ShouldUseWideNoWrapLayout(settings))
            {
                return ResizeNoWrapParagraphs(targetParagraphs, settings, layoutSizePixels, force);
            }

            var viewportWidth = ContentViewportWidth(settings, layoutSizePixels);
            var alignmentChanged = ClearBlockAlignmentOffsets();

            if (!ShouldApplyAutoFontSize(settings))
            {
                fitScale = 1f;
                if (viewportWidth == layoutWidth && !force &&
                    (!hasHeightDependentBlockMargins || layoutSizePixels.y == layoutHeight))
                {
                    return alignmentChanged;
                }

                layoutWidth = viewportWidth;
                layoutHeight = layoutSizePixels.y;
                ResolveBlockMargins(settings, layoutSizePixels);
                ResolveBlockLayoutWidths(layoutWidth);
                for (var index = 0; index < targetParagraphs.Count; ++index)
                {
                    targetParagraphs[index].Layout(blockLayoutWidths[index]);
                }
                paragraphContentWidth = layoutWidth;
                var stackHeight = RestackBlocks(targetParagraphs, settings);
                ResolveWrapVisualBounds(targetParagraphs, layoutWidth);
                paragraphHeight = Mathf.Max(0f, stackHeight);
                return true;
            }

            return ResizeAutoFontSizeWrapParagraphs(targetParagraphs,
                settings,
                layoutSizePixels,
                viewportWidth,
                force,
                alignmentChanged);
        }

        private bool ResizeResolvedParagraphs(IReadOnlyList<Paragraph> targetParagraphs,
            TextBlockRenderTargetSettings settings,
            Vector2Int layoutSizePixels,
            bool force)
        {
            var sizing = settings.Sizing!.Value;
            var scale = sizing.EffectiveFontSize / Mathf.Max(0.1f, settings.TextStyle.size);
            var wraps = settings.WrapMode == TextBlockWrapMode.Wrap && !settings.ParagraphStyle.singleLine;
            if (!wraps && ShouldUseWideNoWrapLayout(settings))
            {
                return ResizeNoWrapParagraphs(targetParagraphs, settings, layoutSizePixels, force);
            }
            var contentWidth = wraps
                ? Mathf.Max(0.01f, (layoutSizePixels.x - sizing.Margin.FixedHorizontalSize) / Mathf.Max(0.001f, scale))
                : Mathf.Max(0.01f, (sizing.UsedWidth - sizing.Margin.FixedHorizontalSize) / Mathf.Max(0.001f, scale));
            var nextLayoutWidth = CeilToPositiveInt(contentWidth);
            var changed = force || layoutWidth != nextLayoutWidth || !Mathf.Approximately(fitScale, scale) ||
                          (hasHeightDependentBlockMargins && layoutSizePixels.y != layoutHeight);
            if (!changed)
            {
                return false;
            }
            layoutWidth = nextLayoutWidth;
            layoutHeight = layoutSizePixels.y;
            fitScale = scale;
            ClearBlockAlignmentOffsets();
            ResolveBlockMargins(settings, layoutSizePixels);
            ResolveBlockLayoutWidths(nextLayoutWidth);
            blockHeights.Clear();
            paragraphContentWidth = 0f;
            for (var index = 0; index < targetParagraphs.Count; ++index)
            {
                var paragraph = targetParagraphs[index];
                paragraph.Layout(blockLayoutWidths[index]);
                blockHeights.Add(Mathf.Max(0f, paragraph.Height));
                paragraphContentWidth = Mathf.Max(paragraphContentWidth,
                    wraps ? paragraph.LongestLine : paragraph.MaxIntrinsicWidth);
            }
            var rawHeight = TextBlockBlockStack.Layout(blockHeights,
                blockMarginTops,
                blockMarginBottoms,
                settings.ParagraphStyle.paragraphSpacing,
                blockTops);
            paragraphHeight = rawHeight * scale;
            ResolveWrapVisualBounds(targetParagraphs, layoutWidth);
            return changed;
        }

        private bool ClearBlockAlignmentOffsets()
        {
            var hadOffset = false;
            for (var index = 0; index < blockAlignmentOffsetsX.Count; ++index)
            {
                hadOffset |= !Mathf.Approximately(blockAlignmentOffsetsX[index], 0f);
            }
            blockAlignmentOffsetsX.Clear();
            return hadOffset;
        }

        private void ResolveBlockMargins(TextBlockRenderTargetSettings settings, Vector2Int layoutSizePixels)
        {
            blockMarginTops.Clear();
            blockMarginRights.Clear();
            blockMarginBottoms.Clear();
            blockMarginLefts.Clear();
            blockWidths.Clear();
            var referenceSize = settings.Sizing.HasValue ? settings.MarginReferenceSize :
                new Vector2(layoutSizePixels.x, layoutSizePixels.y);
            var scale = settings.Sizing.HasValue
                ? settings.Sizing.Value.EffectiveFontSize / Mathf.Max(0.1f, settings.TextStyle.size)
                : 1f;
            var context = new MarginResolveContext(referenceSize.x,
                referenceSize.y,
                settings.Sizing.HasValue
                    ? settings.Sizing.Value.EffectiveFontSize
                    : settings.TextStyle.size);
            for (var index = 0; index < blockMarginTopValues.Count; ++index)
            {
                blockMarginTops.Add(blockMarginTopValues[index].Resolve(context, MarginAxis.Vertical) / scale);
                blockMarginRights.Add(blockMarginRightValues[index].Resolve(context, MarginAxis.Horizontal) / scale);
                blockMarginBottoms.Add(blockMarginBottomValues[index].Resolve(context, MarginAxis.Vertical) / scale);
                blockMarginLefts.Add(blockMarginLeftValues[index].Resolve(context, MarginAxis.Horizontal) / scale);
                blockWidths.Add(blockWidthValues[index]?.Resolve(context, MarginAxis.Horizontal) / scale ??
                                float.PositiveInfinity);
            }
        }

        private void ResolveBlockLayoutWidths(float containingWidth)
        {
            blockLayoutWidths.Clear();
            for (var index = 0; index < blockMarginLefts.Count; ++index)
            {
                var availableWidth = containingWidth - blockMarginLefts[index] - blockMarginRights[index];
                blockLayoutWidths.Add(Math.Max(1f, Math.Min(availableWidth, blockWidths[index])));
            }
        }

        private float RestackBlocks(IReadOnlyList<Paragraph> targetParagraphs,
            TextBlockRenderTargetSettings settings)
        {
            blockHeights.Clear();
            for (var index = 0; index < targetParagraphs.Count; ++index)
            {
                blockHeights.Add(Mathf.Max(0f, targetParagraphs[index].Height));
            }

            return TextBlockBlockStack.Layout(blockHeights,
                blockMarginTops,
                blockMarginBottoms,
                settings.ParagraphStyle.paragraphSpacing,
                blockTops);
        }

        private void ResolveWrapVisualBounds(IReadOnlyList<Paragraph> targetParagraphs, float width)
        {
            var left = float.MaxValue;
            var right = float.MinValue;
            for (var index = 0; index < targetParagraphs.Count; ++index)
            {
                var blockWidth = index < blockLayoutWidths.Count ? blockLayoutWidths[index] : width;
                var blockLeft = index < blockMarginLefts.Count ? blockMarginLefts[index] : 0f;
                var visualWidth = Mathf.Clamp(targetParagraphs[index].LongestLine, 0f, blockWidth);
                var visualLeft = blockLeft +
                                 ResolveVisualLeft(blockPhysicalAligns[index], visualWidth, blockWidth);
                left = Math.Min(left, visualLeft);
                right = Math.Max(right, visualLeft + visualWidth);
            }

            if (left > right)
            {
                paragraphVisualLeft = 0f;
                paragraphVisualWidth = 0f;
                return;
            }

            paragraphVisualLeft = left;
            paragraphVisualWidth = right - left;
        }

        private bool ShouldApplyAutoFontSize(TextBlockRenderTargetSettings settings)
        {
            return settings.AutoFontSize && settings.TextOverflow != TextOverflow.Ellipsis;
        }

        private bool ResizeAutoFontSizeWrapParagraphs(IReadOnlyList<Paragraph> targetParagraphs,
            TextBlockRenderTargetSettings settings,
            Vector2Int layoutSizePixels,
            int viewportWidth,
            bool force,
            bool alignmentChanged)
        {
            var viewportHeight = ContentViewportHeight(settings, layoutSizePixels);
            ResolveBlockMargins(settings, layoutSizePixels);
            float scale;
            var finalVirtualWidth = Mathf.Max(1, viewportWidth);
            var probeWidth = -1;
            var probeSize = Vector2.zero;
            scale = TextAutoFontSizeScale.SearchFit(candidate =>
            {
                var candidateWidth = CeilToPositiveInt(viewportWidth / candidate);
                if (candidateWidth != probeWidth)
                {
                    probeWidth = candidateWidth;
                    ResolveBlockLayoutWidths(candidateWidth);
                    for (var index = 0; index < targetParagraphs.Count; ++index)
                    {
                        targetParagraphs[index].Layout(blockLayoutWidths[index]);
                    }
                    probeSize = MeasureStackedContent(targetParagraphs, settings);
                }

                return probeSize;
            },
                viewportWidth,
                viewportHeight,
                settings.MinSize / settings.TextStyle.size,
                settings.MaxSize / settings.TextStyle.size);
            finalVirtualWidth = CeilToPositiveInt(viewportWidth / scale);
            if (probeWidth != finalVirtualWidth)
            {
                ResolveBlockLayoutWidths(finalVirtualWidth);
                for (var index = 0; index < targetParagraphs.Count; ++index)
                {
                    targetParagraphs[index].Layout(blockLayoutWidths[index]);
                }
            }
            else
            {
                ResolveBlockLayoutWidths(finalVirtualWidth);
            }

            var changed = alignmentChanged || force || finalVirtualWidth != layoutWidth;
            layoutWidth = finalVirtualWidth;
            var height = RestackBlocks(targetParagraphs, settings);
            var scaleChanged = !Mathf.Approximately(fitScale, scale);
            fitScale = scale;
            paragraphContentWidth = layoutWidth;

            var visualLeft = float.MaxValue;
            var visualRight = float.MinValue;
            for (var index = 0; index < targetParagraphs.Count; ++index)
            {
                var blockWidth = blockLayoutWidths[index] * fitScale;
                var visualWidth = Mathf.Clamp(targetParagraphs[index].LongestLine * fitScale, 0f, blockWidth);
                var left = blockMarginLefts[index] * fitScale +
                           ResolveVisualLeft(blockPhysicalAligns[index], visualWidth, blockWidth);
                visualLeft = Math.Min(visualLeft, left);
                visualRight = Math.Max(visualRight, left + visualWidth);
            }
            if (visualLeft > visualRight)
            {
                paragraphVisualLeft = 0f;
                paragraphVisualWidth = 0f;
            }
            else
            {
                paragraphVisualLeft = visualLeft;
                paragraphVisualWidth = visualRight - visualLeft;
            }
            paragraphHeight = height * fitScale;
            return changed || scaleChanged;
        }

        private Vector2 MeasureStackedContent(IReadOnlyList<Paragraph> targetParagraphs,
            TextBlockRenderTargetSettings settings)
        {
            blockHeights.Clear();
            var width = 0f;
            for (var index = 0; index < targetParagraphs.Count; ++index)
            {
                var targetParagraph = targetParagraphs[index];
                blockHeights.Add(Mathf.Max(0f, targetParagraph.Height));
                width = Math.Max(width, targetParagraph.LongestLine +
                                        blockMarginLefts[index] + blockMarginRights[index]);
            }

            var total = TextBlockBlockStack.Layout(blockHeights,
                blockMarginTops,
                blockMarginBottoms,
                settings.ParagraphStyle.paragraphSpacing,
                probeTops);
            return new Vector2(width, total);
        }

        private bool ResizeNoWrapParagraphs(IReadOnlyList<Paragraph> targetParagraphs,
            TextBlockRenderTargetSettings settings,
            Vector2Int layoutSizePixels,
            bool force)
        {
            var viewportWidth = ContentViewportWidth(settings, layoutSizePixels);
            var profiling = TextBlockPipelineProfiler.Enabled;
            ResolveBlockMargins(settings, layoutSizePixels);
            if (force)
            {
                blockContentWidths.Clear();
                for (var index = 0; index < targetParagraphs.Count; ++index)
                {
                    var plainText = index < blockPlainTexts.Count ? blockPlainTexts[index] : "";
                    using (profiling ? TextBlockPipelineProfiler.NoWrapProbeLayoutMarker.Auto() : default)
                    {
                        targetParagraphs[index].Layout(Paragraph.ResolveNoWrapProbeLayoutWidth(plainText,
                            settings.TextStyle.size,
                            Math.Max(1f, viewportWidth - blockMarginLefts[index] - blockMarginRights[index])));
                    }
                    using (profiling ? TextBlockPipelineProfiler.NoWrapMeasureMarker.Auto() : default)
                    {
                        blockContentWidths.Add(targetParagraphs[index].ResolveNoWrapContentWidth(plainText));
                    }
                }
            }

            var contentWidth = 0f;
            for (var index = 0; index < blockContentWidths.Count; ++index)
            {
                contentWidth = Math.Max(contentWidth, blockContentWidths[index] +
                                                     blockMarginLefts[index] + blockMarginRights[index]);
            }

            var unscaledHeight = 0f;
            var needsHeightProbe = !settings.Sizing.HasValue && ShouldApplyAutoFontSize(settings);
            if (needsHeightProbe)
            {
                unscaledHeight = RestackBlocks(targetParagraphs, settings);
            }

            paragraphContentWidth = contentWidth;
            var scale = settings.Sizing.HasValue
                ? settings.Sizing.Value.EffectiveFontSize / Mathf.Max(0.1f, settings.TextStyle.size)
                : 1f;
            if (needsHeightProbe)
            {
                scale = TextAutoFontSizeScale.Resolve(contentWidth,
                    unscaledHeight,
                    viewportWidth,
                    ContentViewportHeight(settings, layoutSizePixels),
                    settings.TextStyle.size,
                    settings.MinSize,
                    settings.MaxSize);
            }

            var virtualViewportWidth = settings.Sizing.HasValue ? viewportWidth / scale : viewportWidth;
            var newLayoutWidth = CeilToPositiveInt(Paragraph.ResolveNoWrapLayoutWidth(virtualViewportWidth, contentWidth));
            var widthChanged = newLayoutWidth != layoutWidth;
            layoutWidth = newLayoutWidth;
            ResolveBlockLayoutWidths(layoutWidth);
            if (widthChanged || force)
            {
                using (profiling ? TextBlockPipelineProfiler.NoWrapFinalLayoutMarker.Auto() : default)
                {
                    for (var index = 0; index < targetParagraphs.Count; ++index)
                    {
                        targetParagraphs[index].Layout(blockLayoutWidths[index]);
                    }
                }
            }
            using (profiling ? TextBlockPipelineProfiler.NoWrapHeightMarker.Auto() : default)
            {
                unscaledHeight = RestackBlocks(targetParagraphs, settings);
            }

            var scaleChanged = !Mathf.Approximately(fitScale, scale);
            fitScale = scale;

            var metricsChanged = false;
            var visualLeft = float.MaxValue;
            var visualRight = float.MinValue;
            for (var index = 0; index < targetParagraphs.Count; ++index)
            {
                var blockWidth = index < blockContentWidths.Count ? blockContentWidths[index] : 0f;
                var horizontalLayout = TextBlockNoWrapHorizontalLayout.Resolve(true,
                    blockPhysicalAligns[index],
                    settings.ParagraphStyle.textDirection,
                    Math.Max(0f, viewportWidth -
                                      (blockMarginLefts[index] + blockMarginRights[index]) * fitScale),
                    blockWidth * fitScale,
                    blockLayoutWidths[index] * fitScale);
                while (blockAlignmentOffsetsX.Count <= index)
                {
                    blockAlignmentOffsetsX.Add(0f);
                }
                if (!Mathf.Approximately(blockAlignmentOffsetsX[index], horizontalLayout.LayoutAlignmentOffset))
                {
                    blockAlignmentOffsetsX[index] = horizontalLayout.LayoutAlignmentOffset;
                    metricsChanged = true;
                }

                var left = blockMarginLefts[index] * fitScale + horizontalLayout.LogicalVisualLeft;
                var right = left + blockWidth * fitScale;
                visualLeft = Math.Min(visualLeft, left);
                visualRight = Math.Max(visualRight, right);
            }

            var nextVisualWidth = contentWidth * fitScale;
            var nextVisualLeft = visualLeft <= visualRight ? visualLeft : 0f;
            metricsChanged |= !Mathf.Approximately(paragraphVisualWidth, nextVisualWidth) ||
                              !Mathf.Approximately(paragraphVisualLeft, nextVisualLeft);
            paragraphVisualWidth = nextVisualWidth;
            paragraphVisualLeft = nextVisualLeft;
            paragraphHeight = unscaledHeight * fitScale;
            return widthChanged || force || metricsChanged || scaleChanged;
        }

        private bool UpdateScrollMetrics(TextBlockRenderTargetSettings settings,
            Vector2Int layoutSizePixels,
            Vector2Int outputSizePixels,
            TextBlockRenderViewport viewport)
        {
            if (verticalLayoutActive)
            {
                var verticalMargin = ResolveMargin(settings, layoutSizePixels);
                var verticalViewportSize = new Vector2(
                    ResolveVerticalContentWidth(settings, layoutSizePixels, verticalMargin),
                    ResolveVerticalContentHeight(settings, outputSizePixels, verticalMargin));
                var verticalContentSize = hasVerticalLayoutMetrics
                    ? verticalLayoutMetrics.PhysicalSize
                    : Vector2.zero;
                if (placeholderAnnotations.Count > 0 && hasVerticalLayoutMetrics)
                {
                    for (var index = 0; index < paragraphs.Count; ++index)
                    {
                        foreach (var rect in paragraphs[index].GetRectsForPlaceholders())
                        {
                            verticalContentSize.y = Mathf.Max(verticalContentSize.y,
                                rect.yMax + verticalLayoutMetrics.FrameOffsets[index].y);
                        }
                    }
                }
                verticalContentSize *= fitScale;
                var isPagedVertical = IsPagedOverflow(settings.TextOverflow);
                var verticalMaxScrollOffset = isPagedVertical
                    ? Vector2.zero
                    : new Vector2(
                        Mathf.Max(0f, verticalContentSize.x - verticalViewportSize.x),
                        Mathf.Max(0f, verticalContentSize.y - verticalViewportSize.y));
                var verticalHorizontalScrollState = isPagedVertical
                    ? default
                    : viewport.HorizontalScrollState.ResolveVertical(
                        verticalMaxScrollOffset.x,
                        viewport.HorizontalScrollRequest);
                var verticalScrollOffset = isPagedVertical
                    ? Vector2.zero
                    : new Vector2(
                        verticalHorizontalScrollState.ScrollX,
                        Mathf.Clamp(FloatUtil.IsFinite(viewport.RequestedScrollY)
                                ? viewport.RequestedScrollY
                                : 0f,
                            0f,
                            verticalMaxScrollOffset.y));

                var verticalChanged = viewportSize != verticalViewportSize ||
                                      contentSize != verticalContentSize ||
                                      maxScrollOffset != verticalMaxScrollOffset ||
                                      scrollOffset != verticalScrollOffset;
                viewportSize = verticalViewportSize;
                contentSize = verticalContentSize;
                maxScrollOffset = verticalMaxScrollOffset;
                scrollOffset = verticalScrollOffset;
                horizontalScrollState = verticalHorizontalScrollState;
                return verticalChanged;
            }

            var layoutViewportWidth = ContentViewportWidth(settings, layoutSizePixels);
            var nextViewportSize = new Vector2(layoutViewportWidth,
                ContentViewportHeight(settings, outputSizePixels));
            var useWideNoWrapLayout = ShouldUseWideNoWrapLayout(settings);
            var horizontalLayout = TextBlockNoWrapHorizontalLayout.Resolve(useWideNoWrapLayout,
                settings.ParagraphStyle.textAlign,
                settings.ParagraphStyle.textDirection,
                nextViewportSize.x,
                paragraphs.Count > 0 ? paragraphContentWidth * fitScale : 0f,
                paragraphs.Count > 0 ? layoutWidth * fitScale : 0f);
            var nextContentWidth = useWideNoWrapLayout
                ? horizontalLayout.ContentWidth
                : layoutViewportWidth;
            var nextContentSize = new Vector2(nextContentWidth, paragraphs.Count > 0 ? paragraphHeight : 0f);
            var isPagedHorizontal = IsPagedOverflow(settings.TextOverflow);
            var nextMaxScrollOffset = isPagedHorizontal
                ? Vector2.zero
                : new Vector2(
                    Mathf.Max(0f, nextContentSize.x - nextViewportSize.x),
                    Mathf.Max(0f, nextContentSize.y - nextViewportSize.y));
            var nextHorizontalScrollState = isPagedHorizontal
                ? default
                : viewport.ResolveHorizontalScroll(horizontalLayout);
            var nextScrollOffset = isPagedHorizontal
                ? Vector2.zero
                : new Vector2(
                    nextHorizontalScrollState.ScrollX,
                    viewport.SliceOutput
                        ? Mathf.Max(0f, FloatUtil.IsFinite(viewport.RequestedScrollY) ? viewport.RequestedScrollY : 0f)
                        : Mathf.Clamp(FloatUtil.IsFinite(viewport.RequestedScrollY) ? viewport.RequestedScrollY : 0f,
                            0f,
                            nextMaxScrollOffset.y));

            var changed = viewportSize != nextViewportSize ||
                          contentSize != nextContentSize ||
                          maxScrollOffset != nextMaxScrollOffset ||
                          scrollOffset != nextScrollOffset;

            viewportSize = nextViewportSize;
            contentSize = nextContentSize;
            maxScrollOffset = nextMaxScrollOffset;
            scrollOffset = nextScrollOffset;
            horizontalScrollState = nextHorizontalScrollState;
            return changed;
        }

        private int ContentViewportWidth(TextBlockRenderTargetSettings settings, Vector2Int containerSizePixels)
        {
            var margin = ResolveMargin(settings, containerSizePixels);
            return CeilToPositiveInt(containerSizePixels.x - margin.FixedHorizontalSize);
        }

        private int ContentViewportHeight(TextBlockRenderTargetSettings settings, Vector2Int containerSizePixels)
        {
            var margin = ResolveMargin(settings, containerSizePixels);
            return CeilToPositiveInt(containerSizePixels.y - margin.FixedVerticalSize);
        }

        private ResolvedMargin ResolveMargin(TextBlockRenderTargetSettings settings, Vector2Int containerSizePixels)
        {
            if (TextBlockVerticalLayoutSupport.IsVertical(settings))
            {
                if (settings.Sizing.HasValue)
                {
                    return settings.Sizing.Value.Margin;
                }

                var verticalContext = settings.VerticalMarginContext ??
                                      new MarginResolveContext(containerSizePixels.x,
                                          containerSizePixels.y,
                                          settings.TextStyle.size);
                return settings.Margin.ResolveVertical(verticalContext);
            }

            if (settings.Sizing.HasValue)
            {
                return settings.Sizing.Value.Margin;
            }

            return settings.Margin.Resolve(new MarginResolveContext(containerSizePixels.x,
                containerSizePixels.y,
                settings.TextStyle.size));
        }

        private float ResolveVerticalContentWidth(TextBlockRenderTargetSettings settings,
            Vector2Int layoutSizePixels,
            ResolvedMargin margin)
        {
            var allocatedWidth = settings.Sizing.HasValue
                ? settings.Sizing.Value.UsedWidth
                : layoutSizePixels.x;
            return Mathf.Max(0f, allocatedWidth - margin.FixedHorizontalSize);
        }

        private float ResolveVerticalContentHeight(TextBlockRenderTargetSettings settings,
            Vector2Int layoutSizePixels,
            ResolvedMargin margin)
        {
            var allocatedHeight = settings.Sizing.HasValue
                ? settings.Sizing.Value.UsedHeight
                : layoutSizePixels.y;
            return Mathf.Max(0f, allocatedHeight - margin.FixedVerticalSize);
        }

        internal float ResolveVerticalInlineExtent(TextBlockRenderTargetSettings settings,
            Vector2Int layoutSizePixels)
        {
            if (!UsesFiniteVerticalInlineExtent(settings))
            {
                return float.PositiveInfinity;
            }

            var margin = ResolveMargin(settings, layoutSizePixels);
            return ResolveVerticalContentHeight(settings, layoutSizePixels, margin);
        }

        private static bool UsesFiniteVerticalInlineExtent(TextBlockRenderTargetSettings settings)
        {
            return TextBlockVerticalBlockLayout.UsesFiniteInlineExtent(settings);
        }

        private static int CeilToPositiveInt(float value)
        {
            if (!FloatUtil.IsFinite(value) || value <= 0f)
            {
                return 1;
            }

            return value >= int.MaxValue ? int.MaxValue : Mathf.CeilToInt(value);
        }

        private static bool ShouldUseWideNoWrapLayout(TextBlockRenderTargetSettings settings)
        {
            if (settings.ParagraphStyle.singleLine)
            {
                return settings.TextOverflow != TextOverflow.Ellipsis;
            }

            return settings.WrapMode == TextBlockWrapMode.NoWrap;
        }

        private static float ResolveVisualLeft(TextAlign physicalAlign,
            float visualWidth,
            float containingWidth)
        {
            if (!FloatUtil.IsFinite(visualWidth) ||
                !FloatUtil.IsFinite(containingWidth) ||
                visualWidth <= 0f ||
                visualWidth >= containingWidth)
            {
                return 0f;
            }

            switch (physicalAlign)
            {
                case TextAlign.Center:
                    return (containingWidth - visualWidth) * 0.5f;
                case TextAlign.Right:
                    return containingWidth - visualWidth;
                default:
                    return 0f;
            }
        }

        private static string PlainText(RichTextParser.ParagraphPayload payload)
        {
            var builder = new StringBuilder();
            foreach (var block in payload.Blocks)
            {
                builder.Append(payload.GetPlainText(block));
            }

            return builder.ToString();
        }

        private IReadOnlyList<TextBlockPlaceholderGeometry> BuildPlaceholderGeometry(
            Vector2 paintPosition, Rect clipRect, float visualScrollOffsetX)
        {
            var isPaged = IsPagedOverflow(currentTextOverflow);
            var activePage = isPaged ? ResolveActivePage(currentTextOverflow) : default;
            var result = new List<TextBlockPlaceholderGeometry>(placeholderAnnotations.Count);
            foreach (var annotation in placeholderAnnotations)
            {
                var rect = default(Rect);
                var visible = false;
                var hasBox = false;
                var onActivePage = !isPaged ||
                                   (annotation.StartUtf16 >= activePage.StartUtf16 &&
                                    annotation.EndUtf16 <= activePage.EndUtf16);
                for (var index = 0; index < paragraphs.Count; ++index)
                {
                    var start = blockStartsUtf16[index];
                    if (annotation.StartUtf16 < start || annotation.EndUtf16 > start + blockPlainTexts[index].Length)
                        continue;
                    var boxes = paragraphs[index].GetRectsForRange(annotation.StartUtf16 - start,
                        annotation.EndUtf16 - start);
                    if (boxes.Count == 0) break;
                    var offset = verticalLayoutActive
                        ? verticalLayoutMetrics.FrameOffsets[index]
                        : new Vector2((index < blockMarginLefts.Count ? blockMarginLefts[index] : 0f) +
                            TextBlockNoWrapHorizontalLayout.ResolvePaintOffsetX(
                                index < blockAlignmentOffsetsX.Count ? blockAlignmentOffsetsX[index] : 0f,
                                scrollOffset.x, visualScrollOffsetX) / fitScale,
                            index < blockTops.Count ? blockTops[index] : 0f);
                    rect = new Rect(boxes[0].position + offset, boxes[0].size);
                    var outputRect = new Rect(rect.position * fitScale + paintPosition, rect.size * fitScale);
                    visible = onActivePage && OverlapsPositiveArea(outputRect, clipRect);
                    hasBox = true;
                    break;
                }
                if (visible && revealGraphemes >= 0f)
                {
                    var graphemeIndex = GetGraphemeIndexAtUtf16(annotation.StartUtf16);
                    var weight = EvaluateRevealWeight(graphemeIndex, revealGraphemes, revealFadeGraphemes);
                    visible &= weight > 0f;
                }
                var outerRect = rect;
                if (hasBox && annotation.Presentation is { } presentation)
                {
                    rect = new Rect(rect.position + presentation.ContentRect.position, presentation.ContentRect.size);
                    visible &= presentation.Visible;
                }
                result.Add(new TextBlockPlaceholderGeometry(annotation.Key, annotation.StartUtf16, rect, visible,
                    annotation.Source, annotation.Presentation, outerRect));
            }
            return result.AsReadOnly();
        }

        private static bool OverlapsPositiveArea(Rect left, Rect right)
        {
            var xMin = Mathf.Max(left.xMin, right.xMin);
            var yMin = Mathf.Max(left.yMin, right.yMin);
            var xMax = Mathf.Min(left.xMax, right.xMax);
            var yMax = Mathf.Min(left.yMax, right.yMax);
            return xMax > xMin && yMax > yMin;
        }

        private UnitySkiaRenderCommandList BuildRenderCommands(TextBlockRenderTargetSettings settings,
            TextBlockRenderViewport viewport,
            Vector2Int layoutSizePixels,
            Vector2Int outputSizePixels,
            UnityEngine.Object? logContext,
            out Vector2 paintPosition,
            out Rect clipRect)
        {
            var commands = new UnitySkiaRenderCommandList();
            paintPosition = Vector2.zero;
            clipRect = default;
            if (paragraphs.Count > 0)
            {
                ResolveHorizontalPaintGeometry(settings, viewport, layoutSizePixels, outputSizePixels,
                    out paintPosition, out clipRect);

                if (revealGraphemes >= 0f)
                {
                    var cumulativeGraphemes = 0;
                    for (var index = 0; index < paragraphs.Count; ++index)
                    {
                        var count = paragraphs[index].GetGraphemeCount();
                        var localReveal = Mathf.Max(0f, revealGraphemes - cumulativeGraphemes);
                        commands.DrawParagraphRevealed(paragraphs[index],
                            ResolveHorizontalBlockPaintPosition(index, paintPosition, viewport.VisualScrollOffset.x),
                            clipRect,
                            fitScale,
                            localReveal,
                            revealFadeGraphemes,
                            revealFadeOffsetY);
                        cumulativeGraphemes += count;
                    }
                }
                else
                {
                    for (var index = 0; index < paragraphs.Count; ++index)
                    {
                        commands.DrawParagraph(paragraphs[index],
                            ResolveHorizontalBlockPaintPosition(index, paintPosition, viewport.VisualScrollOffset.x),
                            clipRect,
                            fitScale);
                    }
                }
            }
            else
            {
#if MILESTRO_RENDER_DEBUG_LOG
                Debug.LogWarning("No paragraphs built", logContext);
#endif
            }

            return commands;
        }

        private void ResolveHorizontalPaintGeometry(TextBlockRenderTargetSettings settings,
            TextBlockRenderViewport viewport,
            Vector2Int layoutSizePixels,
            Vector2Int outputSizePixels,
            out Vector2 paintPosition,
            out Rect clipRect)
        {
            var margin = ResolveMargin(settings, layoutSizePixels);
            var layoutViewportSize = new Vector2(ContentViewportWidth(settings, layoutSizePixels),
                ContentViewportHeight(settings, layoutSizePixels));
            if (IsPagedOverflow(settings.TextOverflow) && !viewport.SliceOutput)
            {
                var activePage = ResolveActivePage(settings.TextOverflow);
                var pageHeightScaled = activePage.ContentExtent * fitScale;
                var autoOffsetX = ResolveAutoMarginOffset(settings.Margin.Left.Auto,
                    settings.Margin.Right.Auto,
                    layoutViewportSize.x,
                    paragraphVisualLeft,
                    paragraphVisualWidth);
                var autoOffsetY = ResolveAutoMarginOffset(settings.Margin.Top.Auto,
                    settings.Margin.Bottom.Auto,
                    layoutViewportSize.y,
                    0f,
                    pageHeightScaled);
                paintPosition = new Vector2(margin.Left + autoOffsetX,
                    margin.Top + autoOffsetY - activePage.ContentStart * fitScale);
                var clipTop = margin.Top + Mathf.Max(0f, autoOffsetY);
                var maxClipHeight = Mathf.Max(0f, Mathf.Min(viewportSize.y, outputSizePixels.y - clipTop));
                clipRect = new Rect(0f,
                    clipTop,
                    outputSizePixels.x,
                    Mathf.Max(0f, Mathf.Min(maxClipHeight, pageHeightScaled)));
                return;
            }

            var autoOffset = AutoContentOffset(settings, layoutViewportSize);
            paintPosition = new Vector2(margin.Left + autoOffset.x,
                margin.Top + autoOffset.y - scrollOffset.y - viewport.VisualScrollOffset.y);
            clipRect = ResolveClipRect(settings, viewport, margin, outputSizePixels);
        }

        private Vector2 ResolveHorizontalBlockPaintPosition(int index, Vector2 paintPosition,
            float visualScrollOffsetX)
        {
            var offsetX = TextBlockNoWrapHorizontalLayout.ResolvePaintOffsetX(
                index < blockAlignmentOffsetsX.Count ? blockAlignmentOffsetsX[index] : 0f,
                scrollOffset.x,
                visualScrollOffsetX) +
                (index < blockMarginLefts.Count ? blockMarginLefts[index] : 0f) * fitScale;
            var blockTop = index < blockTops.Count ? blockTops[index] : 0f;
            return paintPosition + new Vector2(offsetX, blockTop * fitScale);
        }

        private Rect ResolveClipRect(TextBlockRenderTargetSettings settings,
            TextBlockRenderViewport viewport,
            ResolvedMargin margin,
            Vector2Int outputSizePixels)
        {
            if (settings.TextOverflow == TextOverflow.Overflow)
            {
                return new Rect(0f, 0f, outputSizePixels.x, outputSizePixels.y);
            }

            if (viewport.SliceOutput)
            {
                return new Rect(0f,
                    0f,
                    outputSizePixels.x,
                    outputSizePixels.y);
            }

            return new Rect(0f,
                margin.Top,
                outputSizePixels.x,
                viewportSize.y);
        }

        private Vector2 AutoContentOffset(TextBlockRenderTargetSettings settings, Vector2 layoutViewportSize)
        {
            return new Vector2(ResolveAutoMarginOffset(settings.Margin.Left.Auto,
                    settings.Margin.Right.Auto,
                    layoutViewportSize.x,
                    paragraphVisualLeft,
                    paragraphVisualWidth),
                ResolveAutoMarginOffset(settings.Margin.Top.Auto,
                    settings.Margin.Bottom.Auto,
                    layoutViewportSize.y,
                    0f,
                    paragraphHeight));
        }

        private static float ResolveAutoMarginOffset(bool startAuto,
            bool endAuto,
            float viewportLength,
            float contentStart,
            float contentLength)
        {
            if ((!startAuto && !endAuto) ||
                !FloatUtil.IsFinite(viewportLength) ||
                !FloatUtil.IsFinite(contentStart) ||
                !FloatUtil.IsFinite(contentLength) ||
                contentLength <= 0f ||
                contentLength >= viewportLength)
            {
                return 0f;
            }

            var spare = viewportLength - contentLength;
            if (startAuto && endAuto)
            {
                return spare * 0.5f - contentStart;
            }

            return startAuto ? spare - contentStart : -contentStart;
        }

        private static bool IsPagedOverflow(TextOverflow overflow)
        {
            return overflow == TextOverflow.Page || overflow == TextOverflow.Linked;
        }

        private TextBlockPageInfo ResolveActivePage(TextOverflow overflow)
        {
            if (pages.Count == 0)
            {
                return new TextBlockPageInfo(0, 0, 0, 0, 0, 0f, 0f);
            }

            if (overflow == TextOverflow.Linked)
            {
                return pages[0];
            }

            var index = Mathf.Clamp(activePageIndex, 0, pages.Count - 1);
            return pages[index];
        }

        private void ResetPages()
        {
            pages.Clear();
            pages.Add(new TextBlockPageInfo(0, 0, 0, 0, 0, 0f, 0f));
            pagesViewportExtent = -1f;
        }

        private void AdvanceLayoutGeneration()
        {
            unchecked
            {
                ++layoutGeneration;
                if (layoutGeneration == 0)
                {
                    ++layoutGeneration;
                }
            }
        }

        private void RebuildHorizontalPages(float pageViewportHeight)
        {
            pages.Clear();
            pagesViewportExtent = pageViewportHeight;
            if (paragraphs.Count == 0)
            {
                pages.Add(new TextBlockPageInfo(0, 0, 0, 0, 0, 0f, 0f));
                return;
            }

            var scale = fitScale > 0f && FloatUtil.IsFinite(fitScale) ? fitScale : 1f;
            var maxExtentScaled = Mathf.Max(0f, pageViewportHeight) + 0.5f;
            var currentPageHasContent = false;
            var pageStart = 0f;
            var pageEnd = 0f;
            var pageStartUtf16 = 0;
            var pageEndUtf16 = 0;
            var pageStartBlock = 0;
            var pageEndBlock = 0;

            void FlushPage()
            {
                pages.Add(new TextBlockPageInfo(pages.Count,
                    pageStartUtf16,
                    pageEndUtf16,
                    pageStartBlock,
                    pageEndBlock,
                    pageStart,
                    Mathf.Max(0f, pageEnd - pageStart)));
                currentPageHasContent = false;
            }

            for (var blockIndex = 0; blockIndex < paragraphs.Count; ++blockIndex)
            {
                var blockStartUtf16 = blockIndex < blockStartsUtf16.Count ? blockStartsUtf16[blockIndex] : 0;
                var blockLenUtf16 = blockIndex < blockPlainTexts.Count ? blockPlainTexts[blockIndex].Length : 0;
                var blockEndUtf16 = blockStartUtf16 + blockLenUtf16;
                var blockTop = blockIndex < blockTops.Count ? blockTops[blockIndex] : 0f;
                var forceBreak = blockIndex < blockForcePageBreaks.Count && blockForcePageBreaks[blockIndex];

                if (forceBreak && currentPageHasContent)
                {
                    FlushPage();
                }

                var lines = paragraphs[blockIndex].GetLineMetrics();
                if (lines.Count == 0)
                {
                    if (!forceBreak && currentPageHasContent)
                    {
                        var emptyBottom = blockTop + (blockIndex < blockHeights.Count ? blockHeights[blockIndex] : 0f);
                        if ((emptyBottom - pageStart) * scale <= maxExtentScaled)
                        {
                            pageEnd = Mathf.Max(pageEnd, emptyBottom);
                        }
                        pageEndBlock = blockIndex;
                        pageEndUtf16 = Math.Max(pageEndUtf16, blockEndUtf16);
                    }

                    continue;
                }

                for (var lineIndex = 0; lineIndex < lines.Count; ++lineIndex)
                {
                    var lm = lines[lineIndex];
                    var lineTop = blockTop + lm.Bounds.yMin;
                    var lineBottom = Mathf.Max(lineTop, blockTop + lm.Bounds.yMax);
                    var lineStartUtf16 = blockStartUtf16 + Mathf.Clamp(lm.StartUtf16, 0, blockLenUtf16);
                    var lineEndUtf16 = lineIndex == lines.Count - 1
                        ? blockEndUtf16
                        : blockStartUtf16 + Mathf.Clamp(lm.EndIncludingNewlineUtf16, 0, blockLenUtf16);
                    if (lineEndUtf16 < lineStartUtf16)
                    {
                        lineEndUtf16 = lineStartUtf16;
                    }

                    if (currentPageHasContent && (lineBottom - pageStart) * scale > maxExtentScaled)
                    {
                        FlushPage();
                    }

                    if (!currentPageHasContent)
                    {
                        pageStart = pages.Count == 0 && blockIndex == 0 && lineIndex == 0
                            ? Mathf.Min(0f, lineTop)
                            : lineTop;
                        pageEnd = Mathf.Max(pageStart, lineBottom);
                        pageStartUtf16 = pages.Count == 0 && blockIndex == 0 && lineIndex == 0
                            ? 0
                            : lineStartUtf16;
                        pageEndUtf16 = lineEndUtf16;
                        pageStartBlock = blockIndex;
                        pageEndBlock = blockIndex;
                        currentPageHasContent = true;
                    }
                    else
                    {
                        pageEnd = Mathf.Max(pageEnd, lineBottom);
                        pageEndUtf16 = Math.Max(pageEndUtf16, lineEndUtf16);
                        pageEndBlock = blockIndex;
                    }
                }
            }

            if (currentPageHasContent)
            {
                FlushPage();
            }

            if (pages.Count == 0)
            {
                var totalUtf16 = blockStartsUtf16.Count > 0
                    ? blockStartsUtf16[blockStartsUtf16.Count - 1] + blockPlainTexts[blockPlainTexts.Count - 1].Length
                    : 0;
                pages.Add(new TextBlockPageInfo(0, 0, totalUtf16, 0, Math.Max(0, paragraphs.Count - 1), 0f, 0f));
            }
        }

        private void RebuildVerticalPages(TextBlockRenderTargetSettings settings, float pageViewportWidth)
        {
            pages.Clear();
            pagesViewportExtent = pageViewportWidth;
            if (!hasVerticalLayoutMetrics || paragraphs.Count == 0)
            {
                pages.Add(new TextBlockPageInfo(0, 0, 0, 0, 0, 0f, 0f));
                return;
            }

            var isLeftToRight = settings.ParagraphStyle.writingMode == WritingMode.VerticalLr;
            var totalWidth = verticalLayoutMetrics.PhysicalSize.x;
            var scale = fitScale > 0f && FloatUtil.IsFinite(fitScale) ? fitScale : 1f;
            var maxExtentScaled = Mathf.Max(0f, pageViewportWidth) + 0.5f;
            var currentPageHasContent = false;
            var pageStart = 0f;
            var pageEnd = 0f;
            var pageStartUtf16 = 0;
            var pageEndUtf16 = 0;
            var pageStartBlock = 0;
            var pageEndBlock = 0;

            void FlushPage()
            {
                pages.Add(new TextBlockPageInfo(pages.Count,
                    pageStartUtf16,
                    pageEndUtf16,
                    pageStartBlock,
                    pageEndBlock,
                    pageStart,
                    Mathf.Max(0f, pageEnd - pageStart)));
                currentPageHasContent = false;
            }

            for (var blockIndex = 0; blockIndex < paragraphs.Count; ++blockIndex)
            {
                var blockStartUtf16 = blockIndex < blockStartsUtf16.Count ? blockStartsUtf16[blockIndex] : 0;
                var blockLenUtf16 = blockIndex < blockPlainTexts.Count ? blockPlainTexts[blockIndex].Length : 0;
                var blockEndUtf16 = blockStartUtf16 + blockLenUtf16;
                var forceBreak = blockIndex < blockForcePageBreaks.Count && blockForcePageBreaks[blockIndex];

                if (forceBreak && currentPageHasContent)
                {
                    FlushPage();
                }

                var columns = paragraphs[blockIndex].LayoutMetrics.Columns;
                if (columns.Count == 0)
                {
                    if (!forceBreak && currentPageHasContent)
                    {
                        pageEndBlock = blockIndex;
                        pageEndUtf16 = Math.Max(pageEndUtf16, blockEndUtf16);
                    }

                    continue;
                }

                var frameOffsetX = verticalLayoutMetrics.FrameOffsets[blockIndex].x;
                for (var colIndex = 0; colIndex < columns.Count; ++colIndex)
                {
                    var col = columns[colIndex];
                    var colLeft = frameOffsetX + col.PhysicalBounds.xMin;
                    var colRight = frameOffsetX + col.PhysicalBounds.xMax;
                    if (colRight < colLeft)
                    {
                        colRight = colLeft + Mathf.Max(0f, col.BlockThickness);
                    }

                    float colStart;
                    float colEnd;
                    if (isLeftToRight)
                    {
                        colStart = colLeft;
                        colEnd = colRight;
                    }
                    else
                    {
                        colStart = Mathf.Max(0f, totalWidth - colRight);
                        colEnd = Mathf.Max(colStart, totalWidth - colLeft);
                    }

                    var localStart = col.Utf16Start > (ulong)blockLenUtf16 ? blockLenUtf16 : (int)col.Utf16Start;
                    var localEnd = col.Utf16EndIncludingNewline > (ulong)blockLenUtf16
                        ? blockLenUtf16
                        : (int)col.Utf16EndIncludingNewline;
                    var colStartUtf16 = blockStartUtf16 + localStart;
                    var colEndUtf16 = colIndex == columns.Count - 1
                        ? blockEndUtf16
                        : blockStartUtf16 + Math.Max(localStart, localEnd);

                    if (currentPageHasContent && (colEnd - pageStart) * scale > maxExtentScaled)
                    {
                        FlushPage();
                    }

                    if (!currentPageHasContent)
                    {
                        pageStart = pages.Count == 0 && blockIndex == 0 && colIndex == 0
                            ? 0f
                            : colStart;
                        pageEnd = Mathf.Max(pageStart, colEnd);
                        pageStartUtf16 = pages.Count == 0 && blockIndex == 0 && colIndex == 0
                            ? 0
                            : colStartUtf16;
                        pageEndUtf16 = colEndUtf16;
                        pageStartBlock = blockIndex;
                        pageEndBlock = blockIndex;
                        currentPageHasContent = true;
                    }
                    else
                    {
                        pageEnd = Mathf.Max(pageEnd, colEnd);
                        pageEndUtf16 = Math.Max(pageEndUtf16, colEndUtf16);
                        pageEndBlock = blockIndex;
                    }
                }
            }

            if (currentPageHasContent)
            {
                FlushPage();
            }

            if (pages.Count == 0)
            {
                var totalUtf16 = blockStartsUtf16.Count > 0
                    ? blockStartsUtf16[blockStartsUtf16.Count - 1] + blockPlainTexts[blockPlainTexts.Count - 1].Length
                    : 0;
                pages.Add(new TextBlockPageInfo(0, 0, totalUtf16, 0, Math.Max(0, paragraphs.Count - 1), 0f, 0f));
            }
        }

        private void MarkOutputChanged()
        {
            unchecked
            {
                ++outputVersion;
            }
        }

        private void ReplaceParagraphs(List<Paragraph> nextParagraphs)
        {
            RetireParagraphs();
            paragraphs.AddRange(nextParagraphs);
        }

        private void RetireParagraphs()
        {
            linkGeometryPublication.InvalidatePublished();
            InvalidateGlyphLayouts();
            foreach (var oldParagraph in paragraphs)
            {
                DisposeParagraphAfterPendingDraws(oldParagraph);
            }
            paragraphs.Clear();
        }

        private void DisposeParagraphAfterPendingDraws(Paragraph oldParagraph)
        {
            if (surface != null)
            {
                surface.DisposeResourceAfterPendingDraws(oldParagraph);
                return;
            }

            oldParagraph.Dispose();
        }

        private static Vector2Int NormalizeSize(Vector2Int sizePixels)
        {
            return new Vector2Int(Mathf.Max(1, sizePixels.x), Mathf.Max(1, sizePixels.y));
        }

        private static Vector2Int ClampVisibleOutputSize(Vector2Int visibleSizePixels,
            Vector2Int outputSizePixels)
        {
            return new Vector2Int(Mathf.Clamp(visibleSizePixels.x, 1, outputSizePixels.x),
                Mathf.Clamp(visibleSizePixels.y, 1, outputSizePixels.y));
        }

        private static Rect ResolveOutputUvRect(Rect displayUvRect,
            Vector2Int visibleSizePixels,
            Vector2Int outputSizePixels)
        {
            var visibleWidth = Mathf.Clamp(visibleSizePixels.x, 1, outputSizePixels.x);
            var visibleHeight = Mathf.Clamp(visibleSizePixels.y, 1, outputSizePixels.y);
            var widthScale = outputSizePixels.x > 0 ? Mathf.Clamp01((float)visibleWidth / outputSizePixels.x) : 1f;
            var heightScale = outputSizePixels.y > 0 ? Mathf.Clamp01((float)visibleHeight / outputSizePixels.y) : 1f;
            return new Rect(displayUvRect.x,
                displayUvRect.y + displayUvRect.height * (1f - heightScale),
                displayUvRect.width * widthScale,
                displayUvRect.height * heightScale);
        }
    }
}
