#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Milestro.Model;
using Milestro.RichTextParser;
using Milestro.Skia;
using Milestro.Skia.TextLayout;
using Paraparty.Colors;
using UnityEngine;

namespace Milestro.RichTextParser.Css
{
    internal static class CssParser
    {
        internal static void Apply(TextStyleState textStyle,
                                   string declarations,
                                   ParagraphStyleState? paragraphStyle = null,
                                   bool allowViewportBlockMargins = false,
                                   ICollection<string>? issues = null)
        {
            FontFeatureOperation? kerningOperation = null;
            List<FontFeatureOperation>? featureOperations = null;
            List<FontVariationOperation>? variationOperations = null;
            bool hasTextCombineUpright = false;
            bool textCombineUprightAll = false;
            int? combineUprightDigits = null;
            TateChuYokoSizing? tateChuYokoSizing = null;
            VerticalTextOrientation? textOrientation = null;
            bool? noWrap = null;
            TextTransform? textTransform = null;
            Color? foregroundColor = null;
            Color? backgroundColor = null;
            TextIndent? textIndent = null;
            float? textIndentEm = null;
            var parser = new CssDeclarationParser(declarations);
            while (parser.TryRead(out var declaration))
            {
                if (!declaration.IsValid) continue;
                if (declaration.Property.Equals("visibility", StringComparison.OrdinalIgnoreCase))
                {
                    if (declaration.Value.Equals("visible", StringComparison.OrdinalIgnoreCase)) textStyle.InlineVisible = true;
                    else if (declaration.Value.Equals("hidden", StringComparison.OrdinalIgnoreCase)) textStyle.InlineVisible = false;
                    continue;
                }

                if (declaration.Property.Equals("font-kerning", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseKerning(declaration.Value, out var operation)) kerningOperation = operation;
                }
                else if (declaration.Property.Equals("font-feature-settings", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseFeatureSettings(declaration.Value, out var operations)) featureOperations = operations;
                }
                else if (declaration.Property.Equals("font-variation-settings", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseVariationSettings(declaration.Value, out var operations))
                    {
                        variationOperations = operations;
                    }
                    else
                    {
                        issues?.Add($"font-variation-settings={declaration.Value} ignored");
                    }
                }
                else if (TextEffectCssParser.TryApply(textStyle, paragraphStyle, declaration.Property,
                             declaration.Value, issues))
                {
                }
                else if (declaration.Property.Equals("text-combine-upright", StringComparison.OrdinalIgnoreCase))
                {
                    hasTextCombineUpright = true;
                    if (TryParseTextCombineUpright(declaration.Value, out var all, out var digits))
                    {
                        textCombineUprightAll = all;
                        combineUprightDigits = digits;
                    }
                    else
                    {
                        issues?.Add($"text-combine-upright={declaration.Value} defaulted to none");
                        textCombineUprightAll = false;
                        combineUprightDigits = null;
                    }
                }
                else if (declaration.Property.Equals(
                             "--milestro-text-combine-upright-sizing",
                             StringComparison.OrdinalIgnoreCase))
                {
                    if (declaration.Value.Equals("squeeze", StringComparison.OrdinalIgnoreCase))
                    {
                        tateChuYokoSizing = TateChuYokoSizing.Squeeze;
                    }
                    else if (declaration.Value.Equals("grow", StringComparison.OrdinalIgnoreCase))
                    {
                        tateChuYokoSizing = TateChuYokoSizing.Grow;
                    }
                    else
                    {
                        issues?.Add(
                            $"--milestro-text-combine-upright-sizing={declaration.Value} defaulted to squeeze");
                        tateChuYokoSizing = TateChuYokoSizing.Squeeze;
                    }
                }
                else if (declaration.Property.Equals("text-orientation", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseTextOrientation(declaration.Value, out var orientation))
                    {
                        textOrientation = orientation;
                    }
                    else
                    {
                        issues?.Add($"text-orientation={declaration.Value} defaulted to mixed");
                        textOrientation = VerticalTextOrientation.Mixed;
                    }
                }
                else if (declaration.Property.Equals("white-space", StringComparison.OrdinalIgnoreCase))
                {
                    if (declaration.Value.Equals("normal", StringComparison.OrdinalIgnoreCase))
                    {
                        noWrap = false;
                    }
                    else if (declaration.Value.Equals("nowrap", StringComparison.OrdinalIgnoreCase))
                    {
                        noWrap = true;
                    }
                }
                else if (declaration.Property.Equals("text-wrap", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseTextWrap(declaration.Value, out var parsedNoWrap, out var parsedWrapMode))
                    {
                        if (parsedNoWrap.HasValue)
                        {
                            noWrap = parsedNoWrap.Value;
                        }

                        if (parsedWrapMode.HasValue && paragraphStyle != null)
                        {
                            paragraphStyle.TextWrapMode = parsedWrapMode.Value;
                        }
                    }
                    else
                    {
                        issues?.Add($"text-wrap={declaration.Value} ignored");
                    }
                }
                else if (declaration.Property.Equals("text-wrap-style", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseTextWrapStyle(declaration.Value, out var parsedWrapMode))
                    {
                        if (paragraphStyle != null)
                        {
                            paragraphStyle.TextWrapMode = parsedWrapMode;
                        }
                    }
                    else
                    {
                        issues?.Add($"text-wrap-style={declaration.Value} ignored");
                    }
                }
                else if (declaration.Property.Equals("text-transform", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryParseTextTransform(declaration.Value, out var transform))
                    {
                        textTransform = transform;
                    }
                }
                else if (declaration.Property.Equals("color", StringComparison.OrdinalIgnoreCase))
                {
                    if (TextEffectCssParser.TryParseCssColor(declaration.Value.ToString(), out var color))
                    {
                        foregroundColor = color;
                    }
                }
                else if (declaration.Property.Equals("background-color", StringComparison.OrdinalIgnoreCase))
                {
                    if (TextEffectCssParser.TryParseCssColor(declaration.Value.ToString(), out var color))
                    {
                        backgroundColor = color;
                    }
                }
                else if (TryApplyInlineTypography(textStyle, declaration.Property, declaration.Value))
                {
                }
                else if (paragraphStyle != null &&
                         declaration.Property.Equals("text-indent", StringComparison.OrdinalIgnoreCase) &&
                         TryParseTextIndent(declaration.Value, out var indent, out var isEm))
                {
                    textIndent = isEm ? (TextIndent?)null : indent;
                    textIndentEm = isEm ? indent.Value : (float?)null;
                }
                else if (paragraphStyle != null &&
                         ApplyBlockDeclaration(paragraphStyle, declaration.Property, declaration.Value,
                             allowViewportBlockMargins, issues))
                {
                }
            }

            if (kerningOperation.HasValue) textStyle.FontFeatureOperations.Add(kerningOperation.Value);
            if (featureOperations != null) textStyle.FontFeatureOperations.AddRange(featureOperations);
            if (variationOperations != null) textStyle.FontVariationOperations.AddRange(variationOperations);
            if (hasTextCombineUpright)
            {
                textStyle.TextCombineUprightAll = textCombineUprightAll;
                textStyle.CombineUprightDigits = combineUprightDigits;
            }

            if (tateChuYokoSizing.HasValue)
                textStyle.TextCombineUprightSizing = tateChuYokoSizing.Value;
            if (textOrientation.HasValue)
                textStyle.TextOrientation = textOrientation.Value;
            if (noWrap.HasValue) textStyle.NoWrap = noWrap.Value;
            if (textTransform.HasValue) textStyle.TextTransform = textTransform.Value;
            if (foregroundColor.HasValue) textStyle.Color = foregroundColor.Value;
            if (backgroundColor.HasValue) textStyle.BackgroundColor = backgroundColor.Value;
            if (paragraphStyle != null && (textIndent.HasValue || textIndentEm.HasValue))
            {
                paragraphStyle.TextIndent = textIndent;
                paragraphStyle.TextIndentEm = textIndentEm;
                paragraphStyle.TextIndentFontSize = textStyle.FontSize;
                paragraphStyle.TextIndentFontSizeScale = textStyle.FontSizeScale ?? 1f;
            }
        }

        internal static bool ApplyBlockDeclaration(
            ParagraphStyleState paragraphStyle,
            CssSlice property,
            CssSlice value,
            bool allowViewportBlockMargins = false,
            ICollection<string>? issues = null)
        {
            if (TryApplyBlockMargin(paragraphStyle, property, value, allowViewportBlockMargins))
            {
                return true;
            }

            if (property.Equals("text-box-trim", StringComparison.OrdinalIgnoreCase))
            {
                if (TryParseTextBoxTrim(value, out var trim))
                {
                    paragraphStyle.TextBoxTrim = trim;
                }
                else
                {
                    issues?.Add($"text-box-trim={value} ignored");
                }

                return true;
            }

            if (property.Equals("text-box-edge", StringComparison.OrdinalIgnoreCase))
            {
                if (TryParseTextBoxEdge(value, out var overEdge, out var underEdge))
                {
                    paragraphStyle.TextOverEdge = overEdge;
                    paragraphStyle.TextUnderEdge = underEdge;
                }
                else
                {
                    issues?.Add($"text-box-edge={value} ignored");
                }

                return true;
            }

            if (property.Equals("--milestro-leading-distribution", StringComparison.OrdinalIgnoreCase))
            {
                if (value.Equals("proportional", StringComparison.OrdinalIgnoreCase))
                {
                    paragraphStyle.LeadingDistribution = LeadingDistribution.Proportional;
                }
                else if (value.Equals("even", StringComparison.OrdinalIgnoreCase))
                {
                    paragraphStyle.LeadingDistribution = LeadingDistribution.Even;
                }
                else
                {
                    issues?.Add($"--milestro-leading-distribution={value} ignored");
                }

                return true;
            }

            if (property.Equals("--milestro-ellipsis-position", StringComparison.OrdinalIgnoreCase))
            {
                if (value.Equals("end", StringComparison.OrdinalIgnoreCase))
                {
                    paragraphStyle.EllipsisPosition = EllipsisPosition.End;
                }
                else if (value.Equals("start", StringComparison.OrdinalIgnoreCase))
                {
                    paragraphStyle.EllipsisPosition = EllipsisPosition.Start;
                }
                else if (value.Equals("middle", StringComparison.OrdinalIgnoreCase))
                {
                    paragraphStyle.EllipsisPosition = EllipsisPosition.Middle;
                }
                else
                {
                    issues?.Add($"--milestro-ellipsis-position={value} ignored");
                }

                return true;
            }

            if (property.Equals("--milestro-ellipsis-middle-ratio", StringComparison.OrdinalIgnoreCase))
            {
                if (TryParseEllipsisMiddleRatio(value, out var ratio))
                {
                    paragraphStyle.EllipsisMiddleRatio = ratio;
                }
                else
                {
                    issues?.Add($"--milestro-ellipsis-middle-ratio={value} ignored");
                }

                return true;
            }

            if (property.Equals("word-break", StringComparison.OrdinalIgnoreCase))
            {
                if (TryParseWordBreak(value, out var wordBreak))
                {
                    paragraphStyle.WordBreak = wordBreak;
                }
                else
                {
                    issues?.Add($"word-break={value} ignored");
                }

                return true;
            }

            if (property.Equals("line-break", StringComparison.OrdinalIgnoreCase))
            {
                if (TryParseLineBreak(value, out var lineBreak))
                {
                    paragraphStyle.LineBreakStrictness = lineBreak;
                }
                else
                {
                    issues?.Add($"line-break={value} ignored");
                }

                return true;
            }

            if (property.Equals("hanging-punctuation", StringComparison.OrdinalIgnoreCase))
            {
                if (TryParseHangingPunctuation(value, out var hanging))
                {
                    paragraphStyle.HangingPunctuation = hanging;
                }
                else
                {
                    issues?.Add($"hanging-punctuation={value} ignored");
                }

                return true;
            }

            if (property.Equals("text-align", StringComparison.OrdinalIgnoreCase))
            {
                if (TryParseTextAlign(value, out var align))
                {
                    paragraphStyle.TextAlign = align;
                }
                else
                {
                    issues?.Add($"text-align={value} ignored");
                }

                return true;
            }

            if (property.Equals("direction", StringComparison.OrdinalIgnoreCase))
            {
                if (value.Equals("ltr", StringComparison.OrdinalIgnoreCase))
                {
                    paragraphStyle.TextDirection = TextDirection.Ltr;
                }
                else if (value.Equals("rtl", StringComparison.OrdinalIgnoreCase))
                {
                    paragraphStyle.TextDirection = TextDirection.Rtl;
                }
                else
                {
                    issues?.Add($"direction={value} ignored");
                }

                return true;
            }

            if (property.Equals("width", StringComparison.OrdinalIgnoreCase))
            {
                if (TryParseBlockMargin(value, allowViewportBlockMargins, out var width))
                {
                    paragraphStyle.Width = width;
                }
                else
                {
                    issues?.Add($"width={value} ignored");
                }

                return true;
            }

            return false;
        }

        private static bool TryApplyInlineTypography(TextStyleState textStyle, CssSlice property, CssSlice value)
        {
            if (property.Equals("font-weight", StringComparison.OrdinalIgnoreCase))
            {
                if (TryParseCssFontWeight(value, out var weight))
                {
                    textStyle.FontWeight = weight;
                }

                return true;
            }

            if (property.Equals("font-style", StringComparison.OrdinalIgnoreCase))
            {
                if (value.Equals("normal", StringComparison.OrdinalIgnoreCase))
                {
                    textStyle.FontSlant = FontSlant.Upright;
                }
                else if (value.Equals("italic", StringComparison.OrdinalIgnoreCase))
                {
                    textStyle.FontSlant = FontSlant.Italic;
                }
                else if (value.Equals("oblique", StringComparison.OrdinalIgnoreCase))
                {
                    textStyle.FontSlant = FontSlant.Oblique;
                }

                return true;
            }

            if (property.Equals("font-size", StringComparison.OrdinalIgnoreCase))
            {
                var raw = value.ToString().Trim();
                if (raw.EndsWith("px", StringComparison.OrdinalIgnoreCase))
                {
                    if (float.TryParse(raw.Substring(0, raw.Length - 2), NumberStyles.Float, CultureInfo.InvariantCulture, out var px) &&
                        float.IsFinite(px) && px > 0f)
                    {
                        textStyle.FontSize = px;
                    }
                }
                else if (raw.EndsWith("em", StringComparison.OrdinalIgnoreCase))
                {
                    if (float.TryParse(raw.Substring(0, raw.Length - 2), NumberStyles.Float, CultureInfo.InvariantCulture, out var em) &&
                        float.IsFinite(em) && em > 0f)
                    {
                        textStyle.FontSizeScale = em;
                    }
                }
                else if (raw.EndsWith("%", StringComparison.Ordinal))
                {
                    if (float.TryParse(raw.Substring(0, raw.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out var pct) &&
                        float.IsFinite(pct) && pct > 0f)
                    {
                        textStyle.FontSizeScale = pct / 100f;
                    }
                }
                else if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var barePx) &&
                         float.IsFinite(barePx) && barePx > 0f)
                {
                    textStyle.FontSize = barePx;
                }

                return true;
            }

            if (property.Equals("font-family", StringComparison.OrdinalIgnoreCase))
            {
                if (FontFamilyParser.TryParseFontFamilyList(value.ToString(), out var tokens))
                {
                    textStyle.FontFamilyTokens = tokens;
                    textStyle.FontFamilies = FontFamilyParser.ToSourceFamilyList(tokens);
                }

                return true;
            }

            if (property.Equals("font-stretch", StringComparison.OrdinalIgnoreCase) ||
                property.Equals("font-width", StringComparison.OrdinalIgnoreCase))
            {
                if (TryParseCssFontWidth(value, out var fontWidth))
                {
                    textStyle.FontWidth = fontWidth;
                }

                return true;
            }

            if (property.Equals("letter-spacing", StringComparison.OrdinalIgnoreCase))
            {
                if (value.Equals("normal", StringComparison.OrdinalIgnoreCase))
                {
                    textStyle.LetterSpacing = 0f;
                }
                else
                {
                    var raw = value.ToString().Trim();
                    if (raw.EndsWith("px", StringComparison.OrdinalIgnoreCase))
                    {
                        raw = raw.Substring(0, raw.Length - 2);
                    }

                    if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var spacing) &&
                        float.IsFinite(spacing))
                    {
                        textStyle.LetterSpacing = spacing;
                    }
                }

                return true;
            }

            if (property.Equals("line-height", StringComparison.OrdinalIgnoreCase))
            {
                var raw = value.ToString().Trim();
                if (float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var lh) &&
                    float.IsFinite(lh) && lh > 0f)
                {
                    textStyle.LineHeight = lh;
                }

                return true;
            }

            if (property.Equals("opacity", StringComparison.OrdinalIgnoreCase))
            {
                if (float.TryParse(value.ToString().Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var alpha) &&
                    float.IsFinite(alpha))
                {
                    textStyle.Alpha = Mathf.Clamp01(alpha);
                }

                return true;
            }

            return false;
        }

        private static bool TryParseCssFontWeight(CssSlice value, out int weight)
        {
            if (value.Equals("normal", StringComparison.OrdinalIgnoreCase))
            {
                weight = FontWeight.Normal;
                return true;
            }

            if (value.Equals("bold", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("bolder", StringComparison.OrdinalIgnoreCase))
            {
                weight = FontWeight.Bold;
                return true;
            }

            if (value.Equals("lighter", StringComparison.OrdinalIgnoreCase))
            {
                weight = FontWeight.Light;
                return true;
            }

            if (int.TryParse(value.ToString().Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out weight) &&
                weight > FontWeight.Invisible && weight <= FontWeight.ExtraBlack)
            {
                return true;
            }

            weight = 0;
            return false;
        }

        private static bool TryParseCssFontWidth(CssSlice value, out FontWidth fontWidth)
        {
            switch (value.ToString().Trim().ToLowerInvariant())
            {
                case "ultra-condensed":
                case "ultracondensed":
                    fontWidth = FontWidth.UltraCondensed;
                    return true;
                case "extra-condensed":
                case "extracondensed":
                    fontWidth = FontWidth.ExtraCondensed;
                    return true;
                case "condensed":
                    fontWidth = FontWidth.Condensed;
                    return true;
                case "semi-condensed":
                case "semicondensed":
                    fontWidth = FontWidth.SemiCondensed;
                    return true;
                case "normal":
                    fontWidth = FontWidth.Normal;
                    return true;
                case "semi-expanded":
                case "semiexpanded":
                    fontWidth = FontWidth.SemiExpanded;
                    return true;
                case "expanded":
                    fontWidth = FontWidth.Expanded;
                    return true;
                case "extra-expanded":
                case "extraexpanded":
                    fontWidth = FontWidth.ExtraExpanded;
                    return true;
                case "ultra-expanded":
                case "ultraexpanded":
                    fontWidth = FontWidth.UltraExpanded;
                    return true;
                default:
                    fontWidth = FontWidth.Normal;
                    return false;
            }
        }

        private static bool TryParseTextAlign(CssSlice value, out TextAlign align)
        {
            switch (value.ToString().Trim().ToLowerInvariant())
            {
                case "left":
                    align = TextAlign.Left;
                    return true;
                case "right":
                    align = TextAlign.Right;
                    return true;
                case "center":
                    align = TextAlign.Center;
                    return true;
                case "justify":
                    align = TextAlign.Justify;
                    return true;
                case "start":
                    align = TextAlign.Start;
                    return true;
                case "end":
                    align = TextAlign.End;
                    return true;
                default:
                    align = default;
                    return false;
            }
        }

        private static bool TryParseTextBoxTrim(CssSlice value, out TextBoxTrim trim)
        {
            if (value.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                trim = TextBoxTrim.None;
                return true;
            }

            if (value.Equals("trim-start", StringComparison.OrdinalIgnoreCase))
            {
                trim = TextBoxTrim.TrimStart;
                return true;
            }

            if (value.Equals("trim-end", StringComparison.OrdinalIgnoreCase))
            {
                trim = TextBoxTrim.TrimEnd;
                return true;
            }

            if (value.Equals("trim-both", StringComparison.OrdinalIgnoreCase))
            {
                trim = TextBoxTrim.TrimBoth;
                return true;
            }

            trim = TextBoxTrim.None;
            return false;
        }

        private static bool TryParseTextBoxEdge(CssSlice value, out TextOverEdge overEdge, out TextUnderEdge underEdge)
        {
            overEdge = TextOverEdge.Text;
            underEdge = TextUnderEdge.Text;

            var count = SplitWhitespaceTokens(value, out var token0, out var token1, out _);
            if (count == 1)
            {
                if (token0.Equals("auto", StringComparison.OrdinalIgnoreCase) ||
                    token0.Equals("text", StringComparison.OrdinalIgnoreCase))
                {
                    overEdge = TextOverEdge.Text;
                    underEdge = TextUnderEdge.Text;
                    return true;
                }

                if (token0.Equals("cap", StringComparison.OrdinalIgnoreCase))
                {
                    overEdge = TextOverEdge.Cap;
                    underEdge = TextUnderEdge.Text;
                    return true;
                }

                if (token0.Equals("ex", StringComparison.OrdinalIgnoreCase))
                {
                    overEdge = TextOverEdge.Ex;
                    underEdge = TextUnderEdge.Text;
                    return true;
                }

                if (token0.Equals("ideographic", StringComparison.OrdinalIgnoreCase))
                {
                    overEdge = TextOverEdge.Ideographic;
                    underEdge = TextUnderEdge.Ideographic;
                    return true;
                }

                return false;
            }

            if (count == 2)
            {
                return TryParseTextOverEdge(token0, out overEdge) &&
                       TryParseTextUnderEdge(token1, out underEdge);
            }

            return false;
        }

        private static bool TryParseTextOverEdge(CssSlice token, out TextOverEdge overEdge)
        {
            if (token.Equals("text", StringComparison.OrdinalIgnoreCase))
            {
                overEdge = TextOverEdge.Text;
                return true;
            }

            if (token.Equals("cap", StringComparison.OrdinalIgnoreCase))
            {
                overEdge = TextOverEdge.Cap;
                return true;
            }

            if (token.Equals("ex", StringComparison.OrdinalIgnoreCase))
            {
                overEdge = TextOverEdge.Ex;
                return true;
            }

            if (token.Equals("ideographic", StringComparison.OrdinalIgnoreCase))
            {
                overEdge = TextOverEdge.Ideographic;
                return true;
            }

            overEdge = TextOverEdge.Text;
            return false;
        }

        private static bool TryParseTextUnderEdge(CssSlice token, out TextUnderEdge underEdge)
        {
            if (token.Equals("text", StringComparison.OrdinalIgnoreCase))
            {
                underEdge = TextUnderEdge.Text;
                return true;
            }

            if (token.Equals("alphabetic", StringComparison.OrdinalIgnoreCase))
            {
                underEdge = TextUnderEdge.Alphabetic;
                return true;
            }

            if (token.Equals("ideographic", StringComparison.OrdinalIgnoreCase))
            {
                underEdge = TextUnderEdge.Ideographic;
                return true;
            }

            underEdge = TextUnderEdge.Text;
            return false;
        }

        private static bool TryParseEllipsisMiddleRatio(CssSlice value, out float ratio)
        {
            ratio = 0.5f;
            var trimmed = value.Trim();
            if (trimmed.Length == 0)
            {
                return false;
            }

            if (trimmed.EndsWith("%", StringComparison.Ordinal))
            {
                var numberSlice = trimmed.Slice(0, trimmed.Length - 1);
                if (numberSlice.Length == 0 || numberSlice.Trim().Length != numberSlice.Length ||
                    !float.TryParse(numberSlice.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var pct) ||
                    !float.IsFinite(pct) || pct < 0f || pct > 100f)
                {
                    return false;
                }

                ratio = pct / 100f;
                return true;
            }

            if (!float.TryParse(trimmed.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out ratio) ||
                !float.IsFinite(ratio) || ratio < 0f || ratio > 1f)
            {
                return false;
            }

            return true;
        }

        private static bool TryParseWordBreak(CssSlice value, out WordBreak wordBreak)
        {
            if (value.Equals("normal", StringComparison.OrdinalIgnoreCase))
            {
                wordBreak = WordBreak.Normal;
                return true;
            }

            if (value.Equals("break-all", StringComparison.OrdinalIgnoreCase))
            {
                wordBreak = WordBreak.BreakAll;
                return true;
            }

            if (value.Equals("keep-all", StringComparison.OrdinalIgnoreCase))
            {
                wordBreak = WordBreak.KeepAll;
                return true;
            }

            if (value.Equals("auto-phrase", StringComparison.OrdinalIgnoreCase))
            {
                wordBreak = WordBreak.AutoPhrase;
                return true;
            }

            wordBreak = WordBreak.Normal;
            return false;
        }

        private static bool TryParseLineBreak(CssSlice value, out LineBreakStrictness lineBreak)
        {
            if (value.Equals("auto", StringComparison.OrdinalIgnoreCase))
            {
                lineBreak = LineBreakStrictness.Auto;
                return true;
            }

            if (value.Equals("loose", StringComparison.OrdinalIgnoreCase))
            {
                lineBreak = LineBreakStrictness.Loose;
                return true;
            }

            if (value.Equals("normal", StringComparison.OrdinalIgnoreCase))
            {
                lineBreak = LineBreakStrictness.Normal;
                return true;
            }

            if (value.Equals("strict", StringComparison.OrdinalIgnoreCase))
            {
                lineBreak = LineBreakStrictness.Strict;
                return true;
            }

            lineBreak = LineBreakStrictness.Auto;
            return false;
        }

        private static bool TryParseTextWrapStyle(CssSlice value, out TextWrapMode wrapMode)
        {
            if (value.Equals("auto", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("wrap", StringComparison.OrdinalIgnoreCase))
            {
                wrapMode = TextWrapMode.Wrap;
                return true;
            }

            if (value.Equals("balance", StringComparison.OrdinalIgnoreCase))
            {
                wrapMode = TextWrapMode.Balance;
                return true;
            }

            if (value.Equals("pretty", StringComparison.OrdinalIgnoreCase))
            {
                wrapMode = TextWrapMode.Pretty;
                return true;
            }

            wrapMode = TextWrapMode.Wrap;
            return false;
        }

        private static bool TryParseTextWrap(CssSlice value, out bool? noWrap, out TextWrapMode? wrapMode)
        {
            noWrap = null;
            wrapMode = null;

            var count = SplitWhitespaceTokens(value, out var token0, out var token1, out _);
            if (count == 1)
            {
                if (token0.Equals("nowrap", StringComparison.OrdinalIgnoreCase))
                {
                    noWrap = true;
                    return true;
                }

                if (token0.Equals("wrap", StringComparison.OrdinalIgnoreCase))
                {
                    noWrap = false;
                    wrapMode = TextWrapMode.Wrap;
                    return true;
                }

                if (TryParseTextWrapStyle(token0, out var singleStyle))
                {
                    wrapMode = singleStyle;
                    return true;
                }

                return false;
            }

            if (count == 2)
            {
                bool? modeNoWrap = null;
                TextWrapMode? styleMode = null;
                if (token0.Equals("wrap", StringComparison.OrdinalIgnoreCase))
                {
                    modeNoWrap = false;
                    if (TryParseTextWrapStyle(token1, out var s1) && !token1.Equals("wrap", StringComparison.OrdinalIgnoreCase))
                    {
                        styleMode = s1;
                        noWrap = modeNoWrap;
                        wrapMode = styleMode;
                        return true;
                    }
                }
                else if (token0.Equals("nowrap", StringComparison.OrdinalIgnoreCase))
                {
                    modeNoWrap = true;
                    if (TryParseTextWrapStyle(token1, out var s1) && !token1.Equals("wrap", StringComparison.OrdinalIgnoreCase))
                    {
                        styleMode = s1;
                        noWrap = modeNoWrap;
                        wrapMode = styleMode;
                        return true;
                    }
                }
                else if (TryParseTextWrapStyle(token0, out var s0) && !token0.Equals("wrap", StringComparison.OrdinalIgnoreCase))
                {
                    if (token1.Equals("wrap", StringComparison.OrdinalIgnoreCase))
                    {
                        noWrap = false;
                        wrapMode = s0;
                        return true;
                    }

                    if (token1.Equals("nowrap", StringComparison.OrdinalIgnoreCase))
                    {
                        noWrap = true;
                        wrapMode = s0;
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool TryParseHangingPunctuation(CssSlice value, out HangingPunctuation hanging)
        {
            hanging = HangingPunctuation.None;
            var position = 0;
            var sawNone = false;
            var sawFlag = false;
            while (position < value.Length)
            {
                while (position < value.Length && char.IsWhiteSpace(value[position]))
                {
                    position++;
                }

                if (position == value.Length)
                {
                    break;
                }

                var start = position;
                while (position < value.Length && !char.IsWhiteSpace(value[position]))
                {
                    position++;
                }

                var token = value.Slice(start, position - start);
                if (token.Equals("none", StringComparison.OrdinalIgnoreCase))
                {
                    if (sawNone || sawFlag)
                    {
                        return false;
                    }

                    sawNone = true;
                }
                else if (token.Equals("first", StringComparison.OrdinalIgnoreCase))
                {
                    if (sawNone || (hanging & HangingPunctuation.First) != 0)
                    {
                        return false;
                    }

                    hanging |= HangingPunctuation.First;
                    sawFlag = true;
                }
                else if (token.Equals("last", StringComparison.OrdinalIgnoreCase))
                {
                    if (sawNone || (hanging & HangingPunctuation.Last) != 0)
                    {
                        return false;
                    }

                    hanging |= HangingPunctuation.Last;
                    sawFlag = true;
                }
                else if (token.Equals("allow-end", StringComparison.OrdinalIgnoreCase))
                {
                    if (sawNone || (hanging & HangingPunctuation.AllowEnd) != 0)
                    {
                        return false;
                    }

                    hanging |= HangingPunctuation.AllowEnd;
                    sawFlag = true;
                }
                else
                {
                    return false;
                }
            }

            return sawNone || sawFlag;
        }

        private static bool TryParseVariationSettings(CssSlice value, out List<FontVariationOperation> operations)
        {
            operations = new List<FontVariationOperation>();
            if (value.Equals("normal", StringComparison.OrdinalIgnoreCase))
            {
                operations.Add(new FontVariationOperation(FontVariationOperationType.ResetAll));
                return true;
            }

            var settingsText = value.ToString().Trim();
            if (settingsText.EndsWith(",", StringComparison.Ordinal) || settingsText.Contains(",,"))
            {
                return false;
            }

            foreach (var item in TextEffectCssParser.SplitTopLevel(value.ToString(), ','))
            {
                var text = item.Trim();
                if (text.Length < 7 || (text[0] != '\'' && text[0] != '"'))
                {
                    operations.Clear();
                    return false;
                }

                var closing = text.IndexOf(text[0], 1);
                if (closing != 5)
                {
                    operations.Clear();
                    return false;
                }

                var tag = text.Substring(1, 4);
                var rawValue = text.Substring(closing + 1).Trim();
                if (!FontVariationSetting.IsValidTag(tag) ||
                    !float.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ||
                    !float.IsFinite(number))
                {
                    operations.Clear();
                    return false;
                }

                operations.Add(new FontVariationOperation(FontVariationOperationType.Set, tag, number));
            }

            return operations.Count > 0;
        }

        private static bool TryParseKerning(CssSlice value, out FontFeatureOperation operation)
        {
            if (value.Equals("auto", StringComparison.OrdinalIgnoreCase))
            {
                operation = new FontFeatureOperation(FontFeatureOperationType.Remove, "kern");
                return true;
            }

            if (value.Equals("normal", StringComparison.OrdinalIgnoreCase))
            {
                operation = new FontFeatureOperation(FontFeatureOperationType.Set, "kern", 1);
                return true;
            }

            if (value.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                operation = new FontFeatureOperation(FontFeatureOperationType.Set, "kern", 0);
                return true;
            }

            operation = default;
            return false;
        }

        private static bool TryParseTextCombineUpright(CssSlice value, out bool all, out int? digits)
        {
            all = false;
            digits = null;

            var count = SplitWhitespaceTokens(value, out var token0, out var token1, out _);
            if (count == 1)
            {
                if (token0.Equals("all", StringComparison.OrdinalIgnoreCase))
                {
                    all = true;
                    return true;
                }

                if (token0.Equals("none", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (token0.Equals("digits", StringComparison.OrdinalIgnoreCase))
                {
                    digits = 2;
                    return true;
                }

                return false;
            }

            if (count == 2 && token0.Equals("digits", StringComparison.OrdinalIgnoreCase))
            {
                if (int.TryParse(token1.ToString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsedCount) &&
                    parsedCount >= 2 && parsedCount <= 4)
                {
                    digits = parsedCount;
                    return true;
                }
            }

            return false;
        }

        private static int SplitWhitespaceTokens(
            CssSlice value,
            out CssSlice token0,
            out CssSlice token1,
            out CssSlice token2)
        {
            token0 = default;
            token1 = default;
            token2 = default;
            var count = 0;
            var position = 0;
            while (position < value.Length)
            {
                while (position < value.Length && char.IsWhiteSpace(value[position]))
                {
                    position++;
                }

                if (position == value.Length)
                {
                    break;
                }

                var start = position;
                while (position < value.Length && !char.IsWhiteSpace(value[position]))
                {
                    position++;
                }

                var slice = value.Slice(start, position - start);
                if (count == 0) token0 = slice;
                else if (count == 1) token1 = slice;
                else if (count == 2) token2 = slice;
                count++;
                if (count > 3)
                {
                    return count;
                }
            }

            return count;
        }

        private static bool TryParseTextOrientation(CssSlice value,
            out VerticalTextOrientation orientation)
        {
            if (value.Equals("mixed", StringComparison.OrdinalIgnoreCase))
            {
                orientation = VerticalTextOrientation.Mixed;
                return true;
            }

            if (value.Equals("upright", StringComparison.OrdinalIgnoreCase))
            {
                orientation = VerticalTextOrientation.Upright;
                return true;
            }

            if (value.Equals("sideways", StringComparison.OrdinalIgnoreCase))
            {
                orientation = VerticalTextOrientation.Sideways;
                return true;
            }

            orientation = VerticalTextOrientation.Mixed;
            return false;
        }

        private static bool TryParseTextTransform(CssSlice value, out TextTransform textTransform)
        {
            if (value.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                textTransform = TextTransform.None;
                return true;
            }

            if (value.Equals("lowercase", StringComparison.OrdinalIgnoreCase))
            {
                textTransform = TextTransform.Lowercase;
                return true;
            }

            if (value.Equals("uppercase", StringComparison.OrdinalIgnoreCase))
            {
                textTransform = TextTransform.Uppercase;
                return true;
            }

            if (value.Equals("smallcaps", StringComparison.OrdinalIgnoreCase))
            {
                textTransform = TextTransform.SmallCaps;
                return true;
            }

            textTransform = TextTransform.None;
            return false;
        }

        private static bool TryParseFeatureSettings(CssSlice value, out List<FontFeatureOperation> operations)
        {
            operations = new List<FontFeatureOperation>();
            if (value.Equals("normal", StringComparison.OrdinalIgnoreCase))
            {
                operations.Add(new FontFeatureOperation(FontFeatureOperationType.ResetAll));
                return true;
            }

            if (!TrySplitFeatures(value, out var items) || items.Count == 0) return false;
            foreach (var item in items)
            {
                if (!TryParseFeature(item, out var operation))
                {
                    operations.Clear();
                    return false;
                }

                operations.Add(operation);
            }

            return true;
        }

        private static bool TrySplitFeatures(CssSlice value, out List<CssSlice> items)
        {
            items = new List<CssSlice>();
            var lexer = new CssLexer(value);
            var itemStart = value.Start;
            var parenthesisDepth = 0;
            while (true)
            {
                var token = lexer.Next();
                if (token.Type == CssTokenType.End)
                {
                    return parenthesisDepth == 0 && TryAddFeatureItem(value, itemStart, value.End, items);
                }

                if (token.Type == CssTokenType.Invalid) return false;
                if (token.Type == CssTokenType.LeftParenthesis)
                {
                    parenthesisDepth++;
                }
                else if (token.Type == CssTokenType.RightParenthesis)
                {
                    if (parenthesisDepth == 0) return false;
                    parenthesisDepth--;
                }
                else if (token.Type == CssTokenType.Comma && parenthesisDepth == 0)
                {
                    if (!TryAddFeatureItem(value, itemStart, token.Start, items)) return false;
                    itemStart = token.End;
                }
            }
        }

        private static bool TryAddFeatureItem(CssSlice value, int start, int end, List<CssSlice> items)
        {
            var item = new CssSlice(value.Source, start, end - start).Trim();
            if (item.Length == 0) return false;
            items.Add(item);
            return true;
        }

        private static bool TryParseFeature(CssSlice item, out FontFeatureOperation operation)
        {
            operation = default;
            if (item.Length < 2 || (item[0] != '\'' && item[0] != '"')) return false;

            var quote = item[0];
            var closingQuote = item.IndexOf(quote, 1);
            if (closingQuote != 5) return false;

            var feature = item.Slice(1, closingQuote - 1);
            for (var index = 0; index < feature.Length; index++)
            {
                var character = feature[index];
                if (character < ' ' || character > '~') return false;
            }

            var value = 1;
            var rawValue = item.Slice(closingQuote + 1, item.Length - closingQuote - 1).Trim();
            if (rawValue.Length > 0)
            {
                if (rawValue.Equals("on", StringComparison.OrdinalIgnoreCase))
                {
                    value = 1;
                }
                else if (rawValue.Equals("off", StringComparison.OrdinalIgnoreCase))
                {
                    value = 0;
                }
                else if (!int.TryParse(rawValue.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture,
                             out value) || value < 0)
                {
                    return false;
                }
            }

            operation = new FontFeatureOperation(FontFeatureOperationType.Set, feature.ToString(), value);
            return true;
        }

        private static bool TryParseTextIndent(CssSlice value, out TextIndent indent, out bool isEm)
        {
            indent = default;
            isEm = value.EndsWith("em", StringComparison.OrdinalIgnoreCase);
            var isPercentage = value.EndsWith("%", StringComparison.Ordinal);
            var isPixels = value.EndsWith("px", StringComparison.OrdinalIgnoreCase);
            var suffixLength = isPercentage ? 1 : isPixels || isEm ? 2 : 0;
            var number = value.Slice(0, value.Length - suffixLength);
            var trimmedNumber = number.Trim();
            if (number.Length == 0 || trimmedNumber.Length != number.Length ||
                !float.TryParse(number.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var result) ||
                float.IsNaN(result) || float.IsInfinity(result))
            {
                return false;
            }

            if (suffixLength == 0 && result != 0) return false;
            indent = new TextIndent(result, isPercentage);
            return true;
        }

        private static bool TryParseBlockMargin(CssSlice value, bool allowViewportBlockMargins,
            out MarginValue margin)
        {
            margin = default;
            MarginUnit unit;
            var suffixLength = 0;
            if (value.EndsWith("%", StringComparison.Ordinal))
            {
                unit = MarginUnit.ContainerPercent;
                suffixLength = 1;
            }
            else if (value.EndsWith("px", StringComparison.OrdinalIgnoreCase))
            {
                unit = MarginUnit.Px;
                suffixLength = 2;
            }
            else if (value.EndsWith("em", StringComparison.OrdinalIgnoreCase))
            {
                unit = MarginUnit.Em;
                suffixLength = 2;
            }
            else if (allowViewportBlockMargins && value.EndsWith("vw", StringComparison.OrdinalIgnoreCase))
            {
                unit = MarginUnit.Vw;
                suffixLength = 2;
            }
            else if (allowViewportBlockMargins && value.EndsWith("vh", StringComparison.OrdinalIgnoreCase))
            {
                unit = MarginUnit.Vh;
                suffixLength = 2;
            }
            else
            {
                unit = MarginUnit.Px;
            }

            var number = value.Slice(0, value.Length - suffixLength);
            var trimmedNumber = number.Trim();
            if (number.Length == 0 || trimmedNumber.Length != number.Length ||
                !float.TryParse(number.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var result) ||
                float.IsNaN(result) || float.IsInfinity(result) || result < 0f)
            {
                return false;
            }

            if (suffixLength == 0 && result != 0f) return false;
            margin = new MarginValue { Value = result, Unit = unit };
            return true;
        }

        private static bool TryApplyBlockMargin(ParagraphStyleState style, CssSlice property,
            CssSlice value, bool allowViewportBlockMargins)
        {
            if (property.Equals("margin", StringComparison.OrdinalIgnoreCase))
            {
                return TryApplyBlockMarginShorthand(style, value, allowViewportBlockMargins);
            }

            if (!TryParseBlockMargin(value, allowViewportBlockMargins, out var margin))
            {
                return false;
            }

            if (property.Equals("margin-top", StringComparison.OrdinalIgnoreCase))
            {
                style.MarginTop = margin;
            }
            else if (property.Equals("margin-right", StringComparison.OrdinalIgnoreCase))
            {
                style.MarginRight = margin;
            }
            else if (property.Equals("margin-bottom", StringComparison.OrdinalIgnoreCase))
            {
                style.MarginBottom = margin;
            }
            else if (property.Equals("margin-left", StringComparison.OrdinalIgnoreCase))
            {
                style.MarginLeft = margin;
            }
            else
            {
                return false;
            }

            return true;
        }

        private static bool TryApplyBlockMarginShorthand(ParagraphStyleState style, CssSlice value,
            bool allowViewportBlockMargins)
        {
            var slices = new CssSlice[4];
            var count = 0;
            var position = 0;
            while (position < value.Length)
            {
                while (position < value.Length && char.IsWhiteSpace(value[position])) position++;
                if (position == value.Length) break;
                if (count == slices.Length) return false;
                var start = position;
                while (position < value.Length && !char.IsWhiteSpace(value[position])) position++;
                slices[count++] = value.Slice(start, position - start);
            }

            if (count == 0) return false;
            var margins = new MarginValue[count];
            for (var index = 0; index < count; ++index)
            {
                if (!TryParseBlockMargin(slices[index], allowViewportBlockMargins, out margins[index]))
                {
                    return false;
                }
            }

            style.MarginTop = margins[0];
            style.MarginRight = margins[count == 1 ? 0 : 1];
            style.MarginBottom = margins[count < 3 ? 0 : 2];
            style.MarginLeft = margins[count == 1 ? 0 : count == 2 ? 1 : count == 3 ? 1 : 3];
            return true;
        }
    }
}
