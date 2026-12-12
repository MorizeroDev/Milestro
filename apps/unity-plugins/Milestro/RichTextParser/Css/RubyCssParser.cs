#nullable enable
using System;
using System.Globalization;
using Milestro.Skia.TextLayout;

namespace Milestro.RichTextParser.Css
{
    internal static class RubyCssParser
    {
        internal static RubyStyle CreateDefault()
        {
            return new RubyStyle
            {
                Position = RubyPosition.Above,
                Alignment = RubyAlignment.SpaceAround,
                Overhang = RubyOverhang.Allow,
            };
        }

        internal static RubyStyle Clone(RubyStyle source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            return new RubyStyle
            {
                TextStyle = source.TextStyle,
                FontSizeMultiplier = source.FontSizeMultiplier,
                Gap = source.Gap,
                Position = source.Position,
                Alignment = source.Alignment,
                Overhang = source.Overhang,
                Overflow = source.Overflow,
            };
        }

        internal static RubyStyle Parse(string declarations)
        {
            if (declarations == null) throw new ArgumentNullException(nameof(declarations));
            var style = CreateDefault();
            Apply(style, declarations, allowTextCssProperties: false, out _, out _);
            return style;
        }

        internal static void Apply(RubyStyle style, string declarations, bool allowTextCssProperties, out bool explicitPosition)
        {
            Apply(style, declarations, allowTextCssProperties, out explicitPosition, out _);
        }

        internal static void Apply(
            RubyStyle style,
            string declarations,
            bool allowTextCssProperties,
            out bool explicitPosition,
            out bool explicitSize)
        {
            if (style == null) throw new ArgumentNullException(nameof(style));
            if (declarations == null) throw new ArgumentNullException(nameof(declarations));

            explicitPosition = false;
            explicitSize = false;
            var parser = new CssDeclarationParser(declarations);
            while (parser.TryRead(out var declaration))
            {
                if (!declaration.IsValid)
                {
                    throw new InvalidCastException($"invalid Ruby CSS declaration: {declaration.Raw}");
                }

                ParseDeclaration(style, declaration, allowTextCssProperties, ref explicitPosition, ref explicitSize);
            }
        }

        private static void ParseDeclaration(
            RubyStyle style,
            CssDeclaration declaration,
            bool allowTextCssProperties,
            ref bool explicitPosition,
            ref bool explicitSize)
        {
            var property = declaration.Property;
            var value = declaration.Value;
            var isCustomProperty = property.StartsWith("--", StringComparison.Ordinal);
            if (!isCustomProperty && property.Equals("ruby-position", StringComparison.OrdinalIgnoreCase))
            {
                if (value.Equals("over", StringComparison.OrdinalIgnoreCase))
                {
                    style.Position = RubyPosition.Above;
                    explicitPosition = true;
                }
                else if (value.Equals("under", StringComparison.OrdinalIgnoreCase))
                {
                    style.Position = RubyPosition.Below;
                    explicitPosition = true;
                }
                else throw InvalidProperty(property, value);
            }
            else if (!isCustomProperty && property.Equals("ruby-align", StringComparison.OrdinalIgnoreCase))
            {
                if (value.Equals("start", StringComparison.OrdinalIgnoreCase)) style.Alignment = RubyAlignment.Start;
                else if (value.Equals("center", StringComparison.OrdinalIgnoreCase)) style.Alignment = RubyAlignment.Center;
                else if (value.Equals("space-around", StringComparison.OrdinalIgnoreCase))
                {
                    style.Alignment = RubyAlignment.SpaceAround;
                }
                else if (value.Equals("space-between", StringComparison.OrdinalIgnoreCase))
                {
                    style.Alignment = RubyAlignment.SpaceBetween;
                }
                else throw InvalidProperty(property, value);
            }
            else if (!isCustomProperty && property.Equals("ruby-overhang", StringComparison.OrdinalIgnoreCase))
            {
                if (value.Equals("none", StringComparison.OrdinalIgnoreCase)) style.Overhang = RubyOverhang.None;
                else if (value.Equals("auto", StringComparison.OrdinalIgnoreCase)) style.Overhang = RubyOverhang.Allow;
                else throw InvalidProperty(property, value);
            }
            else if (isCustomProperty && property.Equals("--milestro-ruby-overflow", StringComparison.Ordinal))
            {
                if (value.Equals("preserve-base", StringComparison.Ordinal)) style.Overflow = RubyOverflow.PreserveBase;
                else if (value.Equals("inline", StringComparison.Ordinal)) style.Overflow = RubyOverflow.Inline;
                else throw InvalidProperty(property, value);
            }
            else if (isCustomProperty && property.Equals("--milestro-ruby-size", StringComparison.Ordinal))
            {
                if (!TryParseFiniteFloat(value, out var fontSizeMultiplier) || fontSizeMultiplier <= 0)
                {
                    throw InvalidProperty(property, value);
                }

                style.FontSizeMultiplier = fontSizeMultiplier;
                explicitSize = true;
            }
            else if (isCustomProperty && property.Equals("--milestro-ruby-gap", StringComparison.Ordinal))
            {
                if (!TryParseFiniteFloat(value, out var gap) || gap < 0) throw InvalidProperty(property, value);
                style.Gap = gap;
            }
            else if (allowTextCssProperties &&
                     !property.StartsWith("ruby-", StringComparison.OrdinalIgnoreCase) &&
                     !property.StartsWith("--milestro-ruby-", StringComparison.OrdinalIgnoreCase))
            {
                // Non-ruby properties (e.g. color, font-weight, font-style) are handled by CssParser.
            }
            else
            {
                throw new InvalidCastException($"unsupported Ruby CSS property: {property}");
            }
        }

        private static InvalidCastException InvalidProperty(CssSlice property, CssSlice value)
        {
            return new InvalidCastException($"invalid Ruby CSS value for {property}: {value}");
        }

        private static bool TryParseFiniteFloat(CssSlice value, out float result)
        {
            return float.TryParse(value.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out result) &&
                   !float.IsNaN(result) && !float.IsInfinity(result);
        }
    }
}
