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
            var blocksSorted = AreBlocksSortedByStart(blocks);
            var placeholders = EnsureSortedByStart(payload.Placeholders);
            var placeholderCursor = 0;

            for (var blockIndex = 0; blockIndex < blocks.Count; ++blockIndex)
            {
                var block = blocks[blockIndex];
                if (blockIndex > 0)
                {
                    // Legacy single-paragraph consumers get a plain line break between blocks.
                    builder.PushStyle(baseTextStyle);
                    builder.AddText("\n");
                    builder.Pop();
                }

                if (blocksSorted)
                {
                    var nextBlockStart = blockIndex + 1 < blocks.Count
                        ? blocks[blockIndex + 1].StartUtf16
                        : int.MaxValue;
                    ResolveBlockPlaceholderWindow(block,
                        nextBlockStart,
                        placeholders,
                        ref placeholderCursor,
                        out var placeholderStart,
                        out var placeholderEnd);
                    AddBlockContents(block, placeholders, placeholderStart, placeholderEnd, builder, baseTextStyle);
                }
                else
                {
                    AddBlockContentsUnsortedBlocks(block, placeholders, builder, baseTextStyle);
                }
            }

            var rubyAnnotations = EnsureSortedByStart(payload.RubyAnnotations);
            var rubySeparatorShift = 0;
            for (var i = 0; i < rubyAnnotations.Count; ++i)
            {
                var annotation = rubyAnnotations[i];
                var separatorShift = blocksSorted
                    ? AdvanceSeparatorShift(blocks, annotation.StartUtf16, ref rubySeparatorShift)
                    : ResolveSeparatorShiftLinear(blocks, annotation.StartUtf16);

                AddRubyAnnotation(builder,
                    annotation.StartUtf16 + separatorShift,
                    annotation.EndUtf16 + separatorShift,
                    annotation);
            }

            var tcyAnnotations = EnsureSortedByStart(payload.TateChuYokoAnnotations);
            var tcySeparatorShift = 0;
            for (var i = 0; i < tcyAnnotations.Count; ++i)
            {
                var annotation = tcyAnnotations[i];
                var separatorShift = blocksSorted
                    ? AdvanceSeparatorShift(blocks, annotation.StartUtf16, ref tcySeparatorShift)
                    : ResolveSeparatorShiftLinear(blocks, annotation.StartUtf16);

                builder.AddTateChuYokoUtf16(annotation.StartUtf16 + separatorShift,
                    annotation.EndUtf16 + separatorShift, annotation.Sizing);
            }

            var orientationAnnotations = EnsureSortedByStart(payload.OrientationAnnotations);
            var orientationSeparatorShift = 0;
            for (var i = 0; i < orientationAnnotations.Count; ++i)
            {
                var annotation = orientationAnnotations[i];
                var separatorShift = blocksSorted
                    ? AdvanceSeparatorShift(blocks, annotation.StartUtf16, ref orientationSeparatorShift)
                    : ResolveSeparatorShiftLinear(blocks, annotation.StartUtf16);

                builder.AddOrientationOverrideUtf16(annotation.StartUtf16 + separatorShift,
                    annotation.EndUtf16 + separatorShift, annotation.Orientation);
            }

            var noWrapAnnotations = EnsureSortedByStart(payload.NoWrapAnnotations);
            var noWrapSeparatorShift = 0;
            for (var i = 0; i < noWrapAnnotations.Count; ++i)
            {
                var annotation = noWrapAnnotations[i];
                var separatorShift = blocksSorted
                    ? AdvanceSeparatorShift(blocks, annotation.StartUtf16, ref noWrapSeparatorShift)
                    : ResolveSeparatorShiftLinear(blocks, annotation.StartUtf16);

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
            if (blocks.Count == 0)
            {
                return ret;
            }

            var blocksSorted = AreBlocksSortedByStart(blocks);
            var placeholders = EnsureSortedByStart(payload.Placeholders);
            var rubyAnnotations = EnsureSortedByStart(payload.RubyAnnotations);
            var tcyAnnotations = EnsureSortedByStart(payload.TateChuYokoAnnotations);
            var orientationAnnotations = EnsureSortedByStart(payload.OrientationAnnotations);
            var noWrapAnnotations = EnsureSortedByStart(payload.NoWrapAnnotations);

            var placeholderCursor = 0;
            var rubyCursor = 0;
            var tcyCursor = 0;
            var orientationCursor = 0;
            var noWrapCursor = 0;

            for (var blockIndex = 0; blockIndex < blocks.Count; ++blockIndex)
            {
                var block = blocks[blockIndex];
                using var paragraphStyle = block.Style.ToParagraphStyle(payload.ParagraphStyle,
                    baseParaStyle,
                    baseTextStyle.FontSize);
                paragraphStyle.SetTextStyle(baseTextStyle);

                using var builder = new ParagraphBuilder(paragraphStyle);

                if (blocksSorted)
                {
                    var blockStart = block.StartUtf16;
                    var blockEnd = block.EndUtf16;
                    var nextBlockStart = blockIndex + 1 < blocks.Count
                        ? blocks[blockIndex + 1].StartUtf16
                        : int.MaxValue;

                    ResolveBlockPlaceholderWindow(block,
                        nextBlockStart,
                        placeholders,
                        ref placeholderCursor,
                        out var placeholderStart,
                        out var placeholderEnd);
                    AddBlockContents(block, placeholders, placeholderStart, placeholderEnd, builder, baseTextStyle);

                    while (rubyCursor < rubyAnnotations.Count && rubyAnnotations[rubyCursor].StartUtf16 < blockStart)
                    {
                        ++rubyCursor;
                    }
                    for (var scan = rubyCursor; scan < rubyAnnotations.Count; ++scan)
                    {
                        var annotation = rubyAnnotations[scan];
                        if (annotation.StartUtf16 > blockEnd)
                        {
                            break;
                        }
                        if (annotation.StartUtf16 < nextBlockStart)
                        {
                            rubyCursor = scan + 1;
                        }
                        if (!block.ContainsRange(annotation.StartUtf16, annotation.EndUtf16))
                        {
                            continue;
                        }

                        AddRubyAnnotation(builder,
                            annotation.StartUtf16 - blockStart,
                            annotation.EndUtf16 - blockStart,
                            annotation);
                    }

                    while (tcyCursor < tcyAnnotations.Count && tcyAnnotations[tcyCursor].StartUtf16 < blockStart)
                    {
                        ++tcyCursor;
                    }
                    for (var scan = tcyCursor; scan < tcyAnnotations.Count; ++scan)
                    {
                        var annotation = tcyAnnotations[scan];
                        if (annotation.StartUtf16 > blockEnd)
                        {
                            break;
                        }
                        if (annotation.StartUtf16 < nextBlockStart)
                        {
                            tcyCursor = scan + 1;
                        }
                        if (!block.ContainsRange(annotation.StartUtf16, annotation.EndUtf16))
                        {
                            continue;
                        }

                        builder.AddTateChuYokoUtf16(annotation.StartUtf16 - blockStart,
                            annotation.EndUtf16 - blockStart, annotation.Sizing);
                    }

                    while (orientationCursor < orientationAnnotations.Count &&
                           orientationAnnotations[orientationCursor].StartUtf16 < blockStart)
                    {
                        ++orientationCursor;
                    }
                    for (var scan = orientationCursor; scan < orientationAnnotations.Count; ++scan)
                    {
                        var annotation = orientationAnnotations[scan];
                        if (annotation.StartUtf16 > blockEnd)
                        {
                            break;
                        }
                        if (annotation.StartUtf16 < nextBlockStart)
                        {
                            orientationCursor = scan + 1;
                        }
                        if (!block.ContainsRange(annotation.StartUtf16, annotation.EndUtf16))
                        {
                            continue;
                        }

                        builder.AddOrientationOverrideUtf16(annotation.StartUtf16 - blockStart,
                            annotation.EndUtf16 - blockStart, annotation.Orientation);
                    }

                    while (noWrapCursor < noWrapAnnotations.Count &&
                           noWrapAnnotations[noWrapCursor].StartUtf16 < blockStart)
                    {
                        ++noWrapCursor;
                    }
                    for (var scan = noWrapCursor; scan < noWrapAnnotations.Count; ++scan)
                    {
                        var annotation = noWrapAnnotations[scan];
                        if (annotation.StartUtf16 > blockEnd)
                        {
                            break;
                        }
                        if (annotation.StartUtf16 < nextBlockStart)
                        {
                            noWrapCursor = scan + 1;
                        }
                        if (!block.ContainsRange(annotation.StartUtf16, annotation.EndUtf16))
                        {
                            continue;
                        }

                        builder.AddNoWrapUtf16(annotation.StartUtf16 - blockStart,
                            annotation.EndUtf16 - blockStart);
                    }
                }
                else
                {
                    AddBlockContentsUnsortedBlocks(block, placeholders, builder, baseTextStyle);
                    AppendBlockAnnotationsFallback(block,
                        rubyAnnotations,
                        tcyAnnotations,
                        orientationAnnotations,
                        noWrapAnnotations,
                        builder);
                }

                ret.Add(builder.Build());
            }

            return ret;
        }

        private static void ResolveBlockPlaceholderWindow(ParagraphBlock block,
            int nextBlockStart,
            IReadOnlyList<PlaceholderAnnotation> placeholders,
            ref int placeholderCursor,
            out int placeholderStart,
            out int placeholderEnd)
        {
            var blockStart = block.StartUtf16;
            var blockEnd = block.EndUtf16;
            if (blockEnd <= blockStart || placeholders.Count == 0)
            {
                placeholderStart = 0;
                placeholderEnd = 0;
                return;
            }

            while (placeholderCursor < placeholders.Count && placeholders[placeholderCursor].StartUtf16 < blockStart)
            {
                ++placeholderCursor;
            }

            placeholderStart = placeholderCursor;
            placeholderEnd = placeholderStart;
            while (placeholderEnd < placeholders.Count && placeholders[placeholderEnd].StartUtf16 < blockEnd)
            {
                ++placeholderEnd;
            }

            if (nextBlockStart >= blockEnd)
            {
                placeholderCursor = placeholderEnd;
            }
            else
            {
                while (placeholderCursor < placeholderEnd &&
                       placeholders[placeholderCursor].StartUtf16 < nextBlockStart)
                {
                    ++placeholderCursor;
                }
            }
        }

        private static void AddBlockContents(ParagraphBlock block,
            IReadOnlyList<PlaceholderAnnotation> placeholders,
            int placeholderStart,
            int placeholderEnd,
            ParagraphBuilder builder,
            TextStyle baseTextStyle)
        {
            var next = placeholderStart;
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
                    if (next < placeholderEnd && placeholders[next].StartUtf16 == cursor)
                    {
                        AppendPlaceholder();
                        continue;
                    }
                    var count = segment.Content.Length - offset;
                    if (next < placeholderEnd)
                        count = Math.Min(count, placeholders[next].StartUtf16 - cursor);
                    if (count <= 0) throw new InvalidOperationException("Invalid placeholder source position");
                    builder.AddText(segment.Content.Substring(offset, count));
                    cursor += count;
                    offset += count;
                }
                builder.Pop();
            }
            while (next < placeholderEnd)
            {
                if (placeholders[next].StartUtf16 != cursor)
                    throw new InvalidOperationException("Invalid placeholder source position");
                AppendPlaceholder();
            }
        }

        private static void AddBlockContentsUnsortedBlocks(ParagraphBlock block,
            IReadOnlyList<PlaceholderAnnotation> placeholders,
            ParagraphBuilder builder,
            TextStyle baseTextStyle)
        {
            var blockPlaceholders = new List<PlaceholderAnnotation>();
            for (var i = 0; i < placeholders.Count; ++i)
            {
                var placeholder = placeholders[i];
                if (block.ContainsRange(placeholder.StartUtf16, placeholder.EndUtf16))
                {
                    blockPlaceholders.Add(placeholder);
                }
            }

            AddBlockContents(block, blockPlaceholders, 0, blockPlaceholders.Count, builder, baseTextStyle);
        }

        private static void AppendBlockAnnotationsFallback(ParagraphBlock block,
            IReadOnlyList<RubyAnnotation> rubyAnnotations,
            IReadOnlyList<TateChuYokoAnnotation> tcyAnnotations,
            IReadOnlyList<OrientationAnnotation> orientationAnnotations,
            IReadOnlyList<NoWrapAnnotation> noWrapAnnotations,
            ParagraphBuilder builder)
        {
            for (var i = 0; i < rubyAnnotations.Count; ++i)
            {
                var annotation = rubyAnnotations[i];
                if (!block.ContainsRange(annotation.StartUtf16, annotation.EndUtf16))
                {
                    continue;
                }

                AddRubyAnnotation(builder,
                    annotation.StartUtf16 - block.StartUtf16,
                    annotation.EndUtf16 - block.StartUtf16,
                    annotation);
            }

            for (var i = 0; i < tcyAnnotations.Count; ++i)
            {
                var annotation = tcyAnnotations[i];
                if (!block.ContainsRange(annotation.StartUtf16, annotation.EndUtf16))
                {
                    continue;
                }

                builder.AddTateChuYokoUtf16(annotation.StartUtf16 - block.StartUtf16,
                    annotation.EndUtf16 - block.StartUtf16, annotation.Sizing);
            }

            for (var i = 0; i < orientationAnnotations.Count; ++i)
            {
                var annotation = orientationAnnotations[i];
                if (!block.ContainsRange(annotation.StartUtf16, annotation.EndUtf16))
                {
                    continue;
                }

                builder.AddOrientationOverrideUtf16(annotation.StartUtf16 - block.StartUtf16,
                    annotation.EndUtf16 - block.StartUtf16, annotation.Orientation);
            }

            for (var i = 0; i < noWrapAnnotations.Count; ++i)
            {
                var annotation = noWrapAnnotations[i];
                if (!block.ContainsRange(annotation.StartUtf16, annotation.EndUtf16))
                {
                    continue;
                }

                builder.AddNoWrapUtf16(annotation.StartUtf16 - block.StartUtf16,
                    annotation.EndUtf16 - block.StartUtf16);
            }
        }

        private static bool AreBlocksSortedByStart(IReadOnlyList<ParagraphBlock> blocks)
        {
            for (var index = 1; index < blocks.Count; ++index)
            {
                if (blocks[index].StartUtf16 < blocks[index - 1].StartUtf16)
                {
                    return false;
                }
            }

            return true;
        }

        private static int AdvanceSeparatorShift(IReadOnlyList<ParagraphBlock> blocks,
            int annotationStartUtf16,
            ref int separatorShift)
        {
            while (separatorShift + 1 < blocks.Count &&
                   blocks[separatorShift + 1].StartUtf16 <= annotationStartUtf16)
            {
                ++separatorShift;
            }

            return separatorShift;
        }

        private static int ResolveSeparatorShiftLinear(IReadOnlyList<ParagraphBlock> blocks, int annotationStartUtf16)
        {
            var separatorShift = 0;
            for (var index = 1; index < blocks.Count; ++index)
            {
                if (blocks[index].StartUtf16 <= annotationStartUtf16)
                {
                    separatorShift = index;
                }
            }

            return separatorShift;
        }

        private static IReadOnlyList<PlaceholderAnnotation> EnsureSortedByStart(
            IReadOnlyList<PlaceholderAnnotation> annotations)
        {
            for (var index = 1; index < annotations.Count; ++index)
            {
                if (annotations[index].StartUtf16 < annotations[index - 1].StartUtf16)
                {
                    return SortPlaceholderAnnotationsStably(annotations);
                }
            }

            return annotations;
        }

        private static IReadOnlyList<RubyAnnotation> EnsureSortedByStart(IReadOnlyList<RubyAnnotation> annotations)
        {
            for (var index = 1; index < annotations.Count; ++index)
            {
                if (annotations[index].StartUtf16 < annotations[index - 1].StartUtf16)
                {
                    return SortRubyAnnotationsStably(annotations);
                }
            }

            return annotations;
        }

        private static IReadOnlyList<TateChuYokoAnnotation> EnsureSortedByStart(
            IReadOnlyList<TateChuYokoAnnotation> annotations)
        {
            for (var index = 1; index < annotations.Count; ++index)
            {
                if (annotations[index].StartUtf16 < annotations[index - 1].StartUtf16)
                {
                    return SortTateChuYokoAnnotationsStably(annotations);
                }
            }

            return annotations;
        }

        private static IReadOnlyList<OrientationAnnotation> EnsureSortedByStart(
            IReadOnlyList<OrientationAnnotation> annotations)
        {
            for (var index = 1; index < annotations.Count; ++index)
            {
                if (annotations[index].StartUtf16 < annotations[index - 1].StartUtf16)
                {
                    return SortOrientationAnnotationsStably(annotations);
                }
            }

            return annotations;
        }

        private static IReadOnlyList<NoWrapAnnotation> EnsureSortedByStart(IReadOnlyList<NoWrapAnnotation> annotations)
        {
            for (var index = 1; index < annotations.Count; ++index)
            {
                if (annotations[index].StartUtf16 < annotations[index - 1].StartUtf16)
                {
                    return SortNoWrapAnnotationsStably(annotations);
                }
            }

            return annotations;
        }

        private static PlaceholderAnnotation[] SortPlaceholderAnnotationsStably(
            IReadOnlyList<PlaceholderAnnotation> source)
        {
            var indexed = new IndexedItem<PlaceholderAnnotation>[source.Count];
            for (var i = 0; i < source.Count; ++i)
            {
                var item = source[i];
                indexed[i] = new IndexedItem<PlaceholderAnnotation>(item.StartUtf16, i, item);
            }

            Array.Sort(indexed);
            var sorted = new PlaceholderAnnotation[source.Count];
            for (var i = 0; i < indexed.Length; ++i)
            {
                sorted[i] = indexed[i].Item;
            }

            return sorted;
        }

        private static RubyAnnotation[] SortRubyAnnotationsStably(IReadOnlyList<RubyAnnotation> source)
        {
            var indexed = new IndexedItem<RubyAnnotation>[source.Count];
            for (var i = 0; i < source.Count; ++i)
            {
                var item = source[i];
                indexed[i] = new IndexedItem<RubyAnnotation>(item.StartUtf16, i, item);
            }

            Array.Sort(indexed);
            var sorted = new RubyAnnotation[source.Count];
            for (var i = 0; i < indexed.Length; ++i)
            {
                sorted[i] = indexed[i].Item;
            }

            return sorted;
        }

        private static TateChuYokoAnnotation[] SortTateChuYokoAnnotationsStably(
            IReadOnlyList<TateChuYokoAnnotation> source)
        {
            var indexed = new IndexedItem<TateChuYokoAnnotation>[source.Count];
            for (var i = 0; i < source.Count; ++i)
            {
                var item = source[i];
                indexed[i] = new IndexedItem<TateChuYokoAnnotation>(item.StartUtf16, i, item);
            }

            Array.Sort(indexed);
            var sorted = new TateChuYokoAnnotation[source.Count];
            for (var i = 0; i < indexed.Length; ++i)
            {
                sorted[i] = indexed[i].Item;
            }

            return sorted;
        }

        private static OrientationAnnotation[] SortOrientationAnnotationsStably(
            IReadOnlyList<OrientationAnnotation> source)
        {
            var indexed = new IndexedItem<OrientationAnnotation>[source.Count];
            for (var i = 0; i < source.Count; ++i)
            {
                var item = source[i];
                indexed[i] = new IndexedItem<OrientationAnnotation>(item.StartUtf16, i, item);
            }

            Array.Sort(indexed);
            var sorted = new OrientationAnnotation[source.Count];
            for (var i = 0; i < indexed.Length; ++i)
            {
                sorted[i] = indexed[i].Item;
            }

            return sorted;
        }

        private static NoWrapAnnotation[] SortNoWrapAnnotationsStably(IReadOnlyList<NoWrapAnnotation> source)
        {
            var indexed = new IndexedItem<NoWrapAnnotation>[source.Count];
            for (var i = 0; i < source.Count; ++i)
            {
                var item = source[i];
                indexed[i] = new IndexedItem<NoWrapAnnotation>(item.StartUtf16, i, item);
            }

            Array.Sort(indexed);
            var sorted = new NoWrapAnnotation[source.Count];
            for (var i = 0; i < indexed.Length; ++i)
            {
                sorted[i] = indexed[i].Item;
            }

            return sorted;
        }

        private readonly struct IndexedItem<T> : IComparable<IndexedItem<T>>
        {
            public readonly int Key;
            public readonly int OriginalIndex;
            public readonly T Item;

            public IndexedItem(int key, int originalIndex, T item)
            {
                Key = key;
                OriginalIndex = originalIndex;
                Item = item;
            }

            public int CompareTo(IndexedItem<T> other)
            {
                var keyComparison = Key.CompareTo(other.Key);
                return keyComparison != 0 ? keyComparison : OriginalIndex.CompareTo(other.OriginalIndex);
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
