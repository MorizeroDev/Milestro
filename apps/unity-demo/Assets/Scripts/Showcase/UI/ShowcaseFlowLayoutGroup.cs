#nullable enable
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Demo.Showcase.UI
{
    /// <summary>
    /// Horizontal flow layout group (<c>flex-wrap: wrap</c> equivalent) that wraps child items onto
    /// subsequent rows based on the container's assigned width and reports <c>minWidth = 0</c> so
    /// wide button/chip bars never force parent columns wider than the available viewport.
    /// </summary>
    public sealed class ShowcaseFlowLayoutGroup : LayoutGroup
    {
        [SerializeField] private float m_spacingX = 8f;
        [SerializeField] private float m_spacingY = 8f;

        private readonly List<RowMetric> m_rows = new List<RowMetric>(4);
        private float m_lastObservedWidth = -1f;

        public float SpacingX
        {
            get => m_spacingX;
            set => SetProperty(ref m_spacingX, Mathf.Max(0f, value));
        }

        public float SpacingY
        {
            get => m_spacingY;
            set => SetProperty(ref m_spacingY, Mathf.Max(0f, value));
        }

        private readonly struct RowMetric
        {
            public readonly int StartIndex;
            public readonly int Count;
            public readonly float Width;
            public readonly float Height;

            public RowMetric(int startIndex, int count, float width, float height)
            {
                StartIndex = startIndex;
                Count = count;
                Width = width;
                Height = height;
            }
        }

        public override void CalculateLayoutInputHorizontal()
        {
            base.CalculateLayoutInputHorizontal();

            var totalPreferred = (float)padding.horizontal;
            for (var i = 0; i < rectChildren.Count; ++i)
            {
                var child = rectChildren[i];
                var childW = ResolveChildPreferredWidth(child);
                if (i > 0)
                {
                    totalPreferred += m_spacingX;
                }
                totalPreferred += childW;
            }

            // Report minWidth = 0 so ancestor VerticalLayoutGroups never expand past stage width.
            SetLayoutInputForAxis(0f, totalPreferred, 0f, 0);
        }

        public override void SetLayoutHorizontal()
        {
            var containerWidth = rectTransform.rect.width;
            m_lastObservedWidth = containerWidth;
            var innerWidth = Mathf.Max(0f, containerWidth - padding.horizontal);

            BuildRows(innerWidth);

            for (var r = 0; r < m_rows.Count; ++r)
            {
                var row = m_rows[r];
                var x = (float)padding.left;
                var alignFactor = GetHorizontalAlignFactor();
                if (alignFactor > 0f && innerWidth > row.Width)
                {
                    x += (innerWidth - row.Width) * alignFactor;
                }

                for (var k = 0; k < row.Count; ++k)
                {
                    var child = rectChildren[row.StartIndex + k];
                    var w = ResolveClampedChildWidth(child, innerWidth);
                    SetChildAlongAxis(child, 0, x, w);
                    x += w + m_spacingX;
                }
            }
        }

        public override void CalculateLayoutInputVertical()
        {
            var innerWidth = Mathf.Max(0f, rectTransform.rect.width - padding.horizontal);
            BuildRows(innerWidth);

            var totalHeight = (float)padding.vertical;
            for (var r = 0; r < m_rows.Count; ++r)
            {
                if (r > 0)
                {
                    totalHeight += m_spacingY;
                }
                totalHeight += m_rows[r].Height;
            }

            SetLayoutInputForAxis(totalHeight, totalHeight, 0f, 1);
        }

        public override void SetLayoutVertical()
        {
            var innerWidth = Mathf.Max(0f, rectTransform.rect.width - padding.horizontal);
            BuildRows(innerWidth);

            var y = (float)padding.top;
            var vAlignFactor = GetVerticalAlignFactor();

            for (var r = 0; r < m_rows.Count; ++r)
            {
                var row = m_rows[r];
                for (var k = 0; k < row.Count; ++k)
                {
                    var child = rectChildren[row.StartIndex + k];
                    var h = ResolveChildPreferredHeight(child);
                    var offsetY = (row.Height - h) * vAlignFactor;
                    SetChildAlongAxis(child, 1, y + offsetY, h);
                }

                y += row.Height + m_spacingY;
            }
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            var width = rectTransform.rect.width;
            if (!Mathf.Approximately(width, m_lastObservedWidth))
            {
                m_lastObservedWidth = width;
                if (!CanvasUpdateRegistry.IsRebuildingLayout())
                {
                    SetDirty();
                }
            }
        }

        private void BuildRows(float innerWidth)
        {
            m_rows.Clear();
            var count = rectChildren.Count;
            if (count == 0)
            {
                return;
            }

            var wrapLimit = innerWidth > 1f ? innerWidth : float.PositiveInfinity;
            var rowStart = 0;
            var rowCount = 0;
            var rowWidth = 0f;
            var rowHeight = 0f;

            for (var i = 0; i < count; ++i)
            {
                var child = rectChildren[i];
                var w = ResolveClampedChildWidth(child, wrapLimit);
                var h = ResolveChildPreferredHeight(child);
                var nextWidth = rowCount == 0 ? w : rowWidth + m_spacingX + w;

                if (rowCount > 0 && nextWidth > wrapLimit + 0.01f)
                {
                    m_rows.Add(new RowMetric(rowStart, rowCount, rowWidth, rowHeight));
                    rowStart = i;
                    rowCount = 1;
                    rowWidth = w;
                    rowHeight = h;
                }
                else
                {
                    rowCount++;
                    rowWidth = nextWidth;
                    if (h > rowHeight)
                    {
                        rowHeight = h;
                    }
                }
            }

            if (rowCount > 0)
            {
                m_rows.Add(new RowMetric(rowStart, rowCount, rowWidth, rowHeight));
            }
        }

        private static float ResolveChildPreferredWidth(RectTransform child)
        {
            return Mathf.Max(LayoutUtility.GetMinWidth(child), LayoutUtility.GetPreferredWidth(child));
        }

        private static float ResolveClampedChildWidth(RectTransform child, float maxInnerWidth)
        {
            var desired = ResolveChildPreferredWidth(child);
            return float.IsInfinity(maxInnerWidth) || maxInnerWidth <= 0f
                ? desired
                : Mathf.Min(desired, maxInnerWidth);
        }

        private static float ResolveChildPreferredHeight(RectTransform child)
        {
            return Mathf.Max(LayoutUtility.GetMinHeight(child), LayoutUtility.GetPreferredHeight(child));
        }

        private float GetHorizontalAlignFactor()
        {
            return childAlignment switch
            {
                TextAnchor.UpperCenter or TextAnchor.MiddleCenter or TextAnchor.LowerCenter => 0.5f,
                TextAnchor.UpperRight or TextAnchor.MiddleRight or TextAnchor.LowerRight => 1f,
                _ => 0f
            };
        }

        private float GetVerticalAlignFactor()
        {
            return childAlignment switch
            {
                TextAnchor.MiddleLeft or TextAnchor.MiddleCenter or TextAnchor.MiddleRight => 0.5f,
                TextAnchor.LowerLeft or TextAnchor.LowerCenter or TextAnchor.LowerRight => 1f,
                _ => 0f
            };
        }
    }
}
