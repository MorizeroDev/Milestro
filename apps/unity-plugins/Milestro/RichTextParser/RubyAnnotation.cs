#nullable enable
using System;
using System.Collections.Generic;
using Milestro.Model;
using Milestro.Skia.TextLayout;
using UnityEngine;

namespace Milestro.RichTextParser
{
    public readonly struct RubyTextRun : IEquatable<RubyTextRun>
    {
        public RubyTextRun(
            string text,
            Color32? color = null,
            int? fontWeight = null,
            FontSlant? fontSlant = null)
        {
            Text = text ?? string.Empty;
            Color = color;
            FontWeight = fontWeight;
            FontSlant = fontSlant;
        }

        public string Text { get; }

        public Color32? Color { get; }

        public int? FontWeight { get; }

        public FontSlant? FontSlant { get; }

        public bool Equals(RubyTextRun other)
        {
            return string.Equals(Text, other.Text, StringComparison.Ordinal) &&
                   NullableColorsEqual(Color, other.Color) &&
                   FontWeight == other.FontWeight &&
                   FontSlant == other.FontSlant;
        }

        public override bool Equals(object? obj)
        {
            return obj is RubyTextRun other && Equals(other);
        }

        public override int GetHashCode()
        {
            var colorHash = Color.HasValue
                ? HashCode.Combine(Color.Value.r, Color.Value.g, Color.Value.b, Color.Value.a)
                : 0;
            return HashCode.Combine(Text, colorHash, FontWeight, FontSlant);
        }

        private static bool NullableColorsEqual(Color32? left, Color32? right)
        {
            if (left.HasValue != right.HasValue)
            {
                return false;
            }

            if (!left.HasValue)
            {
                return true;
            }

            var a = left.Value;
            var b = right!.Value;
            return a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
        }
    }

    public readonly struct RubyAnnotation
    {
        private static readonly IReadOnlyList<RubyTextRun> EmptyRuns = Array.Empty<RubyTextRun>();
        private readonly IReadOnlyList<RubyTextRun>? runs;

        public RubyAnnotation(int startUtf16, int endUtf16, string text, RubyStyle style)
            : this(startUtf16, endUtf16, text, style, null)
        {
        }

        public RubyAnnotation(
            int startUtf16,
            int endUtf16,
            string text,
            RubyStyle style,
            IReadOnlyList<RubyTextRun>? runs)
        {
            StartUtf16 = startUtf16;
            EndUtf16 = endUtf16;
            Text = text ?? string.Empty;
            Style = style;
            if (runs != null && runs.Count > 0)
            {
                this.runs = runs;
            }
            else if (!string.IsNullOrEmpty(Text))
            {
                this.runs = new[] { new RubyTextRun(Text) };
            }
            else
            {
                this.runs = EmptyRuns;
            }
        }

        public int StartUtf16 { get; }

        public int EndUtf16 { get; }

        public string Text { get; }

        public RubyStyle Style { get; }

        public IReadOnlyList<RubyTextRun> Runs => runs ?? EmptyRuns;
    }
}
