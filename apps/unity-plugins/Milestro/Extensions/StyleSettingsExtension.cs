using System.Collections.Generic;
using Milestro.Model;
using Milestro.Skia.TextLayout;

namespace Milestro.Extensions
{
    public static class StyleSettingsExtension
    {
        public static ParagraphStyle ToParagraphStyle(this ParagraphStyleSettings settings, bool ellipsize)
        {
            var ret = new ParagraphStyle();
            ret.TextAlign = settings.textAlign;
            ret.TextDirection = settings.textDirection;
            ret.WritingMode = settings.writingMode;
            ret.RenderSoftHyphens = settings.renderSoftHyphens;
            ret.TextAutospace = settings.textAutospace;
            ret.EllipsisPosition = settings.ellipsisPosition;
            ret.EllipsisMiddleRatio = settings.ellipsisMiddleRatio;
            ret.LeadingDistribution = settings.leadingDistribution;
            ret.TextBoxTrim = settings.textBoxTrim;
            ret.SetTextBoxEdge(settings.textOverEdge, settings.textUnderEdge);
            ret.WordBreak = settings.wordBreak;
            ret.LineBreakStrictness = settings.lineBreakStrictness;
            ret.TextWrapMode = settings.textWrapMode;
            ret.HangingPunctuation = settings.hangingPunctuation;
            ApplyStrutStyle(ret, settings.strutStyle);
            if (settings.singleLine)
            {
                ret.MaxLines = 1;
            }
            else if (settings.maxLines > 0)
            {
                ret.MaxLines = (ulong)settings.maxLines;
            }

            if ((settings.singleLine || settings.maxLines > 0) && ellipsize)
            {
                ret.SetEllipsis(settings.ellipsisString);
            }

            return ret;
        }

        private static void ApplyStrutStyle(ParagraphStyle target, StrutStyleSettings strut)
        {
            if (strut == null || !strut.enabled)
            {
                return;
            }

            using var native = new StrutStyle();
            native.Leading = true;
            native.FontSize = strut.fontSize;
            native.Height = strut.height;
            native.HeightOverride = strut.heightOverride;
            native.ForceStrutHeight = strut.forceHeight;
            native.HalfLeading = strut.halfLeading;
            target.SetStrutStyle(native);
        }

        public static TextStyle ToTextStyle(this TextStyleSettings settings)
        {
            var ret = new TextStyle();
            ret.SetFontFamilies(new List<string>(settings.fontFamilies));
            ret.FontSize = settings.size;
            ret.Locale = settings.locale;
            ret.Color = settings.textColor;
            foreach (var shadow in settings.shadows)
            {
                ret.AddShadow(shadow.Color, shadow.Offset, shadow.BlurSigma);
            }
            if (settings.glowRadius > 0f && settings.glowColor.a > 0f)
            {
                ret.AddGlow(settings.glowColor, settings.glowRadius);
            }

            if (settings.outlineWidth > 0f && settings.outlineColor.a > 0f)
            {
                ret.SetOutline(settings.outlineColor, settings.outlineWidth);
            }

            foreach (var variation in settings.fontVariations)
            {
                if (variation.IsValid)
                {
                    ret.SetFontVariation(variation.Tag, variation.Value);
                }
            }

            if (settings.decoration != TextDecoration.NoDecoration)
            {
                ret.Decoration = settings.decoration;
                ret.DecorationStyle = settings.decorationStyle;
                ret.DecorationThicknessMultiplier = settings.decorationThickness;
                if (settings.decorationColor.a > 0f)
                {
                    ret.DecorationColor = settings.decorationColor;
                }
            }

            ret.LetterSpacing = settings.letterSpacing;
            ret.WordSpacing = settings.wordSpacing;
            if (settings.lineHeight > 0f)
            {
                ret.Height = settings.lineHeight;
                ret.HeightOverride = true;
            }

            if (settings.weight > FontWeight.Invisible && settings.weight <= FontWeight.ExtraBlack)
            {
                ret.SetFontStyle(settings.weight, settings.width, settings.slant);
            }

            return ret;
        }
    }
}
