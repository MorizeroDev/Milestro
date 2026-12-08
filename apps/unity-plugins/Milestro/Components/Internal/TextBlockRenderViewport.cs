using System;
using UnityEngine;

namespace Milestro.Components.Internal
{
    internal readonly struct TextBlockRenderViewport
    {
        private TextBlockRenderViewport(Vector2Int layoutSizePixels,
            Vector2Int outputSizePixels,
            Vector2Int visibleOutputSizePixels,
            TextBlockHorizontalScrollState horizontalScrollState,
            TextBlockHorizontalScrollRequest horizontalScrollRequest,
            float requestedScrollY,
            Vector2 visualScrollOffset,
            bool drawOutput,
            bool sliceOutput,
            bool useScreenSpaceRasterization,
            float desiredRasterScale)
        {
            LayoutSizePixels = layoutSizePixels;
            OutputSizePixels = outputSizePixels;
            VisibleOutputSizePixels = visibleOutputSizePixels;
            HorizontalScrollState = horizontalScrollState;
            HorizontalScrollRequest = horizontalScrollRequest;
            RequestedScrollY = requestedScrollY;
            VisualScrollOffset = visualScrollOffset;
            DrawOutput = drawOutput;
            SliceOutput = sliceOutput;
            UseScreenSpaceRasterization = useScreenSpaceRasterization;
            DesiredRasterScale = desiredRasterScale;
        }

        public Vector2Int LayoutSizePixels { get; }
        public Vector2Int OutputSizePixels { get; }
        public Vector2Int VisibleOutputSizePixels { get; }
        public TextBlockHorizontalScrollState HorizontalScrollState { get; }
        public TextBlockHorizontalScrollRequest HorizontalScrollRequest { get; }
        public bool HasHorizontalScrollRequest => HorizontalScrollRequest.HasValue;
        public float RequestedScrollY { get; }
        public Vector2 VisualScrollOffset { get; }
        public bool DrawOutput { get; }
        public bool SliceOutput { get; }
        public bool UseScreenSpaceRasterization { get; }
        public float DesiredRasterScale { get; }

        public static TextBlockRenderViewport Fixed(Vector2Int sizePixels,
            TextBlockHorizontalScrollState horizontalScrollState,
            Vector2 scrollOffset,
            Vector2 visualScrollOffset)
        {
            return new TextBlockRenderViewport(sizePixels,
                sizePixels,
                sizePixels,
                horizontalScrollState,
                TextBlockHorizontalScrollRequest.FromValue(scrollOffset.x),
                scrollOffset.y,
                visualScrollOffset,
                true,
                false,
                false,
                1f);
        }

        public static TextBlockRenderViewport Invisible(Vector2Int layoutSizePixels,
            TextBlockHorizontalScrollState horizontalScrollState)
        {
            return new TextBlockRenderViewport(layoutSizePixels,
                Vector2Int.one,
                Vector2Int.one,
                horizontalScrollState,
                TextBlockHorizontalScrollRequest.None,
                0f,
                Vector2.zero,
                false,
                true,
                false,
                1f);
        }

        public static TextBlockRenderViewport FlowSlice(Vector2Int layoutSizePixels,
            Vector2Int outputSizePixels,
            Vector2Int visibleOutputSizePixels,
            TextBlockHorizontalScrollState horizontalScrollState,
            float localStartY)
        {
            return new TextBlockRenderViewport(layoutSizePixels,
                outputSizePixels,
                visibleOutputSizePixels,
                horizontalScrollState,
                TextBlockHorizontalScrollRequest.None,
                localStartY,
                Vector2.zero,
                true,
                true,
                false,
                1f);
        }

        internal TextBlockRenderViewport WithScreenSpaceRasterization(float desiredRasterScale)
        {
            return new TextBlockRenderViewport(LayoutSizePixels,
                OutputSizePixels,
                VisibleOutputSizePixels,
                HorizontalScrollState,
                HorizontalScrollRequest,
                RequestedScrollY,
                VisualScrollOffset,
                DrawOutput,
                SliceOutput,
                true,
                desiredRasterScale);
        }

        internal TextBlockHorizontalScrollState ResolveHorizontalScroll(TextBlockNoWrapHorizontalLayout layout)
        {
            return HorizontalScrollState.Resolve(layout, HorizontalScrollRequest);
        }

        internal bool Matches(TextBlockRenderViewport other)
        {
            return LayoutSizePixels == other.LayoutSizePixels &&
                   OutputSizePixels == other.OutputSizePixels &&
                   VisibleOutputSizePixels == other.VisibleOutputSizePixels &&
                   TextBlockHorizontalScrollState.OffsetsEqual(HorizontalScrollState.ScrollX,
                       other.HorizontalScrollState.ScrollX) &&
                   TextBlockHorizontalScrollState.OffsetsEqual(HorizontalScrollState.DefaultAnchor,
                       other.HorizontalScrollState.DefaultAnchor) &&
                   HorizontalScrollState.HasLayout == other.HorizontalScrollState.HasLayout &&
                   HorizontalScrollState.FollowsDefaultAnchor == other.HorizontalScrollState.FollowsDefaultAnchor &&
                   HorizontalScrollRequest.HasValue == other.HorizontalScrollRequest.HasValue &&
                   TextBlockHorizontalScrollState.OffsetsEqual(HorizontalScrollRequest.Value,
                       other.HorizontalScrollRequest.Value) &&
                   TextBlockHorizontalScrollState.OffsetsEqual(RequestedScrollY, other.RequestedScrollY) &&
                   TextBlockHorizontalScrollState.OffsetsEqual(VisualScrollOffset.x, other.VisualScrollOffset.x) &&
                   TextBlockHorizontalScrollState.OffsetsEqual(VisualScrollOffset.y, other.VisualScrollOffset.y) &&
                   DrawOutput == other.DrawOutput &&
                   SliceOutput == other.SliceOutput &&
                   UseScreenSpaceRasterization == other.UseScreenSpaceRasterization &&
                   BitConverter.SingleToInt32Bits(DesiredRasterScale) ==
                   BitConverter.SingleToInt32Bits(other.DesiredRasterScale);
        }
    }
}
