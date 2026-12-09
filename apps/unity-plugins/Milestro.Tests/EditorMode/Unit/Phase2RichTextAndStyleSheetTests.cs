#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Milestro.Configuration;
using Milestro.Model;
using Milestro.ResourceManagement;
using Milestro.RichTextParser;
using Milestro.Skia.TextLayout;
using NUnit.Framework;
using UnityEngine;

namespace Milestro.Tests
{
    [TestFixture]
    public sealed class Phase2RichTextAndStyleSheetTests
    {
        private readonly List<UnityEngine.Object> createdObjects = new List<UnityEngine.Object>();
        private MilestroStyleSheet? previousDefaultStyleSheet;
        private IReadOnlyList<ITextRangeRule>? previousDefaultRangeRules;
        private IInputPromptResolver? previousPromptResolver;
        private string? previousControlScheme;

        [SetUp]
        public void SetUp()
        {
            var richTextConfig = MilestroConfiguration.Configuration.RichText;
            previousDefaultStyleSheet = richTextConfig.DefaultStyleSheet;
            previousDefaultRangeRules = richTextConfig.DefaultRangeRules.ToArray();
            previousPromptResolver = InputPromptService.Resolver;
            previousControlScheme = InputPromptService.ActiveControlScheme;

            richTextConfig.DefaultStyleSheet = null;
            richTextConfig.ClearDefaultRangeRules();
            RichTextTagRegistry.Clear();
            InputPromptService.Resolver = null;
            InputPromptService.ActiveControlScheme = null;
            InputPromptService.ClearRegisteredPrompts();
        }

        [TearDown]
        public void TearDown()
        {
            var richTextConfig = MilestroConfiguration.Configuration.RichText;
            richTextConfig.DefaultStyleSheet = previousDefaultStyleSheet;
            richTextConfig.DefaultRangeRules = previousDefaultRangeRules ?? Array.Empty<ITextRangeRule>();
            RichTextTagRegistry.Clear();
            InputPromptService.Resolver = previousPromptResolver;
            InputPromptService.ActiveControlScheme = previousControlScheme;
            InputPromptService.ClearRegisteredPrompts();

            for (var index = 0; index < createdObjects.Count; ++index)
            {
                if (createdObjects[index] != null)
                {
                    UnityEngine.Object.DestroyImmediate(createdObjects[index]);
                }
            }

            createdObjects.Clear();
        }

        private MilestroStyleSheet CreateStyleSheet()
        {
            var sheet = ScriptableObject.CreateInstance<MilestroStyleSheet>();
            createdObjects.Add(sheet);
            return sheet;
        }

        private static ParagraphPayload ParseXml(string markup, RichTextParseContext? context = null)
        {
            var parser = new XmlRichTextParser();
            return parser.Parse(markup, context ?? new RichTextParseContext());
        }

        [Test]
        public void StyleSheet_InheritanceCycleGuardAndChangeNotificationsWork()
        {
            var parent = CreateStyleSheet();
            var child = CreateStyleSheet();

            var changedEvents = new List<MilestroStyleSheet>();
            void OnChanged(MilestroStyleSheet sheet) => changedEvents.Add(sheet);
            MilestroStyleSheet.StyleSheetChanged += OnChanged;
            try
            {
                var initialChildVersion = child.Version;
                parent.SetRule(".speaker", "color: #ff0000; font-weight: 700");
                child.ParentStyleSheet = parent;
                child.SetRule(".speaker", "color: #00ff00");
                child.SetRule("emphasis", "font-style: italic");

                Assert.That(child.Version, Is.GreaterThan(initialChildVersion));
                Assert.That(changedEvents, Does.Contain(parent));
                Assert.That(changedEvents, Does.Contain(child));

                Assert.That(child.TryGetCssDeclarations(".speaker", out var mergedCss), Is.True);
                Assert.That(mergedCss, Does.Contain("font-weight: 700"));
                Assert.That(mergedCss, Does.Contain("color: #00ff00"));

                Assert.That(child.TryGetCssDeclarations(".emphasis", out var bareFallbackCss), Is.True);
                Assert.That(bareFallbackCss, Is.EqualTo("font-style: italic"));

                // Cycle guard: parent -> child -> parent must not infinite-loop.
                parent.ParentStyleSheet = child;
                Assert.That(child.TryGetCssDeclarations(".speaker", out var cyclicCss), Is.True);
                Assert.That(cyclicCss, Is.Not.Empty);
                Assert.That(child.TryGetCssDeclarations(".nonexistent", out _), Is.False);

                Assert.That(child.RemoveRule("emphasis"), Is.True);
                Assert.That(child.RemoveRule("emphasis"), Is.False);
            }
            finally
            {
                MilestroStyleSheet.StyleSheetChanged -= OnChanged;
            }
        }

        [Test]
        public void StyleSheet_TagClassStyleElementAndInlinePrecedenceWork()
        {
            var parent = CreateStyleSheet();
            parent.SetRule("p", "margin-bottom: 12px; word-break: auto-phrase");
            parent.SetRule(".speaker", "color: #ff0000; font-weight: 700");

            var child = CreateStyleSheet();
            child.ParentStyleSheet = parent;
            child.SetRule(".speaker", "color: #00aa00");
            child.SetRule(".loud", "font-size: 30px; letter-spacing: 2px");

            MilestroStyleSheet? notifiedDefault = null;
            void OnDefaultChanged(MilestroStyleSheet? s) => notifiedDefault = s;
            MilestroConfiguration.Configuration.RichText.DefaultStyleSheetChanged += OnDefaultChanged;
            try
            {
                MilestroConfiguration.Configuration.RichText.DefaultStyleSheet = child;
                Assert.That(notifiedDefault, Is.SameAs(child));

                var payload = ParseXml(
                    "<p class=\"loud\" style=\"margin-bottom: 24px\">" +
                    "<style name=\"speaker\">Alice</style>: " +
                    "<span class=\"speaker loud\" style=\"color: #0000ff\">Hello</span>" +
                    "</p>");

                Assert.That(payload.Blocks, Has.Count.EqualTo(1));
                var block = payload.Blocks[0];
                Assert.That(block.Style.WordBreak, Is.EqualTo(WordBreak.AutoPhrase));
                Assert.That(block.Style.MarginBottom.Value, Is.EqualTo(24f));

                var alice = block.Segments.Single(s => s.Content == "Alice");
                Assert.That((Color32)alice.TextStyle.Color!.Value, Is.EqualTo(new Color32(0x00, 0xaa, 0x00, 0xff)));
                Assert.That(alice.TextStyle.FontWeight, Is.EqualTo(700));
                Assert.That(alice.TextStyle.FontSize, Is.EqualTo(30f));

                var hello = block.Segments.Single(s => s.Content == "Hello");
                Assert.That(hello.Content, Is.EqualTo("Hello"));
                // Inline style="color: #0000ff" overrides .speaker's color while preserving font-weight and .loud letter-spacing.
                Assert.That((Color32)hello.TextStyle.Color!.Value, Is.EqualTo(new Color32(0x00, 0x00, 0xff, 0xff)));
                Assert.That(hello.TextStyle.FontWeight, Is.EqualTo(700));
                Assert.That(hello.TextStyle.LetterSpacing, Is.EqualTo(2f));
            }
            finally
            {
                MilestroConfiguration.Configuration.RichText.DefaultStyleSheetChanged -= OnDefaultChanged;
            }
        }

        private sealed class TermTagHandler : IXmlTagHandler
        {
            public string TagName => "term";

            public void Handle(XmlTagContext tagContext)
            {
                var termId = tagContext.GetAttribute("id") ?? "unknown";
                var style = tagContext.CreateStyledState(defaultClassName: "glossary");
                tagContext.BeginLink("term:" + termId, termId);
                tagContext.AddTimelineEvent(NarrativeEventKind.Event, 0f, "glossary_shown", termId);
                tagContext.ParseChildren(style);
                tagContext.EndLink();
            }
        }

        [Test]
        public void CustomXmlTagHandler_ExpandsTermWithStyleLinkAndTimelineAndUnknownTagStillThrows()
        {
            var sheet = CreateStyleSheet();
            sheet.SetRule(".glossary", "color: #33ccff; text-decoration-line: underline");

            RichTextTagRegistry.Register(new TermTagHandler());

            var context = new RichTextParseContext { StyleSheet = sheet };
            var payload = ParseXml("查看<term id=\"hp\" style=\"font-weight: 700\">生命值</term>说明", context);

            Assert.That(payload.GetPlainText(), Is.EqualTo("查看生命值说明"));
            Assert.That(payload.Links, Has.Count.EqualTo(1));
            Assert.That(payload.Links[0].Href, Is.EqualTo("term:hp"));
            Assert.That(payload.Links[0].StartUtf16, Is.EqualTo(2));
            Assert.That(payload.Links[0].EndUtf16, Is.EqualTo(5));

            var termSegment = payload.Body.Single(segment => segment.Content == "生命值");
            Assert.That((Color32)termSegment.TextStyle.Color!.Value, Is.EqualTo(new Color32(0x33, 0xcc, 0xff, 0xff)));
            Assert.That(termSegment.TextStyle.Underline, Is.True);
            Assert.That(termSegment.TextStyle.FontWeight, Is.EqualTo(700));

            Assert.That(payload.TimelineEvents, Has.Count.EqualTo(1));
            Assert.That(payload.TimelineEvents[0].Kind, Is.EqualTo(NarrativeEventKind.Event));
            Assert.That(payload.TimelineEvents[0].Id, Is.EqualTo("glossary_shown"));
            Assert.That(payload.TimelineEvents[0].Argument, Is.EqualTo("hp"));
            Assert.That(payload.TimelineEvents[0].Utf16Offset, Is.EqualTo(2));

            // Unknown tags with no registered handler must still throw InvalidCastException.
            var rawParser = new RichTextParser.RichTextParser();
            rawParser.ParseText("<unregistered>text</unregistered>");
            Assert.Throws<InvalidCastException>(() => rawParser.ConvertToSegments(context));
        }

        [Test]
        public void ApplyStyleRange_SplitsSegmentsAccuratelyAcrossPlaceholders()
        {
            var payload = ParseXml("AB<placeholder width=\"16\" height=\"16\" key=\"icon\"/>CDEF");
            // Plain text UTF-16 map: 'A'=0, 'B'=1, '\uFFFC'=2, 'C'=3, 'D'=4, 'E'=5, 'F'=6
            Assert.That(payload.GetPlainText(), Is.EqualTo("AB\uFFFCCDEF"));

            payload.ApplyStyleRange(1, 4, style =>
            {
                style.Underline = true;
                style.Color = new Color32(0xff, 0x22, 0x44, 0xff);
            });

            Assert.That(payload.GetPlainText(), Is.EqualTo("AB\uFFFCCDEF"));
            var segments = payload.Blocks[0].Segments;
            Assert.That(segments.Select(s => s.Content).ToArray(), Is.EqualTo(new[] { "A", "B", "CD", "EF" }));
            Assert.That(segments[0].TextStyle.Underline, Is.False);
            Assert.That(segments[1].TextStyle.Underline, Is.True);
            Assert.That(segments[2].TextStyle.Underline, Is.True);
            Assert.That(segments[3].TextStyle.Underline, Is.False);
            Assert.That((Color32)payload.Placeholders[0].TextStyle.Color!.Value,
                Is.EqualTo(new Color32(0xff, 0x22, 0x44, 0xff)));
        }

        [Test]
        public void AutoUrlEmailRangeRule_DetectsUrlsAndEmailsWithoutRegexAndSkipsExistingLinks()
        {
            var rule = new AutoUrlEmailRangeRule(underline: true, textColor: new Color32(0x11, 0x88, 0xff, 0xff));
            var context = new RichTextParseContext
            {
                RangeRules = new ITextRangeRule[] { rule },
            };

            const string markup =
                "访问 https://milestro.dev/docs(v2). 或邮件 support@milestro.dev 以及 <a href=\"https://custom.link\">https://ignored.example/</a>";
            var payload = ParseXml(markup, context);

            Assert.That(payload.Links, Has.Count.EqualTo(3));

            Assert.That(payload.Links[0].Href, Is.EqualTo("https://milestro.dev/docs(v2)"));
            var plain = payload.GetPlainText();
            Assert.That(
                plain.Substring(payload.Links[0].StartUtf16, payload.Links[0].EndUtf16 - payload.Links[0].StartUtf16),
                Is.EqualTo("https://milestro.dev/docs(v2)"));

            Assert.That(payload.Links[1].Href, Is.EqualTo("mailto:support@milestro.dev"));
            Assert.That(
                plain.Substring(payload.Links[1].StartUtf16, payload.Links[1].EndUtf16 - payload.Links[1].StartUtf16),
                Is.EqualTo("support@milestro.dev"));

            Assert.That(payload.Links[2].Href, Is.EqualTo("https://custom.link"));

            var urlSegment = payload.Body.Single(s => s.Content == "https://milestro.dev/docs(v2)");
            Assert.That(urlSegment.TextStyle.Underline, Is.True);
            Assert.That((Color32)urlSegment.TextStyle.Color!.Value, Is.EqualTo(new Color32(0x11, 0x88, 0xff, 0xff)));

            // Also verify tagless plain text (fast-path without '<' or '&') runs range rules.
            var tagless = ParseXml("Contact dev.team@example.org or http://example.org/test!", context);
            Assert.That(tagless.Links.Select(l => l.Href).ToArray(),
                Is.EqualTo(new[] { "mailto:dev.team@example.org", "http://example.org/test" }));
        }

        [Test]
        public void NarrativeTimeline_ExtractsZeroWidthWaitSpeedAndEventWithExactUtf16Offsets()
        {
            var payload = ParseXml(
                "<speed rate=\"1.5\"/>Hi😀<wait time=\"0.25\"/><sprite key=\"coin\"/><wait ms=\"500\"/><event id=\"sfx_blip\" arg=\"loud\"/>!<event name=\"end\" value=\"ok\">Done</event>");

            // Plain text: "Hi" (2) + "😀" (2) + sprite (1) + "!" (1) + "Done" (4) = 10 UTF-16 code units.
            Assert.That(payload.GetPlainText(), Is.EqualTo("Hi😀\uFFFC!Done"));
            Assert.That(payload.TimelineEvents, Has.Count.EqualTo(5));

            Assert.That(payload.TimelineEvents[0],
                Is.EqualTo(NarrativeTimelineEvent.CreateSpeed(0, 1.5f)));
            Assert.That(payload.TimelineEvents[1],
                Is.EqualTo(NarrativeTimelineEvent.CreateWait(4, 0.25f)));
            Assert.That(payload.TimelineEvents[2],
                Is.EqualTo(NarrativeTimelineEvent.CreateWait(5, 0.5f)));
            Assert.That(payload.TimelineEvents[3],
                Is.EqualTo(NarrativeTimelineEvent.CreateEvent(5, "sfx_blip", "loud")));
            Assert.That(payload.TimelineEvents[4],
                Is.EqualTo(NarrativeTimelineEvent.CreateEvent(6, "end", "ok")));
        }

        [Test]
        public void PageBreakAndSliceUtf16_PreservesStylesClearsMidBlockMarginsAndRemapsAllAnnotations()
        {
            var payload = ParseXml(
                "<p style=\"margin-top: 10px; text-indent: 20px\">Hello World</p>" +
                "<page/>" +
                "<p style=\"margin-top: 16px; text-indent: 12px; word-break: auto-phrase\">" +
                "前<a href=\"https://milestro.dev\">リンク</a>" +
                "<ruby>漢字<rt><b>かん</b>じ</rt></ruby>" +
                "<sprite key=\"gem\"/><wait seconds=\"0.75\"/>後" +
                "</p>");

            Assert.That(payload.Blocks, Has.Count.EqualTo(2));
            Assert.That(payload.Blocks[0].ForcePageBreak, Is.False);
            Assert.That(payload.Blocks[1].ForcePageBreak, Is.True);

            // Mid-block slice of Block 0: "World" is [6, 11).
            var midFirstBlock = payload.SliceUtf16(6, 11);
            Assert.That(midFirstBlock.GetPlainText(), Is.EqualTo("World"));
            Assert.That(midFirstBlock.Blocks[0].Style.MarginTop.Value, Is.EqualTo(0f));
            Assert.That(midFirstBlock.Blocks[0].Style.TextIndent, Is.Null);
            Assert.That(midFirstBlock.Blocks[0].ForcePageBreak, Is.False);

            // Full slice of Block 1 starting right at Block 1's StartUtf16 (11):
            // Block 1 plain text: "前" (1) + "リンク" (3) + "漢字" (2) + "\uFFFC" (1) + "後" (1) = 8 UTF-16 units [11, 19).
            var secondPage = payload.SliceUtf16(11);
            Assert.That(secondPage.GetPlainText(), Is.EqualTo("前リンク漢字\uFFFC後"));
            Assert.That(secondPage.Blocks, Has.Count.EqualTo(1));
            Assert.That(secondPage.Blocks[0].ForcePageBreak, Is.True);
            Assert.That(secondPage.Blocks[0].Style.MarginTop.Value, Is.EqualTo(16f));
            Assert.That(secondPage.Blocks[0].Style.TextIndent!.Value.Value, Is.EqualTo(12f));
            Assert.That(secondPage.Blocks[0].Style.WordBreak, Is.EqualTo(WordBreak.AutoPhrase));

            Assert.That(secondPage.Links, Has.Count.EqualTo(1));
            Assert.That((secondPage.Links[0].StartUtf16, secondPage.Links[0].EndUtf16), Is.EqualTo((1, 4)));

            Assert.That(secondPage.RubyAnnotations, Has.Count.EqualTo(1));
            Assert.That((secondPage.RubyAnnotations[0].StartUtf16, secondPage.RubyAnnotations[0].EndUtf16), Is.EqualTo((4, 6)));
            Assert.That(secondPage.RubyAnnotations[0].Runs, Has.Count.EqualTo(2));
            Assert.That(secondPage.RubyAnnotations[0].Runs[0].FontWeight, Is.EqualTo(700));

            Assert.That(secondPage.Placeholders, Has.Count.EqualTo(1));
            Assert.That(secondPage.Placeholders[0].StartUtf16, Is.EqualTo(6));
            Assert.That(secondPage.Placeholders[0].Key, Is.EqualTo("gem"));

            Assert.That(secondPage.TimelineEvents, Has.Count.EqualTo(1));
            Assert.That(secondPage.TimelineEvents[0].Utf16Offset, Is.EqualTo(7));
            Assert.That(secondPage.TimelineEvents[0].Value, Is.EqualTo(0.75f).Within(1e-5f));
        }

        [Test]
        public void Phase2CssProperties_ParseBlockTypographyTrimEllipsisAndWrapping()
        {
            var issues = new List<string>();
            var payload = ParseXml(
                "<p style=\"" +
                "text-box-trim: trim-both; " +
                "text-box-edge: cap alphabetic; " +
                "--milestro-leading-distribution: even; " +
                "--milestro-ellipsis-position: middle; " +
                "--milestro-ellipsis-middle-ratio: 35%; " +
                "word-break: auto-phrase; " +
                "line-break: strict; " +
                "text-wrap: pretty; " +
                "hanging-punctuation: first allow-end last\">サンプル</p>" +
                "<p style=\"" +
                "text-box-edge: ideographic; " +
                "text-wrap-style: balance; " +
                "--milestro-ellipsis-middle-ratio: 1.5; " +
                "hanging-punctuation: none first\">二段落目</p>",
                new RichTextParseContext(issues: issues));

            var first = payload.Blocks[0].Style;
            Assert.That(first.TextBoxTrim, Is.EqualTo(TextBoxTrim.TrimBoth));
            Assert.That(first.TextOverEdge, Is.EqualTo(TextOverEdge.Cap));
            Assert.That(first.TextUnderEdge, Is.EqualTo(TextUnderEdge.Alphabetic));
            Assert.That(first.LeadingDistribution, Is.EqualTo(LeadingDistribution.Even));
            Assert.That(first.EllipsisPosition, Is.EqualTo(EllipsisPosition.Middle));
            Assert.That(first.EllipsisMiddleRatio, Is.EqualTo(0.35f).Within(1e-5f));
            Assert.That(first.WordBreak, Is.EqualTo(WordBreak.AutoPhrase));
            Assert.That(first.LineBreakStrictness, Is.EqualTo(LineBreakStrictness.Strict));
            Assert.That(first.TextWrapMode, Is.EqualTo(TextWrapMode.Pretty));
            Assert.That(first.HangingPunctuation,
                Is.EqualTo(HangingPunctuation.First | HangingPunctuation.AllowEnd | HangingPunctuation.Last));

            var second = payload.Blocks[1].Style;
            Assert.That(second.TextOverEdge, Is.EqualTo(TextOverEdge.Ideographic));
            Assert.That(second.TextUnderEdge, Is.EqualTo(TextUnderEdge.Ideographic));
            Assert.That(second.TextWrapMode, Is.EqualTo(TextWrapMode.Balance));
            Assert.That(second.EllipsisMiddleRatio, Is.Null);
            Assert.That(second.HangingPunctuation, Is.Null);
            Assert.That(issues.Count, Is.EqualTo(2));
        }

        [Test]
        public void SpriteTintAnimationAndActionInputPrompts_ResolveCorrectly()
        {
            InputPromptService.RegisterPrompt(
                "Jump",
                "Gamepad",
                new InputPromptDescriptor(spriteKey: "gamepad_a", source: null, fallbackText: "(A)", tintWithTextColor: true));
            InputPromptService.RegisterPrompt(
                "Attack",
                "KeyboardMouse",
                new InputPromptDescriptor(spriteKey: null, source: "icons/lmb.png", fallbackText: "[LMB]", tintWithTextColor: false));
            InputPromptService.ActiveControlScheme = "Gamepad";

            var payload = ParseXml(
                "<font color=\"#336699\">" +
                "<sprite key=\"coin\" tint=\"currentcolor\" anim=\"0,7,12\" cols=\"4\" rows=\"2\" loop=\"false\"/>" +
                "<sprite key=\"heart\" style=\"--milestro-sprite-tint: #ff2244; --milestro-sprite-anim: 1,4,8\"/>" +
                "<action name=\"Jump\" width=\"24\" height=\"24\"/>" +
                "<action name=\"Attack\" scheme=\"KeyboardMouse\"/>" +
                "<action name=\" Crouch \" fallback=\"[Ctrl]\"/>" +
                "</font>");

            Assert.That(payload.UsesInputPrompts, Is.True);
            Assert.That(payload.Placeholders, Has.Count.EqualTo(4));

            var coin = payload.Placeholders[0].Presentation!;
            Assert.That(coin.TintWithTextColor, Is.True);
            Assert.That(coin.TintColor, Is.Null);
            Assert.That(coin.InheritedTextColor, Is.EqualTo(new Color32(0x33, 0x66, 0x99, 0xff)));
            Assert.That(coin.Animation.HasValue, Is.True);
            Assert.That(coin.Animation!.Value.StartFrame, Is.EqualTo(0));
            Assert.That(coin.Animation.Value.EndFrame, Is.EqualTo(7));
            Assert.That(coin.Animation.Value.FramesPerSecond, Is.EqualTo(12f));
            Assert.That(coin.Animation.Value.Columns, Is.EqualTo(4));
            Assert.That(coin.Animation.Value.Rows, Is.EqualTo(2));
            Assert.That(coin.Animation.Value.Loop, Is.False);
            Assert.That((Color32)coin.ResolveEffectiveColor(new Color32(255, 255, 255, 255)),
                Is.EqualTo(new Color32(0x33, 0x66, 0x99, 0xff)));

            var heart = payload.Placeholders[1].Presentation!;
            Assert.That(heart.TintWithTextColor, Is.False);
            Assert.That(heart.TintColor, Is.EqualTo(new Color32(0xff, 0x22, 0x44, 0xff)));
            Assert.That(heart.Animation!.Value, Is.EqualTo(new InlineSpriteAnimation(1, 4, 8f)));

            var jump = payload.Placeholders[2];
            Assert.That(jump.Key, Is.EqualTo("gamepad_a"));
            Assert.That(jump.SpriteRequest, Is.Not.Null);
            Assert.That(jump.Presentation!.TintWithTextColor, Is.True);
            Assert.That(jump.Presentation.InheritedTextColor, Is.EqualTo(new Color32(0x33, 0x66, 0x99, 0xff)));

            var attack = payload.Placeholders[3];
            Assert.That(attack.Source, Is.EqualTo("icons/lmb.png"));
            Assert.That(attack.SpriteRequest, Is.Null);

            Assert.That(payload.GetPlainText(), Is.EqualTo("\uFFFC\uFFFC\uFFFC\uFFFC[Ctrl]"));
        }

        [Test]
        public void AutoDigitsTateChuYoko_CombinesMaximalRunsUpToDigitLimitAndSkipsRubyAndInvalidCounts()
        {
            var payload = ParseXml(
                "<span style=\"text-combine-upright: digits 2\">2026年12月25日と5日<ruby>99<rt>きゅう</rt></ruby></span>");

            // "2026" (len 4 > 2) skipped; "12" at [5, 7) combined; "25" at [8, 10) combined;
            // "5" (len 1 < 2) skipped; "99" inside <ruby> skipped!
            Assert.That(payload.TateChuYokoAnnotations, Has.Count.EqualTo(2));
            Assert.That((payload.TateChuYokoAnnotations[0].StartUtf16, payload.TateChuYokoAnnotations[0].EndUtf16),
                Is.EqualTo((5, 7)));
            Assert.That((payload.TateChuYokoAnnotations[1].StartUtf16, payload.TateChuYokoAnnotations[1].EndUtf16),
                Is.EqualTo((8, 10)));

            var bareDigits = ParseXml("<span style=\"text-combine-upright: digits\">123と45</span>");
            Assert.That(bareDigits.TateChuYokoAnnotations, Has.Count.EqualTo(1));
            Assert.That((bareDigits.TateChuYokoAnnotations[0].StartUtf16, bareDigits.TateChuYokoAnnotations[0].EndUtf16),
                Is.EqualTo((4, 6)));

            var digits4 = ParseXml("<span style=\"text-combine-upright: digits 4; --milestro-text-combine-upright-sizing: grow\">2026年12345</span>");
            Assert.That(digits4.TateChuYokoAnnotations, Has.Count.EqualTo(1));
            Assert.That((digits4.TateChuYokoAnnotations[0].StartUtf16, digits4.TateChuYokoAnnotations[0].EndUtf16),
                Is.EqualTo((0, 4)));
            Assert.That(digits4.TateChuYokoAnnotations[0].Sizing, Is.EqualTo(TateChuYokoSizing.Grow));

            var issues = new List<string>();
            var invalid = ParseXml(
                "<span style=\"text-combine-upright: digits 5\">12</span><span style=\"text-combine-upright: digits 1\">34</span>",
                new RichTextParseContext(issues: issues));
            Assert.That(invalid.TateChuYokoAnnotations, Is.Empty);
            Assert.That(issues, Has.Count.EqualTo(2));
        }

        [Test]
        public void StyledRtAndDualSideRuby_ExtractsRunsAndEnforcesOppositeSides()
        {
            var payload = ParseXml(
                "<ruby style=\"ruby-align: center\">" +
                "聖剣" +
                "<rt><b>せい</b><i>けん</i></rt>" +
                "<rt style=\"color: #ffcc00\"><font weight=\"600\">エクス</font>カリバー</rt>" +
                "</ruby>");

            Assert.That(payload.GetPlainText(), Is.EqualTo("聖剣"));
            Assert.That(payload.RubyAnnotations, Has.Count.EqualTo(2));

            var over = payload.RubyAnnotations[0];
            Assert.That((over.StartUtf16, over.EndUtf16), Is.EqualTo((0, 2)));
            Assert.That(over.Style.Position, Is.EqualTo(RubyPosition.Above));
            Assert.That(over.Style.Alignment, Is.EqualTo(RubyAlignment.Center));
            Assert.That(over.Text, Is.EqualTo("せいけん"));
            Assert.That(over.Runs, Has.Count.EqualTo(2));
            Assert.That(over.Runs[0].Text, Is.EqualTo("せい"));
            Assert.That(over.Runs[0].FontWeight, Is.EqualTo(FontWeight.Bold));
            Assert.That(over.Runs[0].FontSlant, Is.Null);
            Assert.That(over.Runs[1].Text, Is.EqualTo("けん"));
            Assert.That(over.Runs[1].FontSlant, Is.EqualTo(FontSlant.Italic));

            var under = payload.RubyAnnotations[1];
            Assert.That((under.StartUtf16, under.EndUtf16), Is.EqualTo((0, 2)));
            Assert.That(under.Style.Position, Is.EqualTo(RubyPosition.Below));
            Assert.That(under.Style.Alignment, Is.EqualTo(RubyAlignment.Center));
            Assert.That(under.Text, Is.EqualTo("エクスカリバー"));
            Assert.That(under.Runs, Has.Count.EqualTo(2));
            Assert.That(under.Runs[0].Text, Is.EqualTo("エクス"));
            Assert.That(under.Runs[0].Color, Is.EqualTo(new Color32(0xff, 0xcc, 0x00, 0xff)));
            Assert.That(under.Runs[0].FontWeight, Is.EqualTo(600));
            Assert.That(under.Runs[1].Text, Is.EqualTo("カリバー"));
            Assert.That(under.Runs[1].Color, Is.EqualTo(new Color32(0xff, 0xcc, 0x00, 0xff)));
            Assert.That(under.Runs[1].FontWeight, Is.Null);

            // Dual-side ruby with both <rt> resolving to the same position must throw.
            var conflicting = new RichTextParser.RichTextParser();
            conflicting.ParseText("<ruby>漢字<rt style=\"ruby-position: over\">a</rt><rt style=\"ruby-position: over\">b</rt></ruby>");
            Assert.Throws<InvalidOperationException>(() => conflicting.ConvertToSegments());
        }
    }
}
