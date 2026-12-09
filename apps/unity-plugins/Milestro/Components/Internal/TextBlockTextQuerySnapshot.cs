using System.Collections.Generic;
using Milestro.Skia.TextLayout;
using UnityEngine;

namespace Milestro.Components.Internal
{
    /// <summary>
    /// Read-only description of the most recent TextBlock layout, sufficient to map between plain-text
    /// UTF-16 offsets and TextBlock-local geometry. Valid only until the next layout change.
    /// </summary>
    internal readonly struct TextBlockTextQuerySnapshot
    {
        internal TextBlockTextQuerySnapshot(string plainText,
            IReadOnlyList<Paragraph> paragraphs,
            int[] blockStartsUtf16,
            int[] blockLengthsUtf16,
            Vector2[] blockOffsets,
            Vector2 paintPosition,
            Rect clipRect,
            Vector2Int visibleOutputSize,
            float fitScale,
            float flowStartY)
        {
            PlainText = plainText;
            Paragraphs = paragraphs;
            BlockStartsUtf16 = blockStartsUtf16;
            BlockLengthsUtf16 = blockLengthsUtf16;
            BlockOffsets = blockOffsets;
            PaintPosition = paintPosition;
            ClipRect = clipRect;
            VisibleOutputSize = visibleOutputSize;
            FitScale = fitScale > 0f && float.IsFinite(fitScale) ? fitScale : 1f;
            FlowStartY = flowStartY;
        }

        internal string PlainText { get; }
        internal IReadOnlyList<Paragraph> Paragraphs { get; }
        internal int[] BlockStartsUtf16 { get; }
        internal int[] BlockLengthsUtf16 { get; }

        /// <summary>Unscaled offset of each paragraph block's origin from the stacked-content origin.</summary>
        internal Vector2[] BlockOffsets { get; }

        internal Vector2 PaintPosition { get; }
        internal Rect ClipRect { get; }
        internal Vector2Int VisibleOutputSize { get; }
        internal float FitScale { get; }
        internal float FlowStartY { get; }

        internal int BlockCount => Paragraphs?.Count ?? 0;

        /// <summary>Block whose plain-text span contains the offset (the last block for the end-of-text offset).</summary>
        internal bool TryFindBlock(int utf16, out int blockIndex)
        {
            blockIndex = -1;
            var count = BlockCount;
            if (utf16 < 0 || count == 0)
            {
                return false;
            }

            var lastEnd = BlockStartsUtf16[count - 1] + BlockLengthsUtf16[count - 1];
            if (utf16 > lastEnd)
            {
                return false;
            }

            // Binary-search first index where end > utf16 (ends are non-decreasing in document order).
            var low = 0;
            var high = count;
            while (low < high)
            {
                var mid = low + ((high - low) >> 1);
                var end = BlockStartsUtf16[mid] + BlockLengthsUtf16[mid];
                if (end <= utf16)
                {
                    low = mid + 1;
                }
                else
                {
                    high = mid;
                }
            }

            if (low < count)
            {
                blockIndex = low;
                return true;
            }

            if (utf16 == lastEnd)
            {
                blockIndex = count - 1;
                return true;
            }

            return false;
        }
    }
}
