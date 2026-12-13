using System;
using System.Collections;
using System.Collections.Generic;
using Milestro.Components.Internal;
using Milestro.Events;
using Milestro.Input;
using Milestro.Model;
using Milestro.Util;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditorInternal;
#endif
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Milestro.Components
{
    [AddComponentMenu("Milestro/Text Block")]
    public partial class TextBlock : RenderTextureGraphic,
        ICancelHandler,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerClickHandler,
        IPointerEnterHandler,
        IPointerExitHandler,
        IPointerMoveHandler,
        IScrollHandler,
        ITextScrollTarget
    {
        private const float DefaultScrollWheelStepPixels = 48f;
        private const float DefaultScrollTweenDurationSeconds = 0.14f;

        [SerializeField] private float m_scrollWheelStepPixels = DefaultScrollWheelStepPixels;
        [SerializeField] private bool m_smoothScroll = true;
        [SerializeField][Min(0f)] private float m_scrollTweenDurationSeconds = DefaultScrollTweenDurationSeconds;

        [SerializeField]
        private ScrollElasticSettings? m_scrollElastic = new ScrollElasticSettings();

        [SerializeField]
        private LinkClickedEvent? m_OnLinkClicked = new LinkClickedEvent();

        public ScrollElasticSettings scrollElastic
        {
            get => ScrollElasticSettings.Resolve(ref m_scrollElastic);
            set
            {
                m_scrollElastic = value;
                ScrollElasticSettings.Resolve(ref m_scrollElastic);
            }
        }

        [NonSerialized] private TextBlockRenderTextureProducer? producerCache;
        [NonSerialized] private readonly ScrollTween scrollTweenX = new ScrollTween();
        [NonSerialized] private readonly ScrollTween scrollTweenY = new ScrollTween();
        [NonSerialized] private readonly ScrollAxisLock scrollAxisLock = new ScrollAxisLock();
        [NonSerialized] private readonly ScrollElasticAxis scrollElasticX = new ScrollElasticAxis();
        [NonSerialized] private readonly ScrollElasticAxis scrollElasticY = new ScrollElasticAxis();
        [NonSerialized]
        private readonly List<MonoBehaviour> parentScrollHandlerScratch = new List<MonoBehaviour>(8);
        [NonSerialized]
        private readonly ScrollElasticReleasePolicy scrollElasticReleaseX =
            new ScrollElasticReleasePolicy();
        [NonSerialized]
        private readonly ScrollElasticReleasePolicy scrollElasticReleaseY =
            new ScrollElasticReleasePolicy();
        [NonSerialized] private long observedOutputVersion = long.MinValue;
        internal long ObservedOutputVersion => observedOutputVersion;
        [NonSerialized] private TextBlockRenderTextureProducer? observedProducer;
        [NonSerialized] private bool flowModeActive;
        [NonSerialized] private bool flowVisible;
        [NonSerialized] private float flowVisibleStartY;
        [NonSerialized] private float flowVisibleEndY;
        [NonSerialized] private float flowVisibleCapacityHeight;
        [NonSerialized]
        private readonly Dictionary<int, LinkPressState> linkPresses = new Dictionary<int, LinkPressState>();
        private readonly Dictionary<int, GameObject> parentPresses = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> parentClicks = new Dictionary<int, GameObject>();
        [NonSerialized] private ulong nextLinkPressToken;
#if MILESTRO_FLOW_TEXTBLOCK_DEBUG
        [NonSerialized] private bool flowDiagnosticsEnabled;
#endif
#if UNITY_EDITOR
        [NonSerialized] private bool m_editorApplyQueued;
#endif

        internal event Action? LayoutChanged;

        public LinkClickedEvent onLinkClicked => m_OnLinkClicked ??= new LinkClickedEvent();

        public string Text
        {
            get => ProducerComponent().content;
            set => ProducerComponent().content = value;
        }

        public override Material defaultMaterial => TextTextureMaterial.Material ?? base.defaultMaterial;

        protected override void OnEnable()
        {
            base.OnEnable();
            ElasticSettings();
            EnsureConfigured(forceText: true, forceApply: true);
            LayoutChanged?.Invoke();
        }

        protected override void OnDisable()
        {
            HideInlineImages();
            ClearLinkPresses();
            parentPresses.Clear();
            parentClicks.Clear();
            SettleElastic(producerCache, rebuild: false);
            base.OnDisable();
            CancelScrollTweens();
            scrollAxisLock.Reset();
            SetObservedProducer(null);
            Texture = null;
            SetGlyphMeshOutput(null);
            observedOutputVersion = long.MinValue;
            LayoutChanged?.Invoke();
            ResetLinkHover(notify: true);
        }

        protected override void OnDestroy()
        {
            DestroyInlineImages();
            DestroyLinkHoverFeedback();
            ClearLinkPresses();
            base.OnDestroy();
        }

        private void Update()
        {
            var profiling = TextBlockPipelineProfiler.Enabled;
            using var updateScope = profiling
                ? TextBlockPipelineProfiler.UpdateMarker.Auto()
                : default;
            var producer = ProducerComponent();
            if (!flowModeActive)
            {
                TickScrollTweens(producer);
                TickElastic(producer);
            }
            RefreshLinkHover();
        }

        protected
#if UNITY_EDITOR
            override
#endif
            void Reset()
        {
#if UNITY_EDITOR
            base.Reset();
#endif
            EnsureConfigured(forceText: true, forceApply: true);
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            m_scrollWheelStepPixels = FloatUtil.IsFinite(m_scrollWheelStepPixels)
                ? Mathf.Max(1f, m_scrollWheelStepPixels)
                : DefaultScrollWheelStepPixels;
            m_scrollTweenDurationSeconds = FloatUtil.IsFinite(m_scrollTweenDurationSeconds)
                ? Mathf.Max(0f, m_scrollTweenDurationSeconds)
                : DefaultScrollTweenDurationSeconds;
            ValidateLinkHoverSettings();
            ElasticSettings().Validate();
            if (this && gameObject != null)
            {
                EnsureConfigured(forceText: true, forceApply: true);
            }
        }
#endif

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (!isActiveAndEnabled)
            {
                return;
            }

            EnsureConfigured(forceText: false, forceApply: true);
            SettleElastic(producerCache, rebuild: false);
            CancelScrollTweens();
            scrollAxisLock.Reset();
            SetVerticesDirty();
#if UNITY_EDITOR
            QueueEditorApply();
#endif
        }

#if UNITY_EDITOR
        private void QueueEditorApply()
        {
            if (Application.isPlaying || m_editorApplyQueued)
            {
                return;
            }

            m_editorApplyQueued = true;
            EditorApplication.delayCall += ApplyProducerOutputFromEditorDelayCall;
        }

        private void ApplyProducerOutputFromEditorDelayCall()
        {
            m_editorApplyQueued = false;
            if (!this || !isActiveAndEnabled)
            {
                return;
            }

            EnsureConfigured(forceText: false, forceApply: true);
            InternalEditorUtility.RepaintAllViews();
        }
#endif

        private void EnsureConfigured(bool forceText, bool forceApply)
        {
            var producer = ProducerComponent();
            producer.screenSpaceRasterization = true;
            producer.RequestPreparation(forceText);
            ApplyProducerOutput(producer, forceApply);
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (eventData == null)
            {
                return;
            }

            if (flowModeActive)
            {
                SettleElastic(producerCache, rebuild: false);
                CancelScrollTweens();
                scrollAxisLock.Reset();
                ScrollEventUtil.PassScrollToParent(transform, eventData, eventData.scrollDelta);
                return;
            }

            if (ShouldForwardPointerScrollToParent())
            {
                SettleElastic(producerCache, rebuild: false);
                CancelScrollTweens();
                scrollAxisLock.Reset();
                ScrollEventUtil.PassScrollToParent(transform, eventData, eventData.scrollDelta);
                return;
            }

            var scrollInput = HybridInputRuntime.ResolveScrollInput(eventData);
            var producer = ProducerComponent();
            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: false);
            scrollTweenX.CancelIfExternallyMoved(producer.scrollX);
            scrollTweenY.CancelIfExternallyMoved(producer.scrollY);
            var stepPixels = FloatUtil.IsFinite(m_scrollWheelStepPixels)
                ? Mathf.Max(1f, m_scrollWheelStepPixels)
                : DefaultScrollWheelStepPixels;

            var axis = scrollAxisLock.Resolve(scrollInput.Delta,
                ScrollEventUtil.IsHorizontalScrollModifierDown(),
                out var contentOffsetDelta,
                out var lockedScrollDelta);
            if (axis == ScrollAxis.None)
            {
                ScrollEventUtil.PassScrollToParent(transform, eventData, lockedScrollDelta);
                return;
            }

            var shouldTweenPointerScroll = ShouldTweenPointerScroll(scrollInput.Delta);
            var elasticSettings = ElasticSettings();
            var allowElastic = scrollInput.Metadata.Capability != HybridScrollCapability.Unsupported &&
                               elasticSettings.Enabled &&
                               !ScrollEventUtil.HasActiveParentScrollHandler(transform, parentScrollHandlerScratch);
            if (!allowElastic)
            {
                SettleElastic(producer, rebuild: true);
            }
            SettleUnavailableElasticAxes(producer);
            var unusedScrollDelta = Vector2.zero;
            var consumed = false;
            var horizontalContentDelta =
                ResolveScrollXContentDelta(producer.isVerticalRlLayout, contentOffsetDelta.x);
            if (axis == ScrollAxis.Horizontal || axis == ScrollAxis.Free)
            {
                if (TryScrollX(producer,
                        horizontalContentDelta,
                        stepPixels,
                        shouldTweenPointerScroll,
                        allowElastic,
                        elasticSettings))
                {
                    consumed = true;
                }
                else
                {
                    unusedScrollDelta.x = lockedScrollDelta.x;
                }
            }

            if (axis == ScrollAxis.Vertical || axis == ScrollAxis.Free)
            {
                if (TryScrollY(producer,
                        contentOffsetDelta.y,
                        stepPixels,
                        shouldTweenPointerScroll,
                        allowElastic,
                        elasticSettings))
                {
                    consumed = true;
                }
                else
                {
                    unusedScrollDelta.y = lockedScrollDelta.y;
                }
            }

            if (!consumed)
            {
                ScrollEventUtil.PassScrollToParent(transform, eventData, lockedScrollDelta);
                return;
            }

            ScrollEventUtil.PassScrollToParent(transform, eventData, unusedScrollDelta);
            ObserveElasticRelease(axis, scrollInput.Metadata, elasticSettings.ReleaseDelaySeconds);
            eventData.Use();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData == null)
            {
                return;
            }

            linkPresses.Remove(eventData.pointerId);
            parentPresses.Remove(eventData.pointerId);
            parentClicks.Remove(eventData.pointerId);
            if (!AcceptsLinkPointer(eventData) || !TryResolveLinkHit(eventData, out var hit))
            {
                foreach (var component in GetComponents<MonoBehaviour>())
                {
                    if (component != null && component != this && component.isActiveAndEnabled &&
                        (component is IPointerDownHandler || component is IPointerClickHandler))
                        return;
                }
                if (transform.parent != null)
                {
                    var parent = transform.parent.gameObject;
                    var pressed = ExecuteEvents.ExecuteHierarchy(parent, eventData, ExecuteEvents.pointerDownHandler);
                    var clicked = ExecuteEvents.GetEventHandler<IPointerClickHandler>(parent);
                    if (pressed != null) parentPresses[eventData.pointerId] = pressed;
                    if (clicked != null) parentClicks[eventData.pointerId] = clicked;
                }
                return;
            }

            var token = NextLinkPressToken();
            linkPresses[eventData.pointerId] = new LinkPressState(hit, token);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData != null && parentPresses.TryGetValue(eventData.pointerId, out var parent))
            {
                parentPresses.Remove(eventData.pointerId);
                ExecuteEvents.Execute(parent, eventData, ExecuteEvents.pointerUpHandler);
            }
            if (eventData == null || !linkPresses.TryGetValue(eventData.pointerId, out var press))
            {
                return;
            }

            if (!isActiveAndEnabled)
            {
                linkPresses.Remove(eventData.pointerId);
                return;
            }

            try
            {
                StartCoroutine(ClearReleasedLinkPress(eventData.pointerId, press.Token));
            }
            catch
            {
                linkPresses.Remove(eventData.pointerId);
                throw;
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && parentClicks.TryGetValue(eventData.pointerId, out var parent))
            {
                parentClicks.Remove(eventData.pointerId);
                if (eventData.eligibleForClick && transform.parent != null &&
                    ExecuteEvents.GetEventHandler<IPointerClickHandler>(transform.parent.gameObject) == parent)
                    ExecuteEvents.Execute(parent, eventData, ExecuteEvents.pointerClickHandler);
                return;
            }
            if (eventData == null || !linkPresses.TryGetValue(eventData.pointerId, out var press))
            {
                return;
            }

            if (!TryConsumeLinkPress(eventData.pointerId, press))
            {
                return;
            }

            if (!eventData.eligibleForClick ||
                !AcceptsLinkPointer(eventData) ||
                !TryResolveLinkHit(eventData, out var releaseHit) ||
                !press.Hit.IsSameOccurrence(releaseHit))
            {
                return;
            }

            ActivateLink(releaseHit);
        }

        public void OnCancel(BaseEventData eventData)
        {
            ClearLinkPresses();
            parentPresses.Clear();
            parentClicks.Clear();
        }

        private bool TryResolveLinkHit(PointerEventData eventData, out TextBlockLinkHit hit)
        {
            hit = default;
            if (!isActiveAndEnabled ||
                !TryScreenPointToNormalizedViewport(eventData.position,
                    eventData.pressEventCamera,
                    out var normalizedViewportPoint))
            {
                return false;
            }

            var producer = ProducerComponent();
            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: false);
            return producer.TryHitLink(normalizedViewportPoint, out hit);
        }

        private bool ActivateLink(TextBlockLinkHit hit)
        {
            if (!TryGetLinkInteractionSnapshot(out var content, out _, out var generation) ||
                generation != hit.Generation)
            {
                return false;
            }

            return ActivateLink(content, hit.Occurrence);
        }

        internal bool ActivateLink(long contentVersion, int occurrence)
        {
            if (!TryGetContentSnapshot(out var content) || content.ContentVersion != contentVersion)
            {
                return false;
            }

            return ActivateLink(content, occurrence);
        }

        private bool ActivateLink(TextBlockContentSnapshot content, int occurrence)
        {
            if (!content.TryGetLink(occurrence, out var link))
            {
                return false;
            }

            onLinkClicked.Invoke(new LinkClickedEventArgs(link.Href, link.Id));
            return true;
        }

        public bool TryGetPlaceholderGeometrySnapshot(out TextBlockPlaceholderGeometrySnapshot snapshot)
        {
            snapshot = default;
            if (!isActiveAndEnabled) return false;
            var producer = ProducerComponent();
            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: false);
            if (!producer.TryGetContentSnapshot(out var content) ||
                !producer.TryGetLinkGeometrySnapshot(out var geometry, out var generation) ||
                content.ContentVersion != geometry.ContentVersion) return false;
            snapshot = new TextBlockPlaceholderGeometrySnapshot(geometry.ContentVersion, generation,
                geometry.Placeholders, geometry.PaintPosition, geometry.ClipRect, geometry.FitScale,
                geometry.VisibleOutputSize, geometry.FlowStartY);
            return true;
        }

        /// <summary>
        /// Converts a placeholder from <see cref="TryGetPlaceholderGeometrySnapshot"/> into
        /// <see cref="TextBlock"/>-local space, accounting for auto-fit scale, scroll/paint offsets,
        /// and flow-mode visible slicing.
        /// </summary>
        public bool TryGetPlaceholderLocalRect(in TextBlockPlaceholderGeometrySnapshot snapshot,
            in TextBlockPlaceholderGeometry placeholder,
            out Rect localRect,
            bool clipToViewport = false)
        {
            localRect = default;
            if (!placeholder.Visible)
            {
                return false;
            }

            var fitScale = snapshot.FitScale > 0f && float.IsFinite(snapshot.FitScale)
                ? snapshot.FitScale
                : 1f;
            var outputRect = OffsetRect(ScaleRect(placeholder.Rect, fitScale), snapshot.PaintPosition);
            if (snapshot.ClipRect.width > 0f && snapshot.ClipRect.height > 0f)
            {
                if (!TryClipRect(outputRect, snapshot.ClipRect, out var clippedRect))
                {
                    return false;
                }

                if (clipToViewport)
                {
                    outputRect = clippedRect;
                }
            }

            var visibleSize = snapshot.VisibleOutputSize;
            if (visibleSize.x <= 0 || visibleSize.y <= 0)
            {
                var fallbackRect = rectTransform.rect;
                visibleSize = new Vector2Int(
                    Mathf.Max(1, Mathf.CeilToInt(fallbackRect.width)),
                    Mathf.Max(1, Mathf.CeilToInt(fallbackRect.height)));
            }

            localRect = OutputRectToLocal(outputRect, visibleSize, snapshot.FlowStartY);
            return true;
        }

        /// <summary>
        /// Resolves the first rich-text element with the given non-empty, case-sensitive id.
        /// Empty elements produce a zero-size rect at their text position.
        /// </summary>
        public bool TryGetElementGeometryById(string id, out TextBlockElementGeometry geometry)
        {
            geometry = default;
            if (string.IsNullOrEmpty(id) ||
                !TryGetLinkInteractionSnapshot(out _, out var snapshot, out _))
            {
                return false;
            }

            foreach (var element in snapshot.Elements)
            {
                if (!string.Equals(element.Id, id, StringComparison.Ordinal) ||
                    !snapshot.TryGetElementGeometry(element.Occurrence, out var elementGeometry) ||
                    !elementGeometry.HasGeometry)
                {
                    continue;
                }

                var contentRect = ScaleRect(elementGeometry.ContentRect, snapshot.FitScale);
                var outputRect = OffsetRect(ScaleRect(elementGeometry.OutputRect, snapshot.FitScale),
                    snapshot.PaintPosition);
                geometry = new TextBlockElementGeometry(contentRect,
                    OutputRectToLocal(outputRect, snapshot.VisibleOutputSize, snapshot.FlowStartY));
                return true;
            }

            return false;
        }

        internal bool TryGetContentSnapshot(out TextBlockContentSnapshot snapshot)
        {
            snapshot = default;
            if (!isActiveAndEnabled)
            {
                return false;
            }

            var producer = ProducerComponent();
            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: false);
            return producer.TryGetContentSnapshot(out snapshot);
        }

        internal bool TryGetLinkInteractionSnapshot(out TextBlockContentSnapshot content,
            out TextBlockLinkGeometrySnapshot geometry,
            out long generation)
        {
            content = default;
            geometry = default;
            generation = 0;
            if (!isActiveAndEnabled)
            {
                return false;
            }

            var producer = ProducerComponent();
            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: false);
            return producer.TryGetContentSnapshot(out content) &&
                   producer.TryGetLinkGeometrySnapshot(out geometry, out generation) &&
                   content.ContentVersion == geometry.ContentVersion;
        }

        internal bool TryGetLinkLocalRects(long contentVersion,
            int occurrence,
            List<Rect> results)
        {
            results.Clear();
            if (!TryGetLinkInteractionSnapshot(out _, out var snapshot, out _) ||
                snapshot.ContentVersion != contentVersion)
            {
                return false;
            }

            return TryGetLinkLocalRects(snapshot, occurrence, results);
        }

        private bool TryGetLinkLocalRects(TextBlockLinkGeometrySnapshot snapshot,
            int occurrence,
            List<Rect> results)
        {
            results.Clear();
            if (!snapshot.TryGetGeometry(occurrence, out var linkGeometry))
            {
                return false;
            }

            foreach (var paragraphRect in linkGeometry.Rects)
            {
                var outputRect = OffsetRect(ScaleRect(paragraphRect, snapshot.FitScale), snapshot.PaintPosition);
                if (!TryClipRect(outputRect, snapshot.ClipRect, out var clippedRect))
                {
                    continue;
                }

                results.Add(OutputRectToLocal(clippedRect, snapshot.VisibleOutputSize, snapshot.FlowStartY));
            }

            return results.Count > 0;
        }

        internal bool TryGetLinkLocalHoverRects(TextBlockLinkGeometrySnapshot snapshot,
            int occurrence,
            List<Rect> results)
        {
            return TryGetLinkLocalHoverRects(snapshot, occurrence, results, null);
        }

        internal bool TryGetLinkLocalHoverRects(TextBlockLinkGeometrySnapshot snapshot,
            int occurrence,
            List<Rect> fillResults,
            List<Rect>? underlineResults)
        {
            fillResults.Clear();
            underlineResults?.Clear();
            if (!snapshot.TryGetGeometry(occurrence, out var linkGeometry))
            {
                return false;
            }

            if (snapshot.Paragraphs == null || snapshot.Paragraphs.Count == 0 || linkGeometry.BlockRanges.Count == 0)
            {
                if (!TryGetLinkLocalRects(snapshot, occurrence, fillResults))
                {
                    return false;
                }

                if (underlineResults != null)
                {
                    for (var index = 0; index < fillResults.Count; ++index)
                    {
                        underlineResults.Add(fillResults[index]);
                    }
                }

                return true;
            }

            var hasPlaceholders = snapshot.Placeholders != null && snapshot.Placeholders.Count > 0;
            foreach (var blockRange in linkGeometry.BlockRanges)
            {
                if ((uint)blockRange.BlockIndex >= (uint)snapshot.Paragraphs.Count)
                {
                    continue;
                }

                var paragraph = snapshot.Paragraphs[blockRange.BlockIndex];
                foreach (var rect in paragraph.GetInlineRectsForRange(blockRange.StartUtf16,
                             blockRange.EndUtf16,
                             excludePlaceholders: false))
                {
                    var positioned = new Rect(rect.position + blockRange.FrameOffset, rect.size);
                    var outputRect = OffsetRect(ScaleRect(positioned, snapshot.FitScale), snapshot.PaintPosition);
                    if (TryClipRect(outputRect, snapshot.ClipRect, out var clippedRect))
                    {
                        var localRect = OutputRectToLocal(clippedRect, snapshot.VisibleOutputSize, snapshot.FlowStartY);
                        fillResults.Add(localRect);
                        if (underlineResults != null && !hasPlaceholders)
                        {
                            underlineResults.Add(localRect);
                        }
                    }
                }

                if (underlineResults != null && hasPlaceholders)
                {
                    foreach (var rect in paragraph.GetInlineRectsForRange(blockRange.StartUtf16,
                                 blockRange.EndUtf16,
                                 excludePlaceholders: true))
                    {
                        var positioned = new Rect(rect.position + blockRange.FrameOffset, rect.size);
                        var outputRect = OffsetRect(ScaleRect(positioned, snapshot.FitScale), snapshot.PaintPosition);
                        if (TryClipRect(outputRect, snapshot.ClipRect, out var clippedRect))
                        {
                            underlineResults.Add(
                                OutputRectToLocal(clippedRect, snapshot.VisibleOutputSize, snapshot.FlowStartY));
                        }
                    }
                }
            }

            return fillResults.Count > 0;
        }

        internal bool EnsureLinkVisible(long contentVersion, int occurrence)
        {
            if (!TryGetLinkInteractionSnapshot(out _, out var snapshot, out _) ||
                snapshot.ContentVersion != contentVersion ||
                !snapshot.TryGetGeometry(occurrence, out var geometry) ||
                geometry.Rects.Count == 0)
            {
                return false;
            }

            if (flowModeActive)
            {
                return true;
            }

            var anyVisible = false;
            foreach (var paragraphRect in geometry.Rects)
            {
                if (TryClipRect(OffsetRect(ScaleRect(paragraphRect, snapshot.FitScale), snapshot.PaintPosition), snapshot.ClipRect, out _))
                {
                    anyVisible = true;
                    break;
                }
            }

            if (anyVisible)
            {
                return true;
            }

            var targetRect = OffsetRect(ScaleRect(geometry.Rects[0], snapshot.FitScale), snapshot.PaintPosition);
            var deltaX = VisibilityScrollDelta(targetRect.xMin,
                targetRect.xMax,
                snapshot.ClipRect.xMin,
                snapshot.ClipRect.xMax);
            var deltaY = VisibilityScrollDelta(targetRect.yMin,
                targetRect.yMax,
                snapshot.ClipRect.yMin,
                snapshot.ClipRect.yMax);
            var producer = ProducerComponent();
            if (producer.isVerticalRlLayout)
            {
                // vertical-rl starts at the rightmost column and advances left. Increasing
                // physical X scroll moves the paragraph right to reveal later left columns.
                deltaX = -deltaX;
            }
            if (Mathf.Approximately(deltaX, 0f) && Mathf.Approximately(deltaY, 0f))
            {
                return true;
            }

            CancelScrollTweens();
            SettleElastic(producer, rebuild: false);
            var nextScrollX = Mathf.Clamp(producer.scrollX + deltaX, 0f, producer.maxScrollX);
            var nextScrollY = Mathf.Clamp(producer.scrollY + deltaY, 0f, producer.maxScrollY);
            if (Mathf.Approximately(nextScrollX, producer.scrollX) &&
                Mathf.Approximately(nextScrollY, producer.scrollY))
            {
                return true;
            }

            producer.scrollX = nextScrollX;
            producer.scrollY = nextScrollY;
            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: true);
            return true;
        }

        private static float VisibilityScrollDelta(float minimum,
            float maximum,
            float clipMinimum,
            float clipMaximum)
        {
            if (minimum < clipMinimum)
            {
                return minimum - clipMinimum;
            }

            if (maximum > clipMaximum)
            {
                return maximum - clipMaximum;
            }

            return 0f;
        }

        private static Rect OffsetRect(Rect rect, Vector2 offset)
        {
            return new Rect(rect.x + offset.x, rect.y + offset.y, rect.width, rect.height);
        }

        private static Rect ScaleRect(Rect rect, float scale)
        {
            if (Mathf.Approximately(scale, 1f))
            {
                return rect;
            }

            return new Rect(rect.x * scale, rect.y * scale, rect.width * scale, rect.height * scale);
        }

        private static bool TryClipRect(Rect value, Rect clip, out Rect clipped)
        {
            var xMin = Mathf.Max(value.xMin, clip.xMin);
            var yMin = Mathf.Max(value.yMin, clip.yMin);
            var xMax = Mathf.Min(value.xMax, clip.xMax);
            var yMax = Mathf.Min(value.yMax, clip.yMax);
            if (xMax <= xMin || yMax <= yMin)
            {
                clipped = default;
                return false;
            }

            clipped = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            return true;
        }

        private Rect OutputRectToLocal(Rect outputRect, Vector2Int visibleOutputSize)
        {
            return OutputRectToLocal(outputRect, visibleOutputSize, float.NaN);
        }

        private Rect OutputRectToLocal(Rect outputRect, Vector2Int visibleOutputSize, float flowStartY)
        {
            var rect = GetPixelAdjustedRect();
            var top = rect.yMax;
            var bottom = rect.yMin;
            if (flowModeActive || float.IsFinite(flowStartY))
            {
                // A published geometry snapshot carries the flow range it was rendered
                // with. Re-anchoring it to the live range makes it drift by one frame
                // while scrolling, so prefer the snapshot's own start when available.
                var startY = float.IsFinite(flowStartY) ? flowStartY : flowVisibleStartY;
                var rangeHeight = Mathf.Max(0.0001f, visibleOutputSize.y);
                top = Mathf.Clamp(rect.yMax - startY, rect.yMin, rect.yMax);
                bottom = float.IsFinite(flowStartY)
                    ? Mathf.Clamp(top - rangeHeight, rect.yMin, rect.yMax)
                    : Mathf.Clamp(rect.yMax - flowVisibleEndY, rect.yMin, rect.yMax);
            }

            var width = Mathf.Max(1f, visibleOutputSize.x);
            var height = Mathf.Max(1f, visibleOutputSize.y);
            var visibleHeight = Mathf.Max(0.0001f, top - bottom);
            return Rect.MinMaxRect(
                rect.xMin + outputRect.xMin / width * rect.width,
                top - outputRect.yMax / height * visibleHeight,
                rect.xMin + outputRect.xMax / width * rect.width,
                top - outputRect.yMin / height * visibleHeight);
        }

        private bool TryScreenPointToNormalizedViewport(Vector2 screenPoint,
            Camera? eventCamera,
            out Vector2 normalizedViewportPoint)
        {
            normalizedViewportPoint = default;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,
                    screenPoint,
                    eventCamera,
                    out var localPoint))
            {
                return false;
            }

            var rect = GetPixelAdjustedRect();
            var top = rect.yMax;
            var bottom = rect.yMin;
            if (flowModeActive)
            {
                if (!flowVisible || flowVisibleEndY <= flowVisibleStartY)
                {
                    return false;
                }

                var sliceStartY = flowVisibleStartY;
                var sliceEndY = flowVisibleEndY;
                if (observedProducer != null &&
                    observedProducer.TryGetOutputFlowSlice(out var renderedStartY, out var renderedEndY))
                {
                    sliceStartY = renderedStartY;
                    sliceEndY = renderedEndY;
                }

                top = Mathf.Clamp(rect.yMax - sliceStartY, rect.yMin, rect.yMax);
                bottom = Mathf.Clamp(rect.yMax - sliceEndY, rect.yMin, rect.yMax);
            }

            if (rect.width <= 0f || top <= bottom ||
                localPoint.x < rect.xMin || localPoint.x > rect.xMax ||
                localPoint.y < bottom || localPoint.y > top)
            {
                return false;
            }

            normalizedViewportPoint = new Vector2((localPoint.x - rect.xMin) / rect.width,
                (top - localPoint.y) / (top - bottom));
            return true;
        }

        private static bool AcceptsLinkPointer(PointerEventData eventData)
        {
            return eventData.button == PointerEventData.InputButton.Left;
        }

        private IEnumerator ClearReleasedLinkPress(int pointerId, ulong token)
        {
            yield return null;
            if (linkPresses.TryGetValue(pointerId, out var press) && press.Token == token)
            {
                linkPresses.Remove(pointerId);
            }
        }

        private bool TryConsumeLinkPress(int pointerId, LinkPressState observedPress)
        {
            if (!linkPresses.TryGetValue(pointerId, out var currentPress) ||
                !currentPress.HasSameIdentity(observedPress))
            {
                return false;
            }

            return linkPresses.Remove(pointerId);
        }

        private ulong NextLinkPressToken()
        {
            unchecked
            {
                ++nextLinkPressToken;
                if (nextLinkPressToken == 0)
                {
                    ++nextLinkPressToken;
                }

                return nextLinkPressToken;
            }
        }

        private void ClearLinkPresses()
        {
            linkPresses.Clear();
        }

        private readonly struct LinkPressState
        {
            internal LinkPressState(TextBlockLinkHit hit, ulong token)
            {
                Hit = hit;
                Token = token;
            }

            internal TextBlockLinkHit Hit { get; }
            internal ulong Token { get; }

            internal bool HasSameIdentity(LinkPressState other)
            {
                return Token == other.Token && Hit.IsSameOccurrence(other.Hit);
            }
        }

        public Vector2 GetScrollPercent()
        {
            if (flowModeActive)
            {
                return Vector2.zero;
            }

            var producer = ProducerComponent();
            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: false);
            return new Vector2(ResolveScrollPercentX(producer), ResolveScrollPercentY(producer));
        }

        public float GetScrollPercentX()
        {
            if (flowModeActive)
            {
                return 0f;
            }

            var producer = ProducerComponent();
            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: false);
            return ResolveScrollPercentX(producer);
        }

        public float GetScrollPercentY()
        {
            if (flowModeActive)
            {
                return 0f;
            }

            var producer = ProducerComponent();
            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: false);
            return ResolveScrollPercentY(producer);
        }

        public void ScrollToPercent(Vector2 percent, bool animated = false)
        {
            if (flowModeActive)
            {
                return;
            }

            var producer = ProducerComponent();
            SettleElastic(producer, rebuild: false);
            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: false);

            var shouldAnimate = animated && ShouldTweenScroll();
            var changed = SetScrollPercentX(producer, percent.x, shouldAnimate);
            changed |= SetScrollPercentY(producer, percent.y, shouldAnimate);
            if (changed)
            {
                producer.RebuildOutput(forceText: false);
                ApplyProducerOutput(producer, force: true);
            }
        }

        public void ScrollToPercentX(float percent, bool animated = false)
        {
            if (flowModeActive)
            {
                return;
            }

            var producer = ProducerComponent();
            SettleElastic(producer, rebuild: false);
            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: false);
            if (!SetScrollPercentX(producer, percent, animated && ShouldTweenScroll()))
            {
                return;
            }

            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: true);
        }

        public void ScrollToPercentY(float percent, bool animated = false)
        {
            if (flowModeActive)
            {
                return;
            }

            var producer = ProducerComponent();
            SettleElastic(producer, rebuild: false);
            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: false);
            if (!SetScrollPercentY(producer, percent, animated && ShouldTweenScroll()))
            {
                return;
            }

            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: true);
        }

        public bool TryGetScrollState(out TextScrollState state)
        {
            if (!isActiveAndEnabled || flowModeActive)
            {
                state = default;
                return false;
            }

            var producer = ProducerComponent();
            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: false);
            state = new TextScrollState(producer.scrollX,
                producer.scrollY,
                producer.viewportWidth,
                producer.viewportHeight,
                producer.contentWidth,
                producer.contentHeight,
                producer.isVerticalLayout);
            return true;
        }

        internal void EnsureLayoutProducerObserved()
        {
            ProducerComponent();
        }

#if MILESTRO_FLOW_TEXTBLOCK_DEBUG
        internal void SetFlowDiagnosticsEnabled(bool enabled)
        {
            flowDiagnosticsEnabled = enabled;
            if (producerCache != null)
            {
                producerCache.flowDiagnosticsEnabled = enabled;
            }
        }
#endif

        internal void SetFlowModeActive(bool active)
        {
            if (flowModeActive == active)
            {
                return;
            }

            flowModeActive = active;
            SettleElastic(producerCache, rebuild: false);
            flowVisible = false;
            flowVisibleStartY = 0f;
            flowVisibleEndY = 0f;
            flowVisibleCapacityHeight = 0f;
            CancelScrollTweens();
            scrollAxisLock.Reset();

            var producer = ProducerComponent();
            producer.flowMode = active;
#if MILESTRO_FLOW_TEXTBLOCK_DEBUG
            producer.flowDiagnosticsEnabled = flowDiagnosticsEnabled;
#endif
            if (!active)
            {
                producer.ClearVisibleRange();
            }

            producer.RequestPreparation();
            SetVerticesDirty();
            SetMaterialDirty();
            RefreshInlineImagePresentation(producer);
        }

        internal void SetFlowVisibleRange(bool visible, float localStartY, float localEndY)
        {
            SetFlowVisibleRange(visible, localStartY, localEndY, localEndY - localStartY);
        }

        internal void SetFlowVisibleRange(bool visible,
            float localStartY,
            float localEndY,
            float visibleCapacityHeight)
        {
            if (!flowModeActive)
            {
                return;
            }

            var nextStartY = 0f;
            var nextEndY = 0f;
            var nextVisible = visible &&
                              TextBlockFlowVisibleRange.TryNormalize(localStartY,
                                  localEndY,
                                  out nextStartY,
                                  out nextEndY);
            if (!nextVisible)
            {
                nextStartY = 0f;
                nextEndY = 0f;
                visibleCapacityHeight = 0f;
            }

            var geometryChanged = flowVisible != nextVisible ||
                                  !Mathf.Approximately(flowVisibleStartY, nextStartY) ||
                                  !Mathf.Approximately(flowVisibleEndY, nextEndY);
            flowVisible = nextVisible;
            flowVisibleStartY = nextStartY;
            flowVisibleEndY = nextEndY;
            flowVisibleCapacityHeight = visibleCapacityHeight;

            var producer = ProducerComponent();
#if MILESTRO_FLOW_TEXTBLOCK_DEBUG
            producer.flowDiagnosticsEnabled = flowDiagnosticsEnabled;
#endif
            var producerChanged = false;
            if (nextVisible)
            {
                producerChanged = producer.SetVisibleRange(nextStartY, nextEndY, visibleCapacityHeight);
            }
            else
            {
                producerChanged = producer.ClearVisibleRange();
            }

            DebugFlow("set visible range " +
                      $"inputVisible={visible} input=[{localStartY:F3},{localEndY:F3}] " +
                      $"nextVisible={nextVisible} next=[{nextStartY:F3},{nextEndY:F3}] capacity={flowVisibleCapacityHeight:F3} " +
                      $"geometryChanged={geometryChanged} producerChanged={producerChanged} " +
                      $"producerHasOutput={producer.HasOutput} producerOutput={producer.OutputWidth}x{producer.OutputHeight}");

            if (!geometryChanged && !producerChanged)
            {
                return;
            }

            if (geometryChanged)
            {
                SetVerticesDirty();
                SetMaterialDirty();
                RefreshInlineImagePresentation(producer);
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            if (!flowModeActive)
            {
                base.OnPopulateMesh(vh);
                return;
            }

            PopulateFlowMesh(vh);
        }

        public override bool Raycast(Vector2 sp, Camera eventCamera)
        {
            if (flowModeActive && !FlowVisibleRangeContainsScreenPoint(sp, eventCamera))
            {
                return false;
            }

            return base.Raycast(sp, eventCamera);
        }

        private bool TryScrollX(TextBlockRenderTextureProducer producer,
            float contentOffsetDelta,
            float stepPixels,
            bool tweenScroll,
            bool allowElastic,
            ScrollElasticSettings elasticSettings)
        {
            if (TextBlockHorizontalScrollState.OffsetsEqual(contentOffsetDelta, 0f))
            {
                return false;
            }

            var deltaPixels = contentOffsetDelta * stepPixels;
            var currentScrollX = producer.scrollX;
            var effectiveScrollX = tweenScroll && scrollTweenX.IsActive()
                ? currentScrollX + scrollTweenX.PendingDeltaFrom(currentScrollX)
                : currentScrollX;
            if (allowElastic && (scrollElasticX.IsActive ||
                                 effectiveScrollX + deltaPixels < 0f ||
                                 effectiveScrollX + deltaPixels > producer.maxScrollX))
            {
                if (!scrollElasticX.Apply(effectiveScrollX,
                        producer.maxScrollX,
                        deltaPixels,
                        elasticSettings,
                        out var nextEffectiveScrollX))
                {
                    return false;
                }

                ApplyElasticLogicalOffset(scrollTweenX,
                    producer,
                    currentScrollX,
                    effectiveScrollX,
                    nextEffectiveScrollX,
                    producer.maxScrollX,
                    tweenScroll,
                    horizontal: true);
                ApplyElasticOffset(producer);
                producer.RebuildOutput(forceText: false);
                ApplyProducerOutput(producer, force: true);
                return true;
            }

            if (tweenScroll)
            {
                return scrollTweenX.ScrollBy(producer.scrollX, deltaPixels, producer.maxScrollX) ||
                       scrollTweenX.IsActive();
            }

            scrollTweenX.Cancel();
            var nextScrollX = Mathf.Clamp(producer.scrollX + deltaPixels, 0f, producer.maxScrollX);
            if (TextBlockHorizontalScrollState.OffsetsEqual(producer.scrollX, nextScrollX))
            {
                return false;
            }

            producer.scrollX = nextScrollX;
            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: true);
            return true;
        }

        private bool TryScrollY(TextBlockRenderTextureProducer producer,
            float contentOffsetDelta,
            float stepPixels,
            bool tweenScroll,
            bool allowElastic,
            ScrollElasticSettings elasticSettings)
        {
            if (Mathf.Approximately(contentOffsetDelta, 0f))
            {
                return false;
            }

            var deltaPixels = contentOffsetDelta * stepPixels;
            var currentScrollY = producer.scrollY;
            var effectiveScrollY = tweenScroll && scrollTweenY.IsActive()
                ? currentScrollY + scrollTweenY.PendingDeltaFrom(currentScrollY)
                : currentScrollY;
            if (allowElastic && (scrollElasticY.IsActive ||
                                 effectiveScrollY + deltaPixels < 0f ||
                                 effectiveScrollY + deltaPixels > producer.maxScrollY))
            {
                if (!scrollElasticY.Apply(effectiveScrollY,
                        producer.maxScrollY,
                        deltaPixels,
                        elasticSettings,
                        out var nextEffectiveScrollY))
                {
                    return false;
                }

                ApplyElasticLogicalOffset(scrollTweenY,
                    producer,
                    currentScrollY,
                    effectiveScrollY,
                    nextEffectiveScrollY,
                    producer.maxScrollY,
                    tweenScroll,
                    horizontal: false);
                ApplyElasticOffset(producer);
                producer.RebuildOutput(forceText: false);
                ApplyProducerOutput(producer, force: true);
                return true;
            }

            if (tweenScroll)
            {
                return scrollTweenY.ScrollBy(producer.scrollY, deltaPixels, producer.maxScrollY) ||
                       scrollTweenY.IsActive();
            }

            scrollTweenY.Cancel();
            var nextScrollY = Mathf.Clamp(producer.scrollY + deltaPixels, 0f, producer.maxScrollY);
            if (Mathf.Approximately(producer.scrollY, nextScrollY))
            {
                return false;
            }

            producer.scrollY = nextScrollY;
            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: true);
            return true;
        }

        private static float ResolveScrollPercentX(TextBlockRenderTextureProducer producer)
        {
            return FloatUtil.ScrollOffsetToPercent(producer.scrollX, producer.maxScrollX);
        }

        internal static float ResolveScrollXContentDelta(bool vertical, float physicalDelta)
        {
            return vertical ? -physicalDelta : physicalDelta;
        }

        private static float ResolveScrollPercentY(TextBlockRenderTextureProducer producer)
        {
            return FloatUtil.ScrollOffsetToPercent(producer.scrollY, producer.maxScrollY);
        }

        private bool SetScrollPercentX(TextBlockRenderTextureProducer producer, float percent, bool animated)
        {
            var nextScrollX = FloatUtil.PercentToScrollOffset(percent, producer.maxScrollX);
            if (!scrollTweenX.ScrollTo(producer.scrollX,
                    nextScrollX,
                    producer.maxScrollX,
                    out nextScrollX,
                    animated))
            {
                return false;
            }

            producer.scrollX = nextScrollX;
            return true;
        }

        private bool SetScrollPercentY(TextBlockRenderTextureProducer producer, float percent, bool animated)
        {
            var nextScrollY = FloatUtil.PercentToScrollOffset(percent, producer.maxScrollY);
            if (!scrollTweenY.ScrollTo(producer.scrollY,
                    nextScrollY,
                    producer.maxScrollY,
                    out nextScrollY,
                    animated))
            {
                return false;
            }

            producer.scrollY = nextScrollY;
            return true;
        }

        private void TickScrollTweens(TextBlockRenderTextureProducer producer)
        {
            var changed = false;
            if (TickScrollTween(scrollTweenX,
                    producer.scrollX,
                    producer.maxScrollX,
                    out var nextScrollX))
            {
                producer.scrollX = nextScrollX;
                changed = true;
            }

            if (TickScrollTween(scrollTweenY,
                    producer.scrollY,
                    producer.maxScrollY,
                    out var nextScrollY))
            {
                producer.scrollY = nextScrollY;
                changed = true;
            }

            if (changed)
            {
                producer.RequestPreparation();
            }
        }

        private bool TickScrollTween(ScrollTween tween, float currentValue, float maxValue, out float nextValue)
        {
            return tween.Tick(currentValue,
                    maxValue,
                    Time.deltaTime,
                    out nextValue);
        }

        private bool ShouldTweenScroll()
        {
            return Application.isPlaying && m_smoothScroll && ScrollTweenDurationSeconds() > 0f;
        }

        private bool ShouldTweenPointerScroll(Vector2 scrollDelta)
        {
            return ShouldTweenScroll() &&
                   !ScrollEventUtil.ShouldBypassTweenForPointerScroll(scrollDelta);
        }

        private void CancelScrollTweens()
        {
            scrollTweenX.Cancel();
            scrollTweenY.Cancel();
        }

        private static void ApplyElasticLogicalOffset(ScrollTween tween,
            TextBlockRenderTextureProducer producer,
            float currentOffset,
            float effectiveOffset,
            float nextEffectiveOffset,
            float maxOffset,
            bool tweenScroll,
            bool horizontal)
        {
            if (tweenScroll)
            {
                tween.ScrollBy(currentOffset, nextEffectiveOffset - effectiveOffset, maxOffset);
                return;
            }

            tween.Cancel();
            if (horizontal)
            {
                producer.scrollX = nextEffectiveOffset;
            }
            else
            {
                producer.scrollY = nextEffectiveOffset;
            }
        }

        private void ObserveElasticRelease(ScrollAxis axis,
            HybridScrollMetadata metadata,
            float releaseDelaySeconds)
        {
            if (axis == ScrollAxis.Horizontal || axis == ScrollAxis.Free)
            {
                ObserveElasticRelease(scrollElasticX,
                    scrollElasticReleaseX,
                    metadata,
                    releaseDelaySeconds,
                    Time.unscaledTimeAsDouble);
            }
            if (axis == ScrollAxis.Vertical || axis == ScrollAxis.Free)
            {
                ObserveElasticRelease(scrollElasticY,
                    scrollElasticReleaseY,
                    metadata,
                    releaseDelaySeconds,
                    Time.unscaledTimeAsDouble);
            }
        }

        private static void ObserveElasticRelease(ScrollElasticAxis elasticAxis,
            ScrollElasticReleasePolicy releasePolicy,
            HybridScrollMetadata metadata,
            float releaseDelaySeconds,
            double eventTime)
        {
            if (elasticAxis.IsActive)
            {
                releasePolicy.Observe(metadata, eventTime, releaseDelaySeconds);
            }
            else
            {
                releasePolicy.Cancel();
            }
        }

        private void TickElastic(TextBlockRenderTextureProducer producer)
        {
            if (!HasElasticState())
            {
                return;
            }

            var settings = ElasticSettings();
            if (HybridInputRuntime.Diagnostics.ScrollCapability == HybridScrollCapability.Unsupported ||
                !settings.Enabled ||
                ScrollEventUtil.HasActiveParentScrollHandler(transform, parentScrollHandlerScratch))
            {
                SettleElastic(producer, rebuild: true);
                return;
            }

            SettleUnavailableElasticAxes(producer);

            if (scrollElasticReleaseX.TryBeginReturn(Time.unscaledTimeAsDouble))
            {
                scrollElasticX.BeginReturn(settings);
            }
            if (scrollElasticReleaseY.TryBeginReturn(Time.unscaledTimeAsDouble))
            {
                scrollElasticY.BeginReturn(settings);
            }

            var changed = scrollElasticX.TickReturn(Time.unscaledDeltaTime, settings);
            changed |= scrollElasticY.TickReturn(Time.unscaledDeltaTime, settings);
            var nextVisualOffset = new Vector2(scrollElasticX.Offset, scrollElasticY.Offset);
            if (!changed && producer.visualScrollOffset == nextVisualOffset)
            {
                return;
            }

            producer.visualScrollOffset = nextVisualOffset;
            producer.RequestPreparation();
        }

        private ScrollElasticSettings ElasticSettings()
        {
            return scrollElastic;
        }

        private void SettleElastic(TextBlockRenderTextureProducer? producer, bool rebuild)
        {
            scrollElasticReleaseX.Cancel();
            scrollElasticReleaseY.Cancel();
            var changed = scrollElasticX.Settle();
            changed |= scrollElasticY.Settle();
            if (producer == null || (!changed && producer.visualScrollOffset == Vector2.zero))
            {
                return;
            }

            producer.visualScrollOffset = Vector2.zero;
            if (rebuild && producer.isActiveAndEnabled)
            {
                producer.RebuildOutput(forceText: false);
                ApplyProducerOutput(producer, force: true);
            }
        }

        private void ApplyElasticOffset(TextBlockRenderTextureProducer producer)
        {
            producer.visualScrollOffset = new Vector2(scrollElasticX.Offset, scrollElasticY.Offset);
        }

        private bool HasElasticState()
        {
            return scrollElasticX.IsActive ||
                   scrollElasticY.IsActive ||
                   scrollElasticReleaseX.IsPending ||
                   scrollElasticReleaseY.IsPending;
        }

        private void SettleUnavailableElasticAxes(TextBlockRenderTextureProducer producer)
        {
            if (!SettleElasticAxesForRange(producer.maxScrollX, producer.maxScrollY))
            {
                return;
            }

            ApplyElasticOffset(producer);
            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: true);
        }

        internal bool SettleElasticAxesForRange(float maxScrollX, float maxScrollY)
        {
            var changed = scrollElasticX.SettleIfUnavailable(maxScrollX, scrollElasticReleaseX);
            changed |= scrollElasticY.SettleIfUnavailable(maxScrollY, scrollElasticReleaseY);
            return changed;
        }

        internal TextBlockRenderTextureProducer ProducerComponent()
        {
            if (producerCache == null)
            {
                producerCache = GetComponent<TextBlockRenderTextureProducer>();
                if (producerCache == null)
                {
                    producerCache = gameObject.AddComponent<TextBlockRenderTextureProducer>();
                    MarkWrapperDirty();
                }
            }

            producerCache.SetCanvasPresenter(this);
            ShowConfigurationComponent(producerCache);
            SetObservedProducer(producerCache);
            return producerCache;
        }

        protected override void RequestGlyphMeshPreparation()
        {
            ProducerComponent().RequestPreparation();
        }

        private bool ShouldForwardPointerScrollToParent()
        {
            var layoutElement = GetComponent<TextBlockLayoutElement>();
            return layoutElement != null && layoutElement.ShouldForwardPointerScrollToParent();
        }

        private void SetObservedProducer(TextBlockRenderTextureProducer? producer)
        {
            if (observedProducer == producer)
            {
                return;
            }

            if (observedProducer != null)
            {
                observedProducer.OutputChanged -= OnProducerOutputChanged;
                observedProducer.LayoutChanged -= OnProducerLayoutChanged;
                observedProducer.PageChanged -= OnProducerPageChanged;
            }

            observedProducer = producer;
            if (observedProducer != null)
            {
                observedProducer.OutputChanged += OnProducerOutputChanged;
                observedProducer.LayoutChanged += OnProducerLayoutChanged;
                observedProducer.PageChanged += OnProducerPageChanged;
            }
        }

        private void OnProducerPageChanged(int page, int count)
        {
            onPageChanged.Invoke(new PageChangedEventArgs(page, count));
        }

        private void OnProducerOutputChanged()
        {
            if (observedProducer != null)
            {
                ApplyProducerOutput(observedProducer, force: false);
                if (!observedProducer.HasOutput)
                {
                    InvalidateLinkInteractionOnLayoutFailure();
                }
            }
#if UNITY_EDITOR
            if (!Application.isPlaying && this && isActiveAndEnabled)
            {
                QueueEditorApply();
            }
#endif
        }

        private void OnProducerLayoutChanged()
        {
            ClearLinkPresses();
            ClearHoveredLink(notify: true);
        }

        private void ApplyProducerOutput(TextBlockRenderTextureProducer producer, bool force)
        {
            SetGlyphMeshOutput(producer.HasOutput ? producer.GlyphMeshOutput : null);
            var profiling = TextBlockPipelineProfiler.Enabled;
            using var applyScope = profiling
                ? TextBlockPipelineProfiler.ApplyOutputMarker.Auto()
                : default;
            if (!producer.HasOutput)
            {
                if (force || Texture != null)
                {
                    Texture = null;
                    UvRect = new Rect(0f, 0f, 1f, 1f);
                }

                observedOutputVersion = long.MinValue;
                RefreshInlineImagePresentation(producer);
                return;
            }

            var outputVersion = producer.OutputVersion;
            var outputTexture = producer.OutputTexture;
            var outputUvRect = producer.OutputUvRect;
            if (!force && observedOutputVersion == outputVersion && Texture == outputTexture && UvRect == outputUvRect)
            {
                RefreshInlineImagePresentation(producer);
                return;
            }

            var textureAlreadyApplied = Texture == outputTexture;
            var uvAlreadyApplied = UvRect == outputUvRect;
            Texture = outputTexture;
            UvRect = outputUvRect;
            observedOutputVersion = outputVersion;
            if (textureAlreadyApplied && uvAlreadyApplied)
            {
                SetVerticesDirty();
                SetMaterialDirty();
            }

            RefreshInlineImagePresentation(producer);
        }

        private static void ShowConfigurationComponent(Component configurationComponent)
        {
            var nextHideFlags = configurationComponent.hideFlags & ~HideFlags.HideInInspector;
            if (configurationComponent.hideFlags == nextHideFlags)
            {
                return;
            }

            configurationComponent.hideFlags = nextHideFlags;
            MarkProducerDirty(configurationComponent);
        }

        private void MarkWrapperDirty()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                EditorUtility.SetDirty(this);
            }
#endif
        }

        private static void MarkProducerDirty(UnityEngine.Object target)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                EditorUtility.SetDirty(target);
            }
#endif
        }

        private float ScrollTweenDurationSeconds()
        {
            return FloatUtil.IsFinite(m_scrollTweenDurationSeconds)
                ? Mathf.Max(0f, m_scrollTweenDurationSeconds)
                : DefaultScrollTweenDurationSeconds;
        }

        private void PopulateFlowMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!flowVisible || flowVisibleEndY <= flowVisibleStartY || Texture == null)
            {
                DebugFlow("mesh skip before texture " +
                          $"flowVisible={flowVisible} range=[{flowVisibleStartY:F3},{flowVisibleEndY:F3}] " +
                          $"texture={(Texture != null ? "set" : "null")}");
                return;
            }

            var targetTexture = mainTexture;
            if (targetTexture == null)
            {
                DebugFlow("mesh skip null main texture");
                return;
            }

            var sliceStartY = flowVisibleStartY;
            var sliceEndY = flowVisibleEndY;
            if (observedProducer != null &&
                observedProducer.TryGetOutputFlowSlice(out var renderedStartY, out var renderedEndY))
            {
                sliceStartY = renderedStartY;
                sliceEndY = renderedEndY;
            }

            var rect = GetPixelAdjustedRect();
            var top = Mathf.Clamp(rect.yMax - sliceStartY, rect.yMin, rect.yMax);
            var bottom = Mathf.Clamp(rect.yMax - sliceEndY, rect.yMin, rect.yMax);
            if (bottom >= top)
            {
                DebugFlow("mesh skip empty bounds " +
                          $"range=[{sliceStartY:F3},{sliceEndY:F3}] " +
                          $"rect=({rect.xMin:F3},{rect.yMin:F3},{rect.width:F3},{rect.height:F3}) " +
                          $"top={top:F3} bottom={bottom:F3}");
                return;
            }

            var bounds = new Vector4(rect.xMin, bottom, rect.xMax, top);
            var uvRect = UvRect;
            DebugFlow("mesh submit " +
                      $"range=[{sliceStartY:F3},{sliceEndY:F3}] " +
                      $"bounds=({bounds.x:F3},{bounds.y:F3},{bounds.z:F3},{bounds.w:F3}) " +
                      $"texture={targetTexture.width}x{targetTexture.height} uv={uvRect}");

            PopulateDisplayMesh(vh, Rect.MinMaxRect(bounds.x, bounds.y, bounds.z, bounds.w), rect);
        }

        private bool FlowVisibleRangeContainsScreenPoint(Vector2 screenPoint, Camera? eventCamera)
        {
            if (!flowVisible || flowVisibleEndY <= flowVisibleStartY)
            {
                return false;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform,
                    screenPoint,
                    eventCamera,
                    out var localPoint))
            {
                return false;
            }

            var rect = rectTransform.rect;
            var top = Mathf.Clamp(rect.yMax - flowVisibleStartY, rect.yMin, rect.yMax);
            var bottom = Mathf.Clamp(rect.yMax - flowVisibleEndY, rect.yMin, rect.yMax);
            return localPoint.x >= rect.xMin &&
                   localPoint.x <= rect.xMax &&
                   localPoint.y >= bottom &&
                   localPoint.y <= top;
        }

        [System.Diagnostics.Conditional("MILESTRO_FLOW_TEXTBLOCK_DEBUG")]
        private void DebugFlow(string message)
        {
#if MILESTRO_FLOW_TEXTBLOCK_DEBUG
            if (!flowDiagnosticsEnabled)
            {
                return;
            }

            Debug.Log($"[Milestro FlowTextBlock][TextBlock:{name}] {message}", this);
#endif
        }

    }
}
