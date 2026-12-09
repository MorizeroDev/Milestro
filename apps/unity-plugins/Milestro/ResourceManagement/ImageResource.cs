using System;
using System.Collections.Generic;
using UnityEngine;

namespace Milestro.ResourceManagement
{
    public readonly struct ImageResource
    {
        public ImageResource(Sprite sprite,
            InlineResourceLength? suggestedWidth = null, InlineResourceLength? suggestedHeight = null,
            IReadOnlyList<Sprite>? frames = null)
        {
            if (!sprite) throw new ArgumentNullException(nameof(sprite));
            if (suggestedWidth.HasValue && suggestedWidth.Value.Value <= 0f)
                throw new ArgumentOutOfRangeException(nameof(suggestedWidth));
            if (suggestedHeight.HasValue && suggestedHeight.Value.Value <= 0f)
                throw new ArgumentOutOfRangeException(nameof(suggestedHeight));
            Sprite = sprite;
            IntrinsicSize = sprite.rect.size;
            SuggestedWidth = suggestedWidth;
            SuggestedHeight = suggestedHeight;
            Frames = frames;
        }

        public Sprite Sprite { get; }
        public Vector2 IntrinsicSize { get; }
        public InlineResourceLength? SuggestedWidth { get; }
        public InlineResourceLength? SuggestedHeight { get; }
        public IReadOnlyList<Sprite>? Frames { get; }

        public Sprite ResolveFrame(int frameIndex)
        {
            if (Frames == null || Frames.Count == 0)
            {
                return Sprite;
            }

            var clamped = Mathf.Clamp(frameIndex, 0, Frames.Count - 1);
            var candidate = Frames[clamped];
            return candidate ? candidate : Sprite;
        }
    }
}
