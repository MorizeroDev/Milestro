using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Configuration;
using Milestro.Model;
using Milestro.ResourceManagement;
using Milestro.RichTextParser;
using Milestro.Skia;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Canvas = UnityEngine.Canvas;
using Object = UnityEngine.Object;

namespace Milestro.Tests
{
    public sealed class TextPreparationSchedulerTests
    {
        [Test]
        public void QueueCoalescesChangesAndReadsFinalState()
        {
            var queue = new TextPreparationQueue();
            var state = "initial";
            var observed = "";
            var participant = new Participant(() => observed = state);
            queue.Enqueue(participant);
            state = "intermediate";
            queue.Enqueue(participant);
            state = "final";
            queue.Enqueue(participant);

            queue.Process();
            queue.Process();

            Assert.That(participant.Calls, Is.EqualTo(1));
            Assert.That(observed, Is.EqualTo("final"));
        }

        [Test]
        public void ReentrantChangesRemainPendingForNextPreparation()
        {
            var queue = new TextPreparationQueue();
            Participant participant = null!;
            participant = new Participant(() =>
            {
                queue.Enqueue(participant);
                queue.Process();
            });
            queue.Enqueue(participant);

            queue.Process();

            Assert.That(participant.Calls, Is.EqualTo(1));
            Assert.That(queue.Count, Is.EqualTo(1));
            queue.Process();
            Assert.That(participant.Calls, Is.EqualTo(2));
        }

        [Test]
        public void CancelledAndInactiveParticipantsDoNotPrepare()
        {
            var queue = new TextPreparationQueue();
            var cancelled = new Participant(() => { });
            var inactive = new Participant(() => { }) { IsPreparationActive = false };
            queue.Enqueue(cancelled);
            queue.Enqueue(inactive);
            queue.Remove(cancelled);

            queue.Process();

            Assert.That(cancelled.Calls, Is.Zero);
            Assert.That(inactive.Calls, Is.Zero);
            Assert.That(queue.Count, Is.Zero);
        }

        [Test]
        public void ParagraphChangesPrepareFinalStateAtCanvasLayoutDeadline()
        {
            WithProducer((producer, target) =>
            {
                var baseline = target.RebuildCalls;
                producer.content = "first";
                producer.textStyle.size = 22f;
                producer.content = "final";
                producer.textStyle.size = 38f;

                Assert.That(target.RebuildCalls, Is.EqualTo(baseline));
                Canvas.ForceUpdateCanvases();

                Assert.That(target.RebuildCalls, Is.EqualTo(baseline + 1));
                Assert.That(target.LastContent, Is.EqualTo("final"));
                Assert.That(target.LastFontSize, Is.EqualTo(38f));
                Canvas.ForceUpdateCanvases();
                Assert.That(target.RebuildCalls, Is.EqualTo(baseline + 1));
            });
        }

        [Test]
        public void LayoutChangesArePreparedBeforeGraphicRebuild()
        {
            WithProducer((producer, target) =>
            {
                var baseline = target.RebuildCalls;
                var observedDuringGraphics = "";
                producer.content = "before layout";
                var probe = new CanvasProbe(producer.transform,
                    () => producer.content = "layout final",
                    () => observedDuringGraphics = target.LastContent);
                CanvasUpdateRegistry.RegisterCanvasElementForLayoutRebuild(probe);
                CanvasUpdateRegistry.RegisterCanvasElementForGraphicRebuild(probe);
                try
                {
                    Canvas.ForceUpdateCanvases();

                    Assert.That(target.RebuildCalls, Is.EqualTo(baseline + 1));
                    Assert.That(observedDuringGraphics, Is.EqualTo("layout final"));
                }
                finally
                {
                    CanvasUpdateRegistry.UnRegisterCanvasElementForRebuild(probe);
                }
            });
        }

        [Test]
        public void ExplicitSynchronousPreparationConsumesQueuedWork()
        {
            WithProducer((producer, target) =>
            {
                var baseline = target.RebuildCalls;
                producer.content = "synchronous query";

                producer.RebuildOutput(forceText: false);

                Assert.That(target.RebuildCalls, Is.EqualTo(baseline + 1));
                Assert.That(target.LastContent, Is.EqualTo("synchronous query"));
                Canvas.ForceUpdateCanvases();
                Assert.That(target.RebuildCalls, Is.EqualTo(baseline + 1));
            });
        }

        [Test]
        public void StandaloneProducerPreparesWithoutCanvasCallbacks()
        {
            WithProducer((producer, target) =>
            {
                var baseline = target.RebuildCalls;
                producer.content = "no canvas";

                InvokeProducerLifecycle(producer, "Update");

                Assert.That(target.RebuildCalls, Is.EqualTo(baseline + 1));
                Assert.That(target.LastContent, Is.EqualTo("no canvas"));
                Canvas.ForceUpdateCanvases();
                Assert.That(target.RebuildCalls, Is.EqualTo(baseline + 1));
            });
        }

        [Test]
        public void DisablingParagraphCancelsQueuedPreparation()
        {
            WithProducer((producer, target) =>
            {
                var baseline = target.RebuildCalls;
                producer.content = "pending";
                producer.enabled = false;
                InvokeProducerLifecycle(producer, "OnDisable");

                Canvas.ForceUpdateCanvases();

                Assert.That(target.RebuildCalls, Is.EqualTo(baseline));
                Assert.That(target.Disposed, Is.True);
            });
        }

        [Test]
        public void MidLayoutDimensionChangePreparesWithNewSizeInSameCanvasUpdate()
        {
            var canvasObject = new GameObject("MidLayoutResizeCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(800f, 600f);

                var blockObject = new GameObject("MidLayoutResizeBlock", typeof(RectTransform));
                blockObject.SetActive(false);
                blockObject.transform.SetParent(canvasObject.transform, false);
                var blockRect = (RectTransform)blockObject.transform;
                blockRect.sizeDelta = new Vector2(180f, 50f);

                var producer = blockObject.AddComponent<TextBlockRenderTextureProducer>();
                var target = new CountingTarget();
                producer.renderTargetFactory = () => target;
                producer.screenSpaceRasterization = false;
                producer.content = "Mid-layout resize test";
                blockObject.AddComponent<TextBlock>();
                blockObject.SetActive(true);

                // Drain initial activation work so the preparation queue is completely empty
                // before entering the measured Canvas.ForceUpdateCanvases() pass.
                Canvas.ForceUpdateCanvases();
                Assert.That(GetSchedulerQueueCount(), Is.Zero,
                    "Preparation queue must be empty entering Canvas.ForceUpdateCanvases().");

                var baseline = target.RebuildCalls;
                var wasRebuildingLayout = false;
                var rebuildsAtPreRender = -1;
                var sizeAtPreRender = Vector2Int.zero;

                var probe = new CanvasProbe(blockRect,
                    () =>
                    {
                        wasRebuildingLayout = CanvasUpdateRegistry.IsRebuildingLayout();
                        blockRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 312f);
                        blockRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 94f);
                    },
                    () =>
                    {
                        rebuildsAtPreRender = target.RebuildCalls;
                        sizeAtPreRender = target.LastLayoutSizePixels;
                    });
                CanvasUpdateRegistry.RegisterCanvasElementForLayoutRebuild(probe);
                CanvasUpdateRegistry.RegisterCanvasElementForGraphicRebuild(probe);
                try
                {
                    Assert.That(GetSchedulerQueueCount(), Is.Zero);
                    Canvas.ForceUpdateCanvases();
                }
                finally
                {
                    CanvasUpdateRegistry.UnRegisterCanvasElementForRebuild(probe);
                }

                Assert.That(wasRebuildingLayout, Is.True);
                Assert.That(rebuildsAtPreRender, Is.EqualTo(baseline + 1),
                    "Dimension changes during CanvasUpdate.Layout must prepare before CanvasUpdate.PreRender in the same frame.");
                Assert.That(sizeAtPreRender, Is.EqualTo(new Vector2Int(312, 94)));
                Assert.That(GetSchedulerQueueCount(), Is.Zero);

                Canvas.ForceUpdateCanvases();
                Assert.That(target.RebuildCalls, Is.EqualTo(baseline + 1));
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ContentSizeFitterAndLayoutGroupConvergeInSingleCanvasUpdateWithoutReverseLayoutDirtying(
            bool useChildContentSizeFitter)
        {
            var canvasObject = new GameObject("ZeroReverseDirtyCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(800f, 600f);

                var container = new GameObject("FitterContainer", typeof(RectTransform), typeof(VerticalLayoutGroup));
                container.transform.SetParent(canvasObject.transform, false);
                var containerRect = (RectTransform)container.transform;
                containerRect.sizeDelta = new Vector2(140f, 400f);
                var group = container.GetComponent<VerticalLayoutGroup>();
                group.childForceExpandWidth = false;
                group.childForceExpandHeight = false;
                if (useChildContentSizeFitter)
                {
                    group.childControlWidth = false;
                    group.childControlHeight = false;
                }
                else
                {
                    group.childControlWidth = true;
                    group.childControlHeight = true;
                    var parentFitter = container.AddComponent<ContentSizeFitter>();
                    parentFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                    parentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                }

                var blockObject = new GameObject("FittedTextBlock", typeof(RectTransform));
                blockObject.SetActive(false);
                blockObject.transform.SetParent(container.transform, false);
                var blockRect = (RectTransform)blockObject.transform;
                blockRect.sizeDelta = new Vector2(80f, 30f);

                var producer = blockObject.AddComponent<TextBlockRenderTextureProducer>();
                var target = new CountingTarget();
                producer.renderTargetFactory = () => target;
                producer.screenSpaceRasterization = false;
                producer.textStyle.size = 24f;
                producer.content = "Hi";

                var textBlock = blockObject.AddComponent<TextBlock>();
                var layout = blockObject.AddComponent<TextBlockLayoutElement>();
                layout.widthMode = TextWidthMode.FitContent;
                layout.heightMode = TextHeightMode.Auto;
                if (useChildContentSizeFitter)
                {
                    var childFitter = blockObject.AddComponent<ContentSizeFitter>();
                    childFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                    childFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                }

                var layoutProbe = blockObject.AddComponent<CountingLayoutProbe>();
                blockObject.SetActive(true);
                Canvas.ForceUpdateCanvases();

                var singleLineHeight = blockRect.rect.height;
                Assert.That(GetLayoutRebuildQueueCount(), Is.Zero);
                Assert.That(GetSchedulerQueueCount(), Is.Zero);

                var baselineRebuilds = target.RebuildCalls;
                textBlock.Text = "Multi-line content wrapping inside fitter across several wrapped lines";
                Assert.That(GetLayoutRebuildQueueCount(), Is.GreaterThan(0));

                Canvas.ForceUpdateCanvases();

                var expectedFinalSize = new Vector2Int(
                    Mathf.Max(1, Mathf.CeilToInt(blockRect.rect.width)),
                    Mathf.Max(1, Mathf.CeilToInt(blockRect.rect.height)));
                Assert.That(blockRect.rect.width, Is.EqualTo(140f).Within(0.5f));
                Assert.That(blockRect.rect.height, Is.GreaterThan(singleLineHeight + 10f),
                    "Multi-line text must wrap and expand Auto height in the first ForceUpdateCanvases() pass.");
                Assert.That(target.RebuildCalls, Is.EqualTo(baselineRebuilds + 1),
                    "TextBlock must be prepared exactly once at the final post-layout dimensions.");
                Assert.That(target.LastLayoutSizePixels, Is.EqualTo(expectedFinalSize));
                Assert.That(GetLayoutRebuildQueueCount(), Is.Zero,
                    "Visual preparation and layout dimension updates must leave m_LayoutRebuildQueue completely empty.");
                Assert.That(GetSchedulerQueueCount(), Is.Zero);

                layoutProbe.ResetCounts();
                Canvas.ForceUpdateCanvases();

                Assert.That(layoutProbe.HorizontalCalls, Is.Zero,
                    "Second ForceUpdateCanvases() must trigger 0 CalculateLayoutInputHorizontal calls.");
                Assert.That(layoutProbe.VerticalCalls, Is.Zero,
                    "Second ForceUpdateCanvases() must trigger 0 CalculateLayoutInputVertical calls.");
                Assert.That(target.RebuildCalls, Is.EqualTo(baselineRebuilds + 1),
                    "Second ForceUpdateCanvases() must trigger 0 Target.Rebuild calls.");
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
            }
        }

        [Test]
        public void ManualOrthogonalResizeAndNoOpAnchorShiftMaintainCleanLayoutAndPreparationQueues()
        {
            var canvasObject = new GameObject("OrthogonalResizeCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(800f, 600f);

                var blockObject = new GameObject("OrthogonalBlock", typeof(RectTransform));
                blockObject.SetActive(false);
                blockObject.transform.SetParent(canvasObject.transform, false);
                var blockRect = (RectTransform)blockObject.transform;
                blockRect.sizeDelta = new Vector2(280f, 40f);

                var producer = blockObject.AddComponent<TextBlockRenderTextureProducer>();
                var target = new CountingTarget();
                producer.renderTargetFactory = () => target;
                producer.screenSpaceRasterization = false;
                producer.textStyle.size = 24f;
                producer.content = "Orthogonal width resize should recompute auto height without disposing cached measurement";

                blockObject.AddComponent<TextBlock>();
                var layout = blockObject.AddComponent<TextBlockLayoutElement>();
                layout.widthMode = TextWidthMode.Fixed;
                layout.heightMode = TextHeightMode.Auto;
                var fitter = blockObject.AddComponent<ContentSizeFitter>();
                fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                blockObject.SetActive(true);
                Canvas.ForceUpdateCanvases();

                var wideHeight = blockRect.rect.height;
                var measurementField = typeof(TextBlockRenderTextureProducer).GetField("intrinsicMeasurement",
                    BindingFlags.Instance | BindingFlags.NonPublic)!;
                var cachedMeasurement = measurementField.GetValue(producer);
                Assert.That(cachedMeasurement, Is.Not.Null);
                Assert.That(GetLayoutRebuildQueueCount(), Is.Zero);

                // Shifting anchors/offsets while keeping rect.size identical must not dirty target or layout.
                var baselineRebuilds = target.RebuildCalls;
                typeof(TextBlockRenderTextureProducer).GetMethod("OnRectTransformDimensionsChange",
                    BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(producer, null);
                Assert.That(target.HasPendingWork, Is.False);
                Assert.That(GetSchedulerQueueCount(), Is.Zero);

                // Manually narrowing fixed width outside layout must mark layout dirty once, reuse intrinsicMeasurement,
                // and converge both Auto height and visual preparation in a single ForceUpdateCanvases().
                blockRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 110f);
                Assert.That(measurementField.GetValue(producer), Is.SameAs(cachedMeasurement),
                    "Dimension change must preserve cached TextBlockIntrinsicMeasurement.");
                Assert.That(GetLayoutRebuildQueueCount(), Is.GreaterThan(0));

                Canvas.ForceUpdateCanvases();

                Assert.That(blockRect.rect.height, Is.GreaterThan(wideHeight + 10f));
                Assert.That(target.RebuildCalls, Is.EqualTo(baselineRebuilds + 1));
                Assert.That(target.LastLayoutSizePixels, Is.EqualTo(new Vector2Int(
                    Mathf.CeilToInt(blockRect.rect.width),
                    Mathf.CeilToInt(blockRect.rect.height))));
                Assert.That(GetLayoutRebuildQueueCount(), Is.Zero);
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
            }
        }

        [Test]
        public void TextLabelDoesNotImplementIClipperAndSwitchesModesUnderRectMask2DWithoutErrors()
        {
            Assert.That(typeof(IClipper).IsAssignableFrom(typeof(TextLabel)), Is.False,
                "TextLabel must not implement IClipper once TextPreparationScheduler runs in the post-layout clipper window.");

            var previousConfig = MilestroConfiguration.Configuration.RenderSurface;
            MilestroConfiguration.Configuration.RenderSurface = new RenderSurfaceConfiguration
            {
                EnableTextGlyphMesh = true,
                EnableAtlas = true
            };

            var canvasObject = new GameObject("LabelClipperTestCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(800f, 600f);

                var maskObject = new GameObject("MaskContainer", typeof(RectTransform), typeof(RectMask2D));
                maskObject.transform.SetParent(canvasObject.transform, false);
                ((RectTransform)maskObject.transform).sizeDelta = new Vector2(260f, 80f);
                var mask = maskObject.GetComponent<RectMask2D>();
                // Ensure RectMask2D is registered in ClipperRegistry before TextLabel preparation runs.
                mask.PerformClipping();

                var labelObject = new GameObject("LabelUnderMask", typeof(RectTransform), typeof(RawImage));
                labelObject.SetActive(false);
                labelObject.layer = 5;
                labelObject.transform.SetParent(maskObject.transform, false);
                ((RectTransform)labelObject.transform).sizeDelta = new Vector2(240f, 60f);

                var rawImage = labelObject.GetComponent<RawImage>();
                var textLabel = labelObject.AddComponent<TextLabel>();
                var producer = labelObject.GetComponent<TextLabelRenderTextureProducer>();
                textLabel.Configure("1234", 20f, TextLabelHorizontalAlign.Left, Color.white);
                labelObject.SetActive(true);

                // 1. White text -> GlyphMesh presentation in a single ForceUpdateCanvases().
                Canvas.ForceUpdateCanvases();
                LogAssert.NoUnexpectedReceived();

                var glyphGraphic = labelObject.GetComponentInChildren<TextGlyphMeshGraphic>(true);
                Assert.That(producer.GlyphMeshOutput, Is.Not.Null);
                Assert.That(glyphGraphic, Is.Not.Null);
                Assert.That(glyphGraphic.enabled, Is.True);
                Assert.That(rawImage.enabled, Is.False);
                Assert.That(glyphGraphic.canvasRenderer.hasRectClipping, Is.True);
                Assert.That(glyphGraphic.canvasRenderer.GetMesh().vertexCount, Is.EqualTo(16));

                // 2. Switch to colored text -> RenderTexture fallback without rebuild-loop disable errors.
                textLabel.TextColor = Color.red;
                Canvas.ForceUpdateCanvases();
                LogAssert.NoUnexpectedReceived();

                Assert.That(producer.GlyphMeshOutput, Is.Null);
                Assert.That(glyphGraphic.enabled, Is.False);

                RenderTextureAtlas.Flush();
                GL.Flush();
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
                Canvas.ForceUpdateCanvases();
                LogAssert.NoUnexpectedReceived();

                Assert.That(producer.HasOutput, Is.True);
                Assert.That(rawImage.enabled, Is.True);
                var expectedSurfaceType = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Direct3D12
                    ? typeof(Texture2D)
                    : typeof(RenderTexture);
                Assert.That(rawImage.texture, Is.TypeOf(expectedSurfaceType));
                if (rawImage.texture is Texture2D d3d12Surface)
                {
                    Assert.That(d3d12Surface.format, Is.Not.EqualTo(TextureFormat.Alpha8));
                }
                Assert.That(rawImage.canvasRenderer.hasRectClipping, Is.True);

                // 3. Switch back to white text -> GlyphMesh restored and clipped in a single ForceUpdateCanvases().
                textLabel.TextColor = Color.white;
                Canvas.ForceUpdateCanvases();
                LogAssert.NoUnexpectedReceived();

                Assert.That(producer.GlyphMeshOutput, Is.Not.Null);
                Assert.That(rawImage.enabled, Is.False);
                Assert.That(glyphGraphic.enabled, Is.True);
                Assert.That(glyphGraphic.canvasRenderer.hasRectClipping, Is.True);
                Assert.That(glyphGraphic.canvasRenderer.GetMesh().vertexCount, Is.EqualTo(16));
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
                RenderTextureAtlas.Flush();
                GL.Flush();
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
                MilestroConfiguration.Configuration.RenderSurface = previousConfig;
            }
        }

        [Test]
        public void TextBlockHasNoLateUpdateAndFlowLayoutElementLateUpdateDoesNotPreemptPostLayoutPreparation()
        {
            Assert.That(typeof(TextBlock).GetMethod("LateUpdate",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public),
                Is.Null,
                "Plain TextBlock must not declare a per-frame LateUpdate hook.");

            var canvasObject = new GameObject("FlowLateUpdateCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(800f, 600f);

                var viewportObject = new GameObject("FlowViewport", typeof(RectTransform), typeof(RectMask2D));
                viewportObject.transform.SetParent(canvasObject.transform, false);
                var viewportRect = (RectTransform)viewportObject.transform;
                viewportRect.sizeDelta = new Vector2(240f, 120f);

                var blockObject = new GameObject("FlowBlock", typeof(RectTransform));
                blockObject.SetActive(false);
                blockObject.transform.SetParent(viewportRect, false);
                var blockRect = (RectTransform)blockObject.transform;
                blockRect.anchorMin = new Vector2(0f, 1f);
                blockRect.anchorMax = new Vector2(1f, 1f);
                blockRect.pivot = new Vector2(0.5f, 1f);
                blockRect.sizeDelta = new Vector2(0f, 0f);

                var producer = blockObject.AddComponent<TextBlockRenderTextureProducer>();
                var target = new CountingTarget();
                producer.renderTargetFactory = () => target;
                producer.screenSpaceRasterization = false;
                producer.textStyle.size = 24f;
                producer.content = "Short";

                var textBlock = blockObject.AddComponent<TextBlock>();
                var layout = blockObject.AddComponent<TextBlockLayoutElement>();
                layout.widthMode = TextWidthMode.Fixed;
                layout.heightMode = TextHeightMode.Auto;
                typeof(TextBlockLayoutElement).GetField("m_viewport",
                    BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(layout, viewportRect);
                var fitter = blockObject.AddComponent<ContentSizeFitter>();
                fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                var layoutLateUpdate = typeof(TextBlockLayoutElement).GetMethod("LateUpdate",
                    BindingFlags.Instance | BindingFlags.NonPublic)!;

                blockObject.SetActive(true);
                Assert.That(target.RebuildCalls, Is.Zero,
                    "OnEnable must defer preparation instead of rebuilding synchronously.");

                layoutLateUpdate.Invoke(layout, null);
                Assert.That(target.RebuildCalls, Is.Zero,
                    "TextBlockLayoutElement.LateUpdate must not pre-empt CanvasUpdate.Layout.");

                Canvas.ForceUpdateCanvases();
                var singleLineHeight = blockRect.rect.height;
                var baselineRebuilds = target.RebuildCalls;
                Assert.That(singleLineHeight, Is.GreaterThan(10f));
                Assert.That(singleLineHeight, Is.LessThan(120f));
                Assert.That(baselineRebuilds, Is.EqualTo(1));
                Assert.That(target.LastIsInvisible, Is.False,
                    "Starting with sizeDelta.y = 0 must not prepare an invisible slice once ContentSizeFitter expands height during Layout.");
                Assert.That(target.LastVisibleSizePixels,
                    Is.EqualTo(new Vector2Int(240, Mathf.Max(1, Mathf.RoundToInt(singleLineHeight)))));
                Assert.That(GetSchedulerQueueCount(), Is.Zero);

                // Modify text in a frame where TextBlockLayoutElement.LateUpdate() runs BEFORE CanvasUpdate.Layout.
                textBlock.Text = string.Join("\n", Enumerable.Repeat("Wrapped flow line of text", 12));
                Assert.That(blockRect.rect.height, Is.EqualTo(singleLineHeight).Within(0.01f),
                    "Before CanvasUpdate.Layout, RectTransform height is still the stale single-line height.");

                layoutLateUpdate.Invoke(layout, null);

                Assert.That(target.RebuildCalls, Is.EqualTo(baselineRebuilds),
                    "TextBlockLayoutElement.LateUpdate must NOT pre-empt TextPreparationScheduler against stale pre-Layout dimensions.");

                Canvas.ForceUpdateCanvases();

                Assert.That(blockRect.rect.height, Is.GreaterThan(singleLineHeight * 4f),
                    "ContentSizeFitter must expand RectTransform height during CanvasUpdate.Layout.");
                Assert.That(target.RebuildCalls, Is.EqualTo(baselineRebuilds + 1),
                    "TextPreparationScheduler must prepare TextBlock once after CanvasUpdate.Layout.");
                Assert.That(target.LastLayoutSizePixels, Is.EqualTo(new Vector2Int(
                        Mathf.CeilToInt(blockRect.rect.width),
                        Mathf.CeilToInt(blockRect.rect.height))),
                    "Target.Rebuild must run at the final post-Layout RectTransform dimensions.");
                Assert.That(target.LastIsInvisible, Is.False);
                Assert.That(target.LastVisibleSizePixels, Is.EqualTo(new Vector2Int(240, 120)),
                    "Target.Rebuild must observe the clamped post-Layout viewport height (120), not the stale pre-Layout height.");

                // Stationary frame: LateUpdate must enqueue 0 scheduler requests and trigger 0 rebuilds.
                var previousDiagnostics = TextPipelineDiagnostics.Enabled;
                TextPipelineDiagnostics.Enabled = true;
                try
                {
                    var beforeStationary = TextPipelineDiagnostics.Capture();
                    layoutLateUpdate.Invoke(layout, null);
                    Canvas.ForceUpdateCanvases();
                    var stationaryDelta = TextPipelineDiagnostics.Capture().DeltaFrom(beforeStationary);
                    Assert.That(stationaryDelta.SchedulerRequests, Is.Zero);
                    Assert.That(target.RebuildCalls, Is.EqualTo(baselineRebuilds + 1));
                }
                finally
                {
                    TextPipelineDiagnostics.Enabled = previousDiagnostics;
                }
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
            }
        }

        [Test]
        public void TextLabelNoOpDimensionsChangeDoesNotDirtyTargetOrQueuePreparation()
        {
            var canvasObject = new GameObject("LabelNoOpResizeCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(800f, 600f);

                var labelObject = new GameObject("LabelNoOpResize", typeof(RectTransform), typeof(RawImage));
                labelObject.SetActive(false);
                labelObject.transform.SetParent(canvasObject.transform, false);
                var labelRect = (RectTransform)labelObject.transform;
                labelRect.sizeDelta = new Vector2(200f, 44f);

                var label = labelObject.AddComponent<TextLabel>();
                var producer = labelObject.GetComponent<TextLabelRenderTextureProducer>();
                label.Configure("Label resize guard", 18f, TextLabelHorizontalAlign.Left, Color.white);

                labelObject.SetActive(true);
                Assert.That(typeof(TextLabelRenderTextureProducer).GetField("renderTarget",
                    BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(producer), Is.Null);

                Canvas.ForceUpdateCanvases();
                Assert.That(GetSchedulerQueueCount(), Is.Zero);

                var rebuildRequestedField = typeof(TextLabelRenderTextureProducer).GetField("rebuildRequested",
                    BindingFlags.Instance | BindingFlags.NonPublic)!;
                rebuildRequestedField.SetValue(producer, false);

                var onDimensionsChanged = typeof(TextLabelRenderTextureProducer).GetMethod(
                    "OnRectTransformDimensionsChange",
                    BindingFlags.Instance | BindingFlags.NonPublic)!;
                onDimensionsChanged.Invoke(producer, null);

                Assert.That((bool)rebuildRequestedField.GetValue(producer)!, Is.False,
                    "No-op OnRectTransformDimensionsChange must not set rebuildRequested.");
                Assert.That(GetSchedulerQueueCount(), Is.Zero,
                    "No-op OnRectTransformDimensionsChange must not enqueue redundant preparation.");

                labelRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 280f);
                Assert.That((bool)rebuildRequestedField.GetValue(producer)!, Is.True);
                Assert.That(GetSchedulerQueueCount(), Is.EqualTo(1));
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
        public void InlineImageCreatedDuringSchedulerClippingReceivesSameFrameRectMaskClipping()
        {
            var texture = new Texture2D(8, 8);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, 8f, 8f), Vector2.one * 0.5f);
            var previousProvider = ImageResources.Providers.DefaultProvider;
            ImageResources.Providers.DefaultProvider = new SynchronousSpriteProvider(sprite);
            var canvasObject = new GameObject("InlineImageMaskCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(800f, 600f);

                var maskObject = new GameObject("MaskViewport", typeof(RectTransform), typeof(RectMask2D));
                maskObject.transform.SetParent(canvasObject.transform, false);
                ((RectTransform)maskObject.transform).sizeDelta = new Vector2(240f, 80f);
                var mask = maskObject.GetComponent<RectMask2D>();
                mask.PerformClipping();

                var blockObject = new GameObject("InlineImageBlock", typeof(RectTransform));
                blockObject.SetActive(false);
                blockObject.transform.SetParent(maskObject.transform, false);
                ((RectTransform)blockObject.transform).sizeDelta = new Vector2(220f, 60f);

                var producer = blockObject.AddComponent<TextBlockRenderTextureProducer>();
                producer.richTextParserId = XmlRichTextParser.Id;
                producer.content = "<img src=\"coin\" width=\"24\" height=\"24\"/> Masked inline image";
                blockObject.AddComponent<TextBlock>();
                blockObject.SetActive(true);

                Assert.That(blockObject.GetComponentsInChildren<InlineImageGraphic>(true).Length, Is.Zero,
                    "InlineImageGraphic must not be created eagerly during OnEnable before Canvas update.");

                Canvas.ForceUpdateCanvases();
                LogAssert.NoUnexpectedReceived();

                var views = blockObject.GetComponentsInChildren<InlineImageGraphic>(true);
                Assert.That(views.Length, Is.EqualTo(1));
                Assert.That(views[0].gameObject.activeInHierarchy, Is.True);
                Assert.That(views[0].canvasRenderer.hasRectClipping, Is.True,
                    "Newly activated InlineImageGraphic under an already-registered RectMask2D must receive clipping in the same Canvas update.");
            }
            finally
            {
                ImageResources.Providers.DefaultProvider = previousProvider;
                Object.DestroyImmediate(canvasObject);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
                RenderTextureAtlas.Flush();
                GL.Flush();
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
            }
        }

        private sealed class SynchronousSpriteProvider : IImageResourceProvider
        {
            private readonly Sprite sprite;
            internal SynchronousSpriteProvider(Sprite sprite) => this.sprite = sprite;

            public Task<InlineResourceBorrow?> BorrowAsync(ImageRequest request, CancellationToken cancellationToken)
            {
                return Task.FromResult<InlineResourceBorrow?>(
                    InlineResourceBorrow.Create(new ImageResource(sprite), () => { }));
            }
        }

        private static int GetSchedulerQueueCount()
        {
            var queue = typeof(TextPreparationScheduler).GetField("Queue",
                BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
            return (int)typeof(TextPreparationQueue).GetProperty("Count",
                BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(queue)!;
        }

        private static int GetLayoutRebuildQueueCount()
        {
            var registry = CanvasUpdateRegistry.instance;
            var queue = typeof(CanvasUpdateRegistry).GetField("m_LayoutRebuildQueue",
                BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(registry)!;
            return (int)queue.GetType().GetProperty("Count",
                BindingFlags.Instance | BindingFlags.Public)!.GetValue(queue)!;
        }

        private static void WithProducer(Action<TextBlockRenderTextureProducer, CountingTarget> test)
        {
            var root = new GameObject("Text preparation scheduling test", typeof(RectTransform));
            root.SetActive(false);
            try
            {
                var producer = root.AddComponent<TextBlockRenderTextureProducer>();
                var target = new CountingTarget();
                producer.DisposeRenderTarget();
                producer.renderTargetFactory = () => target;
                producer.screenSpaceRasterization = false;
                root.SetActive(true);
                Assert.That(target.RebuildCalls, Is.Zero);
                Canvas.ForceUpdateCanvases();
                test(producer, target);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void InvokeProducerLifecycle(TextBlockRenderTextureProducer producer, string methodName)
        {
            typeof(TextBlockRenderTextureProducer).GetMethod(methodName,
                BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(producer, null);
        }

        private sealed class CanvasProbe : ICanvasElement
        {
            private readonly Action layout;
            private readonly Action graphics;
            public Transform transform { get; }

            internal CanvasProbe(Transform transform, Action layout, Action graphics)
            {
                this.transform = transform;
                this.layout = layout;
                this.graphics = graphics;
            }

            public void Rebuild(CanvasUpdate executing)
            {
                if (executing == CanvasUpdate.Layout)
                {
                    layout();
                }
                else if (executing == CanvasUpdate.PreRender)
                {
                    graphics();
                }
            }

            public void LayoutComplete() { }
            public void GraphicUpdateComplete() { }
            public bool IsDestroyed() => false;
        }

        private sealed class Participant : ITextPreparationParticipant
        {
            private readonly Action prepare;
            public bool IsPreparationActive { get; set; } = true;
            internal int Calls { get; private set; }

            internal Participant(Action prepare) => this.prepare = prepare;

            public void PrepareText()
            {
                ++Calls;
                prepare();
            }
        }

        private sealed class CountingTarget : ITextBlockRenderTarget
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
            internal int RebuildCalls { get; private set; }
            internal string LastContent { get; private set; } = "";
            internal float LastFontSize { get; private set; }
            internal Vector2Int LastLayoutSizePixels { get; private set; }
            internal Vector2Int LastVisibleSizePixels { get; private set; }
            internal bool LastIsInvisible { get; private set; }
            internal bool Disposed { get; private set; }

            public event Action<UnitySkiaRenderTextureSurface.RenderSubmissionStatus>?
                RenderEventCompleted;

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

            public bool TryGetLinkGeometrySnapshot(out TextBlockLinkGeometrySnapshot snapshot,
                out long generation)
            {
                snapshot = default;
                generation = 0;
                return false;
            }

            public bool TryGetInlineImageGeometrySnapshot(out TextBlockLinkGeometrySnapshot snapshot)
            {
                return TryGetLinkGeometrySnapshot(out snapshot, out _);
            }

            public bool Rebuild(TextBlockRenderViewport viewport, ColorSpace colorSpace,
                TextBlockRenderTargetSettings settings, bool forceText, Object? logContext)
            {
                ++RebuildCalls;
                LastContent = settings.Content;
                LastFontSize = settings.TextStyle.size;
                LastLayoutSizePixels = viewport.LayoutSizePixels;
                LastVisibleSizePixels = viewport.VisibleOutputSizePixels;
                LastIsInvisible = !viewport.DrawOutput;
                HasPendingWork = false;
                return true;
            }

            public void Dispose() => Disposed = true;
        }

        private sealed class CountingLayoutProbe : MonoBehaviour, ILayoutElement
        {
            internal int HorizontalCalls { get; private set; }
            internal int VerticalCalls { get; private set; }

            public float minWidth => -1f;
            public float preferredWidth => -1f;
            public float flexibleWidth => -1f;
            public float minHeight => -1f;
            public float preferredHeight => -1f;
            public float flexibleHeight => -1f;
            public int layoutPriority => -1;

            public void CalculateLayoutInputHorizontal() => ++HorizontalCalls;
            public void CalculateLayoutInputVertical() => ++VerticalCalls;

            internal void ResetCounts()
            {
                HorizontalCalls = 0;
                VerticalCalls = 0;
            }
        }
    }
}
