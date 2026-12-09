using System.Collections.Generic;
using System.Linq;
using Milestro.Model;
using Milestro.RichTextParser;
using NUnit.Framework;
using UnityEngine;

namespace Milestro.Tests
{
    public class TextEffectCssParserTests
    {
        [Test]
        public void ParsesTextShadowListAndNone()
        {
            var state = ParseSingle("<span style=\"text-shadow: 2px 3px 4px #ff0000, -1px 1px rgba(0, 0, 255, 0.5)\">x</span>");

            Assert.That(state.Shadows, Has.Count.EqualTo(2));
            Assert.That(state.Shadows![0].Offset, Is.EqualTo(new Vector2(2, 3)));
            // CSS blur radius is twice the Gaussian sigma.
            Assert.That(state.Shadows[0].BlurSigma, Is.EqualTo(2.0).Within(1e-6));
            Assert.That(state.Shadows[0].Color, Is.EqualTo(new Color32(255, 0, 0, 255)));
            Assert.That(state.Shadows[1].Offset, Is.EqualTo(new Vector2(-1, 1)));
            Assert.That(state.Shadows[1].BlurSigma, Is.Zero);

            var cleared = ParseSingle("<span style=\"text-shadow: none\">x</span>");
            Assert.That(cleared.Shadows, Is.Not.Null.And.Empty);
        }

        [TestCase("-webkit-text-stroke: 3px #00ff00", 3f, true)]
        [TestCase("--milestro-text-stroke: 2 red", 2f, true)]
        [TestCase("-webkit-text-stroke: 0", 0f, false)]
        public void ParsesTextStroke(string declaration, float width, bool hasColor)
        {
            var state = ParseSingle($"<span style=\"{declaration}\">x</span>");

            Assert.That(state.OutlineWidth, Is.EqualTo(width));
            Assert.That(state.OutlineColor.HasValue, Is.EqualTo(hasColor));
        }

        [TestCase("text-shadow: 1px")]
        [TestCase("text-shadow: 1px 2px -3px")]
        [TestCase("-webkit-text-stroke: red")]
        [TestCase("-webkit-text-stroke: -2px red")]
        public void InvalidShadowAndStrokeDeclarationsAreIgnored(string declaration)
        {
            var state = ParseSingle($"<span style=\"{declaration}\">x</span>");

            Assert.That(state.Shadows, Is.Null);
            Assert.That(state.OutlineWidth, Is.Null);
        }

        [Test]
        public void ParsesDecorationLonghands()
        {
            var state = ParseSingle("<span style=\"text-decoration-line: underline overline; " +
                                    "text-decoration-style: wavy; text-decoration-color: #112233; " +
                                    "text-decoration-thickness: 2\">x</span>");

            Assert.That(state.Underline, Is.True);
            Assert.That(state.Overline, Is.True);
            Assert.That(state.Strikethrough, Is.False);
            Assert.That(state.DecorationStyle, Is.EqualTo(TextDecorationStyle.Wavy));
            Assert.That(state.DecorationColor, Is.Not.Null);
            Assert.That(state.DecorationThickness, Is.EqualTo(2f));
        }

        [Test]
        public void ParsesDecorationShorthand()
        {
            var state = ParseSingle("<span style=\"text-decoration: line-through dashed red\">x</span>");

            Assert.That(state.Strikethrough, Is.True);
            Assert.That(state.Underline, Is.False);
            Assert.That(state.DecorationStyle, Is.EqualTo(TextDecorationStyle.Dashed));
            Assert.That(state.DecorationColor, Is.Not.Null);
        }

        [TestCase("text-decoration-line: sideways")]
        [TestCase("text-decoration-line: none underline")]
        [TestCase("text-decoration-style: squiggly")]
        public void InvalidDecorationDeclarationsAreIgnored(string declaration)
        {
            var state = ParseSingle($"<span style=\"{declaration}\">x</span>");

            Assert.That(state.Underline, Is.False);
            Assert.That(state.DecorationStyle, Is.Null);
        }

        [Test]
        public void ParsesFontVariationSettings()
        {
            var state = ParseSingle("<span style=\"font-variation-settings: 'wght' 650, &quot;wdth&quot; 80.5, 'GRAD' -25\">x</span>");

            var operations = state.FontVariationOperations;
            Assert.That(operations, Has.Count.EqualTo(3));
            Assert.That(operations.Select(item => item.Tag), Is.EqualTo(new[] { "wght", "wdth", "GRAD" }));
            Assert.That(operations.Select(item => item.Value), Is.EqualTo(new[] { 650f, 80.5f, -25f }));
            Assert.That(operations.All(item => item.Type == FontVariationOperationType.Set));

            var reset = ParseSingle("<span style=\"font-variation-settings: normal\">x</span>");
            Assert.That(reset.FontVariationOperations.Single().Type, Is.EqualTo(FontVariationOperationType.ResetAll));
        }

        [TestCase("font-variation-settings: wght 500")]
        [TestCase("font-variation-settings: 'weight' 500")]
        [TestCase("font-variation-settings: 'wght'")]
        [TestCase("font-variation-settings: 'wght' 1, ")]
        public void InvalidVariationSettingsAreIgnored(string declaration)
        {
            var state = ParseSingle($"<span style=\"{declaration}\">x</span>");

            Assert.That(state.FontVariationOperations, Is.Empty);
        }

        [Test]
        public void ParagraphStyleCarriesAutospaceAndHyphens()
        {
            var payload = Parse("<p style=\"text-autospace: ideograph-alpha; hyphens: none\">x</p>");

            var block = payload.Blocks.First();
            Assert.That(block.Style.TextAutospace, Is.EqualTo(TextAutospace.IdeographAlpha));
            Assert.That(block.Style.RenderSoftHyphens, Is.False);
        }

        [Test]
        public void SpanLevelAutospaceAndHyphensDoNotAffectInlineStyle()
        {
            var payload = Parse("<p><span style=\"text-autospace: normal; hyphens: none\">x</span></p>");

            var block = payload.Blocks.First();
            Assert.That(block.Style.TextAutospace, Is.Null);
            Assert.That(block.Style.RenderSoftHyphens, Is.Null);
        }

        [Test]
        public void StyleStateCloneKeepsEffectOverrides()
        {
            var state = ParseSingle("<span style=\"-webkit-text-stroke: 2px red; text-shadow: 1px 1px 0 black; " +
                                    "text-decoration-line: overline; font-variation-settings: 'wght' 700\">x</span>");

            var clone = state.Clone();

            Assert.That(clone.OutlineWidth, Is.EqualTo(2f));
            Assert.That(clone.Shadows, Has.Count.EqualTo(1));
            Assert.That(clone.Overline, Is.True);
            Assert.That(clone.FontVariationOperations, Has.Count.EqualTo(1));
            clone.Shadows!.Clear();
            Assert.That(state.Shadows, Has.Count.EqualTo(1));
        }

        [Test]
        public void ParsesOklchAndOklabColorsOnFontAndStyle()
        {
            var oklchState = ParseSingle("<font color=\"oklch(0.75 0.14 230)\">x</font>");
            Assert.That(oklchState.Color, Is.Not.Null);
            Assert.That(oklchState.Color!.Value.b, Is.GreaterThan(oklchState.Color!.Value.r));
            Assert.That(oklchState.Color!.Value.a, Is.EqualTo(1f).Within(0.01f));

            var cssState = ParseSingle(
                "<span style=\"color: oklch(72% 0.15 150deg / 80%); background-color: oklab(0.65 -0.1 0.08 / 0.5); " +
                "-webkit-text-stroke: 1.5px oklch(0.8 0.12 40)\">x</span>");
            Assert.That(cssState.Color, Is.Not.Null);
            Assert.That(cssState.Color!.Value.g, Is.GreaterThan(cssState.Color!.Value.r));
            Assert.That(cssState.Color!.Value.a, Is.EqualTo(0.8f).Within(0.01f));
            Assert.That(cssState.BackgroundColor, Is.Not.Null);
            Assert.That(cssState.BackgroundColor!.Value.a, Is.EqualTo(0.5f).Within(0.01f));
            Assert.That(cssState.OutlineColor, Is.Not.Null);

            var fallback = ParseSingle("<span style=\"color: #22c55e; color: unknown(75%)\">x</span>");
            Assert.That(fallback.Color, Is.Not.Null);
            Assert.That(fallback.Color!.Value.g, Is.GreaterThan(0.7f));
        }

        private static TextStyleState ParseSingle(string markup)
        {
            var payload = Parse(markup);
            Assert.That(payload.Body, Has.Count.EqualTo(1));
            return payload.Body[0].TextStyle;
        }

        private static ParagraphPayload Parse(string markup)
        {
            var parser = new RichTextParser.RichTextParser();
            parser.ParseText(markup);
            return parser.ConvertToSegments();
        }
    }
}
