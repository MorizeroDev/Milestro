#nullable enable
using System;
using System.Linq;
using Milestro.Extensions;
using Milestro.Model;
using Milestro.RichText.Markdown;
using Milestro.RichTextParser;
using Milestro.Skia;
using Milestro.Skia.TextLayout;
using NUnit.Framework;
using UnityEngine;

namespace Milestro.Tests
{
    public sealed class Phase2MarkdownTests
    {
        private MarkdownStyleOptions previousDefaultOptions = null!;

        [SetUp]
        public void SetUp()
        {
            previousDefaultOptions = MarkdownRichTextParser.DefaultOptions;
            MarkdownRichTextParser.DefaultOptions = new MarkdownStyleOptions();
        }

        [TearDown]
        public void TearDown()
        {
            MarkdownRichTextParser.DefaultOptions = previousDefaultOptions;
        }

        [Test]
        public void CodeInlineAppliesMonospaceFontFamilyBackgroundAndScale()
        {
            var payload = Parse("Call `RenderFrame()` now");

            Assert.That(payload.GetPlainText(payload.Blocks[0]), Is.EqualTo("Call RenderFrame() now"));

            var codeStyle = Segment(payload, "RenderFrame()").TextStyle;
            Assert.That(codeStyle.FontFamilyTokens, Is.EqualTo(new[] { FontFamilyToken.Bare("monospace") }));
            Assert.That(codeStyle.FontFamilyTokens![0].Kind, Is.EqualTo(FontFamilyTokenKind.Bare));
            Assert.That(codeStyle.FontFamilies, Is.EqualTo(new[] { "monospace" }));
            Assert.That(codeStyle.BackgroundColor,
                Is.EqualTo((Color?)new Color32(128, 128, 128, 42)));
            Assert.That(codeStyle.FontSizeScale, Is.EqualTo(0.92f).Within(0.0001f));
        }

        [Test]
        public void CodeInlineComposesWithHeadingAndEmphasisStyles()
        {
            var options = new MarkdownStyleOptions
            {
                HeadingTextTransform = TextTransform.Uppercase,
            };
            var parser = new MarkdownRichTextParser(options);
            var payload = parser.Parse("# title `camelCase`\n\n**`boldCode`**", new RichTextParseContext());

            Assert.That(PlainTexts(payload), Is.EqualTo(new[] { "TITLE camelCase", "boldCode" }));

            var headingCode = Segment(payload, "camelCase").TextStyle;
            Assert.That(headingCode.FontWeight, Is.EqualTo(700));
            Assert.That(headingCode.FontSizeScale, Is.EqualTo(1.6f * 0.92f).Within(0.0001f));
            Assert.That(headingCode.FontFamilyTokens, Is.EqualTo(new[] { FontFamilyToken.Bare("monospace") }));

            var boldCode = Segment(payload, "boldCode").TextStyle;
            Assert.That(boldCode.FontWeight, Is.EqualTo(700));
            Assert.That(boldCode.FontFamilyTokens, Is.EqualTo(new[] { FontFamilyToken.Bare("monospace") }));
        }

        [Test]
        public void FencedAndIndentedCodeBlocksApplyMonospaceBackgroundAndPreserveIndentation()
        {
            const string markdown =
                "```csharp\n  if (ready)\n  {\n      Run();\n  }\n```\n\n    first\n      indented";
            var payload = Parse(markdown);

            Assert.That(PlainTexts(payload), Is.EqualTo(new[]
            {
                "  if (ready)\n  {\n      Run();\n  }",
                "first\n  indented",
            }));

            foreach (var block in payload.Blocks)
            {
                var style = block.Segments.Single().TextStyle;
                Assert.That(style.FontFamilyTokens, Is.EqualTo(new[] { FontFamilyToken.Bare("monospace") }));
                Assert.That(style.FontFamilies, Is.EqualTo(new[] { "monospace" }));
                Assert.That(style.BackgroundColor,
                    Is.EqualTo((Color?)new Color32(128, 128, 128, 32)));
                Assert.That(style.FontSizeScale, Is.EqualTo(0.92f).Within(0.0001f));
            }
        }

        [Test]
        public void TaskListsRenderCheckedAndUncheckedPrefixesWithoutDuplicateBullets()
        {
            const string markdown =
                "- [x] Done lower\n" +
                "- [X] Done upper\n" +
                "- [ ] Pending item\n" +
                "  - [x] Nested done\n" +
                "- Regular bullet\n" +
                "- Bullet with [x] mid-line";

            var payload = Parse(markdown);

            Assert.That(PlainTexts(payload), Is.EqualTo(new[]
            {
                "☑ Done lower",
                "☑ Done upper",
                "☐ Pending item",
                "  ☑ Nested done",
                "• Regular bullet",
                "• Bullet with [x] mid-line",
            }));

            Assert.That(Segment(payload, "Done lower").TextStyle.Strikethrough, Is.False);
        }

        [Test]
        public void TaskListsSupportStrikethroughCheckboxColorsAndLinkOffsets()
        {
            var checkedTint = new Color32(46, 160, 67, 255);
            var uncheckedTint = new Color32(140, 149, 159, 255);
            var options = new MarkdownStyleOptions
            {
                CheckedTaskColor = checkedTint,
                UncheckedTaskColor = uncheckedTint,
                StrikethroughCompletedTasks = true,
            };
            var parser = new MarkdownRichTextParser(options);
            var payload = parser.Parse(
                "- [x] Ship [docs](https://example.com/docs)\n- [ ] Review **PR**",
                new RichTextParseContext());

            Assert.That(PlainTexts(payload), Is.EqualTo(new[]
            {
                "☑ Ship docs",
                "☐ Review PR",
            }));

            var checkedBlock = payload.Blocks[0];
            Assert.That(checkedBlock.Segments[0].Content, Is.EqualTo("☑ "));
            Assert.That((Color32)checkedBlock.Segments[0].TextStyle.Color!.Value, Is.EqualTo(checkedTint));
            Assert.That(checkedBlock.Segments[0].TextStyle.Strikethrough, Is.False);
            Assert.That(Segment(payload, "Ship ").TextStyle.Strikethrough, Is.True);
            Assert.That(Segment(payload, "docs").TextStyle.Strikethrough, Is.True);

            Assert.That(payload.Links.Count, Is.EqualTo(1));
            Assert.That(payload.Links[0].Href, Is.EqualTo("https://example.com/docs"));
            Assert.That(payload.Links[0].StartUtf16, Is.EqualTo("☑ Ship ".Length));
            Assert.That(payload.Links[0].EndUtf16, Is.EqualTo("☑ Ship docs".Length));

            var uncheckedBlock = payload.Blocks[1];
            Assert.That(uncheckedBlock.Segments[0].Content, Is.EqualTo("☐ "));
            Assert.That((Color32)uncheckedBlock.Segments[0].TextStyle.Color!.Value, Is.EqualTo(uncheckedTint));
            Assert.That(Segment(payload, "Review ").TextStyle.Strikethrough, Is.False);
            Assert.That(Segment(payload, "PR").TextStyle.FontWeight, Is.EqualTo(700));
            Assert.That(Segment(payload, "PR").TextStyle.Strikethrough, Is.False);
        }

        [Test]
        public void ThematicBreaksEmitStyledDividerBlocks()
        {
            var payload = Parse("Above\n\n---\n\nMiddle\n\n***\n\n___\n\nBelow");

            Assert.That(PlainTexts(payload), Is.EqualTo(new[]
            {
                "Above",
                MarkdownStyleOptions.DefaultThematicBreakText,
                "Middle",
                MarkdownStyleOptions.DefaultThematicBreakText,
                MarkdownStyleOptions.DefaultThematicBreakText,
                "Below",
            }));

            var dividerBlock = payload.Blocks[1];
            Assert.That(dividerBlock.Style.MarginTop.Unit, Is.EqualTo(MarginUnit.Em));
            Assert.That(dividerBlock.Style.MarginTop.Value, Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(dividerBlock.Style.MarginBottom.Unit, Is.EqualTo(MarginUnit.Em));
            Assert.That(dividerBlock.Style.MarginBottom.Value, Is.EqualTo(0.5f).Within(0.0001f));

            var dividerSegment = dividerBlock.Segments.Single();
            Assert.That((Color32)dividerSegment.TextStyle.Color!.Value,
                Is.EqualTo(new Color32(128, 128, 128, 128)));
            Assert.That(payload.Placeholders, Is.Empty);
        }

        [Test]
        public void CodeAndThematicBreakProjectAndLayoutInSkia()
        {
            var payload = Parse("Call `RenderFrame()`\n\n---\n\n```csharp\nRun();\n```");
            var inlineCodeStyle = Segment(payload, "RenderFrame()").TextStyle;

            using var baseStyle = new TextStyle { FontSize = 20f };
            using var projected = inlineCodeStyle.ToTextStyle(baseStyle);
            Assert.That(projected.HasBackground, Is.True);
            Assert.That((Color32)projected.BackgroundColor, Is.EqualTo(new Color32(128, 128, 128, 42)));
            Assert.That(projected.FontSize, Is.EqualTo(18.4f).Within(0.01f));
            Assert.That(projected.GetFontFamilyTokens(), Is.EqualTo(new[] { FontFamilyToken.Bare("monospace") }));

            using var paragraphStyle = new ParagraphStyle();
            var paragraphs = payload.ToParagraphs(paragraphStyle, baseStyle);
            try
            {
                Assert.That(paragraphs.Count, Is.EqualTo(3));
                foreach (var paragraph in paragraphs)
                {
                    paragraph.Layout(320f);
                    Assert.That(paragraph.Height, Is.GreaterThan(0f));
                }
            }
            finally
            {
                foreach (var paragraph in paragraphs)
                {
                    paragraph.Dispose();
                }
            }
        }

        [Test]
        public void ThematicBreakViewportMarginsRespectParseContextFlag()
        {
            var options = new MarkdownStyleOptions
            {
                ThematicBreakMarginTop = new MarginValue { Value = 2f, Unit = MarginUnit.Vh },
                ThematicBreakMarginBottom = new MarginValue { Value = 3f, Unit = MarginUnit.Vw },
            };
            var parser = new MarkdownRichTextParser(options);

            var disallowed = parser.Parse("---", new RichTextParseContext(allowViewportBlockMargins: false));
            Assert.That(disallowed.Blocks[0].Style.MarginTop.Value, Is.EqualTo(0f));
            Assert.That(disallowed.Blocks[0].Style.MarginBottom.Value, Is.EqualTo(0f));

            var allowed = parser.Parse("---", new RichTextParseContext(allowViewportBlockMargins: true));
            Assert.That(allowed.Blocks[0].Style.MarginTop.Unit, Is.EqualTo(MarginUnit.Vh));
            Assert.That(allowed.Blocks[0].Style.MarginTop.Value, Is.EqualTo(2f));
            Assert.That(allowed.Blocks[0].Style.MarginBottom.Unit, Is.EqualTo(MarginUnit.Vw));
            Assert.That(allowed.Blocks[0].Style.MarginBottom.Value, Is.EqualTo(3f));
        }

        [Test]
        public void ParseForwardsLocaleAndFallsBackToEnglishWhenEmpty()
        {
            var parser = new MarkdownRichTextParser(new MarkdownStyleOptions
            {
                HeadingTextTransform = TextTransform.Uppercase,
            });

            var turkish = parser.Parse("# istanbul", new RichTextParseContext(locale: "tr"));
            var emptyLocale = parser.Parse("# istanbul", new RichTextParseContext(locale: ""));
            var nullLocale = parser.Parse("# istanbul", new RichTextParseContext(locale: null!));

            Assert.That(turkish.GetPlainText(turkish.Blocks[0]), Is.EqualTo("İSTANBUL"));
            Assert.That(emptyLocale.GetPlainText(emptyLocale.Blocks[0]), Is.EqualTo("ISTANBUL"));
            Assert.That(nullLocale.GetPlainText(nullLocale.Blocks[0]), Is.EqualTo("ISTANBUL"));
        }

        [Test]
        public void CustomStyleOptionsWorkPerInstanceAndViaGlobalDefaultOptions()
        {
            var instanceOptions = new MarkdownStyleOptions
            {
                CodeFontFamilies = new[]
                {
                    FontFamilyToken.Exact("JetBrains Mono"),
                    FontFamilyToken.Bare("monospace"),
                },
                InlineCodeBackgroundColor = null,
                CodeBlockBackgroundColor = new Color32(10, 20, 30, 64),
                CodeFontSizeScale = 1f,
                CheckedTaskPrefix = "[DONE] ",
                UncheckedTaskPrefix = "[TODO] ",
                ThematicBreakText = "* * *",
                ThematicBreakColor = new Color32(200, 180, 120, 200),
            };

            var customParser = new MarkdownRichTextParser(instanceOptions);
            var customPayload = customParser.Parse(
                "`inline`\n\n```\nblock\n```\n\n- [x] a\n- [ ] b\n\n---",
                new RichTextParseContext());

            Assert.That(PlainTexts(customPayload), Is.EqualTo(new[]
            {
                "inline", "block", "[DONE] a", "[TODO] b", "* * *",
            }));

            var inlineStyle = Segment(customPayload, "inline").TextStyle;
            Assert.That(inlineStyle.FontFamilyTokens, Is.EqualTo(new[]
            {
                FontFamilyToken.Exact("JetBrains Mono"),
                FontFamilyToken.Bare("monospace"),
            }));
            Assert.That(inlineStyle.BackgroundColor, Is.Null);
            Assert.That(inlineStyle.FontSizeScale, Is.Null);

            var blockStyle = Segment(customPayload, "block").TextStyle;
            Assert.That((Color32)blockStyle.BackgroundColor!.Value, Is.EqualTo(new Color32(10, 20, 30, 64)));

            var hrStyle = Segment(customPayload, "* * *").TextStyle;
            Assert.That((Color32)hrStyle.Color!.Value, Is.EqualTo(new Color32(200, 180, 120, 200)));

            // Global DefaultOptions applies to parameterless parser and RichTextParserService
            MarkdownRichTextParser.DefaultOptions = new MarkdownStyleOptions
            {
                MonospaceFontFamilyKeyword = "serif",
                CheckedTaskPrefix = "✓ ",
            };
            var serviceParser = RichTextParserService.Create(MarkdownRichTextParser.Id);
            var servicePayload = serviceParser.Parse("- [x] `ok`", new RichTextParseContext());

            Assert.That(servicePayload.GetPlainText(servicePayload.Blocks[0]), Is.EqualTo("✓ ok"));
            Assert.That(Segment(servicePayload, "ok").TextStyle.FontFamilyTokens,
                Is.EqualTo(new[] { FontFamilyToken.Bare("serif") }));

            Assert.Throws<ArgumentNullException>(() => serviceParser.Parse(null!, new RichTextParseContext()));
            Assert.Throws<ArgumentNullException>(() => serviceParser.Parse("ok", null!));
        }

        private static ParagraphPayload Parse(string source)
        {
            return new MarkdownRichTextParser().Parse(source, new RichTextParseContext());
        }

        private static string[] PlainTexts(ParagraphPayload payload)
        {
            return payload.Blocks.Select(payload.GetPlainText).ToArray();
        }

        private static TextSegment Segment(ParagraphPayload payload, string content)
        {
            return payload.Body.Single(segment => segment.Content == content);
        }
    }
}
