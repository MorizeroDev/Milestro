using System;
using System.Collections.Generic;
using Milestro.Components.Internal;
using Milestro.Model;
using Milestro.Skia.TextLayout;
using UnityEngine;

namespace Milestro.Components
{
    /// <summary>A text box in TextBlock-local space (the space of <see cref="RectTransform"/> pixel-adjusted rect).</summary>
    public readonly struct TextBlockTextBox
    {
        public TextBlockTextBox(Rect rect, TextDirection direction)
        {
            Rect = rect;
            Direction = direction;
        }

        public Rect Rect { get; }
        public TextDirection Direction { get; }
    }

    /// <summary>A grapheme cluster located in TextBlock-local space. Offsets index the plain text.</summary>
    public readonly struct TextBlockGraphemeCluster
    {
        public TextBlockGraphemeCluster(Rect rect, int startUtf16, int endUtf16, TextDirection direction)
        {
            Rect = rect;
            StartUtf16 = startUtf16;
            EndUtf16 = endUtf16;
            Direction = direction;
        }

        public Rect Rect { get; }
        public int StartUtf16 { get; }
        public int EndUtf16 { get; }
        public TextDirection Direction { get; }
    }

    /// <summary>Result of <see cref="TextBlock.TryHitTestPoint"/>.</summary>
    public readonly struct TextBlockTextHit
    {
        public TextBlockTextHit(TextBlockGraphemeCluster cluster,
            bool isExactHit,
            int caretOffsetUtf16,
            TextAffinity affinity)
        {
            Cluster = cluster;
            IsExactHit = isExactHit;
            CaretOffsetUtf16 = caretOffsetUtf16;
            Affinity = affinity;
        }

        /// <summary>The grapheme cluster nearest to the point.</summary>
        public TextBlockGraphemeCluster Cluster { get; }

        /// <summary>True when the point lies inside <see cref="Cluster"/>; false when it is only the nearest one.</summary>
        public bool IsExactHit { get; }

        /// <summary>Plain-text offset of the insertion point nearest to the hit point.</summary>
        public int CaretOffsetUtf16 { get; }

        public TextAffinity Affinity { get; }
    }

    /// <summary>One laid-out line (horizontal text) or column (vertical-rl text) in TextBlock-local space.</summary>
    public readonly struct TextBlockLineInfo
    {
        public TextBlockLineInfo(int lineIndex,
            int blockIndex,
            Rect rect,
            int startUtf16,
            int endUtf16,
            int endExcludingWhitespaceUtf16,
            bool hardBreak)
        {
            LineIndex = lineIndex;
            BlockIndex = blockIndex;
            Rect = rect;
            StartUtf16 = startUtf16;
            EndUtf16 = endUtf16;
            EndExcludingWhitespaceUtf16 = endExcludingWhitespaceUtf16;
            HardBreak = hardBreak;
        }

        /// <summary>Sequential line index across all paragraph blocks.</summary>
        public int LineIndex { get; }

        public int BlockIndex { get; }

        /// <summary>Unclipped local-space bounds.</summary>
        public Rect Rect { get; }

        public int StartUtf16 { get; }
        public int EndUtf16 { get; }
        public int EndExcludingWhitespaceUtf16 { get; }
        public bool HardBreak { get; }
    }

    /// <summary>
    /// Geometry queries over the laid-out text. All offsets are UTF-16 indices into the plain text (markup
    /// stripped, see <see cref="TryGetPlainText"/>); all rects and points are TextBlock-local. Queries use the layout
    /// of the latest rebuild and return false while no layout is available (for example before the first rebuild or
    /// on an inactive component).
    /// </summary>
    public partial class TextBlock
    {
        /// <summary>The plain text that text-geometry offsets refer to.</summary>
        public bool TryGetPlainText(out string plainText)
        {
            plainText = "";
            if (!TryGetTextQuerySnapshot(out var snapshot))
            {
                return false;
            }

            plainText = snapshot.PlainText ?? "";
            return true;
        }

        /// <summary>
        /// Boxes covering the plain-text range. A range that spans lines, blocks or mixed LTR/RTL text yields several
        /// non-adjacent boxes. Boxes are clipped to the visible viewport unless <paramref name="clipToViewport"/> is false.
        /// </summary>
        public bool TryGetTextBoxes(int startUtf16,
            int endUtf16,
            List<TextBlockTextBox> results,
            RectHeightStyle heightStyle = RectHeightStyle.Tight,
            RectWidthStyle widthStyle = RectWidthStyle.Tight,
            bool clipToViewport = true)
        {
            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            results.Clear();
            if (!TryGetTextQuerySnapshot(out var snapshot) || startUtf16 < 0 || endUtf16 <= startUtf16)
            {
                return false;
            }

            var blockCount = snapshot.BlockCount;
            var firstBlock = 0;
            var high = blockCount;
            while (firstBlock < high)
            {
                var mid = firstBlock + ((high - firstBlock) >> 1);
                if (snapshot.BlockStartsUtf16[mid] + snapshot.BlockLengthsUtf16[mid] <= startUtf16)
                {
                    firstBlock = mid + 1;
                }
                else
                {
                    high = mid;
                }
            }

            for (var block = firstBlock; block < blockCount; ++block)
            {
                var blockStart = snapshot.BlockStartsUtf16[block];
                if (blockStart >= endUtf16)
                {
                    break;
                }

                var blockEnd = blockStart + snapshot.BlockLengthsUtf16[block];
                var localStart = Math.Max(startUtf16, blockStart);
                var localEnd = Math.Min(endUtf16, blockEnd);
                if (localStart >= localEnd)
                {
                    continue;
                }

                var boxes = snapshot.Paragraphs[block].GetTextBoxesForRange(localStart - blockStart,
                    localEnd - blockStart,
                    heightStyle,
                    widthStyle);
                foreach (var box in boxes)
                {
                    var outputRect = ToOutputRect(box.Rect, snapshot, block);
                    if (clipToViewport)
                    {
                        if (!TryClipRect(outputRect, snapshot.ClipRect, out outputRect))
                        {
                            continue;
                        }
                    }

                    results.Add(new TextBlockTextBox(
                        OutputRectToLocal(outputRect, snapshot.VisibleOutputSize, snapshot.FlowStartY),
                        box.Direction));
                }
            }

            return results.Count > 0;
        }

        /// <summary>Convenience wrapper over <see cref="TryGetTextBoxes"/> returning plain rects.</summary>
        public bool TryGetTextRects(int startUtf16, int endUtf16, List<Rect> results, bool clipToViewport = true)
        {
            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            var boxes = new List<TextBlockTextBox>();
            var found = TryGetTextBoxes(startUtf16, endUtf16, boxes, clipToViewport: clipToViewport);
            results.Clear();
            foreach (var box in boxes)
            {
                results.Add(box.Rect);
            }

            return found;
        }

        /// <summary>Grapheme cluster containing the plain-text offset, in local space (not clipped).</summary>
        public bool TryGetGraphemeClusterAt(int utf16, out TextBlockGraphemeCluster cluster)
        {
            cluster = default;
            if (!TryGetTextQuerySnapshot(out var snapshot) || !snapshot.TryFindBlock(utf16, out var block))
            {
                return false;
            }

            var blockStart = snapshot.BlockStartsUtf16[block];
            if (!snapshot.Paragraphs[block].TryGetGraphemeClusterAt(Math.Max(0, utf16 - blockStart), out var result))
            {
                return false;
            }

            cluster = ToLocalCluster(result, snapshot, block);
            return true;
        }

        /// <summary>
        /// Two-stage hit test of a TextBlock-local point (for example from
        /// <see cref="RectTransformUtility.ScreenPointToLocalPointInRectangle(RectTransform, Vector2, Camera, out Vector2)"/>):
        /// returns the nearest grapheme cluster, whether the point is exactly inside it, and the nearest caret offset.
        /// </summary>
        public bool TryHitTestPoint(Vector2 localPoint, out TextBlockTextHit hit)
        {
            hit = default;
            if (!TryGetTextQuerySnapshot(out var snapshot) ||
                !TryLocalPointToOutput(localPoint, snapshot, out var outputPoint))
            {
                return false;
            }

            var paragraphPoint = (outputPoint - snapshot.PaintPosition) / snapshot.FitScale;
            var vertical = snapshot.BlockCount > 0 && snapshot.Paragraphs[0].IsVertical;
            var block = ResolveHitBlock(snapshot, paragraphPoint, vertical);
            if (block < 0)
            {
                return false;
            }

            var paragraph = snapshot.Paragraphs[block];
            if (!paragraph.TryHitTestPoint(paragraphPoint - snapshot.BlockOffsets[block], out var result))
            {
                return false;
            }

            var blockStart = snapshot.BlockStartsUtf16[block];
            hit = new TextBlockTextHit(ToLocalCluster(result.Cluster, snapshot, block),
                result.IsExactHit,
                blockStart + result.CaretOffsetUtf16,
                result.Affinity);
            return true;
        }

        /// <summary>Word range [start, end) containing the plain-text offset, using Unicode word boundaries.</summary>
        public bool TryGetWordRange(int utf16, out int startUtf16, out int endUtf16)
        {
            startUtf16 = 0;
            endUtf16 = 0;
            if (!TryGetTextQuerySnapshot(out var snapshot) || !snapshot.TryFindBlock(utf16, out var block))
            {
                return false;
            }

            var blockStart = snapshot.BlockStartsUtf16[block];
            if (!snapshot.Paragraphs[block].TryGetWordBoundary(Math.Max(0, utf16 - blockStart),
                    out var start,
                    out var end))
            {
                return false;
            }

            startUtf16 = blockStart + start;
            endUtf16 = blockStart + end;
            return true;
        }

        /// <summary>
        /// Lines (horizontal) or columns (vertical-rl) of all paragraph blocks in layout order, in local space.
        /// </summary>
        public bool TryGetLines(List<TextBlockLineInfo> results)
        {
            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            results.Clear();
            if (!TryGetTextQuerySnapshot(out var snapshot))
            {
                return false;
            }

            var lineIndex = 0;
            for (var block = 0; block < snapshot.BlockCount; ++block)
            {
                var blockStart = snapshot.BlockStartsUtf16[block];
                foreach (var line in snapshot.Paragraphs[block].GetLineMetrics())
                {
                    var outputRect = ToOutputRect(line.Bounds, snapshot, block);
                    results.Add(new TextBlockLineInfo(lineIndex++,
                        block,
                        OutputRectToLocal(outputRect, snapshot.VisibleOutputSize, snapshot.FlowStartY),
                        blockStart + line.StartUtf16,
                        blockStart + line.EndUtf16,
                        blockStart + line.EndExcludingWhitespaceUtf16,
                        line.HardBreak));
                }
            }

            return results.Count > 0;
        }

        private bool TryGetTextQuerySnapshot(out TextBlockTextQuerySnapshot snapshot)
        {
            snapshot = default;
            if (!isActiveAndEnabled)
            {
                return false;
            }

            var producer = ProducerComponent();
            producer.RebuildOutput(forceText: false);
            ApplyProducerOutput(producer, force: false);
            return producer.TryGetTextQuerySnapshot(out snapshot);
        }

        private static Rect ToOutputRect(Rect paragraphRect, TextBlockTextQuerySnapshot snapshot, int block)
        {
            var positioned = new Rect(paragraphRect.position + snapshot.BlockOffsets[block], paragraphRect.size);
            return OffsetRect(ScaleRect(positioned, snapshot.FitScale), snapshot.PaintPosition);
        }

        private TextBlockGraphemeCluster ToLocalCluster(ParagraphGraphemeCluster cluster,
            TextBlockTextQuerySnapshot snapshot,
            int block)
        {
            var blockStart = snapshot.BlockStartsUtf16[block];
            return new TextBlockGraphemeCluster(
                OutputRectToLocal(ToOutputRect(cluster.Bounds, snapshot, block),
                    snapshot.VisibleOutputSize,
                    snapshot.FlowStartY),
                blockStart + cluster.StartUtf16,
                blockStart + cluster.EndUtf16,
                cluster.Direction);
        }

        private static int ResolveHitBlock(TextBlockTextQuerySnapshot snapshot, Vector2 paragraphPoint, bool vertical)
        {
            var count = snapshot.BlockCount;
            if (count <= 0)
            {
                return -1;
            }

            if (!vertical && count > 8)
            {
                var coordinateY = paragraphPoint.y;
                var low = 0;
                var high = count;
                while (low < high)
                {
                    var mid = low + ((high - low) >> 1);
                    if (snapshot.BlockOffsets[mid].y <= coordinateY)
                    {
                        low = mid + 1;
                    }
                    else
                    {
                        high = mid;
                    }
                }

                var upper = low - 1;
                if (upper < 0)
                {
                    return 0;
                }

                var startCandidate = upper;
                var anchorY = snapshot.BlockOffsets[upper].y;
                while (startCandidate > 0 && snapshot.BlockOffsets[startCandidate - 1].y >= anchorY)
                {
                    --startCandidate;
                }
                if (startCandidate > 0)
                {
                    --startCandidate;
                }

                var endCandidate = Math.Min(count - 1, upper + 1);
                var bestHorizontal = -1;
                var bestHorizontalDistance = float.MaxValue;
                for (var block = startCandidate; block <= endCandidate; ++block)
                {
                    var min = snapshot.BlockOffsets[block].y;
                    var max = min + snapshot.Paragraphs[block].Height;
                    var distance = coordinateY < min
                        ? min - coordinateY
                        : coordinateY > max
                            ? coordinateY - max
                            : 0f;
                    if (distance < bestHorizontalDistance)
                    {
                        bestHorizontalDistance = distance;
                        bestHorizontal = block;
                        if (distance <= 0f)
                        {
                            break;
                        }
                    }
                }

                return bestHorizontal;
            }

            var best = -1;
            var bestDistance = float.MaxValue;
            for (var block = 0; block < count; ++block)
            {
                var paragraph = snapshot.Paragraphs[block];
                var offset = snapshot.BlockOffsets[block];
                float min;
                float max;
                float coordinate;
                if (vertical)
                {
                    min = offset.x;
                    max = offset.x + paragraph.LayoutMetrics.PhysicalSize.x;
                    coordinate = paragraphPoint.x;
                }
                else
                {
                    min = offset.y;
                    max = offset.y + paragraph.Height;
                    coordinate = paragraphPoint.y;
                }

                var distance = coordinate < min ? min - coordinate : coordinate > max ? coordinate - max : 0f;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = block;
                    if (distance <= 0f)
                    {
                        break;
                    }
                }
            }

            return best;
        }

        private bool TryLocalPointToOutput(Vector2 localPoint,
            TextBlockTextQuerySnapshot snapshot,
            out Vector2 outputPoint)
        {
            outputPoint = default;
            if (!float.IsFinite(localPoint.x) || !float.IsFinite(localPoint.y))
            {
                return false;
            }

            var rect = GetPixelAdjustedRect();
            var top = rect.yMax;
            var bottom = rect.yMin;
            if (flowModeActive)
            {
                var startY = float.IsFinite(snapshot.FlowStartY) ? snapshot.FlowStartY : flowVisibleStartY;
                var rangeHeight = Mathf.Max(0.0001f, snapshot.VisibleOutputSize.y);
                top = Mathf.Clamp(rect.yMax - startY, rect.yMin, rect.yMax);
                bottom = float.IsFinite(snapshot.FlowStartY)
                    ? Mathf.Clamp(top - rangeHeight, rect.yMin, rect.yMax)
                    : Mathf.Clamp(rect.yMax - flowVisibleEndY, rect.yMin, rect.yMax);
            }

            var visibleHeight = top - bottom;
            if (rect.width <= 0f || visibleHeight <= 0f)
            {
                return false;
            }

            var width = Mathf.Max(1f, snapshot.VisibleOutputSize.x);
            var height = Mathf.Max(1f, snapshot.VisibleOutputSize.y);
            outputPoint = new Vector2((localPoint.x - rect.xMin) / rect.width * width,
                (top - localPoint.y) / visibleHeight * height);
            return true;
        }
    }
}
