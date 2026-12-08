using System.Reflection;
using Milestro.Components.Internal;
using Milestro.Model;
using Milestro.RichTextParser;
using Milestro.Skia;
using NUnit.Framework;
using UnityEngine;

namespace Milestro.Tests
{
    public class TextBlockTextIndentTests
    {
        [Test]
        public void HorizontalBlockMarginsReduceLayoutWidthAndOffsetPainting()
        {
            var settings = new TextBlockRenderTargetSettings(
                "<p style=\"margin-left: 24px; margin-right: 16px\">test</p>",
                Margin.FixedZero(),
                new ParagraphStyleSettings(),
                new TextStyleSettings { size = 20f },
                XmlRichTextParser.Id,
                TextBlockWrapMode.Wrap,
                TextOverflow.Clip);
            var size = new Vector2Int(200, 100);
            using var target = new TextBlockRenderTarget();
            Assert.That(target.Rebuild(TextBlockRenderViewport.Invisible(size, default),
                ColorSpace.Gamma, settings, true, null), Is.True);
            var viewport = TextBlockRenderViewport.Fixed(size, default, Vector2.zero, Vector2.zero);
            var arguments = new object[] { settings, viewport, size, size, null, Vector2.zero, default(Rect) };
            var commands = (UnitySkiaRenderCommandList)typeof(TextBlockRenderTarget)
                .GetMethod("BuildRenderCommands", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(target, arguments);
            var widths = (System.Collections.Generic.List<float>)typeof(TextBlockRenderTarget)
                .GetField("blockLayoutWidths", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(target);

            Assert.That(commands.Count, Is.EqualTo(1));
            Assert.That(commands.Commands[0].X, Is.EqualTo(24f));
            Assert.That(widths, Is.EqualTo(new[] { 160f }));
        }

        [TestCase(TextOverflow.Clip, TextDirection.Ltr, false)]
        [TestCase(TextOverflow.Ellipsis, TextDirection.Ltr, false)]
        [TestCase(TextOverflow.Clip, TextDirection.Rtl, false)]
        [TestCase(TextOverflow.Ellipsis, TextDirection.Rtl, false)]
        [TestCase(TextOverflow.Clip, TextDirection.Ltr, true)]
        [TestCase(TextOverflow.Clip, TextDirection.Rtl, true)]
        public void NegativeIndentCanPaintIntoHorizontalMargins(TextOverflow overflow,
            TextDirection direction,
            bool flowSlice)
        {
            var margin = new Margin();
            margin.Left = new MarginValue { Value = 20f };
            margin.Right = new MarginValue { Value = 20f };
            margin.Top = new MarginValue { Value = 20f };
            margin.Bottom = new MarginValue { Value = 20f };
            var settings = new TextBlockRenderTargetSettings(
                "normal<p style=\"text-indent: -20px\">test</p>normal",
                margin,
                new ParagraphStyleSettings { textDirection = direction },
                new TextStyleSettings { size = 20f },
                XmlRichTextParser.Id,
                TextBlockWrapMode.Wrap,
                overflow);
            var size = new Vector2Int(200, 200);
            using var target = new TextBlockRenderTarget();
            Assert.That(target.Rebuild(TextBlockRenderViewport.Invisible(size, default),
                ColorSpace.Gamma, settings, true, null), Is.True);
            var viewport = flowSlice
                ? TextBlockRenderViewport.FlowSlice(size, size, size, default, 0f)
                : TextBlockRenderViewport.Fixed(size, default, Vector2.zero, Vector2.zero);
            var arguments = new object[] { settings, viewport, size, size, null, Vector2.zero, default(Rect) };
            var commands = (UnitySkiaRenderCommandList)typeof(TextBlockRenderTarget)
                .GetMethod("BuildRenderCommands", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(target, arguments);

            Assert.That(commands.Count, Is.EqualTo(3));
            var command = commands.Commands[1];
            Assert.That(command.X, Is.EqualTo(20f));
            Assert.That(command.ClipX, Is.EqualTo(0f), "The negative first line must reach the left margin.");
            Assert.That(command.ClipX + command.ClipWidth, Is.EqualTo(200f),
                "RTL indentation must reach the right margin.");
            Assert.That(command.ClipY, Is.EqualTo(flowSlice ? 0f : 20f));
            Assert.That(target.ViewportSize.x, Is.EqualTo(160f));
        }
    }
}
