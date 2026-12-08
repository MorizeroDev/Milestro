using System;
using Milestro.Util;

namespace Milestro.Components.Internal
{
    internal readonly struct TextBlockHorizontalScrollState
    {
        private TextBlockHorizontalScrollState(float scrollX,
            float defaultAnchor,
            bool hasLayout,
            bool followsDefaultAnchor)
        {
            ScrollX = scrollX;
            DefaultAnchor = defaultAnchor;
            HasLayout = hasLayout;
            FollowsDefaultAnchor = followsDefaultAnchor;
        }

        internal float ScrollX { get; }
        internal float DefaultAnchor { get; }
        internal bool HasLayout { get; }
        internal bool FollowsDefaultAnchor { get; }

        internal TextBlockHorizontalScrollState WithUserRequest(float requestedScrollX)
        {
            requestedScrollX = SanitizeOffset(requestedScrollX);
            return new TextBlockHorizontalScrollState(requestedScrollX,
                DefaultAnchor,
                HasLayout,
                HasLayout && OffsetsEqual(requestedScrollX, DefaultAnchor));
        }

        internal TextBlockHorizontalScrollState Resolve(TextBlockNoWrapHorizontalLayout layout,
            TextBlockHorizontalScrollRequest request)
        {
            var requestedScrollX = request.HasValue ? SanitizeOffset(request.Value) : ScrollX;
            var followsDefault = !HasLayout || FollowsDefaultAnchor;
            if (request.HasValue && HasLayout && !OffsetsEqual(requestedScrollX, ScrollX))
            {
                followsDefault = OffsetsEqual(requestedScrollX, DefaultAnchor);
            }

            var nextScrollX = followsDefault ? layout.InitialScrollX : requestedScrollX;
            nextScrollX = Math.Min(layout.MaxScrollX, SanitizeOffset(nextScrollX));
            return new TextBlockHorizontalScrollState(nextScrollX,
                layout.InitialScrollX,
                true,
                followsDefault);
        }

        internal TextBlockHorizontalScrollState ResolveVertical(float maxScrollX,
            TextBlockHorizontalScrollRequest request)
        {
            var requestedScrollX = request.HasValue ? SanitizeOffset(request.Value) : ScrollX;
            var followsDefault = !HasLayout || FollowsDefaultAnchor;
            if (request.HasValue && HasLayout && !OffsetsEqual(requestedScrollX, ScrollX))
            {
                followsDefault = OffsetsEqual(requestedScrollX, 0f);
            }

            var nextScrollX = followsDefault ? 0f : requestedScrollX;
            nextScrollX = Math.Min(SanitizeOffset(maxScrollX), SanitizeOffset(nextScrollX));
            return new TextBlockHorizontalScrollState(nextScrollX,
                0f,
                true,
                followsDefault);
        }

        private static float SanitizeOffset(float value)
        {
            return FloatUtil.IsFinite(value) ? Math.Max(0f, value) : 0f;
        }

        internal static bool OffsetsEqual(float a, float b)
        {
            return Math.Abs(a - b) <= 0.0001f;
        }
    }
}
