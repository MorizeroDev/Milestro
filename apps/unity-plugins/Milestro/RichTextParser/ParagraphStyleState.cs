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
    }
}
