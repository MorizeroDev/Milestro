#nullable enable
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Milestro.Model;
using Milestro.Skia;
using Milestro.Skia.TextLayout;
using Paraparty.Colors;
using UnityEngine;

namespace Milestro.RichTextParser
{
    internal enum FontFeatureOperationType
    {
        ResetAll,
        Set,
        Remove,
    }

    internal readonly struct FontFeatureOperation
    {
        internal FontFeatureOperation(FontFeatureOperationType type, string? feature = null, int value = 0)
        {
            Type = type;
            Feature = feature;
            Value = value;
        }

        internal FontFeatureOperationType Type { get; }
        internal string? Feature { get; }
        internal int Value { get; }
    }

    internal enum FontVariationOperationType
    {
        ResetAll,
        Set,
        Remove,
    }

    internal readonly struct FontVariationOperation
    {
        internal FontVariationOperation(FontVariationOperationType type, string? tag = null, float value = 0f)
        {
            Type = type;
            Tag = tag;
            Value = value;
        }

        internal FontVariationOperationType Type { get; }
        internal string? Tag { get; }
        internal float Value { get; }
    }

    /// <summary>
    /// Tracks the inline text style overrides collected while walking rich text markup.
    /// </summary>
    /// <remarks>
    /// This is parser state, not a complete text style. The parser mutates a freshly cloned
    /// instance while applying one element's attributes, then treats that instance as an
    /// immutable snapshot for the text segments and child elements produced from that element.
    /// Nullable properties mean that markup did not specify an override and the final
    /// <c>TextStyle</c> should inherit that value from the caller-provided base style.
    /// Non-null properties are explicit rich text overrides for the current segment.
    /// </remarks>
    public class TextStyleState
    {
        internal bool InlineVisible { get; set; } = true;
        /// <summary>
        /// Whether underline decoration should be added to the inherited decoration flags.
        /// </summary>
        public bool Underline { get; set; } = false;

        /// <summary>
        /// Whether line-through decoration should be added to the inherited decoration flags.
        /// </summary>
        public bool Strikethrough { get; set; } = false;

        /// <summary>
        /// Whether overline decoration should be added to the inherited decoration flags.
        /// </summary>
        public bool Overline { get; set; } = false;

        /// <summary>
        /// Optional decoration line style override (CSS <c>text-decoration-style</c>).
        /// </summary>
        public TextDecorationStyle? DecorationStyle { get; set; } = null;

        /// <summary>
        /// Optional decoration line color override (CSS <c>text-decoration-color</c>).
        /// </summary>
        public Color? DecorationColor { get; set; } = null;

        /// <summary>
        /// Optional decoration thickness multiplier (CSS <c>text-decoration-thickness</c>).
        /// </summary>
        public float? DecorationThickness { get; set; } = null;

        /// <summary>
        /// Optional outline color override (CSS <c>-webkit-text-stroke</c>).
        /// </summary>
        public Color? OutlineColor { get; set; } = null;

        /// <summary>
        /// Optional outline width override in paragraph text units; 0 removes an inherited outline.
        /// </summary>
        public float? OutlineWidth { get; set; } = null;

        /// <summary>
        /// Optional shadow list override (CSS <c>text-shadow</c>). An empty list removes inherited shadows;
        /// null inherits them.
        /// </summary>
        public List<TextShadowDescription>? Shadows { get; set; } = null;

        /// <summary>
        /// Computed CSS <c>text-combine-upright</c> value. <c>true</c> means the text
        /// participates in a tate-chu-yoko group; <c>false</c> is the inherited
        /// <c>none</c> default.
        /// </summary>
        public bool TextCombineUprightAll { get; set; } = false;

        /// <summary>
        /// Computed CSS <c>text-combine-upright: digits [2-4]</c> maximum digit run length.
        /// Null means auto-digit combination is disabled.
        /// </summary>
        public int? CombineUprightDigits { get; set; } = null;

        /// <summary>
        /// Computed <c>--milestro-text-combine-upright-sizing</c> value for a
        /// tate-chu-yoko group. <see cref="TateChuYokoSizing.Squeeze"/> is the
        /// CSS-compatible default; <see cref="TateChuYokoSizing.Grow"/> keeps the
        /// natural width and widens the column.
        /// </summary>
        public TateChuYokoSizing TextCombineUprightSizing { get; set; } =
            TateChuYokoSizing.Squeeze;

        /// <summary>
        /// Computed CSS <c>text-orientation</c> value. <see cref="VerticalTextOrientation.Mixed"/>
        /// keeps the native ICU classification; other values override it for this range.
        /// </summary>
        public VerticalTextOrientation TextOrientation { get; set; } =
            VerticalTextOrientation.Mixed;

        /// <summary>
        /// Whether soft line breaks are suppressed inside this inline range.
        /// The default preserves normal wrapping; explicit line breaks are unaffected.
        /// </summary>
        public bool NoWrap { get; set; } = false;

        public TextTransform TextTransform { get; set; } = TextTransform.None;

        internal bool IsSmallCapsLowercase { get; set; }

        /// <summary>
        /// Optional numeric font weight override.
        /// </summary>
        public int? FontWeight { get; set; } = null;

        /// <summary>
        /// Optional font width override.
        /// </summary>
        public FontWidth? FontWidth { get; set; } = null;

        /// <summary>
        /// Optional font slant override.
        /// </summary>
        public FontSlant? FontSlant { get; set; } = null;

        /// <summary>
        /// Compatibility alias for italic markup. Setting this to <c>true</c> stores
        /// <see cref="Model.FontSlant.Italic"/> in <see cref="FontSlant"/>.
        /// </summary>
        public bool Italic
        {
            get => FontSlant == Milestro.Model.FontSlant.Italic;
            set
            {
                if (value)
                {
                    FontSlant = Milestro.Model.FontSlant.Italic;
                }
                else if (FontSlant == Milestro.Model.FontSlant.Italic)
                {
                    FontSlant = null;
                }
            }
        }

        /// <summary>
        /// Optional font family override, ordered by preferred fallback.
        /// </summary>
        public List<string>? FontFamilies { get; set; } = null;

        /// <summary>
        /// Optional tokenized font family override. This preserves whether rich text wrote
        /// <c>serif</c> as a keyword or <c>"serif"</c> as a literal font name.
        /// </summary>
        public List<FontFamilyToken>? FontFamilyTokens { get; set; } = null;

        /// <summary>
        /// Optional glyph color override.
        /// </summary>
        public Color? Color { get; set; } = null;

        public float? Alpha { get; set; } = null;

        /// <summary>
        /// Optional text-run background color override.
        /// </summary>
        public Color? BackgroundColor { get; set; } = null;

        /// <summary>
        /// Optional font size override in paragraph text units.
        /// </summary>
        public float? FontSize { get; set; } = null;

        /// <summary>
        /// Optional font size multiplier applied on top of the effective font size
        /// (the explicit <see cref="FontSize"/> override or the inherited base size).
        /// <c>&lt;sup&gt;</c>/<c>&lt;sub&gt;</c> compose this value multiplicatively
        /// across nesting; the <c>fscale</c> span attribute sets it absolutely.
        /// </summary>
        public float? FontSizeScale { get; set; } = null;

        /// <summary>
        /// Optional line-height multiplier override for this text run.
        /// </summary>
        public float? LineHeight { get; set; } = null;

        /// <summary>
        /// Optional letter spacing override.
        /// </summary>
        public float? LetterSpacing { get; set; } = null;

        /// <summary>
        /// Optional baseline shift override in paragraph text units.
        /// Takes precedence over <see cref="BaselineShiftEm"/> when both are set.
        /// </summary>
        public float? BaselineShift { get; set; } = null;

        /// <summary>
        /// Optional baseline shift override expressed in em units of the effective
        /// font size before <see cref="FontSizeScale"/> is applied. Positive values
        /// raise the baseline. <c>&lt;sup&gt;</c>/<c>&lt;sub&gt;</c> compose this
        /// value additively across nesting; the <c>voffset-em</c> span attribute
        /// sets it absolutely.
        /// </summary>
        public float? BaselineShiftEm { get; set; } = null;

        /// <summary>
        /// Optional locale override used by text shaping and font fallback.
        /// </summary>
        public string? Locale { get; set; } = null;

        internal List<FontFeatureOperation> FontFeatureOperations { get; } = new List<FontFeatureOperation>();

        internal List<FontVariationOperation> FontVariationOperations { get; } = new List<FontVariationOperation>();

        /// <summary>
        /// Creates an inherited snapshot for a rich text element so its attributes can be
        /// applied without mutating the parent or sibling segment state.
        /// </summary>
        public TextStyleState Clone()
        {
            var ret = new TextStyleState();
            ret.InlineVisible = InlineVisible;

            ret.Underline = Underline;
            ret.Strikethrough = Strikethrough;
            ret.Overline = Overline;
            ret.DecorationStyle = DecorationStyle;
            ret.DecorationColor = DecorationColor;
            ret.DecorationThickness = DecorationThickness;
            ret.OutlineColor = OutlineColor;
            ret.OutlineWidth = OutlineWidth;
            ret.Shadows = Shadows == null ? null : new List<TextShadowDescription>(Shadows);
            ret.TextCombineUprightAll = TextCombineUprightAll;
            ret.CombineUprightDigits = CombineUprightDigits;
            ret.TextCombineUprightSizing = TextCombineUprightSizing;
            ret.TextOrientation = TextOrientation;
            ret.NoWrap = NoWrap;
            ret.TextTransform = TextTransform;
            ret.IsSmallCapsLowercase = IsSmallCapsLowercase;

            ret.FontWeight = FontWeight;
            ret.FontWidth = FontWidth;
            ret.FontSlant = FontSlant;
            ret.FontFamilies = FontFamilies == null ? null : new List<string>(FontFamilies);
            ret.FontFamilyTokens = FontFamilyTokens == null ? null : new List<FontFamilyToken>(FontFamilyTokens);
            ret.Color = Color;
            ret.Alpha = Alpha;
            ret.BackgroundColor = BackgroundColor;
            ret.FontSize = FontSize;
            ret.FontSizeScale = FontSizeScale;
            ret.LineHeight = LineHeight;
            ret.LetterSpacing = LetterSpacing;
            ret.BaselineShift = BaselineShift;
            ret.BaselineShiftEm = BaselineShiftEm;
            ret.Locale = Locale;
            ret.FontFeatureOperations.AddRange(FontFeatureOperations);
            ret.FontVariationOperations.AddRange(FontVariationOperations);

            return ret;
        }

#if UNITY_EDITOR
        public string GenerateRichText()
        {
            var sb = new StringBuilder();
            if (FontWeight.HasValue || Color.HasValue || FontSize.HasValue ||
                FontFamilies != null || FontFamilyTokens != null)
            {
                sb.Append("<font");
                if (FontWeight.HasValue)
                {
                    AppendAttribute(sb, "weight", FontWeight.Value.ToString(CultureInfo.InvariantCulture));
                }

                if (Color.HasValue)
                {
                    AppendAttribute(sb, "color", ColorUtils.SerializeColor(Color.Value));
                }

                if (FontSize.HasValue)
                {
                    AppendAttribute(sb, "size", FontSize.Value.ToString(CultureInfo.InvariantCulture));
                }

                if (FontFamilyTokens != null)
                {
                    AppendAttribute(sb, "face", FontFamilyParser.FormatFontFamilyList(FontFamilyTokens));
                }
                else if (FontFamilies != null)
                {
                    AppendAttribute(sb, "face", string.Join(", ", FontFamilies));
                }

                sb.Append('>');
            }

            if (Italic)
            {
                sb.Append("<i>");
            }

            if (Underline)
            {
                sb.Append("<u>");
            }

            if (Strikethrough)
            {
                sb.Append("<s>");
            }

            if (LineHeight.HasValue || LetterSpacing.HasValue || BaselineShift.HasValue || BaselineShiftEm.HasValue ||
                FontSizeScale.HasValue || Locale != null || FontWidth.HasValue ||
                Alpha.HasValue ||
                (FontSlant.HasValue && FontSlant.Value != Milestro.Model.FontSlant.Italic) ||
                TextCombineUprightAll || CombineUprightDigits.HasValue ||
                TextOrientation != VerticalTextOrientation.Mixed || NoWrap ||
                TextTransform != TextTransform.None || BackgroundColor.HasValue)
            {
                sb.Append("<span");
                if (FontSizeScale.HasValue)
                {
                    AppendAttribute(sb, "fscale", FontSizeScale.Value.ToString(CultureInfo.InvariantCulture));
                }

                if (LetterSpacing.HasValue)
                {
                    AppendAttribute(sb, "cspace", LetterSpacing.Value.ToString(CultureInfo.InvariantCulture));
                }

                if (LineHeight.HasValue)
                {
                    AppendAttribute(sb, "lheight", LineHeight.Value.ToString(CultureInfo.InvariantCulture));
                }

                if (Alpha.HasValue)
                {
                    AppendAttribute(sb, "alpha", Alpha.Value.ToString(CultureInfo.InvariantCulture));
                }

                if (BaselineShift.HasValue)
                {
                    AppendAttribute(sb, "voffset", BaselineShift.Value.ToString(CultureInfo.InvariantCulture));
                }

                if (BaselineShiftEm.HasValue)
                {
                    AppendAttribute(sb, "voffset-em", BaselineShiftEm.Value.ToString(CultureInfo.InvariantCulture));
                }

                if (Locale != null)
                {
                    AppendAttribute(sb, "lang", Locale);
                }

                if (FontWidth.HasValue)
                {
                    AppendAttribute(sb, "width", FontWidth.Value.ToString());
                }

                if (FontSlant.HasValue && FontSlant.Value != Milestro.Model.FontSlant.Italic)
                {
                    AppendAttribute(sb, "slant", FontSlant.Value.ToString());
                }

                var styles = new List<string>();
                if (BackgroundColor.HasValue)
                {
                    styles.Add($"background-color: {ColorUtils.SerializeColor(BackgroundColor.Value)}");
                }

                if (TextTransform != TextTransform.None)
                {
                    styles.Add($"text-transform: {TextTransform.ToString().ToLowerInvariant()}");
                }

                if (NoWrap)
                {
                    styles.Add("white-space: nowrap");
                }

                if (TextCombineUprightAll)
                {
                    styles.Add("text-combine-upright: all");
                    if (TextCombineUprightSizing == TateChuYokoSizing.Grow)
                    {
                        styles.Add("--milestro-text-combine-upright-sizing: grow");
                    }
                }
                else if (CombineUprightDigits.HasValue)
                {
                    styles.Add($"text-combine-upright: digits {CombineUprightDigits.Value.ToString(CultureInfo.InvariantCulture)}");
                    if (TextCombineUprightSizing == TateChuYokoSizing.Grow)
                    {
                        styles.Add("--milestro-text-combine-upright-sizing: grow");
                    }
                }

                if (TextOrientation != VerticalTextOrientation.Mixed)
                {
                    styles.Add($"text-orientation: {TextOrientation.ToString().ToLowerInvariant()}");
                }

                if (styles.Count > 0)
                {
                    AppendAttribute(sb, "style", string.Join("; ", styles));
                }

                sb.Append('>');
            }

            return sb.ToString();
        }

        private static void AppendAttribute(StringBuilder sb, string name, string value)
        {
            sb.Append(' ')
                .Append(name)
                .Append("=\"")
                .Append(EscapeAttribute(value))
                .Append('"');
        }

        private static string EscapeAttribute(string value)
        {
            return value
                .Replace("&", "&amp;")
                .Replace("\"", "&quot;")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;");
        }

        public override string ToString()
        {
            return GenerateRichText();
        }
#endif
    }
}
