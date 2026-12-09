#nullable enable
using System;
using System.Collections;
using System.Reflection;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Configuration;
using Milestro.Model;
using Milestro.RichTextParser;
using Milestro.Skia;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Canvas = UnityEngine.Canvas;
using Object = UnityEngine.Object;

namespace Milestro.Tests
{
    public sealed class RenderProducerLifecycleTests
    {
        private RenderSurfaceConfiguration previousConfiguration;
        private bool previousFreshness;

        [SetUp]
        public void SetUp()
        {
            previousConfiguration = MilestroConfiguration.Configuration.RenderSurface;
            previousFreshness = TextPipelineDiagnostics.FreshnessEnabled;
        }

        [TearDown]
        public void TearDown()
        {
            MilestroConfiguration.Configuration.RenderSurface = previousConfiguration;
            TextPipelineDiagnostics.FreshnessEnabled = previousFreshness;
        }

        [Test]
        public void ProducersInheritUIBehaviourAndDeclareExecuteAlways()
        {
            Assert.That(typeof(UIBehaviour).IsAssignableFrom(typeof(RenderTextureProducer)), Is.True);
            Assert.That(typeof(UIBehaviour).IsAssignableFrom(typeof(TextBlockRenderTextureProducer)), Is.True);
            Assert.That(typeof(UIBehaviour).IsAssignableFrom(typeof(TextLabelRenderTextureProducer)), Is.True);
            Assert.That(typeof(UIBehaviour).IsAssignableFrom(typeof(TextBlockLayoutElement)), Is.True);
            Assert.That(typeof(UIBehaviour).IsAssignableFrom(typeof(TextLabel)), Is.True);

            Assert.That(Attribute.IsDefined(typeof(TextBlockRenderTextureProducer), typeof(ExecuteAlways)), Is.True);
            Assert.That(Attribute.IsDefined(typeof(TextLabelRenderTextureProducer), typeof(ExecuteAlways)), Is.True);
            Assert.That(Attribute.IsDefined(typeof(TextBlockLayoutElement), typeof(ExecuteAlways)), Is.True);

            Assert.That(typeof(TextBlockRenderTextureProducer).GetField("canvasLookupRetryFrame",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public), Is.Null);
            Assert.That(typeof(TextLabelRenderTextureProducer).GetField("canvasLookupRetryFrame",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public), Is.Null);
        }

        [Test]
        public void DescendantProducersResolveCanvasImmediatelyWhenOuterPanelIsReparented()
        {
            MilestroConfiguration.Configuration.RenderSurface = new RenderSurfaceConfiguration
            {
                EnableTextGlyphMesh = true
            };

            var panel = new GameObject("Unparented Panel", typeof(RectTransform));
            var oldScrollObject = new GameObject("Old Scroll Holder", typeof(RectTransform), typeof(ScrollRect));
            var canvasObject = new GameObject("Target Canvas", typeof(RectTransform), typeof(Canvas), typeof(ScrollRect));
            try
            {
                ((RectTransform)panel.transform).sizeDelta = new Vector2(400f, 200f);
                var oldScrollRect = oldScrollObject.GetComponent<ScrollRect>();
                var canvas = canvasObject.GetComponent<Canvas>();
                var newScrollRect = canvasObject.GetComponent<ScrollRect>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(800f, 600f);

                var blockObject = new GameObject("Child TextBlock", typeof(RectTransform));
                blockObject.transform.SetParent(panel.transform, false);
                ((RectTransform)blockObject.transform).sizeDelta = new Vector2(240f, 80f);
                var textBlock = blockObject.AddComponent<TextBlock>();
                var blockProducer = blockObject.GetComponent<TextBlockRenderTextureProducer>();
                blockProducer.screenSpaceRasterization = true;
                textBlock.Text = "Descendant block";

                var flowBlockObject = new GameObject("Child Layout TextBlock", typeof(RectTransform));
                flowBlockObject.transform.SetParent(panel.transform, false);
                ((RectTransform)flowBlockObject.transform).sizeDelta = new Vector2(240f, 80f);
                flowBlockObject.AddComponent<TextBlock>();
                var blockLayout = flowBlockObject.AddComponent<TextBlockLayoutElement>();

                var labelObject = new GameObject("Child TextLabel", typeof(RectTransform), typeof(RawImage));
                labelObject.layer = 5;
                labelObject.transform.SetParent(panel.transform, false);
                ((RectTransform)labelObject.transform).sizeDelta = new Vector2(240f, 60f);
                var textLabel = labelObject.AddComponent<TextLabel>();
                var labelProducer = labelObject.GetComponent<TextLabelRenderTextureProducer>();
                labelProducer.screenSpaceRasterization = true;
                textLabel.Configure("Descendant label", 20f, TextLabelHorizontalAlign.Left, Color.white);

                // Populate scrollRectCache under a non-Canvas ScrollRect hierarchy; reparenting panel
                // invokes OnTransformParentChanged on panel only, not on flowBlockObject.
                panel.transform.SetParent(oldScrollObject.transform, false);
                typeof(TextBlockLayoutElement).GetMethod("ScrollRectComponent",
                    BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(blockLayout, null);
                Assert.That(GetField<ScrollRect>(blockLayout, "scrollRectCache"), Is.SameAs(oldScrollRect));

                // Trigger initial lookup while outside any Canvas so negative cache
                // (canvasLookupAttempted = true, canvasCache = null) is populated on both descendant producers.
                blockProducer.RebuildOutput(forceText: true);
                labelProducer.RebuildOutput(forceStyle: true);

                Assert.That(GetField<bool>(blockProducer, "canvasLookupAttempted"), Is.True);
                Assert.That(GetField<Canvas>(blockProducer, "canvasCache"), Is.Null);
                Assert.That(GetField<bool>(blockProducer, "rasterContextValid"), Is.False);
                Assert.That(blockProducer.HasOutput, Is.False);

                Assert.That(GetField<bool>(labelProducer, "canvasLookupAttempted"), Is.True);
                Assert.That(GetField<Canvas>(labelProducer, "canvasCache"), Is.Null);
                Assert.That(GetField<bool>(labelProducer, "rasterContextValid"), Is.False);

                var frameBeforeReparent = Time.frameCount;

                // Reparent the outer panel under Canvas; children do NOT receive OnTransformParentChanged,
                // so OnCanvasHierarchyChanged must invalidate their negative caches immediately.
                panel.transform.SetParent(canvasObject.transform, false);

                Assert.That(Time.frameCount, Is.EqualTo(frameBeforeReparent));
                Assert.That(GetField<bool>(blockProducer, "canvasLookupAttempted"), Is.False,
                    "OnCanvasHierarchyChanged must clear negative canvas lookup cache on descendant TextBlock producer.");
                Assert.That(GetField<bool>(labelProducer, "canvasLookupAttempted"), Is.False,
                    "OnCanvasHierarchyChanged must clear negative canvas lookup cache on descendant TextLabel producer.");
                Assert.That(GetField<ScrollRect>(blockLayout, "scrollRectCache"), Is.SameAs(newScrollRect),
                    "OnCanvasHierarchyChanged must drop stale ScrollRect cache and resolve the new hierarchy ScrollRect.");

                var resolvedScroll = (ScrollRect?)typeof(TextBlockLayoutElement).GetMethod("ScrollRectComponent",
                    BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(blockLayout, null);
                Assert.That(resolvedScroll, Is.SameAs(newScrollRect));

                Canvas.ForceUpdateCanvases();

                Assert.That(Time.frameCount, Is.EqualTo(frameBeforeReparent));
                Assert.That(GetField<Canvas>(blockProducer, "canvasCache"), Is.SameAs(canvas));
                Assert.That(GetField<bool>(blockProducer, "rasterContextValid"), Is.True);
                Assert.That(blockProducer.HasOutput, Is.True);

                Assert.That(GetField<Canvas>(labelProducer, "canvasCache"), Is.SameAs(canvas));
                Assert.That(GetField<bool>(labelProducer, "rasterContextValid"), Is.True);
                Assert.That(labelProducer.HasOutput, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(panel);
                Object.DestroyImmediate(oldScrollObject);
                Object.DestroyImmediate(canvasObject);
            }
        }

        [Test]
        public void InactiveMutationAvoidsEagerRenderTargetAndOnDestroyCleansLazyInactiveAllocations()
        {
            TextPipelineDiagnostics.FreshnessEnabled = false;
            var root = new GameObject("Inactive Lifecycle Test", typeof(RectTransform));
            root.SetActive(false);
            TrackingRenderTarget? createdTarget = null;
            try
            {
                ((RectTransform)root.transform).sizeDelta = new Vector2(200f, 80f);
                var producer = root.AddComponent<TextBlockRenderTextureProducer>();
                producer.renderTargetFactory = () =>
                {
                    createdTarget = new TrackingRenderTarget();
                    return createdTarget;
                };
                producer.screenSpaceRasterization = false;

                // Modifying properties/content/paint before activation when FreshnessEnabled is false
                // must not eagerly instantiate RenderTarget.
                producer.content = "Before enable";
                producer.wrapMode = TextBlockWrapMode.NoWrap;
                producer.scrollY = 10f;
                Assert.That(createdTarget, Is.Null);
                Assert.That(GetField<object>(producer, "renderTarget"), Is.Null);

                // Activate once so Unity registers Awake/OnEnable; OnEnable must defer preparation
                // until Canvas update, then deactivate so OnDisable disposes the created target.
                root.SetActive(true);
                Assert.That(createdTarget, Is.Null,
                    "OnEnable must defer preparation instead of eagerly instantiating RenderTarget.");
                Assert.That(GetField<object>(producer, "renderTarget"), Is.Null);

                Canvas.ForceUpdateCanvases();
                Assert.That(createdTarget, Is.Not.Null);
                var firstTarget = createdTarget!;
                Assert.That(firstTarget.Disposed, Is.False);

                root.SetActive(false);
                Assert.That(firstTarget.Disposed, Is.True);
                Assert.That(GetField<object>(producer, "renderTarget"), Is.Null);
                Assert.That(GetField<object>(producer, "intrinsicMeasurement"), Is.Null);

                // Lazily allocate measurement and RenderTarget while inactive (OnDisable will not run again).
                createdTarget = null;
                producer.Measure(24f, 200f);
                Assert.That(GetField<object>(producer, "intrinsicMeasurement"), Is.Not.Null);

                TextPipelineDiagnostics.FreshnessEnabled = true;
                producer.content = "Allocated while inactive";
                Assert.That(createdTarget, Is.Not.Null);
                var lazyInactiveTarget = createdTarget!;
                Assert.That(lazyInactiveTarget.Disposed, Is.False);

                // Destroy while still inactive: OnDestroy must dispose both RenderTarget and measurements.
                Object.DestroyImmediate(root);
                root = null!;

                Assert.That(lazyInactiveTarget.Disposed, Is.True);
            }
            finally
            {
                if (root != null)
                {
                    Object.DestroyImmediate(root);
                }
            }
        }

        [UnityTest]
        public IEnumerator EditModePrefabLike10xCreateRenderDestroyReleasesAtlasPagesAndBudget()
        {
            MilestroConfiguration.Configuration.RenderSurface = new RenderSurfaceConfiguration
            {
                EnableAtlas = true,
                AtlasPageSize = 256,
                EnableTextGlyphMesh = false
            };

            yield return DrainRenderEvents();
            var baselineBudget = UnitySkiaRenderTextureSurface.BudgetLedger.Snapshot();
            var baselinePages = RenderTextureAtlas.PageCount;

            for (var iteration = 0; iteration < 10; ++iteration)
            {
                var stageRoot = new GameObject($"PrefabStage_{iteration}", typeof(RectTransform), typeof(Canvas));
                var canvas = stageRoot.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)stageRoot.transform).sizeDelta = new Vector2(800f, 600f);

                var blockObject = new GameObject("Stage TextBlock", typeof(RectTransform));
                blockObject.transform.SetParent(stageRoot.transform, false);
                ((RectTransform)blockObject.transform).sizeDelta = new Vector2(200f, 60f);
                var textBlock = blockObject.AddComponent<TextBlock>();
                blockObject.AddComponent<TextBlockLayoutElement>();
                textBlock.Text = $"Prefab iteration {iteration}";
                blockObject.GetComponent<TextBlockRenderTextureProducer>().RebuildOutput(forceText: true);

                var labelObject = new GameObject("Stage TextLabel", typeof(RectTransform), typeof(RawImage));
                labelObject.layer = 5;
                labelObject.transform.SetParent(stageRoot.transform, false);
                ((RectTransform)labelObject.transform).sizeDelta = new Vector2(200f, 40f);
                var textLabel = labelObject.AddComponent<TextLabel>();
                textLabel.Configure($"Label {iteration}", 20f, TextLabelHorizontalAlign.Left, Color.white);
                labelObject.GetComponent<TextLabelRenderTextureProducer>().RebuildOutput(forceStyle: true);

                Assert.That(RenderTextureAtlas.PageCount, Is.GreaterThan(baselinePages),
                    $"Iteration {iteration} must allocate at least one RenderTextureAtlas page.");
                Assert.That(UnitySkiaRenderTextureSurface.BudgetLedger.Snapshot().CommittedBytes,
                    Is.GreaterThan(baselineBudget.CommittedBytes),
                    $"Iteration {iteration} must record committed bytes in SharedBudgetLedger.");

                RenderTextureAtlas.Flush();
                Object.DestroyImmediate(stageRoot);
                yield return DrainRenderEvents();
            }

            var finalBudget = UnitySkiaRenderTextureSurface.BudgetLedger.Snapshot();
            Assert.That(RenderTextureAtlas.PageCount, Is.EqualTo(baselinePages),
                "All RenderTextureAtlas pages allocated during 10x EditMode teardown cycles must be released.");
            Assert.That(finalBudget.CommittedBytes, Is.EqualTo(baselineBudget.CommittedBytes),
                "SharedBudgetLedger CommittedBytes must return strictly to baseline after 10x EditMode cycles.");
            Assert.That(finalBudget.ReservedBytes, Is.EqualTo(baselineBudget.ReservedBytes),
                "SharedBudgetLedger ReservedBytes must return strictly to baseline after 10x EditMode cycles.");
        }

        [UnityTest]
        public IEnumerator SubsystemRegistrationResetsStaticAtlasEpochCacheAndSurfacePump()
        {
            AssertHasSubsystemRegistrationReset(typeof(RenderTextureAtlas));
            AssertHasSubsystemRegistrationReset(typeof(ManagedRenderTextureSurface));
            AssertHasSubsystemRegistrationReset(typeof(UnityAutoRenderTextureSurface));
            AssertHasSubsystemRegistrationReset(typeof(UnitySkiaRenderTextureSurface));

            MilestroConfiguration.Configuration.RenderSurface = new RenderSurfaceConfiguration
            {
                EnableAtlas = true,
                AtlasPageSize = 128,
                EnableTextGlyphMesh = false
            };

            yield return DrainRenderEvents();

            var surface = new ManagedRenderTextureSurface();
            try
            {
                Assert.That(surface.EnsureExact(new Vector2Int(32, 32), ColorSpace.Gamma, out _), Is.True);
                Assert.That(surface.TrySubmit(new UnitySkiaRenderCommandList()), Is.True);
                RenderTextureAtlas.Flush();
                _ = UnityAutoRenderTextureSurface.ReadCurrentDeviceEpoch();

                Assert.That(RenderTextureAtlas.PageCount, Is.GreaterThan(0));
                Assert.That(RenderTextureAtlas.SubmissionCount, Is.GreaterThan(0));
                Assert.That(UnitySkiaRenderTextureSurface.BudgetLedger.Snapshot().CommittedBytes, Is.GreaterThan(0));
                Assert.That(GetStaticField<int>(typeof(UnityAutoRenderTextureSurface), "cachedDeviceEpochFrame"),
                    Is.Not.EqualTo(int.MinValue));

                yield return DrainRenderEvents();

                InvokeSubsystemRegistrationReset(typeof(RenderTextureAtlas));
                InvokeSubsystemRegistrationReset(typeof(ManagedRenderTextureSurface));
                InvokeSubsystemRegistrationReset(typeof(UnityAutoRenderTextureSurface));
                InvokeSubsystemRegistrationReset(typeof(UnitySkiaRenderTextureSurface));

                Assert.That(RenderTextureAtlas.PageCount, Is.Zero);
                Assert.That(RenderTextureAtlas.SubmissionCount, Is.Zero);
                var snapshot = UnitySkiaRenderTextureSurface.BudgetLedger.Snapshot();
                Assert.That(snapshot.CommittedBytes, Is.Zero);
                Assert.That(snapshot.ReservedBytes, Is.Zero);
                Assert.That(GetStaticField<ulong>(typeof(UnityAutoRenderTextureSurface), "cachedDeviceEpoch"), Is.Zero);
                Assert.That(GetStaticField<int>(typeof(UnityAutoRenderTextureSurface), "cachedDeviceEpochFrame"),
                    Is.EqualTo(int.MinValue));
                Assert.That(GetStaticField<object?>(typeof(UnitySkiaRenderTextureSurface), "lifetimePump"), Is.Null);
#if UNITY_EDITOR
                Assert.That(GetStaticField<bool>(typeof(UnitySkiaRenderTextureSurface), "editorLifetimePumpRegistered"),
                    Is.False);
#endif
            }
            finally
            {
                surface.Dispose();
            }

            yield return DrainRenderEvents();
        }

        [Test]
        public void DynamicSiblingLayoutElementAdditionAndRemovalStaysSynchronizedWithProducerCache()
        {
            var canvasObject = new GameObject("CacheSyncCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                var blockObject = new GameObject("CacheSyncBlock", typeof(RectTransform));
                blockObject.transform.SetParent(canvasObject.transform, false);
                ((RectTransform)blockObject.transform).sizeDelta = new Vector2(200f, 60f);

                var textBlock = blockObject.AddComponent<TextBlock>();
                var producer = blockObject.GetComponent<TextBlockRenderTextureProducer>();
                textBlock.Text = "Dynamic sibling cache test";
                _ = producer.ResolveSizing();

                Assert.That(GetField<bool>(producer, "layoutElementLookupAttempted"), Is.True);
                Assert.That(GetField<TextBlockLayoutElement>(producer, "layoutElementCache"), Is.Null);

                var layout = blockObject.AddComponent<TextBlockLayoutElement>();
                layout.widthMode = TextWidthMode.MaxContent;
                layout.heightMode = TextHeightMode.Auto;

                Assert.That(GetField<TextBlockLayoutElement>(producer, "layoutElementCache"), Is.SameAs(layout));
                Assert.That(GetField<TextBlockRenderTextureProducer>(layout, "producerCache"), Is.SameAs(producer));
                Assert.That(producer.ResolveSizing().PreferredWidth, Is.GreaterThan(0f));

                Object.DestroyImmediate(layout);

                Assert.That(GetField<TextBlockLayoutElement>(producer, "layoutElementCache"), Is.Null);
                Assert.That(GetField<bool>(producer, "layoutElementLookupAttempted"), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
            }
        }

        [Test]
        public void UnparentedPanelPrefabInstantiateReparentAndAssignTextPreparesOnlyFinalTextOnceOnFirstFrame()
        {
            var previousDiagnostics = TextPipelineDiagnostics.Enabled;
            MilestroConfiguration.Configuration.RenderSurface = new RenderSurfaceConfiguration
            {
                EnableAtlas = true,
                AtlasPageSize = 512,
                EnableTextGlyphMesh = false
            };

            var prefabTemplate = new GameObject("UnparentedPanelPrefabTemplate", typeof(RectTransform));
            prefabTemplate.SetActive(false);
            var canvasObject = new GameObject("Gate3Canvas", typeof(RectTransform), typeof(Canvas));
            GameObject? instance = null;
            try
            {
                var canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(800f, 600f);
                ((RectTransform)prefabTemplate.transform).sizeDelta = new Vector2(400f, 200f);

                var templateBlockObject = new GameObject("PrefabBlock", typeof(RectTransform));
                templateBlockObject.transform.SetParent(prefabTemplate.transform, false);
                ((RectTransform)templateBlockObject.transform).sizeDelta = new Vector2(280f, 80f);
                var templateBlock = templateBlockObject.AddComponent<TextBlock>();
                templateBlock.Text = "PREFAB_PLACEHOLDER_BLOCK";

                var templateLabelObject = new GameObject("PrefabLabel", typeof(RectTransform), typeof(RawImage));
                templateLabelObject.layer = 5;
                templateLabelObject.transform.SetParent(prefabTemplate.transform, false);
                ((RectTransform)templateLabelObject.transform).sizeDelta = new Vector2(280f, 48f);
                var templateLabel = templateLabelObject.AddComponent<TextLabel>();
                templateLabel.Configure("PREFAB_PLACEHOLDER_LABEL",
                    20f,
                    TextLabelHorizontalAlign.Left,
                    Color.white);

                // Drain any pending scheduler items from unrelated objects before capturing baseline.
                Canvas.ForceUpdateCanvases();
                RenderTextureAtlas.Flush();
                GL.Flush();
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();

                TextPipelineDiagnostics.Enabled = true;
                var beforeInstantiate = TextPipelineDiagnostics.Capture();
                var frameAtSpawn = Time.frameCount;

                // 1. Instantiate unparented panel and activate it outside any Canvas (both OnEnable run unparented).
                instance = Object.Instantiate(prefabTemplate);
                instance.SetActive(true);

                // 2. Reparent outer panel under Canvas (OnCanvasHierarchyChanged runs on descendants)
                //    and assign real dynamic text in the same frame before Canvas.ForceUpdateCanvases().
                instance.transform.SetParent(canvasObject.transform, false);
                var childBlock = instance.GetComponentInChildren<TextBlock>();
                var childLabel = instance.GetComponentInChildren<TextLabel>();
                var blockProducer = childBlock.GetComponent<TextBlockRenderTextureProducer>();
                var labelProducer = childLabel.GetComponent<TextLabelRenderTextureProducer>();
                childBlock.Text = "REAL_DYNAMIC_BLOCK";
                childLabel.Text = "REAL_DYNAMIC_LABEL";

                var beforeCanvasDelta = TextPipelineDiagnostics.Capture().DeltaFrom(beforeInstantiate);
                Assert.That(beforeCanvasDelta.ParagraphPreparations, Is.Zero,
                    "OnEnable + SetParent + Text assignment must trigger 0 eager ParagraphPreparations before Canvas update.");
                Assert.That(beforeCanvasDelta.TextLabelPreparations, Is.Zero,
                    "OnEnable + SetParent + Text assignment must trigger 0 eager TextLabelPreparations before Canvas update.");
                Assert.That(beforeCanvasDelta.TextureRegionsSubmitted, Is.Zero,
                    "Placeholder prefab text must never be submitted or lock a RenderTextureAtlas lease in Pending.");
                Assert.That(GetField<object>(blockProducer, "renderTarget"), Is.Null);
                Assert.That(GetField<object>(labelProducer, "renderTarget"), Is.Null);

                // 3. First Canvas update prepares ONLY the real dynamic text once on Frame 1.
                Canvas.ForceUpdateCanvases();

                var afterCanvasDelta = TextPipelineDiagnostics.Capture().DeltaFrom(beforeInstantiate);
                Assert.That(Time.frameCount, Is.EqualTo(frameAtSpawn));
                Assert.That(afterCanvasDelta.ParagraphPreparations, Is.EqualTo(1),
                    "First Canvas update must prepare TextBlock exactly once with final dynamic text.");
                Assert.That(afterCanvasDelta.ParagraphBuilds, Is.EqualTo(1),
                    "Placeholder text must never be parsed or built into native paragraphs.");
                Assert.That(afterCanvasDelta.TextLabelPreparations, Is.EqualTo(1),
                    "First Canvas update must prepare TextLabel exactly once with final dynamic text.");
                Assert.That(afterCanvasDelta.TextureRegionsSubmitted, Is.EqualTo(2),
                    "Exactly two texture regions (final TextBlock + final TextLabel) must be submitted on Frame 1.");
                Assert.That(blockProducer.TryGetContentSnapshot(out var contentSnapshot), Is.True);
                Assert.That(contentSnapshot.PlainText, Is.EqualTo("REAL_DYNAMIC_BLOCK"));
                Assert.That(contentSnapshot.ContentVersion, Is.EqualTo(1));
                Assert.That(labelProducer.text, Is.EqualTo("REAL_DYNAMIC_LABEL"));

                RenderTextureAtlas.Flush();
                GL.Flush();
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
                Assert.That(blockProducer.HasOutput, Is.True);
                Assert.That(labelProducer.HasOutput, Is.True);
            }
            finally
            {
                TextPipelineDiagnostics.Enabled = previousDiagnostics;
                if (instance != null)
                {
                    Object.DestroyImmediate(instance);
                }
                Object.DestroyImmediate(prefabTemplate);
                Object.DestroyImmediate(canvasObject);
                RenderTextureAtlas.Flush();
                GL.Flush();
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
            }
        }

        [Test]
        public void WorldSpaceConsumersPreserveSynchronousOnEnablePreparation()
        {
            var worldBlockObject = new GameObject("WorldBlockSyncTest", typeof(RectTransform));
            worldBlockObject.SetActive(false);
            var worldLabelObject = new GameObject("WorldLabelSyncTest", typeof(RectTransform));
            worldLabelObject.SetActive(false);
            try
            {
                var worldBlock = worldBlockObject.AddComponent<WorldSpaceTextBlock>();
                worldBlock.textureSizePixels = new Vector2Int(128, 48);
                worldBlock.Text = "World block";
                var blockProducer = worldBlockObject.GetComponent<TextBlockRenderTextureProducer>();

                var worldLabel = worldLabelObject.AddComponent<WorldSpaceTextLabel>();
                worldLabel.textureSizePixels = new Vector2Int(128, 32);
                worldLabel.Text = "World label";
                var labelProducer = worldLabelObject.GetComponent<TextLabelRenderTextureProducer>();

                worldBlockObject.SetActive(true);
                worldLabelObject.SetActive(true);

                Assert.That(GetField<object>(blockProducer, "renderTarget"), Is.Not.Null,
                    "WorldSpaceTextBlock must preserve synchronous OnEnable resource preparation.");
                Assert.That(GetField<object>(labelProducer, "renderTarget"), Is.Not.Null,
                    "WorldSpaceTextLabel must preserve synchronous OnEnable resource preparation.");
            }
            finally
            {
                Object.DestroyImmediate(worldBlockObject);
                Object.DestroyImmediate(worldLabelObject);
                RenderTextureAtlas.Flush();
                GL.Flush();
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
            }
        }

#if UNITY_EDITOR
        [Test]
        public void SubsystemRegistrationKeepsEditorPumpActiveWhileRenderEventRemainsInFlight()
        {
            var submissionSize = (int)UnitySkiaRenderTextureSurface.ManagedPayloadAbiInfo.SubmissionSize;
            var completedOffset = (int)UnitySkiaRenderTextureSurface.ManagedPayloadAbiInfo.SubmissionCompletedOffset;
            var submissionPtr = System.Runtime.InteropServices.Marshal.AllocHGlobal(submissionSize);
            for (var offset = 0; offset < submissionSize; ++offset)
            {
                System.Runtime.InteropServices.Marshal.WriteByte(submissionPtr, offset, 0);
            }

            var pendingEvents = GetStaticField<System.Collections.IList>(typeof(UnitySkiaRenderTextureSurface),
                "PendingEvents")!;
            var ensurePump = typeof(UnitySkiaRenderTextureSurface).GetMethod("EnsureLifetimePump",
                BindingFlags.Static | BindingFlags.NonPublic)!;
            var editorPumpTick = typeof(UnitySkiaRenderTextureSurface).GetMethod(
                "CollectCompletedEventsFromEditorPump",
                BindingFlags.Static | BindingFlags.NonPublic)!;
            var pendingEvent = new UnitySkiaRenderTextureSurface.PendingRenderEvent
            {
                Serial = long.MaxValue - 1,
                SubmissionPtr = submissionPtr,
                Reusable = true,
                InUse = true
            };

            try
            {
                pendingEvents.Add(pendingEvent);
                ensurePump.Invoke(null, null);
                Assert.That(GetStaticField<bool>(typeof(UnitySkiaRenderTextureSurface),
                    "editorLifetimePumpRegistered"), Is.True);

                InvokeSubsystemRegistrationReset(typeof(UnitySkiaRenderTextureSurface));

                Assert.That(GetStaticField<bool>(typeof(UnitySkiaRenderTextureSurface),
                        "editorLifetimePumpRegistered"),
                    Is.True,
                    "Editor lifetime pump must remain registered while an in-flight submission is still pending.");

                System.Runtime.InteropServices.Marshal.WriteInt32(submissionPtr, completedOffset,
                    (int)UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn);
                editorPumpTick.Invoke(null, null);

                Assert.That(pendingEvent.InUse, Is.False);
                Assert.That(GetStaticField<bool>(typeof(UnitySkiaRenderTextureSurface),
                    "editorLifetimePumpRegistered"), Is.False);
            }
            finally
            {
                pendingEvents.Remove(pendingEvent);
                System.Runtime.InteropServices.Marshal.FreeHGlobal(submissionPtr);
            }
        }
#endif

        [Test]
        public void Frame1HasOutputBindsTexturesAndPublishesGeometryImmediatelyBeforeRenderThreadCompletion()
        {
            MilestroConfiguration.Configuration.RenderSurface = new RenderSurfaceConfiguration
            {
                EnableAtlas = true,
                AtlasPageSize = 512,
                EnableTextGlyphMesh = false
            };

            var canvasObject = new GameObject("M11Frame1Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(800f, 600f);

                var blockObject = new GameObject("Frame1Block", typeof(RectTransform));
                blockObject.transform.SetParent(canvasObject.transform, false);
                var blockRect = (RectTransform)blockObject.transform;
                blockRect.sizeDelta = new Vector2(280f, 80f);
                var textBlock = blockObject.AddComponent<TextBlock>();
                var blockProducer = blockObject.GetComponent<TextBlockRenderTextureProducer>();
                blockProducer.richTextParserId = XmlRichTextParser.Id;
                textBlock.Text = "<p>Hello <a href=\"https://milestro.example\">Link</a> <span id=\"badge\">Badge</span></p>";

                var labelObject = new GameObject("Frame1Label", typeof(RectTransform), typeof(RawImage));
                labelObject.layer = 5;
                labelObject.transform.SetParent(canvasObject.transform, false);
                var labelRect = (RectTransform)labelObject.transform;
                labelRect.sizeDelta = new Vector2(240f, 48f);
                var textLabel = labelObject.AddComponent<TextLabel>();
                textLabel.Configure("Frame 1 Label", 20f, TextLabelHorizontalAlign.Left, Color.white);
                var labelProducer = labelObject.GetComponent<TextLabelRenderTextureProducer>();
                var labelImage = labelObject.GetComponent<RawImage>();

                var inputObject = new GameObject("Frame1Input", typeof(RectTransform));
                inputObject.transform.SetParent(canvasObject.transform, false);
                ((RectTransform)inputObject.transform).sizeDelta = new Vector2(240f, 48f);
                var textInput = inputObject.AddComponent<TextInput>();
                textInput.Text = "Frame 1 Input";

                Canvas.ForceUpdateCanvases();

                Assert.That(blockProducer.HasOutput, Is.True,
                    "TextBlockRenderTextureProducer.HasOutput must be true on Frame 1 before render-thread CPU readback.");
                Assert.That(textBlock.Texture, Is.Not.Null,
                    "TextBlock must bind its RenderTexture on Frame 1 with zero blank frames.");
                Assert.That(blockProducer.TryGetLinkGeometrySnapshot(out var linkSnapshot, out var generation), Is.True,
                    "Link geometry must be published immediately on Frame 1.");
                Assert.That(generation, Is.Not.Zero);
                Assert.That(linkSnapshot.Links.Count, Is.EqualTo(1));
                Assert.That(textBlock.TryGetElementGeometryById("badge", out _), Is.True,
                    "Element geometry must be queryable immediately on Frame 1.");

                Assert.That(labelProducer.HasOutput, Is.True,
                    "TextLabelRenderTextureProducer.HasOutput must be true on Frame 1 before render-thread CPU readback.");
                Assert.That(labelImage.enabled, Is.True);
                Assert.That(labelImage.texture, Is.Not.Null,
                    "TextLabel RawImage must bind its RenderTexture on Frame 1 with zero blank frames.");

                Assert.That(textInput.Texture, Is.Not.Null,
                    "TextInput must bind its RenderTexture on Frame 1.");

                // Resize in consecutive frame and verify zero blank flash frames.
                blockRect.sizeDelta = new Vector2(360f, 120f);
                labelRect.sizeDelta = new Vector2(320f, 64f);
                Canvas.ForceUpdateCanvases();

                Assert.That(blockProducer.HasOutput, Is.True,
                    "Resized TextBlock must remain presentable on the resize frame without dropping to blank.");
                Assert.That(textBlock.Texture, Is.Not.Null);
                Assert.That(labelProducer.HasOutput, Is.True,
                    "Resized TextLabel must remain presentable on the resize frame without dropping to blank.");
                Assert.That(labelImage.enabled, Is.True);
                Assert.That(labelImage.texture, Is.Not.Null);
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
                RenderTextureAtlas.Flush();
                GL.Flush();
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
            }
        }

        [Test]
        public void SupersededInFlightSubmissionFailureDoesNotClobberNewerPublishedGeometryOrDirtyTarget()
        {
            MilestroConfiguration.Configuration.RenderSurface = new RenderSurfaceConfiguration
            {
                EnableAtlas = true,
                AtlasPageSize = 512,
                EnableTextGlyphMesh = false
            };

            var canvasObject = new GameObject("M11SupersedeCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(800f, 600f);

                var blockObject = new GameObject("SupersedeBlock", typeof(RectTransform));
                blockObject.transform.SetParent(canvasObject.transform, false);
                ((RectTransform)blockObject.transform).sizeDelta = new Vector2(280f, 80f);
                var textBlock = blockObject.AddComponent<TextBlock>();
                var producer = blockObject.GetComponent<TextBlockRenderTextureProducer>();
                producer.richTextParserId = XmlRichTextParser.Id;

                textBlock.Text = "<p><a href=\"https://first.example\">First</a></p>";
                producer.RebuildOutput(forceText: true);
                RenderTextureAtlas.Flush();

                // Second submission while first batch has not yet completed on CPU (or multi-in-flight).
                textBlock.Text = "<p><a href=\"https://second.example\">Second</a></p>";
                producer.RebuildOutput(forceText: true);

                Assert.That(producer.TryGetLinkGeometrySnapshot(out var beforeStaleFailure, out var newestGen), Is.True);
                Assert.That(beforeStaleFailure.Links[0].Href, Is.EqualTo("https://second.example"));

                var target = GetField<TextBlockRenderTarget>(producer, "renderTarget")!;
                Assert.That(target.HasPendingWork, Is.False);

                // Inject an extra older token ahead of the latest token if the first event already drained on fast GPU,
                // or complete the older token directly to deterministically test superseded failure handling.
                var pubField = typeof(TextBlockRenderTarget).GetField("linkGeometryPublication",
                    BindingFlags.Instance | BindingFlags.NonPublic)!;
                var seeded = new TextBlockLinkGeometryPublication();
                var oldSnapshot = beforeStaleFailure;
                seeded.Submit(hasGeometry: true, oldSnapshot, replaceLastInFlight: false);
                seeded.Submit(hasGeometry: true, beforeStaleFailure, replaceLastInFlight: false);
                pubField.SetValue(target, seeded);
                Assert.That(producer.TryGetLinkGeometrySnapshot(out _, out newestGen), Is.True);

                var handleCompleted = typeof(TextBlockRenderTarget).GetMethod("HandleRenderEventCompleted",
                    BindingFlags.Instance | BindingFlags.NonPublic)!;
                handleCompleted.Invoke(target,
                    new object[] { UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Failed });

                Assert.That(target.HasPendingWork, Is.False,
                    "Older superseded submission failing must not mark paintChanged on the newer state.");
                Assert.That(producer.TryGetLinkGeometrySnapshot(out var afterStaleFailure, out var preservedGen), Is.True);
                Assert.That(preservedGen, Is.EqualTo(newestGen));
                Assert.That(afterStaleFailure.Links[0].Href, Is.EqualTo("https://second.example"));
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
                RenderTextureAtlas.Flush();
                GL.Flush();
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void LostRenderTextureWithoutDeviceEpochChangeIsDetectedAndAutomaticallyRecovers(bool useAtlas)
        {
            MilestroConfiguration.Configuration.RenderSurface = new RenderSurfaceConfiguration
            {
                EnableAtlas = useAtlas,
                AtlasPageSize = 512,
                EnableTextGlyphMesh = false
            };

            var canvasObject = new GameObject($"M11LossCanvas_{useAtlas}", typeof(RectTransform), typeof(Canvas));
            try
            {
                canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(800f, 600f);

                var blockObject = new GameObject("LossBlock", typeof(RectTransform));
                blockObject.transform.SetParent(canvasObject.transform, false);
                ((RectTransform)blockObject.transform).sizeDelta = new Vector2(240f, 64f);
                var textBlock = blockObject.AddComponent<TextBlock>();
                textBlock.Text = "VRAM loss self-healing";
                var blockProducer = blockObject.GetComponent<TextBlockRenderTextureProducer>();

                var labelObject = new GameObject("LossLabel", typeof(RectTransform), typeof(RawImage));
                labelObject.layer = 5;
                labelObject.transform.SetParent(canvasObject.transform, false);
                ((RectTransform)labelObject.transform).sizeDelta = new Vector2(200f, 40f);
                var textLabel = labelObject.AddComponent<TextLabel>();
                textLabel.Configure("Label self-healing", 18f, TextLabelHorizontalAlign.Left, Color.white);
                var labelProducer = labelObject.GetComponent<TextLabelRenderTextureProducer>();

                var inputObject = new GameObject("LossInput", typeof(RectTransform));
                inputObject.transform.SetParent(canvasObject.transform, false);
                ((RectTransform)inputObject.transform).sizeDelta = new Vector2(200f, 40f);
                var textInput = inputObject.AddComponent<TextInput>();
                textInput.Text = "Input self-healing";

                Canvas.ForceUpdateCanvases();
                RenderTextureAtlas.Flush();
                GL.Flush();
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();

                Assert.That(blockProducer.HasOutput, Is.True);
                Assert.That(labelProducer.HasOutput, Is.True);
                Assert.That(textInput.Texture, Is.Not.Null);

                var blockRt = blockProducer.OutputTexture as RenderTexture;
                var labelRt = labelProducer.OutputTexture as RenderTexture;
                var inputRt = textInput.Texture as RenderTexture;
                if (blockRt == null || labelRt == null || inputRt == null)
                {
                    // Direct3D12 uses external Texture2D rather than Unity RenderTexture.
                    return;
                }

                var epochBefore = UnityAutoRenderTextureSurface.ReadCurrentDeviceEpoch();
                blockRt.Release();
                if (!ReferenceEquals(labelRt, blockRt))
                {
                    labelRt.Release();
                }
                if (!ReferenceEquals(inputRt, blockRt) && !ReferenceEquals(inputRt, labelRt))
                {
                    inputRt.Release();
                }

                Assert.That(blockRt.IsCreated(), Is.False);
                Assert.That(blockProducer.HasOutput, Is.False,
                    "HasOutput must immediately become false when RenderTexture.IsCreated() is lost.");
                Assert.That(labelProducer.HasOutput, Is.False);
                Assert.That(UnityAutoRenderTextureSurface.ReadCurrentDeviceEpoch(), Is.EqualTo(epochBefore));

                // Proactive health check retires dead page/surface and schedules recovery before Canvas rebuild.
                RenderTextureAtlas.CheckHealth();
                Canvas.ForceUpdateCanvases();

                Assert.That(blockProducer.HasOutput, Is.True);
                Assert.That(((RenderTexture)blockProducer.OutputTexture!).IsCreated(), Is.True);
                Assert.That(textBlock.Texture, Is.SameAs(blockProducer.OutputTexture));

                Assert.That(labelProducer.HasOutput, Is.True);
                Assert.That(((RenderTexture)labelProducer.OutputTexture!).IsCreated(), Is.True);

                Assert.That(textInput.Texture, Is.Not.Null);
                Assert.That(((RenderTexture)textInput.Texture!).IsCreated(), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
                RenderTextureAtlas.Flush();
                GL.Flush();
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
            }
        }

        [Test]
        public void SkippedAndFailedCompletionsScheduleBoundedRetriesAndResetOnContentChange()
        {
            MilestroConfiguration.Configuration.RenderSurface = new RenderSurfaceConfiguration
            {
                EnableAtlas = true,
                AtlasPageSize = 512,
                EnableTextGlyphMesh = false
            };

            var canvasObject = new GameObject("M11RetryCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(800f, 600f);

                var blockObject = new GameObject("RetryBlock", typeof(RectTransform));
                blockObject.transform.SetParent(canvasObject.transform, false);
                ((RectTransform)blockObject.transform).sizeDelta = new Vector2(220f, 60f);
                var textBlock = blockObject.AddComponent<TextBlock>();
                textBlock.Text = "Retry Block";
                var blockProducer = blockObject.GetComponent<TextBlockRenderTextureProducer>();

                var labelObject = new GameObject("RetryLabel", typeof(RectTransform), typeof(RawImage));
                labelObject.layer = 5;
                labelObject.transform.SetParent(canvasObject.transform, false);
                ((RectTransform)labelObject.transform).sizeDelta = new Vector2(220f, 40f);
                var textLabel = labelObject.AddComponent<TextLabel>();
                textLabel.Configure("Retry Label", 18f, TextLabelHorizontalAlign.Left, Color.white);
                var labelProducer = labelObject.GetComponent<TextLabelRenderTextureProducer>();

                var inputObject = new GameObject("RetryInput", typeof(RectTransform));
                inputObject.transform.SetParent(canvasObject.transform, false);
                ((RectTransform)inputObject.transform).sizeDelta = new Vector2(220f, 40f);
                var textInput = inputObject.AddComponent<TextInput>();
                textInput.Text = "Retry Input";

                Canvas.ForceUpdateCanvases();

                var queue = GetStaticField<TextPreparationQueue>(typeof(TextPreparationScheduler), "Queue")!;
                var blockOnCompleted = typeof(TextBlockRenderTextureProducer).GetMethod("OnRenderEventCompleted",
                    BindingFlags.Instance | BindingFlags.NonPublic)!;
                var labelOnCompleted = typeof(TextLabelRenderTextureProducer).GetMethod("OnRenderEventCompleted",
                    BindingFlags.Instance | BindingFlags.NonPublic)!;
                var inputOnCompleted = typeof(TextInput).GetMethod("OnRenderEventCompleted",
                    BindingFlags.Instance | BindingFlags.NonPublic)!;
                var inputInFlightField = typeof(TextInput).GetField("m_inFlightSubmissions",
                    BindingFlags.Instance | BindingFlags.NonPublic)!;

                queue.Clear();

                // 1. Skipped must enqueue retry on all three components.
                blockOnCompleted.Invoke(blockProducer,
                    new object[] { UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Skipped });
                labelOnCompleted.Invoke(labelProducer,
                    new object[] { UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Skipped });
                inputInFlightField.SetValue(textInput, 1);
                inputOnCompleted.Invoke(textInput,
                    new object[] { UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Skipped });
                Assert.That(queue.Count, Is.EqualTo(3),
                    "TextBlock, TextLabel, and TextInput must all schedule preparation retry on Skipped.");
                Assert.That(GetField<bool>(textInput, "paintDirty"), Is.True);

                // 2. Consecutive Failed must retry up to MaxConsecutiveFailedRenderRetries (3) and then stop spinning.
                for (var attempt = 1; attempt <= 4; ++attempt)
                {
                    queue.Clear();
                    typeof(TextInput).GetField("paintDirty", BindingFlags.Instance | BindingFlags.NonPublic)!
                        .SetValue(textInput, false);
                    inputInFlightField.SetValue(textInput, 1);

                    blockOnCompleted.Invoke(blockProducer,
                        new object[] { UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Failed });
                    labelOnCompleted.Invoke(labelProducer,
                        new object[] { UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Failed });
                    inputOnCompleted.Invoke(textInput,
                        new object[] { UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Failed });

                    if (attempt <= 3)
                    {
                        Assert.That(queue.Count, Is.EqualTo(3),
                            $"Consecutive Failed attempt {attempt} within cap must schedule retry.");
                        Assert.That(GetField<bool>(textInput, "paintDirty"), Is.True);
                    }
                    else
                    {
                        Assert.That(queue.Count, Is.Zero,
                            "Consecutive Failed beyond cap must stop scheduling infinite retries.");
                        Assert.That(GetField<bool>(textInput, "paintDirty"), Is.False);
                    }
                }

                // 3. Content changes must reset the consecutive-failure counter and re-enable scheduling.
                textBlock.Text = "Updated Block";
                textLabel.Text = "Updated Label";
                textInput.Text = "Updated Input";
                Assert.That(GetField<int>(blockProducer, "m_consecutiveFailedRenderRetries"), Is.Zero);
                Assert.That(GetField<int>(labelProducer, "m_consecutiveFailedRenderRetries"), Is.Zero);
                Assert.That(GetField<bool>(textInput, "paintDirty"), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
                RenderTextureAtlas.Flush();
                GL.Flush();
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
            }
        }

        [Test]
        public void AtlasToFailedOversizedStandaloneReportsChangedAndClearsPresentableOutputAndInFlightState()
        {
            MilestroConfiguration.Configuration.RenderSurface = new RenderSurfaceConfiguration
            {
                EnableAtlas = true,
                AtlasPageSize = 128,
                MinimumFallbackScale = 0.75f,
                ScaleQuantum = 0.25f,
                MaxPixelsPerSurface = 512L * 512L,
                MaxBytesPerSurface = 512L * 512L * 4L,
                MaxTransitionBytes = 128L * 128L * 4L,
                EnableTextGlyphMesh = false
            };

            using (var directSurface = new ManagedRenderTextureSurface())
            {
                Assert.That(directSurface.TryEnsureScreenSpace(new Vector2Int(64, 32),
                    1f,
                    ColorSpace.Gamma,
                    null,
                    out var initialChanged), Is.True);
                Assert.That(initialChanged, Is.True);
                Assert.That(directSurface.TrySubmit(new UnitySkiaRenderCommandList()), Is.True);
                Assert.That(directSurface.HasPresentableOutput, Is.True);
                Assert.That(directSurface.HasSurface, Is.True);

                // Candidate 0 (256x256 @ 1.0x) exceeds AtlasPageSize (128), releases the atlas lease,
                // and fails TransitionBudget; Candidate 1 (192x192 @ 0.75x) also fails TransitionBudget.
                // changed must remain true across the multi-candidate failure because the active lease was destroyed.
                Assert.That(directSurface.TryEnsureScreenSpace(new Vector2Int(256, 256),
                    1f,
                    ColorSpace.Gamma,
                    null,
                    out var failedChanged), Is.False);
                Assert.That(failedChanged, Is.True,
                    "Tearing down an active atlas lease before standalone fallback fails must report changed = true.");
                Assert.That(directSurface.HasPresentableOutput, Is.False);
                Assert.That(directSurface.HasSurface, Is.False);
            }

            var canvasObject = new GameObject("M11OversizedFallbackCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(800f, 600f);

                var blockObject = new GameObject("OversizedBlock", typeof(RectTransform));
                blockObject.transform.SetParent(canvasObject.transform, false);
                var blockRect = (RectTransform)blockObject.transform;
                blockRect.sizeDelta = new Vector2(96f, 32f);
                var textBlock = blockObject.AddComponent<TextBlock>();
                var blockProducer = blockObject.GetComponent<TextBlockRenderTextureProducer>();
                blockProducer.richTextParserId = XmlRichTextParser.Id;
                textBlock.Text = "<a href=\"https://milestro.dev\">Link</a>";

                var labelObject = new GameObject("OversizedLabel", typeof(RectTransform), typeof(RawImage));
                labelObject.layer = 5;
                labelObject.transform.SetParent(canvasObject.transform, false);
                var labelRect = (RectTransform)labelObject.transform;
                labelRect.sizeDelta = new Vector2(96f, 32f);
                var textLabel = labelObject.AddComponent<TextLabel>();
                textLabel.Configure("Label", 16f, TextLabelHorizontalAlign.Left, Color.white);
                var labelProducer = labelObject.GetComponent<TextLabelRenderTextureProducer>();

                var inputObject = new GameObject("OversizedInput", typeof(RectTransform));
                inputObject.transform.SetParent(canvasObject.transform, false);
                var inputRect = (RectTransform)inputObject.transform;
                inputRect.sizeDelta = new Vector2(96f, 32f);
                var textInput = inputObject.AddComponent<TextInput>();
                textInput.Text = "Input";

                // Prepare while all three fit in the 128x128 atlas page without flushing the atlas yet,
                // leaving submissions in-flight on all three components.
                blockProducer.RebuildOutput(forceText: true);
                labelProducer.RebuildOutput(forceStyle: true);
                typeof(TextInput).GetMethod("RebuildResources", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(textInput, null);

                var blockTarget = GetField<TextBlockRenderTarget>(blockProducer, "renderTarget")!;
                var blockPublication = GetField<TextBlockLinkGeometryPublication>(blockTarget, "linkGeometryPublication")!;
                var labelTarget = GetField<TextLabelRenderTarget>(labelProducer, "renderTarget")!;

                Assert.That(blockProducer.HasOutput, Is.True);
                Assert.That(blockPublication.HasInFlight, Is.True);
                Assert.That(labelProducer.HasOutput, Is.True);
                Assert.That(GetField<int>(labelTarget, "inFlightSubmissions"), Is.GreaterThan(0));
                Assert.That(textInput.Texture, Is.Not.Null);
                Assert.That(GetField<int>(textInput, "m_inFlightSubmissions"), Is.GreaterThan(0));

                // Resize all three beyond the atlas page size AND beyond MaxTransitionBytes so standalone
                // fallback fails after tearing down each component's active atlas lease.
                blockRect.sizeDelta = new Vector2(256f, 256f);
                labelRect.sizeDelta = new Vector2(256f, 256f);
                inputRect.sizeDelta = new Vector2(256f, 256f);

                blockProducer.RebuildOutput(forceText: false);
                labelProducer.RebuildOutput(forceStyle: false);
                typeof(TextInput).GetMethod("RebuildResources", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(textInput, null);

                blockPublication = GetField<TextBlockLinkGeometryPublication>(blockTarget, "linkGeometryPublication");
                Assert.That(blockProducer.HasOutput, Is.False);
                Assert.That(blockPublication.HasInFlight, Is.False);
                Assert.That(blockPublication.InFlightCount, Is.Zero);

                Assert.That(labelProducer.HasOutput, Is.False);
                Assert.That(GetField<int>(labelTarget, "inFlightSubmissions"), Is.Zero);

                Assert.That(textInput.Texture, Is.Null);
                Assert.That(GetField<int>(textInput, "m_inFlightSubmissions"), Is.Zero);
                Assert.That(GetField<bool>(textInput, "paintDirty"), Is.True);
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
                RenderTextureAtlas.Flush();
                GL.Flush();
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
            }
        }

        private static IEnumerator DrainRenderEvents()
        {
            RenderTextureAtlas.Flush();
            UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
            var hasPendingMethod = typeof(UnitySkiaRenderTextureSurface).GetMethod("HasPendingLifetimeWork",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(hasPendingMethod, Is.Not.Null);
            for (var frame = 0; frame < 60; ++frame)
            {
                RenderTextureAtlas.Flush();
                GL.Flush();
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
                if (!(bool)hasPendingMethod!.Invoke(null, null))
                {
                    yield break;
                }
                yield return null;
            }
            UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
        }

        private static void AssertHasSubsystemRegistrationReset(Type type)
        {
            var method = FindSubsystemRegistrationMethod(type);
            Assert.That(method, Is.Not.Null,
                $"{type.Name} must declare a [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] reset method.");
        }

        private static void InvokeSubsystemRegistrationReset(Type type)
        {
            var method = FindSubsystemRegistrationMethod(type);
            Assert.That(method, Is.Not.Null);
            method!.Invoke(null, null);
        }

        private static MethodInfo? FindSubsystemRegistrationMethod(Type type)
        {
            foreach (var method in type.GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
            {
                var attribute = method.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
                if (attribute != null && attribute.loadType == RuntimeInitializeLoadType.SubsystemRegistration)
                {
                    return method;
                }
            }
            return null;
        }

        private static T? GetField<T>(object instance, string fieldName)
        {
            var field = instance.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Expected field {instance.GetType().Name}.{fieldName}");
            return (T?)field!.GetValue(instance);
        }

        private static T? GetStaticField<T>(Type type, string fieldName)
        {
            var field = type.GetField(fieldName, BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, $"Expected static field {type.Name}.{fieldName}");
            return (T?)field!.GetValue(null);
        }

        private sealed class TrackingRenderTarget : ITextBlockRenderTarget
        {
            public Texture? OutputTexture => null;
            public Rect OutputUvRect => new Rect(0f, 0f, 1f, 1f);
            public int OutputWidth => 0;
            public int OutputHeight => 0;
            public bool HasOutput => false;
            public bool HasPendingWork { get; private set; } = true;
            public long OutputVersion => 0;
            public Vector2 ScrollOffset => Vector2.zero;
            public Vector2 ContentSize => Vector2.zero;
            public Vector2 ViewportSize => Vector2.zero;
            public Vector2 MaxScrollOffset => Vector2.zero;
            public TextBlockHorizontalScrollState HorizontalScrollState => default;
            public bool IsVertical => false;
            public Exception? LastLayoutError => null;
            internal bool Disposed { get; private set; }

            public event Action<UnitySkiaRenderTextureSurface.RenderSubmissionStatus>? RenderEventCompleted;

            public void MarkPropertiesChanged() => HasPendingWork = true;
            public void MarkContentChanged() => HasPendingWork = true;
            public void MarkPaintChanged() => HasPendingWork = true;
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

            public bool Rebuild(TextBlockRenderViewport viewport, ColorSpace colorSpace,
                TextBlockRenderTargetSettings settings, bool forceText, Object? logContext)
            {
                HasPendingWork = false;
                return true;
            }

            public void Dispose() => Disposed = true;
        }
    }
}
