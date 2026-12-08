using System;
using Milestro.Model;
using UnityEngine;

namespace Milestro.Skia.TextLayout
{
    /// <summary>Vertical extent policy for <see cref="Paragraph.GetTextBoxesForRange"/>.</summary>
    public enum RectHeightStyle
    {
        /// <summary>Tight bounding box around the glyphs of the range.</summary>
        Tight = 0,

        /// <summary>Line-height box using the tallest run on the line.</summary>
        Max = 1,

        IncludeLineSpacingMiddle = 2,
        IncludeLineSpacingTop = 3,
        IncludeLineSpacingBottom = 4,

        /// <summary>Strut-based line box.</summary>
        Strut = 5,
    }

    /// <summary>Horizontal extent policy for <see cref="Paragraph.GetTextBoxesForRange"/>.</summary>
    public enum RectWidthStyle
    {
        Tight = 0,

        /// <summary>Extends boxes so that justified lines have no gaps between adjacent boxes.</summary>
        Max = 1,
    }

    public enum TextAffinity
    {
        Upstream = 0,
        Downstream = 1,
    }

    /// <summary>
    /// One physical rectangle covering part of a logical range. A logical range that spans mixed LTR/RTL text
    /// or several lines produces several, possibly non-adjacent, boxes.
    /// </summary>
    public readonly struct ParagraphTextBox
    {
        public ParagraphTextBox(Rect rect, TextDirection direction)
        {
            Rect = rect;
            Direction = direction;
        }

        /// <summary>Paragraph-local rectangle, +y down.</summary>
        public Rect Rect { get; }

        public TextDirection Direction { get; }
    }

    /// <summary>A Unicode grapheme cluster and its layout bounds. Offsets are UTF-16 code units.</summary>
    public readonly struct ParagraphGraphemeCluster
    {
        public ParagraphGraphemeCluster(Rect bounds,
            int startUtf16,
            int endUtf16,
            TextDirection direction,
            bool isEllipsis)
        {
            Bounds = bounds;
            StartUtf16 = startUtf16;
            EndUtf16 = endUtf16;
            Direction = direction;
            IsEllipsis = isEllipsis;
        }

        public Rect Bounds { get; }

        /// <summary>Inclusive start of the cluster in the paragraph text.</summary>
        public int StartUtf16 { get; }

        /// <summary>Exclusive end of the cluster in the paragraph text.</summary>
        public int EndUtf16 { get; }

        public TextDirection Direction { get; }

        /// <summary>True when the cluster belongs to the synthesized overflow ellipsis.</summary>
        public bool IsEllipsis { get; }
    }

    /// <summary>
    /// Result of <see cref="Paragraph.TryHitTestPoint"/>. The grapheme cluster is always the one nearest to the
    /// point; <see cref="IsExactHit"/> tells whether the point lies inside its bounds.
    /// </summary>
    public readonly struct ParagraphHitTestResult
    {
        public ParagraphHitTestResult(bool isExactHit,
            ParagraphGraphemeCluster cluster,
            int caretOffsetUtf16,
            TextAffinity affinity)
        {
            IsExactHit = isExactHit;
            Cluster = cluster;
            CaretOffsetUtf16 = caretOffsetUtf16;
            Affinity = affinity;
        }

        public bool IsExactHit { get; }

        public ParagraphGraphemeCluster Cluster { get; }

        /// <summary>UTF-16 caret offset (insertion point) closest to the point.</summary>
        public int CaretOffsetUtf16 { get; }

        public TextAffinity Affinity { get; }
    }

    /// <summary>
    /// A laid-out line (horizontal text) or column (vertical-rl text). Values describe the layout at the time the
    /// snapshot was taken.
    /// </summary>
    public readonly struct ParagraphLineMetrics
    {
        public ParagraphLineMetrics(int lineNumber,
            bool hardBreak,
            Rect bounds,
            float baseline,
            float ascent,
            float descent,
            int startUtf16,
            int endUtf16,
            int endExcludingWhitespaceUtf16,
            int endIncludingNewlineUtf16)
        {
            LineNumber = lineNumber;
            HardBreak = hardBreak;
            Bounds = bounds;
            Baseline = baseline;
            Ascent = ascent;
            Descent = descent;
            StartUtf16 = startUtf16;
            EndUtf16 = endUtf16;
            EndExcludingWhitespaceUtf16 = endExcludingWhitespaceUtf16;
            EndIncludingNewlineUtf16 = endIncludingNewlineUtf16;
        }

        public int LineNumber { get; }
        public bool HardBreak { get; }

        /// <summary>Paragraph-local physical bounds of the line or column.</summary>
        public Rect Bounds { get; }

        /// <summary>
        /// Horizontal text: baseline y. Vertical text: the physical x of the column's central baseline.
        /// </summary>
        public float Baseline { get; }

        /// <summary>Distance from the baseline to the top of the line. Zero for vertical columns.</summary>
        public float Ascent { get; }

        /// <summary>Distance from the baseline to the bottom of the line. Zero for vertical columns.</summary>
        public float Descent { get; }

        public int StartUtf16 { get; }
        public int EndUtf16 { get; }
        public int EndExcludingWhitespaceUtf16 { get; }
        public int EndIncludingNewlineUtf16 { get; }
    }
}
