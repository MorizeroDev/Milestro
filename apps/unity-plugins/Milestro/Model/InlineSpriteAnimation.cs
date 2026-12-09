using System;
using System.Globalization;

namespace Milestro.Model
{
    /// <summary>
    /// Frame-sequence playback settings for animated inline <c>&lt;sprite&gt;</c> elements.
    /// </summary>
    public readonly struct InlineSpriteAnimation : IEquatable<InlineSpriteAnimation>
    {
        public InlineSpriteAnimation(int startFrame, int endFrame, float framesPerSecond, int columns = 0, int rows = 0, bool loop = true)
        {
            StartFrame = startFrame < 0 ? 0 : startFrame;
            EndFrame = endFrame < StartFrame ? StartFrame : endFrame;
            FramesPerSecond = float.IsFinite(framesPerSecond) && framesPerSecond > 0f ? framesPerSecond : 0f;
            Columns = columns > 0 ? columns : 0;
            Rows = rows > 0 ? rows : 0;
            Loop = loop;
        }

        public int StartFrame { get; }
        public int EndFrame { get; }
        public float FramesPerSecond { get; }
        public int Columns { get; }
        public int Rows { get; }
        public bool Loop { get; }
        public int FrameCount => EndFrame - StartFrame + 1;
        public bool IsAnimated => FramesPerSecond > 0f && EndFrame > StartFrame;

        public int EvaluateFrame(float timeSeconds)
        {
            if (!IsAnimated || !float.IsFinite(timeSeconds) || timeSeconds <= 0f)
            {
                return StartFrame;
            }

            var step = (int)MathF.Floor(timeSeconds * FramesPerSecond);
            var count = FrameCount;
            if (count <= 1)
            {
                return StartFrame;
            }

            if (Loop)
            {
                var offset = step % count;
                if (offset < 0)
                {
                    offset += count;
                }
                return StartFrame + offset;
            }

            return step >= count - 1 ? EndFrame : StartFrame + step;
        }

        /// <summary>
        /// Parses <c>"start,end,fps"</c> (e.g. <c>"0,7,12"</c>).
        /// </summary>
        public static bool TryParse(string? spec, out InlineSpriteAnimation animation, int columns = 0, int rows = 0, bool loop = true)
        {
            animation = default;
            if (string.IsNullOrWhiteSpace(spec))
            {
                return false;
            }

            var parts = spec!.Split(',');
            if (parts.Length != 3)
            {
                return false;
            }

            if (!int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var start) ||
                !int.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var end) ||
                !float.TryParse(parts[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var fps) ||
                start < 0 || end < start || !float.IsFinite(fps) || fps <= 0f)
            {
                return false;
            }

            animation = new InlineSpriteAnimation(start, end, fps, columns, rows, loop);
            return true;
        }

        public bool Equals(InlineSpriteAnimation other)
        {
            return StartFrame == other.StartFrame &&
                   EndFrame == other.EndFrame &&
                   FramesPerSecond.Equals(other.FramesPerSecond) &&
                   Columns == other.Columns &&
                   Rows == other.Rows &&
                   Loop == other.Loop;
        }

        public override bool Equals(object? obj) => obj is InlineSpriteAnimation other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(StartFrame, EndFrame, FramesPerSecond, Columns, Rows, Loop);
    }
}
