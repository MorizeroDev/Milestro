#nullable enable
using System;

namespace Milestro.RichTextParser
{
    public enum NarrativeEventKind
    {
        Wait = 0,
        Speed = 1,
        Event = 2,
    }

    public readonly struct NarrativeTimelineEvent : IEquatable<NarrativeTimelineEvent>
    {
        public NarrativeTimelineEvent(
            NarrativeEventKind kind,
            int utf16Offset,
            float value = 0f,
            string id = "",
            string? argument = null)
        {
            if (utf16Offset < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(utf16Offset), "UTF-16 offset must be non-negative.");
            }

            Kind = kind;
            Utf16Offset = utf16Offset;
            Value = value;
            Id = id ?? string.Empty;
            Argument = argument;
        }

        public NarrativeEventKind Kind { get; }

        public int Utf16Offset { get; }

        public float Value { get; }

        public string Id { get; }

        public string? Argument { get; }

        public static NarrativeTimelineEvent CreateWait(int utf16Offset, float seconds)
        {
            return new NarrativeTimelineEvent(NarrativeEventKind.Wait, utf16Offset, seconds);
        }

        public static NarrativeTimelineEvent CreateSpeed(int utf16Offset, float rate)
        {
            return new NarrativeTimelineEvent(NarrativeEventKind.Speed, utf16Offset, rate);
        }

        public static NarrativeTimelineEvent CreateEvent(int utf16Offset, string id, string? argument = null)
        {
            return new NarrativeTimelineEvent(NarrativeEventKind.Event, utf16Offset, 0f, id, argument);
        }

        internal NarrativeTimelineEvent WithUtf16Offset(int utf16Offset)
        {
            return new NarrativeTimelineEvent(Kind, utf16Offset, Value, Id, Argument);
        }

        public bool Equals(NarrativeTimelineEvent other)
        {
            return Kind == other.Kind &&
                   Utf16Offset == other.Utf16Offset &&
                   Value.Equals(other.Value) &&
                   string.Equals(Id, other.Id, StringComparison.Ordinal) &&
                   string.Equals(Argument, other.Argument, StringComparison.Ordinal);
        }

        public override bool Equals(object? obj)
        {
            return obj is NarrativeTimelineEvent other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine((int)Kind, Utf16Offset, Value, Id, Argument);
        }
    }
}
