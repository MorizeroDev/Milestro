using System;
using Milestro.Components.Internal;
using Milestro.Util;
using Milestro.Model;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Milestro.Components
{
    // ScrollRect moves content in LateUpdate at the default execution order.
    // Resolve the visible range after that so text and images use the same frame.
    [DefaultExecutionOrder(1000)]
    [DisallowMultipleComponent]
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform), typeof(TextBlock))]
    [AddComponentMenu("Milestro/Text Block Layout Element")]
    public class TextBlockLayoutElement : UIBehaviour, ILayoutElement
    {
        [Tooltip("Preferred box width: Fixed uses the assigned width; MaxContent requests the full unwrapped width; " +
                 "FitContent fits the parent width down to the smallest allowed line. Paragraph Wrap Mode controls line breaks. " +
                 "With NoWrap, FitContent and MaxContent request the same natural width.")]
        [SerializeField] private TextWidthMode m_widthMode;
        [Tooltip("Fixed uses the assigned height. Auto requests the complete content height after wrapping at the actual assigned width.")]
        [SerializeField] private TextHeightMode m_heightMode = TextHeightMode.Auto;
        [SerializeField] private bool m_forwardPointerScrollToParent = true;
        [SerializeField] private int m_layoutPriority = 1;
        [SerializeField] private RectTransform? m_viewport;
#if MILESTRO_FLOW_TEXTBLOCK_DEBUG
        [SerializeField] private bool m_debugFlowVisibleRange;
#endif

        [NonSerialized] private TextBlock? textBlockCache;
        [NonSerialized] private TextBlockRenderTextureProducer? producerCache;
        [NonSerialized] private TextBlockRenderTextureProducer? observedProducer;
        [NonSerialized] private bool subscribed;
        [NonSerialized] private bool hasHorizontalMeasurement;
        [NonSerialized] private bool hasVerticalMeasurement;
        [NonSerialized] private TextSizingResult horizontalMeasurement;
        [NonSerialized] private TextSizingResult verticalMeasurement;
        [NonSerialized] private ScrollRect? scrollRectCache;
        [NonSerialized] private readonly Vector3[] worldCorners = new Vector3[4];

        public TextWidthMode widthMode
        {
            get => m_widthMode;
            set
            {
                var nextValue = Enum.IsDefined(typeof(TextWidthMode), value)
                    ? value
                    : TextWidthMode.Fixed;
                if (m_widthMode == nextValue)
                {
                    return;
                }

                m_widthMode = nextValue;
                InvalidateProducerSizing();
                SetLayoutDirty();
            }
        }

        public TextHeightMode heightMode
        {
            get => m_heightMode;
            set
            {
                var nextValue = Enum.IsDefined(typeof(TextHeightMode), value)
                    ? value
                    : TextHeightMode.Fixed;
                if (m_heightMode == nextValue)
                {
                    return;
                }

                m_heightMode = nextValue;
                InvalidateProducerSizing();
                SetLayoutDirty();
            }
        }

        public bool forwardPointerScrollToParent
        {
            get => m_forwardPointerScrollToParent;
            set => m_forwardPointerScrollToParent = value;
        }

        public int layoutPriority
        {
            get => m_layoutPriority;
            set
            {
                if (m_layoutPriority == value)
                {
                    return;
                }

                m_layoutPriority = value;
                SetLayoutDirty();
            }
        }

#if MILESTRO_FLOW_TEXTBLOCK_DEBUG
        public bool debugFlowVisibleRange
        {
            get => m_debugFlowVisibleRange;
            set
            {
                if (m_debugFlowVisibleRange == value)
                {
                    return;
                }

                m_debugFlowVisibleRange = value;
                TextBlockComponent()?.SetFlowDiagnosticsEnabled(value);
            }
        }
#endif

        public float minWidth => m_widthMode != TextWidthMode.Fixed &&
                                 TryGetHorizontalMeasurement(out var measurement)
            ? measurement.MinWidth
            : -1f;
        public float maxWidth => -1f;
        public float preferredWidth => m_widthMode != TextWidthMode.Fixed &&
                                       TryGetHorizontalMeasurement(out var measurement) &&
                                       measurement.PreferredWidth >= 0f
            ? measurement.PreferredWidth
            : -1f;
        public float flexibleWidth => -1f;
        public float minHeight => -1f;
        public float maxHeight => -1f;
        public float preferredHeight => m_heightMode == TextHeightMode.Auto &&
                                        TryGetVerticalMeasurement(out var measurement)
            ? measurement.PreferredHeight
            : -1f;
        public float flexibleHeight => -1f;

        protected override void OnEnable()
        {
            base.OnEnable();
            NormalizeModes();
            var textBlock = TextBlockComponent();
            textBlock?.EnsureLayoutProducerObserved();
            Subscribe();
#if MILESTRO_FLOW_TEXTBLOCK_DEBUG
            textBlock?.SetFlowDiagnosticsEnabled(m_debugFlowVisibleRange);
#endif
            UpdateFlowMode();
            UpdateVisibleRange();
            SetLayoutDirty();
        }

        protected override void OnDisable()
        {
            TextBlockComponent()?.SetFlowModeActive(false);
            Unsubscribe();
            SetLayoutDirty(requireActive: false);
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            producerCache?.ClearLayoutElement(this);
            base.OnDestroy();
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            NormalizeModes();
            SetLayoutDirty();
        }
#endif

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            // Rect changes are usually the result of the current layout pass.
            // The producer will mark layout dirty after updated metrics change
            // an exposed preferred size.
            hasHorizontalMeasurement = false;
            hasVerticalMeasurement = false;
            UpdateVisibleRange();
        }

        protected override void OnTransformParentChanged()
        {
            base.OnTransformParentChanged();
            scrollRectCache = null;
            UpdateVisibleRange();
            SetLayoutDirty();
        }

        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            scrollRectCache = null;
            UpdateVisibleRange();
            SetLayoutDirty();
        }

        private void LateUpdate()
        {
            if (IsVerticalRequested())
            {
                return;
            }
            UpdateVisibleRange();
        }

        public void CalculateLayoutInputHorizontal()
        {
            RefreshHorizontalMeasurement();
        }

        public void CalculateLayoutInputVertical()
        {
            RefreshVerticalMeasurement();
        }

        internal bool ShouldForwardPointerScrollToParent()
        {
            return isActiveAndEnabled && m_forwardPointerScrollToParent;
        }

        private bool TryGetHorizontalMeasurement(out TextSizingResult measurement)
        {
            if (!hasHorizontalMeasurement)
            {
                RefreshHorizontalMeasurement();
            }

            measurement = horizontalMeasurement;
            return hasHorizontalMeasurement;
        }

        private bool TryGetVerticalMeasurement(out TextSizingResult measurement)
        {
            if (!hasVerticalMeasurement)
            {
                RefreshVerticalMeasurement();
            }

            measurement = verticalMeasurement;
            return hasVerticalMeasurement;
        }

        private void RefreshHorizontalMeasurement()
        {
            Subscribe();
            var textBlock = TextBlockComponent();
            hasHorizontalMeasurement = textBlock != null &&
                                       TryResolveMeasurement(textBlock,
                                           assignedWidth: false,
                                           out horizontalMeasurement);
            if (!hasHorizontalMeasurement)
            {
                horizontalMeasurement = default;
            }
        }

        private void RefreshVerticalMeasurement()
        {
            Subscribe();
            var textBlock = TextBlockComponent();
            hasVerticalMeasurement = textBlock != null &&
                                     TryResolveMeasurement(textBlock,
                                         assignedWidth: true,
                                         out verticalMeasurement);
            if (!hasVerticalMeasurement)
            {
                verticalMeasurement = default;
            }
        }

        private bool TryResolveMeasurement(TextBlock textBlock,
            bool assignedWidth,
            out TextSizingResult measurement)
        {
            textBlock.EnsureLayoutProducerObserved();
            var producer = ProducerComponent();
            if (producer == null)
            {
                measurement = default;
                return false;
            }
            measurement = assignedWidth ? producer.ResolveSizingAtLayoutWidth() : producer.ResolveSizing();
            return true;
        }

        private TextBlock? TextBlockComponent()
        {
            if (textBlockCache == null)
            {
                textBlockCache = GetComponent<TextBlock>();
            }

            return textBlockCache;
        }

        private TextBlockRenderTextureProducer? ProducerComponent()
        {
            if (producerCache == null)
            {
                producerCache = GetComponent<TextBlockRenderTextureProducer>();
            }

            return producerCache;
        }

        private void Subscribe()
        {
            var textBlock = TextBlockComponent();
            textBlock?.EnsureLayoutProducerObserved();
            var producer = ProducerComponent();
            producer?.SetLayoutElement(this);
            if (!subscribed)
            {
                if (textBlock != null)
                {
                    textBlock.LayoutChanged += OnTextBlockLayoutChanged;
                }

                subscribed = true;
            }

            if (ReferenceEquals(observedProducer, producer))
            {
                return;
            }

            if (observedProducer != null)
            {
                observedProducer.LayoutChanged -= OnTextBlockLayoutChanged;
            }

            observedProducer = producer;
            if (observedProducer != null)
            {
                observedProducer.LayoutChanged += OnTextBlockLayoutChanged;
            }
        }

        private void Unsubscribe()
        {
            if (!subscribed)
            {
                return;
            }

            var textBlock = TextBlockComponent();
            if (textBlock != null)
            {
                textBlock.LayoutChanged -= OnTextBlockLayoutChanged;
            }

            if (observedProducer != null)
            {
                observedProducer.LayoutChanged -= OnTextBlockLayoutChanged;
            }

            observedProducer = null;
            subscribed = false;
        }

        private void OnTextBlockLayoutChanged()
        {
            UpdateFlowMode();
            UpdateVisibleRange();
            SetLayoutDirty();
        }

        internal void NotifyDependentAxisDimensionChanged()
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            SetLayoutDirty();
        }

        private bool IsVerticalRequested()
        {
            var producer = ProducerComponent();
            return producer != null &&
                   TextBlockVerticalLayoutSupport.IsVertical(producer.paragraphStyle);
        }

        private void UpdateFlowMode()
        {
            var textBlock = TextBlockComponent();
            textBlock?.SetFlowModeActive(!IsVerticalRequested());
        }

        private void UpdateVisibleRange()
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            if (IsVerticalRequested())
            {
                return;
            }

            var textBlock = TextBlockComponent();
            if (textBlock == null)
            {
                return;
            }

#if MILESTRO_FLOW_TEXTBLOCK_DEBUG
            textBlock.SetFlowDiagnosticsEnabled(m_debugFlowVisibleRange);
#endif
            if (!TryResolveVisibleRange(out var visible,
                    out var localStartY,
                    out var localEndY,
                    out var visibleCapacityHeight))
            {
                DebugFlow("resolve failed: no RectTransform");
                textBlock.SetFlowVisibleRange(false, 0f, 0f, 0f);
                return;
            }

            textBlock.SetFlowVisibleRange(visible, localStartY, localEndY, visibleCapacityHeight);
        }

        private bool TryResolveVisibleRange(out bool visible,
            out float localStartY,
            out float localEndY,
            out float visibleCapacityHeight)
        {
            visible = false;
            localStartY = 0f;
            localEndY = 0f;
            visibleCapacityHeight = 0f;

            var itemRect = transform as RectTransform;
            if (itemRect == null)
            {
                return false;
            }

            var itemHeight = Mathf.Max(0f, itemRect.rect.height);
            if (itemHeight <= 0f)
            {
                DebugFlow($"resolve zero item height rect={FormatRect(itemRect.rect)}");
                return true;
            }

            var viewport = ResolveViewport();
            if (viewport == null)
            {
                visible = true;
                localEndY = itemHeight;
                visibleCapacityHeight = itemHeight;
                DebugFlow($"resolve no viewport itemHeight={itemHeight:F3} range=[0,{itemHeight:F3}] capacity={visibleCapacityHeight:F3}");
                return true;
            }

            viewport.GetWorldCorners(worldCorners);
            var visualWorldShift = Vector3.zero;
            if (ScrollRectComponent() is MilestroScrollRect milestroScrollRect &&
                milestroScrollRect.TryGetPendingVisualOffset(out var visualTarget, out var visualDelta) &&
                visualTarget != null &&
                (transform == visualTarget || transform.IsChildOf(visualTarget)))
            {
                visualWorldShift = visualTarget.TransformVector(new Vector3(visualDelta.x, visualDelta.y, 0f));
            }

            var viewportTopInItem = float.NegativeInfinity;
            var viewportBottomInItem = float.PositiveInfinity;
            for (var i = 0; i < worldCorners.Length; ++i)
            {
                var itemPoint = itemRect.InverseTransformPoint(worldCorners[i] - visualWorldShift);
                viewportTopInItem = Mathf.Max(viewportTopInItem, itemPoint.y);
                viewportBottomInItem = Mathf.Min(viewportBottomInItem, itemPoint.y);
            }

            var rawLocalStartY = itemRect.rect.yMax - viewportTopInItem;
            var rawLocalEndY = itemRect.rect.yMax - viewportBottomInItem;
            var rawCapacityHeight = rawLocalEndY - rawLocalStartY;
            visibleCapacityHeight = FloatUtil.IsFinite(rawCapacityHeight) && rawCapacityHeight > 0f
                ? Mathf.Min(itemHeight, rawCapacityHeight)
                : itemHeight;
            visible = TextBlockFlowVisibleRange.TryNormalize(rawLocalStartY,
                rawLocalEndY,
                itemHeight,
                out localStartY,
                out localEndY);
            DebugFlow("resolve " +
                      $"itemHeight={itemHeight:F3} " +
                      $"raw=[{rawLocalStartY:F3},{rawLocalEndY:F3}] " +
                      $"normalized=[{localStartY:F3},{localEndY:F3}] " +
                      $"capacity={visibleCapacityHeight:F3} " +
                      $"visible={visible} " +
                      $"viewportTopBottomInItem=[{viewportTopInItem:F3},{viewportBottomInItem:F3}] " +
                      $"itemRect={FormatRect(itemRect.rect)} viewportRect={FormatRect(viewport.rect)}");
            return true;
        }

        private RectTransform? ResolveViewport()
        {
            if (m_viewport != null)
            {
                return m_viewport;
            }

            var scrollRect = ScrollRectComponent();
            if (scrollRect != null)
            {
                if (scrollRect.viewport != null)
                {
                    return scrollRect.viewport;
                }

                return scrollRect.transform as RectTransform;
            }

            var ancestor = transform.parent;
            while (ancestor != null)
            {
                var rectMask = ancestor.GetComponent<RectMask2D>();
                var mask = ancestor.GetComponent<Mask>();
                if (rectMask != null && rectMask.isActiveAndEnabled ||
                    mask != null && mask.isActiveAndEnabled && mask.graphic != null && mask.graphic.isActiveAndEnabled)
                {
                    return ancestor as RectTransform;
                }
                ancestor = ancestor.parent;
            }

            return null;
        }

        private ScrollRect? ScrollRectComponent()
        {
            if (scrollRectCache == null)
            {
                scrollRectCache = GetComponentInParent<ScrollRect>();
            }

            return scrollRectCache;
        }

        private void SetLayoutDirty(bool requireActive = true)
        {
            hasHorizontalMeasurement = false;
            hasVerticalMeasurement = false;
            var targetRectTransform = transform as RectTransform;
            if ((requireActive && !IsActive()) || targetRectTransform == null)
            {
                return;
            }

            LayoutRebuilder.MarkLayoutForRebuild(targetRectTransform);
        }

        private void InvalidateProducerSizing()
        {
            ProducerComponent()?.InvalidateSizing();
        }

        private void NormalizeModes()
        {
            if (!Enum.IsDefined(typeof(TextWidthMode), m_widthMode))
            {
                m_widthMode = TextWidthMode.Fixed;
            }
            if (!Enum.IsDefined(typeof(TextHeightMode), m_heightMode))
            {
                m_heightMode = TextHeightMode.Fixed;
            }
        }

        [System.Diagnostics.Conditional("MILESTRO_FLOW_TEXTBLOCK_DEBUG")]
        private void DebugFlow(string message)
        {
#if MILESTRO_FLOW_TEXTBLOCK_DEBUG
            if (!m_debugFlowVisibleRange)
            {
                return;
            }

            Debug.Log($"[Milestro FlowTextBlock][LayoutElement:{name}] {message}", this);
#endif
        }

        private static string FormatRect(Rect rect)
        {
            return $"({rect.xMin:F3},{rect.yMin:F3},{rect.width:F3},{rect.height:F3})";
        }
    }
}
