using System.Collections.Generic;
using System.IO;
using Milestro.Extensions;
using Milestro.Model;
using Milestro.Skia;
using Milestro.Skia.TextLayout;
using Milestro.Unicode;
using NUnit.Framework;
using UnityEngine;
using Path = System.IO.Path;

namespace Milestro.Tests
{
    public sealed class ParagraphGeometryQueryTests
    {
        [OneTimeSetUp]
        public void InitializeTextResources()
        {
            if (!Icu.IsLoaded())
            {
                var data = Resources.Load<TextAsset>("Milestro/icudtl.dat");
                Assert.That(data, Is.Not.Null, "The text fixture requires ICU data.");
                Icu.LoadIcuFronMemory(data.bytes);
            }

            for (var directory = new DirectoryInfo(Application.dataPath); directory != null;
                 directory = directory.Parent)
            {
                var font = Path.Combine(directory.FullName, "tests", "data", "font", "LXGWWenKai-Regular.ttf");
                if (!File.Exists(font)) continue;
                FontRegistry.RegisterFontFromPath(font);
                return;
            }

            Assert.Fail("The text fixture requires tests/data/font/LXGWWenKai-Regular.ttf.");
        }

        [Test]
        public void LineMetricsCoverTheWholeTextWithContiguousUtf16Ranges()
        {
            const string text = "first line words\nsecond line that wraps further";
            using var paragraph = BuildParagraph(text);
            paragraph.Layout(220f);

            var lines = paragraph.GetLineMetrics();
            Assert.That(lines.Count, Is.GreaterThanOrEqualTo(3));
            var expectedStart = 0;
            for (var index = 0; index < lines.Count; ++index)
            {
                var line = lines[index];
                Assert.That(line.LineNumber, Is.EqualTo(index));
                Assert.That(line.StartUtf16, Is.EqualTo(expectedStart));
                Assert.That(line.EndUtf16, Is.LessThanOrEqualTo(line.EndIncludingNewlineUtf16));
                Assert.That(line.Bounds.height, Is.GreaterThan(0f));
                Assert.That(line.Ascent, Is.GreaterThan(0f));
                expectedStart = line.EndIncludingNewlineUtf16;
            }

            Assert.That(expectedStart, Is.EqualTo(text.Length));
            Assert.That(paragraph.GetLineNumberAtUtf16(1), Is.EqualTo(0));
            Assert.That(paragraph.GetLineNumberAtUtf16(text.Length - 2), Is.EqualTo(lines.Count - 1));
        }

        [Test]
        public void GraphemeClustersKeepSurrogatePairsAndCombiningMarksTogether()
        {
            const string text = "😀e\u0301x";
            using var paragraph = BuildParagraph(text);
            paragraph.Layout(400f);

            var clusters = paragraph.GetGraphemeClusters(0, text.Length);
            Assert.That(clusters.Count, Is.EqualTo(3));
            Assert.That((clusters[0].StartUtf16, clusters[0].EndUtf16), Is.EqualTo((0, 2)));
            Assert.That((clusters[1].StartUtf16, clusters[1].EndUtf16), Is.EqualTo((2, 4)));
            Assert.That((clusters[2].StartUtf16, clusters[2].EndUtf16), Is.EqualTo((4, 5)));
            Assert.That(clusters[1].Bounds.width, Is.GreaterThan(0f));
            Assert.That(paragraph.TryGetGraphemeClusterAt(3, out var inside), Is.True);
            Assert.That(inside.StartUtf16, Is.EqualTo(2));
            Assert.That(paragraph.TryGetGraphemeClusterAt(100, out _), Is.False);
        }

        [Test]
        public void HitTestReportsExactClusterThenNearestFallback()
        {
            using var paragraph = BuildParagraph("hello world");
            paragraph.Layout(600f);
            Assert.That(paragraph.TryGetGraphemeClusterAt(6, out var cluster), Is.True);

            Assert.That(paragraph.TryHitTestPoint(cluster.Bounds.center, out var exact), Is.True);
            Assert.That(exact.IsExactHit, Is.True);
            Assert.That(exact.Cluster.StartUtf16, Is.EqualTo(6));

            var far = new Vector2(cluster.Bounds.center.x, paragraph.Height + 500f);
            Assert.That(paragraph.TryHitTestPoint(far, out var nearest), Is.True);
            Assert.That(nearest.IsExactHit, Is.False);
            Assert.That(paragraph.TryHitTestPoint(new Vector2(float.NaN, 0f), out _), Is.False);
        }

        [Test]
        public void WordBoundaryUsesUnicodeWordRanges()
        {
            using var paragraph = BuildParagraph("hello world");
            paragraph.Layout(600f);
            Assert.That(paragraph.TryGetWordBoundary(7, out var start, out var end), Is.True);
            Assert.That((start, end), Is.EqualTo((6, 11)));
            Assert.That(paragraph.TryGetWordBoundary(-1, out _, out _), Is.False);
        }

        [Test]
        public void MixedDirectionRangeProducesDirectionalBoxes()
        {
            const string text = "abc \u05E9\u05DC\u05D5\u05DD def";
            using var paragraph = BuildParagraph(text);
            paragraph.Layout(600f);

            var boxes = paragraph.GetTextBoxesForRange(0, text.Length);
            Assert.That(boxes.Count, Is.GreaterThanOrEqualTo(2));
            var sawRtl = false;
            var sawLtr = false;
            foreach (var box in boxes)
            {
                sawRtl |= box.Direction == TextDirection.Rtl;
                sawLtr |= box.Direction == TextDirection.Ltr;
            }

            Assert.That(sawRtl && sawLtr, Is.True);
            Assert.That(paragraph.GetTextBoxesForRange(3, 3), Is.Empty);
            Assert.That(paragraph.GetTextBoxesForRange(0, 4, RectHeightStyle.Max, RectWidthStyle.Max), Is.Not.Empty);
        }

        [Test]
        public void SplitGlyphEmitsGlyphsForHorizontalText()
        {
            using var paragraph = BuildParagraph("abc");
            paragraph.Layout(400f);
            var count = 0;
            paragraph.SplitGlyph(System.IntPtr.Zero,
                Vector2.zero,
                (_, _, _, _, _, _, _, _, _) =>
                {
                    ++count;
                    return 0;
                });
            Assert.That(count, Is.EqualTo(3));
        }

        private static Paragraph BuildParagraph(string text)
        {
            using var paragraphStyle = new ParagraphStyle();
            using var textStyle = new TextStyle { FontSize = 36f };
            textStyle.SetFontFamilies(new List<string> { "LXGW WenKai" });
            using var builder = new ParagraphBuilder(paragraphStyle);
            builder.PushStyle(textStyle);
            builder.AddText(text);
            return builder.Build();
        }
    }
}
