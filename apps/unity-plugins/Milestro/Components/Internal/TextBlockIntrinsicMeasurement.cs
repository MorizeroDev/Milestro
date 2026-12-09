using System;
using System.Collections.Generic;
using Milestro.Extensions;
using Milestro.Model;
using Milestro.RichTextParser;
using Milestro.Skia.TextLayout;
using UnityEngine;

namespace Milestro.Components.Internal
{
    internal sealed class TextBlockIntrinsicMeasurement : ITextIntrinsicMeasurement, IDisposable
    {
        private readonly TextBlockRenderTargetSettings settings;
        private readonly ParagraphPayload payload;
        private readonly List<Paragraph> paragraphs;
        private readonly List<float> heights = new List<float>();
        private readonly List<float> marginTops = new List<float>();
        private readonly List<float> marginRights = new List<float>();
        private readonly List<float> marginBottoms = new List<float>();
        private readonly List<float> marginLefts = new List<float>();
        private readonly List<float> widths = new List<float>();
        private readonly List<float> tops = new List<float>();
        private readonly Dictionary<(float, float), TextIntrinsicMetrics> cache =
            new Dictionary<(float, float), TextIntrinsicMetrics>();
        private Vector2 availableSize;
        private readonly bool empty;
        private readonly List<float> naturalHeights = new List<float>();
        private readonly List<float> naturalMinWidths = new List<float>();
        private readonly List<float> naturalMaxWidths = new List<float>();

        public TextBlockIntrinsicMeasurement(TextBlockRenderTargetSettings settings)
        {
            if (TextBlockVerticalLayoutSupport.IsVertical(settings))
            {
                throw new NotSupportedException(
                    "Vertical-rl Canvas TextBlock does not expose intrinsic horizontal text measurement.");
            }

            this.settings = settings;
            payload = settings.ParseContent();
            using var unclampedStyle = settings.ParagraphStyle.ToParagraphStyle(false);
            unclampedStyle.ClearMaxLines();
            using var textStyle = settings.TextStyle.ToTextStyle();
            var hasLineClamp = settings.ParagraphStyle.singleLine || settings.ParagraphStyle.maxLines > 0;
            if (hasLineClamp)
            {
                var unclampedParagraphs = payload.ToParagraphs(unclampedStyle, textStyle);
                try
                {
                    foreach (var unclamped in unclampedParagraphs)
                    {
                        unclamped.Layout(float.MaxValue);
                        naturalMinWidths.Add(unclamped.MinIntrinsicWidth);
                        naturalMaxWidths.Add(unclamped.MaxIntrinsicWidth);
                    }
                }
                finally
                {
                    foreach (var unclamped in unclampedParagraphs)
                    {
                        unclamped.Dispose();
                    }
                }

                using var clampedStyle = settings.ParagraphStyle.ToParagraphStyle(
                    settings.TextOverflow == TextOverflow.Ellipsis);
                paragraphs = payload.ToParagraphs(clampedStyle, textStyle);
            }
            else
            {
                paragraphs = payload.ToParagraphs(unclampedStyle, textStyle);
            }

            empty = payload.Placeholders.Count == 0;
            foreach (var block in payload.Blocks)
            {
                foreach (var segment in block.Segments)
                {
                    empty &= string.IsNullOrEmpty(segment.Content);
                }
            }
            for (var index = 0; index < paragraphs.Count; ++index)
            {
                var paragraph = paragraphs[index];
                paragraph.Layout(float.MaxValue);
                if (!hasLineClamp)
                {
                    naturalMinWidths.Add(paragraph.MinIntrinsicWidth);
                    naturalMaxWidths.Add(paragraph.MaxIntrinsicWidth);
                }

                var paragraphMaxWidth = naturalMaxWidths[index];
                paragraph.Layout(Paragraph.ResolveNoWrapLayoutWidth(0f, paragraphMaxWidth));
                naturalHeights.Add(paragraph.Height);
            }
        }

        public void SetAvailableSize(Vector2 value)
        {
            if (availableSize == value) return;
            availableSize = value;
            cache.Clear();
        }

        public TextIntrinsicMetrics Measure(float fontSize, float contentWidth)
        {
            if (empty) return default;
            var key = (fontSize, contentWidth);
            if (cache.TryGetValue(key, out var result)) return result;
            var scale = fontSize / settings.TextStyle.size;
            var wrap = settings.WrapMode == TextBlockWrapMode.Wrap && !settings.ParagraphStyle.singleLine;
            var width = wrap ? contentWidth / scale : float.PositiveInfinity;
            var measuredWidth = 0f;
            var measuredMinWidth = 0f;
            var measuredMaxWidth = 0f;
            heights.Clear();
            ResolveMargins(fontSize);
            for (var index = 0; index < paragraphs.Count; ++index)
            {
                var paragraph = paragraphs[index];
                var paragraphMinWidth = naturalMinWidths[index];
                var paragraphMaxWidth = naturalMaxWidths[index];
                var horizontalMargins = (marginLefts[index] + marginRights[index]) / scale;
                var availableWidth = Math.Min(width - horizontalMargins, widths[index] / scale);
                var usesNaturalLayout = float.IsPositiveInfinity(availableWidth) ||
                                        availableWidth + 0.001f >= paragraphMaxWidth;
                paragraph.Layout(usesNaturalLayout
                    ? Paragraph.ResolveNoWrapLayoutWidth(0f, paragraphMaxWidth)
                    : Math.Max(1f, Mathf.Ceil(availableWidth)));
                measuredWidth = Math.Max(measuredWidth,
                    paragraph.LongestLine * scale + marginLefts[index] + marginRights[index]);
                measuredMinWidth = Math.Max(measuredMinWidth,
                    paragraphMinWidth * scale + marginLefts[index] + marginRights[index]);
                measuredMaxWidth = Math.Max(measuredMaxWidth,
                    paragraphMaxWidth * scale + marginLefts[index] + marginRights[index]);
                heights.Add(paragraph.Height * scale);
            }
            var height = TextBlockBlockStack.Layout(heights, marginTops, marginBottoms,
                settings.ParagraphStyle.paragraphSpacing * scale, tops);
            heights.Clear();
            foreach (var naturalHeight in naturalHeights) heights.Add(naturalHeight * scale);
            var natural = TextBlockBlockStack.Layout(heights, marginTops, marginBottoms,
                settings.ParagraphStyle.paragraphSpacing * scale, tops);
            if (settings.ParagraphStyle.singleLine || settings.WrapMode == TextBlockWrapMode.NoWrap)
            {
                measuredMinWidth = measuredMaxWidth;
            }
            result = new TextIntrinsicMetrics(measuredMinWidth, measuredMaxWidth,
                natural, measuredWidth, height);
            if (cache.Count >= 128) cache.Clear();
            cache[key] = result;
            return result;
        }

        private void ResolveMargins(float fontSize)
        {
            marginTops.Clear();
            marginRights.Clear();
            marginBottoms.Clear();
            marginLefts.Clear();
            widths.Clear();
            var context = new MarginResolveContext(availableSize.x, availableSize.y, fontSize);
            foreach (var block in payload.Blocks)
            {
                marginTops.Add(block.Style.MarginTop.Resolve(context, MarginAxis.Vertical));
                marginRights.Add(block.Style.MarginRight.Resolve(context, MarginAxis.Horizontal));
                marginBottoms.Add(block.Style.MarginBottom.Resolve(context, MarginAxis.Vertical));
                marginLefts.Add(block.Style.MarginLeft.Resolve(context, MarginAxis.Horizontal));
                widths.Add(block.Style.Width?.Resolve(context, MarginAxis.Horizontal) ??
                           float.PositiveInfinity);
            }
        }

        public void Dispose()
        {
            foreach (var paragraph in paragraphs) paragraph.Dispose();
            cache.Clear();
        }
    }
}
