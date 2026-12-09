#nullable enable
using Milestro.Model;
using Milestro.Skia.TextLayout;

namespace Milestro.RichTextParser
{
    public class ParagraphStyleState
    {
        public TextAlign? TextAlign { get; set; } = null;

        public TextDirection? TextDirection { get; set; } = null;

        public TextIndent? TextIndent { get; set; } = null;

        public float? TextIndentEm { get; set; } = null;

        public MarginValue? Width { get; set; }

        /// <summary>
        /// CSS <c>text-autospace</c> override for this block; null inherits the component setting.
        /// </summary>
        public TextAutospace? TextAutospace { get; set; } = null;

        /// <summary>
        /// CSS <c>hyphens</c> override: <c>manual</c>/<c>auto</c> draw a hyphen at U+00AD soft hyphen
        /// breaks, <c>none</c> does not. Null inherits the component setting.
        /// </summary>
        public bool? RenderSoftHyphens { get; set; } = null;

        public TextBoxTrim? TextBoxTrim { get; set; } = null;

        public TextOverEdge? TextOverEdge { get; set; } = null;

        public TextUnderEdge? TextUnderEdge { get; set; } = null;

        public LeadingDistribution? LeadingDistribution { get; set; } = null;

        public EllipsisPosition? EllipsisPosition { get; set; } = null;

        public float? EllipsisMiddleRatio { get; set; } = null;

        public WordBreak? WordBreak { get; set; } = null;

        public LineBreakStrictness? LineBreakStrictness { get; set; } = null;

        public TextWrapMode? TextWrapMode { get; set; } = null;

        public HangingPunctuation? HangingPunctuation { get; set; } = null;

        internal float? TextIndentFontSize { get; set; }

        internal float TextIndentFontSizeScale { get; set; } = 1f;

        /// <summary>
        /// Block top margin applied when the payload stacks multiple paragraphs.
        /// Adjacent vertical block margins collapse: the larger one wins.
        /// </summary>
        public MarginValue MarginTop { get; set; } = new MarginValue();

        /// <summary>
        /// Block right margin. In vertical-rl layout this is the margin before the block.
        /// </summary>
        public MarginValue MarginRight { get; set; } = new MarginValue();

        /// <summary>
        /// Block bottom margin applied when the payload stacks multiple paragraphs.
        /// Adjacent vertical block margins collapse: the larger one wins.
        /// </summary>
        public MarginValue MarginBottom { get; set; } = new MarginValue();

        /// <summary>
        /// Block left margin. In vertical-rl layout this is the margin after the block.
        /// </summary>
        public MarginValue MarginLeft { get; set; } = new MarginValue();

        public ParagraphStyleState Clone()
        {
            var clone = new ParagraphStyleState();
            clone.CopyFrom(this);
            return clone;
        }

        internal void CopyFrom(ParagraphStyleState source, TextStyleState? textStyle = null)
        {
            TextAlign = source.TextAlign;
            TextDirection = source.TextDirection;
            TextIndent = source.TextIndent;
            TextIndentEm = source.TextIndentEm;
            TextIndentFontSize = textStyle != null ? textStyle.FontSize : source.TextIndentFontSize;
            TextIndentFontSizeScale = textStyle != null ? (textStyle.FontSizeScale ?? 1f) : source.TextIndentFontSizeScale;
            Width = source.Width;
            TextAutospace = source.TextAutospace;
            RenderSoftHyphens = source.RenderSoftHyphens;
            TextBoxTrim = source.TextBoxTrim;
            TextOverEdge = source.TextOverEdge;
            TextUnderEdge = source.TextUnderEdge;
            LeadingDistribution = source.LeadingDistribution;
            EllipsisPosition = source.EllipsisPosition;
            EllipsisMiddleRatio = source.EllipsisMiddleRatio;
            WordBreak = source.WordBreak;
            LineBreakStrictness = source.LineBreakStrictness;
            TextWrapMode = source.TextWrapMode;
            HangingPunctuation = source.HangingPunctuation;
            MarginTop = source.MarginTop;
            MarginRight = source.MarginRight;
            MarginBottom = source.MarginBottom;
            MarginLeft = source.MarginLeft;
        }

        internal void InheritDefaultsFrom(ParagraphStyleState root)
        {
            TextAlign ??= root.TextAlign;
            TextDirection ??= root.TextDirection;
            if (!TextIndent.HasValue && !TextIndentEm.HasValue &&
                (root.TextIndent.HasValue || root.TextIndentEm.HasValue))
            {
                TextIndent = root.TextIndent;
                TextIndentEm = root.TextIndentEm;
                TextIndentFontSize = root.TextIndentFontSize;
                TextIndentFontSizeScale = root.TextIndentFontSizeScale;
            }

            Width ??= root.Width;
            TextAutospace ??= root.TextAutospace;
            RenderSoftHyphens ??= root.RenderSoftHyphens;
            TextBoxTrim ??= root.TextBoxTrim;
            TextOverEdge ??= root.TextOverEdge;
            TextUnderEdge ??= root.TextUnderEdge;
            LeadingDistribution ??= root.LeadingDistribution;
            EllipsisPosition ??= root.EllipsisPosition;
            EllipsisMiddleRatio ??= root.EllipsisMiddleRatio;
            WordBreak ??= root.WordBreak;
            LineBreakStrictness ??= root.LineBreakStrictness;
            TextWrapMode ??= root.TextWrapMode;
            HangingPunctuation ??= root.HangingPunctuation;
        }
    }
}
