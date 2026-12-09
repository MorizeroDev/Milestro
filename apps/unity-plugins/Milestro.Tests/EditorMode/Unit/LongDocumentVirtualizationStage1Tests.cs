#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Extensions;
using Milestro.Model;
using Milestro.RichTextParser;
using Milestro.Skia.TextLayout;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Milestro.Tests
{
    public class LongDocumentVirtualizationStage1Tests
    {
        private readonly List<GameObject> createdGameObjects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (var index = createdGameObjects.Count - 1; index >= 0; --index)
            {
                var go = createdGameObjects[index];
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }
            }

            createdGameObjects.Clear();
        }

        private GameObject TrackGameObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            createdGameObjects.Add(go);
            return go;
        }

        [Test]
        public void ParagraphPayloadExtension_TwoPointerBucketing_HandlesEmptyBlocks_StraddlingAnnotations_AndMultiplePerBlock()
        {
            var payload = new ParagraphPayload();

            // Block 0: empty [0, 0)
            var b0 = payload.AddBlock(isExplicit: true, startUtf16: 0);
            b0.LengthUtf16 = 0;

            // Block 1: "AlphaBeta" [0, 9) + 1 placeholder at offset 5 => total [0, 10)
            var b1 = payload.AddBlock(isExplicit: true, startUtf16: 0);
            b1.Segments.Add(TextSegment.MakeText("AlphaBeta"));
            b1.LengthUtf16 = 10;
            payload.AddPlaceholder(new PlaceholderAnnotation(5, 24f, 18f, "p1", new TextStyleState()));

            // Block 2: empty [10, 10)
            var b2 = payload.AddBlock(isExplicit: true, startUtf16: 10);
            b2.LengthUtf16 = 0;

            // Block 3: "漢字12ABWorld" [10, 21) + 2 placeholders at 10 and 23 => total [10, 23)
            var b3 = payload.AddBlock(isExplicit: true, startUtf16: 10);
            b3.Segments.Add(TextSegment.MakeText("漢字12ABWorld"));
            b3.LengthUtf16 = 13;
            payload.AddPlaceholder(new PlaceholderAnnotation(10, 16f, 16f, "p2_lead", new TextStyleState()));
            payload.AddPlaceholder(new PlaceholderAnnotation(22, 20f, 14f, "p3_tail", new TextStyleState()));

            // Block 4: "OmegaEnd" [23, 31)
            var b4 = payload.AddBlock(isExplicit: true, startUtf16: 23);
            b4.Segments.Add(TextSegment.MakeText("OmegaEnd"));
            b4.LengthUtf16 = 8;

            // Add Ruby annotations:
            // - In Block 1: [0, 5) ("Alpha")
            // - Straddling Block 1 -> Block 3: [6, 14) -- MUST be skipped without stalling [7, 10) or Block 3/4 annotations!
            // - Later in Block 1 after straddling start: [7, 10) ("eta")
            // - In Block 3: [11, 13) ("漢字", shifted by leading placeholder at 10)
            // - In Block 4 (last block): [23, 28) ("Omega")
            var rubyStyle = new RubyStyle();
            payload.AddRuby(new RubyAnnotation(0, 5, "あるふぁ", rubyStyle));
            payload.AddRuby(new RubyAnnotation(6, 14, "straddle", rubyStyle));
            payload.AddRuby(new RubyAnnotation(7, 10, "えーた", rubyStyle));
            payload.AddRuby(new RubyAnnotation(11, 13, "かんじ", rubyStyle));
            payload.AddRuby(new RubyAnnotation(23, 28, "おめが", rubyStyle));

            // Add TCY, Orientation, NoWrap (including straddling ones before valid later ones)
            payload.AddTateChuYoko(new TateChuYokoAnnotation(8, 15, TateChuYokoSizing.Squeeze)); // straddling
            payload.AddTateChuYoko(new TateChuYokoAnnotation(13, 15, TateChuYokoSizing.Squeeze)); // "12" in Block 3

            payload.AddOrientation(new OrientationAnnotation(7, 16, VerticalTextOrientation.Upright)); // straddling
            payload.AddOrientation(new OrientationAnnotation(15, 17, VerticalTextOrientation.Upright)); // "AB" in Block 3

            payload.AddNoWrap(new NoWrapAnnotation(0, 5)); // Block 1
            payload.AddNoWrap(new NoWrapAnnotation(6, 15)); // straddling
            payload.AddNoWrap(new NoWrapAnnotation(7, 10)); // Block 1 after straddle
            payload.AddNoWrap(new NoWrapAnnotation(17, 22)); // "World" in Block 3
            payload.AddNoWrap(new NoWrapAnnotation(23, 31)); // Block 4

            // Build reference payload with ONLY the non-straddling annotations to prove 100% layout equivalence
            var cleanPayload = new ParagraphPayload();
            var cb0 = cleanPayload.AddBlock(isExplicit: true, startUtf16: 0);
            cb0.LengthUtf16 = 0;
            var cb1 = cleanPayload.AddBlock(isExplicit: true, startUtf16: 0);
            cb1.Segments.Add(TextSegment.MakeText("AlphaBeta"));
            cb1.LengthUtf16 = 10;
            cleanPayload.AddPlaceholder(new PlaceholderAnnotation(5, 24f, 18f, "p1", new TextStyleState()));
            var cb2 = cleanPayload.AddBlock(isExplicit: true, startUtf16: 10);
            cb2.LengthUtf16 = 0;
            var cb3 = cleanPayload.AddBlock(isExplicit: true, startUtf16: 10);
            cb3.Segments.Add(TextSegment.MakeText("漢字12ABWorld"));
            cb3.LengthUtf16 = 13;
            cleanPayload.AddPlaceholder(new PlaceholderAnnotation(10, 16f, 16f, "p2_lead", new TextStyleState()));
            cleanPayload.AddPlaceholder(new PlaceholderAnnotation(22, 20f, 14f, "p3_tail", new TextStyleState()));
            var cb4 = cleanPayload.AddBlock(isExplicit: true, startUtf16: 23);
            cb4.Segments.Add(TextSegment.MakeText("OmegaEnd"));
            cb4.LengthUtf16 = 8;

            cleanPayload.AddRuby(new RubyAnnotation(0, 5, "あるふぁ", rubyStyle));
            cleanPayload.AddRuby(new RubyAnnotation(7, 10, "えーた", rubyStyle));
            cleanPayload.AddRuby(new RubyAnnotation(11, 13, "かんじ", rubyStyle));
            cleanPayload.AddRuby(new RubyAnnotation(23, 28, "おめが", rubyStyle));
            cleanPayload.AddTateChuYoko(new TateChuYokoAnnotation(13, 15, TateChuYokoSizing.Squeeze));
            cleanPayload.AddOrientation(new OrientationAnnotation(15, 17, VerticalTextOrientation.Upright));
            cleanPayload.AddNoWrap(new NoWrapAnnotation(0, 5));
            cleanPayload.AddNoWrap(new NoWrapAnnotation(7, 10));
            cleanPayload.AddNoWrap(new NoWrapAnnotation(17, 22));
            cleanPayload.AddNoWrap(new NoWrapAnnotation(23, 31));

            using var baseParaStyle = new ParagraphStyleSettings
            {
                writingMode = WritingMode.VerticalRl,
            }.ToParagraphStyle(ellipsize: false);
            using var baseTextStyle = new TextStyleSettings { size = 24f, locale = "ja" }.ToTextStyle();

            var actualParagraphs = payload.ToParagraphs(baseParaStyle, baseTextStyle);
            var expectedParagraphs = cleanPayload.ToParagraphs(baseParaStyle, baseTextStyle);
            try
            {
                Assert.That(actualParagraphs, Has.Count.EqualTo(5));
                Assert.That(expectedParagraphs, Has.Count.EqualTo(5));
                for (var index = 0; index < actualParagraphs.Count; ++index)
                {
                    actualParagraphs[index].LayoutWithInlineExtent(180f);
                    expectedParagraphs[index].LayoutWithInlineExtent(180f);
                    Assert.That(actualParagraphs[index].LayoutMetrics.PhysicalSize,
                        Is.EqualTo(expectedParagraphs[index].LayoutMetrics.PhysicalSize));
                    Assert.That(actualParagraphs[index].GetGraphemeCount(),
                        Is.EqualTo(expectedParagraphs[index].GetGraphemeCount()));
                    Assert.That(actualParagraphs[index].GetRectsForPlaceholders().Count,
                        Is.EqualTo(expectedParagraphs[index].GetRectsForPlaceholders().Count));
                }

                Assert.That(actualParagraphs[0].GetGraphemeCount(), Is.Zero);
                Assert.That(actualParagraphs[1].GetRectsForPlaceholders(), Has.Count.EqualTo(1));
                Assert.That(actualParagraphs[2].GetGraphemeCount(), Is.Zero);
                Assert.That(actualParagraphs[3].GetRectsForPlaceholders(), Has.Count.EqualTo(2));
                Assert.That(actualParagraphs[4].GetRectsForPlaceholders(), Is.Empty);
            }
            finally
            {
                DisposeAll(actualParagraphs);
                DisposeAll(expectedParagraphs);
            }
        }

        [Test]
        public void ParagraphPayloadExtension_UnsortedAnnotationsFallback_AndToParagraphSeparatorShift_MatchSortedReference()
        {
            var sorted = BuildSyntheticMultiBlockPayload(unsortedAnnotations: false);
            var unsorted = BuildSyntheticMultiBlockPayload(unsortedAnnotations: true);

            using var horizParaStyle = new ParagraphStyleSettings
            {
                writingMode = WritingMode.HorizontalTb,
            }.ToParagraphStyle(ellipsize: false);
            using var vertParaStyle = new ParagraphStyleSettings
            {
                writingMode = WritingMode.VerticalRl,
            }.ToParagraphStyle(ellipsize: false);
            using var baseTextStyle = new TextStyleSettings { size = 22f, locale = "ja" }.ToTextStyle();

            // 1. Verify ToParagraphs equivalence between sorted and scrambled annotation lists
            var sortedList = sorted.ToParagraphs(vertParaStyle, baseTextStyle);
            var unsortedList = unsorted.ToParagraphs(vertParaStyle, baseTextStyle);
            try
            {
                Assert.That(unsortedList, Has.Count.EqualTo(sortedList.Count));
                for (var i = 0; i < sortedList.Count; ++i)
                {
                    sortedList[i].LayoutWithInlineExtent(160f);
                    unsortedList[i].LayoutWithInlineExtent(160f);
                    Assert.That(unsortedList[i].LayoutMetrics.PhysicalSize,
                        Is.EqualTo(sortedList[i].LayoutMetrics.PhysicalSize));
                    Assert.That(unsortedList[i].GetRectsForPlaceholders(),
                        Is.EqualTo(sortedList[i].GetRectsForPlaceholders()));
                }
            }
            finally
            {
                DisposeAll(sortedList);
                DisposeAll(unsortedList);
            }

            // 2. Verify ToParagraph single-paragraph separatorShift equivalence (including empty blocks + unsorted annotations)
            using var singleSorted = sorted.ToParagraph(horizParaStyle, baseTextStyle);
            using var singleUnsorted = unsorted.ToParagraph(horizParaStyle, baseTextStyle);
            singleSorted.Layout(240f);
            singleUnsorted.Layout(240f);

            Assert.That(singleUnsorted.Height, Is.EqualTo(singleSorted.Height).Within(0.001f));
            Assert.That(singleUnsorted.LongestLine, Is.EqualTo(singleSorted.LongestLine).Within(0.001f));
            Assert.That(singleUnsorted.GetGraphemeCount(), Is.EqualTo(singleSorted.GetGraphemeCount()));
            Assert.That(singleUnsorted.GetRectsForPlaceholders(), Is.EqualTo(singleSorted.GetRectsForPlaceholders()));
            Assert.That(unsorted.GetPlainText(), Is.EqualTo(sorted.GetPlainText()));
        }

        [Test]
        public void ParagraphPayloadExtension_5000BlocksAnd2000Annotations_BucketsInLinearTime()
        {
            const int blockCount = 5000;
            var payload = new ParagraphPayload();
            var rubyStyle = new RubyStyle();
            var utf16Cursor = 0;

            // 5,000 blocks with 2,000 total annotations distributed across Ruby (500), Placeholders (500),
            // TCY (500), and NoWrap (500).
            for (var blockIndex = 0; blockIndex < blockCount; ++blockIndex)
            {
                var block = payload.AddBlock(isExplicit: true, startUtf16: utf16Cursor);
                const string text = "漢字12BlockText";
                block.Segments.Add(TextSegment.MakeText(text));
                var hasPlaceholder = blockIndex % 10 == 0;
                if (hasPlaceholder)
                {
                    payload.AddPlaceholder(new PlaceholderAnnotation(utf16Cursor + 4, 16f, 16f, $"ph_{blockIndex}",
                        new TextStyleState()));
                }

                var blockLen = text.Length + (hasPlaceholder ? 1 : 0);
                block.LengthUtf16 = blockLen;

                if (blockIndex % 10 == 1)
                {
                    payload.AddRuby(new RubyAnnotation(utf16Cursor, utf16Cursor + 2, "かんじ", rubyStyle));
                }

                if (blockIndex % 10 == 2)
                {
                    payload.AddTateChuYoko(new TateChuYokoAnnotation(utf16Cursor + 2, utf16Cursor + 4));
                }

                if (blockIndex % 10 == 3)
                {
                    payload.AddNoWrap(new NoWrapAnnotation(utf16Cursor, utf16Cursor + blockLen));
                }

                utf16Cursor += blockLen;
            }

            Assert.That(payload.Blocks, Has.Count.EqualTo(blockCount));
            var totalAnnotations = payload.Placeholders.Count +
                                   payload.RubyAnnotations.Count +
                                   payload.TateChuYokoAnnotations.Count +
                                   payload.NoWrapAnnotations.Count;
            Assert.That(totalAnnotations, Is.EqualTo(2000));

            using var baseParaStyle = new ParagraphStyleSettings().ToParagraphStyle(ellipsize: false);
            using var baseTextStyle = new TextStyleSettings { size = 18f, locale = "ja" }.ToTextStyle();

            var stopwatch = Stopwatch.StartNew();
            var built = payload.ToParagraphs(baseParaStyle, baseTextStyle);
            var plainTexts = new List<string>(blockCount);
            var fullPlain = payload.PopulateBlockPlainTexts(plainTexts);
            stopwatch.Stop();

            try
            {
                Assert.That(built, Has.Count.EqualTo(blockCount));
                Assert.That(plainTexts, Has.Count.EqualTo(blockCount));
                Assert.That(fullPlain.Length, Is.EqualTo(utf16Cursor));
                // Linear O(B + A) native build + plain-text extraction completes well under a conservative CI ceiling.
                Assert.That(stopwatch.ElapsedMilliseconds, Is.LessThan(5000),
                    $"Expected linear O(B + A) bucketing, took {stopwatch.ElapsedMilliseconds} ms.");
            }
            finally
            {
                DisposeAll(built);
            }
        }

        [Test]
        public void TextBlockRenderTarget_5000BlockFlowDocument_BinaryCullsCommands_CachesGeometry_AndMatchesPlaceholderAndTypewriterReference()
        {
            const int blockCount = 5000;
            var payload = Build5000BlockFlowPayload(blockCount,
                out var placeholderCount,
                out var linkCount,
                out var midPlaceholderUtf16);

            Assert.That(placeholderCount, Is.EqualTo(500));
            Assert.That(linkCount, Is.EqualTo(1000));

            var settings = new TextBlockRenderTargetSettings(
                content: "override",
                margin: Margin.FixedZero(),
                paragraphStyle: new ParagraphStyleSettings
                {
                    writingMode = WritingMode.HorizontalTb,
                    paragraphSpacing = 4f,
                },
                textStyle: new TextStyleSettings { size = 20f, textColor = Color.white },
                parserName: XmlRichTextParser.Id,
                wrapMode: TextBlockWrapMode.Wrap,
                textOverflow: TextOverflow.Clip,
                overridePayload: payload,
                overridePayloadVersion: 1);

            var layoutSize = new Vector2Int(480, 100000);
            var sliceSize = new Vector2Int(480, 320);

            using var target = new TextBlockRenderTarget(allowGlyphMesh: false);

            // 1. Top slice (localStartY = 0)
            var topViewport = TextBlockRenderViewport.FlowSlice(layoutSize, sliceSize, sliceSize, default, 0f);
            Assert.That(target.TryBuildImmediatePresentationSnapshot(topViewport, settings, out var topSnapshot),
                Is.True);
            var topCommands = target.BuildRenderCommands(settings, topViewport, layoutSize, sliceSize, null,
                out var topPaintPos, out var topClipRect);

            Assert.That(topCommands.Count, Is.GreaterThan(0));
            Assert.That(topCommands.Count, Is.LessThan(64),
                $"Expected O(K_visible) culled draw commands at top slice, got {topCommands.Count}.");

            var contentHeight = target.ContentSize.y;
            Assert.That(contentHeight, Is.GreaterThan(50000f));

            // 2. Middle slice (around 50% of document height)
            var midStartY = Mathf.Floor((contentHeight - sliceSize.y) * 0.5f);
            var midViewport = TextBlockRenderViewport.FlowSlice(layoutSize, sliceSize, sliceSize, default, midStartY);
            Assert.That(target.TryBuildImmediatePresentationSnapshot(midViewport, settings, out var midSnapshot),
                Is.True);
            var midCommands = target.BuildRenderCommands(settings, midViewport, layoutSize, sliceSize, null,
                out var midPaintPos, out var midClipRect);

            Assert.That(midCommands.Count, Is.GreaterThan(0));
            Assert.That(midCommands.Count, Is.LessThan(64),
                $"Expected O(K_visible) culled draw commands at middle slice, got {midCommands.Count}.");

            // 3. Bottom slice
            var bottomStartY = Mathf.Max(0f, contentHeight - sliceSize.y);
            var bottomViewport =
                TextBlockRenderViewport.FlowSlice(layoutSize, sliceSize, sliceSize, default, bottomStartY);
            Assert.That(target.TryBuildImmediatePresentationSnapshot(bottomViewport, settings, out var bottomSnapshot),
                Is.True);
            var bottomCommands = target.BuildRenderCommands(settings, bottomViewport, layoutSize, sliceSize, null,
                out var bottomPaintPos, out var bottomClipRect);

            Assert.That(bottomCommands.Count, Is.GreaterThan(0));
            Assert.That(bottomCommands.Count, Is.LessThan(64),
                $"Expected O(K_visible) culled draw commands at bottom slice, got {bottomCommands.Count}.");

            // Verify zero per-scroll-frame Paragraph[] allocation and O(1) LinkGeometry & ElementGeometry reuse!
            Assert.That(midSnapshot.Paragraphs, Is.SameAs(topSnapshot.Paragraphs),
                "Paragraphs array must be cached once per build, not reallocated per scroll frame.");
            Assert.That(bottomSnapshot.Paragraphs, Is.SameAs(topSnapshot.Paragraphs));
            Assert.That(midSnapshot.Geometry, Is.SameAs(topSnapshot.Geometry),
                "LinkGeometry must be reused in O(1) across vertical scroll frames.");
            Assert.That(bottomSnapshot.Geometry, Is.SameAs(topSnapshot.Geometry));
            Assert.That(midSnapshot.ElementGeometry, Is.SameAs(topSnapshot.ElementGeometry),
                "ElementGeometry must be reused in O(1) across vertical scroll frames.");
            Assert.That(bottomSnapshot.ElementGeometry, Is.SameAs(topSnapshot.ElementGeometry));

            // Offscreen elements at block 0 and block 4999 remain present in midSnapshot!
            Assert.That(TryFindElementInSnapshot(midSnapshot, "elem_0", out var elem0), Is.True);
            Assert.That(elem0.HasGeometry, Is.True);
            Assert.That(TryFindElementInSnapshot(midSnapshot, "elem_4999", out var elemLast), Is.True);
            Assert.That(elemLast.HasGeometry, Is.True);
            Assert.That(elemLast.ContentRect.y, Is.GreaterThan(elem0.ContentRect.y + 50000f));

            // Verify placeholder Visible flags and narrow [VisibleStartIndex, VisibleEndIndex) window against brute-force reference!
            VerifyPlaceholdersMatchBruteForce(topSnapshot, topPaintPos, topClipRect);
            VerifyPlaceholdersMatchBruteForce(midSnapshot, midPaintPos, midClipRect);
            VerifyPlaceholdersMatchBruteForce(bottomSnapshot, bottomPaintPos, bottomClipRect);

            // Verify O(log L) link hit-testing hits a visible link in the middle slice and misses empty space
            var hitMidLink = false;
            for (var i = 0; i < midSnapshot.Geometry.Count; ++i)
            {
                var linkGeom = midSnapshot.Geometry[i];
                if (!linkGeom.HasRects)
                {
                    continue;
                }

                var rect = linkGeom.Rects[0];
                var outputCenter = rect.center * midSnapshot.FitScale + midSnapshot.PaintPosition;
                if (outputCenter.x > 2f && outputCenter.x < sliceSize.x - 2f &&
                    outputCenter.y > 2f && outputCenter.y < sliceSize.y - 2f)
                {
                    var norm = new Vector2(outputCenter.x / sliceSize.x, outputCenter.y / sliceSize.y);
                    Assert.That(midSnapshot.TryHitLink(norm, out var hitAnnotation), Is.True);
                    Assert.That(hitAnnotation.Occurrence, Is.EqualTo(linkGeom.Occurrence));
                    hitMidLink = true;
                    break;
                }
            }

            Assert.That(hitMidLink, Is.True, "Expected at least one link inside the middle viewport slice.");
            Assert.That(midSnapshot.TryHitLink(new Vector2(0.99f, 0.5f), out _), Is.False);

            // 4. Verify cached blockGraphemePrefix accuracy for TotalGraphemeCount, GetGraphemeIndexAtUtf16, and typewriter reveal at block 2500!
            var expectedTotalGraphemes = 0;
            for (var i = 0; i < midSnapshot.Paragraphs.Count; ++i)
            {
                expectedTotalGraphemes += midSnapshot.Paragraphs[i].GetGraphemeCount();
            }

            Assert.That(target.TotalGraphemeCount, Is.EqualTo(expectedTotalGraphemes));

            var midGraphemeIndex = target.GetGraphemeIndexAtUtf16(midPlaceholderUtf16);
            Assert.That(midGraphemeIndex, Is.GreaterThan(expectedTotalGraphemes / 3));
            Assert.That(midGraphemeIndex, Is.LessThan((expectedTotalGraphemes * 2) / 3));

            // Scroll directly onto block 2500's placeholder and verify revealGraphemes before vs after midGraphemeIndex
            var block2500PlaceholderIndex = 250; // block 2500 / 10
            var block2500PlaceholderRect = topSnapshot.Placeholders[block2500PlaceholderIndex].OuterRect;
            var block2500SliceStartY = Mathf.Max(0f, block2500PlaceholderRect.yMin - 40f);
            var block2500Viewport = TextBlockRenderViewport.FlowSlice(layoutSize,
                sliceSize,
                sliceSize,
                default,
                block2500SliceStartY);

            // Before revealing block 2500's placeholder:
            target.SetRevealState(midGraphemeIndex, nextRevealFadeGraphemes: 0f, nextRevealFadeOffsetY: 12f);
            Assert.That(
                target.TryBuildImmediatePresentationSnapshot(block2500Viewport, settings, out var beforeRevealSnap),
                Is.True);
            Assert.That(beforeRevealSnap.Placeholders[block2500PlaceholderIndex].Visible, Is.False,
                "Placeholder at midGraphemeIndex must not be visible when revealGraphemes == midGraphemeIndex and fade == 0.");
            var partialRevealCommands = target.BuildRenderCommands(settings,
                block2500Viewport,
                layoutSize,
                sliceSize,
                null,
                out _,
                out _);
            Assert.That(partialRevealCommands.Count, Is.GreaterThan(0));
            Assert.That(partialRevealCommands.Count, Is.LessThan(midCommands.Count),
                "Unrevealed blocks after block 2500 inside the visible slice should be skipped.");

            // After revealing block 2500's placeholder (+1 grapheme):
            target.SetRevealState(midGraphemeIndex + 1f, nextRevealFadeGraphemes: 0f, nextRevealFadeOffsetY: 12f);
            Assert.That(
                target.TryBuildImmediatePresentationSnapshot(block2500Viewport, settings, out var afterRevealSnap),
                Is.True);
            Assert.That(afterRevealSnap.Placeholders[block2500PlaceholderIndex].Visible, Is.True,
                "Placeholder at midGraphemeIndex must become visible once revealGraphemes >= midGraphemeIndex + 1.");
        }

        [Test]
        public void TextBlock_OffscreenElementGeometryAndPrefabHostVisibleWindow_WorkIn5000BlockFlowMode()
        {
            const int blockCount = 5000;
            var xmlBuilder = new System.Text.StringBuilder(blockCount * 64);
            for (var blockIndex = 0; blockIndex < blockCount; ++blockIndex)
            {
                xmlBuilder.Append("<p>");
                if (blockIndex == 0 || blockIndex == blockCount / 2 || blockIndex == blockCount - 1)
                {
                    xmlBuilder.Append("<span id=\"elem_").Append(blockIndex).Append("\">Anchor</span> ");
                }

                xmlBuilder.Append("Flow block ").Append(blockIndex);
                if (blockIndex % 10 == 0)
                {
                    xmlBuilder.Append(" <placeholder key=\"badge\" width=\"20\" height=\"18\"/>");
                }

                xmlBuilder.Append("</p>");
            }

            var canvasGo = TrackGameObject("FlowCanvas");
            var canvas = canvasGo.AddComponent<UnityEngine.Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            ((RectTransform)canvasGo.transform).sizeDelta = new Vector2(600f, 400f);

            var blockGo = TrackGameObject("FlowTextBlock");
            blockGo.transform.SetParent(canvasGo.transform, false);
            var blockRect = (RectTransform)blockGo.transform;
            blockRect.sizeDelta = new Vector2(480f, 160000f);

            var textBlock = blockGo.AddComponent<TextBlock>();
            var producer = textBlock.ProducerComponent();
            producer.screenSpaceRasterization = false;
            producer.richTextParserId = XmlRichTextParser.Id;
            textBlock.Text = xmlBuilder.ToString();

            var badgePrefabGo = TrackGameObject("BadgePrefab");
            badgePrefabGo.SetActive(false);
            var badgePrefabRect = (RectTransform)badgePrefabGo.transform;
            badgePrefabRect.sizeDelta = new Vector2(20f, 20f);

            var prefabHost = blockGo.AddComponent<TextBlockPrefabHost>();
            prefabHost.RegisterPrefab("badge", badgePrefabRect, scaleWithTextFit: true, maxPoolSize: 32);

            textBlock.SetFlowModeActive(true);
            textBlock.SetFlowVisibleRange(true, 0f, 300f, 300f);
            Canvas.ForceUpdateCanvases();
            prefabHost.RefreshBindings(force: true);

            // Offscreen elements at the very end of the document remain queryable while viewing the top slice!
            Assert.That(textBlock.TryGetElementGeometryById("elem_0", out var topElem0), Is.True);
            Assert.That(textBlock.TryGetElementGeometryById($"elem_{blockCount - 1}", out var topElemLast), Is.True);
            Assert.That(topElemLast.ContentRect.y, Is.GreaterThan(topElem0.ContentRect.y + 10000f));

            var activeBadges = new List<RectTransform>();
            Assert.That(prefabHost.TryGetActiveInstances("badge", activeBadges), Is.True);
            var topActiveCount = activeBadges.Count;
            Assert.That(topActiveCount, Is.GreaterThan(0));
            Assert.That(topActiveCount, Is.LessThan(20),
                "PrefabHost must only mount visible-window instances, not all 120 placeholders.");

            // Scroll to middle slice and verify offscreen element 0 AND last element still succeed while active pool stays O(K_visible)
            var midY = topElemLast.ContentRect.y * 0.5f;
            textBlock.SetFlowVisibleRange(true, midY, midY + 300f, 300f);
            Canvas.ForceUpdateCanvases();
            prefabHost.RefreshBindings(force: false);

            Assert.That(textBlock.TryGetElementGeometryById("elem_0", out var midElem0), Is.True);
            Assert.That(midElem0.ContentRect.y, Is.EqualTo(topElem0.ContentRect.y).Within(0.01f));
            Assert.That(textBlock.TryGetElementGeometryById($"elem_{blockCount - 1}", out _), Is.True);

            Assert.That(prefabHost.TryGetActiveInstances("badge", activeBadges), Is.True);
            Assert.That(activeBadges.Count, Is.LessThan(20));
        }

        [Test]
        public void TextBlockRenderTarget_VisualOverhangSafetyMargin_RetainsShadowAndOutlineOverhangingSliceBoundary()
        {
            var payload = new ParagraphPayload();
            var utf16 = 0;
            for (var index = 0; index < 80; ++index)
            {
                var block = payload.AddBlock(isExplicit: true, startUtf16: utf16);
                var text = $"Line block number {index}";
                var style = new TextStyleState();
                if (index == 10)
                {
                    // Large downward drop shadow (offsetY = 90px, blurSigma = 12px => > 130px overhang below block 10!)
                    style.Shadows = new List<TextShadowDescription>
                    {
                        new TextShadowDescription(new Color32(0, 0, 0, 255), new Vector2(0f, 90f), 12.0),
                    };
                    style.OutlineWidth = 10f;
                }

                block.Segments.Add(TextSegment.MakeText(style, text));
                block.LengthUtf16 = text.Length;
                utf16 += text.Length;
            }

            var settings = new TextBlockRenderTargetSettings(
                content: "override",
                margin: Margin.FixedZero(),
                paragraphStyle: new ParagraphStyleSettings
                {
                    writingMode = WritingMode.HorizontalTb,
                    paragraphSpacing = 8f,
                },
                textStyle: new TextStyleSettings { size = 24f },
                parserName: XmlRichTextParser.Id,
                wrapMode: TextBlockWrapMode.Wrap,
                textOverflow: TextOverflow.Clip,
                overridePayload: payload,
                overridePayloadVersion: 1);

            var layoutSize = new Vector2Int(400, 10000);
            var sliceSize = new Vector2Int(400, 240);
            using var target = new TextBlockRenderTarget(allowGlyphMesh: false);

            var initViewport = TextBlockRenderViewport.FlowSlice(layoutSize, sliceSize, sliceSize, default, 0f);
            Assert.That(target.TryBuildImmediatePresentationSnapshot(initViewport, settings, out var snap), Is.True);

            // Position slice start 80px BELOW block 10's bottom: block 10's body is above clipRect.yMin,
            // but its 90px+blur shadow overhangs INTO the visible slice and MUST NOT be culled!
            Assert.That(target.TryGetTextQuerySnapshot(out var querySnapshot), Is.True);
            var block10Bottom = querySnapshot.BlockOffsets[10].y + querySnapshot.Paragraphs[10].Height;
            var sliceStartJustBelowBlock10 = block10Bottom + 80f;

            var overhangViewport = TextBlockRenderViewport.FlowSlice(layoutSize,
                sliceSize,
                sliceSize,
                default,
                sliceStartJustBelowBlock10);
            var commands = target.BuildRenderCommands(settings,
                overhangViewport,
                layoutSize,
                sliceSize,
                null,
                out _,
                out _);

            var block10Ptr = snap.Paragraphs[10].NativePtr;
            var includesBlock10 = false;
            for (var i = 0; i < commands.Commands.Count; ++i)
            {
                if (commands.Commands[i].Resource == block10Ptr)
                {
                    includesBlock10 = true;
                    break;
                }
            }

            Assert.That(includesBlock10, Is.True,
                "Block 10's overhanging drop shadow reaches into the visible slice and must not be prematurely culled.");
            Assert.That(commands.Count, Is.LessThan(40),
                "Culling must still remain bounded while preserving overhanging shadow blocks.");
        }

        private static void VerifyPlaceholdersMatchBruteForce(TextBlockLinkGeometrySnapshot snapshot,
            Vector2 paintPosition,
            Rect clipRect)
        {
            var placeholders = snapshot.Placeholders;
            Assert.That(placeholders, Is.InstanceOf<TextBlockPlaceholderGeometryList>());
            var windowed = (TextBlockPlaceholderGeometryList)placeholders;
            var windowSpan = windowed.VisibleEndIndex - windowed.VisibleStartIndex;
            Assert.That(windowSpan, Is.GreaterThan(0));
            Assert.That(windowSpan, Is.LessThan(20),
                $"Expected narrow O(K_visible) placeholder window, got [{windowed.VisibleStartIndex}, {windowed.VisibleEndIndex}).");

            var visibleCount = 0;
            for (var index = 0; index < placeholders.Count; ++index)
            {
                var item = placeholders[index];
                var outputOuter = new Rect(item.OuterRect.position * snapshot.FitScale + paintPosition,
                    item.OuterRect.size * snapshot.FitScale);
                var expectedVisible = OverlapsPositive(outputOuter, clipRect);
                if (item.Presentation != null)
                {
                    expectedVisible &= item.Presentation.Visible;
                }

                Assert.That(item.Visible, Is.EqualTo(expectedVisible),
                    $"Placeholder {index} Visible mismatch at paintPosition={paintPosition}.");
                if (item.Visible)
                {
                    Assert.That(index, Is.GreaterThanOrEqualTo(windowed.VisibleStartIndex));
                    Assert.That(index, Is.LessThan(windowed.VisibleEndIndex));
                    ++visibleCount;
                }
            }

            Assert.That(visibleCount, Is.GreaterThan(0));
        }

        private static bool OverlapsPositive(Rect left, Rect right)
        {
            var xMin = Mathf.Max(left.xMin, right.xMin);
            var yMin = Mathf.Max(left.yMin, right.yMin);
            var xMax = Mathf.Min(left.xMax, right.xMax);
            var yMax = Mathf.Min(left.yMax, right.yMax);
            return xMax > xMin && yMax > yMin;
        }

        private static bool TryFindElementInSnapshot(TextBlockLinkGeometrySnapshot snapshot,
            string id,
            out Milestro.Components.Internal.TextBlockElementGeometry elementGeometry)
        {
            for (var index = 0; index < snapshot.Elements.Count; ++index)
            {
                var element = snapshot.Elements[index];
                if (string.Equals(element.Id, id, StringComparison.Ordinal) &&
                    snapshot.TryGetElementGeometry(element.Occurrence, out elementGeometry))
                {
                    return true;
                }
            }

            elementGeometry = default;
            return false;
        }

        private static ParagraphPayload Build5000BlockFlowPayload(int blockCount,
            out int placeholderCount,
            out int linkCount,
            out int midPlaceholderUtf16)
        {
            var payload = new ParagraphPayload();
            var utf16 = 0;
            placeholderCount = 0;
            linkCount = 0;
            midPlaceholderUtf16 = 0;

            for (var blockIndex = 0; blockIndex < blockCount; ++blockIndex)
            {
                var block = payload.AddBlock(isExplicit: true, startUtf16: utf16);
                var text = $"Paragraph {blockIndex:D4} sample flow text line";
                block.Segments.Add(TextSegment.MakeText(text));

                var hasPlaceholder = blockIndex % 10 == 0;
                if (hasPlaceholder)
                {
                    var phOffset = utf16 + 10;
                    payload.AddPlaceholder(new PlaceholderAnnotation(phOffset, 20f, 18f, "badge",
                        new TextStyleState()));
                    if (blockIndex == blockCount / 2)
                    {
                        midPlaceholderUtf16 = phOffset;
                    }

                    ++placeholderCount;
                }

                var blockLen = text.Length + (hasPlaceholder ? 1 : 0);
                block.LengthUtf16 = blockLen;

                if (blockIndex % 5 == 0)
                {
                    payload.AddLink(new LinkAnnotation($"https://example.test/{blockIndex}",
                        $"link_{blockIndex}",
                        utf16,
                        utf16 + 9,
                        linkCount));
                    ++linkCount;
                }

                if (blockIndex == 0 || blockIndex == blockCount / 2 || blockIndex == blockCount - 1)
                {
                    var elemOcc = payload.BeginElement($"elem_{blockIndex}", utf16);
                    payload.EndElement(elemOcc, utf16 + 9, blockIndex);
                }

                utf16 += blockLen;
            }

            return payload;
        }

        private static ParagraphPayload BuildSyntheticMultiBlockPayload(bool unsortedAnnotations)
        {
            var payload = new ParagraphPayload();

            // Block 0: empty [0, 0)
            var b0 = payload.AddBlock(isExplicit: true, startUtf16: 0);
            b0.LengthUtf16 = 0;

            // Block 1: "漢字12Alpha" + placeholder at 4 => [0, 10)
            var b1 = payload.AddBlock(isExplicit: true, startUtf16: 0);
            b1.Segments.Add(TextSegment.MakeText("漢字12Alpha"));
            b1.LengthUtf16 = 10;

            // Block 2: "東京99Beta" + placeholders at 12 and 19 => [10, 20)
            var b2 = payload.AddBlock(isExplicit: true, startUtf16: 10);
            b2.Segments.Add(TextSegment.MakeText("東京99Beta"));
            b2.LengthUtf16 = 10;

            var rubyStyle = new RubyStyle();
            var ph1 = new PlaceholderAnnotation(4, 18f, 16f, "k1", new TextStyleState());
            var ph2 = new PlaceholderAnnotation(12, 20f, 16f, "k2", new TextStyleState());
            var ph3 = new PlaceholderAnnotation(19, 14f, 14f, "k3", new TextStyleState());

            var r1 = new RubyAnnotation(0, 2, "かんじ", rubyStyle);
            var r2 = new RubyAnnotation(10, 12, "とうきょう", rubyStyle);

            var t1 = new TateChuYokoAnnotation(2, 4, TateChuYokoSizing.Squeeze);
            var t2 = new TateChuYokoAnnotation(13, 15, TateChuYokoSizing.Grow);

            var o1 = new OrientationAnnotation(5, 10, VerticalTextOrientation.Upright);
            var o2 = new OrientationAnnotation(15, 19, VerticalTextOrientation.Sideways);

            var nw1 = new NoWrapAnnotation(0, 10);
            var nw2 = new NoWrapAnnotation(10, 20);

            if (!unsortedAnnotations)
            {
                payload.AddPlaceholder(ph1);
                payload.AddPlaceholder(ph2);
                payload.AddPlaceholder(ph3);
                payload.AddRuby(r1);
                payload.AddRuby(r2);
                payload.AddTateChuYoko(t1);
                payload.AddTateChuYoko(t2);
                payload.AddOrientation(o1);
                payload.AddOrientation(o2);
                payload.AddNoWrap(nw1);
                payload.AddNoWrap(nw2);
            }
            else
            {
                payload.AddPlaceholder(ph3);
                payload.AddPlaceholder(ph1);
                payload.AddPlaceholder(ph2);
                payload.AddRuby(r2);
                payload.AddRuby(r1);
                payload.AddTateChuYoko(t2);
                payload.AddTateChuYoko(t1);
                payload.AddOrientation(o2);
                payload.AddOrientation(o1);
                payload.AddNoWrap(nw2);
                payload.AddNoWrap(nw1);
            }

            return payload;
        }

        private static void DisposeAll(List<Paragraph> paragraphs)
        {
            for (var index = 0; index < paragraphs.Count; ++index)
            {
                paragraphs[index].Dispose();
            }
        }
    }
}
