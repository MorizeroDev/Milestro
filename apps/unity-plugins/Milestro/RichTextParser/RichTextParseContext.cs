#nullable enable
using System.Collections.Generic;

namespace Milestro.RichTextParser
{
    /// <summary>
    /// Per-parse inputs shared by all <see cref="IRichTextParser"/> implementations.
    /// </summary>
    public sealed class RichTextParseContext
    {
        public RichTextParseContext(bool allowViewportBlockMargins = false,
            ICollection<string>? issues = null,
            string locale = "en")
        {
            AllowViewportBlockMargins = allowViewportBlockMargins;
            Issues = issues;
            Locale = locale ?? "en";
        }

        /// <summary>
        /// Whether viewport-relative block margin units (vw/vh) are allowed. Vertical
        /// layouts can resolve them against the viewport; other layouts reject them.
        /// Parsers without viewport-relative units may ignore this flag.
        /// </summary>
        public bool AllowViewportBlockMargins { get; }

        /// <summary>
        /// Optional sink for non-fatal parse diagnostics, in source order.
        /// </summary>
        public ICollection<string>? Issues { get; }

        public string Locale { get; }

        /// <summary>
        /// Optional stylesheet for resolving tag and <c>class="..."</c> / <c>&lt;style&gt;</c> rules.
        /// Falls back to <see cref="Configuration.RichTextConfiguration.DefaultStyleSheet"/> when null.
        /// </summary>
        public MilestroStyleSheet? StyleSheet { get; set; }

        /// <summary>
        /// Optional per-parse custom XML tag handlers consulted before <see cref="RichTextTagRegistry"/>.
        /// </summary>
        public IReadOnlyList<IXmlTagHandler>? CustomTagHandlers { get; set; }

        /// <summary>
        /// Optional post-parse tagless range rules applied to the resulting <see cref="ParagraphPayload"/>.
        /// Falls back to <see cref="Configuration.RichTextConfiguration.DefaultRangeRules"/> when null.
        /// </summary>
        public IReadOnlyList<ITextRangeRule>? RangeRules { get; set; }
    }
}
