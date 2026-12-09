#nullable enable
using System;
using System.Collections.Generic;
using Milestro.Extensions;
using Milestro.Model;
using Milestro.RichTextParser;
using Milestro.Skia;
using Milestro.Skia.TextLayout;
using NUnit.Framework;
using UnityEngine;
using SkCanvas = Milestro.Skia.Canvas;

namespace Milestro.Tests
{
    [TestFixture]
    public sealed class Phase2ManagedBridgeTests
    {
        [Test]
        public void ParagraphStyleSettings_DefaultsValidationChangeNotificationsAndClone()
        {
            var settings = new ParagraphStyleSettings();

            Assert.That(settings.maxLines, Is.EqualTo(0));
            Assert.That(settings.ellipsisPosition, Is.EqualTo(EllipsisPosition.End));
            Assert.That(settings.ellipsisMiddleRatio, Is.EqualTo(0.5f));
            Assert.That(settings.leadingDistribution, Is.EqualTo(LeadingDistribution.Proportional));
            Assert.That(settings.textBoxTrim, Is.EqualTo(TextBoxTrim.None));
            Assert.That(settings.textOverEdge, Is.EqualTo(TextOverEdge.Text));
            Assert.That(settings.textUnderEdge, Is.EqualTo(TextUnderEdge.Text));
            Assert.That(settings.wordBreak, Is.EqualTo(WordBreak.Normal));
            Assert.That(settings.lineBreakStrictness, Is.EqualTo(LineBreakStrictness.Auto));
            Assert.That(settings.textWrapMode, Is.EqualTo(TextWrapMode.Wrap));
            Assert.That(settings.hangingPunctuation, Is.EqualTo(HangingPunctuation.None));

            var notifications = 0;
            settings.Changed += () => notifications++;

            // No-op assignments should not fire Changed.
            settings.maxLines = 0;
            settings.maxLines = -5;
            settings.ellipsisPosition = EllipsisPosition.End;
            settings.ellipsisMiddleRatio = 0.5f;
            settings.leadingDistribution = LeadingDistribution.Proportional;
            settings.textBoxTrim = TextBoxTrim.None;
            settings.textOverEdge = TextOverEdge.Text;
            settings.textUnderEdge = TextUnderEdge.Text;
            settings.wordBreak = WordBreak.Normal;
            settings.lineBreakStrictness = LineBreakStrictness.Auto;
            settings.textWrapMode = TextWrapMode.Wrap;
            settings.hangingPunctuation = HangingPunctuation.None;
            Assert.That(notifications, Is.EqualTo(0));

            // Actual mutations fire Changed and clamp appropriately.
            settings.textAlign = TextAlign.Center;
            settings.textDirection = TextDirection.Rtl;
            settings.writingMode = WritingMode.VerticalRl;
            settings.singleLine = false;
            settings.maxLines = 4;
            settings.ellipsisString = "---";
            settings.ellipsisPosition = EllipsisPosition.Middle;
            settings.ellipsisMiddleRatio = 1.4f;
            Assert.That(settings.ellipsisMiddleRatio, Is.EqualTo(1f));
            settings.ellipsisMiddleRatio = -0.3f;
            Assert.That(settings.ellipsisMiddleRatio, Is.EqualTo(0f));
            settings.ellipsisMiddleRatio = 0.35f;
            settings.paragraphSpacing = 14f;
            settings.renderSoftHyphens = false;
            settings.textAutospace = TextAutospace.Normal;
            settings.leadingDistribution = LeadingDistribution.Even;
            settings.textBoxTrim = TextBoxTrim.TrimBoth;
            settings.textOverEdge = TextOverEdge.Cap;
            settings.textUnderEdge = TextUnderEdge.Alphabetic;
            settings.wordBreak = WordBreak.AutoPhrase;
            settings.lineBreakStrictness = LineBreakStrictness.Strict;
            settings.textWrapMode = TextWrapMode.Pretty;
            settings.hangingPunctuation = HangingPunctuation.First | HangingPunctuation.AllowEnd;
            settings.strutStyle = new StrutStyleSettings(true, 28f, 1.4f, true, true, true);
            Assert.That(notifications, Is.GreaterThanOrEqualTo(18));

            var clone = settings.Clone();
            Assert.That(clone, Is.Not.SameAs(settings));
            Assert.That(clone.textAlign, Is.EqualTo(TextAlign.Center));
            Assert.That(clone.textDirection, Is.EqualTo(TextDirection.Rtl));
            Assert.That(clone.writingMode, Is.EqualTo(WritingMode.VerticalRl));
            Assert.That(clone.singleLine, Is.False);
            Assert.That(clone.maxLines, Is.EqualTo(4));
            Assert.That(clone.ellipsisString, Is.EqualTo("---"));
            Assert.That(clone.ellipsisPosition, Is.EqualTo(EllipsisPosition.Middle));
            Assert.That(clone.ellipsisMiddleRatio, Is.EqualTo(0.35f).Within(1e-6f));
            Assert.That(clone.paragraphSpacing, Is.EqualTo(14f));
            Assert.That(clone.renderSoftHyphens, Is.False);
            Assert.That(clone.textAutospace, Is.EqualTo(TextAutospace.Normal));
            Assert.That(clone.leadingDistribution, Is.EqualTo(LeadingDistribution.Even));
            Assert.That(clone.textBoxTrim, Is.EqualTo(TextBoxTrim.TrimBoth));
            Assert.That(clone.textOverEdge, Is.EqualTo(TextOverEdge.Cap));
            Assert.That(clone.textUnderEdge, Is.EqualTo(TextUnderEdge.Alphabetic));
            Assert.That(clone.wordBreak, Is.EqualTo(WordBreak.AutoPhrase));
            Assert.That(clone.lineBreakStrictness, Is.EqualTo(LineBreakStrictness.Strict));
            Assert.That(clone.textWrapMode, Is.EqualTo(TextWrapMode.Pretty));
            Assert.That(clone.hangingPunctuation, Is.EqualTo(HangingPunctuation.First | HangingPunctuation.AllowEnd));
            Assert.That(clone.strutStyle, Is.Not.SameAs(settings.strutStyle));
            Assert.That(clone.strutStyle.ValueEquals(settings.strutStyle), Is.True);

            // Mutating original after Clone() does not affect clone.
            settings.maxLines = -3;
            Assert.That(settings.maxLines, Is.EqualTo(0));
            Assert.That(clone.maxLines, Is.EqualTo(4));
        }

        [Test]
        public void ParagraphStyle_AllPhase2PropertiesRoundTripThroughNative()
        {
            using var style = new ParagraphStyle();

            style.EllipsisPosition = EllipsisPosition.Start;
            style.EllipsisMiddleRatio = 0.25f;
            style.LeadingDistribution = LeadingDistribution.Even;
            style.TextBoxTrim = TextBoxTrim.TrimEnd;
            style.SetTextBoxEdge(TextOverEdge.Ex, TextUnderEdge.Ideographic);
            style.WordBreak = WordBreak.KeepAll;
            style.LineBreakStrictness = LineBreakStrictness.Loose;
            style.TextWrapMode = TextWrapMode.Balance;
            style.HangingPunctuation = HangingPunctuation.First | HangingPunctuation.Last | HangingPunctuation.AllowEnd;

            Assert.That(style.EllipsisPosition, Is.EqualTo(EllipsisPosition.Start));
            Assert.That(style.EllipsisMiddleRatio, Is.EqualTo(0.25f).Within(1e-6f));
            Assert.That(style.LeadingDistribution, Is.EqualTo(LeadingDistribution.Even));
            Assert.That(style.TextBoxTrim, Is.EqualTo(TextBoxTrim.TrimEnd));
            style.GetTextBoxEdge(out var overEdge, out var underEdge);
            Assert.That(overEdge, Is.EqualTo(TextOverEdge.Ex));
            Assert.That(underEdge, Is.EqualTo(TextUnderEdge.Ideographic));
            Assert.That(style.TextOverEdge, Is.EqualTo(TextOverEdge.Ex));
            Assert.That(style.TextUnderEdge, Is.EqualTo(TextUnderEdge.Ideographic));

            // Individual edge setters preserve the opposite edge.
            style.TextOverEdge = TextOverEdge.Cap;
            Assert.That(style.TextOverEdge, Is.EqualTo(TextOverEdge.Cap));
            Assert.That(style.TextUnderEdge, Is.EqualTo(TextUnderEdge.Ideographic));

            style.TextUnderEdge = TextUnderEdge.Alphabetic;
            Assert.That(style.TextOverEdge, Is.EqualTo(TextOverEdge.Cap));
            Assert.That(style.TextUnderEdge, Is.EqualTo(TextUnderEdge.Alphabetic));

            Assert.That(style.WordBreak, Is.EqualTo(WordBreak.KeepAll));
            Assert.That(style.LineBreakStrictness, Is.EqualTo(LineBreakStrictness.Loose));
            Assert.That(style.TextWrapMode, Is.EqualTo(TextWrapMode.Balance));
            Assert.That(style.HangingPunctuation,
                Is.EqualTo(HangingPunctuation.First | HangingPunctuation.Last | HangingPunctuation.AllowEnd));
        }

        [Test]
        public void StyleSettingsExtension_ProjectsAllPhase2PropertiesAndMaxLinesEllipsisRules()
        {
            var settings = new ParagraphStyleSettings
            {
                maxLines = 3,
                ellipsisString = "...",
                ellipsisPosition = EllipsisPosition.Middle,
                ellipsisMiddleRatio = 0.4f,
                leadingDistribution = LeadingDistribution.Even,
                textBoxTrim = TextBoxTrim.TrimStart,
                textOverEdge = TextOverEdge.Cap,
                textUnderEdge = TextUnderEdge.Alphabetic,
                wordBreak = WordBreak.AutoPhrase,
                lineBreakStrictness = LineBreakStrictness.Strict,
                textWrapMode = TextWrapMode.Pretty,
                hangingPunctuation = HangingPunctuation.First | HangingPunctuation.Last,
            };

            using (var ellipsized = settings.ToParagraphStyle(ellipsize: true))
            {
                Assert.That(ellipsized.IsUnlimitedLines, Is.False);
                Assert.That(ellipsized.MaxLines, Is.EqualTo(3UL));
                Assert.That(ellipsized.IsEllipsized, Is.True);
                Assert.That(ellipsized.Ellipsis, Is.EqualTo("..."));
                Assert.That(ellipsized.EllipsisPosition, Is.EqualTo(EllipsisPosition.Middle));
                Assert.That(ellipsized.EllipsisMiddleRatio, Is.EqualTo(0.4f).Within(1e-6f));
                Assert.That(ellipsized.LeadingDistribution, Is.EqualTo(LeadingDistribution.Even));
                Assert.That(ellipsized.TextBoxTrim, Is.EqualTo(TextBoxTrim.TrimStart));
                Assert.That(ellipsized.TextOverEdge, Is.EqualTo(TextOverEdge.Cap));
                Assert.That(ellipsized.TextUnderEdge, Is.EqualTo(TextUnderEdge.Alphabetic));
                Assert.That(ellipsized.WordBreak, Is.EqualTo(WordBreak.AutoPhrase));
                Assert.That(ellipsized.LineBreakStrictness, Is.EqualTo(LineBreakStrictness.Strict));
                Assert.That(ellipsized.TextWrapMode, Is.EqualTo(TextWrapMode.Pretty));
                Assert.That(ellipsized.HangingPunctuation,
                    Is.EqualTo(HangingPunctuation.First | HangingPunctuation.Last));
            }

            using (var unellipsized = settings.ToParagraphStyle(ellipsize: false))
            {
                Assert.That(unellipsized.MaxLines, Is.EqualTo(3UL));
                Assert.That(unellipsized.IsEllipsized, Is.False);
            }

            settings.singleLine = true;
            using (var singleLine = settings.ToParagraphStyle(ellipsize: true))
            {
                Assert.That(singleLine.MaxLines, Is.EqualTo(1UL));
                Assert.That(singleLine.IsEllipsized, Is.True);
            }

            settings.singleLine = false;
            settings.maxLines = 0;
            using (var unlimited = settings.ToParagraphStyle(ellipsize: true))
            {
                Assert.That(unlimited.IsUnlimitedLines, Is.True);
                Assert.That(unlimited.IsEllipsized, Is.False);
            }
        }

        [Test]
        public void ParagraphPayloadExtension_ToParagraphStyle_ResolvesBlockPayloadDefaultAndBasePrecedence()
        {
            using var baseStyle = new ParagraphStyle
            {
                TextBoxTrim = TextBoxTrim.TrimStart,
                LeadingDistribution = LeadingDistribution.Even,
                EllipsisPosition = EllipsisPosition.Start,
                EllipsisMiddleRatio = 0.2f,
                WordBreak = WordBreak.KeepAll,
                LineBreakStrictness = LineBreakStrictness.Loose,
                TextWrapMode = TextWrapMode.Balance,
                HangingPunctuation = HangingPunctuation.First,
            };
            baseStyle.SetTextBoxEdge(TextOverEdge.Cap, TextUnderEdge.Alphabetic);

            // Inheriting directly from baseStyle when ParagraphStyleState has all nulls:
            using (var inheritedTwoArg = new ParagraphStyleState().ToParagraphStyle(baseStyle))
            {
                Assert.That(inheritedTwoArg.TextBoxTrim, Is.EqualTo(TextBoxTrim.TrimStart));
                Assert.That(inheritedTwoArg.TextOverEdge, Is.EqualTo(TextOverEdge.Cap));
                Assert.That(inheritedTwoArg.TextUnderEdge, Is.EqualTo(TextUnderEdge.Alphabetic));
                Assert.That(inheritedTwoArg.LeadingDistribution, Is.EqualTo(LeadingDistribution.Even));
                Assert.That(inheritedTwoArg.EllipsisPosition, Is.EqualTo(EllipsisPosition.Start));
                Assert.That(inheritedTwoArg.EllipsisMiddleRatio, Is.EqualTo(0.2f).Within(1e-6f));
                Assert.That(inheritedTwoArg.WordBreak, Is.EqualTo(WordBreak.KeepAll));
                Assert.That(inheritedTwoArg.LineBreakStrictness, Is.EqualTo(LineBreakStrictness.Loose));
                Assert.That(inheritedTwoArg.TextWrapMode, Is.EqualTo(TextWrapMode.Balance));
                Assert.That(inheritedTwoArg.HangingPunctuation, Is.EqualTo(HangingPunctuation.First));
            }

            // Overriding in two-arg overload:
            var directOverride = new ParagraphStyleState
            {
                TextBoxTrim = TextBoxTrim.TrimBoth,
                TextUnderEdge = TextUnderEdge.Ideographic,
                LeadingDistribution = LeadingDistribution.Proportional,
                EllipsisPosition = EllipsisPosition.Middle,
                EllipsisMiddleRatio = 0.7f,
                WordBreak = WordBreak.AutoPhrase,
                LineBreakStrictness = LineBreakStrictness.Strict,
                TextWrapMode = TextWrapMode.Pretty,
                HangingPunctuation = HangingPunctuation.Last | HangingPunctuation.AllowEnd,
            };
            using (var projectedTwoArg = directOverride.ToParagraphStyle(baseStyle))
            {
                Assert.That(projectedTwoArg.TextBoxTrim, Is.EqualTo(TextBoxTrim.TrimBoth));
                Assert.That(projectedTwoArg.TextOverEdge, Is.EqualTo(TextOverEdge.Cap));
                Assert.That(projectedTwoArg.TextUnderEdge, Is.EqualTo(TextUnderEdge.Ideographic));
                Assert.That(projectedTwoArg.LeadingDistribution, Is.EqualTo(LeadingDistribution.Proportional));
                Assert.That(projectedTwoArg.EllipsisPosition, Is.EqualTo(EllipsisPosition.Middle));
                Assert.That(projectedTwoArg.EllipsisMiddleRatio, Is.EqualTo(0.7f).Within(1e-6f));
                Assert.That(projectedTwoArg.WordBreak, Is.EqualTo(WordBreak.AutoPhrase));
                Assert.That(projectedTwoArg.LineBreakStrictness, Is.EqualTo(LineBreakStrictness.Strict));
                Assert.That(projectedTwoArg.TextWrapMode, Is.EqualTo(TextWrapMode.Pretty));
                Assert.That(projectedTwoArg.HangingPunctuation,
                    Is.EqualTo(HangingPunctuation.Last | HangingPunctuation.AllowEnd));
            }

            // Three-tier fallback: blockStyle -> payloadDefault -> baseStyle.
            var payloadDefault = new ParagraphStyleState
            {
                TextBoxTrim = TextBoxTrim.TrimEnd,
                TextOverEdge = TextOverEdge.Ex,
                EllipsisPosition = EllipsisPosition.Middle,
                EllipsisMiddleRatio = 0.45f,
                WordBreak = WordBreak.BreakAll,
                TextWrapMode = TextWrapMode.Pretty,
            };
            var blockStyle = new ParagraphStyleState
            {
                TextUnderEdge = TextUnderEdge.Ideographic,
                WordBreak = WordBreak.AutoPhrase,
                HangingPunctuation = HangingPunctuation.AllowEnd,
            };
            using (var projectedThreeArg = blockStyle.ToParagraphStyle(payloadDefault, baseStyle))
            {
                // From payloadDefault:
                Assert.That(projectedThreeArg.TextBoxTrim, Is.EqualTo(TextBoxTrim.TrimEnd));
                Assert.That(projectedThreeArg.TextOverEdge, Is.EqualTo(TextOverEdge.Ex));
                Assert.That(projectedThreeArg.EllipsisPosition, Is.EqualTo(EllipsisPosition.Middle));
                Assert.That(projectedThreeArg.EllipsisMiddleRatio, Is.EqualTo(0.45f).Within(1e-6f));
                Assert.That(projectedThreeArg.TextWrapMode, Is.EqualTo(TextWrapMode.Pretty));
                // From blockStyle (overrides payloadDefault and baseStyle):
                Assert.That(projectedThreeArg.TextUnderEdge, Is.EqualTo(TextUnderEdge.Ideographic));
                Assert.That(projectedThreeArg.WordBreak, Is.EqualTo(WordBreak.AutoPhrase));
                Assert.That(projectedThreeArg.HangingPunctuation, Is.EqualTo(HangingPunctuation.AllowEnd));
                // From baseStyle (both blockStyle and payloadDefault are null):
                Assert.That(projectedThreeArg.LeadingDistribution, Is.EqualTo(LeadingDistribution.Even));
                Assert.That(projectedThreeArg.LineBreakStrictness, Is.EqualTo(LineBreakStrictness.Loose));
            }
        }

        [Test]
        public void Paragraph_GraphemeQueriesAndPaintRevealed_WorkWithSurrogatesAndNativeCanvas()
        {
            using var paragraphStyle = new ParagraphStyle();
            using var textStyle = new TextStyle
            {
                FontSize = 28f,
                Color = new Color32(255, 255, 255, 255),
            };
            paragraphStyle.SetTextStyle(textStyle);

            using var builder = new ParagraphBuilder(paragraphStyle);
            // "A" [0,1), "😀" [1,3), "漢" [3,4), "字" [4,5)
            builder.AddText("A😀漢字");
            using var paragraph = builder.Build();
            paragraph.Layout(300f);

            var count = paragraph.GetGraphemeCount();
            Assert.That(count, Is.EqualTo(4));

            Assert.That(paragraph.TryGetGraphemeUtf16Range(-1, out _, out _), Is.False);
            Assert.That(paragraph.TryGetGraphemeUtf16Range(count, out _, out _), Is.False);

            Assert.That(paragraph.TryGetGraphemeUtf16Range(0, out var s0, out var e0), Is.True);
            Assert.That((s0, e0), Is.EqualTo((0, 1)));
            Assert.That(paragraph.TryGetGraphemeUtf16Range(1, out var s1, out var e1), Is.True);
            Assert.That((s1, e1), Is.EqualTo((1, 3)));
            Assert.That(paragraph.TryGetGraphemeUtf16Range(2, out var s2, out var e2), Is.True);
            Assert.That((s2, e2), Is.EqualTo((3, 4)));
            Assert.That(paragraph.TryGetGraphemeUtf16Range(3, out var s3, out var e3), Is.True);
            Assert.That((s3, e3), Is.EqualTo((4, 5)));

            Assert.That(paragraph.GetGraphemeIndexAtUtf16(-10), Is.EqualTo(0));
            Assert.That(paragraph.GetGraphemeIndexAtUtf16(0), Is.EqualTo(0));
            Assert.That(paragraph.GetGraphemeIndexAtUtf16(1), Is.EqualTo(1));
            Assert.That(paragraph.GetGraphemeIndexAtUtf16(2), Is.EqualTo(1));
            Assert.That(paragraph.GetGraphemeIndexAtUtf16(3), Is.EqualTo(2));
            Assert.That(paragraph.GetGraphemeIndexAtUtf16(4), Is.EqualTo(3));
            Assert.That(paragraph.GetGraphemeIndexAtUtf16(100), Is.EqualTo(count));

            using var canvas = new SkCanvas(256, 96);
            Assert.Throws<ArgumentNullException>(() => paragraph.PaintRevealed(null!, 0f, 0f, 2f));
            Assert.DoesNotThrow(() => paragraph.PaintRevealed(canvas, 0f, 0f, 0f));
            Assert.DoesNotThrow(() => paragraph.PaintRevealed(canvas, new Vector2(4f, 4f), 2.5f, 1.5f, 6f));
        }

        [Test]
        public void UnitySkiaRenderCommandList_DrawParagraphAndDrawParagraphRevealed_CaptureFieldsAccurately()
        {
            using var paragraphStyle = new ParagraphStyle();
            using var textStyle = new TextStyle { FontSize = 24f };
            paragraphStyle.SetTextStyle(textStyle);
            using var builder = new ParagraphBuilder(paragraphStyle);
            builder.AddText("Hello");
            using var paragraph = builder.Build();
            paragraph.Layout(200f);

            var commandList = new UnitySkiaRenderCommandList();

            commandList.DrawParagraphRevealed(null!, Vector2.zero, new Rect(0, 0, 100, 50), 1f, 3f);
            Assert.That(commandList.Count, Is.EqualTo(0));

            commandList.DrawParagraph(paragraph, new Vector2(10f, 20f));
            commandList.DrawParagraph(paragraph, new Vector2(12f, 24f), new Rect(1f, 2f, 100f, 40f), 1.5f);
            commandList.DrawParagraphRevealed(paragraph,
                new Vector2(5f, 8f),
                new Rect(0f, 0f, 200f, 80f),
                2f,
                revealedGraphemes: 3.25f,
                fadeGraphemes: 1.5f,
                fadeOffsetY: 4f);
            commandList.DrawParagraphRevealed(paragraph,
                Vector2.zero,
                Rect.zero,
                0f,
                revealedGraphemes: float.NaN,
                fadeGraphemes: -2f,
                fadeOffsetY: float.PositiveInfinity);

            Assert.That(commandList.Count, Is.EqualTo(4));

            Assert.That(commandList.Commands[0].RevealedGraphemes, Is.EqualTo(-1f));
            Assert.That(commandList.Commands[0].FadeGraphemes, Is.EqualTo(0f));
            Assert.That(commandList.Commands[0].FadeOffsetY, Is.EqualTo(0f));

            Assert.That(commandList.Commands[1].RevealedGraphemes, Is.EqualTo(-1f));
            Assert.That(commandList.Commands[1].ContentScale, Is.EqualTo(1.5f));

            Assert.That(commandList.Commands[2].RevealedGraphemes, Is.EqualTo(3.25f));
            Assert.That(commandList.Commands[2].FadeGraphemes, Is.EqualTo(1.5f));
            Assert.That(commandList.Commands[2].FadeOffsetY, Is.EqualTo(4f));
            Assert.That(commandList.Commands[2].ContentScale, Is.EqualTo(2f));

            Assert.That(commandList.Commands[3].ContentScale, Is.EqualTo(1f));
            Assert.That(commandList.Commands[3].RevealedGraphemes, Is.EqualTo(-1f));
            Assert.That(commandList.Commands[3].FadeGraphemes, Is.EqualTo(0f));
            Assert.That(commandList.Commands[3].FadeOffsetY, Is.EqualTo(0f));

            using var captured = commandList.Capture();
            Assert.That(captured.Commands, Has.Count.EqualTo(1));
            Assert.That(captured.Commands[0].Kind, Is.EqualTo(UnitySkiaRenderCommandList.CommandKind.Picture));
            Assert.That(captured.Commands[0].Resource, Is.Not.EqualTo(IntPtr.Zero));
            Assert.That(captured.OwnedResources, Has.Count.EqualTo(1));

            paragraph.Dispose();
            Assert.Throws<ObjectDisposedException>(() => commandList.Capture());
        }

        [Test]
        public void ParagraphBuilder_AddRubyWithRuns_And_ParagraphPayloadExtension_RichRubyProjection()
        {
            using var baseParaStyle = new ParagraphStyle();
            using var baseTextStyle = new TextStyle { FontSize = 28f };
            baseParaStyle.SetTextStyle(baseTextStyle);

            // Direct ParagraphBuilder validation and native multi-run ruby building:
            using (var builder = new ParagraphBuilder(baseParaStyle))
            {
                builder.AddText("前漢字");
                Assert.Throws<ArgumentNullException>(() => builder.AddRubyWithRunsUtf16(1, 3, null!));
                Assert.Throws<ArgumentException>(() =>
                    builder.AddRubyWithRunsUtf16(1, 3, Array.Empty<RubyTextRun>()));
                Assert.Throws<ArgumentException>(() =>
                    builder.AddRubyWithRunsUtf16(1, 3, new[] { new RubyTextRun("") }));
                Assert.Throws<ArgumentOutOfRangeException>(() =>
                    builder.AddRubyWithRunsUtf16(2, 5, new[] { new RubyTextRun("かん") }));

                var runs = new[]
                {
                    new RubyTextRun("かん", new Color32(255, 64, 96, 255), FontWeight.Bold, null),
                    new RubyTextRun("じ", new Color32(64, 200, 255, 255), null, FontSlant.Italic),
                };
                builder.AddRubyWithRunsUtf16(1, 3, runs, new RubyStyle
                {
                    FontSizeMultiplier = 0.5f,
                    Gap = 2f,
                    Position = RubyPosition.Above,
                    Alignment = RubyAlignment.Center,
                });

                using var built = builder.Build();
                built.Layout(300f);
                Assert.That(built.Height, Is.GreaterThan(0f));

                using var canvas = new SkCanvas(256, 128);
                Assert.DoesNotThrow(() => built.Paint(canvas, new Vector2(4f, 4f)));
            }

            // End-to-end XML rich-text -> ParagraphPayload -> ToParagraph & ToParagraphs with styled & plain ruby:
            var parser = new XmlRichTextParser();
            var payload = parser.Parse(
                "<p>導入<ruby>漢字<rt>かんじ</rt></ruby></p>" +
                "<p>第二<ruby>聖剣<rt><font color=\"#ff3366\"><b>せい</b></font><i>けん</i></rt>" +
                "<rt style=\"color: #ffcc00\">エクスカリバー</rt></ruby></p>",
                new RichTextParseContext());

            Assert.That(payload.Blocks, Has.Count.EqualTo(2));
            Assert.That(payload.RubyAnnotations, Has.Count.EqualTo(3));

            using (var singleParagraph = payload.ToParagraph(baseParaStyle, baseTextStyle))
            {
                singleParagraph.Layout(400f);
                Assert.That(singleParagraph.Height, Is.GreaterThan(0f));
                using var canvas = new SkCanvas(400, 200);
                Assert.DoesNotThrow(() => singleParagraph.Paint(canvas, Vector2.zero));
            }

            var blockParagraphs = payload.ToParagraphs(baseParaStyle, baseTextStyle);
            try
            {
                Assert.That(blockParagraphs, Has.Count.EqualTo(2));
                using var canvas = new SkCanvas(400, 200);
                for (var index = 0; index < blockParagraphs.Count; ++index)
                {
                    blockParagraphs[index].Layout(400f);
                    Assert.That(blockParagraphs[index].Height, Is.GreaterThan(0f));
                    Assert.DoesNotThrow(() => blockParagraphs[index].Paint(canvas, new Vector2(0f, index * 80f)));
                }
            }
            finally
            {
                foreach (var paragraph in blockParagraphs)
                {
                    paragraph.Dispose();
                }
            }
        }
    }
}
