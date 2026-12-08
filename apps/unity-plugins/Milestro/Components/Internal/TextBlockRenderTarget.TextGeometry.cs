using System;
using UnityEngine;

namespace Milestro.Components.Internal
{
    internal sealed partial class TextBlockRenderTarget
    {
        private bool hasPaintGeometry;
        private Vector2 lastPaintPosition;
        private Rect lastClipRect;
        private Vector2Int lastVisibleOutputSize;
        private float lastVisualScrollOffsetX;
        private float lastFlowStartY = float.NaN;

        private void CapturePaintGeometry(Vector2 paintPosition,
            Rect clipRect,
            Vector2Int visibleOutputSize,
            float visualScrollOffsetX,
            float flowStartY)
        {
            hasPaintGeometry = true;
            lastPaintPosition = paintPosition;
            lastClipRect = clipRect;
            lastVisibleOutputSize = visibleOutputSize;
            lastVisualScrollOffsetX = visualScrollOffsetX;
            lastFlowStartY = flowStartY;
        }

        public bool TryGetTextQuerySnapshot(out TextBlockTextQuerySnapshot snapshot)
        {
            snapshot = default;
            if (!hasPaintGeometry || layoutChanged || paragraphs.Count == 0 || !hasContentSnapshot ||
                blockStartsUtf16.Count != paragraphs.Count || blockPlainTexts.Count != paragraphs.Count)
            {
                return false;
            }

            var count = paragraphs.Count;
            var starts = new int[count];
            var lengths = new int[count];
            var offsets = new Vector2[count];
            for (var index = 0; index < count; ++index)
            {
                starts[index] = blockStartsUtf16[index];
                lengths[index] = blockPlainTexts[index].Length;
                if (verticalLayoutActive)
                {
                    if (!hasVerticalLayoutMetrics || index >= verticalLayoutMetrics.FrameOffsets.Count)
                    {
                        return false;
                    }

                    offsets[index] = verticalLayoutMetrics.FrameOffsets[index];
                }
                else
                {
                    offsets[index] = ResolveElementFrameOffset(index, lastVisualScrollOffsetX);
                }
            }

            snapshot = new TextBlockTextQuerySnapshot(contentSnapshot.PlainText,
                paragraphs.ToArray(),
                starts,
                lengths,
                offsets,
                lastPaintPosition,
                lastClipRect,
                lastVisibleOutputSize,
                fitScale,
                lastFlowStartY);
            return true;
        }
    }
}
