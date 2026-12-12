#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using Milestro.Configuration;
using Milestro.Model;
using Milestro.ResourceManagement;
using Milestro.RichTextParser.AST;
using Milestro.RichTextParser.Css;
using Milestro.Skia;
using Milestro.Skia.TextLayout;
using Milestro.Unicode;
using Paraparty.Colors;
using UnityEngine;
using XmlNode = Milestro.RichTextParser.AST.XmlNode;

namespace Milestro.RichTextParser
{
    public class RichTextParser
    {
        /// <summary>
        /// Font size multiplier applied to <c>&lt;sup&gt;</c> and <c>&lt;sub&gt;</c> content.
        /// Matches the TextMesh Pro default superscript/subscript size factor.
        /// </summary>
        public const float ScriptFontSizeScale = 0.5f;

        public const float SmallCapsFontSizeScale = 0.8f;

        /// <summary>
        /// Baseline raise applied to <c>&lt;sup&gt;</c> content, in em units of the
        /// effective font size before script scaling.
        /// </summary>
        public const float SuperscriptBaselineShiftEm = 0.5f;

        /// <summary>
        /// Baseline drop applied to <c>&lt;sub&gt;</c> content, in em units of the
        /// effective font size before script scaling.
        /// </summary>
        public const float SubscriptBaselineShiftEm = -0.25f;

        public Stack<XmlNode> NodeStack { get; private set; } = new Stack<XmlNode>();

        public XmlNode? RootNode { get; private set; } = null;

        private void PushNode(XmlNode node)
        {
            if (NodeStack.Count == 0)
            {
                if (RootNode == null)
                {
                    RootNode = node;
                }
                else
                {
                    throw new ArgumentOutOfRangeException(nameof(node), "attempt to parse an XML with multi root node");
                }
            }
            else
            {
                var peek = NodeStack.Peek();
                if (peek is XmlElementNode s)
                {
                    s.Children.Add(node);
                }
            }

            NodeStack.Push(node);
        }

        private void PopNode()
        {
            if (NodeStack.Count == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(NodeStack), "attempt to pop from a empty stack");
            }

            NodeStack.Pop();
        }

        private void PopNode(string tag)
        {
            if (!NodeStack.TryPeek(out var t))
            {
                throw new ArgumentOutOfRangeException(nameof(NodeStack), "attempt to pop from a empty stack");
            }

            if (t.Tag != tag)
            {
                throw new ArgumentOutOfRangeException(nameof(tag),
                    $"attempt to pop a node but tag name mismatched, {t.Tag} expected but {tag} received");
            }

            PopNode();
        }

        private void PushElement(string tagName, bool isEmptyElement, Dictionary<string, string> attributes)
        {
            var node = new XmlElementNode(tagName, attributes, isEmptyElement);

            PushNode(node);
            if (isEmptyElement)
            {
                PopNode();
            }
        }

        private void PushTextElement(string text)
        {
            var node = new XmlTextNode(text);
            PushNode(node);
            PopNode();
        }

        public void ParseText(string str)
        {
            ParseText(str, true);
        }

        public void ParseText(string str, bool enableRichText)
        {
            str ??= "";
            if (!enableRichText || (str.IndexOf('<') < 0 && str.IndexOf('&') < 0))
            {
                RootNode = new XmlTextNode(str);
                return;
            }

            str = $"<root>{str}</root>";
            var data = new MemoryStream(Encoding.UTF8.GetBytes(str));
            try
            {
                ParseXml(data);
            }
            catch (Exception e)
            {
                Debug.LogWarning(e.Message);
                Debug.LogWarning(e);
#if UNITY_EDITOR
                RootNode = new XmlTextNode(e.Message + "\n\n" + e.StackTrace);
#else
                RootNode = new XmlTextNode("Render Error");
#endif
            }
        }

        private void ParseXml(Stream stream)
        {
            var settings = new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                ConformanceLevel = ConformanceLevel.Fragment
            };

            using var reader = XmlReader.Create(stream, settings);

            while (reader.Read())
            {
                switch (reader.NodeType)
                {
                    case XmlNodeType.Element:
                        var attributess = new Dictionary<string, string>();
                        var tagName = reader.Name;
                        var isEmptyElement = reader.IsEmptyElement;
                        for (int i = 0; i < reader.AttributeCount; i++)
                        {
                            reader.MoveToAttribute(i);
                            attributess[reader.Name] = reader.Value;
                        }

                        reader.MoveToElement();
                        if (tagName == "sprite")
                        {
                            var spriteNode = new XmlElementNode(tagName, attributess, isEmptyElement);
                            if (!isEmptyElement)
                            {
                                using var subtree = reader.ReadSubtree();
                                subtree.Read();
                                spriteNode.SpriteContent = subtree.ReadInnerXml();
                            }
                            PushNode(spriteNode);
                            PopNode();
                        }
                        else PushElement(tagName, isEmptyElement, attributess);
                        break;
                    case XmlNodeType.Text:
                        PushTextElement(reader.Value);
                        break;
                    case XmlNodeType.EndElement:
                        PopNode(reader.Name);
                        break;
                    case XmlNodeType.Attribute:
                    // ignore
                    case XmlNodeType.Whitespace:
                        // ignore
                        break;
                    default:
                        throw new ArgumentException($"unacceptable token, type: {reader.NodeType}");
                }
            }

            if (NodeStack.Count > 0)
            {
                throw new ArgumentException("unfinished xml document");
            }
        }

        public ParagraphPayload ConvertToSegments()
        {
            return ConvertToSegments(allowViewportBlockMargins: false);
        }

        internal ParagraphPayload ConvertToSegments(bool allowViewportBlockMargins,
            ICollection<string>? issues = null,
            string locale = "en")
        {
            return ConvertToSegments(new RichTextParseContext(allowViewportBlockMargins, issues, locale));
        }

        public ParagraphPayload ConvertToSegments(RichTextParseContext parseContext)
        {
            if (parseContext == null)
            {
                throw new ArgumentNullException(nameof(parseContext));
            }

            var richTextConfig = MilestroConfiguration.Configuration.RichText;
            var activeStyleSheet = parseContext.StyleSheet ?? richTextConfig.DefaultStyleSheet;
            var activeRangeRules = parseContext.RangeRules ?? richTextConfig.DefaultRangeRules;

            var rootNode = RootNode;
            if (rootNode is XmlTextNode textNode)
            {
                if (activeStyleSheet == null)
                {
                    var plainPayload = ParagraphPayload.MakeText(textNode.Text);
                    ApplyRangeRules(plainPayload, parseContext, activeRangeRules);
                    return plainPayload;
                }

                var plainCtx = CreateInternalContext(parseContext, activeStyleSheet);
                ApplyRootStyleSheetRules(plainCtx);
                AddText(plainCtx, plainCtx.TextStyleState, textNode.Text);
                PropagateRootParagraphDefaults(plainCtx.Result);
                ApplyRangeRules(plainCtx.Result, parseContext, activeRangeRules);
                plainCtx.Result.RebuildInlineRangeAnnotations();
                return plainCtx.Result;
            }

            if (rootNode is XmlElementNode root)
            {
                var ctx = CreateInternalContext(parseContext, activeStyleSheet);
                ApplyRootStyleSheetRules(ctx);
                ConvertToSegments(ctx, root);
                PropagateRootParagraphDefaults(ctx.Result);
                ApplyRangeRules(ctx.Result, parseContext, activeRangeRules);
                ctx.Result.RebuildInlineRangeAnnotations();
                return ctx.Result;
            }

            throw new InvalidCastException("?");
        }

        private static Context CreateInternalContext(RichTextParseContext parseContext, MilestroStyleSheet? activeStyleSheet)
        {
            return new Context
            {
                AllowViewportBlockMargins = parseContext.AllowViewportBlockMargins,
                Issues = parseContext.Issues,
                Locale = parseContext.Locale,
                StyleSheet = activeStyleSheet,
                CustomTagHandlers = parseContext.CustomTagHandlers,
            };
        }

        private static void ApplyRootStyleSheetRules(Context ctx)
        {
            if (ctx.StyleSheet == null)
            {
                return;
            }

            if (ctx.StyleSheet.TryGetTagCssDeclarations(":root", out var colonRootCss))
            {
                CssParser.Apply(ctx.TextStyleState, colonRootCss, ctx.Result.ParagraphStyle,
                    ctx.AllowViewportBlockMargins, ctx.Issues);
            }

            if (ctx.StyleSheet.TryGetTagCssDeclarations("root", out var rootCss))
            {
                CssParser.Apply(ctx.TextStyleState, rootCss, ctx.Result.ParagraphStyle,
                    ctx.AllowViewportBlockMargins, ctx.Issues);
            }
        }

        private static void PropagateRootParagraphDefaults(ParagraphPayload payload)
        {
            var blocks = payload.Blocks;
            for (var index = 0; index < blocks.Count; ++index)
            {
                blocks[index].Style.InheritDefaultsFrom(payload.ParagraphStyle);
            }
        }

        private static void ApplyRangeRules(
            ParagraphPayload payload,
            RichTextParseContext parseContext,
            IReadOnlyList<ITextRangeRule>? rangeRules)
        {
            if (rangeRules == null || rangeRules.Count == 0)
            {
                return;
            }

            for (var index = 0; index < rangeRules.Count; ++index)
            {
                rangeRules[index]?.Apply(payload, parseContext);
            }
        }

        private void ConvertToSegments(Context ctx, XmlElementNode node)
        {
            var state = ctx.TextStyleState.Clone();
            var isAnchor = false;
            var anchorHref = "";
            var anchorId = "";
            var anchorStartUtf16 = 0;

            if (node.Tag == "img" || node.Tag == "sprite" || node.Tag == "placeholder")
            {
                ConvertInlineObject(ctx, node, state);
                return;
            }

            if (node.Tag == "action")
            {
                ConvertActionPrompt(ctx, node, state);
                return;
            }

            if (node.Tag == "wait")
            {
                ConvertWait(ctx, node);
                return;
            }

            if (node.Tag == "speed")
            {
                ConvertSpeed(ctx, node, state);
                return;
            }

            if (node.Tag == "event")
            {
                ConvertEvent(ctx, node, state);
                return;
            }

            if (node.Tag == "page" || node.Tag == "pagebreak")
            {
                ConvertPageBreak(ctx, node, state);
                return;
            }

            if (node.Tag == "style")
            {
                ConvertStyleElement(ctx, node, state);
                return;
            }

            if (node.Tag == "b" || node.Tag == "strong")
            {
                state.FontWeight = FontWeight.Bold;
                ApplyTagRule(ctx, node.Tag, state);
            }
            else if (node.Tag == "s" || node.Tag == "del")
            {
                state.Strikethrough = true;
                ApplyTagRule(ctx, node.Tag, state);
            }
            else if (node.Tag == "u")
            {
                state.Underline = true;
                ApplyTagRule(ctx, node.Tag, state);
            }
            else if (node.Tag == "mark")
            {
                state.BackgroundColor = new Color32(255, 255, 0, 255);
                ApplyTagRule(ctx, node.Tag, state);
            }
            else if (node.Tag == "code")
            {
                ApplyCodeElementDefaults(state);
                ApplyTagRule(ctx, node.Tag, state);
            }
            else if (node.Tag == "i" || node.Tag == "em")
            {
                state.FontSlant = FontSlant.Italic;
                ApplyTagRule(ctx, node.Tag, state);
            }
            else if (node.Tag == "sup" || node.Tag == "sub")
            {
                state.FontSizeScale = (state.FontSizeScale ?? 1f) * ScriptFontSizeScale;
                state.BaselineShiftEm = (state.BaselineShiftEm ?? 0f) +
                    (node.Tag == "sup" ? SuperscriptBaselineShiftEm : SubscriptBaselineShiftEm);
                ApplyTagRule(ctx, node.Tag, state);
            }
            else if (node.Tag == "font")
            {
                ApplyTagRule(ctx, node.Tag, state);
                ApplyFontElementAttributes(node, state);
            }
            else if (node.Tag == "span")
            {
                ApplyTagRule(ctx, node.Tag, state);
                ApplySpanElementAttributes(node, state);
            }
            else if (node.Tag == "p")
            {
                if (ctx.HasActiveRuby)
                {
                    Debug.LogError("<p> is not allowed inside <ruby>; the <p> element is ignored");
                    foreach (var child in node.Children)
                    {
                        ConvertChild(ctx, state, child);
                    }
                    return;
                }

                // Like HTML, a <p> start tag implicitly closes any open paragraph: each
                // <p> simply starts a fresh block. <a> is transparent and may wrap <p>.
                // If an immediately preceding <page/> created an empty page-break block,
                // adopt it so <p>Page 1</p><page/><p>Page 2</p> places Page 2 directly on
                // the page-break block without inserting a phantom empty paragraph.
                ParagraphBlock block;
                if (ctx.PendingPageBreakBlock != null &&
                    ctx.PendingPageBreakBlock.LengthUtf16 == 0 &&
                    ctx.PendingPageBreakBlock.Segments.Count == 0)
                {
                    block = ctx.PendingPageBreakBlock;
                    ctx.PendingPageBreakBlock = null;
                }
                else
                {
                    block = ctx.Result.AddBlock(true, ctx.TextLengthUtf16);
                    block.Style.InheritDefaultsFrom(ctx.Result.ParagraphStyle);
                }

                ctx.CurrentBlock = block;
                ApplyTagRule(ctx, "p", state, block.Style);

                if (node.Attributes.TryGetValue("align", out var alignDirection))
                {
                    if (TryParseEnum(alignDirection, out TextAlign textAlign))
                    {
                        block.Style.TextAlign = textAlign;
                    }
                }

                if (node.Attributes.TryGetValue("dir", out var textDirection)
                    && TryParseEnum(textDirection, out TextDirection direction))
                {
                    block.Style.TextDirection = direction;
                }

                if (node.Attributes.TryGetValue("class", out var paragraphClasses))
                {
                    ApplyClassTokens(ctx, paragraphClasses, state, block.Style);
                }

                if (node.Attributes.TryGetValue("style", out var paragraphDeclarations))
                {
                    CssParser.Apply(state, paragraphDeclarations, block.Style,
                        ctx.AllowViewportBlockMargins, ctx.Issues);
                }

                foreach (var child in node.Children)
                {
                    ConvertChild(ctx, state, child);
                }

                ctx.CurrentBlock = null;
                ctx.PendingPageBreakBlock = null;
                return;
            }
            else if (node.Tag == "br")
            {
                AddText(ctx, state, "\n");
                return;
            }
            else if (node.Tag == "a")
            {
                ValidateAnchor(node, out anchorHref, out anchorId);
                if (ctx.HasActiveLink)
                {
                    throw new InvalidCastException("nested <a> elements are not supported");
                }

                ApplyTagRule(ctx, "a", state);
                isAnchor = true;
                anchorStartUtf16 = ctx.TextLengthUtf16;
                ctx.HasActiveLink = true;
            }
            else if (node.Tag == "ruby")
            {
                ConvertRuby(ctx, node, state);
                return;
            }
            else if (node.Tag == "rt")
            {
                throw new InvalidCastException("<rt> must be a direct child of <ruby>");
            }
            else if (node.Tag == "rp")
            {
                throw new InvalidCastException("<rp> must be a direct child of <ruby>");
            }
            else if (node.Tag == "root")
            {
                // ignore
            }
            else if (TryResolveCustomTagHandler(ctx, node.Tag, out var customHandler) && customHandler != null)
            {
                var baseAfterTagRule = state;
                ApplyTagRule(ctx, node.Tag, baseAfterTagRule);
                var currentStyle = baseAfterTagRule.Clone();
                if (node.Attributes.TryGetValue("class", out var customClasses))
                {
                    ApplyClassTokens(ctx, customClasses, currentStyle);
                }

                if (node.Attributes.TryGetValue("style", out var customInlineCss))
                {
                    CssParser.Apply(currentStyle, customInlineCss, issues: ctx.Issues);
                }

                var tagContext = new XmlTagContext(this, ctx, node, baseAfterTagRule, currentStyle);
                try
                {
                    customHandler.Handle(tagContext);
                }
                finally
                {
                    tagContext.EnsureLinksClosed();
                }

                return;
            }
            else
            {
                throw new InvalidCastException($"unknown tag accepted: {node.Tag}{Environment.NewLine}{node}");
            }

            if (node.Tag != "p" && node.Tag != "root")
            {
                if (node.Attributes.TryGetValue("class", out var inlineClasses))
                {
                    ApplyClassTokens(ctx, inlineClasses, state);
                }

                if (node.Attributes.TryGetValue("style", out var inlineDeclarations))
                {
                    CssParser.Apply(state, inlineDeclarations, issues: ctx.Issues);
                }
            }

            foreach (var child in node.Children)
            {
                ConvertChild(ctx, state, child);
            }

            if (isAnchor)
            {
                ctx.HasActiveLink = false;
                ctx.Result.AddLink(new LinkAnnotation(anchorHref,
                    anchorId,
                    anchorStartUtf16,
                    ctx.TextLengthUtf16,
                    ctx.Result.Links.Count));
            }
        }

        private void ConvertInlineObject(Context ctx, XmlElementNode node, TextStyleState state)
        {
            if (ctx.HasActiveRuby)
            {
                Debug.LogError($"<{node.Tag}> inside <ruby> is ignored");
                return;
            }

            if (node.Tag != "sprite" && (!node.IsEmptyElement || node.Children.Count != 0))
            {
                throw new InvalidCastException($"<{node.Tag}> must be an empty element");
            }

            if (node.Tag != "sprite")
            {
                foreach (var attribute in node.Attributes)
                {
                    if (!IsAllowedInlineObjectAttribute(node.Tag, attribute.Key))
                    {
                        throw new InvalidCastException($"<{node.Tag}> does not accept the '{attribute.Key}' attribute");
                    }
                }
            }

            var presentation = new InlineObjectStyle { Visible = state.InlineVisible };

            if (ctx.StyleSheet != null && ctx.StyleSheet.TryGetTagCssDeclarations(node.Tag, out var tagCss))
            {
                CssParser.Apply(state, tagCss, issues: ctx.Issues);
                presentation.Visible = state.InlineVisible;
                presentation.Apply(tagCss);
            }

            ApplyInlineObjectXmlAttributes(node.Attributes, presentation);

            if (node.Attributes.TryGetValue("class", out var classes))
            {
                ApplyClassTokens(ctx, classes, state, inlineObjectStyle: presentation);
            }

            if (node.Attributes.TryGetValue("style", out var objectDeclarations))
            {
                CssParser.Apply(state, objectDeclarations, issues: ctx.Issues);
                presentation.Apply(objectDeclarations);
            }

            presentation.InheritedTextColor = state.Color.HasValue ? (Color32)state.Color.Value : (Color32?)null;

            string? source = null;
            if (node.Tag == "img")
            {
                if (!node.Attributes.TryGetValue("src", out source) || string.IsNullOrEmpty(source))
                {
                    throw new InvalidCastException("<img> requires src; use <placeholder> for application-owned content.");
                }
            }
            else if (node.Tag == "placeholder" && (!presentation.Width.HasValue || !presentation.Height.HasValue))
            {
                throw new InvalidCastException("<placeholder> requires explicit positive width and height.");
            }

            var width = presentation.Width?.Value ?? 1f;
            var height = presentation.Height?.Value ?? 1f;
            var block = EnsureContentBlock(ctx);
            ctx.Result.AddPlaceholder(new PlaceholderAnnotation(
                ctx.TextLengthUtf16,
                width,
                height,
                node.Attributes.TryGetValue("key", out var key) ? key : "",
                state,
                source,
                presentation,
                node.Tag == "sprite"
                    ? new SpriteRequest(node.Attributes, node.SpriteContent)
                    : null));
            ++block.LengthUtf16;
            ++ctx.TextLengthUtf16;
        }

        private static bool IsAllowedInlineObjectAttribute(string tag, string key)
        {
            switch (key)
            {
                case "width":
                case "height":
                case "key":
                case "id":
                case "class":
                case "style":
                    return true;
                case "src":
                case "tint":
                case "anim":
                case "cols":
                case "columns":
                case "rows":
                case "loop":
                    return tag == "img";
                default:
                    return false;
            }
        }

        private static void ApplyInlineObjectXmlAttributes(
            IDictionary<string, string> attributes,
            InlineObjectStyle presentation)
        {
            if (attributes.TryGetValue("width", out var widthText))
            {
                presentation.Width = InlineLength.Parse(widthText, true);
            }

            if (attributes.TryGetValue("height", out var heightText))
            {
                presentation.Height = InlineLength.Parse(heightText, true);
            }

            if (attributes.TryGetValue("tint", out var tintText))
            {
                presentation.ApplyTint(tintText);
            }

            if (attributes.TryGetValue("anim", out var animText))
            {
                var readOnlyView = new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(attributes);
                ParagraphPayloadBuilder.ParseSpriteAnimationAttributes(readOnlyView, out var cols, out var rows, out var loop);
                presentation.ApplyAnimation(animText, cols, rows, loop);
            }
        }

        private static void ConvertActionPrompt(Context ctx, XmlElementNode node, TextStyleState state)
        {
            if (!node.IsEmptyElement && node.Children.Count > 0)
            {
                throw new InvalidCastException("<action> must be an empty element");
            }

            if (!node.Attributes.TryGetValue("name", out var actionName) || string.IsNullOrWhiteSpace(actionName))
            {
                throw new InvalidCastException("<action> requires a non-empty name attribute");
            }

            ctx.Result.UsesInputPrompts = true;

            ApplyTagRule(ctx, "action", state);
            if (node.Attributes.TryGetValue("class", out var classes))
            {
                ApplyClassTokens(ctx, classes, state);
            }

            if (node.Attributes.TryGetValue("style", out var inlineCss))
            {
                CssParser.Apply(state, inlineCss, issues: ctx.Issues);
            }

            node.Attributes.TryGetValue("scheme", out var scheme);
            var hasFallbackAttr = node.Attributes.TryGetValue("fallback", out var fallbackAttr);
            var resolved = InputPromptService.TryResolvePrompt(actionName, scheme, out var prompt);

            if (resolved && !string.IsNullOrEmpty(prompt.SpriteKey))
            {
                if (ctx.HasActiveRuby)
                {
                    Debug.LogError("<action> inside <ruby> is ignored");
                    return;
                }

                var presentation = BuildActionPresentation(ctx, node, state, prompt.TintWithTextColor);
                var spriteAttributes = new Dictionary<string, string>(node.Attributes)
                {
                    ["key"] = prompt.SpriteKey!,
                };
                var block = EnsureContentBlock(ctx);
                ctx.Result.AddPlaceholder(new PlaceholderAnnotation(
                    ctx.TextLengthUtf16,
                    presentation.Width?.Value ?? 1f,
                    presentation.Height?.Value ?? 1f,
                    prompt.SpriteKey!,
                    state,
                    source: null,
                    presentation: presentation,
                    spriteRequest: new SpriteRequest(spriteAttributes, string.Empty)));
                ++block.LengthUtf16;
                ++ctx.TextLengthUtf16;
                return;
            }

            if (resolved && !string.IsNullOrEmpty(prompt.Source))
            {
                if (ctx.HasActiveRuby)
                {
                    Debug.LogError("<action> inside <ruby> is ignored");
                    return;
                }

                var presentation = BuildActionPresentation(ctx, node, state, prompt.TintWithTextColor);
                var block = EnsureContentBlock(ctx);
                ctx.Result.AddPlaceholder(new PlaceholderAnnotation(
                    ctx.TextLengthUtf16,
                    presentation.Width?.Value ?? 1f,
                    presentation.Height?.Value ?? 1f,
                    prompt.SpriteKey ?? string.Empty,
                    state,
                    source: prompt.Source,
                    presentation: presentation,
                    spriteRequest: null));
                ++block.LengthUtf16;
                ++ctx.TextLengthUtf16;
                return;
            }

            var fallbackText = prompt.FallbackText ?? (hasFallbackAttr ? fallbackAttr : $"[{actionName}]");
            AddText(ctx, state, fallbackText);
        }

        private static InlineObjectStyle BuildActionPresentation(
            Context ctx,
            XmlElementNode node,
            TextStyleState state,
            bool defaultTintWithTextColor)
        {
            var presentation = new InlineObjectStyle
            {
                Visible = state.InlineVisible,
                TintWithTextColor = defaultTintWithTextColor,
            };

            if (ctx.StyleSheet != null && ctx.StyleSheet.TryGetTagCssDeclarations("action", out var tagCss))
            {
                presentation.Apply(tagCss);
            }

            ApplyInlineObjectXmlAttributes(node.Attributes, presentation);

            if (node.Attributes.TryGetValue("class", out var classes) && ctx.StyleSheet != null)
            {
                ApplyClassTokensToInlineObject(ctx, classes, presentation);
            }

            if (node.Attributes.TryGetValue("style", out var inlineCss))
            {
                presentation.Apply(inlineCss);
            }

            presentation.InheritedTextColor = state.Color.HasValue ? (Color32)state.Color.Value : (Color32?)null;
            return presentation;
        }

        private static void ConvertWait(Context ctx, XmlElementNode node)
        {
            if (!node.IsEmptyElement && node.Children.Count > 0)
            {
                throw new InvalidCastException("<wait> must be an empty element");
            }

            float seconds;
            if (node.Attributes.TryGetValue("time", out var timeText) ||
                node.Attributes.TryGetValue("seconds", out timeText))
            {
                if (!TryParseDurationSeconds(timeText, defaultIsMilliseconds: false, out seconds))
                {
                    throw new InvalidCastException($"<wait> invalid duration '{timeText}'");
                }
            }
            else if (node.Attributes.TryGetValue("ms", out var msText))
            {
                if (!TryParseDurationSeconds(msText, defaultIsMilliseconds: true, out seconds))
                {
                    throw new InvalidCastException($"<wait> invalid ms duration '{msText}'");
                }
            }
            else
            {
                throw new InvalidCastException("<wait> requires a time, seconds, or ms attribute");
            }

            ctx.Result.AddTimelineEvent(NarrativeTimelineEvent.CreateWait(ctx.TextLengthUtf16, seconds));
        }

        private static bool TryParseDurationSeconds(string raw, bool defaultIsMilliseconds, out float seconds)
        {
            seconds = 0f;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            var trimmed = raw.Trim();
            var isMs = defaultIsMilliseconds;
            if (trimmed.EndsWith("ms", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(0, trimmed.Length - 2).Trim();
                isMs = true;
            }
            else if (trimmed.EndsWith("s", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(0, trimmed.Length - 1).Trim();
                isMs = false;
            }

            if (!float.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ||
                !float.IsFinite(parsed) || parsed < 0f)
            {
                return false;
            }

            seconds = isMs ? parsed / 1000f : parsed;
            return float.IsFinite(seconds) && seconds >= 0f;
        }

        private void ConvertSpeed(Context ctx, XmlElementNode node, TextStyleState state)
        {
            if ((!node.Attributes.TryGetValue("rate", out var rateText) &&
                 !node.Attributes.TryGetValue("value", out rateText)) ||
                !float.TryParse(rateText.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var rate) ||
                !float.IsFinite(rate) || rate <= 0f)
            {
                throw new InvalidCastException("<speed> requires a positive finite rate attribute");
            }

            ctx.Result.AddTimelineEvent(NarrativeTimelineEvent.CreateSpeed(ctx.TextLengthUtf16, rate));

            if (node.Children.Count > 0)
            {
                ApplyTagRule(ctx, "speed", state);
                if (node.Attributes.TryGetValue("class", out var classes))
                {
                    ApplyClassTokens(ctx, classes, state);
                }

                if (node.Attributes.TryGetValue("style", out var inlineCss))
                {
                    CssParser.Apply(state, inlineCss, issues: ctx.Issues);
                }

                foreach (var child in node.Children)
                {
                    ConvertChild(ctx, state, child);
                }
            }
        }

        private void ConvertEvent(Context ctx, XmlElementNode node, TextStyleState state)
        {
            string? eventId = null;
            if (node.Attributes.TryGetValue("id", out var idAttr) && !string.IsNullOrEmpty(idAttr))
            {
                eventId = idAttr;
            }
            else if (node.Attributes.TryGetValue("name", out var nameAttr) && !string.IsNullOrEmpty(nameAttr))
            {
                eventId = nameAttr;
            }

            if (string.IsNullOrEmpty(eventId))
            {
                throw new InvalidCastException("<event> requires a non-empty id or name attribute");
            }

            string? argument = null;
            if (node.Attributes.TryGetValue("arg", out var argAttr))
            {
                argument = argAttr;
            }
            else if (node.Attributes.TryGetValue("value", out var valueAttr))
            {
                argument = valueAttr;
            }

            ctx.Result.AddTimelineEvent(NarrativeTimelineEvent.CreateEvent(ctx.TextLengthUtf16, eventId!, argument));

            if (node.Children.Count > 0)
            {
                ApplyTagRule(ctx, "event", state);
                if (node.Attributes.TryGetValue("class", out var classes))
                {
                    ApplyClassTokens(ctx, classes, state);
                }

                if (node.Attributes.TryGetValue("style", out var inlineCss))
                {
                    CssParser.Apply(state, inlineCss, issues: ctx.Issues);
                }

                foreach (var child in node.Children)
                {
                    ConvertChild(ctx, state, child);
                }
            }
        }

        private static void ConvertPageBreak(Context ctx, XmlElementNode node, TextStyleState state)
        {
            if (ctx.HasActiveRuby)
            {
                throw new InvalidCastException($"<{node.Tag}> is not allowed inside <ruby>");
            }

            if (!node.IsEmptyElement && node.Children.Count > 0)
            {
                throw new InvalidCastException($"<{node.Tag}> must be an empty element");
            }

            var block = ctx.Result.AddPageBreakBlock(ctx.TextLengthUtf16);
            block.Style.InheritDefaultsFrom(ctx.Result.ParagraphStyle);
            ApplyTagRule(ctx, node.Tag, state, block.Style);

            if (node.Attributes.TryGetValue("class", out var classes))
            {
                ApplyClassTokens(ctx, classes, state, block.Style);
            }

            if (node.Attributes.TryGetValue("style", out var declarations))
            {
                CssParser.Apply(state, declarations, block.Style, ctx.AllowViewportBlockMargins, ctx.Issues);
            }

            ctx.CurrentBlock = block;
            ctx.PendingPageBreakBlock = block;
        }

        private void ConvertStyleElement(Context ctx, XmlElementNode node, TextStyleState state)
        {
            foreach (var attribute in node.Attributes)
            {
                if (attribute.Key != "name" && attribute.Key != "class" &&
                    attribute.Key != "style" && attribute.Key != "id")
                {
                    throw new InvalidCastException($"<style> does not accept the '{attribute.Key}' attribute");
                }
            }

            ApplyTagRule(ctx, "style", state);

            if (node.Attributes.TryGetValue("name", out var styleName))
            {
                ApplyClassTokens(ctx, styleName, state);
            }

            if (node.Attributes.TryGetValue("class", out var styleClass))
            {
                ApplyClassTokens(ctx, styleClass, state);
            }

            if (node.Attributes.TryGetValue("style", out var inlineDeclarations))
            {
                CssParser.Apply(state, inlineDeclarations, issues: ctx.Issues);
            }

            foreach (var child in node.Children)
            {
                ConvertChild(ctx, state, child);
            }
        }

        private static void ApplyCodeElementDefaults(TextStyleState state)
        {
            var tokens = new List<FontFamilyToken> { FontFamilyToken.Bare("monospace") };
            state.FontFamilyTokens = tokens;
            state.FontFamilies = FontFamilyParser.ToSourceFamilyList(tokens);
            state.TextTransform = TextTransform.None;
        }

        private static void ApplyFontElementAttributes(XmlElementNode node, TextStyleState state)
        {
            if (node.Attributes.TryGetValue("color", out var color))
            {
                if (TextEffectCssParser.TryParseCssColor(color, out var parsedColor))
                {
                    state.Color = parsedColor;
                }
            }

            if (node.Attributes.TryGetValue("size", out var size))
            {
                if (TryParseFontSize(size, out var result))
                {
                    state.FontSize = result;
                }
            }

            if (node.Attributes.TryGetValue("weight", out var weight))
            {
                if (TryParseFontWeight(weight, out var result))
                {
                    state.FontWeight = result;
                }
            }

            if (node.Attributes.TryGetValue("face", out var face)
                && FontFamilyParser.TryParseFontFamilyList(face, out var fontFamilies))
            {
                state.FontFamilyTokens = fontFamilies;
                state.FontFamilies = FontFamilyParser.ToSourceFamilyList(fontFamilies);
            }
        }

        private static void ApplySpanElementAttributes(XmlElementNode node, TextStyleState state)
        {
            if (node.Attributes.TryGetValue("cspace", out var cspace)
                && TryParseFloat(cspace, out var letterSpacing))
            {
                state.LetterSpacing = letterSpacing;
            }

            if (node.Attributes.TryGetValue("voffset", out var voffset)
                && TryParseFloat(voffset, out var baselineShift))
            {
                state.BaselineShift = baselineShift;
            }

            if (node.Attributes.TryGetValue("fscale", out var fscale)
                && TryParseFloat(fscale, out var fontSizeScale)
                && fontSizeScale > 0)
            {
                state.FontSizeScale = fontSizeScale;
            }

            if (node.Attributes.TryGetValue("lheight", out var lineHeight)
                && TryParseFloat(lineHeight, out var lineHeightValue)
                && lineHeightValue > 0)
            {
                state.LineHeight = lineHeightValue;
            }

            if (node.Attributes.TryGetValue("alpha", out var alpha)
                && TryParseFloat(alpha, out var alphaValue)
                && alphaValue >= 0 && alphaValue <= 1)
            {
                state.Alpha = alphaValue;
            }

            if (node.Attributes.TryGetValue("voffset-em", out var voffsetEm)
                && TryParseFloat(voffsetEm, out var baselineShiftEm))
            {
                state.BaselineShiftEm = baselineShiftEm;
            }

            if (node.Attributes.TryGetValue("lang", out var lang) && !string.IsNullOrWhiteSpace(lang))
            {
                state.Locale = lang;
            }

            if (node.Attributes.TryGetValue("face", out var face)
                && FontFamilyParser.TryParseFontFamilyList(face, out var fontFamilies))
            {
                state.FontFamilyTokens = fontFamilies;
                state.FontFamilies = FontFamilyParser.ToSourceFamilyList(fontFamilies);
            }

            if (node.Attributes.TryGetValue("weight", out var weight)
                && TryParseFontWeight(weight, out var fontWeight))
            {
                state.FontWeight = fontWeight;
            }

            if (node.Attributes.TryGetValue("width", out var width)
                && TryParseEnum(width, out FontWidth fontWidth))
            {
                state.FontWidth = fontWidth;
            }

            if (node.Attributes.TryGetValue("slant", out var slant)
                && TryParseEnum(slant, out FontSlant fontSlant))
            {
                state.FontSlant = fontSlant;
            }
        }

        private static bool TryResolveCustomTagHandler(Context ctx, string tagName, out IXmlTagHandler? handler)
        {
            handler = null;
            if (ctx.CustomTagHandlers != null)
            {
                for (var index = ctx.CustomTagHandlers.Count - 1; index >= 0; --index)
                {
                    var candidate = ctx.CustomTagHandlers[index];
                    if (candidate != null &&
                        string.Equals(candidate.TagName, tagName, StringComparison.OrdinalIgnoreCase))
                    {
                        handler = candidate;
                        return true;
                    }
                }
            }

            return RichTextTagRegistry.TryGetHandler(tagName, out handler) && handler != null;
        }

        private static void ApplyTagRule(
            Context ctx,
            string tagName,
            TextStyleState state,
            ParagraphStyleState? paragraphStyle = null)
        {
            if (ctx.StyleSheet == null || !ctx.StyleSheet.TryGetTagCssDeclarations(tagName, out var css))
            {
                return;
            }

            CssParser.Apply(state, css, paragraphStyle, ctx.AllowViewportBlockMargins, ctx.Issues);
        }

        internal static void ApplyClassTokens(
            Context ctx,
            string rawClasses,
            TextStyleState state,
            ParagraphStyleState? paragraphStyle = null,
            InlineObjectStyle? inlineObjectStyle = null)
        {
            if (ctx.StyleSheet == null || string.IsNullOrWhiteSpace(rawClasses))
            {
                return;
            }

            var position = 0;
            while (position < rawClasses.Length)
            {
                while (position < rawClasses.Length && char.IsWhiteSpace(rawClasses[position]))
                {
                    position++;
                }

                if (position == rawClasses.Length)
                {
                    break;
                }

                var start = position;
                while (position < rawClasses.Length && !char.IsWhiteSpace(rawClasses[position]))
                {
                    position++;
                }

                var token = rawClasses.Substring(start, position - start);
                if (ctx.StyleSheet.TryGetClassCssDeclarations(token, out var css))
                {
                    CssParser.Apply(state, css, paragraphStyle, ctx.AllowViewportBlockMargins, ctx.Issues);
                    if (inlineObjectStyle != null)
                    {
                        inlineObjectStyle.Visible = state.InlineVisible;
                        inlineObjectStyle.Apply(css);
                    }
                }
            }
        }

        private static void ApplyClassTokensToInlineObject(
            Context ctx,
            string rawClasses,
            InlineObjectStyle inlineObjectStyle)
        {
            if (ctx.StyleSheet == null || string.IsNullOrWhiteSpace(rawClasses))
            {
                return;
            }

            var position = 0;
            while (position < rawClasses.Length)
            {
                while (position < rawClasses.Length && char.IsWhiteSpace(rawClasses[position]))
                {
                    position++;
                }

                if (position == rawClasses.Length)
                {
                    break;
                }

                var start = position;
                while (position < rawClasses.Length && !char.IsWhiteSpace(rawClasses[position]))
                {
                    position++;
                }

                var token = rawClasses.Substring(start, position - start);
                if (ctx.StyleSheet.TryGetClassCssDeclarations(token, out var css))
                {
                    inlineObjectStyle.Apply(css);
                }
            }
        }

        internal static void CollectTateChuYokoRanges(ParagraphPayload payload)
        {
            foreach (var block in payload.Blocks)
            {
                if (block.LengthUtf16 <= 0) continue;

                var chars = new char[block.LengthUtf16];
                var groupable = new bool[block.LengthUtf16];
                var combineAll = new bool[block.LengthUtf16];
                var combineDigits = new int[block.LengthUtf16];
                var sizing = new TateChuYokoSizing[block.LengthUtf16];
                var placeholders = new List<int>();
                foreach (var placeholder in payload.Placeholders)
                {
                    if (block.ContainsRange(placeholder.StartUtf16, placeholder.EndUtf16))
                    {
                        placeholders.Add(placeholder.StartUtf16);
                    }
                }

                placeholders.Sort();
                var nextPlaceholder = 0;
                var cursor = block.StartUtf16;

                void ConsumePlaceholders()
                {
                    while (nextPlaceholder < placeholders.Count && placeholders[nextPlaceholder] == cursor)
                    {
                        var placeholderPos = cursor - block.StartUtf16;
                        if (placeholderPos >= 0 && placeholderPos < chars.Length)
                        {
                            chars[placeholderPos] = '\uFFFC';
                        }

                        ++cursor;
                        ++nextPlaceholder;
                    }
                }

                foreach (var segment in block.Segments)
                {
                    var content = segment.Content ?? string.Empty;
                    var isAll = segment.TextStyle?.TextCombineUprightAll == true;
                    var maxDigits = !isAll && segment.TextStyle?.CombineUprightDigits is int digits && digits >= 2
                        ? digits
                        : 0;
                    var segmentSizing = segment.TextStyle?.TextCombineUprightSizing ??
                                        TateChuYokoSizing.Squeeze;
                    var offset = 0;
                    while (offset < content.Length)
                    {
                        ConsumePlaceholders();
                        var position = cursor - block.StartUtf16;
                        if (position < 0 || position >= block.LengthUtf16)
                        {
                            throw new InvalidOperationException("Invalid tate-chu-yoko source position");
                        }

                        var character = content[offset];
                        chars[position] = character;
                        groupable[position] = character != '\n' && character != '\r';
                        combineAll[position] = isAll;
                        combineDigits[position] = maxDigits;
                        sizing[position] = segmentSizing;
                        ++cursor;
                        ++offset;
                    }
                }

                ConsumePlaceholders();

                foreach (var ruby in payload.RubyAnnotations)
                {
                    if (!block.ContainsRange(ruby.StartUtf16, ruby.EndUtf16)) continue;
                    var start = ruby.StartUtf16 - block.StartUtf16;
                    var end = ruby.EndUtf16 - block.StartUtf16;
                    for (var index = start; index < end; ++index)
                    {
                        groupable[index] = false;
                    }
                }

                var pos = 0;
                while (pos < groupable.Length)
                {
                    if (!groupable[pos])
                    {
                        pos++;
                        continue;
                    }

                    if (combineAll[pos])
                    {
                        var groupStart = pos;
                        var groupSizing = sizing[pos];
                        pos++;
                        while (pos < groupable.Length &&
                               groupable[pos] &&
                               combineAll[pos] &&
                               sizing[pos] == groupSizing)
                        {
                            pos++;
                        }

                        payload.AddTateChuYoko(new TateChuYokoAnnotation(
                            block.StartUtf16 + groupStart,
                            block.StartUtf16 + pos,
                            groupSizing));
                        continue;
                    }

                    if (chars[pos] >= '0' && chars[pos] <= '9')
                    {
                        var digitStart = pos;
                        pos++;
                        while (pos < chars.Length &&
                               !combineAll[pos] &&
                               chars[pos] >= '0' && chars[pos] <= '9')
                        {
                            pos++;
                        }

                        var runLen = pos - digitStart;
                        if (runLen >= 2 && runLen <= 4)
                        {
                            var canCombine = true;
                            for (var k = digitStart; k < pos; ++k)
                            {
                                if (!groupable[k] || combineDigits[k] < runLen)
                                {
                                    canCombine = false;
                                    break;
                                }
                            }

                            if (canCombine)
                            {
                                payload.AddTateChuYoko(new TateChuYokoAnnotation(
                                    block.StartUtf16 + digitStart,
                                    block.StartUtf16 + pos,
                                    sizing[digitStart]));
                            }
                        }

                        continue;
                    }

                    pos++;
                }
            }
        }

        internal static void CollectOrientationRanges(ParagraphPayload payload)
        {
            foreach (var block in payload.Blocks)
            {
                if (block.LengthUtf16 <= 0) continue;

                var orientation = new VerticalTextOrientation[block.LengthUtf16];
                var active = new bool[block.LengthUtf16];
                var placeholders = new List<int>();
                foreach (var placeholder in payload.Placeholders)
                {
                    if (block.ContainsRange(placeholder.StartUtf16, placeholder.EndUtf16))
                    {
                        placeholders.Add(placeholder.StartUtf16);
                    }
                }

                placeholders.Sort();
                var nextPlaceholder = 0;
                var cursor = block.StartUtf16;

                void ConsumePlaceholders()
                {
                    while (nextPlaceholder < placeholders.Count &&
                           placeholders[nextPlaceholder] == cursor)
                    {
                        ++cursor;
                        ++nextPlaceholder;
                    }
                }

                foreach (var segment in block.Segments)
                {
                    var content = segment.Content ?? string.Empty;
                    var segmentOrientation = segment.TextStyle?.TextOrientation ??
                                             VerticalTextOrientation.Mixed;
                    var offset = 0;
                    while (offset < content.Length)
                    {
                        ConsumePlaceholders();
                        var position = cursor - block.StartUtf16;
                        if (position < 0 || position >= block.LengthUtf16)
                        {
                            throw new InvalidOperationException("Invalid text-orientation source position");
                        }

                        active[position] = true;
                        orientation[position] = segmentOrientation;
                        ++cursor;
                        ++offset;
                    }
                }

                ConsumePlaceholders();

                var groupStart = -1;
                var groupOrientation = VerticalTextOrientation.Mixed;
                for (var index = 0; index <= active.Length; ++index)
                {
                    var participates = index < active.Length && active[index] &&
                                       orientation[index] != VerticalTextOrientation.Mixed;
                    if (participates && groupStart >= 0 && orientation[index] == groupOrientation)
                    {
                        continue;
                    }

                    if (groupStart >= 0)
                    {
                        payload.AddOrientation(new OrientationAnnotation(
                            block.StartUtf16 + groupStart, block.StartUtf16 + index, groupOrientation));
                        groupStart = -1;
                    }

                    if (participates)
                    {
                        groupStart = index;
                        groupOrientation = orientation[index];
                    }
                }
            }
        }

        internal static void CollectNoWrapRanges(ParagraphPayload payload)
        {
            foreach (var block in payload.Blocks)
            {
                if (block.LengthUtf16 <= 0) continue;

                var noWrap = new bool[block.LengthUtf16];
                var placeholders = new List<PlaceholderAnnotation>();
                foreach (var placeholder in payload.Placeholders)
                {
                    if (block.ContainsRange(placeholder.StartUtf16, placeholder.EndUtf16))
                    {
                        placeholders.Add(placeholder);
                    }
                }

                placeholders.Sort((left, right) => left.StartUtf16.CompareTo(right.StartUtf16));
                var nextPlaceholder = 0;
                var cursor = block.StartUtf16;

                void ConsumePlaceholders()
                {
                    while (nextPlaceholder < placeholders.Count &&
                           placeholders[nextPlaceholder].StartUtf16 == cursor)
                    {
                        noWrap[cursor - block.StartUtf16] = placeholders[nextPlaceholder].TextStyle.NoWrap;
                        ++cursor;
                        ++nextPlaceholder;
                    }
                }

                foreach (var segment in block.Segments)
                {
                    var content = segment.Content ?? string.Empty;
                    var segmentNoWrap = segment.TextStyle?.NoWrap == true;
                    var offset = 0;
                    while (offset < content.Length)
                    {
                        ConsumePlaceholders();
                        var position = cursor - block.StartUtf16;
                        if (position < 0 || position >= block.LengthUtf16)
                        {
                            throw new InvalidOperationException("Invalid white-space source position");
                        }

                        noWrap[position] = segmentNoWrap;
                        ++cursor;
                        ++offset;
                    }
                }

                ConsumePlaceholders();

                var groupStart = -1;
                for (var index = 0; index <= noWrap.Length; ++index)
                {
                    var active = index < noWrap.Length && noWrap[index];
                    if (active && groupStart < 0)
                    {
                        groupStart = index;
                    }
                    else if (!active && groupStart >= 0)
                    {
                        payload.AddNoWrap(new NoWrapAnnotation(
                            block.StartUtf16 + groupStart, block.StartUtf16 + index));
                        groupStart = -1;
                    }
                }
            }
        }

        private void ConvertRuby(Context ctx, XmlElementNode node, TextStyleState state)
        {
            if (ctx.HasActiveRuby)
            {
                throw new InvalidCastException("nested <ruby> elements are not supported");
            }

            if (node.IsEmptyElement)
            {
                throw new InvalidCastException("<ruby> must use an explicit closing tag");
            }

            ValidateRubyElementAttributes(node, "<ruby>");

            var baseRubyStyle = RubyCssParser.CreateDefault();
            ApplyRubyElementStyles(ctx, node, "ruby", state, baseRubyStyle, out var baseExplicitRubySize);

            var rtNodes = new List<(XmlElementNode Node, int Index)>(2);
            for (var index = 0; index < node.Children.Count; index++)
            {
                if (node.Children[index] is XmlElementNode element && element.Tag == "rt")
                {
                    if (rtNodes.Count >= 2)
                    {
                        throw new InvalidCastException("<ruby> accepts at most two <rt> elements");
                    }

                    rtNodes.Add((element, index));
                }
            }

            if (rtNodes.Count == 0)
            {
                throw new InvalidCastException("<ruby> requires one <rt> element");
            }

            var firstRtIndex = rtNodes[0].Index;
            for (var index = firstRtIndex; index < node.Children.Count; index++)
            {
                if (node.Children[index] is XmlElementNode element)
                {
                    if (element.Tag == "rt")
                    {
                        continue;
                    }

                    if (element.Tag == "rp")
                    {
                        ValidateRubyFallback(element);
                        continue;
                    }
                }

                throw new InvalidCastException("only <rp> fallback content and up to two <rt> elements may follow base text");
            }

            var parsedAnnotations = new List<(string Text, RubyStyle Style, List<RubyTextRun> Runs)>(rtNodes.Count);
            for (var rtOrder = 0; rtOrder < rtNodes.Count; ++rtOrder)
            {
                var rtNode = rtNodes[rtOrder].Node;
                var rtRubyStyle = RubyCssParser.Clone(baseRubyStyle);
                if (rtNodes.Count == 2)
                {
                    rtRubyStyle.Position = rtOrder == 0 ? RubyPosition.Above : RubyPosition.Below;
                }

                var rtTextStyle = state.Clone();
                var (rtText, rtRuns) = ReadRubyAnnotation(
                    ctx,
                    rtNode,
                    state,
                    rtTextStyle,
                    rtRubyStyle,
                    baseExplicitRubySize);
                parsedAnnotations.Add((rtText, rtRubyStyle, rtRuns));
            }

            if (parsedAnnotations.Count == 2 &&
                parsedAnnotations[0].Style.Position == parsedAnnotations[1].Style.Position)
            {
                throw new InvalidOperationException(
                    "Dual-side <ruby> requires one Above and one Below <rt> annotation.");
            }

            var startUtf16 = ctx.TextLengthUtf16;
            ctx.HasActiveRuby = true;
            try
            {
                for (var index = 0; index < firstRtIndex; index++)
                {
                    if (node.Children[index] is XmlElementNode fallback && fallback.Tag == "rp")
                    {
                        ValidateRubyFallback(fallback);
                        continue;
                    }

                    ConvertChild(ctx, state, node.Children[index]);
                }
            }
            finally
            {
                ctx.HasActiveRuby = false;
            }

            if (startUtf16 == ctx.TextLengthUtf16)
            {
                throw new InvalidCastException("<ruby> requires non-empty base text");
            }

            for (var index = 0; index < parsedAnnotations.Count; ++index)
            {
                var item = parsedAnnotations[index];
                ctx.Result.AddRuby(new RubyAnnotation(startUtf16, ctx.TextLengthUtf16, item.Text, item.Style, item.Runs));
            }
        }

        private static void ValidateRubyElementAttributes(XmlElementNode node, string tagDisplay)
        {
            foreach (var attribute in node.Attributes)
            {
                if (attribute.Key != "style" && attribute.Key != "id" && attribute.Key != "class")
                {
                    throw new InvalidCastException($"{tagDisplay} does not accept the '{attribute.Key}' attribute");
                }
            }
        }

        private static void ApplyRubyElementStyles(
            Context ctx,
            XmlElementNode node,
            string tagName,
            TextStyleState textState,
            RubyStyle rubyStyle,
            out bool explicitRubySize)
        {
            explicitRubySize = false;
            if (ctx.StyleSheet != null)
            {
                if (ctx.StyleSheet.TryGetTagCssDeclarations(tagName, out var tagCss))
                {
                    CssParser.Apply(textState, tagCss, issues: ctx.Issues);
                    RubyCssParser.Apply(rubyStyle, tagCss, allowTextCssProperties: true, out _, out var tagExplicitSize);
                    explicitRubySize |= tagExplicitSize;
                }

                if (node.Attributes.TryGetValue("class", out var rawClasses) && !string.IsNullOrWhiteSpace(rawClasses))
                {
                    var position = 0;
                    while (position < rawClasses.Length)
                    {
                        while (position < rawClasses.Length && char.IsWhiteSpace(rawClasses[position])) position++;
                        if (position == rawClasses.Length) break;
                        var start = position;
                        while (position < rawClasses.Length && !char.IsWhiteSpace(rawClasses[position])) position++;
                        var token = rawClasses.Substring(start, position - start);
                        if (ctx.StyleSheet.TryGetClassCssDeclarations(token, out var classCss))
                        {
                            CssParser.Apply(textState, classCss, issues: ctx.Issues);
                            RubyCssParser.Apply(rubyStyle, classCss, allowTextCssProperties: true, out _, out var classExplicitSize);
                            explicitRubySize |= classExplicitSize;
                        }
                    }
                }
            }

            if (node.Attributes.TryGetValue("style", out var inlineCss))
            {
                CssParser.Apply(textState, inlineCss, issues: ctx.Issues);
                RubyCssParser.Apply(rubyStyle, inlineCss, allowTextCssProperties: true, out _, out var inlineExplicitSize);
                explicitRubySize |= inlineExplicitSize;
            }
        }

        private static void ValidateRubyFallback(XmlElementNode node)
        {
            if (node.IsEmptyElement || node.Attributes.Count != 0 || node.Children.Count == 0)
            {
                throw new InvalidCastException("<rp> must be non-empty and does not accept attributes");
            }

            foreach (var child in node.Children)
            {
                if (child is not XmlTextNode)
                {
                    throw new InvalidCastException("<rp> only accepts plain text");
                }
            }
        }

        internal void ConvertChildInternal(Context ctx, TextStyleState state, XmlNode child)
        {
            ConvertChild(ctx, state, child);
        }

        private void ConvertChild(Context ctx, TextStyleState state, XmlNode child)
        {
            if (child is XmlElementNode element)
            {
                ctx.TextStyleState = state;
                var elementOccurrence = BeginElement(ctx, element);
                try
                {
                    ConvertToSegments(ctx, element);
                }
                finally
                {
                    if (elementOccurrence >= 0)
                    {
                        EndElement(ctx, elementOccurrence);
                    }
                }
            }
            else if (child is XmlTextNode textNode)
            {
                AddText(ctx, state, textNode.Text);
            }
        }

        private static int BeginElement(Context ctx, XmlElementNode node)
        {
            if (!node.Attributes.TryGetValue("id", out var id))
            {
                return -1;
            }

            if (string.IsNullOrEmpty(id))
            {
                throw new InvalidCastException($"<{node.Tag}> id must be non-empty when provided");
            }

            return ctx.Result.BeginElement(id, ctx.TextLengthUtf16);
        }

        private static void EndElement(Context ctx, int occurrence)
        {
            var element = ctx.Result.Elements[occurrence];
            var blockIndex = -1;
            if (element.StartUtf16 == ctx.TextLengthUtf16)
            {
                if (ctx.CurrentBlock != null)
                {
                    for (var index = 0; index < ctx.Result.Blocks.Count; ++index)
                    {
                        if (ReferenceEquals(ctx.Result.Blocks[index], ctx.CurrentBlock))
                        {
                            blockIndex = index;
                            break;
                        }
                    }
                }
                else
                {
                    for (var index = ctx.Result.Blocks.Count - 1; index >= 0; --index)
                    {
                        if (ctx.Result.Blocks[index].StartUtf16 == element.StartUtf16)
                        {
                            blockIndex = index;
                            break;
                        }
                    }
                }
            }

            ctx.Result.EndElement(occurrence, ctx.TextLengthUtf16, blockIndex);
        }

        private static (string Text, List<RubyTextRun> Runs) ReadRubyAnnotation(
            Context ctx,
            XmlElementNode rtNode,
            TextStyleState baseState,
            TextStyleState rtState,
            RubyStyle rtRubyStyle,
            bool baseExplicitRubySize)
        {
            if (rtNode.IsEmptyElement)
            {
                throw new InvalidCastException("<rt> must be non-empty");
            }

            ValidateRubyElementAttributes(rtNode, "<rt>");
            rtState.FontSize = null;
            rtState.FontSizeScale = null;
            ApplyRubyElementStyles(ctx, rtNode, "rt", rtState, rtRubyStyle, out var rtExplicitRubySize);
            if (!baseExplicitRubySize && !rtExplicitRubySize)
            {
                if (rtState.FontSizeScale.HasValue &&
                    !float.IsNaN(rtState.FontSizeScale.Value) &&
                    !float.IsInfinity(rtState.FontSizeScale.Value) &&
                    rtState.FontSizeScale.Value > 0f)
                {
                    rtRubyStyle.FontSizeMultiplier = rtState.FontSizeScale.Value;
                }
                else if (rtState.FontSize.HasValue &&
                         !float.IsNaN(rtState.FontSize.Value) &&
                         !float.IsInfinity(rtState.FontSize.Value) &&
                         rtState.FontSize.Value > 0f &&
                         baseState.FontSize.HasValue &&
                         !float.IsNaN(baseState.FontSize.Value) &&
                         !float.IsInfinity(baseState.FontSize.Value) &&
                         baseState.FontSize.Value > 0f)
                {
                    var baseScale = baseState.FontSizeScale.HasValue &&
                                    !float.IsNaN(baseState.FontSizeScale.Value) &&
                                    !float.IsInfinity(baseState.FontSizeScale.Value) &&
                                    baseState.FontSizeScale.Value > 0f
                        ? baseState.FontSizeScale.Value
                        : 1f;
                    var ratio = rtState.FontSize.Value / (baseState.FontSize.Value * baseScale);
                    if (!float.IsNaN(ratio) && !float.IsInfinity(ratio) && ratio > 0f)
                    {
                        rtRubyStyle.FontSizeMultiplier = ratio;
                    }
                }
            }

            var fullText = new StringBuilder();
            var runs = new List<RubyTextRun>();
            CollectRubyRuns(ctx, rtNode, rtState, fullText, runs);

            var text = fullText.ToString();
            if (text.Length == 0 || text.IndexOfAny(new[] { '\r', '\n', '\t' }) >= 0)
            {
                throw new InvalidCastException("<rt> must contain non-empty single-line text without tabs");
            }

            return (text, runs);
        }

        private static void CollectRubyRuns(
            Context ctx,
            XmlElementNode parent,
            TextStyleState currentStyle,
            StringBuilder fullText,
            List<RubyTextRun> runs)
        {
            for (var index = 0; index < parent.Children.Count; ++index)
            {
                var child = parent.Children[index];
                if (child is XmlTextNode textNode)
                {
                    var piece = textNode.Text;
                    if (string.IsNullOrEmpty(piece))
                    {
                        continue;
                    }

                    if (currentStyle.TextTransform == TextTransform.Lowercase ||
                        currentStyle.TextTransform == TextTransform.Uppercase)
                    {
                        piece = TransformCase(piece, currentStyle.TextTransform, currentStyle.Locale ?? ctx.Locale);
                    }

                    fullText.Append(piece);
                    Color32? runColor = currentStyle.Color.HasValue ? (Color32)currentStyle.Color.Value : (Color32?)null;
                    var candidate = new RubyTextRun(piece, runColor, currentStyle.FontWeight, currentStyle.FontSlant);
                    if (runs.Count > 0 && CanMergeRubyRuns(runs[runs.Count - 1], candidate))
                    {
                        var prev = runs[runs.Count - 1];
                        runs[runs.Count - 1] = new RubyTextRun(
                            prev.Text + candidate.Text,
                            prev.Color,
                            prev.FontWeight,
                            prev.FontSlant);
                    }
                    else
                    {
                        runs.Add(candidate);
                    }

                    continue;
                }

                if (child is XmlElementNode element)
                {
                    var nestedStyle = currentStyle.Clone();
                    switch (element.Tag)
                    {
                        case "b":
                        case "strong":
                            nestedStyle.FontWeight = FontWeight.Bold;
                            ApplyTagRule(ctx, element.Tag, nestedStyle);
                            break;
                        case "i":
                        case "em":
                            nestedStyle.FontSlant = FontSlant.Italic;
                            ApplyTagRule(ctx, element.Tag, nestedStyle);
                            break;
                        case "u":
                            nestedStyle.Underline = true;
                            ApplyTagRule(ctx, element.Tag, nestedStyle);
                            break;
                        case "s":
                        case "del":
                            nestedStyle.Strikethrough = true;
                            ApplyTagRule(ctx, element.Tag, nestedStyle);
                            break;
                        case "mark":
                            nestedStyle.BackgroundColor = new Color32(255, 255, 0, 255);
                            ApplyTagRule(ctx, element.Tag, nestedStyle);
                            break;
                        case "code":
                            ApplyCodeElementDefaults(nestedStyle);
                            ApplyTagRule(ctx, element.Tag, nestedStyle);
                            break;
                        case "font":
                            ApplyTagRule(ctx, "font", nestedStyle);
                            ApplyFontElementAttributes(element, nestedStyle);
                            break;
                        case "span":
                            ApplyTagRule(ctx, "span", nestedStyle);
                            ApplySpanElementAttributes(element, nestedStyle);
                            break;
                        case "style":
                            ApplyTagRule(ctx, "style", nestedStyle);
                            if (element.Attributes.TryGetValue("name", out var styleName))
                            {
                                ApplyClassTokens(ctx, styleName, nestedStyle);
                            }
                            break;
                        default:
                            throw new InvalidCastException($"<{element.Tag}> is not supported inside <rt>");
                    }

                    if (element.Attributes.TryGetValue("class", out var classes))
                    {
                        ApplyClassTokens(ctx, classes, nestedStyle);
                    }

                    if (element.Attributes.TryGetValue("style", out var inlineCss))
                    {
                        CssParser.Apply(nestedStyle, inlineCss, issues: ctx.Issues);
                    }

                    CollectRubyRuns(ctx, element, nestedStyle, fullText, runs);
                }
            }
        }

        private static bool CanMergeRubyRuns(RubyTextRun left, RubyTextRun right)
        {
            if (left.FontWeight != right.FontWeight || left.FontSlant != right.FontSlant)
            {
                return false;
            }

            if (left.Color.HasValue != right.Color.HasValue)
            {
                return false;
            }

            if (!left.Color.HasValue)
            {
                return true;
            }

            var a = left.Color.Value;
            var b = right.Color!.Value;
            return a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
        }

        private static void ValidateAnchor(XmlElementNode node, out string href, out string id)
        {
            if (node.IsEmptyElement)
            {
                throw new InvalidCastException("<a> must use an explicit closing tag");
            }

            if (!node.Attributes.TryGetValue("href", out href) || string.IsNullOrEmpty(href))
            {
                throw new InvalidCastException("<a> requires a non-empty href attribute");
            }

            var hasId = node.Attributes.TryGetValue("id", out id);
            if (hasId && string.IsNullOrEmpty(id))
            {
                throw new InvalidCastException("<a> id must be non-empty when provided");
            }

            id = hasId ? id : "";
            var hasStyle = node.Attributes.ContainsKey("style");
            var hasClass = node.Attributes.ContainsKey("class");
            var expectedAttributeCount = 1 + (hasId ? 1 : 0) + (hasStyle ? 1 : 0) + (hasClass ? 1 : 0);
            if (node.Attributes.Count != expectedAttributeCount)
            {
                throw new InvalidCastException(
                    "<a> only accepts href and optional id, class, and style attributes");
            }
        }

        internal static ParagraphBlock EnsureContentBlock(Context ctx)
        {
            var block = ctx.CurrentBlock;
            if (block == null)
            {
                block = ctx.Result.AddBlock(false, ctx.TextLengthUtf16);
                block.Style.InheritDefaultsFrom(ctx.Result.ParagraphStyle);
                ctx.CurrentBlock = block;
            }

            ctx.PendingPageBreakBlock = null;
            return block;
        }

        internal static void AddTextInternal(Context ctx, TextStyleState state, string text)
        {
            AddText(ctx, state, text);
        }

        private static void AddText(Context ctx, TextStyleState state, string text)
        {
            var block = EnsureContentBlock(ctx);

            if (state.TextTransform == TextTransform.SmallCaps && text.Length > 0)
            {
                var runStart = 0;
                while (runStart < text.Length)
                {
                    var isLowercase = char.IsLower(text[runStart]);
                    var runEnd = runStart + 1;
                    while (runEnd < text.Length && char.IsLower(text[runEnd]) == isLowercase)
                    {
                        runEnd++;
                    }

                    var runText = text.Substring(runStart, runEnd - runStart);
                    var runState = state;
                    if (isLowercase)
                    {
                        runText = TransformCase(runText, TextTransform.Uppercase,
                            state.Locale ?? ctx.Locale);
                        runState = state.Clone();
                        runState.IsSmallCapsLowercase = true;
                    }

                    AddTextSegment(ctx, block, runState, runText);
                    runStart = runEnd;
                }

                return;
            }

            if (state.TextTransform == TextTransform.Lowercase ||
                state.TextTransform == TextTransform.Uppercase)
            {
                text = TransformCase(text, state.TextTransform, state.Locale ?? ctx.Locale);
            }

            AddTextSegment(ctx, block, state, text);
        }

        private static void AddTextSegment(Context ctx, ParagraphBlock block, TextStyleState state,
            string text)
        {
            block.Segments.Add(TextSegment.MakeText(state, text));
            block.LengthUtf16 += text.Length;
            ctx.TextLengthUtf16 += text.Length;
        }

        private static string TransformCase(string text, TextTransform textTransform, string locale)
        {
            return textTransform == TextTransform.Uppercase
                ? text.IcuToUpper(locale)
                : text.IcuToLower(locale);
        }

        private static readonly CultureInfo ParseCulture = CultureInfo.GetCultureInfo("en");

        private static bool TryParseFloat(string value, out float result)
        {
            return float.TryParse(value, NumberStyles.Any, ParseCulture, out result);
        }

        private static bool TryParseFontSize(string value, out float result)
        {
            return TryParseFloat(value, out result) && result > 0;
        }

        private static bool TryParseFontWeight(string value, out int result)
        {
            return int.TryParse(value, NumberStyles.Integer, ParseCulture, out result)
                   && result > FontWeight.Invisible
                   && result <= FontWeight.ExtraBlack;
        }

        private static bool TryParseEnum<T>(string value, out T result)
            where T : struct
        {
            try
            {
                var parsed = (T)Enum.Parse(typeof(T), value, true);
                if (Enum.IsDefined(typeof(T), parsed))
                {
                    result = parsed;
                    return true;
                }
            }
            catch (Exception)
            {
                // ignored
            }

            result = default;
            return false;
        }
    }
}
