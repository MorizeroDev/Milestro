#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Milestro.Model;
using Paraparty.Colors;
using UnityEngine;

namespace Milestro.RichTextParser.Css
{
    /// <summary>
    /// CSS declarations for text decoration styling, shadows, outlines and inline-block typography
    /// switches (<c>text-autospace</c>, <c>hyphens</c>).
    /// </summary>
    internal static class TextEffectCssParser
    {
        /// <summary>
        /// CSS blur radius is twice the Gaussian standard deviation Skia expects.
        /// </summary>
        private const double BlurRadiusToSigma = 0.5;

        internal static bool TryApply(TextStyleState style,
            ParagraphStyleState? paragraph,
            CssSlice property,
            CssSlice rawValue,
            ICollection<string>? issues)
        {
            var name = property.ToString().Trim().ToLowerInvariant();
            var value = rawValue.ToString().Trim();
            switch (name)
            {
                case "text-decoration-line":
                    return Report(TryApplyDecorationLine(style, value), name, value, issues);
                case "text-decoration":
                    return Report(TryApplyDecorationShorthand(style, value), name, value, issues);
                case "text-decoration-style":
                    return Report(TryApplyDecorationStyle(style, value), name, value, issues);
                case "text-decoration-color":
                    if (TryParseCssColor(value, out var decorationColor))
                    {
                        style.DecorationColor = decorationColor;
                        return true;
                    }

                    return Report(false, name, value, issues);
                case "text-decoration-thickness":
                    return Report(TryApplyDecorationThickness(style, value), name, value, issues);
                case "text-shadow":
                    return Report(TryApplyTextShadow(style, value), name, value, issues);
                case "-webkit-text-stroke":
                case "--milestro-text-stroke":
                    return Report(TryApplyTextStroke(style, value), name, value, issues);
                case "-webkit-text-stroke-width":
                case "--milestro-text-stroke-width":
                    if (TryParseLength(value, style, out var strokeWidth) && strokeWidth >= 0f)
                    {
                        style.OutlineWidth = strokeWidth;
                        return true;
                    }

                    return Report(false, name, value, issues);
                case "-webkit-text-stroke-color":
                case "--milestro-text-stroke-color":
                    if (TryParseCssColor(value, out var strokeColor))
                    {
                        style.OutlineColor = strokeColor;
                        return true;
                    }

                    return Report(false, name, value, issues);
                case "text-autospace":
                    if (paragraph == null)
                    {
                        return true;
                    }

                    if (TryParseAutospace(value, out var autospace))
                    {
                        paragraph.TextAutospace = autospace;
                        return true;
                    }

                    return Report(false, name, value, issues);
                case "hyphens":
                    if (paragraph == null)
                    {
                        return true;
                    }

                    if (value.Equals("none", StringComparison.OrdinalIgnoreCase))
                    {
                        paragraph.RenderSoftHyphens = false;
                        return true;
                    }

                    if (value.Equals("manual", StringComparison.OrdinalIgnoreCase) ||
                        value.Equals("auto", StringComparison.OrdinalIgnoreCase))
                    {
                        paragraph.RenderSoftHyphens = true;
                        return true;
                    }

                    return Report(false, name, value, issues);
                default:
                    return false;
            }
        }

        internal static List<string> SplitTopLevel(string text, char separator)
        {
            var items = new List<string>();
            var depth = 0;
            var quote = '\0';
            var start = 0;
            for (var index = 0; index < text.Length; index++)
            {
                var c = text[index];
                if (quote != '\0')
                {
                    if (c == quote) quote = '\0';
                    continue;
                }

                if (c == '\'' || c == '"')
                {
                    quote = c;
                }
                else if (c == '(')
                {
                    depth++;
                }
                else if (c == ')')
                {
                    if (depth > 0) depth--;
                }
                else if (depth == 0 && (c == separator || (separator == ' ' && char.IsWhiteSpace(c))))
                {
                    if (index > start) items.Add(text.Substring(start, index - start));
                    start = index + 1;
                }
            }

            if (start < text.Length) items.Add(text.Substring(start));
            return items;
        }

        private static bool Report(bool success, string name, string value, ICollection<string>? issues)
        {
            if (!success)
            {
                issues?.Add($"{name}={value} ignored");
            }

            // The property is recognized either way; do not fall through to other handlers.
            return true;
        }

        private static bool TryApplyDecorationLine(TextStyleState style, string value)
        {
            var underline = false;
            var overline = false;
            var lineThrough = false;
            var none = false;
            foreach (var token in SplitTopLevel(value, ' '))
            {
                switch (token.ToLowerInvariant())
                {
                    case "none":
                        none = true;
                        break;
                    case "underline":
                        underline = true;
                        break;
                    case "overline":
                        overline = true;
                        break;
                    case "line-through":
                        lineThrough = true;
                        break;
                    default:
                        return false;
                }
            }

            if (none && (underline || overline || lineThrough))
            {
                return false;
            }

            if (!none && !underline && !overline && !lineThrough)
            {
                return false;
            }

            style.Underline = underline;
            style.Overline = overline;
            style.Strikethrough = lineThrough;
            return true;
        }

        private static bool TryApplyDecorationStyle(TextStyleState style, string value)
        {
            switch (value.ToLowerInvariant())
            {
                case "solid":
                    style.DecorationStyle = TextDecorationStyle.Solid;
                    return true;
                case "double":
                    style.DecorationStyle = TextDecorationStyle.Double;
                    return true;
                case "dotted":
                    style.DecorationStyle = TextDecorationStyle.Dotted;
                    return true;
                case "dashed":
                    style.DecorationStyle = TextDecorationStyle.Dashed;
                    return true;
                case "wavy":
                    style.DecorationStyle = TextDecorationStyle.Wavy;
                    return true;
                default:
                    return false;
            }
        }

        private static bool TryApplyDecorationThickness(TextStyleState style, string value)
        {
            if (value.Equals("auto", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("from-font", StringComparison.OrdinalIgnoreCase))
            {
                style.DecorationThickness = 1f;
                return true;
            }

            // A bare number or percentage is a multiplier of the font's own decoration thickness.
            if (value.EndsWith("%", StringComparison.Ordinal) &&
                TryParseNumber(value.Substring(0, value.Length - 1), out var percent) && percent > 0f)
            {
                style.DecorationThickness = percent / 100f;
                return true;
            }

            if (TryParseNumber(value, out var multiplier) && multiplier > 0f)
            {
                style.DecorationThickness = multiplier;
                return true;
            }

            return false;
        }

        private static bool TryApplyDecorationShorthand(TextStyleState style, string value)
        {
            var underline = false;
            var overline = false;
            var lineThrough = false;
            var anyLine = false;
            TextDecorationStyle? lineStyle = null;
            Color? lineColor = null;
            float? thickness = null;
            foreach (var token in SplitTopLevel(value, ' '))
            {
                switch (token.ToLowerInvariant())
                {
                    case "none":
                        anyLine = true;
                        continue;
                    case "underline":
                        underline = anyLine = true;
                        continue;
                    case "overline":
                        overline = anyLine = true;
                        continue;
                    case "line-through":
                        lineThrough = anyLine = true;
                        continue;
                }

                var probe = new TextStyleState();
                if (TryApplyDecorationStyle(probe, token))
                {
                    lineStyle = probe.DecorationStyle;
                }
                else if (TryParseCssColor(token, out var color))
                {
                    lineColor = color;
                }
                else if (TryApplyDecorationThickness(probe, token))
                {
                    thickness = probe.DecorationThickness;
                }
                else
                {
                    return false;
                }
            }

            if (!anyLine)
            {
                return false;
            }

            style.Underline = underline;
            style.Overline = overline;
            style.Strikethrough = lineThrough;
            style.DecorationStyle = lineStyle ?? style.DecorationStyle;
            style.DecorationColor = lineColor ?? style.DecorationColor;
            style.DecorationThickness = thickness ?? style.DecorationThickness;
            return true;
        }
        private static bool TryApplyTextShadow(TextStyleState style, string value)
        {
            if (value.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                style.Shadows = new List<TextShadowDescription>();
                return true;
            }

            var shadows = new List<TextShadowDescription>();
            foreach (var item in SplitTopLevel(value, ','))
            {
                var lengths = new List<float>(3);
                Color? color = null;
                foreach (var token in SplitTopLevel(item.Trim(), ' '))
                {
                    if (TryParseLength(token, style, out var length))
                    {
                        lengths.Add(length);
                    }
                    else if (color == null && TryParseCssColor(token, out var parsed))
                    {
                        color = parsed;
                    }
                    else
                    {
                        return false;
                    }
                }

                if (lengths.Count < 2 || lengths.Count > 3 || (lengths.Count == 3 && lengths[2] < 0f))
                {
                    return false;
                }

                var blur = lengths.Count == 3 ? lengths[2] : 0f;
                // `currentcolor` (the default) is approximated by opaque black like the Inspector default.
                shadows.Add(new TextShadowDescription(color ?? Color.black,
                    new Vector2(lengths[0], lengths[1]), blur * BlurRadiusToSigma));
            }

            if (shadows.Count == 0)
            {
                return false;
            }

            style.Shadows = shadows;
            return true;
        }

        private static bool TryApplyTextStroke(TextStyleState style, string value)
        {
            if (value.Equals("none", StringComparison.OrdinalIgnoreCase))
            {
                style.OutlineWidth = 0f;
                return true;
            }

            float? width = null;
            Color? color = null;
            foreach (var token in SplitTopLevel(value, ' '))
            {
                if (width == null && TryParseLength(token, style, out var length) && length >= 0f)
                {
                    width = length;
                }
                else if (color == null && TryParseCssColor(token, out var parsed))
                {
                    color = parsed;
                }
                else
                {
                    return false;
                }
            }

            if (width == null)
            {
                return false;
            }

            style.OutlineWidth = width;
            if (color.HasValue)
            {
                style.OutlineColor = color;
            }

            return true;
        }

        private static bool TryParseAutospace(string value, out TextAutospace autospace)
        {
            switch (value.ToLowerInvariant())
            {
                case "normal":
                    autospace = TextAutospace.Normal;
                    return true;
                case "ideograph-alpha":
                    autospace = TextAutospace.IdeographAlpha;
                    return true;
                case "ideograph-numeric":
                    autospace = TextAutospace.IdeographNumeric;
                    return true;
                case "ideograph-alpha ideograph-numeric":
                case "ideograph-numeric ideograph-alpha":
                    autospace = TextAutospace.Normal;
                    return true;
                case "no-autospace":
                case "none":
                    autospace = TextAutospace.NoAutospace;
                    return true;
                default:
                    autospace = TextAutospace.NoAutospace;
                    return false;
            }
        }

        /// <summary>
        /// Parses named colors, hex notations, <c>oklab()</c>, and <c>oklch()</c> through
        /// <see cref="ColorUtils.TryParseColor"/> plus CSS <c>rgb()</c> and <c>rgba()</c> functional notations.
        /// </summary>
        internal static bool TryParseCssColor(string text, out Color color)
        {
            color = default;
            var value = text.Trim();
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }

            var open = value.IndexOf('(');
            if (open < 0)
            {
                return ColorUtils.TryParseColor(value, out color);
            }

            var function = value.Substring(0, open).Trim().ToLowerInvariant();
            if (function == "oklab" || function == "oklch")
            {
                if (!value.EndsWith(")", StringComparison.Ordinal) ||
                    !ColorUtils.TryParseColor(value, out var parsedColor))
                {
                    return false;
                }

                color = new Color(
                    Mathf.Clamp01(parsedColor.r),
                    Mathf.Clamp01(parsedColor.g),
                    Mathf.Clamp01(parsedColor.b),
                    Mathf.Clamp01(parsedColor.a));
                return true;
            }

            if ((function != "rgb" && function != "rgba") || !value.EndsWith(")", StringComparison.Ordinal))
            {
                return false;
            }

            var parts = value.Substring(open + 1, value.Length - open - 2)
                .Split(new[] { ',', ' ', '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 3 && parts.Length != 4)
            {
                return false;
            }

            var channels = new float[4] { 0f, 0f, 0f, 1f };
            for (var index = 0; index < parts.Length; index++)
            {
                var part = parts[index];
                var isPercent = part.EndsWith("%", StringComparison.Ordinal);
                if (isPercent)
                {
                    part = part.Substring(0, part.Length - 1);
                }

                if (!TryParseNumber(part, out var number))
                {
                    return false;
                }

                if (index < 3)
                {
                    channels[index] = Mathf.Clamp01(isPercent ? number / 100f : number / 255f);
                }
                else
                {
                    channels[index] = Mathf.Clamp01(isPercent ? number / 100f : number);
                }
            }

            color = new Color(channels[0], channels[1], channels[2], channels[3]);
            return true;
        }

        private static bool TryParseNumber(string text, out float value)
        {
            return float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                   float.IsFinite(value);
        }

        /// <summary>
        /// Parses a CSS length in <c>px</c> (or unitless) and <c>em</c>. <c>em</c> needs an explicit font size
        /// on the style; otherwise the length is rejected rather than guessed.
        /// </summary>
        private static bool TryParseLength(string token, TextStyleState style, out float length)
        {
            length = 0f;
            var text = token.Trim();
            if (text.EndsWith("px", StringComparison.OrdinalIgnoreCase))
            {
                return TryParseNumber(text.Substring(0, text.Length - 2), out length);
            }

            if (text.EndsWith("em", StringComparison.OrdinalIgnoreCase))
            {
                if (!style.FontSize.HasValue || !TryParseNumber(text.Substring(0, text.Length - 2), out var em))
                {
                    return false;
                }

                length = em * style.FontSize.Value * (style.FontSizeScale ?? 1f);
                return true;
            }

            return TryParseNumber(text, out length);
        }
    }
}
