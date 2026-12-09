#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Markdig;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Milestro.Model;
using Milestro.RichTextParser;
using Milestro.Skia;
using UnityEngine;
using MarkdownParagraphBlock = Markdig.Syntax.ParagraphBlock;

namespace Milestro.RichText.Markdown
{
    /// <summary>
    /// Parses CommonMark with Markdig's emphasis extras and task lists into Milestro paragraph payloads.
    /// </summary>
    public sealed class MarkdownRichTextParser : IRichTextParser
    {
        public const string Id = "markdown";
        public const string DisplayName = "Markdown";

        private static readonly MarkdownPipeline Pipeline =
            new MarkdownPipelineBuilder()
                .UseEmphasisExtras()
                .UseTaskLists()
                .Build();

        private static MarkdownStyleOptions defaultOptions = new MarkdownStyleOptions();

        /// <summary>
        /// Global style options used by parser instances constructed without explicit per-instance options.
        /// </summary>
        public static MarkdownStyleOptions DefaultOptions
        {
            get => defaultOptions;
            set => defaultOptions = value ?? new MarkdownStyleOptions();
        }

        private readonly MarkdownStyleOptions? instanceOptions;

        public MarkdownRichTextParser(MarkdownStyleOptions? options = null)
        {
            instanceOptions = options;
        }

        /// <summary>
        /// Per-instance style options, or <c>null</c> when this parser reads <see cref="DefaultOptions"/>.
        /// </summary>
        public MarkdownStyleOptions? Options => instanceOptions;

        public ParagraphPayload Parse(string source, RichTextParseContext context)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            var locale = string.IsNullOrEmpty(context.Locale) ? "en" : context.Locale;
            var effectiveOptions = (instanceOptions ?? DefaultOptions).Clone();
            var document = Markdig.Markdown.Parse(source, Pipeline);
            var builder = new ParagraphPayloadBuilder(locale);
            new PayloadRenderer(builder, source, context, effectiveOptions).Render(document);
            return builder.Build();
        }

        private sealed class PayloadRenderer
        {
            private static readonly float[] HeadingScales = { 1.6f, 1.45f, 1.3f, 1.2f, 1.1f, 1.05f };

            private readonly ParagraphPayloadBuilder builder;
            private readonly string source;
            private readonly RichTextParseContext context;
            private readonly MarkdownStyleOptions options;

            internal PayloadRenderer(ParagraphPayloadBuilder builder,
                string source,
                RichTextParseContext context,
                MarkdownStyleOptions options)
            {
                this.builder = builder;
                this.source = source;
                this.context = context;
                this.options = options;
            }

            internal void Render(MarkdownDocument document)
            {
                foreach (var block in document)
                {
                    RenderBlock(block, 0);
                }
            }

            private void RenderBlock(Block block, int indentLevel)
            {
                switch (block)
                {
                    case MarkdownParagraphBlock paragraph:
                        RenderLeafBlock(paragraph, indentLevel, null);
                        break;
                    case HeadingBlock heading:
                        RenderLeafBlock(heading, indentLevel, HeadingStyle(heading.Level));
                        break;
                    case CodeBlock code:
                        RenderCodeBlock(code, indentLevel);
                        break;
                    case HtmlBlock html:
                        RenderLiteralBlock(html.Lines.ToString(), indentLevel);
                        break;
                    case ThematicBreakBlock:
                        RenderThematicBreak(indentLevel);
                        break;
                    case BlankLineBlock:
                    case LinkReferenceDefinitionGroup:
                        break;
                    case ListBlock list:
                        RenderList(list, indentLevel);
                        break;
                    case QuoteBlock quote:
                        RenderChildren(quote, indentLevel + 1);
                        break;
                    case ContainerBlock container:
                        RenderChildren(container, indentLevel);
                        break;
                    case LeafBlock leaf:
                        RenderLeafBlock(leaf, indentLevel, null);
                        break;
                    default:
                        RenderLiteralBlock(SourceText(block.Span), indentLevel);
                        break;
                }
            }

            private void RenderChildren(ContainerBlock container, int indentLevel)
            {
                foreach (var child in container)
                {
                    RenderBlock(child, indentLevel);
                }
            }

            private void RenderLeafBlock(LeafBlock leaf, int indentLevel, TextStyleState? style)
            {
                builder.BeginBlock();
                AppendIndent(indentLevel);
                if (leaf.Inline != null)
                {
                    RenderInlines(leaf.Inline, style ?? new TextStyleState());
                }
                else
                {
                    builder.AppendText(leaf.Lines.ToString(), style);
                }
            }

            private void RenderCodeBlock(CodeBlock code, int indentLevel)
            {
                var codeStyle = CreateCodeStyle(null, options.CodeBlockBackgroundColor);
                builder.BeginBlock();
                if (indentLevel > 0)
                {
                    AppendIndent(indentLevel);
                }

                var text = TrimSingleTrailingNewline(code.Lines.ToString());
                builder.AppendText(text, codeStyle);
            }

            private void RenderThematicBreak(int indentLevel)
            {
                var ruleStyle = new TextStyleState();
                if (options.ThematicBreakColor.HasValue)
                {
                    ruleStyle.Color = options.ThematicBreakColor.Value;
                }

                var blockStyle = new ParagraphStyleState
                {
                    MarginTop = SanitizeBlockMargin(options.ThematicBreakMarginTop),
                    MarginBottom = SanitizeBlockMargin(options.ThematicBreakMarginBottom),
                };

                builder.BeginBlock(blockStyle, ruleStyle);
                if (indentLevel > 0)
                {
                    AppendIndent(indentLevel);
                }

                builder.AppendText(options.ThematicBreakText, ruleStyle);
            }

            private void RenderLiteralBlock(string text, int indentLevel)
            {
                builder.BeginBlock();
                AppendIndent(indentLevel);
                builder.AppendText(text);
            }

            private void RenderList(ListBlock list, int indentLevel)
            {
                foreach (var child in list)
                {
                    if (child is ListItemBlock item)
                    {
                        RenderListItem(list, item, indentLevel);
                    }
                    else
                    {
                        RenderBlock(child, indentLevel);
                    }
                }
            }

            private void RenderListItem(ListBlock list, ListItemBlock item, int indentLevel)
            {
                var marker = list.IsOrdered
                    ? item.Order.ToString(CultureInfo.InvariantCulture) + ". "
                    : "• ";
                var markerPending = true;
                var completedTaskStrikethrough = false;

                foreach (var child in item)
                {
                    if (child is MarkdownParagraphBlock || child is HeadingBlock)
                    {
                        var leaf = (LeafBlock)child;
                        var style = child is HeadingBlock heading ? HeadingStyle(heading.Level) : new TextStyleState();
                        builder.BeginBlock();

                        if (markerPending && child is MarkdownParagraphBlock &&
                            leaf.Inline?.FirstChild is TaskList taskList)
                        {
                            markerPending = false;
                            completedTaskStrikethrough = taskList.Checked && options.StrikethroughCompletedTasks;
                            if (completedTaskStrikethrough)
                            {
                                style.Strikethrough = true;
                            }

                            AppendTaskMarker(indentLevel, taskList.Checked);
                            RenderTaskInlines(taskList, style);
                        }
                        else
                        {
                            if (completedTaskStrikethrough)
                            {
                                style.Strikethrough = true;
                            }

                            builder.AppendText(Indent(indentLevel) + (markerPending ? marker : ""));
                            markerPending = false;
                            RenderInlines(leaf.Inline, style);
                        }
                    }
                    else
                    {
                        AppendPendingListMarker(indentLevel, marker, ref markerPending);
                        RenderBlock(child, child is ListBlock ? indentLevel + 1 : indentLevel);
                    }
                }

                AppendPendingListMarker(indentLevel, marker, ref markerPending);
            }

            private void AppendTaskMarker(int indentLevel, bool isChecked)
            {
                var indent = Indent(indentLevel);
                var prefix = isChecked ? options.CheckedTaskPrefix : options.UncheckedTaskPrefix;
                var taskColor = isChecked ? options.CheckedTaskColor : options.UncheckedTaskColor;

                if (taskColor.HasValue)
                {
                    if (indent.Length > 0)
                    {
                        builder.AppendText(indent);
                    }

                    if (prefix.Length > 0)
                    {
                        builder.AppendText(prefix, new TextStyleState { Color = taskColor.Value });
                    }
                }
                else
                {
                    builder.AppendText(indent + prefix);
                }
            }

            private void RenderTaskInlines(TaskList taskList, TextStyleState style)
            {
                var current = taskList.NextSibling;
                if (current is LiteralInline leadingLiteral)
                {
                    var text = leadingLiteral.Content.ToString();
                    if (text.Length > 0 && (text[0] == ' ' || text[0] == '\t'))
                    {
                        text = text.Substring(1);
                    }

                    if (text.Length > 0)
                    {
                        builder.AppendText(text, style);
                    }

                    current = current.NextSibling;
                }

                for (var inline = current; inline != null; inline = inline.NextSibling)
                {
                    RenderInline(inline, style);
                }
            }

            private void AppendPendingListMarker(int indentLevel, string marker, ref bool markerPending)
            {
                if (!markerPending)
                {
                    return;
                }

                builder.BeginBlock();
                builder.AppendText(Indent(indentLevel) + marker);
                markerPending = false;
            }

            private void RenderInlines(ContainerInline? container, TextStyleState style)
            {
                if (container == null)
                {
                    return;
                }

                for (var inline = container.FirstChild; inline != null; inline = inline.NextSibling)
                {
                    RenderInline(inline, style);
                }
            }

            private void RenderInline(Inline inline, TextStyleState style)
            {
                switch (inline)
                {
                    case LiteralInline literal:
                        builder.AppendText(literal.Content.ToString(), style);
                        break;
                    case CodeInline code:
                        builder.AppendText(code.Content, CreateCodeStyle(style, options.InlineCodeBackgroundColor));
                        break;
                    case HtmlInline html:
                        builder.AppendText(html.Tag, style);
                        break;
                    case HtmlEntityInline entity:
                        builder.AppendText(entity.Transcoded.ToString(), style);
                        break;
                    case LineBreakInline:
                        builder.AppendText("\n", style);
                        break;
                    case AutolinkInline autolink:
                        RenderAutolink(autolink, style);
                        break;
                    case LinkInline link:
                        RenderLink(link, style);
                        break;
                    case EmphasisInline emphasis:
                        RenderEmphasis(emphasis, style);
                        break;
                    case TaskList task:
                        var rawTask = SourceText(task.Span);
                        builder.AppendText(
                            rawTask.Length == 3 && rawTask[0] == '[' && rawTask[2] == ']'
                                ? rawTask
                                : (task.Checked ? "[x]" : "[ ]"),
                            style);
                        break;
                    case ContainerInline container:
                        RenderInlines(container, style);
                        break;
                    default:
                        builder.AppendText(SourceText(inline.Span), style);
                        break;
                }
            }

            private void RenderAutolink(AutolinkInline autolink, TextStyleState style)
            {
                var href = autolink.IsEmail ? "mailto:" + autolink.Url : autolink.Url;
                if (string.IsNullOrEmpty(href))
                {
                    builder.AppendText(autolink.Url, style);
                    return;
                }

                builder.BeginLink(href);
                builder.AppendText(autolink.Url, style);
                builder.EndLink();
            }

            private void RenderLink(LinkInline link, TextStyleState style)
            {
                if (link.IsImage)
                {
                    AppendImage(link, style);
                    return;
                }

                var url = link.Url;
                if (url == null || url.Length == 0)
                {
                    RenderInlines(link, style);
                    return;
                }

                builder.BeginLink(url);
                RenderInlines(link, style);
                builder.EndLink();
            }

            private void AppendImage(LinkInline image, TextStyleState style)
            {
                if (string.IsNullOrEmpty(image.Url)) RenderInlines(image, style);
                else builder.AppendImage(image.Url!, style);
            }

            private void RenderEmphasis(EmphasisInline emphasis, TextStyleState style)
            {
                var nested = style.Clone();
                if (emphasis.DelimiterChar == '*' || emphasis.DelimiterChar == '_')
                {
                    if (emphasis.DelimiterCount == 1 || emphasis.DelimiterCount >= 3)
                    {
                        nested.Italic = true;
                    }

                    if (emphasis.DelimiterCount >= 2)
                    {
                        nested.FontWeight = 700;
                    }
                }
                else if (emphasis.DelimiterChar == '~' && emphasis.DelimiterCount == 2)
                {
                    nested.Strikethrough = true;
                }

                RenderInlines(emphasis, nested);
            }

            private TextStyleState CreateCodeStyle(TextStyleState? baseStyle, Color32? backgroundColor)
            {
                var codeStyle = baseStyle != null ? baseStyle.Clone() : new TextStyleState();
                codeStyle.TextTransform = TextTransform.None;

                var codeFamilies = options.CodeFontFamilies;
                if (codeFamilies.Count > 0)
                {
                    codeStyle.FontFamilyTokens = new List<FontFamilyToken>(codeFamilies);
                    codeStyle.FontFamilies = FontFamilyParser.ToSourceFamilyList(codeFamilies);
                }

                if (backgroundColor.HasValue)
                {
                    codeStyle.BackgroundColor = backgroundColor.Value;
                }

                var scale = options.CodeFontSizeScale;
                if (float.IsFinite(scale) && scale > 0f && scale != 1f)
                {
                    codeStyle.FontSizeScale = (codeStyle.FontSizeScale ?? 1f) * scale;
                }

                return codeStyle;
            }

            private MarginValue SanitizeBlockMargin(MarginValue margin)
            {
                margin.Normalize();
                if (margin.Value < 0f)
                {
                    return new MarginValue();
                }

                if (!context.AllowViewportBlockMargins &&
                    (margin.Unit == MarginUnit.Vw || margin.Unit == MarginUnit.Vh))
                {
                    return new MarginValue();
                }

                return margin;
            }

            private void AppendIndent(int indentLevel)
            {
                builder.AppendText(Indent(indentLevel));
            }

            private string SourceText(SourceSpan span)
            {
                if (span.Start < 0 || span.End < span.Start || span.End >= source.Length)
                {
                    return "";
                }

                return source.Substring(span.Start, span.End - span.Start + 1);
            }

            private TextStyleState HeadingStyle(int level)
            {
                var index = Math.Max(0, Math.Min(HeadingScales.Length - 1, level - 1));
                return new TextStyleState
                {
                    FontWeight = 700,
                    FontSizeScale = HeadingScales[index],
                    TextTransform = options.HeadingTextTransform,
                };
            }

            private static string TrimSingleTrailingNewline(string text)
            {
                if (text.EndsWith("\r\n", StringComparison.Ordinal))
                {
                    return text.Substring(0, text.Length - 2);
                }

                if (text.EndsWith("\n", StringComparison.Ordinal) || text.EndsWith("\r", StringComparison.Ordinal))
                {
                    return text.Substring(0, text.Length - 1);
                }

                return text;
            }

            private static string Indent(int level) => new string(' ', level * 2);
        }
    }
}
