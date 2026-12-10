#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Configuration;
using Milestro.Model;
using Milestro.ResourceManagement;
using Milestro.RichTextParser;
using Milestro.Skia;
using Milestro.Skia.TextLayout;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Milestro.Tests
{
    public sealed class Phase2TextBlockFeaturesTests
    {
        private readonly List<Object> m_createdObjects = new List<Object>();
        private string? m_previousControlScheme;

        [SetUp]
        public void SetUp()
        {
            m_previousControlScheme = InputPromptService.ActiveControlScheme;
        }

        [TearDown]
        public void TearDown()
        {
            InputPromptService.ClearRegisteredPrompts();
            InputPromptService.ActiveControlScheme = m_previousControlScheme;

            for (var index = m_createdObjects.Count - 1; index >= 0; --index)
            {
                var obj = m_createdObjects[index];
                if (obj != null)
                {
                    Object.DestroyImmediate(obj);
                }
            }

            m_createdObjects.Clear();
        }

        private GameObject TrackGameObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            m_createdObjects.Add(go);
            return go;
        }

        private T TrackAsset<T>(T asset) where T : Object
        {
            m_createdObjects.Add(asset);
            return asset;
        }

        private TextBlock CreateTextBlock(string name, Vector2 size, string parserId = XmlRichTextParser.Id)
        {
            var go = TrackGameObject(name);
            go.SetActive(false);
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = size;
            var producer = go.AddComponent<TextBlockRenderTextureProducer>();
            producer.richTextParserId = parserId;
            producer.textStyle = new TextStyleSettings
            {
                size = 20f,
                locale = "en",
            };
            var block = go.AddComponent<TextBlock>();
            go.SetActive(true);
            return block;
        }

        [Test]
        public void Typewriter_StepProgression_WaitSpeedEventCallbacks_AndSkipToEnd()
        {
            var textBlock = CreateTextBlock("TypewriterHost", new Vector2(400f, 120f));
            textBlock.Text =
                "AB<wait time=\"0.5\"/><event id=\"after_wait\" arg=\"p1\"/>CD<speed rate=\"2\"/>EFGH<event id=\"tail\" arg=\"p2\"/>";

            var typewriter = textBlock.gameObject.AddComponent<TextBlockTypewriter>();
            typewriter.charactersPerSecond = 10f;
            typewriter.enablePunctuationPauses = false;

            var firedEvents = new List<(string Id, string Arg)>();
            var completedCount = 0;
            typewriter.onEvent.AddListener((id, arg) => firedEvents.Add((id, arg)));
            typewriter.onCompleted.AddListener(() => completedCount++);

            Assert.That(textBlock.TotalGraphemeCount, Is.EqualTo(8));

            typewriter.Play();
            Assert.That(typewriter.IsPlaying, Is.True);
            Assert.That(typewriter.IsCompleted, Is.False);
            Assert.That(textBlock.revealGraphemes, Is.EqualTo(0f).Within(0.001f));

            // 0.2s types "AB" (2 graphemes), remaining 0.1s enters the 0.5s <wait> (leaving 0.4s wait).
            typewriter.Step(0.3f);
            Assert.That(typewriter.RevealedGraphemes, Is.EqualTo(2f).Within(0.001f));
            Assert.That(typewriter.RemainingWaitSeconds, Is.EqualTo(0.4f).Within(0.001f));
            Assert.That(firedEvents, Is.Empty, "Event placed after <wait> must not fire until the wait finishes.");

            // 0.4s finishes the wait, fires after_wait, and the 0.1s remainder reveals 'C' without losing time.
            typewriter.Step(0.5f);
            Assert.That(typewriter.RemainingWaitSeconds, Is.EqualTo(0f).Within(0.001f));
            Assert.That(firedEvents, Has.Count.EqualTo(1));
            Assert.That(firedEvents[0], Is.EqualTo(("after_wait", "p1")));
            Assert.That(typewriter.RevealedGraphemes, Is.EqualTo(3f).Within(0.001f));

            // Pause & Resume determinism.
            typewriter.Pause();
            Assert.That(typewriter.IsPlaying, Is.False);
            typewriter.Step(1.0f);
            Assert.That(typewriter.RevealedGraphemes, Is.EqualTo(3f).Within(0.001f));
            typewriter.Resume();
            Assert.That(typewriter.IsPlaying, Is.True);

            // 0.1s reveals 'D' (grapheme 4), triggers <speed rate="2"/> (20 cps), and 0.1s remainder reveals "EF" (+2).
            typewriter.Step(0.2f);
            Assert.That(typewriter.CurrentSpeedMultiplier, Is.EqualTo(2f).Within(0.001f));
            Assert.That(typewriter.RevealedGraphemes, Is.EqualTo(6f).Within(0.001f));
            Assert.That(typewriter.IsCompleted, Is.False);

            // SkipToEnd fires remaining events once and restores full-text reveal (-1).
            typewriter.SkipToEnd();
            Assert.That(typewriter.IsCompleted, Is.True);
            Assert.That(typewriter.IsPlaying, Is.False);
            Assert.That(completedCount, Is.EqualTo(1));
            Assert.That(textBlock.revealGraphemes, Is.EqualTo(-1f));
            Assert.That(firedEvents, Has.Count.EqualTo(2));
            Assert.That(firedEvents[1], Is.EqualTo(("tail", "p2")));
        }

        [Test]
        public void Typewriter_PunctuationPauseMultipliers_DelaySubsequentCharacters()
        {
            var plain = CreateTextBlock("Plain", new Vector2(300f, 100f), parserId: "");
            plain.Text = "ACB";
            var plainWriter = plain.gameObject.AddComponent<TextBlockTypewriter>();
            plainWriter.charactersPerSecond = 10f;
            plainWriter.enablePunctuationPauses = true;
            plainWriter.Play();
            plainWriter.Step(0.35f);
            Assert.That(plainWriter.IsCompleted, Is.True);

            // Period has default 6x multiplier: 'A' (0.1s) + '.' (0.1s + 0.5s pause) + 'B' (0.1s) = 0.8s total.
            var period = CreateTextBlock("Period", new Vector2(300f, 100f), parserId: "");
            period.Text = "A.B";
            var periodWriter = period.gameObject.AddComponent<TextBlockTypewriter>();
            periodWriter.charactersPerSecond = 10f;
            periodWriter.enablePunctuationPauses = true;
            periodWriter.Play();
            periodWriter.Step(0.35f);
            Assert.That(periodWriter.IsCompleted, Is.False);
            Assert.That(periodWriter.RevealedGraphemes, Is.EqualTo(2f).Within(0.001f));
            Assert.That(periodWriter.RemainingWaitSeconds, Is.EqualTo(0.35f).Within(0.01f));

            periodWriter.Step(0.5f);
            Assert.That(periodWriter.IsCompleted, Is.True);

            // Comma has default 3x multiplier: 'A' (0.1s) + ',' (0.1s + 0.2s pause) + 'B' (0.1s) = 0.5s total.
            var comma = CreateTextBlock("Comma", new Vector2(300f, 100f), parserId: "");
            comma.Text = "A,B";
            var commaWriter = comma.gameObject.AddComponent<TextBlockTypewriter>();
            commaWriter.charactersPerSecond = 10f;
            commaWriter.enablePunctuationPauses = true;
            commaWriter.Play();
            commaWriter.Step(0.35f);
            Assert.That(commaWriter.IsCompleted, Is.False);
            commaWriter.Step(0.2f);
            Assert.That(commaWriter.IsCompleted, Is.True);
        }

        [Test]
        public void Typewriter_WaitTag_ContinuesFadeAnimationWithoutRevealingPostWaitCharacters()
        {
            var textBlock = CreateTextBlock("WaitFadeHost", new Vector2(400f, 120f));
            textBlock.Text = "AB<wait time=\"0.5\"/>CD";
            var producer = textBlock.ProducerComponent();

            var typewriter = textBlock.gameObject.AddComponent<TextBlockTypewriter>();
            typewriter.charactersPerSecond = 10f;
            typewriter.fadeGraphemes = 3f;
            typewriter.fadeOffsetY = 8f;
            typewriter.enablePunctuationPauses = false;

            typewriter.Play();

            // 0.2s reaches the <wait> boundary at grapheme 2 ('A'=0, 'B'=1 revealed; 'C'=2 gated).
            typewriter.Step(0.2f);
            Assert.That(typewriter.RevealedGraphemes, Is.EqualTo(2f).Within(0.001f));
            Assert.That(producer.EvaluateRevealWeight(0), Is.EqualTo(2f / 3f).Within(0.001f));
            Assert.That(producer.EvaluateRevealWeight(1), Is.EqualTo(1f / 3f).Within(0.001f));
            Assert.That(producer.EvaluateRevealWeight(2), Is.EqualTo(0f).Within(0.001f));

            // 0.1s into the wait: 'A' and 'B' continue fading in while 'C' stays completely hidden.
            typewriter.Step(0.1f);
            Assert.That(typewriter.RevealedGraphemes, Is.EqualTo(2f).Within(0.001f));
            Assert.That(typewriter.RemainingWaitSeconds, Is.EqualTo(0.4f).Within(0.001f));
            Assert.That(producer.EvaluateRevealWeight(0), Is.EqualTo(1f).Within(0.001f));
            Assert.That(producer.EvaluateRevealWeight(1), Is.EqualTo(2f / 3f).Within(0.001f));
            Assert.That(producer.EvaluateRevealWeight(2), Is.EqualTo(0f).Within(0.001f));

            // Another 0.1s into the wait: 'B' finishes fading in (1.0) while 'C' is still hidden.
            typewriter.Step(0.1f);
            Assert.That(typewriter.RemainingWaitSeconds, Is.EqualTo(0.3f).Within(0.001f));
            Assert.That(producer.EvaluateRevealWeight(1), Is.EqualTo(1f).Within(0.001f));
            Assert.That(producer.EvaluateRevealWeight(2), Is.EqualTo(0f).Within(0.001f));

            // Finish remaining 0.3s wait + 0.05s of typing 'C': 'A' and 'B' stay at 1.0, 'C' fades from 0 -> 0.5/3.
            typewriter.Step(0.35f);
            Assert.That(typewriter.RemainingWaitSeconds, Is.EqualTo(0f).Within(0.001f));
            Assert.That(typewriter.RevealedGraphemes, Is.EqualTo(2.5f).Within(0.001f));
            Assert.That(producer.EvaluateRevealWeight(0), Is.EqualTo(1f).Within(0.001f));
            Assert.That(producer.EvaluateRevealWeight(1), Is.EqualTo(1f).Within(0.001f));
            Assert.That(producer.EvaluateRevealWeight(2), Is.EqualTo(0.5f / 3f).Within(0.001f));
        }

        [Test]
        public void Typewriter_ShortWaitAndConsecutiveWaits_KeepSmoothFadeWithoutRegression()
        {
            // Short wait (0.1s) shorter than fade duration (4 / 10 = 0.4s): no backwards jump when wait ends.
            var shortBlock = CreateTextBlock("ShortWaitFadeHost", new Vector2(400f, 120f));
            shortBlock.Text = "A<wait time=\"0.1\"/>B";
            var shortProducer = shortBlock.ProducerComponent();
            var shortWriter = shortBlock.gameObject.AddComponent<TextBlockTypewriter>();
            shortWriter.charactersPerSecond = 10f;
            shortWriter.fadeGraphemes = 4f;
            shortWriter.enablePunctuationPauses = false;
            shortWriter.Play();

            // 0.1s reveals 'A' (weight 0.25), 0.1s wait advances 'A' to 0.50, 0.05s typing advances 'A' to 0.625 and 'B' to 0.125.
            shortWriter.Step(0.25f);
            Assert.That(shortWriter.RevealedGraphemes, Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(shortProducer.EvaluateRevealWeight(0), Is.EqualTo(0.625f).Within(0.001f));
            Assert.That(shortProducer.EvaluateRevealWeight(1), Is.EqualTo(0.125f).Within(0.001f));

            // Multiple consecutive waits within fadeGraphemes: earlier settled graphemes stay at 1.0.
            var multiBlock = CreateTextBlock("MultiWaitFadeHost", new Vector2(400f, 120f));
            multiBlock.Text = "A<wait time=\"0.5\"/>B<wait time=\"0.5\"/>C";
            var multiProducer = multiBlock.ProducerComponent();
            var multiWriter = multiBlock.gameObject.AddComponent<TextBlockTypewriter>();
            multiWriter.charactersPerSecond = 10f;
            multiWriter.fadeGraphemes = 3f;
            multiWriter.enablePunctuationPauses = false;
            multiWriter.Play();

            // 0.1s ('A') + 0.5s (wait 1 settles 'A') + 0.1s ('B') + 0.1s (into wait 2).
            multiWriter.Step(0.8f);
            Assert.That(multiWriter.RevealedGraphemes, Is.EqualTo(2f).Within(0.001f));
            Assert.That(multiProducer.EvaluateRevealWeight(0), Is.EqualTo(1f).Within(0.001f));
            Assert.That(multiProducer.EvaluateRevealWeight(1), Is.EqualTo(2f / 3f).Within(0.001f));
            Assert.That(multiProducer.EvaluateRevealWeight(2), Is.EqualTo(0f).Within(0.001f));

            // Trailing wait completes immediately once the wait ends if all graphemes already finished fading.
            var tailBlock = CreateTextBlock("TailWaitFadeHost", new Vector2(400f, 120f));
            tailBlock.Text = "AB<wait time=\"0.5\"/>";
            var tailWriter = tailBlock.gameObject.AddComponent<TextBlockTypewriter>();
            tailWriter.charactersPerSecond = 10f;
            tailWriter.fadeGraphemes = 3f;
            tailWriter.enablePunctuationPauses = false;
            tailWriter.Play();

            tailWriter.Step(0.7f);
            Assert.That(tailWriter.IsCompleted, Is.True);
        }

        [Test]
        public void ProgressiveReveal_MarksPaintChangedOnly_ZeroRelayout_AndMapsMultiBlockGraphemes()
        {
            var textBlock = CreateTextBlock("RevealMetrics", new Vector2(320f, 120f));
            textBlock.Text = "<p>A\uD83D\uDE00B</p><p>漢字</p>";

            Assert.That(textBlock.TotalGraphemeCount, Is.EqualTo(5));
            Assert.That(textBlock.GetGraphemeIndexAtUtf16(0), Is.EqualTo(0));
            Assert.That(textBlock.GetGraphemeIndexAtUtf16(1), Is.EqualTo(1));
            Assert.That(textBlock.GetGraphemeIndexAtUtf16(3), Is.EqualTo(2));
            Assert.That(textBlock.GetGraphemeIndexAtUtf16(4), Is.EqualTo(3));
            Assert.That(textBlock.GetGraphemeIndexAtUtf16(5), Is.EqualTo(4));
            Assert.That(textBlock.GetGraphemeIndexAtUtf16(6), Is.EqualTo(5));

            // Verify mutating reveal properties calls MarkPaintChanged only (zeroMarkContentChanged / MarkPropertiesChanged).
            var go = TrackGameObject("PaintOnlyProducer");
            go.SetActive(false);
            var producer = go.AddComponent<TextBlockRenderTextureProducer>();
            var counterTarget = new PaintTrackingRenderTarget();
            producer.renderTargetFactory = () => counterTarget;
            producer.screenSpaceRasterization = false;
            producer.content = "Hello world";
            go.SetActive(true);
            producer.RebuildOutput(forceText: false);

            var contentBefore = counterTarget.ContentChangedCount;
            var propsBefore = counterTarget.PropertiesChangedCount;
            var paintBefore = counterTarget.PaintChangedCount;

            producer.revealGraphemes = 3.5f;
            producer.revealFadeGraphemes = 2f;
            producer.revealFadeOffsetY = 4f;

            Assert.That(counterTarget.ContentChangedCount, Is.EqualTo(contentBefore));
            Assert.That(counterTarget.PropertiesChangedCount, Is.EqualTo(propsBefore));
            Assert.That(counterTarget.PaintChangedCount, Is.GreaterThan(paintBefore));
        }

        [Test]
        public void Pagination_ExplicitPageBreakTag_AndAutomaticHeightBreaks_NavigateCleanly()
        {
            var explicitBlock = CreateTextBlock("ExplicitPages", new Vector2(300f, 120f));
            explicitBlock.ProducerComponent().textOverflow = TextOverflow.Page;
            explicitBlock.Text = "<p>Alpha</p><page/><p>Beta</p><page/><p>Gamma</p>";

            var observedChanges = new List<(int Page, int Count)>();
            explicitBlock.onPageChanged.AddListener(args => observedChanges.Add((args.CurrentPage, args.PageCount)));

            Assert.That(explicitBlock.pageCount, Is.EqualTo(3));
            Assert.That(explicitBlock.currentPage, Is.EqualTo(0));
            Assert.That(explicitBlock.GetActivePagePlainText(), Is.EqualTo("Alpha"));
            Assert.That(explicitBlock.ProducerComponent().maxScrollY, Is.EqualTo(0f));

            Assert.That(explicitBlock.PreviousPage(), Is.False);
            Assert.That(explicitBlock.NextPage(), Is.True);
            Assert.That(explicitBlock.currentPage, Is.EqualTo(1));
            Assert.That(explicitBlock.GetActivePagePlainText(), Is.EqualTo("Beta"));

            Assert.That(explicitBlock.NextPage(), Is.True);
            Assert.That(explicitBlock.currentPage, Is.EqualTo(2));
            Assert.That(explicitBlock.GetActivePagePlainText(), Is.EqualTo("Gamma"));
            Assert.That(explicitBlock.NextPage(), Is.False);
            Assert.That(observedChanges, Is.Not.Empty);
            Assert.That(observedChanges[observedChanges.Count - 1], Is.EqualTo((2, 3)));

            // Automatic height pagination in a short box: every page must contain whole lines and join losslessly.
            var autoPaged = CreateTextBlock("AutoPages", new Vector2(180f, 34f), parserId: "");
            autoPaged.ProducerComponent().textOverflow = TextOverflow.Page;
            const string fullText = "Line one text\nLine two text\nLine three text\nLine four text";
            autoPaged.Text = fullText;

            Assert.That(autoPaged.pageCount, Is.GreaterThanOrEqualTo(3));
            var reconstructed = "";
            for (var i = 0; i < autoPaged.pageCount; ++i)
            {
                var info = autoPaged.pages[i];
                Assert.That(info.PageIndex, Is.EqualTo(i));
                Assert.That(info.ContentExtent, Is.GreaterThan(0f));
                reconstructed += autoPaged.GetPagePlainText(i);
            }

            Assert.That(reconstructed, Is.EqualTo(fullText));
        }

        [Test]
        public void Pagination_VerticalRlAndVerticalLr_SplitsColumnsAndExplicitBreaksCleanly()
        {
            foreach (var mode in new[] { WritingMode.VerticalRl, WritingMode.VerticalLr })
            {
                var block = CreateTextBlock($"VerticalPages_{mode}", new Vector2(70f, 120f));
                var producer = block.ProducerComponent();
                producer.paragraphStyle = new ParagraphStyleSettings
                {
                    writingMode = mode,
                    textDirection = TextDirection.Ltr,
                    textAlign = TextAlign.Start,
                };
                producer.textStyle = new TextStyleSettings { size = 24f, locale = "ja" };
                producer.textOverflow = TextOverflow.Page;
                block.Text = "<p>天地玄黃宇宙洪荒</p><page/><p>日月盈昃辰宿列張</p>";

                Assert.That(block.pageCount, Is.GreaterThanOrEqualTo(2), $"Expected multi-page vertical layout for {mode}");
                var joined = "";
                for (var p = 0; p < block.pageCount; ++p)
                {
                    joined += block.GetPagePlainText(p);
                }

                Assert.That(joined, Is.EqualTo("天地玄黃宇宙洪荒日月盈昃辰宿列張"));
            }
        }

        [Test]
        public void LinkedFlow_MultiContainerChainWithDifferentDimensions_SlicesOverflowAndRejectsCycles()
        {
            var boxA = CreateTextBlock("BoxA", new Vector2(160f, 32f));
            var boxB = CreateTextBlock("BoxB", new Vector2(120f, 32f));
            var boxC = CreateTextBlock("BoxC", new Vector2(360f, 220f));

            boxA.ProducerComponent().textOverflow = TextOverflow.Linked;
            boxB.ProducerComponent().textOverflow = TextOverflow.Linked;
            boxC.ProducerComponent().textOverflow = TextOverflow.Clip;

            boxA.linkedTextBlock = boxB;
            boxB.linkedTextBlock = boxC;

            // Cycle rejection checks: self-cycle and 3-node cycle C -> A.
            Assert.That(boxA.ProducerComponent().WouldCreateLinkCycle(boxA.ProducerComponent()), Is.True);
            Assert.That(boxC.ProducerComponent().WouldCreateLinkCycle(boxA.ProducerComponent()), Is.True);
            boxC.linkedTextBlock = boxA;
            Assert.That(boxC.linkedTextBlock, Is.Null, "Cycle assignment C -> A must be rejected.");

            const string sourcePlain = "First line here\nSecond line here\nThird line here\nFourth line here";
            boxA.Text = "<b>First line here</b><br/><i>Second line here</i><br/><u>Third line here</u><br/>Fourth line here";
            boxA.SynchronizeLinkedFlow();

            var sliceA = boxA.GetActivePagePlainText();
            var sliceB = boxB.GetActivePagePlainText();
            var sliceC = boxC.GetActivePagePlainText();

            Assert.That(sliceA.Length, Is.GreaterThan(0));
            Assert.That(sliceB.Length, Is.GreaterThan(0));
            Assert.That(sliceC.Length, Is.GreaterThan(0));
            Assert.That(sliceA + sliceB + sliceC, Is.EqualTo(sourcePlain));

            // When all text fits inside Box A, downstream linked boxes B and C clear their overflow text.
            boxA.Text = "Fits";
            boxA.SynchronizeLinkedFlow();

            Assert.That(boxA.GetActivePagePlainText(), Is.EqualTo("Fits"));
            Assert.That(boxB.GetActivePagePlainText(), Is.Empty);
            Assert.That(boxC.GetActivePagePlainText(), Is.Empty);
        }

        [Test]
        public void LiveHotReload_StyleSheet_AndInputPromptService_RefreshTextBlockImmediately()
        {
            var sheet = TrackAsset(ScriptableObject.CreateInstance<MilestroStyleSheet>());
            sheet.SetRule(".callout", "color: #ff3366; font-weight: 700");

            InputPromptService.ActiveControlScheme = "Keyboard";
            InputPromptService.RegisterPrompt("Interact", "Keyboard",
                new InputPromptDescriptor(null, null, "[E]"));
            InputPromptService.RegisterPrompt("Interact", "Gamepad",
                new InputPromptDescriptor(null, null, "(A)"));

            var textBlock = CreateTextBlock("LiveRefreshBlock", new Vector2(320f, 100f));
            var producer = textBlock.ProducerComponent();
            producer.styleSheet = sheet;
            textBlock.Text = "<span class=\"callout\">Press </span><action name=\"Interact\"/>";

            Assert.That(textBlock.GetActivePagePlainText(), Is.EqualTo("Press [E]"));

            var settings = TextBlockRenderTargetSettingsBuilder.BuildFrom(producer);
            Assert.That(settings.StyleSheet, Is.SameAs(sheet));
            var parsedPayload = settings.ParseContent();
            Assert.That(parsedPayload.Body[0].TextStyle.Color, Is.Not.Null);

            // Switch input prompt control scheme -> PromptChanged event invalidates producer and updates text.
            InputPromptService.ActiveControlScheme = "Gamepad";
            Assert.That(textBlock.GetActivePagePlainText(), Is.EqualTo("Press (A)"));

            // Mutate stylesheet rule -> StyleSheetChanged invalidates producer content version.
            producer.TryGetContentSnapshot(out var beforeSheetEdit);
            sheet.SetRule(".callout", "color: #00cc99; text-transform: uppercase");
            Assert.That(textBlock.GetActivePagePlainText(), Is.EqualTo("PRESS (A)"));
            producer.TryGetContentSnapshot(out var afterSheetEdit);
            Assert.That(afterSheetEdit.ContentVersion, Is.Not.EqualTo(beforeSheetEdit.ContentVersion));
        }

        [Test]
        public void VerticalLayout_VerticalRlAndVerticalLr_BlockStacking_AutoHeight_WorldSpace_AndRubyUnder()
        {
            // 1. Compare VerticalRl (right-to-left) vs VerticalLr (left-to-right) block stacking in Compose.
            var rlMetrics = new[]
            {
                new ParagraphLayoutMetrics(WritingMode.VerticalRl, new Vector2(40f, 100f),
                    new Rect(0f, 0f, 40f, 100f), new Rect(0f, 0f, 40f, 100f),
                    100f, 40f, 100f, Array.Empty<ParagraphColumnMetrics>()),
                new ParagraphLayoutMetrics(WritingMode.VerticalRl, new Vector2(30f, 80f),
                    new Rect(0f, 0f, 30f, 80f), new Rect(0f, 0f, 30f, 80f),
                    80f, 30f, 80f, Array.Empty<ParagraphColumnMetrics>()),
            };
            var lrMetrics = new[]
            {
                new ParagraphLayoutMetrics(WritingMode.VerticalLr, new Vector2(40f, 100f),
                    new Rect(0f, 0f, 40f, 100f), new Rect(0f, 0f, 40f, 100f),
                    100f, 40f, 100f, Array.Empty<ParagraphColumnMetrics>()),
                new ParagraphLayoutMetrics(WritingMode.VerticalLr, new Vector2(30f, 80f),
                    new Rect(0f, 0f, 30f, 80f), new Rect(0f, 0f, 30f, 80f),
                    80f, 30f, 80f, Array.Empty<ParagraphColumnMetrics>()),
            };
            var inlineMargins = new[] { new Vector2(4f, 6f), new Vector2(8f, 10f) };
            var blockMargins = new[] { new Vector2(20f, 5f), new Vector2(7f, 11f) };

            var rlComposed = TextBlockVerticalBlockLayout.Compose(rlMetrics, 10f, inlineMargins, blockMargins);
            var lrComposed = TextBlockVerticalBlockLayout.Compose(lrMetrics, 10f, inlineMargins, blockMargins);

            // VerticalRl places block 0 to the right of block 1; VerticalLr places block 0 to the left of block 1.
            Assert.That(rlComposed.FrameOffsets[0].x, Is.GreaterThan(rlComposed.FrameOffsets[1].x));
            Assert.That(lrComposed.FrameOffsets[0].x, Is.EqualTo(5f).Within(0.01f));
            Assert.That(lrComposed.FrameOffsets[1].x, Is.EqualTo(5f + 40f + 10f + 20f).Within(0.01f));
            Assert.That(lrComposed.PhysicalSize.x, Is.EqualTo(75f + 30f + 7f).Within(0.01f));

            // 2. Auto-height vertical sizing & LayoutElement for both VerticalRl and VerticalLr.
            foreach (var mode in new[] { WritingMode.VerticalRl, WritingMode.VerticalLr })
            {
                var canvasGo = TrackGameObject($"VerticalCanvas_{mode}");
                var canvas = canvasGo.AddComponent<UnityEngine.Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                ((RectTransform)canvasGo.transform).sizeDelta = new Vector2(640f, 480f);

                var itemGo = TrackGameObject($"VerticalAuto_{mode}");
                itemGo.SetActive(false);
                itemGo.transform.SetParent(canvasGo.transform, false);
                ((RectTransform)itemGo.transform).sizeDelta = new Vector2(200f, 50f);

                var producer = itemGo.AddComponent<TextBlockRenderTextureProducer>();
                producer.richTextParserId = XmlRichTextParser.Id;
                producer.content = "天地玄黃宇宙洪荒";
                producer.paragraphStyle = new ParagraphStyleSettings
                {
                    writingMode = mode,
                    textDirection = TextDirection.Ltr,
                    textAlign = TextAlign.Start,
                };
                producer.textStyle = new TextStyleSettings { size = 24f, locale = "ja" };
                itemGo.AddComponent<TextBlock>();
                var layoutElement = itemGo.AddComponent<TextBlockLayoutElement>();
                layoutElement.widthMode = TextWidthMode.MaxContent;
                layoutElement.heightMode = TextHeightMode.Auto;
                itemGo.SetActive(true);

                var sizing = producer.ResolveSizing();
                Assert.That(sizing.PreferredHeight, Is.GreaterThan(100f), $"Expected natural column height for {mode}");
                Assert.That(sizing.PreferredWidth, Is.GreaterThan(0f), $"Expected natural column width for {mode}");
                Assert.That(layoutElement.preferredHeight, Is.EqualTo(sizing.PreferredHeight).Within(0.01f));
                Assert.That(layoutElement.preferredWidth, Is.EqualTo(sizing.PreferredWidth).Within(0.01f));

                var prepared = TextBlockVerticalLayoutSupport.PrepareRenderConfiguration(producer.CurrentSettings());
                Assert.That(prepared.Diagnostic, Is.Null);
                Assert.That(prepared.Settings.Sizing.HasValue, Is.True);
            }

            // 3. WorldSpaceTextBlock passes vertical producer validation.
            var worldGo = TrackGameObject("WorldSpaceVertical");
            worldGo.SetActive(false);
            var worldProducer = worldGo.AddComponent<TextBlockRenderTextureProducer>();
            worldProducer.paragraphStyle.writingMode = WritingMode.VerticalLr;
            worldGo.AddComponent<WorldSpaceTextBlock>();
            Assert.DoesNotThrow(() => TextBlockVerticalLayoutSupport.ValidateProducer(worldProducer));

            // 4. Dual-side ruby-position: under stays RubyPosition.Below without diagnostic degradation.
            var rubySettings = new TextBlockRenderTargetSettings(
                "<ruby style=\"ruby-position: under\">漢字<rt>かんじ</rt></ruby>",
                new Margin(),
                new ParagraphStyleSettings { writingMode = WritingMode.VerticalRl },
                new TextStyleSettings { size = 28f, locale = "ja" },
                XmlRichTextParser.Id,
                TextBlockWrapMode.Wrap,
                TextOverflow.Clip);
            var rubyPrepared = TextBlockVerticalLayoutSupport.PrepareRenderConfiguration(rubySettings);
            Assert.That(rubyPrepared.Diagnostic, Is.Null);
            Assert.That(rubyPrepared.Payload.RubyAnnotations, Has.Count.EqualTo(1));
            Assert.That(rubyPrepared.Payload.RubyAnnotations[0].Style.Position, Is.EqualTo(RubyPosition.Below));
        }

        [Test]
        public void VerticalLayout_OverlineAndDecorationStylesWithLineHeight_PrepareCleanly_AndDoNotMisblameLineHeight()
        {
            const string section25Markup =
                "<p><span style=\"text-decoration: underline solid #38bdf8\">実線</span>・" +
                "<span style=\"text-decoration: underline double #fbbf24\">二重線</span>・" +
                "<span style=\"text-decoration: underline dotted #34d399\">点線</span>・" +
                "<span style=\"text-decoration: underline dashed #a78bfa\">破線</span>・" +
                "<span style=\"text-decoration: underline wavy #f43f5e\">波線</span></p>" +
                "<p><span style=\"text-decoration: overline solid #38bdf8\">傍線（上線）</span>・" +
                "<span style=\"text-decoration-line: underline; text-decoration-style: wavy; " +
                "text-decoration-color: #f59e0b; text-decoration-thickness: 2\">太さ二倍の波線</span></p>";

            var textStyle = new TextStyleSettings
            {
                size = 28f,
                lineHeight = 1.6f,
                locale = "ja",
                decoration = TextDecoration.Overline,
                decorationStyle = TextDecorationStyle.Wavy,
                decorationColor = new Color(0.22f, 0.74f, 0.97f, 1f),
                decorationThickness = 1.5f,
            };
            var settings = new TextBlockRenderTargetSettings(
                section25Markup,
                new Margin(),
                new ParagraphStyleSettings { writingMode = WritingMode.VerticalRl },
                textStyle,
                XmlRichTextParser.Id,
                TextBlockWrapMode.Wrap,
                TextOverflow.Clip);

            var prepared = TextBlockVerticalLayoutSupport.PrepareRenderConfiguration(settings);
            Assert.That(prepared.UsesHorizontalFallback, Is.False);
            Assert.That(prepared.Diagnostic, Is.Null);
            Assert.That(prepared.Settings.TextStyle.decoration, Is.EqualTo(TextDecoration.Overline));
            Assert.That(prepared.Settings.TextStyle.decorationStyle, Is.EqualTo(TextDecorationStyle.Wavy));
            Assert.That(prepared.Settings.TextStyle.decorationThickness, Is.EqualTo(1.5f).Within(0.001f));

            var sawOverline = false;
            var sawDouble = false;
            var sawDotted = false;
            var sawDashed = false;
            var sawWavy = false;
            foreach (var segment in prepared.Payload.Body)
            {
                sawOverline |= segment.TextStyle.Overline;
                sawDouble |= segment.TextStyle.DecorationStyle == TextDecorationStyle.Double;
                sawDotted |= segment.TextStyle.DecorationStyle == TextDecorationStyle.Dotted;
                sawDashed |= segment.TextStyle.DecorationStyle == TextDecorationStyle.Dashed;
                sawWavy |= segment.TextStyle.DecorationStyle == TextDecorationStyle.Wavy;
            }

            Assert.That(sawOverline, Is.True);
            Assert.That(sawDouble, Is.True);
            Assert.That(sawDotted, Is.True);
            Assert.That(sawDashed, Is.True);
            Assert.That(sawWavy, Is.True);

            using (var section25Target = new TextBlockRenderTarget())
            {
                var section25Rebuilt = section25Target.Rebuild(
                    TextBlockRenderViewport.Invisible(new Vector2Int(320, 480), default),
                    ColorSpace.Gamma,
                    settings,
                    forceText: true,
                    logContext: null);
                Assert.That(section25Rebuilt, Is.True);
                Assert.That(section25Target.LastLayoutError, Is.Null);
            }

            // Inject an unrelated payload failure while lineHeight = 1.6f is active and verify
            // RebuildVerticalWithFallback does NOT wrap it in a bogus "lineHeight=1.6" diagnostic!
            var invalidOverride = ParagraphPayload.MakeText("天");
            invalidOverride.Blocks[0].Style.Width = new MarginValue { Value = -5f, Unit = MarginUnit.Px };
            var failingSettings = new TextBlockRenderTargetSettings(
                "天",
                new Margin(),
                new ParagraphStyleSettings { writingMode = WritingMode.VerticalRl },
                new TextStyleSettings { size = 28f, lineHeight = 1.6f, locale = "ja" },
                XmlRichTextParser.Id,
                TextBlockWrapMode.Wrap,
                TextOverflow.Clip,
                overridePayload: invalidOverride,
                overridePayloadVersion: 1);

            using var target = new TextBlockRenderTarget();
            LogAssert.Expect(LogType.Exception, new Regex("finite positive block width"));
            var rebuilt = target.Rebuild(
                TextBlockRenderViewport.Invisible(new Vector2Int(200, 200), default),
                ColorSpace.Gamma,
                failingSettings,
                forceText: true,
                logContext: null);

            Assert.That(rebuilt, Is.False);
            Assert.That(target.LastLayoutError, Is.Not.Null);
            Assert.That(target.LastLayoutError!.Message, Does.Not.Contain("lineHeight="));
        }

        [Test]
        public void OfficialShowcaseExamples_ParseAndLayoutWithoutDiagnostics_InHorizontalAndVerticalModes()
        {
            var horizontalPath = TryFindDocsExample("horizontal-example.xml");
            if (horizontalPath == null)
            {
                return;
            }

            var horizontalXml = File.ReadAllText(horizontalPath);
            var horizontalSettings = new TextBlockRenderTargetSettings(
                horizontalXml,
                new Margin(),
                new ParagraphStyleSettings
                {
                    writingMode = WritingMode.HorizontalTb,
                    paragraphSpacing = 12f,
                },
                new TextStyleSettings { size = 32f, textColor = Color.white },
                XmlRichTextParser.Id,
                TextBlockWrapMode.Wrap,
                TextOverflow.Page);

            var preparedHorizontal = TextBlockVerticalLayoutSupport.PrepareRenderConfiguration(horizontalSettings);
            Assert.That(preparedHorizontal.Diagnostic, Is.Null);
            Assert.That(preparedHorizontal.Payload.TimelineEvents.Count, Is.GreaterThanOrEqualTo(4));
            Assert.That(preparedHorizontal.Payload.UsesInputPrompts, Is.True);

            using (var horizontalTarget = new TextBlockRenderTarget())
            {
                var ok = horizontalTarget.Rebuild(
                    TextBlockRenderViewport.Invisible(new Vector2Int(1000, 800), default),
                    ColorSpace.Gamma,
                    horizontalSettings,
                    forceText: true,
                    logContext: null);
                Assert.That(ok, Is.True);
                Assert.That(horizontalTarget.LastLayoutError, Is.Null);
                Assert.That(horizontalTarget.Pages.Count, Is.GreaterThanOrEqualTo(2));
            }

            foreach (var fileName in new[] { "vertical-rl-ja-example.xml", "vertical-rl-zh-Hant-example.xml" })
            {
                var verticalPath = TryFindDocsExample(fileName);
                Assert.That(verticalPath, Is.Not.Null, $"Missing showcase file {fileName}");
                var verticalXml = File.ReadAllText(verticalPath!);

                foreach (var mode in new[] { WritingMode.VerticalRl, WritingMode.VerticalLr })
                {
                    foreach (var lineHeight in new[] { 0f, 1.6f })
                    {
                        var verticalSettings = new TextBlockRenderTargetSettings(
                            verticalXml,
                            new Margin(),
                            new ParagraphStyleSettings
                            {
                                writingMode = mode,
                                paragraphSpacing = 12f,
                            },
                            new TextStyleSettings
                            {
                                size = 32f,
                                lineHeight = lineHeight,
                                textColor = Color.white,
                            },
                            XmlRichTextParser.Id,
                            TextBlockWrapMode.Wrap,
                            TextOverflow.Page);

                        var preparedVertical =
                            TextBlockVerticalLayoutSupport.PrepareRenderConfiguration(verticalSettings);
                        Assert.That(preparedVertical.UsesHorizontalFallback, Is.False, $"{fileName} ({mode})");
                        Assert.That(preparedVertical.Diagnostic, Is.Null, $"{fileName} ({mode}, lh={lineHeight})");
                        Assert.That(preparedVertical.Payload.TateChuYokoAnnotations.Count, Is.GreaterThanOrEqualTo(8));
                        Assert.That(preparedVertical.Payload.TimelineEvents.Count, Is.GreaterThanOrEqualTo(4));

                        var hasRubyOver = false;
                        var hasRubyUnder = false;
                        foreach (var ruby in preparedVertical.Payload.RubyAnnotations)
                        {
                            hasRubyOver |= ruby.Style.Position == RubyPosition.Above;
                            hasRubyUnder |= ruby.Style.Position == RubyPosition.Below;
                        }

                        Assert.That(hasRubyOver, Is.True, $"{fileName} should demonstrate right-side (over) ruby");
                        Assert.That(hasRubyUnder, Is.True, $"{fileName} should demonstrate left-side (under) ruby");

                        using var verticalTarget = new TextBlockRenderTarget();
                        var ok = verticalTarget.Rebuild(
                            TextBlockRenderViewport.Invisible(new Vector2Int(1000, 800), default),
                            ColorSpace.Gamma,
                            verticalSettings,
                            forceText: true,
                            logContext: null);
                        Assert.That(ok, Is.True, $"{fileName} ({mode}, lh={lineHeight})");
                        Assert.That(verticalTarget.LastLayoutError, Is.Null, $"{fileName} ({mode}, lh={lineHeight})");
                        Assert.That(verticalTarget.Pages.Count, Is.GreaterThanOrEqualTo(2));
                    }
                }
            }
        }

        private static string? TryFindDocsExample(string fileName)
        {
            for (var dir = new DirectoryInfo(Application.dataPath); dir != null; dir = dir.Parent)
            {
                var candidate = System.IO.Path.Combine(dir.FullName, "docs", "examples", fileName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        private sealed class PaintTrackingRenderTarget : ITextBlockRenderTarget
        {
            public Texture? OutputTexture => null;
            public Rect OutputUvRect => new Rect(0f, 0f, 1f, 1f);
            public int OutputWidth => 0;
            public int OutputHeight => 0;
            public bool HasOutput => false;
            public bool HasPendingWork => true;
            public long OutputVersion => 0;
            public Vector2 ScrollOffset => Vector2.zero;
            public Vector2 ContentSize => Vector2.zero;
            public Vector2 ViewportSize => Vector2.zero;
            public Vector2 MaxScrollOffset => Vector2.zero;
            public TextBlockHorizontalScrollState HorizontalScrollState => default;
            public bool IsVertical => false;
            public Exception? LastLayoutError => null;

            internal int PropertiesChangedCount { get; private set; }
            internal int ContentChangedCount { get; private set; }
            internal int PaintChangedCount { get; private set; }

            public event Action<UnitySkiaRenderTextureSurface.RenderSubmissionStatus>? RenderEventCompleted;

            public void MarkPropertiesChanged() => PropertiesChangedCount++;
            public void MarkContentChanged() => ContentChangedCount++;
            public void MarkPaintChanged() => PaintChangedCount++;
            public void InvalidateFailedOutput() { }

            public bool TryHitLink(Vector2 normalizedViewportPoint, out TextBlockLinkHit hit)
            {
                hit = default;
                return false;
            }

            public bool TryGetContentSnapshot(out TextBlockContentSnapshot snapshot)
            {
                snapshot = default;
                return false;
            }

            public bool TryGetLinkGeometrySnapshot(out TextBlockLinkGeometrySnapshot snapshot, out long generation)
            {
                snapshot = default;
                generation = 0;
                return false;
            }

            public bool TryGetInlineImageGeometrySnapshot(out TextBlockLinkGeometrySnapshot snapshot)
            {
                snapshot = default;
                return false;
            }

            public bool Rebuild(TextBlockRenderViewport viewport,
                ColorSpace colorSpace,
                TextBlockRenderTargetSettings settings,
                bool forceText,
                Object? logContext)
            {
                return true;
            }

            public void Dispose() { }
        }
    }
}
