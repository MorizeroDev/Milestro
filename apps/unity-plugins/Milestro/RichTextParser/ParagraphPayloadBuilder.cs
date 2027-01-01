#nullable enable
using System;
using System.Globalization;
using Milestro.Model;
using Milestro.ResourceManagement;
using Milestro.Skia.TextLayout;
using Milestro.Unicode;
using UnityEngine;

namespace Milestro.RichTextParser
{
    /// <summary>
    /// Incrementally builds a <see cref="ParagraphPayload"/>. Tracks UTF-16 offsets, block
    /// boundaries, and link ordering so <see cref="IRichTextParser"/> implementations only
    /// describe content. Create one per parse.
    /// </summary>
    public sealed class ParagraphPayloadBuilder
    {
        private readonly ParagraphPayload payload = new ParagraphPayload();
        private readonly string locale;
        private ParagraphBlock? currentBlock;
        private int textLengthUtf16;
        private int noWrapStartUtf16 = -1;
        private int noWrapEndUtf16 = -1;
        private int linkStartUtf16 = -1;
        private string? linkHref;
        private string? linkId;
        private int linkElementOccurrence = -1;
        private bool needsTateChuYokoCollection;
        private bool needsOrientationCollection;

        public ParagraphPayloadBuilder(string locale = "en")
        {
            this.locale = locale ?? "en";
        }

        public int CurrentUtf16Offset => textLengthUtf16;

        /// <summary>
        /// Starts a new block-level paragraph. Content appended afterwards belongs to the
        /// new block. Blocks stack with no implicit separator.
        /// </summary>
        public ParagraphPayloadBuilder BeginBlock()
        {
            CloseNoWrap();
            currentBlock = payload.AddBlock(true, textLengthUtf16);
            return this;
        }

        public ParagraphPayloadBuilder BeginBlock(ParagraphStyleState style, TextStyleState textStyle)
        {
            if (style == null) throw new ArgumentNullException(nameof(style));
            if (textStyle == null) throw new ArgumentNullException(nameof(textStyle));
            BeginBlock();
            currentBlock!.Style.CopyFrom(style, textStyle);
            return this;
        }

        /// <summary>
        /// Starts a new explicit block-level paragraph with <see cref="ParagraphBlock.ForcePageBreak"/>
        /// set to <c>true</c>, even if the previous block was empty.
        /// </summary>
        public ParagraphPayloadBuilder BeginPageBreakBlock()
        {
            CloseNoWrap();
            currentBlock = payload.AddPageBreakBlock(textLengthUtf16);
            return this;
        }

        public ParagraphPayloadBuilder BeginPageBreakBlock(ParagraphStyleState style, TextStyleState textStyle)
        {
            if (style == null) throw new ArgumentNullException(nameof(style));
            if (textStyle == null) throw new ArgumentNullException(nameof(textStyle));
            BeginPageBreakBlock();
            currentBlock!.Style.CopyFrom(style, textStyle);
            return this;
        }

        public ParagraphPayloadBuilder AppendImage(string source, TextStyleState? style = null)
        {
            if (string.IsNullOrEmpty(source)) throw new ArgumentException("Image source must not be empty.", nameof(source));
            var effectiveStyle = style?.Clone() ?? new TextStyleState();
            var presentation = new InlineObjectStyle
            {
                Visible = effectiveStyle.InlineVisible,
                InheritedTextColor = effectiveStyle.Color.HasValue ? (Color32)effectiveStyle.Color.Value : (Color32?)null,
            };
            var block = EnsureBlock();
            var startUtf16 = textLengthUtf16;
            payload.AddPlaceholder(new PlaceholderAnnotation(startUtf16, 1f, 1f,
                "", effectiveStyle, source, presentation));
            ++block.LengthUtf16;
            ++textLengthUtf16;
            TrackNoWrap(style, startUtf16);
            return this;
        }

        public ParagraphPayloadBuilder EndBlock()
        {
            CloseNoWrap();
            currentBlock = null;
            return this;
        }

        public ParagraphPayloadBuilder AppendSprite(SpriteRequest request, TextStyleState? style = null)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            var effectiveStyle = style?.Clone() ?? new TextStyleState();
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
                ParseSpriteAnimationAttributes(request.Attributes, out var cols, out var rows, out var loop);
                presentation.ApplyAnimation(anim, cols, rows, loop);
            }

            if (request.Attributes.TryGetValue("style", out var declarations)) presentation.Apply(declarations);
            var block = EnsureBlock();
            var startUtf16 = textLengthUtf16;
            payload.AddPlaceholder(new PlaceholderAnnotation(startUtf16,
                presentation.Width?.Value ?? 1f,
                presentation.Height?.Value ?? 1f,
                request.Attributes.TryGetValue("key", out var key) ? key : "",
                effectiveStyle, presentation: presentation, spriteRequest: request));
            ++block.LengthUtf16;
            ++textLengthUtf16;
            TrackNoWrap(style, startUtf16);
            return this;
        }

        /// <summary>
        /// Appends a text run. A null <paramref name="style"/> inherits every style from the
        /// component. A "\n" inside <paramref name="text"/> breaks the line within the
        /// current block.
        /// </summary>
        public ParagraphPayloadBuilder AppendText(string text, TextStyleState? style = null)
        {
            if (string.IsNullOrEmpty(text))
            {
                return this;
            }

            if (style != null)
            {
                if (style.TextCombineUprightAll || style.CombineUprightDigits.HasValue)
                {
                    needsTateChuYokoCollection = true;
                }

                if (style.TextOrientation != VerticalTextOrientation.Mixed)
                {
                    needsOrientationCollection = true;
                }
            }

            var startUtf16 = textLengthUtf16;
            var block = EnsureBlock();
            AppendTransformedText(block, text, style);
            TrackNoWrap(style, startUtf16);
            return this;
        }

        /// <summary>
        /// Reserves an inline box of the given size at the current position. The application
        /// paints the box content itself; see <see cref="PlaceholderAnnotation"/>.
        /// </summary>
        public ParagraphPayloadBuilder AppendPlaceholder(float width, float height, string key,
            TextStyleState? style = null)
        {
            if (!float.IsFinite(width) || !float.IsFinite(height) || width <= 0f || height <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(width),
                    "Placeholder size must be positive and finite.");
            }

            var block = EnsureBlock();
            var startUtf16 = textLengthUtf16;
            payload.AddPlaceholder(new PlaceholderAnnotation(textLengthUtf16, width, height,
                key ?? "", style ?? new TextStyleState()));
            ++block.LengthUtf16;
            ++textLengthUtf16;
            TrackNoWrap(style, startUtf16);
            return this;
        }

        public ParagraphPayloadBuilder AddTimelineEvent(NarrativeTimelineEvent timelineEvent)
        {
            payload.AddTimelineEvent(timelineEvent);
            return this;
        }

        public ParagraphPayloadBuilder AddTimelineEvent(
            NarrativeEventKind kind,
            float value = 0f,
            string id = "",
            string? argument = null)
        {
            payload.AddTimelineEvent(new NarrativeTimelineEvent(kind, textLengthUtf16, value, id, argument));
            return this;
        }

        public ParagraphPayloadBuilder AddRuby(RubyAnnotation annotation)
        {
            payload.AddRuby(annotation);
            return this;
        }

        public ParagraphPayloadBuilder MarkUsesInputPrompts()
        {
            payload.UsesInputPrompts = true;
            return this;
        }

        /// <summary>
        /// Starts a clickable range; everything appended until <see cref="EndLink"/> belongs
        /// to the link. Links cannot be nested. A non-empty <paramref name="id"/> also makes the
        /// range queryable by element id, like <c>&lt;a id="..."&gt;</c> in the XML parser.
        /// </summary>
        public ParagraphPayloadBuilder BeginLink(string href, string id = "")
        {
            if (string.IsNullOrEmpty(href))
            {
                throw new ArgumentException("Link href must be a non-empty string.", nameof(href));
            }

            if (linkHref != null)
            {
                throw new InvalidOperationException("Links cannot be nested.");
            }

            linkHref = href;
            linkId = id ?? "";
            linkStartUtf16 = textLengthUtf16;
            linkElementOccurrence = linkId.Length > 0 ? payload.BeginElement(linkId, textLengthUtf16) : -1;
            return this;
        }

        public ParagraphPayloadBuilder EndLink()
        {
            if (linkHref == null)
            {
                throw new InvalidOperationException("EndLink without a matching BeginLink.");
            }

            payload.AddLink(new LinkAnnotation(linkHref, linkId ?? "", linkStartUtf16,
                textLengthUtf16, payload.Links.Count));
            if (linkElementOccurrence >= 0)
            {
                payload.EndElement(linkElementOccurrence, textLengthUtf16, ResolveEmptyElementBlockIndex());
            }

            linkElementOccurrence = -1;
            linkHref = null;
            linkId = null;
            linkStartUtf16 = -1;
            return this;
        }

        /// <summary>
        /// Returns the built payload. A link left open is closed at the current position.
        /// </summary>
        public ParagraphPayload Build()
        {
            CloseNoWrap();
            if (linkHref != null)
            {
                EndLink();
            }

            if (needsTateChuYokoCollection && payload.TateChuYokoAnnotations.Count == 0)
            {
                RichTextParser.CollectTateChuYokoRanges(payload);
            }

            if (needsOrientationCollection && payload.OrientationAnnotations.Count == 0)
            {
                RichTextParser.CollectOrientationRanges(payload);
            }

            return payload;
        }

        internal static void ParseSpriteAnimationAttributes(
            System.Collections.Generic.IReadOnlyDictionary<string, string> attributes,
            out int? columns,
            out int? rows,
            out bool? loop)
        {
            columns = null;
            rows = null;
            loop = null;

            if ((attributes.TryGetValue("cols", out var colsText) || attributes.TryGetValue("columns", out colsText)) &&
                !string.IsNullOrWhiteSpace(colsText))
            {
                if (!int.TryParse(colsText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedCols) ||
                    parsedCols < 0)
                {
                    throw new ArgumentException($"Invalid sprite columns '{colsText}'.");
                }

                columns = parsedCols;
            }

            if (attributes.TryGetValue("rows", out var rowsText) && !string.IsNullOrWhiteSpace(rowsText))
            {
                if (!int.TryParse(rowsText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedRows) ||
                    parsedRows < 0)
                {
                    throw new ArgumentException($"Invalid sprite rows '{rowsText}'.");
                }

                rows = parsedRows;
            }

            if (attributes.TryGetValue("loop", out var loopText) && !string.IsNullOrWhiteSpace(loopText))
            {
                var trimmedLoop = loopText.Trim();
                if (bool.TryParse(trimmedLoop, out var parsedLoop))
                {
                    loop = parsedLoop;
                }
                else if (trimmedLoop == "1")
                {
                    loop = true;
                }
                else if (trimmedLoop == "0")
                {
                    loop = false;
                }
                else
                {
                    throw new ArgumentException($"Invalid sprite loop '{loopText}'.");
                }
            }
        }

        private int ResolveEmptyElementBlockIndex()
        {
            if (linkStartUtf16 != textLengthUtf16)
            {
                return -1;
            }

            var blocks = payload.Blocks;
            if (currentBlock != null)
            {
                for (var index = 0; index < blocks.Count; ++index)
                {
                    if (ReferenceEquals(blocks[index], currentBlock))
                    {
                        return index;
                    }
                }

                return -1;
            }

            for (var index = blocks.Count - 1; index >= 0; --index)
            {
                if (blocks[index].StartUtf16 == linkStartUtf16)
                {
                    return index;
                }
            }

            return -1;
        }

        private ParagraphBlock EnsureBlock()
        {
            if (currentBlock == null)
            {
                currentBlock = payload.AddBlock(false, textLengthUtf16);
            }

            return currentBlock;
        }

        private void AppendTransformedText(ParagraphBlock block, string text, TextStyleState? style)
        {
            if (style?.TextTransform == TextTransform.SmallCaps)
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
                    var runStyle = style;
                    if (isLowercase)
                    {
                        runText = runText.IcuToUpper(style.Locale ?? locale);
                        runStyle = style.Clone();
                        runStyle.IsSmallCapsLowercase = true;
                    }

                    AppendTextSegment(block, runStyle, runText);
                    runStart = runEnd;
                }
                return;
            }

            if (style?.TextTransform == TextTransform.Lowercase)
            {
                text = text.IcuToLower(style.Locale ?? locale);
            }
            else if (style?.TextTransform == TextTransform.Uppercase)
            {
                text = text.IcuToUpper(style.Locale ?? locale);
            }

            AppendTextSegment(block, style, text);
        }

        private void AppendTextSegment(ParagraphBlock block, TextStyleState? style, string text)
        {
            block.Segments.Add(style == null
                ? TextSegment.MakeText(text)
                : TextSegment.MakeText(style, text));
            block.LengthUtf16 += text.Length;
            textLengthUtf16 += text.Length;
        }

        private void TrackNoWrap(TextStyleState? style, int startUtf16)
        {
            if (style?.NoWrap != true)
            {
                CloseNoWrap();
                return;
            }

            if (noWrapStartUtf16 < 0)
            {
                noWrapStartUtf16 = startUtf16;
            }
            noWrapEndUtf16 = textLengthUtf16;
        }

        private void CloseNoWrap()
        {
            if (noWrapStartUtf16 >= 0 && noWrapEndUtf16 > noWrapStartUtf16)
            {
                payload.AddNoWrap(new NoWrapAnnotation(noWrapStartUtf16, noWrapEndUtf16));
            }
            noWrapStartUtf16 = -1;
            noWrapEndUtf16 = -1;
        }
    }
}
