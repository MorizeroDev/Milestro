using Milestro.Components.Internal;
using Milestro.Extensions;
using Milestro.Model;
using Milestro.RichTextParser;
using NUnit.Framework;

namespace Milestro.Tests
{
    public sealed class TextBlockIntrinsicMeasurementTests
    {
        [TestCase(TextBlockWrapMode.Wrap)]
        [TestCase(TextBlockWrapMode.NoWrap)]
        public void NaturalHeightMatchesUnwrappedParagraphAtIntrinsicWidthBoundary(TextBlockWrapMode wrapMode)
        {
            const string content = "互联网小章鱼1";
            var settings = new TextBlockRenderTargetSettings(content, new Margin(),
                new ParagraphStyleSettings(), new TextStyleSettings { size = 36f },
                XmlRichTextParser.Id, wrapMode, TextOverflow.Clip);
            using var measurement = new TextBlockIntrinsicMeasurement(settings);
            var parser = new Milestro.RichTextParser.RichTextParser();
            parser.ParseText(content);
            using var paragraphStyle = new ParagraphStyleSettings().ToParagraphStyle(false);
            using var textStyle = new TextStyleSettings { size = 36f }.ToTextStyle();
            var paragraphs = parser.ConvertToSegments().ToParagraphs(paragraphStyle, textStyle);
            try
            {
                Assert.That(paragraphs.Count, Is.EqualTo(1));
                var paragraph = paragraphs[0];
                paragraph.Layout(4096f);
                var expectedHeight = paragraph.Height;
                var natural = measurement.Measure(36f, float.PositiveInfinity);
                var atNaturalWidth = measurement.Measure(36f, natural.MaxContentWidth);

                Assert.That(natural.NaturalHeight, Is.EqualTo(expectedHeight).Within(0.01f));
                Assert.That(natural.ContentHeight, Is.EqualTo(expectedHeight).Within(0.01f));
                Assert.That(atNaturalWidth.ContentHeight, Is.EqualTo(expectedHeight).Within(0.01f));
                if (wrapMode == TextBlockWrapMode.NoWrap)
                    Assert.That(measurement.Measure(36f, 80f).ContentHeight,
                        Is.EqualTo(expectedHeight).Within(0.01f));
            }
            finally
            {
                foreach (var paragraph in paragraphs) paragraph.Dispose();
            }
        }

        [Test]
        public void RichTextCjkMarginsAndWrapProduceIntrinsicMetrics()
        {
            const string content = "<p style=\"margin-bottom: 8px\">An unbreakableword with spaces</p>" +
                                   "<p style=\"margin-top: 1em; margin-bottom: 10%\">第二段文字和 emoji 😀</p>";
            using var measurement = CreateMeasurement(content, TextOverflow.Clip, 12f);
            measurement.SetAvailableSize(new UnityEngine.Vector2(160f, 120f));

            var natural = measurement.Measure(20f, float.PositiveInfinity);
            var wrapped = measurement.Measure(20f, 44f);

            Assert.That(natural.MaxContentWidth, Is.GreaterThan(natural.MinContentWidth),
                $"Min width {natural.MinContentWidth}; max width {natural.MaxContentWidth}; " +
                $"natural height {natural.NaturalHeight}; wrapped height {wrapped.ContentHeight}");
            Assert.That(natural.NaturalHeight, Is.GreaterThan(0f));
            Assert.That(wrapped.ContentHeight,
                Is.GreaterThan(natural.NaturalHeight),
                $"Natural height {natural.NaturalHeight}; wrapped height {wrapped.ContentHeight}; " +
                $"max width {natural.MaxContentWidth}; content width {wrapped.ContentWidth}");
            Assert.That(wrapped.MinContentWidth, Is.EqualTo(natural.MinContentWidth));
            Assert.That(wrapped.MaxContentWidth, Is.EqualTo(natural.MaxContentWidth));
        }

        [Test]
        public void EllipsisDoesNotChangeIntrinsicMeasurement()
        {
            const string content = "A long line with CJK 漢字 and emoji 😀 that wraps naturally";
            using var clip = CreateMeasurement(content, TextOverflow.Clip, 0f);
            using var ellipsis = CreateMeasurement(content, TextOverflow.Ellipsis, 0f);
            var clipMetrics = clip.Measure(20f, 48f);
            var ellipsisMetrics = ellipsis.Measure(20f, 48f);

            Assert.That(ellipsisMetrics.MinContentWidth, Is.EqualTo(clipMetrics.MinContentWidth));
            Assert.That(ellipsisMetrics.MaxContentWidth, Is.EqualTo(clipMetrics.MaxContentWidth));
            Assert.That(ellipsisMetrics.NaturalHeight, Is.EqualTo(clipMetrics.NaturalHeight));
            Assert.That(ellipsisMetrics.ContentHeight, Is.EqualTo(clipMetrics.ContentHeight));
        }

        [Test]
        public void PercentageBlockMarginsResolveAgainstExternalAvailableHeight()
        {
            using var measurement = CreateMeasurement(
                "<p style=\"margin-bottom: 10%\">First block</p><p>Second block</p>",
                TextOverflow.Clip,
                0f);

            measurement.SetAvailableSize(new UnityEngine.Vector2(160f, 100f));
            var first = measurement.Measure(20f, float.PositiveInfinity).NaturalHeight;
            measurement.SetAvailableSize(new UnityEngine.Vector2(160f, 200f));
            var second = measurement.Measure(20f, float.PositiveInfinity).NaturalHeight;

            Assert.That(second - first, Is.EqualTo(10f).Within(0.1f));
        }

        [TestCase(TextBlockWrapMode.Wrap)]
        [TestCase(TextBlockWrapMode.NoWrap)]
        public void HorizontalBlockMarginsContributeToIntrinsicWidths(TextBlockWrapMode wrapMode)
        {
            const string text = "Short text";
            var baselineSettings = new TextBlockRenderTargetSettings(text, new Margin(),
                new ParagraphStyleSettings(), new TextStyleSettings { size = 20f },
                XmlRichTextParser.Id, wrapMode, TextOverflow.Clip);
            var marginedSettings = new TextBlockRenderTargetSettings(
                "<p style=\"margin-left: 20px; margin-right: 30px\">Short text</p>",
                new Margin(), new ParagraphStyleSettings(), new TextStyleSettings { size = 20f },
                XmlRichTextParser.Id, wrapMode, TextOverflow.Clip);
            using var baseline = new TextBlockIntrinsicMeasurement(baselineSettings);
            using var margined = new TextBlockIntrinsicMeasurement(marginedSettings);
            baseline.SetAvailableSize(new UnityEngine.Vector2(200f, 100f));
            margined.SetAvailableSize(new UnityEngine.Vector2(200f, 100f));

            var expected = baseline.Measure(20f, 200f);
            var actual = margined.Measure(20f, 200f);

            Assert.That(actual.MinContentWidth - expected.MinContentWidth,
                Is.EqualTo(50f).Within(0.01f));
            Assert.That(actual.MaxContentWidth - expected.MaxContentWidth,
                Is.EqualTo(50f).Within(0.01f));
            Assert.That(actual.ContentWidth - expected.ContentWidth,
                Is.EqualTo(50f).Within(0.01f));
        }

        [TestCase("vw", TextBlockWrapMode.Wrap)]
        [TestCase("vh", TextBlockWrapMode.Wrap)]
        [TestCase("vw", TextBlockWrapMode.NoWrap)]
        [TestCase("vh", TextBlockWrapMode.NoWrap)]
        public void HorizontalViewportBlockMarginsRemainIgnoredInMeasurementAndRendering(string unit,
            TextBlockWrapMode wrapMode)
        {
            const string baseline = "<p style=\"margin-top: 7px; margin-bottom: 12px\">First block</p>" +
                                    "<p style=\"margin-top: 1em; margin-bottom: 10%\">Second block</p>";
            var content = $"<p style=\"margin-top: 7px; margin-top: 20{unit}; margin-bottom: 12px; margin-bottom: 30{unit}\">First block</p>" +
                          $"<p style=\"margin-top: 1em; margin-top: 40{unit}; margin-bottom: 10%; margin-bottom: 50{unit}\">Second block</p>";
            var style = new ParagraphStyleSettings { paragraphSpacing = 9f };
            var textStyle = new TextStyleSettings { size = 20f };
            var baselineSettings = new TextBlockRenderTargetSettings(baseline, new Margin(), style,
                textStyle, XmlRichTextParser.Id, wrapMode, TextOverflow.Clip);
            var settings = new TextBlockRenderTargetSettings(content, new Margin(), style,
                textStyle, XmlRichTextParser.Id, wrapMode, TextOverflow.Clip);
            using var expected = new TextBlockIntrinsicMeasurement(baselineSettings);
            using var actual = new TextBlockIntrinsicMeasurement(settings);
            using var baselineTarget = new TextBlockRenderTarget();
            using var target = new TextBlockRenderTarget();
            foreach (var height in new[] { 100, 200 })
            {
                var available = new UnityEngine.Vector2(160f, height);
                expected.SetAvailableSize(available);
                actual.SetAvailableSize(available);
                var expectedMetrics = expected.Measure(20f, 160f);
                var actualMetrics = actual.Measure(20f, 160f);
                Assert.That(actualMetrics.ContentHeight, Is.EqualTo(expectedMetrics.ContentHeight));
                Assert.That(actualMetrics.NaturalHeight, Is.EqualTo(expectedMetrics.NaturalHeight));
                Assert.That(actualMetrics.ContentWidth, Is.EqualTo(expectedMetrics.ContentWidth));
                var viewport = TextBlockRenderViewport.Invisible(new UnityEngine.Vector2Int(160, height), default);
                Assert.That(baselineTarget.Rebuild(viewport, UnityEngine.ColorSpace.Gamma,
                    baselineSettings, true, null), Is.True);
                Assert.That(target.Rebuild(viewport, UnityEngine.ColorSpace.Gamma,
                    settings, true, null), Is.True);
                Assert.That(target.ContentSize, Is.EqualTo(baselineTarget.ContentSize));
            }
        }

        [Test]
        public void MaxLinesWithEllipsisMatchesClampedRenderedContentHeight()
        {
            const string content =
                "<p style=\"width: 180px; --milestro-ellipsis-position: end\">end: Assets/Plugins/Milestro/RichTextParser/Css/TextEffectCssParser.cs</p>" +
                "<p style=\"width: 180px; --milestro-ellipsis-position: start\">start: Assets/Plugins/Milestro/RichTextParser/Css/TextEffectCssParser.cs</p>" +
                "<p style=\"width: 180px; --milestro-ellipsis-position: middle\">middle: Assets/Plugins/Milestro/RichTextParser/Css/TextEffectCssParser.cs</p>";
            var clampedStyle = new ParagraphStyleSettings { maxLines = 1, paragraphSpacing = 6f };
            var unclampedStyle = new ParagraphStyleSettings { maxLines = 0, paragraphSpacing = 6f };
            var textStyle = new TextStyleSettings { size = 20f };
            var clampedSettings = new TextBlockRenderTargetSettings(content, new Margin(), clampedStyle,
                textStyle, XmlRichTextParser.Id, TextBlockWrapMode.Wrap, TextOverflow.Ellipsis);
            var unclampedSettings = new TextBlockRenderTargetSettings(content, new Margin(), unclampedStyle,
                textStyle, XmlRichTextParser.Id, TextBlockWrapMode.Wrap, TextOverflow.Clip);

            using var clampedMeasurement = new TextBlockIntrinsicMeasurement(clampedSettings);
            using var unclampedMeasurement = new TextBlockIntrinsicMeasurement(unclampedSettings);
            using var clampedTarget = new TextBlockRenderTarget();

            var available = new UnityEngine.Vector2(220f, 300f);
            clampedMeasurement.SetAvailableSize(available);
            unclampedMeasurement.SetAvailableSize(available);
            var clampedMetrics = clampedMeasurement.Measure(20f, 220f);
            var unclampedMetrics = unclampedMeasurement.Measure(20f, 220f);

            var viewport = TextBlockRenderViewport.Invisible(new UnityEngine.Vector2Int(220, 300), default);
            Assert.That(clampedTarget.Rebuild(viewport, UnityEngine.ColorSpace.Gamma,
                clampedSettings, true, null), Is.True);

            Assert.That(clampedMetrics.ContentHeight, Is.EqualTo(clampedTarget.ContentSize.y).Within(0.5f));
            Assert.That(clampedMetrics.ContentHeight, Is.LessThan(unclampedMetrics.ContentHeight * 0.75f));
            Assert.That(clampedMetrics.MinContentWidth, Is.LessThan(clampedMetrics.MaxContentWidth));
        }

        private static TextBlockIntrinsicMeasurement CreateMeasurement(string content,
            TextOverflow overflow,
            float paragraphSpacing)
        {
            var paragraphStyle = new ParagraphStyleSettings { paragraphSpacing = paragraphSpacing };
            var textStyle = new TextStyleSettings { size = 20f };
            var settings = new TextBlockRenderTargetSettings(content,
                new Margin(),
                paragraphStyle,
                textStyle,
                XmlRichTextParser.Id,
                TextBlockWrapMode.Wrap,
                overflow);
            return new TextBlockIntrinsicMeasurement(settings);
        }
    }
}
