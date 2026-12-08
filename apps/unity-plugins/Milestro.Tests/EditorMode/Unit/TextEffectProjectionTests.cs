using System.Collections.Generic;
using System.Linq;
using Milestro.Extensions;
using Milestro.Model;
using Milestro.RichTextParser;
using Milestro.Skia.TextLayout;
using NUnit.Framework;
using UnityEngine;

namespace Milestro.Tests
{
    /// <summary>
    /// Native-backed projection tests for outline, glow, variable-font axes, decoration styling,
    /// soft hyphens, text-autospace and strut settings.
    /// </summary>
    public class TextEffectProjectionTests
    {
        [Test]
        public void OutlineAndVariationsRoundTripThroughNativeStyle()
        {
            using var style = new TextStyle();
            style.SetOutline(new Color32(10, 20, 30, 255), 3f);
            style.SetFontVariation("wght", 700f);
            style.SetFontVariation("wdth", 80f);
            style.SetFontVariation("wght", 650f);

            Assert.That(style.OutlineWidth, Is.EqualTo(3f));
            Assert.That(style.OutlineColor, Is.EqualTo(new Color32(10, 20, 30, 255)));
            var variations = style.GetFontVariations();
            Assert.That(variations.Select(item => item.Tag), Is.EqualTo(new[] { "wght", "wdth" }));
            Assert.That(variations[0].Value, Is.EqualTo(650f));

            style.RemoveFontVariation("wdth");
            Assert.That(style.FontVariationCount, Is.EqualTo(1));
            style.ClearOutline();
            Assert.That(style.OutlineWidth, Is.Zero);
            Assert.Throws<System.ArgumentException>(() => style.SetFontVariation("toolong", 1f));
        }

        [Test]
        public void RichTextProjectionInheritsAndOverridesEffects()
        {
            using var source = new TextStyle();
            source.SetOutline(new Color32(1, 2, 3, 255), 2f);
            source.SetFontVariation("wght", 800f);

            using var inherited = new TextStyleState().ToTextStyle(source);
            Assert.That(inherited.OutlineWidth, Is.EqualTo(2f));
            Assert.That(inherited.GetFontVariations().Single().Value, Is.EqualTo(800f));

            var state = new TextStyleState
            {
                OutlineWidth = 5f,
                OutlineColor = new Color(1f, 0f, 0f, 1f),
                Overline = true,
                DecorationStyle = TextDecorationStyle.Wavy,
                DecorationThickness = 2f,
                Shadows = new List<TextShadowDescription>
                {
                    new TextShadowDescription(new Color32(0, 0, 0, 255), new Vector2(1, 2), 3),
                },
            };
            state.FontVariationOperations.Add(new FontVariationOperation(FontVariationOperationType.Set, "wdth", 75f));
            using var projected = state.ToTextStyle(source);

            Assert.That(projected.OutlineWidth, Is.EqualTo(5f));
            Assert.That(projected.OutlineColor, Is.EqualTo(new Color32(255, 0, 0, 255)));
            Assert.That(projected.Decoration, Is.EqualTo(TextDecoration.Overline));
            Assert.That(projected.DecorationStyle, Is.EqualTo(TextDecorationStyle.Wavy));
            Assert.That(projected.DecorationThicknessMultiplier, Is.EqualTo(2f));
            Assert.That(projected.GetShadows(), Has.Count.EqualTo(1));
            Assert.That(projected.GetFontVariations().Select(item => item.Tag), Is.EqualTo(new[] { "wght", "wdth" }));

            // The base style is untouched.
            Assert.That(source.OutlineWidth, Is.EqualTo(2f));
            Assert.That(source.GetFontVariations(), Has.Count.EqualTo(1));
        }

        [Test]
        public void SettingsProjectGlowOutlineVariationsAndDecoration()
        {
            var textSettings = new TextStyleSettings
            {
                outlineWidth = 4f,
                outlineColor = Color.red,
                glowRadius = 6f,
                glowColor = Color.cyan,
                fontVariations = new[] { new FontVariationSetting("wght", 300f), new FontVariationSetting("bad", 1f) },
                decoration = TextDecoration.Underline,
                decorationStyle = TextDecorationStyle.Dotted,
                decorationThickness = 1.5f,
            };
            using var textStyle = textSettings.ToTextStyle();

            Assert.That(textStyle.OutlineWidth, Is.EqualTo(4f));
            Assert.That(textStyle.GetShadows().Single().Offset, Is.EqualTo(Vector2.zero));
            Assert.That(textStyle.GetShadows().Single().BlurSigma, Is.EqualTo(6.0).Within(1e-6));
            Assert.That(textStyle.GetFontVariations().Single().Tag, Is.EqualTo("wght"));
            Assert.That(textStyle.Decoration, Is.EqualTo(TextDecoration.Underline));
            Assert.That(textStyle.DecorationStyle, Is.EqualTo(TextDecorationStyle.Dotted));

        }

        [Test]
        public void ParagraphSettingsProjectAutospaceSoftHyphensAndStrut()
        {
            var paragraphSettings = new ParagraphStyleSettings
            {
                textAutospace = TextAutospace.IdeographNumeric,
                renderSoftHyphens = false,
                strutStyle = new StrutStyleSettings(true, 20f, 1.5f, true, true, true),
            };
            using var paragraphStyle = paragraphSettings.ToParagraphStyle(false);

            Assert.That(paragraphStyle.TextAutospace, Is.EqualTo(TextAutospace.IdeographNumeric));
            Assert.That(paragraphStyle.RenderSoftHyphens, Is.False);
            using var strut = paragraphStyle.GetStrutStyle();
            Assert.That(strut.Leading, Is.True);
            Assert.That(strut.FontSize, Is.EqualTo(20f));
            Assert.That(strut.Height, Is.EqualTo(1.5f));
            Assert.That(strut.ForceStrutHeight, Is.True);
            Assert.That(strut.HalfLeading, Is.True);
        }

        [Test]
        public void PayloadParagraphStyleKeepsBaseOptionsAndBlockOverrides()
        {
            using var baseStyle = new ParagraphStyle
            {
                RenderSoftHyphens = true,
                TextAutospace = TextAutospace.Normal,
            };
            using var strutSource = new StrutStyle { Leading = true, FontSize = 18f, Height = 2f, HeightOverride = true };
            baseStyle.SetStrutStyle(strutSource);

            using var inherited = new ParagraphStyleState().ToParagraphStyle(baseStyle);
            Assert.That(inherited.RenderSoftHyphens, Is.True);
            Assert.That(inherited.TextAutospace, Is.EqualTo(TextAutospace.Normal));
            using var inheritedStrut = inherited.GetStrutStyle();
            Assert.That(inheritedStrut.FontSize, Is.EqualTo(18f));

            using var overridden = new ParagraphStyleState
            {
                TextAutospace = TextAutospace.NoAutospace,
                RenderSoftHyphens = false,
            }.ToParagraphStyle(baseStyle);
            Assert.That(overridden.RenderSoftHyphens, Is.False);
            Assert.That(overridden.TextAutospace, Is.EqualTo(TextAutospace.NoAutospace));
        }
    }
}
