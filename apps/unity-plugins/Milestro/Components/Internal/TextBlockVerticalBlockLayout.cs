using System;
using System.Collections.Generic;
using Milestro.Model;
using Milestro.Skia.TextLayout;
using Milestro.Util;
using UnityEngine;

namespace Milestro.Components.Internal
{
    internal readonly struct TextBlockVerticalBlockLayout
    {
        private TextBlockVerticalBlockLayout(Vector2 physicalSize, Rect contentBounds,
            Vector2[] frameOffsets)
        {
            PhysicalSize = physicalSize;
            ContentBounds = contentBounds;
            FrameOffsets = frameOffsets;
        }

        internal Vector2 PhysicalSize { get; }
        internal Rect ContentBounds { get; }
        internal IReadOnlyList<Vector2> FrameOffsets { get; }

        internal static TextBlockVerticalBlockLayout Layout(IReadOnlyList<Paragraph> paragraphs,
            float inlineExtent, float paragraphSpacing)
        {
            return Layout(paragraphs, inlineExtent, paragraphSpacing, null);
        }

        internal static Vector2[] ResolveMargins(IReadOnlyList<MarginValue> tops,
            IReadOnlyList<MarginValue> bottoms, float contentHeight,
            TextBlockRenderTargetSettings settings)
        {
            var result = new Vector2[tops.Count];
            for (var index = 0; index < result.Length; ++index)
            {
                result[index] = new Vector2(ResolveMargin(tops[index], contentHeight, settings),
                    ResolveMargin(bottoms[index], contentHeight, settings));
            }
            return result;
        }

        internal static Vector2[] ResolveBlockMargins(IReadOnlyList<MarginValue> rights,
            IReadOnlyList<MarginValue> lefts, float contentWidth,
            TextBlockRenderTargetSettings settings)
        {
            var context = settings.VerticalMarginContext;
            var referenceWidth = context.HasValue && context.Value.HasContainerWidth
                ? context.Value.ContainerWidth
                : contentWidth;
            var result = new Vector2[rights.Count];
            for (var index = 0; index < result.Length; ++index)
            {
                result[index] = new Vector2(ResolveMargin(rights[index], referenceWidth, settings),
                    ResolveMargin(lefts[index], referenceWidth, settings));
            }
            return result;
        }

        internal static float[] ResolveInlineWidths(IReadOnlyList<MarginValue?> widths,
            float contentHeight, TextBlockRenderTargetSettings settings)
        {
            var result = new float[widths.Count];
            for (var index = 0; index < result.Length; ++index)
            {
                result[index] = widths[index] is { } width
                    ? ResolveMargin(width, contentHeight, settings)
                    : float.PositiveInfinity;
            }
            return result;
        }

        private static float ResolveMargin(MarginValue margin, float contentHeight,
            TextBlockRenderTargetSettings settings)
        {
            if (!IsValidMargin(margin))
            {
                throw new NotSupportedException("Vertical block margins require finite nonnegative lengths.");
            }
            var context = settings.VerticalMarginContext;
            double reference = 1;
            switch (margin.Unit)
            {
                case MarginUnit.Em: reference = settings.TextStyle.size; break;
                case MarginUnit.ContainerPercent: reference = contentHeight / 100.0; break;
                case MarginUnit.Vw:
                case MarginUnit.Vh:
                    if (margin.Value != 0f && (!context.HasValue || !context.Value.HasViewport))
                    {
                        throw new InvalidOperationException("Vertical block viewport margin requires a root Canvas viewport.");
                    }
                    reference = !context.HasValue ? 0 :
                        (margin.Unit == MarginUnit.Vw ? context.Value.ViewportWidth : context.Value.ViewportHeight) / 100.0;
                    break;
            }
            return Finite(margin.Value * reference);
        }

        internal static bool IsValidMargin(MarginValue value)
        {
            return !value.Auto && FloatUtil.IsFinite(value.Value) && value.Value >= 0f &&
                   (value.Unit == MarginUnit.Px || value.Unit == MarginUnit.Em ||
                    value.Unit == MarginUnit.ContainerPercent || value.Unit == MarginUnit.Vw ||
                    value.Unit == MarginUnit.Vh);
        }

        internal static bool UsesFiniteInlineExtent(TextBlockRenderTargetSettings settings)
        {
            if (settings.VerticalHeightMode == TextHeightMode.Auto)
            {
                return false;
            }

            return settings.ParagraphStyle.singleLine
                ? settings.TextOverflow == TextOverflow.Ellipsis
                : settings.WrapMode == TextBlockWrapMode.Wrap;
        }

        internal static TextBlockVerticalBlockLayout Layout(IReadOnlyList<Paragraph> paragraphs,
            float inlineExtent, float paragraphSpacing, IReadOnlyList<Vector2>? margins)
        {
            return Layout(paragraphs, inlineExtent, paragraphSpacing, margins, null);
        }

        internal static TextBlockVerticalBlockLayout Layout(IReadOnlyList<Paragraph> paragraphs,
            float inlineExtent, float paragraphSpacing, IReadOnlyList<Vector2>? margins,
            IReadOnlyList<Vector2>? blockMargins)
        {
            return Layout(paragraphs, inlineExtent, paragraphSpacing, margins, blockMargins, null);
        }

        internal static TextBlockVerticalBlockLayout Layout(IReadOnlyList<Paragraph> paragraphs,
            float inlineExtent, float paragraphSpacing, IReadOnlyList<Vector2>? margins,
            IReadOnlyList<Vector2>? blockMargins, IReadOnlyList<float>? inlineWidths)
        {
            var metrics = new ParagraphLayoutMetrics[paragraphs.Count];
            for (var index = 0; index < paragraphs.Count; ++index)
            {
                var margin = margins?[index] ?? Vector2.zero;
                var extent = float.IsPositiveInfinity(inlineExtent) ? inlineExtent :
                    Finite(Math.Max(0.0, (double)inlineExtent - margin.x - margin.y));
                if (inlineWidths != null)
                {
                    extent = Math.Min(extent, inlineWidths[index]);
                }
                paragraphs[index].LayoutWithInlineExtent(extent);
                metrics[index] = paragraphs[index].LayoutMetrics;
            }
            return Compose(metrics, paragraphSpacing, margins, blockMargins);
        }

        internal static TextBlockVerticalBlockLayout Compose(
            IReadOnlyList<ParagraphLayoutMetrics> metrics, float paragraphSpacing,
            IReadOnlyList<Vector2>? margins = null,
            IReadOnlyList<Vector2>? blockMargins = null)
        {
            if (!FloatUtil.IsFinite(paragraphSpacing) || paragraphSpacing < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(paragraphSpacing));
            }

            if (metrics.Count == 0)
            {
                return new TextBlockVerticalBlockLayout(Vector2.zero, default, Array.Empty<Vector2>());
            }

            var writingMode = metrics[0].WritingMode;
            if (writingMode != WritingMode.VerticalRl && writingMode != WritingMode.VerticalLr)
            {
                throw new InvalidOperationException("Invalid vertical block metrics.");
            }

            var isLeftToRight = writingMode == WritingMode.VerticalLr;
            double width = isLeftToRight
                ? BlockMargin(blockMargins, 0).y
                : BlockMargin(blockMargins, 0).x;
            var height = 0f;
            for (var index = 0; index < metrics.Count; ++index)
            {
                var current = metrics[index];
                if (current.WritingMode != writingMode ||
                    !FloatUtil.IsFinite(current.PhysicalSize.x) ||
                    !FloatUtil.IsFinite(current.PhysicalSize.y) ||
                    current.PhysicalSize.x < 0f || current.PhysicalSize.y < 0f)
                {
                    throw new InvalidOperationException("Invalid vertical block metrics.");
                }
                width += current.PhysicalSize.x;
                var blockMargin = BlockMargin(blockMargins, index);
                if (blockMargin.x < 0f || blockMargin.y < 0f)
                {
                    throw new InvalidOperationException("Invalid vertical block progression margins.");
                }
                if (index > 0)
                {
                    width += paragraphSpacing;
                }
                if (isLeftToRight)
                {
                    width += index + 1 < metrics.Count
                        ? Math.Max(blockMargin.x, BlockMargin(blockMargins, index + 1).y)
                        : blockMargin.x;
                }
                else
                {
                    width += index + 1 < metrics.Count
                        ? Math.Max(blockMargin.y, BlockMargin(blockMargins, index + 1).x)
                        : blockMargin.y;
                }
                var margin = margins?[index] ?? Vector2.zero;
                if (margin.x < 0f || margin.y < 0f)
                {
                    throw new InvalidOperationException("Invalid vertical block margins.");
                }
                height = Math.Max(height, Finite((double)margin.x + current.PhysicalSize.y + margin.y));
            }

            var physicalWidth = Finite(width);
            var offsets = new Vector2[metrics.Count];
            var bounds = default(Rect);
            var hasBounds = false;
            if (isLeftToRight)
            {
                double left = BlockMargin(blockMargins, 0).y;
                for (var index = 0; index < metrics.Count; ++index)
                {
                    var offset = new Vector2(Finite(left), margins?[index].x ?? 0f);
                    offsets[index] = offset;
                    AccumulateContentBounds(metrics[index].ContentBounds, offset, ref bounds, ref hasBounds);
                    if (index + 1 < metrics.Count)
                    {
                        left += (double)metrics[index].PhysicalSize.x + paragraphSpacing +
                                Math.Max(BlockMargin(blockMargins, index).x,
                                    BlockMargin(blockMargins, index + 1).y);
                    }
                }
            }
            else
            {
                double left = BlockMargin(blockMargins, metrics.Count - 1).y;
                for (var index = metrics.Count - 1; index >= 0; --index)
                {
                    var offset = new Vector2(Finite(left), margins?[index].x ?? 0f);
                    offsets[index] = offset;
                    AccumulateContentBounds(metrics[index].ContentBounds, offset, ref bounds, ref hasBounds);
                    if (index > 0)
                    {
                        left += (double)metrics[index].PhysicalSize.x + paragraphSpacing +
                                Math.Max(BlockMargin(blockMargins, index).x,
                                    BlockMargin(blockMargins, index - 1).y);
                    }
                }
            }
            return new TextBlockVerticalBlockLayout(new Vector2(physicalWidth, height), bounds,
                offsets);
        }

        private static void AccumulateContentBounds(Rect current,
            Vector2 offset,
            ref Rect bounds,
            ref bool hasBounds)
        {
            Finite(current.xMin);
            Finite(current.xMax);
            Finite(current.yMin);
            Finite(current.yMax);
            if (current.width <= 0f || current.height <= 0f)
            {
                return;
            }

            var translated = Rect.MinMaxRect(Finite((double)current.xMin + offset.x),
                Finite((double)current.yMin + offset.y),
                Finite((double)current.xMax + offset.x),
                Finite((double)current.yMax + offset.y));
            bounds = hasBounds
                ? Rect.MinMaxRect(Math.Min(bounds.xMin, translated.xMin),
                    Math.Min(bounds.yMin, translated.yMin),
                    Math.Max(bounds.xMax, translated.xMax),
                    Math.Max(bounds.yMax, translated.yMax))
                : translated;
            Finite(bounds.width);
            Finite(bounds.height);
            hasBounds = true;
        }

        private static float Finite(double value)
        {
            if (!double.IsFinite(value) || value > float.MaxValue || value < -float.MaxValue)
            {
                throw new InvalidOperationException("Vertical block layout is not finite.");
            }
            return (float)value;
        }

        private static Vector2 BlockMargin(IReadOnlyList<Vector2>? margins, int index)
        {
            return margins?[index] ?? Vector2.zero;
        }
    }
}
