using System;
using System.Collections.Generic;
using Milestro.Components.Internal;
using Milestro.Configuration;
using Milestro.Model;
using Milestro.ResourceManagement;
using Milestro.RichTextParser;
using Milestro.Skia;
using Milestro.Util;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.UI;
using Canvas = UnityEngine.Canvas;

namespace Milestro.Components
{
    [DisallowMultipleComponent]
    [ExecuteAlways]
    [AddComponentMenu("Milestro/Text Block Render Texture Producer")]
    public partial class TextBlockRenderTextureProducer : RenderTextureProducer, ITextIntrinsicMeasurement,
        ITextPreparationParticipant
    {
        [NonSerialized] private bool worldSpaceConsumer;
        [NonSerialized] private Milestro.Components.TextBlock? canvasPresenter;
        [NonSerialized] private bool canvasPresenterLookupAttempted;
        [NonSerialized] private Milestro.Components.TextBlockLayoutElement? layoutElementCache;
        [NonSerialized] private bool layoutElementLookupAttempted;
        [NonSerialized] private bool preparationForceText;
        internal readonly Milestro.ResourceManagement.InlineImageSession InlineImages = new Milestro.ResourceManagement.InlineImageSession();

        public void RefreshInlineImages()
        {
            InlineImages.Dispose();
            MarkContentChanged();
        }
        [TextArea(3, 10)]
        [SerializeField]
        private string m_content = "";

        [SerializeField, InspectorName("Rich Text Parser")]
        [RichTextParserId]
        [Tooltip("Id of the parser used to render content as rich text. Empty renders content as plain text.")]
        private string? m_richTextParserId;

        [SerializeField]
        private MilestroStyleSheet? m_styleSheet;

        [SerializeField]
        private TextBlockRenderTextureProducer? m_linkedOverflowTarget;

        [SerializeField]
        private Margin m_margin = new Margin();

        [SerializeField]
        private ParagraphStyleSettings m_paragraphStyle = new ParagraphStyleSettings();

        [SerializeField]
        private TextStyleSettings m_textStyle = new TextStyleSettings();

        [Tooltip("Wrap allows automatic line breaks at the actual assigned box width; NoWrap keeps each paragraph on one line. " +
                 "Also controls line breaking during Auto Font Size fitting. Width Mode selects the preferred box width; " +
                 "FitContent can become narrower than MaxContent only when wrapping is allowed. Single Line overrides wrapping.")]
        [SerializeField]
        private TextBlockWrapMode m_wrapMode = TextBlockWrapMode.Wrap;

        [SerializeField]
        private TextOverflow m_textOverflow = TextOverflow.Clip;

        [SerializeField]
        private TextAutoFontSizeSettings m_autoFontSize = TextAutoFontSizeSettings.Default;

        [SerializeField, HideInInspector]
        private bool m_screenSpaceRasterization = true;

        [NonSerialized] private RectTransform? rectTransformCache;
        [NonSerialized] private readonly Vector3[] worldCorners = new Vector3[4];
        [NonSerialized] private Canvas? canvasCache;
        [NonSerialized] private bool canvasLookupAttempted;
        [NonSerialized] private Canvas? inactiveOrActiveCanvasCache;
        [NonSerialized] private bool inactiveCanvasLookupAttempted;
        [NonSerialized] private RectTransform? observedParentRectTransform;
        [NonSerialized] private LayoutGroup? parentLayoutGroupCache;
        [NonSerialized] private bool parentLayoutGroupLookupAttempted;
        [NonSerialized] private bool hadParentLayoutGroup;
#if UNITY_2022_2_OR_NEWER
        [NonSerialized] private int observedParentComponentCount = -1;
#endif
        [NonSerialized] private ScreenSpaceRasterMetrics.RasterizationContext rasterContextCache;
        [NonSerialized] private float rasterDesiredScaleCache = 1f;
        [NonSerialized] private bool rasterContextValid;
        [NonSerialized] private ITextBlockRenderTarget? renderTarget;
        [NonSerialized] private TextBlockIntrinsicMeasurement? intrinsicMeasurement;
        [NonSerialized] private TextBlockIntrinsicMeasurement? horizontalFallbackMeasurement;
        [NonSerialized] private TextBlockVerticalIntrinsicMeasurement? verticalMeasurement;
        [NonSerialized] private Exception? m_lastLayoutError;
        [NonSerialized] private bool m_hasObservedMargin;
        [NonSerialized] private MarginValue m_observedMarginLeft;
        [NonSerialized] private MarginValue m_observedMarginTop;
        [NonSerialized] private MarginValue m_observedMarginRight;
        [NonSerialized] private MarginValue m_observedMarginBottom;
        [NonSerialized] private bool m_hasObservedVerticalMarginContext;
        [NonSerialized] private MarginResolveContext m_observedVerticalMarginContext;
        [NonSerialized] private bool m_hasObservedRectSize;
        [NonSerialized] private Vector2 m_observedRectSize;
        [NonSerialized] private float m_revealGraphemes = -1f;
        [NonSerialized] private float m_revealFadeGraphemes;
        [NonSerialized] private float m_revealFadeOffsetY;
        [NonSerialized] private float m_revealSettledGraphemes;
        [NonSerialized] private UnitySkiaRenderTextureSurface.RevealPauseBuffer m_revealPauses;
        [NonSerialized] private int m_revealPauseCount;
        [NonSerialized] private int m_requestedPage;
        [NonSerialized] private int m_lastNotifiedPage;
        [NonSerialized] private int m_lastNotifiedPageCount = 1;
        [NonSerialized] private bool m_subscribedRichTextEvents;
        [NonSerialized] private TextBlockRenderTextureProducer? m_linkedUpstreamSource;
        [NonSerialized] private TextBlockRenderTextureProducer? m_linkedInputSource;
        [NonSerialized] private ParagraphPayload? m_linkedInputPayload;
        [NonSerialized] private long m_linkedInputVersion;
        [NonSerialized] private long m_lastPropagatedLayoutGeneration;
        [NonSerialized] private TextBlockRenderTextureProducer? m_lastPropagatedTarget;
        [NonSerialized] private bool m_preparingLayout;
        [NonSerialized] private bool m_evaluatingEditModePresentation;
        [NonSerialized] private bool m_rebuildingResources;

        private static readonly IReadOnlyList<Milestro.Components.TextBlockPageInfo> DefaultSingleEmptyPage =
            new[] { new Milestro.Components.TextBlockPageInfo(0, 0, 0, 0, 0, 0f, 0f) };

        public float effectiveFontSize => ResolveSizingAtLayoutWidth().EffectiveFontSize;

        public TextIntrinsicMetrics Measure(float fontSize, float contentWidth)
        {
            var rect = RectTransformComponent();
            var available = rect != null
                ? TextSizingBounds.ExternalAvailableSize(rect)
                : Vector2.zero;
            return Measurement(available).Measure(fontSize, contentWidth);
        }

        private TextBlockIntrinsicMeasurement Measurement(Vector2 available)
        {
            HookStyleModels();
            if (intrinsicMeasurement == null)
                intrinsicMeasurement = new TextBlockIntrinsicMeasurement(TextBlockRenderTargetSettingsBuilder.BuildFrom(this));
            intrinsicMeasurement.SetAvailableSize(available);
            return intrinsicMeasurement;
        }

        public TextSizingResult ResolveSizing()
        {
            return ResolveSizing(null);
        }

        internal TextSizingResult ResolveSizingAtLayoutWidth()
        {
            return ResolveSizing(RectTransformComponent()?.rect.width);
        }

        private TextSizingResult ResolveSizing(float? assignedWidth)
        {
            return ResolveSizing(assignedWidth, out _);
        }

        private TextSizingResult ResolveSizing(float? assignedWidth, out bool usesVerticalSizing)
        {
            var rect = RectTransformComponent();
            var layout = LayoutElementComponent();
            var widthMode = layout != null && layout.isActiveAndEnabled ? layout.widthMode : TextWidthMode.Fixed;
            var heightMode = layout != null && layout.isActiveAndEnabled ? layout.heightMode : TextHeightMode.Fixed;
            var size = rect != null ? rect.rect.size : Vector2.zero;
            var available = rect != null ? TextSizingBounds.ExternalAvailableSize(rect) : Vector2.zero;
            usesVerticalSizing = false;
            if (IsVerticalRequested())
            {
                var marginContext = ResolveVerticalMarginContext(m_textStyle.size, rect);
                var requestedSettings = RequestedSettings().WithVerticalLayout(marginContext, heightMode);
                var preparation = TextBlockVerticalLayoutSupport.PrepareRenderConfiguration(
                    requestedSettings);
                var effective = preparation.Settings;
                var request = BuildSizingRequest(widthMode, heightMode, size, rect, effective);
                if (preparation.UsesHorizontalFallback)
                {
                    return ResolveHorizontalFallbackSizing(request, available, effective,
                        assignedWidth);
                }

                usesVerticalSizing = true;
                return ResolveVerticalSizing(request, size, heightMode, assignedWidth,
                    effective);
            }

            var settings = RequestedSettings();
            var horizontalRequest = BuildSizingRequest(widthMode, heightMode, size, rect, settings);
            return TextSizingResolver.Resolve(this, horizontalRequest,
                fontSize => m_margin.Resolve(new MarginResolveContext(available.x, available.y, fontSize)),
                assignedWidth);
        }

        private TextSizingRequest BuildSizingRequest(TextWidthMode widthMode,
            TextHeightMode heightMode,
            Vector2 allocatedSize,
            RectTransform? rect,
            TextBlockRenderTargetSettings settings)
        {
            var availableWidth = rect != null
                ? TextSizingBounds.AvailableWidth(rect)
                : float.PositiveInfinity;
            return new TextSizingRequest(widthMode, heightMode,
                allocatedSize.x, allocatedSize.y, availableWidth,
                settings.WrapMode == TextBlockWrapMode.Wrap &&
                !settings.ParagraphStyle.singleLine,
                settings.TextStyle.size,
                settings.AutoFontSize,
                settings.MinSize,
                settings.MaxSize,
                widthCap: widthMode == TextWidthMode.FitContent
                    ? availableWidth
                    : float.PositiveInfinity);
        }

        private TextSizingResult ResolveVerticalSizing(TextSizingRequest requested,
            Vector2 allocatedSize,
            TextHeightMode heightMode,
            float? assignedWidth,
            TextBlockRenderTargetSettings settings)
        {
            var margin = settings.Margin.ResolveVertical(
                settings.VerticalMarginContext ??
                new MarginResolveContext(0f, 0f, settings.TextStyle.size,
                    hasContainerWidth: false));
            HookStyleModels();
            if (verticalMeasurement != null && !verticalMeasurement.MatchesMarginContext(settings))
            {
                verticalMeasurement.Dispose();
                verticalMeasurement = null;
            }
            verticalMeasurement ??= new TextBlockVerticalIntrinsicMeasurement(settings);
            return TextBlockVerticalSizingResolver.Resolve(verticalMeasurement,
                requested,
                margin,
                allocatedSize.y,
                assignedWidth);
        }

        private TextSizingResult ResolveHorizontalFallbackSizing(TextSizingRequest request,
            Vector2 available,
            TextBlockRenderTargetSettings settings,
            float? assignedWidth)
        {
            HookStyleModels();
            horizontalFallbackMeasurement ??= new TextBlockIntrinsicMeasurement(settings);
            horizontalFallbackMeasurement.SetAvailableSize(available);
            return TextSizingResolver.Resolve(horizontalFallbackMeasurement,
                request,
                fontSize => settings.Margin.Resolve(
                    new MarginResolveContext(available.x, available.y, fontSize)),
                assignedWidth);
        }

        private bool IsVerticalRequested()
        {
            return TextBlockVerticalLayoutSupport.IsVertical(m_paragraphStyle);
        }

        private TextBlockRenderTargetSettings RequestedSettings()
        {
            return TextBlockRenderTargetSettingsBuilder.BuildFrom(this);
        }

        private MarginResolveContext ResolveVerticalMarginContext(float fontSize,
            RectTransform? rect)
        {
            var hasContainer = TryResolveContainingBlockWidth(rect, out var cbWidth);
            var viewportWidth = 0f;
            var viewportHeight = 0f;
            var hasViewport = false;
            var canvas = ResolveCanvasIncludingInactive();
            var root = canvas != null ? canvas.rootCanvas : null;
            if (root != null)
            {
                var viewport = root.transform as RectTransform;
                if (viewport != null &&
                    FloatUtil.IsFinite(viewport.rect.width) &&
                    FloatUtil.IsFinite(viewport.rect.height))
                {
                    viewportWidth = Mathf.Max(0f, viewport.rect.width);
                    viewportHeight = Mathf.Max(0f, viewport.rect.height);
                    hasViewport = true;
                }
            }

            return new MarginResolveContext(cbWidth,
                0f,
                fontSize,
                viewportWidth,
                viewportHeight,
                hasContainer,
                hasViewport);
        }

        private bool TryResolveContainingBlockWidth(RectTransform? rect, out float width)
        {
            width = 0f;
            var parent = rect != null ? rect.parent as RectTransform : null;
            if (parent == null || !FloatUtil.IsFinite(parent.rect.width))
            {
                return false;
            }

            width = Mathf.Max(0f, parent.rect.width);
#if UNITY_2022_2_OR_NEWER
            var parentComponentCount = parent.gameObject.GetComponentCount();
            if (!ReferenceEquals(parent, observedParentRectTransform) ||
                !parentLayoutGroupLookupAttempted ||
                observedParentComponentCount != parentComponentCount ||
                (hadParentLayoutGroup && parentLayoutGroupCache == null))
            {
                observedParentRectTransform = parent;
                observedParentComponentCount = parentComponentCount;
                parentLayoutGroupCache = parent.GetComponent<LayoutGroup>();
                hadParentLayoutGroup = (object?)parentLayoutGroupCache != null;
                parentLayoutGroupLookupAttempted = true;
            }

            var group = parentLayoutGroupCache;
#else
            var group = parent.GetComponent<LayoutGroup>();
#endif
            if (group != null && group.isActiveAndEnabled)
            {
                width = Mathf.Max(0f, width - group.padding.horizontal);
            }

            return true;
        }

        internal void InvalidateSizing()
        {
            MarkPropertiesChanged();
        }
        [NonSerialized] internal Func<ITextBlockRenderTarget>? renderTargetFactory;
        [NonSerialized] private ColorSpace? m_colorSpaceOverride;
        [NonSerialized] private float m_scrollX;
        [NonSerialized] private float m_scrollY;
        [NonSerialized] private TextBlockHorizontalScrollState m_horizontalScrollState;
        [NonSerialized] private Vector2 m_visualScrollOffset;
        [NonSerialized] private WritingMode m_observedWritingMode = WritingMode.HorizontalTb;
        [NonSerialized] private bool m_hasObservedWritingMode;
        [NonSerialized] private bool m_flowMode;
        [NonSerialized] private bool m_hasVisibleRange;
        [NonSerialized] private float m_visibleStartY;
        [NonSerialized] private float m_visibleEndY;
        [NonSerialized] private int m_visibleCapacityHeight;
#if MILESTRO_FLOW_TEXTBLOCK_DEBUG
        [NonSerialized] private bool m_flowDiagnosticsEnabled;
#endif
        private const int MaxConsecutiveFailedRenderRetries = 3;
        [NonSerialized] private int m_consecutiveFailedRenderRetries;
        [NonSerialized] private ulong m_failedRetryDeviceEpoch;
#if UNITY_EDITOR
        private const int MaxEditorSkippedRenderRetries = 2;
        [NonSerialized] private bool m_editorRebuildQueued;
        [NonSerialized] private int m_editorSkippedRenderRetries;
#endif

        public override Texture? OutputTexture => renderTarget?.OutputTexture;
        public override Rect OutputUvRect => renderTarget?.OutputUvRect ?? new Rect(0f, 0f, 1f, 1f);
        public override int OutputWidth => renderTarget?.OutputWidth ?? 0;
        public override int OutputHeight => renderTarget?.OutputHeight ?? 0;
        public override bool HasOutput => renderTarget?.HasOutput ?? false;
        public override long OutputVersion => renderTarget?.OutputVersion ?? 0;
        public float contentWidth => renderTarget?.ContentSize.x ?? 0f;
        public float contentHeight => renderTarget?.ContentSize.y ?? 0f;
        public float viewportWidth => renderTarget?.ViewportSize.x ?? 0f;
        public float viewportHeight => renderTarget?.ViewportSize.y ?? 0f;
        public float maxScrollX => renderTarget?.MaxScrollOffset.x ?? 0f;
        public float maxScrollY => renderTarget?.MaxScrollOffset.y ?? 0f;

        internal bool isVerticalLayout => renderTarget?.IsVertical ?? false;
        internal bool isVerticalRlLayout => renderTarget?.IsVerticalRl ?? false;

        internal Exception? lastLayoutError => m_lastLayoutError;

        internal event Action? LayoutChanged;

        internal bool screenSpaceRasterization
        {
            get => m_screenSpaceRasterization;
            set
            {
                if (m_screenSpaceRasterization == value)
                {
                    return;
                }

                m_screenSpaceRasterization = value;
                MarkPaintChanged();
            }
        }

#if MILESTRO_FLOW_TEXTBLOCK_DEBUG
        internal bool flowDiagnosticsEnabled
        {
            get => m_flowDiagnosticsEnabled;
            set => m_flowDiagnosticsEnabled = value;
        }
#endif

        public string content
        {
            get => m_content;
            set
            {
                var nextValue = value ?? "";
                if (string.Equals(m_content, nextValue, StringComparison.Ordinal))
                {
                    return;
                }

                m_content = nextValue;
                InlineImages.Dispose();
                MarkContentChanged();
            }
        }

        public string? richTextParserId
        {
            get => m_richTextParserId;
            set
            {
                var nextValue = string.IsNullOrEmpty(value) ? null : value;
                if (string.Equals(m_richTextParserId, nextValue, StringComparison.Ordinal))
                {
                    return;
                }

                m_richTextParserId = nextValue;
                InlineImages.Dispose();
                MarkContentChanged();
            }
        }

        public MilestroStyleSheet? styleSheet
        {
            get => m_styleSheet;
            set
            {
                if (ReferenceEquals(m_styleSheet, value))
                {
                    return;
                }

                m_styleSheet = value;
                InlineImages.Dispose();
                MarkContentChanged();
            }
        }

        public float revealGraphemes
        {
            get => m_revealGraphemes;
            set
            {
                var next = FloatUtil.IsFinite(value) && value >= 0f ? value : -1f;
                var same = (m_revealGraphemes < 0f && next < 0f) ||
                           (m_revealGraphemes >= 0f && next >= 0f &&
                            BitConverter.SingleToInt32Bits(m_revealGraphemes) ==
                            BitConverter.SingleToInt32Bits(next));
                if (same &&
                    BitConverter.SingleToInt32Bits(m_revealSettledGraphemes) == BitConverter.SingleToInt32Bits(0f) &&
                    m_revealPauseCount == 0)
                {
                    return;
                }

                m_revealGraphemes = next;
                m_revealSettledGraphemes = 0f;
                m_revealPauses = default;
                m_revealPauseCount = 0;
                SyncRevealStateAndRepaint();
            }
        }

        public float revealFadeGraphemes
        {
            get => m_revealFadeGraphemes;
            set
            {
                var next = FloatUtil.IsFinite(value) ? Mathf.Max(0f, value) : 0f;
                if (BitConverter.SingleToInt32Bits(m_revealFadeGraphemes) ==
                    BitConverter.SingleToInt32Bits(next))
                {
                    return;
                }

                m_revealFadeGraphemes = next;
                SyncRevealStateAndRepaint();
            }
        }

        public float revealFadeOffsetY
        {
            get => m_revealFadeOffsetY;
            set
            {
                var next = FloatUtil.IsFinite(value) ? value : 0f;
                if (BitConverter.SingleToInt32Bits(m_revealFadeOffsetY) ==
                    BitConverter.SingleToInt32Bits(next))
                {
                    return;
                }

                m_revealFadeOffsetY = next;
                SyncRevealStateAndRepaint();
            }
        }

        internal void SetRevealProgress(float revealedGraphemes,
            float settledGraphemes,
            UnitySkiaRenderTextureSurface.RevealPauseBuffer pauses,
            int pauseCount)
        {
            var nextReveal = FloatUtil.IsFinite(revealedGraphemes) && revealedGraphemes >= 0f ? revealedGraphemes : -1f;
            var nextSettled = nextReveal >= 0f && FloatUtil.IsFinite(settledGraphemes)
                ? Mathf.Max(0f, settledGraphemes)
                : 0f;
            var nextPauseCount = nextReveal >= 0f && m_revealFadeGraphemes > 0f
                ? Mathf.Clamp(pauseCount, 0, UnitySkiaRenderTextureSurface.RevealPauseBuffer.MaxCount)
                : 0;
            var nextPauses = nextPauseCount > 0 ? pauses : default;

            var revealSame = (m_revealGraphemes < 0f && nextReveal < 0f) ||
                             (m_revealGraphemes >= 0f && nextReveal >= 0f &&
                              BitConverter.SingleToInt32Bits(m_revealGraphemes) ==
                              BitConverter.SingleToInt32Bits(nextReveal));
            if (revealSame &&
                BitConverter.SingleToInt32Bits(m_revealSettledGraphemes) ==
                BitConverter.SingleToInt32Bits(nextSettled) &&
                UnitySkiaRenderTextureSurface.RevealPauseBuffer.SequenceEquals(
                    in m_revealPauses, m_revealPauseCount, in nextPauses, nextPauseCount))
            {
                return;
            }

            m_revealGraphemes = nextReveal;
            m_revealSettledGraphemes = nextSettled;
            m_revealPauses = nextPauses;
            m_revealPauseCount = nextPauseCount;
            SyncRevealStateAndRepaint();
        }

        internal float EvaluateRevealWeight(int globalGraphemeIndex)
        {
            return TextBlockRenderTarget.EvaluateRevealWeight(globalGraphemeIndex,
                m_revealGraphemes,
                m_revealFadeGraphemes,
                m_revealSettledGraphemes,
                m_revealPauses,
                m_revealPauseCount);
        }

        private void SyncRevealStateAndRepaint()
        {
            renderTarget?.SetRevealState(m_revealGraphemes,
                m_revealFadeGraphemes,
                m_revealFadeOffsetY,
                m_revealSettledGraphemes,
                m_revealPauses,
                m_revealPauseCount);
            MarkPaintChanged();
            CanvasPresenterComponent()?.RefreshInlineImagePresentation(this);
        }

        public int TotalGraphemeCount
        {
            get
            {
                EnsureLayoutPrepared();
                return renderTarget?.TotalGraphemeCount ?? 0;
            }
        }

        public IReadOnlyList<NarrativeTimelineEvent> TimelineEvents
        {
            get
            {
                EnsureLayoutPrepared();
                return renderTarget?.TimelineEvents ?? Array.Empty<NarrativeTimelineEvent>();
            }
        }

        public int GetGraphemeIndexAtUtf16(int globalUtf16Offset)
        {
            EnsureLayoutPrepared();
            return renderTarget?.GetGraphemeIndexAtUtf16(globalUtf16Offset) ?? 0;
        }

        internal bool TryGetGraphemeText(int globalGraphemeIndex, out string text)
        {
            EnsureLayoutPrepared();
            if (renderTarget != null && renderTarget.TryGetGraphemeText(globalGraphemeIndex, out text))
            {
                return true;
            }

            text = string.Empty;
            return false;
        }

        public event Action<int, int>? PageChanged;

        public IReadOnlyList<Milestro.Components.TextBlockPageInfo> pages
        {
            get
            {
                EnsureLayoutPrepared();
                var list = renderTarget?.Pages;
                return list != null && list.Count > 0 ? list : DefaultSingleEmptyPage;
            }
        }

        public int pageCount => Math.Max(1, pages.Count);

        public int currentPage
        {
            get
            {
                var count = pageCount;
                if (m_textOverflow == TextOverflow.Linked)
                {
                    return 0;
                }

                return Mathf.Clamp(m_requestedPage, 0, Math.Max(0, count - 1));
            }
            set
            {
                var count = pageCount;
                var next = Mathf.Clamp(value, 0, Math.Max(0, count - 1));
                if (m_requestedPage == next && (renderTarget == null || renderTarget.ActivePageIndex == next))
                {
                    return;
                }

                m_requestedPage = next;
                renderTarget?.SetActivePageIndex(next);
                MarkPaintChanged();
                CanvasPresenterComponent()?.RefreshInlineImagePresentation(this);
                NotifyPageChangedIfNeeded(count);
            }
        }

        public bool NextPage()
        {
            var count = pageCount;
            var current = currentPage;
            if (current + 1 >= count)
            {
                return false;
            }

            currentPage = current + 1;
            return true;
        }

        public bool PreviousPage()
        {
            var current = currentPage;
            if (current <= 0)
            {
                return false;
            }

            currentPage = current - 1;
            return true;
        }

        public string GetPagePlainText(int pageIndex)
        {
            EnsureLayoutPrepared();
            var pageList = pages;
            if (pageIndex < 0 || pageIndex >= pageList.Count || renderTarget == null ||
                !renderTarget.TryGetContentSnapshot(out var snapshot))
            {
                return string.Empty;
            }

            var page = pageList[pageIndex];
            var plain = snapshot.PlainText ?? string.Empty;
            var start = Mathf.Clamp(page.StartUtf16, 0, plain.Length);
            var end = Mathf.Clamp(page.EndUtf16, start, plain.Length);
            return plain.Substring(start, end - start);
        }

        public string GetActivePagePlainText()
        {
            return GetPagePlainText(currentPage);
        }

        public TextBlockRenderTextureProducer? linkedOverflowTarget
        {
            get => m_linkedOverflowTarget;
            set
            {
                var next = value != null && !WouldCreateLinkCycle(value) ? value : null;
                if (ReferenceEquals(m_linkedOverflowTarget, next))
                {
                    return;
                }

                var previous = m_linkedOverflowTarget;
                m_linkedOverflowTarget = next;
                m_lastPropagatedTarget = null;
                m_lastPropagatedLayoutGeneration = 0;

                if (previous != null)
                {
                    if (ReferenceEquals(previous.m_linkedUpstreamSource, this))
                    {
                        previous.m_linkedUpstreamSource = null;
                    }
                    previous.SetLinkedInputPayload(this, null);
                }

                if (next != null)
                {
                    next.m_linkedUpstreamSource = this;
                }

                MarkPropertiesChanged();
                if (isActiveAndEnabled && m_textOverflow == TextOverflow.Linked)
                {
                    SynchronizeLinkedFlow();
                }
            }
        }

        public bool WouldCreateLinkCycle(TextBlockRenderTextureProducer? candidate)
        {
            if (candidate == null)
            {
                return false;
            }

            if (ReferenceEquals(candidate, this))
            {
                return true;
            }

            var visited = new HashSet<TextBlockRenderTextureProducer> { this };
            var cursor = candidate;
            while (cursor != null)
            {
                if (!visited.Add(cursor))
                {
                    return true;
                }

                cursor = cursor.m_linkedOverflowTarget;
            }

            return false;
        }

        internal ParagraphPayload? linkedInputPayload => m_linkedInputPayload;
        internal long linkedInputVersion => m_linkedInputVersion;

        internal void SetLinkedInputPayload(TextBlockRenderTextureProducer source, ParagraphPayload? payload)
        {
            if (payload == null)
            {
                if (!ReferenceEquals(m_linkedInputSource, source))
                {
                    return;
                }

                m_linkedInputSource = null;
                m_linkedInputPayload = null;
            }
            else
            {
                m_linkedInputSource = source;
                m_linkedInputPayload = payload;
            }

            unchecked
            {
                ++m_linkedInputVersion;
                if (m_linkedInputVersion == 0)
                {
                    ++m_linkedInputVersion;
                }
            }

            m_lastPropagatedTarget = null;
            m_lastPropagatedLayoutGeneration = 0;
            InlineImages.Dispose();
            MarkContentChanged();

            if (payload == null && m_textOverflow == TextOverflow.Linked && m_linkedOverflowTarget != null &&
                !WouldCreateLinkCycle(m_linkedOverflowTarget))
            {
                m_linkedOverflowTarget.SetLinkedInputPayload(this, null);
            }
        }

        public void SynchronizeLinkedFlow()
        {
            EnsureLayoutPrepared();
        }

        public ParagraphStyleSettings paragraphStyle
        {
            get => m_paragraphStyle;
            set
            {
                var nextValue = value ?? new ParagraphStyleSettings();
                if (ReferenceEquals(m_paragraphStyle, nextValue))
                {
                    return;
                }

                if (m_paragraphStyle != null)
                {
                    m_paragraphStyle.Changed -= MarkPropertiesChanged;
                }
                m_paragraphStyle = nextValue;
                HookStyleModels();
                MarkPropertiesChanged();
            }
        }

        public TextStyleSettings textStyle
        {
            get => m_textStyle;
            set
            {
                var nextValue = value ?? new TextStyleSettings();
                if (ReferenceEquals(m_textStyle, nextValue))
                {
                    return;
                }

                if (m_textStyle != null)
                {
                    m_textStyle.Changed -= MarkPropertiesChanged;
                }
                m_textStyle = nextValue;
                HookStyleModels();
                MarkPropertiesChanged();
            }
        }

        public TextBlockWrapMode wrapMode
        {
            get => m_wrapMode;
            set
            {
                m_wrapMode = value;
                MarkPropertiesChanged();
            }
        }

        public TextOverflow textOverflow
        {
            get => m_textOverflow;
            set
            {
                if (m_textOverflow == value)
                {
                    return;
                }

                var wasLinked = m_textOverflow == TextOverflow.Linked;
                m_textOverflow = value;
                m_lastPropagatedTarget = null;
                m_lastPropagatedLayoutGeneration = 0;
                if (wasLinked && value != TextOverflow.Linked && m_linkedOverflowTarget != null)
                {
                    m_linkedOverflowTarget.SetLinkedInputPayload(this, null);
                }

                MarkPropertiesChanged();
            }
        }

        public Margin margin
        {
            get => m_margin;
            set
            {
                m_margin = value ?? new Margin();
                MarkPropertiesChanged();
            }
        }

        public bool enableAutoFontSize
        {
            get => m_autoFontSize.enabled;
            set
            {
                if (m_autoFontSize.enabled == value)
                {
                    return;
                }

                m_autoFontSize.enabled = value;
                MarkPropertiesChanged();
            }
        }

        public float fontSizeMin
        {
            get => m_autoFontSize.fontSizeMin;
            set
            {
                var nextValue = TextAutoFontSizeSettings.NormalizeBound(value);
                if (Mathf.Approximately(m_autoFontSize.fontSizeMin, nextValue))
                {
                    return;
                }

                m_autoFontSize.fontSizeMin = nextValue;
                m_autoFontSize.Normalize();
                MarkPropertiesChanged();
            }
        }

        public float fontSizeMax
        {
            get => m_autoFontSize.fontSizeMax;
            set
            {
                var nextValue = TextAutoFontSizeSettings.NormalizeBound(value);
                if (Mathf.Approximately(m_autoFontSize.fontSizeMax, nextValue))
                {
                    return;
                }

                m_autoFontSize.fontSizeMax = nextValue;
                m_autoFontSize.Normalize();
                MarkPropertiesChanged();
            }
        }

        public bool srgb
        {
            get => SurfaceColorSpace() == ColorSpace.Linear;
            set
            {
                m_colorSpaceOverride = value ? ColorSpace.Linear : ColorSpace.Gamma;
                MarkPropertiesChanged();
            }
        }

        public float scrollX
        {
            get => m_scrollX;
            set => SetScrollX(value);
        }

        public float scrollY
        {
            get => m_scrollY;
            set => SetScrollY(value);
        }

        internal Vector2 visualScrollOffset
        {
            get => m_visualScrollOffset;
            set
            {
                var next = new Vector2(FloatUtil.IsFinite(value.x) ? value.x : 0f,
                    FloatUtil.IsFinite(value.y) ? value.y : 0f);
                if (m_visualScrollOffset == next)
                {
                    return;
                }

                m_visualScrollOffset = next;
                MarkPaintChanged();
            }
        }

        public void ScrollByX(float delta)
        {
            if (TextBlockHorizontalScrollState.OffsetsEqual(delta, 0f))
            {
                return;
            }

            SetScrollX(m_scrollX + delta);
        }

        public void ScrollByY(float delta)
        {
            if (Mathf.Approximately(delta, 0f))
            {
                return;
            }

            SetScrollY(m_scrollY + delta);
        }

        internal bool flowMode
        {
            get => m_flowMode;
            set
            {
                if (m_flowMode == value)
                {
                    return;
                }

                m_flowMode = value;
                m_hasVisibleRange = false;
                m_visibleCapacityHeight = 0;
                MarkPaintChanged();
            }
        }

        internal bool SetVisibleRange(float localStartY, float localEndY, float visibleCapacityHeight)
        {
            if (!TextBlockFlowVisibleRange.TryNormalize(localStartY, localEndY, out var nextStartY, out var nextEndY))
            {
                DebugFlow($"set visible range clears raw=[{localStartY:F3},{localEndY:F3}]");
                return ClearVisibleRange();
            }

            var nextVisibleHeight = nextEndY - nextStartY;
            var nextCapacityHeight = TextBlockFlowVisibleRange.ResolveCapacityHeight(visibleCapacityHeight,
                nextVisibleHeight,
                0f);
            if (m_hasVisibleRange &&
                Mathf.Approximately(m_visibleStartY, nextStartY) &&
                Mathf.Approximately(m_visibleEndY, nextEndY) &&
                m_visibleCapacityHeight == nextCapacityHeight)
            {
                return false;
            }

            m_hasVisibleRange = true;
            m_visibleStartY = nextStartY;
            m_visibleEndY = nextEndY;
            m_visibleCapacityHeight = nextCapacityHeight;
            MarkPaintChanged();
            DebugFlow("set visible range " +
                      $"raw=[{localStartY:F3},{localEndY:F3}] " +
                      $"normalized=[{nextStartY:F3},{nextEndY:F3}] " +
                      $"capacity={m_visibleCapacityHeight}");
            return true;
        }

        internal bool ClearVisibleRange()
        {
            if (!m_hasVisibleRange)
            {
                return false;
            }

            m_hasVisibleRange = false;
            m_visibleStartY = 0f;
            m_visibleEndY = 0f;
            m_visibleCapacityHeight = 0;
            MarkPaintChanged();
            DebugFlow("clear visible range");
            return true;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            SubscribeRichTextEvents();
            HookStyleModels();
            if (m_linkedOverflowTarget != null)
            {
                if (WouldCreateLinkCycle(m_linkedOverflowTarget))
                {
                    m_linkedOverflowTarget = null;
                }
                else
                {
                    m_linkedOverflowTarget.m_linkedUpstreamSource = this;
                }
            }
            canvasPresenter = GetComponent<Milestro.Components.TextBlock>();
            canvasPresenterLookupAttempted = true;
            if (layoutElementCache == null)
            {
                layoutElementLookupAttempted = false;
            }
            rectTransformCache = GetComponent<RectTransform>();
            CaptureObservedRectSize();
            worldSpaceConsumer = GetComponent<Milestro.Components.WorldSpaceTextBlock>() != null;
            ResetRasterizationContext();
            ResetRenderRetryState();
            if (worldSpaceConsumer)
            {
                m_screenSpaceRasterization = false;
                RebuildResources(forceText: true);
                return;
            }

            renderTarget?.MarkContentChanged();
            RequestPreparation(forceText: true);
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                QueueEditorRebuild();
            }
#endif
        }

        protected override void OnDisable()
        {
            UnsubscribeRichTextEvents();
            if (m_linkedOverflowTarget != null)
            {
                m_linkedOverflowTarget.SetLinkedInputPayload(this, null);
            }
            m_lastPropagatedTarget = null;
            m_lastPropagatedLayoutGeneration = 0;
            InlineImages.Dispose();
            TextPreparationScheduler.Cancel(this);
            preparationForceText = false;
            m_visualScrollOffset = Vector2.zero;
            DisposeRenderTarget();
            intrinsicMeasurement?.Dispose();
            intrinsicMeasurement = null;
            horizontalFallbackMeasurement?.Dispose();
            horizontalFallbackMeasurement = null;
            verticalMeasurement?.Dispose();
            verticalMeasurement = null;
            m_hasObservedVerticalMarginContext = false;
            m_hasObservedRectSize = false;
            ResetRasterizationContext();
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            UnsubscribeRichTextEvents();
            if (m_linkedOverflowTarget != null)
            {
                if (ReferenceEquals(m_linkedOverflowTarget.m_linkedUpstreamSource, this))
                {
                    m_linkedOverflowTarget.m_linkedUpstreamSource = null;
                }
                m_linkedOverflowTarget.SetLinkedInputPayload(this, null);
            }
            m_lastPropagatedTarget = null;
            m_lastPropagatedLayoutGeneration = 0;
            InlineImages.Dispose();
            TextPreparationScheduler.Cancel(this);
            preparationForceText = false;
            DisposeRenderTarget();
            intrinsicMeasurement?.Dispose();
            intrinsicMeasurement = null;
            horizontalFallbackMeasurement?.Dispose();
            horizontalFallbackMeasurement = null;
            verticalMeasurement?.Dispose();
            verticalMeasurement = null;
            if (m_paragraphStyle != null)
            {
                m_paragraphStyle.Changed -= MarkPropertiesChanged;
            }
            if (m_textStyle != null)
            {
                m_textStyle.Changed -= MarkPropertiesChanged;
            }
            base.OnDestroy();
        }

        private void SubscribeRichTextEvents()
        {
            if (m_subscribedRichTextEvents)
            {
                return;
            }

            MilestroStyleSheet.StyleSheetChanged += OnExternalStyleSheetChanged;
            MilestroConfiguration.Configuration.RichText.Changed += OnExternalRichTextConfigurationChanged;
            RichTextTagRegistry.Changed += OnExternalRichTextConfigurationChanged;
            InputPromptService.PromptChanged += OnExternalRichTextConfigurationChanged;
            m_subscribedRichTextEvents = true;
        }

        private void UnsubscribeRichTextEvents()
        {
            if (!m_subscribedRichTextEvents)
            {
                return;
            }

            MilestroStyleSheet.StyleSheetChanged -= OnExternalStyleSheetChanged;
            MilestroConfiguration.Configuration.RichText.Changed -= OnExternalRichTextConfigurationChanged;
            RichTextTagRegistry.Changed -= OnExternalRichTextConfigurationChanged;
            InputPromptService.PromptChanged -= OnExternalRichTextConfigurationChanged;
            m_subscribedRichTextEvents = false;
        }

        private void OnExternalStyleSheetChanged(MilestroStyleSheet changedSheet)
        {
            InlineImages.Dispose();
            MarkContentChanged();
        }

        private void OnExternalRichTextConfigurationChanged()
        {
            InlineImages.Dispose();
            MarkContentChanged();
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            HandleHierarchyChanged();
        }

        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            HandleHierarchyChanged();
        }

        private void HandleHierarchyChanged()
        {
            ResetRasterizationContext();
            ResetRenderRetryState();
            if (!isActiveAndEnabled)
            {
                return;
            }

            RequestPreparation();
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                QueueEditorRebuild();
            }
#endif
        }

        internal void SetCanvasPresenter(Milestro.Components.TextBlock presenter)
        {
            canvasPresenter = presenter;
            canvasPresenterLookupAttempted = true;
        }

        internal void SetWorldSpaceConsumer()
        {
            m_screenSpaceRasterization = false;
            if (worldSpaceConsumer)
            {
                return;
            }

            worldSpaceConsumer = true;
            if (!isActiveAndEnabled)
            {
                return;
            }

            var forceText = preparationForceText;
            preparationForceText = false;
            TextPreparationScheduler.Cancel(this);
            RebuildResources(forceText || renderTarget == null);
        }

        private Milestro.Components.TextBlock? CanvasPresenterComponent()
        {
            if (canvasPresenter != null)
            {
                return canvasPresenter;
            }

            if (canvasPresenterLookupAttempted || worldSpaceConsumer)
            {
                return null;
            }

            canvasPresenterLookupAttempted = true;
            canvasPresenter = GetComponent<Milestro.Components.TextBlock>();
            return canvasPresenter;
        }

        internal void SetLayoutElement(Milestro.Components.TextBlockLayoutElement layoutElement)
        {
            layoutElementCache = layoutElement;
            layoutElementLookupAttempted = true;
        }

        internal void ClearLayoutElement(Milestro.Components.TextBlockLayoutElement layoutElement)
        {
            if (ReferenceEquals(layoutElementCache, layoutElement))
            {
                layoutElementCache = null;
                layoutElementLookupAttempted = false;
            }
        }

        private Milestro.Components.TextBlockLayoutElement? LayoutElementComponent()
        {
            if (layoutElementCache != null)
            {
                return layoutElementCache;
            }

            if (layoutElementLookupAttempted)
            {
                return null;
            }

            layoutElementLookupAttempted = true;
            layoutElementCache = GetComponent<Milestro.Components.TextBlockLayoutElement>();
            return layoutElementCache;
        }

        private void Update()
        {
            if (m_rebuildingResources)
            {
                return;
            }
            if (InlineImages.Changed)
            {
                InlineImages.Changed = false;
                MarkContentChanged();
            }
            UpdateGlyphMeshPresentationCapability();
            ObserveMarginChanges();
            ObserveVerticalLayoutChanges();
            var rasterChanged = RasterizationContextChanged();
            if (rasterChanged)
            {
                ResetRenderRetryState();
            }
            if (!IsFailedRetrySuppressed() &&
                (preparationForceText || renderTarget == null || renderTarget.HasPendingWork || rasterChanged))
            {
                if (worldSpaceConsumer || CanvasPresenterComponent() == null)
                {
                    TextPreparationScheduler.Cancel(this);
                    var forceText = preparationForceText;
                    preparationForceText = false;
                    RebuildResources(forceText);
                }
                else
                {
                    RequestPreparation();
                }
            }
        }

        bool ITextPreparationParticipant.IsPreparationActive => this && isActiveAndEnabled;

        void ITextPreparationParticipant.PrepareText()
        {
            var forceText = preparationForceText;
            preparationForceText = false;
            RebuildResources(forceText);
        }

        internal void RequestPreparation(bool forceText = false)
        {
            preparationForceText |= forceText;
            _ = CanvasPresenterComponent();
            if (!worldSpaceConsumer)
            {
                TextPreparationScheduler.Request(this);
            }
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            if (m_margin == null)
            {
                m_margin = new Margin();
            }
            if (m_paragraphStyle == null)
            {
                m_paragraphStyle = new ParagraphStyleSettings();
            }
            if (m_textStyle == null)
            {
                m_textStyle = new TextStyleSettings();
            }
            HookStyleModels();
            m_margin.Normalize();
            m_scrollX = FloatUtil.IsFinite(m_scrollX) ? Mathf.Max(0f, m_scrollX) : 0f;
            m_scrollY = FloatUtil.IsFinite(m_scrollY) ? Mathf.Max(0f, m_scrollY) : 0f;
            m_autoFontSize.Normalize();
            if (m_linkedOverflowTarget != null && WouldCreateLinkCycle(m_linkedOverflowTarget))
            {
                m_linkedOverflowTarget = null;
            }
            else if (m_linkedOverflowTarget != null)
            {
                m_linkedOverflowTarget.m_linkedUpstreamSource = this;
            }
            MarkPropertiesChanged();
            if (isActiveAndEnabled)
            {
                QueueEditorRebuild();
            }
        }
#endif

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            var rectTransform = RectTransformComponent();
            var nextSize = rectTransform != null ? rectTransform.rect.size : Vector2.zero;
            var hadSize = m_hasObservedRectSize;
            var heightChanged = !hadSize || !Mathf.Approximately(nextSize.y, m_observedRectSize.y);
            var widthChanged = !hadSize || !Mathf.Approximately(nextSize.x, m_observedRectSize.x);
            if (!isActiveAndEnabled)
            {
                if (widthChanged || heightChanged)
                {
                    rasterContextValid = false;
                }
                return;
            }

            m_observedRectSize = nextSize;
            m_hasObservedRectSize = true;
            if (hadSize && !widthChanged && !heightChanged)
            {
                return;
            }

            rasterContextValid = false;
            m_hasObservedVerticalMarginContext = false;
            ResetRenderRetryState();
            if (!heightChanged && widthChanged &&
                renderTarget != null && renderTarget.IsVertical)
            {
                renderTarget.MarkPaintChanged();
            }
            else
            {
                renderTarget?.MarkPropertiesChanged();
            }

            RequestPreparation();
            if (!CanvasUpdateRegistry.IsRebuildingLayout())
            {
                var layout = LayoutElementComponent();
                if (layout != null && layout.isActiveAndEnabled &&
                    HasDependentAutoSizedAxis(layout, widthChanged, heightChanged))
                {
                    layout.NotifyDependentAxisDimensionChanged();
                }
            }
#if UNITY_EDITOR
            QueueEditorRebuild();
#endif
        }

        private bool HasDependentAutoSizedAxis(Milestro.Components.TextBlockLayoutElement layout,
            bool widthChanged,
            bool heightChanged)
        {
            if (IsVerticalRequested())
            {
                return (heightChanged && layout.widthMode != TextWidthMode.Fixed) ||
                       (widthChanged && layout.heightMode == TextHeightMode.Auto);
            }

            return (widthChanged && layout.heightMode == TextHeightMode.Auto) ||
                   (enableAutoFontSize && heightChanged &&
                    layout.heightMode == TextHeightMode.Fixed &&
                    layout.widthMode != TextWidthMode.Fixed);
        }

#if UNITY_EDITOR
        private void QueueEditorRebuild()
        {
            if (Application.isPlaying || m_editorRebuildQueued)
            {
                return;
            }

            m_editorRebuildQueued = true;
            EditorApplication.delayCall += RebuildResourcesFromEditorDelayCall;
        }

        private void RebuildResourcesFromEditorDelayCall()
        {
            m_editorRebuildQueued = false;
            if (!this || !isActiveAndEnabled)
            {
                return;
            }

            var forceText = preparationForceText;
            preparationForceText = false;
            TextPreparationScheduler.Cancel(this);
            RebuildResources(forceText);
        }
#endif

        private void RebuildResources(bool forceText)
        {
            if (m_rebuildingResources)
            {
                return;
            }

            m_rebuildingResources = true;
            try
            {
                RebuildResourcesCore(forceText);
            }
            finally
            {
                m_rebuildingResources = false;
            }
        }

        private void RebuildResourcesCore(bool forceText)
        {
            UpdateGlyphMeshPresentationCapability();
            var previousOutputVersion = OutputVersion;
            var previousTexture = OutputTexture;
            var previousUvRect = OutputUvRect;
            var previousHasOutput = HasOutput;
            ObserveMarginChanges();
            ObserveVerticalLayoutChanges();
            if (!forceText &&
                renderTarget != null &&
                !renderTarget.HasPendingWork &&
                !RasterizationContextChanged())
            {
                return;
            }

            var notifiedOutputChanged = false;
            var targetRebuildExecuted = false;
            var profiling = TextBlockPipelineProfiler.Enabled;
            using var rebuildScope = profiling
                ? TextBlockPipelineProfiler.RebuildMarker.Auto()
                : default;
            try
            {
                TextBlockVerticalLayoutSupport.ValidateProducer(this);

                TextBlockRenderTargetSettings settings;
                using (profiling ? TextBlockPipelineProfiler.SettingsMarker.Auto() : default)
                {
                    settings = CurrentSettings();
                }

                if (TextBlockVerticalLayoutSupport.IsVertical(settings))
                {
                    var rectTransform = RectTransformComponent();
                    if (rectTransform != null &&
                        (rectTransform.rect.width <= 0f || rectTransform.rect.height <= 0f))
                    {
                        return;
                    }
                }

                Vector2Int currentSize;
                using (profiling ? TextBlockPipelineProfiler.SizeMarker.Auto() : default)
                {
                    currentSize = CurrentSize();
                }

                TextBlockRenderViewport viewport;
                using (profiling ? TextBlockPipelineProfiler.ViewportMarker.Auto() : default)
                {
                    viewport = CurrentViewportWithRasterization(currentSize);
                }

                if (m_screenSpaceRasterization && !rasterContextValid)
                {
#if UNITY_EDITOR
                    QueueEditorRebuild();
#endif
                    return;
                }

                bool rebuilt;
                var hadOutput = HasOutput;
                targetRebuildExecuted = true;
                using (profiling ? TextBlockPipelineProfiler.TargetRebuildMarker.Auto() : default)
                {
                    rebuilt = RenderTarget.Rebuild(viewport,
                        SurfaceColorSpace(),
                        settings,
                        forceText,
                        this);
                }
                if (RenderTarget.LastLayoutError != null)
                {
                    m_lastLayoutError = RenderTarget.LastLayoutError;
                    if (hadOutput && !HasOutput)
                    {
                        notifiedOutputChanged = true;
                        NotifyOutputChanged();
                    }
                    return;
                }
                m_lastLayoutError = null;
                if (hadOutput && !HasOutput)
                {
                    notifiedOutputChanged = true;
                    NotifyOutputChanged();
                }
                DebugFlow("rebuild " +
                          $"forceText={forceText} rebuilt={rebuilt} currentSize={currentSize.x}x{currentSize.y} " +
                          $"hasRange={m_hasVisibleRange} range=[{m_visibleStartY:F3},{m_visibleEndY:F3}] " +
                          $"capacity={m_visibleCapacityHeight} " +
                          $"hasOutput={HasOutput} output={OutputWidth}x{OutputHeight} " +
                          $"viewport={viewportWidth:F3}x{viewportHeight:F3} content={contentWidth:F3}x{contentHeight:F3}");
                if (!rebuilt)
                {
#if UNITY_EDITOR
                    QueueEditorRebuild();
#endif
                }
                else
                {
                    ApplyHorizontalScrollState(RenderTarget.HorizontalScrollState);
                    if (!m_flowMode)
                    {
                        var nextScrollY = RenderTarget.ScrollOffset.y;
                        if (!Mathf.Approximately(m_scrollY, nextScrollY))
                        {
                            m_scrollY = nextScrollY;
                        }
                    }
                }
                SyncPaginationAndLinkedOverflow();
            }
            catch (Exception error)
            {
                targetRebuildExecuted = true;
                m_lastLayoutError = error;
                if (renderTarget != null)
                {
                    renderTarget.InvalidateFailedOutput();
                }
                // Consumers must drop their previous Texture/UvRect even though
                // the rebuild exception interrupts the caller's normal apply
                // step. HasOutput is false at this point, so the observer clears
                // the stale graphic immediately.
                notifiedOutputChanged = true;
                NotifyOutputChanged();
#if UNITY_EDITOR
                Debug.LogException(error, this);
#endif
            }
            finally
            {
                if (HasOutput && (previousOutputVersion != OutputVersion ||
                    previousTexture != OutputTexture ||
                    previousUvRect != OutputUvRect ||
                    previousHasOutput != HasOutput))
                {
                    notifiedOutputChanged = true;
                    NotifyOutputChanged();
                }

                if (!notifiedOutputChanged && targetRebuildExecuted)
                {
                    CanvasPresenterComponent()?.RefreshInlineImagePresentation(this);
                }
            }
        }

        public void RebuildOutput(bool forceText)
        {
            forceText |= preparationForceText;
            if (forceText)
            {
                ResetRenderRetryState();
            }
            preparationForceText = false;
            TextPreparationScheduler.Cancel(this);
            RebuildResources(forceText);
        }

        internal bool TryHitLink(Vector2 normalizedViewportPoint, out TextBlockLinkHit hit)
        {
            if (renderTarget == null)
            {
                hit = default;
                return false;
            }

            return renderTarget.TryHitLink(normalizedViewportPoint, out hit);
        }

        internal bool TryGetContentSnapshot(out TextBlockContentSnapshot snapshot)
        {
            if (renderTarget == null)
            {
                snapshot = default;
                return false;
            }

            return renderTarget.TryGetContentSnapshot(out snapshot);
        }

        internal bool TryGetLinkGeometrySnapshot(out TextBlockLinkGeometrySnapshot snapshot, out long generation)
        {
            if (renderTarget == null)
            {
                snapshot = default;
                generation = 0;
                return false;
            }

            return renderTarget.TryGetLinkGeometrySnapshot(out snapshot, out generation);
        }

        internal bool TryGetInlineImageGeometrySnapshot(out TextBlockLinkGeometrySnapshot snapshot)
        {
            snapshot = default;
            if (renderTarget == null)
            {
                return false;
            }

            if (!Application.isPlaying &&
                !m_evaluatingEditModePresentation &&
                !m_rebuildingResources &&
                renderTarget is TextBlockRenderTarget concreteTarget &&
                concreteTarget.NeedsImmediatePresentationEvaluation)
            {
                m_evaluatingEditModePresentation = true;
                try
                {
                    var settings = CurrentSettings();
                    var currentSize = CurrentSize();
                    var viewport = CurrentViewportWithRasterization(currentSize);
                    if (m_screenSpaceRasterization && !rasterContextValid)
                    {
                        viewport = CurrentViewport(currentSize);
                    }

                    if (concreteTarget.TryBuildImmediatePresentationSnapshot(viewport, settings, out snapshot))
                    {
                        return true;
                    }
                }
                finally
                {
                    m_evaluatingEditModePresentation = false;
                }
            }

            return renderTarget.TryGetInlineImageGeometrySnapshot(out snapshot);
        }

        internal void EnsureEditModePresentationPrepared()
        {
            if (Application.isPlaying || m_evaluatingEditModePresentation || m_rebuildingResources)
            {
                return;
            }

            m_evaluatingEditModePresentation = true;
            try
            {
                var forceText = preparationForceText;
                if (InlineImages.Changed)
                {
                    InlineImages.Changed = false;
                    forceText = true;
                }

                if (renderTarget == null || forceText || renderTarget.HasPendingWork)
                {
                    RebuildOutput(forceText);
                }

                if (InlineImages.Changed)
                {
                    InlineImages.Changed = false;
                    RebuildOutput(forceText: true);
                }

                if (renderTarget is TextBlockRenderTarget concreteTarget &&
                    concreteTarget.NeedsImmediatePresentationEvaluation)
                {
                    TextBlockVerticalLayoutSupport.ValidateProducer(this);
                    var settings = CurrentSettings();
                    var currentSize = CurrentSize();
                    var viewport = CurrentViewportWithRasterization(currentSize);
                    if (m_screenSpaceRasterization && !rasterContextValid)
                    {
                        viewport = CurrentViewport(currentSize);
                    }

                    concreteTarget.EvaluateImmediatePresentationLayout(viewport, settings);
                    ApplyHorizontalScrollState(concreteTarget.HorizontalScrollState);
                    if (!m_flowMode)
                    {
                        var nextScrollY = concreteTarget.ScrollOffset.y;
                        if (!Mathf.Approximately(m_scrollY, nextScrollY))
                        {
                            m_scrollY = nextScrollY;
                        }
                    }

                    SyncPaginationAndLinkedOverflow();
                }
            }
            finally
            {
                m_evaluatingEditModePresentation = false;
            }
        }

        internal bool TryGetTextQuerySnapshot(out TextBlockTextQuerySnapshot snapshot)
        {
            snapshot = default;
            return renderTarget != null && renderTarget.TryGetTextQuerySnapshot(out snapshot);
        }

        internal bool TryGetOutputFlowSlice(out float startY, out float endY)
        {
            startY = 0f;
            endY = 0f;
            return renderTarget != null && renderTarget.TryGetOutputFlowSlice(out startY, out endY);
        }

        private Vector2Int CurrentSize()
        {
            var rectTransform = RectTransformComponent();
            if (rectTransform == null)
            {
                return Vector2Int.one;
            }

            var rect = rectTransform.rect;
            return new Vector2Int(Mathf.Max(1, Mathf.CeilToInt(rect.width)),
                Mathf.Max(1, Mathf.CeilToInt(rect.height)));
        }

        private ColorSpace SurfaceColorSpace()
        {
            return m_colorSpaceOverride ?? UnitySkiaRenderTextureDescriptor.DefaultColorSpace;
        }

        internal TextBlockRenderTargetSettings CurrentSettings()
        {
            HookStyleModels();
            var settings = TextBlockRenderTargetSettingsBuilder.BuildFrom(this);
            var layout = LayoutElementComponent();
            var requestedVertical = IsVerticalRequested();
            var marginContext = requestedVertical
                ? ResolveVerticalMarginContext(m_textStyle.size, RectTransformComponent())
                : (MarginResolveContext?)null;
            if (marginContext.HasValue)
            {
                settings = settings.WithVerticalLayout(marginContext.Value,
                    layout != null && layout.isActiveAndEnabled
                        ? layout.heightMode
                        : TextHeightMode.Fixed);
            }
            if (layout != null && layout.isActiveAndEnabled &&
                ((enableAutoFontSize && textOverflow != TextOverflow.Ellipsis) ||
                 layout.widthMode != TextWidthMode.Fixed ||
                 layout.heightMode != TextHeightMode.Fixed))
            {
                var sizing = ResolveSizing(RectTransformComponent()?.rect.width,
                    out var usesVerticalSizing);
                var available = TextSizingBounds.ExternalAvailableSize(RectTransformComponent()!);
                settings = settings.WithSizing(sizing,
                    available,
                    layout.heightMode,
                    marginContext,
                    usesVerticalSizing);
            }
            return settings;
        }

        private void HookStyleModels()
        {
            if (m_paragraphStyle != null)
            {
                m_paragraphStyle.Changed -= MarkPropertiesChanged;
                m_paragraphStyle.Changed += MarkPropertiesChanged;
            }
            if (m_textStyle != null)
            {
                m_textStyle.Changed -= MarkPropertiesChanged;
                m_textStyle.Changed += MarkPropertiesChanged;
            }
        }

        private RectTransform? RectTransformComponent()
        {
            if (rectTransformCache == null)
            {
                rectTransformCache = GetComponent<RectTransform>();
            }

            return rectTransformCache;
        }

        private ResolvedMargin ResolveMargin(TextBlockRenderTargetSettings settings, Vector2Int containerSizePixels)
        {
            var referenceSize = settings.Sizing.HasValue ? settings.MarginReferenceSize :
                new Vector2(containerSizePixels.x, containerSizePixels.y);
            return settings.Margin.Resolve(new MarginResolveContext(referenceSize.x,
                referenceSize.y,
                settings.TextStyle.size));
        }

        private ITextBlockRenderTarget RenderTarget
        {
            get
            {
                if (renderTarget == null)
                {
                    renderTarget = renderTargetFactory?.Invoke() ??
                        new TextBlockRenderTarget(allowGlyphMesh: CanvasPresenterComponent() != null);
                    if (TextPipelineDiagnostics.FreshnessEnabled && renderTarget is TextBlockRenderTarget target)
                    {
                        target.Freshness = retiredFreshness;
                    }
                    renderTarget.SetRevealState(m_revealGraphemes,
                        m_revealFadeGraphemes,
                        m_revealFadeOffsetY,
                        m_revealSettledGraphemes,
                        m_revealPauses,
                        m_revealPauseCount);
                    renderTarget.SetActivePageIndex(m_requestedPage);
                    UpdateGlyphMeshPresentationCapability();
                    renderTarget.RenderEventCompleted += OnRenderEventCompleted;
                    renderTarget.SurfaceLost += OnSurfaceLost;
                }

                return renderTarget;
            }
        }

        internal void EnsureLayoutPrepared()
        {
            EnsureLayoutPrepared(fromUpstream: false);
        }

        private void EnsureLayoutPrepared(bool fromUpstream)
        {
            if (m_preparingLayout || m_rebuildingResources)
            {
                return;
            }

            if (!fromUpstream)
            {
                var root = FindLinkedUpstreamRoot();
                if (!ReferenceEquals(root, this))
                {
                    root.EnsureLayoutPrepared(fromUpstream: true);
                }
            }

            m_preparingLayout = true;
            try
            {
                if (renderTarget == null || preparationForceText || renderTarget.NeedsLayoutPreparation)
                {
                    RebuildOutput(forceText: false);
                }

                if (renderTarget == null || renderTarget.NeedsLayoutPreparation)
                {
                    TextBlockVerticalLayoutSupport.ValidateProducer(this);
                    var settings = CurrentSettings();
                    var currentSize = CurrentSize();
                    RenderTarget.Rebuild(
                        TextBlockRenderViewport.Invisible(currentSize, m_horizontalScrollState),
                        SurfaceColorSpace(),
                        settings,
                        forceText: false,
                        this);
                    SyncPaginationAndLinkedOverflow();
                }
                else if (m_textOverflow == TextOverflow.Linked && m_linkedOverflowTarget != null)
                {
                    SyncPaginationAndLinkedOverflow();
                }
            }
            finally
            {
                m_preparingLayout = false;
            }
        }

        private TextBlockRenderTextureProducer FindLinkedUpstreamRoot()
        {
            var root = this;
            HashSet<TextBlockRenderTextureProducer>? visited = null;
            while (root.m_linkedUpstreamSource != null)
            {
                var upstream = root.m_linkedUpstreamSource;
                if (upstream.m_textOverflow != TextOverflow.Linked ||
                    !ReferenceEquals(upstream.m_linkedOverflowTarget, root))
                {
                    break;
                }

                visited ??= new HashSet<TextBlockRenderTextureProducer> { root };
                if (!visited.Add(upstream))
                {
                    break;
                }

                root = upstream;
            }

            return root;
        }

        private void SyncPaginationAndLinkedOverflow()
        {
            if (renderTarget == null)
            {
                return;
            }

            var pageList = renderTarget.Pages;
            var count = Math.Max(1, pageList.Count);
            if (m_textOverflow == TextOverflow.Linked)
            {
                if (renderTarget.ActivePageIndex != 0)
                {
                    renderTarget.SetActivePageIndex(0);
                }
            }
            else if (m_requestedPage >= count)
            {
                m_requestedPage = Math.Max(0, count - 1);
                renderTarget.SetActivePageIndex(m_requestedPage);
            }

            NotifyPageChangedIfNeeded(count);

            if (m_textOverflow != TextOverflow.Linked ||
                m_linkedOverflowTarget == null ||
                WouldCreateLinkCycle(m_linkedOverflowTarget))
            {
                return;
            }

            var generation = renderTarget.LayoutGeneration;
            if (ReferenceEquals(m_lastPropagatedTarget, m_linkedOverflowTarget) &&
                m_lastPropagatedLayoutGeneration == generation &&
                generation != 0)
            {
                return;
            }

            var payload = renderTarget.ActivePayload;
            if (payload == null)
            {
                return;
            }

            m_lastPropagatedTarget = m_linkedOverflowTarget;
            m_lastPropagatedLayoutGeneration = generation;

            var nextPayload = pageList.Count > 1
                ? payload.SliceUtf16(pageList[1].StartUtf16)
                : ParagraphPayload.MakeText(string.Empty);

            var target = m_linkedOverflowTarget;
            target.m_linkedUpstreamSource = this;
            target.SetLinkedInputPayload(this, nextPayload);
            target.EnsureLayoutPrepared(fromUpstream: true);
        }

        private void NotifyPageChangedIfNeeded(int resolvedPageCount)
        {
            var effectivePage = m_textOverflow == TextOverflow.Linked
                ? 0
                : Mathf.Clamp(m_requestedPage, 0, Math.Max(0, resolvedPageCount - 1));
            if (effectivePage == m_lastNotifiedPage && resolvedPageCount == m_lastNotifiedPageCount)
            {
                return;
            }

            m_lastNotifiedPage = effectivePage;
            m_lastNotifiedPageCount = resolvedPageCount;
            PageChanged?.Invoke(effectivePage, resolvedPageCount);
        }

        internal void DisposeRenderTarget()
        {
            if (renderTarget == null)
            {
                return;
            }

            renderTarget.RenderEventCompleted -= OnRenderEventCompleted;
            renderTarget.SurfaceLost -= OnSurfaceLost;
            renderTarget.Dispose();
            if (TextPipelineDiagnostics.FreshnessEnabled && renderTarget is TextBlockRenderTarget target)
            {
                retiredFreshness = target.Freshness;
            }
            renderTarget = null;
        }

        private void ResetRenderRetryState()
        {
            m_consecutiveFailedRenderRetries = 0;
#if UNITY_EDITOR
            m_editorSkippedRenderRetries = 0;
#endif
        }

        private bool IsFailedRetrySuppressed()
        {
            if (m_consecutiveFailedRenderRetries <= MaxConsecutiveFailedRenderRetries)
            {
                return false;
            }

            if (UnityAutoRenderTextureSurface.ReadCurrentDeviceEpoch() != m_failedRetryDeviceEpoch)
            {
                m_consecutiveFailedRenderRetries = 0;
                return false;
            }

            return true;
        }

        private void OnSurfaceLost()
        {
            if (!this)
            {
                return;
            }

            ResetRenderRetryState();
            NotifyOutputChanged();
            if (!isActiveAndEnabled)
            {
                return;
            }

            RequestPreparation();
#if UNITY_EDITOR
            QueueEditorRebuild();
#endif
        }

        private void OnRenderEventCompleted(UnitySkiaRenderTextureSurface.RenderSubmissionStatus status)
        {
            if (!this)
            {
                return;
            }

            if (status == UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn)
            {
                ResetRenderRetryState();
                if (!m_rebuildingResources)
                {
                    NotifyOutputChanged();
                    if (isActiveAndEnabled && renderTarget != null && renderTarget.HasPendingWork)
                    {
                        RequestPreparation();
#if UNITY_EDITOR
                        if (!Application.isPlaying)
                        {
                            QueueEditorRebuild();
                        }
#endif
                    }
                }
#if UNITY_EDITOR
                if (!Application.isPlaying && isActiveAndEnabled)
                {
                    UnitySkiaRenderTextureSurface.QueueEditorViewRepaint();
                }
#endif
                return;
            }

            if (!HasOutput && !m_rebuildingResources)
            {
                NotifyOutputChanged();
            }

            if (!isActiveAndEnabled)
            {
                return;
            }

            if (status == UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Skipped)
            {
                RequestPreparation();
#if UNITY_EDITOR
                if (!Application.isPlaying && m_editorSkippedRenderRetries < MaxEditorSkippedRenderRetries)
                {
                    ++m_editorSkippedRenderRetries;
                    QueueEditorRebuild();
                }
#endif
                return;
            }

            if (status == UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Failed)
            {
                var currentEpoch = UnityAutoRenderTextureSurface.ReadCurrentDeviceEpoch();
                if (m_consecutiveFailedRenderRetries > 0 && currentEpoch != m_failedRetryDeviceEpoch)
                {
                    m_consecutiveFailedRenderRetries = 0;
                }
                m_failedRetryDeviceEpoch = currentEpoch;
                ++m_consecutiveFailedRenderRetries;
                if (m_consecutiveFailedRenderRetries <= MaxConsecutiveFailedRenderRetries)
                {
                    RequestPreparation();
#if UNITY_EDITOR
                    QueueEditorRebuild();
#endif
                }
            }
        }

        private void MarkPropertiesChanged()
        {
            ResetRenderRetryState();
            var writingMode = m_paragraphStyle?.writingMode ?? WritingMode.HorizontalTb;
            if (m_hasObservedWritingMode && writingMode != m_observedWritingMode)
            {
                m_scrollX = 0f;
                m_scrollY = 0f;
                m_horizontalScrollState = default;
                m_visualScrollOffset = Vector2.zero;
            }
            m_observedWritingMode = writingMode;
            m_hasObservedWritingMode = true;
            intrinsicMeasurement?.Dispose();
            intrinsicMeasurement = null;
            horizontalFallbackMeasurement?.Dispose();
            horizontalFallbackMeasurement = null;
            verticalMeasurement?.Dispose();
            verticalMeasurement = null;
            m_hasObservedVerticalMarginContext = false;
            renderTarget?.MarkPropertiesChanged();
            RequestPreparation();
            NotifyLayoutChanged();
            CaptureObservedMargin();
        }

        private void ObserveMarginChanges()
        {
            if (m_margin == null)
            {
                m_hasObservedMargin = false;
                return;
            }

            if (!m_hasObservedMargin)
            {
                CaptureObservedMargin();
                return;
            }

            if (MarginValuesEqual(m_margin.Left, m_observedMarginLeft) &&
                MarginValuesEqual(m_margin.Top, m_observedMarginTop) &&
                MarginValuesEqual(m_margin.Right, m_observedMarginRight) &&
                MarginValuesEqual(m_margin.Bottom, m_observedMarginBottom))
            {
                return;
            }

            MarkPropertiesChanged();
        }

        private void ObserveVerticalLayoutChanges()
        {
            if (!IsVerticalRequested())
            {
                m_hasObservedVerticalMarginContext = false;
                return;
            }

            var next = ResolveVerticalMarginContext(m_textStyle.size, RectTransformComponent());
            if (m_hasObservedVerticalMarginContext &&
                VerticalMarginContextsEqual(next, m_observedVerticalMarginContext))
            {
                return;
            }

            var changed = m_hasObservedVerticalMarginContext;
            m_observedVerticalMarginContext = next;
            m_hasObservedVerticalMarginContext = true;
            if (changed)
            {
                MarkPropertiesChanged();
            }
        }

        private void CaptureObservedRectSize()
        {
            var rectTransform = RectTransformComponent();
            if (rectTransform == null)
            {
                m_hasObservedRectSize = false;
                return;
            }

            m_observedRectSize = rectTransform.rect.size;
            m_hasObservedRectSize = true;
        }

        private static bool VerticalMarginContextsEqual(MarginResolveContext left,
            MarginResolveContext right)
        {
            return Mathf.Approximately(left.ContainerWidth, right.ContainerWidth) &&
                   Mathf.Approximately(left.ViewportWidth, right.ViewportWidth) &&
                   Mathf.Approximately(left.ViewportHeight, right.ViewportHeight) &&
                   Mathf.Approximately(left.FontSize, right.FontSize) &&
                   left.HasContainerWidth == right.HasContainerWidth &&
                   left.HasViewport == right.HasViewport;
        }

        private void CaptureObservedMargin()
        {
            if (m_margin == null)
            {
                m_hasObservedMargin = false;
                return;
            }

            m_observedMarginLeft = m_margin.Left;
            m_observedMarginTop = m_margin.Top;
            m_observedMarginRight = m_margin.Right;
            m_observedMarginBottom = m_margin.Bottom;
            m_hasObservedMargin = true;
        }

        private static bool MarginValuesEqual(MarginValue left, MarginValue right)
        {
            return BitConverter.SingleToInt32Bits(left.Value) ==
                   BitConverter.SingleToInt32Bits(right.Value) &&
                   left.Unit == right.Unit &&
                   left.Auto == right.Auto;
        }

        private void MarkContentChanged()
        {
            if (TextPipelineDiagnostics.FreshnessEnabled)
            {
                if (RenderTarget is TextBlockRenderTarget target)
                {
                    target.Freshness.Request(Time.frameCount);
                }
            }
            ResetRenderRetryState();
            intrinsicMeasurement?.Dispose();
            intrinsicMeasurement = null;
            horizontalFallbackMeasurement?.Dispose();
            horizontalFallbackMeasurement = null;
            verticalMeasurement?.Dispose();
            verticalMeasurement = null;
            m_hasObservedVerticalMarginContext = false;
            renderTarget?.MarkContentChanged();
            RequestPreparation();
            NotifyLayoutChanged();
        }

        private void SetScrollX(float value)
        {
            var nextScrollX = FloatUtil.IsFinite(value) ? Mathf.Max(0f, value) : 0f;
            m_horizontalScrollState = m_horizontalScrollState.WithUserRequest(nextScrollX);
            if (TextBlockHorizontalScrollState.OffsetsEqual(m_scrollX, nextScrollX))
            {
                return;
            }

            m_scrollX = nextScrollX;
            ResetRenderRetryState();
            renderTarget?.MarkPaintChanged();
            RequestPreparation();
        }

        internal TextBlockHorizontalScrollState horizontalScrollState => m_horizontalScrollState;

        internal void ApplyHorizontalScrollState(TextBlockHorizontalScrollState state)
        {
            m_horizontalScrollState = state;
            m_scrollX = state.ScrollX;
        }

        private void SetScrollY(float value)
        {
            var nextScrollY = FloatUtil.IsFinite(value) ? Mathf.Max(0f, value) : 0f;
            if (Mathf.Approximately(m_scrollY, nextScrollY))
            {
                return;
            }

            m_scrollY = nextScrollY;
            ResetRenderRetryState();
            renderTarget?.MarkPaintChanged();
            RequestPreparation();
        }

        private void NotifyLayoutChanged()
        {
            LayoutChanged?.Invoke();
        }

        internal TextBlockRenderViewport CurrentViewport(Vector2Int layoutSizePixels)
        {
            if (!m_flowMode)
            {
                return TextBlockRenderViewport.Fixed(layoutSizePixels,
                    m_horizontalScrollState,
                    new Vector2(m_scrollX, m_scrollY),
                    m_visualScrollOffset);
            }

            if (!m_hasVisibleRange)
            {
                DebugFlow($"current viewport invisible: no visible range layout={layoutSizePixels.x}x{layoutSizePixels.y}");
                return TextBlockRenderViewport.Invisible(layoutSizePixels, m_horizontalScrollState);
            }

            if (!TextBlockFlowVisibleRange.TryNormalize(m_visibleStartY,
                    m_visibleEndY,
                    layoutSizePixels.y,
                    out var visibleStartY,
                    out var visibleEndY))
            {
                DebugFlow("current viewport invisible: normalized empty " +
                          $"stored=[{m_visibleStartY:F3},{m_visibleEndY:F3}] " +
                          $"layout={layoutSizePixels.x}x{layoutSizePixels.y}");
                return TextBlockRenderViewport.Invisible(layoutSizePixels, m_horizontalScrollState);
            }

            var visibleHeight = visibleEndY - visibleStartY;
            var visibleSizePixels = new Vector2Int(layoutSizePixels.x,
                Mathf.Max(1, Mathf.RoundToInt(visibleHeight)));
            var capacityHeight = TextBlockFlowVisibleRange.ResolveCapacityHeight(m_visibleCapacityHeight,
                visibleHeight,
                layoutSizePixels.y);
            var outputSizePixels = new Vector2Int(layoutSizePixels.x, capacityHeight);
            DebugFlow("current viewport flow slice " +
                      $"stored=[{m_visibleStartY:F3},{m_visibleEndY:F3}] " +
                      $"normalized=[{visibleStartY:F3},{visibleEndY:F3}] " +
                      $"visibleHeight={visibleHeight:F3} layout={layoutSizePixels.x}x{layoutSizePixels.y} " +
                      $"visibleOutput={visibleSizePixels.x}x{visibleSizePixels.y} " +
                      $"output={outputSizePixels.x}x{outputSizePixels.y}");
            return TextBlockRenderViewport.FlowSlice(layoutSizePixels,
                outputSizePixels,
                visibleSizePixels,
                m_horizontalScrollState,
                visibleStartY);
        }

        internal TextBlockRenderViewport CurrentViewportWithRasterization(Vector2Int layoutSizePixels)
        {
            var viewport = CurrentViewport(layoutSizePixels);
            if (!m_screenSpaceRasterization)
            {
                return viewport;
            }

            var rectTransform = RectTransformComponent();
            if (rectTransform == null || !TryCaptureRasterizationContext(rectTransform, out var context))
            {
                rasterContextValid = false;
                return viewport.WithScreenSpaceRasterization(0f);
            }

            if (rasterContextValid && context.Matches(rasterContextCache))
            {
                return viewport.WithScreenSpaceRasterization(rasterDesiredScaleCache);
            }

            ScreenSpaceRasterMeasurement measurement;
            var profiling = TextBlockPipelineProfiler.Enabled;
            using (profiling ? TextBlockPipelineProfiler.RasterMeasureMarker.Auto() : default)
            {
                if (!ScreenSpaceRasterMetrics.TryMeasure(rectTransform,
                        context.RootCanvas,
                        worldCorners,
                        out measurement))
                {
                    rasterContextValid = false;
                    return viewport.WithScreenSpaceRasterization(0f);
                }
            }

            rasterContextCache = context;
            rasterDesiredScaleCache = measurement.DesiredScale;
            rasterContextValid = true;
            return viewport.WithScreenSpaceRasterization(measurement.DesiredScale);
        }

        private bool RasterizationContextChanged()
        {
            if (!m_screenSpaceRasterization)
            {
                return false;
            }

            var rectTransform = RectTransformComponent();
            if (rectTransform == null || !TryCaptureRasterizationContext(rectTransform, out var context))
            {
                return true;
            }

            return !rasterContextValid || !context.Matches(rasterContextCache);
        }

        private bool TryCaptureRasterizationContext(RectTransform rectTransform,
            out ScreenSpaceRasterMetrics.RasterizationContext context)
        {
            var canvas = CanvasComponent();
            return ScreenSpaceRasterMetrics.TryCapture(rectTransform, canvas, out context);
        }

        private Canvas? CanvasComponent()
        {
            if (canvasCache != null)
            {
                return canvasCache;
            }

            if (canvasLookupAttempted)
            {
                return null;
            }

            canvasLookupAttempted = true;
            canvasCache = GetComponentInParent<Canvas>();
            return canvasCache;
        }

        private Canvas? ResolveCanvasIncludingInactive()
        {
            var activeCanvas = CanvasComponent();
            if (activeCanvas != null)
            {
                return activeCanvas;
            }

            if (inactiveOrActiveCanvasCache != null)
            {
                return inactiveOrActiveCanvasCache;
            }

            if (inactiveCanvasLookupAttempted)
            {
                return null;
            }

            inactiveCanvasLookupAttempted = true;
            inactiveOrActiveCanvasCache = GetComponentInParent<Canvas>(true);
            return inactiveOrActiveCanvasCache;
        }

        private void ResetRasterizationContext()
        {
            canvasCache = null;
            canvasLookupAttempted = false;
            inactiveOrActiveCanvasCache = null;
            inactiveCanvasLookupAttempted = false;
            observedParentRectTransform = null;
            parentLayoutGroupCache = null;
            parentLayoutGroupLookupAttempted = false;
            hadParentLayoutGroup = false;
#if UNITY_2022_2_OR_NEWER
            observedParentComponentCount = -1;
#endif
            rasterContextValid = false;
        }

        private void MarkPaintChanged()
        {
            ResetRenderRetryState();
            renderTarget?.MarkPaintChanged();
            RequestPreparation();
        }

        [System.Diagnostics.Conditional("MILESTRO_FLOW_TEXTBLOCK_DEBUG")]
        private void DebugFlow(string message)
        {
#if MILESTRO_FLOW_TEXTBLOCK_DEBUG
            if (!m_flowDiagnosticsEnabled)
            {
                return;
            }

            Debug.Log($"[Milestro FlowTextBlock][Producer:{name}] {message}", this);
#endif
        }

    }
}
