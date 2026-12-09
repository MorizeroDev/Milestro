#nullable enable
using System;
using System.Collections.Generic;
using Milestro.Model;
using Milestro.Skia;
using UnityEngine;

namespace Milestro.RichText.Markdown
{
    /// <summary>
    /// Configurable styling options for <see cref="MarkdownRichTextParser"/>.
    /// </summary>
    public sealed class MarkdownStyleOptions
    {
        public const string DefaultMonospaceFontFamilyKeyword = "monospace";
        public const string DefaultCheckedTaskPrefix = "☑ ";
        public const string DefaultUncheckedTaskPrefix = "☐ ";
        public const string DefaultThematicBreakText = "────────────────────────";

        private static readonly IReadOnlyList<FontFamilyToken> DefaultCodeFontFamilyList =
            Array.AsReadOnly(new[] { FontFamilyToken.Bare(DefaultMonospaceFontFamilyKeyword) });

        private IReadOnlyList<FontFamilyToken> codeFontFamilies = DefaultCodeFontFamilyList;
        private string checkedTaskPrefix = DefaultCheckedTaskPrefix;
        private string uncheckedTaskPrefix = DefaultUncheckedTaskPrefix;
        private string thematicBreakText = DefaultThematicBreakText;

        /// <summary>
        /// Ordered font family tokens applied to inline code and fenced/indented code blocks.
        /// Defaults to the generic CSS <c>monospace</c> keyword token.
        /// </summary>
        public IReadOnlyList<FontFamilyToken> CodeFontFamilies
        {
            get => codeFontFamilies;
            set => codeFontFamilies = value ?? Array.Empty<FontFamilyToken>();
        }

        /// <summary>
        /// Convenience single-family accessor for <see cref="CodeFontFamilies"/>.
        /// Setting a non-empty value replaces <see cref="CodeFontFamilies"/> with the parsed family token.
        /// </summary>
        public string MonospaceFontFamilyKeyword
        {
            get => codeFontFamilies.Count > 0 ? codeFontFamilies[0].Value : "";
            set => codeFontFamilies = string.IsNullOrWhiteSpace(value)
                ? Array.Empty<FontFamilyToken>()
                : Array.AsReadOnly(new[] { FontFamilyParser.ParseFontFamilyToken(value) });
        }

        /// <summary>
        /// Optional background tint applied to inline code spans (<c>`code`</c>).
        /// </summary>
        public Color32? InlineCodeBackgroundColor { get; set; } = new Color32(128, 128, 128, 42);

        /// <summary>
        /// Optional background tint applied to fenced and indented code blocks.
        /// </summary>
        public Color32? CodeBlockBackgroundColor { get; set; } = new Color32(128, 128, 128, 32);

        /// <summary>
        /// Relative font-size multiplier applied to inline code and code blocks.
        /// </summary>
        public float CodeFontSizeScale { get; set; } = 0.92f;

        /// <summary>
        /// Prefix rendered in place of the list bullet for checked task items (<c>- [x]</c>).
        /// </summary>
        public string CheckedTaskPrefix
        {
            get => checkedTaskPrefix;
            set => checkedTaskPrefix = value ?? "";
        }

        /// <summary>
        /// Prefix rendered in place of the list bullet for unchecked task items (<c>- [ ]</c>).
        /// </summary>
        public string UncheckedTaskPrefix
        {
            get => uncheckedTaskPrefix;
            set => uncheckedTaskPrefix = value ?? "";
        }

        /// <summary>
        /// Optional foreground color applied to <see cref="CheckedTaskPrefix"/>.
        /// </summary>
        public Color32? CheckedTaskColor { get; set; }

        /// <summary>
        /// Optional foreground color applied to <see cref="UncheckedTaskPrefix"/>.
        /// </summary>
        public Color32? UncheckedTaskColor { get; set; }

        /// <summary>
        /// Whether completed task list items (<c>- [x]</c>) apply strikethrough decoration to their content.
        /// </summary>
        public bool StrikethroughCompletedTasks { get; set; }

        /// <summary>
        /// Rule glyph string rendered for Markdown thematic breaks (<c>---</c>, <c>***</c>, <c>___</c>).
        /// </summary>
        public string ThematicBreakText
        {
            get => thematicBreakText;
            set => thematicBreakText = value ?? "";
        }

        /// <summary>
        /// Optional foreground color applied to <see cref="ThematicBreakText"/>.
        /// </summary>
        public Color32? ThematicBreakColor { get; set; } = new Color32(128, 128, 128, 128);

        /// <summary>
        /// Top block margin applied to thematic break blocks.
        /// </summary>
        public MarginValue ThematicBreakMarginTop { get; set; } =
            new MarginValue { Value = 0.5f, Unit = MarginUnit.Em };

        /// <summary>
        /// Bottom block margin applied to thematic break blocks.
        /// </summary>
        public MarginValue ThematicBreakMarginBottom { get; set; } =
            new MarginValue { Value = 0.5f, Unit = MarginUnit.Em };

        /// <summary>
        /// Optional text-transform applied to heading blocks (<c>#</c>–<c>######</c>), resolved using
        /// the parse context locale.
        /// </summary>
        public TextTransform HeadingTextTransform { get; set; } = TextTransform.None;

        /// <summary>
        /// Creates an independent copy of these style options.
        /// </summary>
        public MarkdownStyleOptions Clone()
        {
            var copy = new FontFamilyToken[codeFontFamilies.Count];
            for (var i = 0; i < codeFontFamilies.Count; i++)
            {
                copy[i] = codeFontFamilies[i];
            }

            return new MarkdownStyleOptions
            {
                codeFontFamilies = Array.AsReadOnly(copy),
                InlineCodeBackgroundColor = InlineCodeBackgroundColor,
                CodeBlockBackgroundColor = CodeBlockBackgroundColor,
                CodeFontSizeScale = CodeFontSizeScale,
                checkedTaskPrefix = checkedTaskPrefix,
                uncheckedTaskPrefix = uncheckedTaskPrefix,
                CheckedTaskColor = CheckedTaskColor,
                UncheckedTaskColor = UncheckedTaskColor,
                StrikethroughCompletedTasks = StrikethroughCompletedTasks,
                thematicBreakText = thematicBreakText,
                ThematicBreakColor = ThematicBreakColor,
                ThematicBreakMarginTop = ThematicBreakMarginTop,
                ThematicBreakMarginBottom = ThematicBreakMarginBottom,
                HeadingTextTransform = HeadingTextTransform,
            };
        }
    }
}
