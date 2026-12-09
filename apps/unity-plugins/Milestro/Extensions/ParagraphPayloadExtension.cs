#nullable enable
using System;
using System.Collections.Generic;
using Milestro.Model;
using Milestro.RichTextParser;
using Milestro.Skia;
using Milestro.Skia.TextLayout;

namespace Milestro.Extensions
{
    public static class ParagraphPayloadExtension
    {
        public static ParagraphStyle ToParagraphStyle(this ParagraphStyleState t,
            ParagraphStyle baseParaStyle,
            float? fontSize = null)
        {
            var ret = new ParagraphStyle();
            ret.TextDirection = t.TextDirection ?? baseParaStyle.TextDirection;
            ret.TextAlign = t.TextAlign ?? baseParaStyle.TextAlign;
            ret.WritingMode = baseParaStyle.WritingMode;
            ret.TextIndent = ResolveTextIndent(t, baseParaStyle, fontSize);

            if (baseParaStyle.IsUnlimitedLines)
            {
                ret.ClearMaxLines();
            }
            else
            {
                ret.MaxLines = baseParaStyle.MaxLines;
            }

            if (baseParaStyle.IsEllipsized)
            {
                ret.SetEllipsis(baseParaStyle.Ellipsis);
            }

            ret.Height = baseParaStyle.Height;
            ret.TextHeightBehavior = baseParaStyle.TextHeightBehavior;
            ret.ReplaceTabCharacters = baseParaStyle.ReplaceTabCharacters;
            ret.ApplyRoundingHack = baseParaStyle.ApplyRoundingHack;
            ret.RenderSoftHyphens = t.RenderSoftHyphens ?? baseParaStyle.RenderSoftHyphens;
            ret.TextAutospace = t.TextAutospace ?? baseParaStyle.TextAutospace;
            ret.TextBoxTrim = t.TextBoxTrim ?? baseParaStyle.TextBoxTrim;
            baseParaStyle.GetTextBoxEdge(out var baseOverEdge, out var baseUnderEdge);
            ret.SetTextBoxEdge(t.TextOverEdge ?? baseOverEdge, t.TextUnderEdge ?? baseUnderEdge);
            ret.LeadingDistribution = t.LeadingDistribution ?? baseParaStyle.LeadingDistribution;
            ret.EllipsisPosition = t.EllipsisPosition ?? baseParaStyle.EllipsisPosition;
            ret.EllipsisMiddleRatio = NormalizeEllipsisMiddleRatio(
                t.EllipsisMiddleRatio ?? baseParaStyle.EllipsisMiddleRatio);
            ret.WordBreak = t.WordBreak ?? baseParaStyle.WordBreak;
            ret.LineBreakStrictness = t.LineBreakStrictness ?? baseParaStyle.LineBreakStrictness;
            ret.TextWrapMode = t.TextWrapMode ?? baseParaStyle.TextWrapMode;
            ret.HangingPunctuation = t.HangingPunctuation ?? baseParaStyle.HangingPunctuation;
            CopyStrutStyle(ret, baseParaStyle);
            if (!baseParaStyle.IsHintingOn)
            {
                ret.TurnHintingOff();
            }

            return ret;
        }

        /// <summary>
        /// Resolves a block paragraph style, falling back to the payload default style and
        /// finally to the component-provided base style.
        /// </summary>
        public static ParagraphStyle ToParagraphStyle(this ParagraphStyleState blockStyle,
            ParagraphStyleState payloadDefault,
            ParagraphStyle baseParaStyle,
            float? fontSize = null)
        {
            var ret = new ParagraphStyle();
            ret.TextDirection = blockStyle.TextDirection ?? payloadDefault.TextDirection ?? baseParaStyle.TextDirection;
            ret.TextAlign = blockStyle.TextAlign ?? payloadDefault.TextAlign ?? baseParaStyle.TextAlign;
            ret.WritingMode = baseParaStyle.WritingMode;
            var indentStyle = blockStyle.TextIndent.HasValue || blockStyle.TextIndentEm.HasValue
                ? blockStyle
                : payloadDefault;
            ret.TextIndent = ResolveTextIndent(indentStyle, baseParaStyle, fontSize);

            if (baseParaStyle.IsUnlimitedLines)
            {
                ret.ClearMaxLines();
            }
            else
            {
                ret.MaxLines = baseParaStyle.MaxLines;
            }

            if (baseParaStyle.IsEllipsized)
            {
                ret.SetEllipsis(baseParaStyle.Ellipsis);
            }

            ret.Height = baseParaStyle.Height;
            ret.TextHeightBehavior = baseParaStyle.TextHeightBehavior;
            ret.ReplaceTabCharacters = baseParaStyle.ReplaceTabCharacters;
            ret.ApplyRoundingHack = baseParaStyle.ApplyRoundingHack;
            ret.RenderSoftHyphens = blockStyle.RenderSoftHyphens ?? payloadDefault.RenderSoftHyphens ??
                                    baseParaStyle.RenderSoftHyphens;
            ret.TextAutospace = blockStyle.TextAutospace ?? payloadDefault.TextAutospace ??
                                baseParaStyle.TextAutospace;
            ret.TextBoxTrim = blockStyle.TextBoxTrim ?? payloadDefault.TextBoxTrim ?? baseParaStyle.TextBoxTrim;
            baseParaStyle.GetTextBoxEdge(out var baseOverEdge, out var baseUnderEdge);
            ret.SetTextBoxEdge(
                blockStyle.TextOverEdge ?? payloadDefault.TextOverEdge ?? baseOverEdge,
                blockStyle.TextUnderEdge ?? payloadDefault.TextUnderEdge ?? baseUnderEdge);
            ret.LeadingDistribution = blockStyle.LeadingDistribution ?? payloadDefault.LeadingDistribution ??
                                      baseParaStyle.LeadingDistribution;
            ret.EllipsisPosition = blockStyle.EllipsisPosition ?? payloadDefault.EllipsisPosition ??
                                   baseParaStyle.EllipsisPosition;
            ret.EllipsisMiddleRatio = NormalizeEllipsisMiddleRatio(
                blockStyle.EllipsisMiddleRatio ?? payloadDefault.EllipsisMiddleRatio ??
                baseParaStyle.EllipsisMiddleRatio);
            ret.WordBreak = blockStyle.WordBreak ?? payloadDefault.WordBreak ?? baseParaStyle.WordBreak;
            ret.LineBreakStrictness = blockStyle.LineBreakStrictness ?? payloadDefault.LineBreakStrictness ??
                                      baseParaStyle.LineBreakStrictness;
            ret.TextWrapMode = blockStyle.TextWrapMode ?? payloadDefault.TextWrapMode ?? baseParaStyle.TextWrapMode;
            ret.HangingPunctuation = blockStyle.HangingPunctuation ?? payloadDefault.HangingPunctuation ??
                                     baseParaStyle.HangingPunctuation;
            CopyStrutStyle(ret, baseParaStyle);
            if (!baseParaStyle.IsHintingOn)
            {
                ret.TurnHintingOff();
            }

            return ret;
        }

        private static float NormalizeEllipsisMiddleRatio(float value)
        {
            if (float.IsNaN(value))
            {
                return 0.5f;
            }

            if (value < 0f)
            {
                return 0f;
            }

            return value > 1f ? 1f : value;
        }

        private static void CopyStrutStyle(ParagraphStyle target, ParagraphStyle source)
        {
            using var strut = source.GetStrutStyle();
            target.SetStrutStyle(strut);
        }

        private static TextIndent ResolveTextIndent(ParagraphStyleState style,
            ParagraphStyle baseParaStyle,
            float? fontSize)
        {
            if (style.TextIndent.HasValue) return style.TextIndent.Value;
            if (!style.TextIndentEm.HasValue) return baseParaStyle.TextIndent;

            var effectiveFontSize = style.TextIndentFontSize ?? fontSize;
            if (!effectiveFontSize.HasValue)
            {
                using var textStyle = baseParaStyle.GetTextStyle();
                effectiveFontSize = textStyle.FontSize;
            }

            return TextIndent.Pixels(style.TextIndentEm.Value * effectiveFontSize.Value * style.TextIndentFontSizeScale);
        }

        public static TextStyle ToTextStyle(this TextStyleState t, TextStyle baseTextStyle)
        {
            var ret = baseTextStyle.CreateRichTextBase();
            if (t.Underline || t.Strikethrough || t.Overline)
            {
                ret.Decoration = baseTextStyle.Decoration |
                    (t.Underline ? TextDecoration.Underline : TextDecoration.NoDecoration) |
                    (t.Strikethrough ? TextDecoration.LineThrough : TextDecoration.NoDecoration) |
                    (t.Overline ? TextDecoration.Overline : TextDecoration.NoDecoration);
            }
            if (t.DecorationStyle.HasValue)
            {
                ret.DecorationStyle = t.DecorationStyle.Value;
            }
            if (t.DecorationColor.HasValue)
            {
                ret.DecorationColor = t.DecorationColor.Value;
            }
            if (t.DecorationThickness.HasValue)
            {
                ret.DecorationThicknessMultiplier = t.DecorationThickness.Value;
            }
            if (t.Shadows != null)
            {
                ret.ResetShadow();
                ret.AddShadows(t.Shadows);
            }
            if (t.OutlineWidth.HasValue || t.OutlineColor.HasValue)
            {
                ret.SetOutline(t.OutlineColor ?? ret.OutlineColor, t.OutlineWidth ?? ret.OutlineWidth);
            }
            foreach (var operation in t.FontVariationOperations)
            {
                switch (operation.Type)
                {
                    case FontVariationOperationType.ResetAll:
                        ret.ResetFontVariations();
                        break;
                    case FontVariationOperationType.Set:
                        ret.SetFontVariation(operation.Tag!, operation.Value);
                        break;
                    case FontVariationOperationType.Remove:
                        ret.RemoveFontVariation(operation.Tag!);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException();
                }
            }
            if (t.FontWeight.HasValue || t.FontWidth.HasValue || t.FontSlant.HasValue)
            {
                baseTextStyle.GetFontStyle(out var weight, out var width, out var slant);
                ret.SetFontStyle(t.FontWeight ?? weight, t.FontWidth ?? width, t.FontSlant ?? slant);
            }
            if (t.FontFamilyTokens != null)
            {
                ret.SetFontFamilyTokens(t.FontFamilyTokens);
            }
            else if (t.FontFamilies != null)
            {
                ret.SetFontFamilies(new List<string>(t.FontFamilies));
            }
            if (t.Color.HasValue || t.Alpha.HasValue)
            {
                var color = t.Color ?? baseTextStyle.Color;
                if (t.Alpha.HasValue)
                {
                    color.a *= t.Alpha.Value;
                }
                ret.Color = color;
            }

            if (t.BackgroundColor.HasValue)
            {
                ret.BackgroundColor = t.BackgroundColor.Value;
            }
            var needsFontSize = t.FontSize.HasValue || t.FontSizeScale.HasValue ||
                                t.IsSmallCapsLowercase || t.BaselineShiftEm.HasValue;
            var unscaledFontSize = needsFontSize ? t.FontSize ?? baseTextStyle.FontSize : 0f;
            if (t.FontSize.HasValue || t.FontSizeScale.HasValue || t.IsSmallCapsLowercase)
            {
                var fontSizeScale = t.FontSizeScale ?? 1f;
                if (t.IsSmallCapsLowercase)
                {
                    fontSizeScale *= global::Milestro.RichTextParser.RichTextParser.SmallCapsFontSizeScale;
                }
                ret.FontSize = unscaledFontSize * fontSizeScale;
            }
            if (t.Locale != null)
            {
                ret.Locale = t.Locale;
            }
            if (t.BaselineShift.HasValue)
            {
                // Rich text state follows the TMPro convention (positive raises the
                // baseline); Skia canvas Y grows downward, so positive BaselineShift
                // moves glyphs down. Negate at the boundary.
                ret.BaselineShift = -t.BaselineShift.Value;
            }
            else if (t.BaselineShiftEm.HasValue)
            {
                ret.BaselineShift = baseTextStyle.BaselineShift - t.BaselineShiftEm.Value * unscaledFontSize;
            }
            if (t.LineHeight.HasValue)
            {
                ret.Height = t.LineHeight.Value;
                ret.HeightOverride = true;
            }
            if (t.LetterSpacing.HasValue)
            {
                ret.LetterSpacing = t.LetterSpacing.Value;
            }
            foreach (var operation in t.FontFeatureOperations)
            {
                switch (operation.Type)
                {
                    case FontFeatureOperationType.ResetAll:
                        ret.ResetFontFeature();
                        break;
                    case FontFeatureOperationType.Set:
                        ret.SetFontFeature(operation.Feature!, operation.Value);
                        break;
                    case FontFeatureOperationType.Remove:
                        ret.RemoveFontFeature(operation.Feature!);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException();
                }
            }
            return ret;
        }

        public static Paragraph ToParagraph(this ParagraphPayload payload, ParagraphStyle baseParaStyle,
            TextStyle baseTextStyle)
        {
            using var paragraphStyle = payload.ParagraphStyle.ToParagraphStyle(baseParaStyle, baseTextStyle.FontSize);
            paragraphStyle.SetTextStyle(baseTextStyle);

            using var builder = new ParagraphBuilder(paragraphStyle);

            var blocks = payload.Blocks;
            var blockIndex = 0;
            foreach (var block in blocks)
            {
                if (blockIndex > 0)
                {
                    // Legacy single-paragraph consumers get a plain line break between blocks.
                    builder.PushStyle(baseTextStyle);
                    builder.AddText("\n");
                    builder.Pop();
                }

                AddBlockContents(payload, block, builder, baseTextStyle);

                ++blockIndex;
            }

            foreach (var annotation in payload.RubyAnnotations)
            {
                // Each block separator shifts later ranges by one UTF-16 unit.
                var separatorShift = 0;
                for (var index = 1; index < blocks.Count; ++index)
                {
                    if (blocks[index].StartUtf16 <= annotation.StartUtf16)
                    {
                        separatorShift = index;
                    }
                }

                AddRubyAnnotation(builder,
                    annotation.StartUtf16 + separatorShift,
                    annotation.EndUtf16 + separatorShift,
                    annotation);
            }

            foreach (var annotation in payload.TateChuYokoAnnotations)
            {
                var separatorShift = 0;
                for (var index = 1; index < blocks.Count; ++index)
                {
                    if (blocks[index].StartUtf16 <= annotation.StartUtf16)
                    {
                        separatorShift = index;
                    }
                }

                builder.AddTateChuYokoUtf16(annotation.StartUtf16 + separatorShift,
                    annotation.EndUtf16 + separatorShift, annotation.Sizing);
            }

            foreach (var annotation in payload.OrientationAnnotations)
            {
                var separatorShift = 0;
                for (var index = 1; index < blocks.Count; ++index)
                {
                    if (blocks[index].StartUtf16 <= annotation.StartUtf16)
                    {
                        separatorShift = index;
                    }
                }

                builder.AddOrientationOverrideUtf16(annotation.StartUtf16 + separatorShift,
                    annotation.EndUtf16 + separatorShift, annotation.Orientation);
            }

            foreach (var annotation in payload.NoWrapAnnotations)
            {
                var separatorShift = 0;
                for (var index = 1; index < blocks.Count; ++index)
                {
                    if (blocks[index].StartUtf16 <= annotation.StartUtf16)
                    {
                        separatorShift = index;
                    }
                }

                builder.AddNoWrapUtf16(annotation.StartUtf16 + separatorShift,
                    annotation.EndUtf16 + separatorShift);
            }

            return builder.Build();
        }

        /// <summary>
        /// Builds one native paragraph per payload block. Ruby annotations are attached to
        /// the block that fully contains their range; annotations that straddle a block
        /// boundary cannot be built and are skipped with an error.
        /// </summary>
        public static List<Paragraph> ToParagraphs(this ParagraphPayload payload,
            ParagraphStyle baseParaStyle,
            TextStyle baseTextStyle)
        {
            var blocks = payload.Blocks;
            var ret = new List<Paragraph>(blocks.Count);
            foreach (var block in blocks)
            {
                using var paragraphStyle = block.Style.ToParagraphStyle(payload.ParagraphStyle,
                    baseParaStyle,
                    baseTextStyle.FontSize);
                paragraphStyle.SetTextStyle(baseTextStyle);

                using var builder = new ParagraphBuilder(paragraphStyle);
                AddBlockContents(payload, block, builder, baseTextStyle);

                foreach (var annotation in payload.RubyAnnotations)
                {
                    if (!block.ContainsRange(annotation.StartUtf16, annotation.EndUtf16))
                    {
                        continue;
                    }

                    AddRubyAnnotation(builder,
                        annotation.StartUtf16 - block.StartUtf16,
                        annotation.EndUtf16 - block.StartUtf16,
                        annotation);
                }

                foreach (var annotation in payload.TateChuYokoAnnotations)
                {
                    if (!block.ContainsRange(annotation.StartUtf16, annotation.EndUtf16))
                    {
                        continue;
                    }

                    builder.AddTateChuYokoUtf16(annotation.StartUtf16 - block.StartUtf16,
                        annotation.EndUtf16 - block.StartUtf16, annotation.Sizing);
                }

                foreach (var annotation in payload.OrientationAnnotations)
                {
                    if (!block.ContainsRange(annotation.StartUtf16, annotation.EndUtf16))
                    {
                        continue;
                    }

                    builder.AddOrientationOverrideUtf16(annotation.StartUtf16 - block.StartUtf16,
                        annotation.EndUtf16 - block.StartUtf16, annotation.Orientation);
                }

                foreach (var annotation in payload.NoWrapAnnotations)
                {
                    if (!block.ContainsRange(annotation.StartUtf16, annotation.EndUtf16))
                    {
                        continue;
                    }

                    builder.AddNoWrapUtf16(annotation.StartUtf16 - block.StartUtf16,
                        annotation.EndUtf16 - block.StartUtf16);
                }

                ret.Add(builder.Build());
            }

            return ret;
        }

        private static void AddBlockContents(ParagraphPayload payload, ParagraphBlock block,
            ParagraphBuilder builder, TextStyle baseTextStyle)
        {
            var placeholders = new List<PlaceholderAnnotation>();
            foreach (var placeholder in payload.Placeholders)
            {
                if (block.ContainsRange(placeholder.StartUtf16, placeholder.EndUtf16))
                    placeholders.Add(placeholder);
            }
            var next = 0;
            var cursor = block.StartUtf16;
            void AppendPlaceholder()
            {
                var placeholder = placeholders[next++];
                using var style = placeholder.TextStyle.ToTextStyle(baseTextStyle);
                builder.PushStyle(style);
                if (placeholder.Presentation is { } presentation)
                {
                    presentation.Resolve(style.FontSize);
                    builder.AddPlaceholder(presentation.OuterSize.x, presentation.OuterSize.y,
                        presentation.Alignment);
                }
                else builder.AddPlaceholder(placeholder.Width, placeholder.Height);
                builder.Pop();
                ++cursor;
            }
            foreach (var segment in block.Segments)
            {
                using var style = segment.TextStyle.ToTextStyle(baseTextStyle);
                builder.PushStyle(style);
                var offset = 0;
                while (offset < segment.Content.Length)
                {
                    if (next < placeholders.Count && placeholders[next].StartUtf16 == cursor)
                    {
                        AppendPlaceholder();
                        continue;
                    }
                    var count = segment.Content.Length - offset;
                    if (next < placeholders.Count)
                        count = Math.Min(count, placeholders[next].StartUtf16 - cursor);
                    if (count <= 0) throw new InvalidOperationException("Invalid placeholder source position");
                    builder.AddText(segment.Content.Substring(offset, count));
                    cursor += count;
                    offset += count;
                }
                builder.Pop();
            }
            while (next < placeholders.Count)
            {
                if (placeholders[next].StartUtf16 != cursor)
                    throw new InvalidOperationException("Invalid placeholder source position");
                AppendPlaceholder();
            }
        }

        private static void AddRubyAnnotation(ParagraphBuilder builder,
            int startUtf16,
            int endUtf16,
            RubyAnnotation annotation)
        {
            if (HasStyledRubyRuns(annotation.Runs))
            {
                builder.AddRubyWithRunsUtf16(startUtf16, endUtf16, annotation.Runs, annotation.Style);
            }
            else
            {
                builder.AddRubyUtf16(startUtf16, endUtf16, annotation.Text, annotation.Style);
            }
        }

        private static bool HasStyledRubyRuns(IReadOnlyList<RubyTextRun>? runs)
        {
            if (runs == null || runs.Count == 0)
            {
                return false;
            }

            for (var index = 0; index < runs.Count; ++index)
            {
                var run = runs[index];
                if (run.Color.HasValue || run.FontWeight.HasValue || run.FontSlant.HasValue)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
