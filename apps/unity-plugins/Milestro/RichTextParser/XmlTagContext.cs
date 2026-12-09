#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;
using Milestro.ResourceManagement;
using Milestro.RichTextParser.AST;
using Milestro.RichTextParser.Css;
using UnityEngine;

namespace Milestro.RichTextParser
{
    /// <summary>
    /// Execution context passed to <see cref="IXmlTagHandler.Handle"/> when expanding a custom XML tag.
    /// </summary>
    public sealed class XmlTagContext
    {
        private readonly RichTextParser parser;
        private readonly Context context;
        private readonly XmlElementNode node;
        private readonly TextStyleState baseStyleAfterTagRule;
        private readonly IReadOnlyDictionary<string, string> readOnlyAttributes;
        private bool openedLinkInHandler;
        private string? handlerLinkHref;
        private string? handlerLinkId;
        private int handlerLinkStartUtf16;

        internal XmlTagContext(
            RichTextParser parser,
            Context context,
            XmlElementNode node,
            TextStyleState baseStyleAfterTagRule,
            TextStyleState currentStyle)
        {
            this.parser = parser;
            this.context = context;
            this.node = node;
            this.baseStyleAfterTagRule = baseStyleAfterTagRule;
            CurrentStyle = currentStyle;
            readOnlyAttributes = new ReadOnlyDictionary<string, string>(node.Attributes);
        }

        public string TagName => node.Tag;

        public bool IsEmptyElement => node.IsEmptyElement;

        public bool HasChildren => node.Children.Count > 0;

        public IReadOnlyDictionary<string, string> Attributes => readOnlyAttributes;

        public TextStyleState CurrentStyle { get; }

        public MilestroStyleSheet? StyleSheet => context.StyleSheet;

        public int CurrentUtf16Offset => context.TextLengthUtf16;

        public string? GetAttribute(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            return node.Attributes.TryGetValue(name, out var value) ? value : null;
        }

        public bool TryGetAttribute(string name, out string value)
        {
            if (string.IsNullOrEmpty(name))
            {
                value = string.Empty;
                return false;
            }

            if (node.Attributes.TryGetValue(name, out var found))
            {
                value = found;
                return true;
            }

            value = string.Empty;
            return false;
        }

        public TextStyleState CloneStyle()
        {
            return CurrentStyle.Clone();
        }

        /// <summary>
        /// Creates a child <see cref="TextStyleState"/> applying an optional default stylesheet class
        /// and/or CSS declarations beneath this element's own <c>class="..."</c> and <c>style="..."</c>
        /// attributes so inline <c>style</c> retains highest specificity.
        /// </summary>
        public TextStyleState CreateStyledState(string? defaultClassName = null, string? defaultCssDeclarations = null)
        {
            var result = baseStyleAfterTagRule.Clone();
            if (!string.IsNullOrWhiteSpace(defaultClassName) && context.StyleSheet != null)
            {
                RichTextParser.ApplyClassTokens(context, defaultClassName!, result);
            }

            if (!string.IsNullOrWhiteSpace(defaultCssDeclarations))
            {
                CssParser.Apply(result, defaultCssDeclarations!, issues: context.Issues);
            }

            if (node.Attributes.TryGetValue("class", out var elementClass) && context.StyleSheet != null)
            {
                RichTextParser.ApplyClassTokens(context, elementClass, result);
            }

            if (node.Attributes.TryGetValue("style", out var inlineCss))
            {
                CssParser.Apply(result, inlineCss, issues: context.Issues);
            }

            return result;
        }

        public bool ApplyClass(TextStyleState target, string className)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            if (string.IsNullOrWhiteSpace(className) || context.StyleSheet == null)
            {
                return false;
            }

            if (!context.StyleSheet.TryGetClassCssDeclarations(className, out var css))
            {
                return false;
            }

            CssParser.Apply(target, css, issues: context.Issues);
            return true;
        }

        public void ApplyCss(TextStyleState target, string cssDeclarations)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            if (string.IsNullOrWhiteSpace(cssDeclarations))
            {
                return;
            }

            CssParser.Apply(target, cssDeclarations, issues: context.Issues);
        }

        public void BeginLink(string href, string id = "")
        {
            if (string.IsNullOrEmpty(href))
            {
                throw new ArgumentException("Link href must be a non-empty string.", nameof(href));
            }

            if (context.HasActiveLink || openedLinkInHandler)
            {
                throw new InvalidOperationException("Links cannot be nested.");
            }

            context.HasActiveLink = true;
            openedLinkInHandler = true;
            handlerLinkHref = href;
            handlerLinkId = id ?? string.Empty;
            handlerLinkStartUtf16 = context.TextLengthUtf16;
        }

        public void EndLink()
        {
            if (!openedLinkInHandler || handlerLinkHref == null)
            {
                throw new InvalidOperationException("EndLink without a matching BeginLink in this tag handler.");
            }

            context.HasActiveLink = false;
            openedLinkInHandler = false;
            context.Result.AddLink(new LinkAnnotation(
                handlerLinkHref,
                handlerLinkId ?? string.Empty,
                handlerLinkStartUtf16,
                context.TextLengthUtf16,
                context.Result.Links.Count));
            handlerLinkHref = null;
            handlerLinkId = null;
        }

        public void ParseChildren()
        {
            ParseChildren(CurrentStyle);
        }

        public void ParseChildren(TextStyleState style)
        {
            if (style == null)
            {
                throw new ArgumentNullException(nameof(style));
            }

            for (var index = 0; index < node.Children.Count; ++index)
            {
                parser.ConvertChildInternal(context, style, node.Children[index]);
            }
        }

        public string GetInnerPlainText()
        {
            var builder = new StringBuilder();
            AppendNodePlainText(node, builder);
            return builder.ToString();
        }

        public void AppendText(string text, TextStyleState? style = null)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            RichTextParser.AddTextInternal(context, style ?? CurrentStyle, text);
        }

        public void AppendSprite(SpriteRequest request, TextStyleState? style = null)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (context.HasActiveRuby)
            {
                Debug.LogError("<sprite> inside <ruby> is ignored");
                return;
            }

            var effectiveStyle = (style ?? CurrentStyle).Clone();
            var presentation = new InlineObjectStyle
            {
                Visible = effectiveStyle.InlineVisible,
                InheritedTextColor = effectiveStyle.Color.HasValue ? (Color32)effectiveStyle.Color.Value : (Color32?)null,
            };

            if (request.Attributes.TryGetValue("width", out var width)) presentation.Width = InlineLength.Parse(width, true);
            if (request.Attributes.TryGetValue("height", out var height)) presentation.Height = InlineLength.Parse(height, true);
            if (request.Attributes.TryGetValue("tint", out var tint)) presentation.ApplyTint(tint);
            if (request.Attributes.TryGetValue("anim", out var anim))
            {
                ParagraphPayloadBuilder.ParseSpriteAnimationAttributes(request.Attributes, out var cols, out var rows, out var loop);
                presentation.ApplyAnimation(anim, cols, rows, loop);
            }

            if (request.Attributes.TryGetValue("style", out var declarations)) presentation.Apply(declarations);

            var block = RichTextParser.EnsureContentBlock(context);
            var key = request.Attributes.TryGetValue("key", out var k) ? k : string.Empty;
            context.Result.AddPlaceholder(new PlaceholderAnnotation(
                context.TextLengthUtf16,
                presentation.Width?.Value ?? 1f,
                presentation.Height?.Value ?? 1f,
                key,
                effectiveStyle,
                presentation: presentation,
                spriteRequest: request));
            ++block.LengthUtf16;
            ++context.TextLengthUtf16;
        }

        public void AppendImage(string source, TextStyleState? style = null, float? width = null, float? height = null)
        {
            if (string.IsNullOrEmpty(source))
            {
                throw new ArgumentException("Image source must not be empty.", nameof(source));
            }

            if (context.HasActiveRuby)
            {
                Debug.LogError("<img> inside <ruby> is ignored");
                return;
            }

            var effectiveStyle = (style ?? CurrentStyle).Clone();
            var presentation = new InlineObjectStyle
            {
                Visible = effectiveStyle.InlineVisible,
                InheritedTextColor = effectiveStyle.Color.HasValue ? (Color32)effectiveStyle.Color.Value : (Color32?)null,
            };

            if (width.HasValue)
            {
                if (!float.IsFinite(width.Value) || width.Value <= 0f)
                {
                    throw new ArgumentOutOfRangeException(nameof(width), "Image width must be positive and finite.");
                }

                presentation.Width = new InlineLength(width.Value);
            }

            if (height.HasValue)
            {
                if (!float.IsFinite(height.Value) || height.Value <= 0f)
                {
                    throw new ArgumentOutOfRangeException(nameof(height), "Image height must be positive and finite.");
                }

                presentation.Height = new InlineLength(height.Value);
            }

            var block = RichTextParser.EnsureContentBlock(context);
            context.Result.AddPlaceholder(new PlaceholderAnnotation(
                context.TextLengthUtf16,
                presentation.Width?.Value ?? 1f,
                presentation.Height?.Value ?? 1f,
                string.Empty,
                effectiveStyle,
                source,
                presentation));
            ++block.LengthUtf16;
            ++context.TextLengthUtf16;
        }

        public void AppendPlaceholder(float width, float height, string key = "", TextStyleState? style = null)
        {
            if (!float.IsFinite(width) || !float.IsFinite(height) || width <= 0f || height <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "Placeholder size must be positive and finite.");
            }

            if (context.HasActiveRuby)
            {
                Debug.LogError("<placeholder> inside <ruby> is ignored");
                return;
            }

            var effectiveStyle = (style ?? CurrentStyle).Clone();
            var presentation = new InlineObjectStyle
            {
                Width = new InlineLength(width),
                Height = new InlineLength(height),
                Visible = effectiveStyle.InlineVisible,
                InheritedTextColor = effectiveStyle.Color.HasValue ? (Color32)effectiveStyle.Color.Value : (Color32?)null,
            };

            var block = RichTextParser.EnsureContentBlock(context);
            context.Result.AddPlaceholder(new PlaceholderAnnotation(
                context.TextLengthUtf16,
                width,
                height,
                key ?? string.Empty,
                effectiveStyle,
                presentation: presentation));
            ++block.LengthUtf16;
            ++context.TextLengthUtf16;
        }

        public void AddTimelineEvent(NarrativeTimelineEvent timelineEvent)
        {
            context.Result.AddTimelineEvent(timelineEvent);
        }

        public void AddTimelineEvent(
            NarrativeEventKind kind,
            float value = 0f,
            string id = "",
            string? argument = null)
        {
            context.Result.AddTimelineEvent(new NarrativeTimelineEvent(kind, context.TextLengthUtf16, value, id, argument));
        }

        public void ReportIssue(string issue)
        {
            if (!string.IsNullOrWhiteSpace(issue))
            {
                context.Issues?.Add(issue);
            }
        }

        internal void EnsureLinksClosed()
        {
            if (openedLinkInHandler)
            {
                EndLink();
            }
        }

        private static void AppendNodePlainText(XmlElementNode element, StringBuilder builder)
        {
            for (var index = 0; index < element.Children.Count; ++index)
            {
                var child = element.Children[index];
                if (child is XmlTextNode textNode)
                {
                    builder.Append(textNode.Text);
                }
                else if (child is XmlElementNode childElement)
                {
                    AppendNodePlainText(childElement, builder);
                }
            }
        }
    }
}
