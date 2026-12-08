using System;
using System.Collections;
using System.Reflection;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Configuration;
using Milestro.Model;
using Milestro.Skia;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using UnityCanvas = UnityEngine.Canvas;

namespace Milestro.Tests
{
    public class ScreenSpaceRasterMetricsTests
    {
        [TestCase(1f)]
        [TestCase(1.25f)]
        [TestCase(1.5f)]
        [TestCase(2f)]
        public void FourCornerProjectionResolvesExpectedUniformScale(float scale)
        {
            Assert.That(ScreenSpaceRasterMetrics.TryMeasureProjectedCorners(new Vector2(100f, 40f),
                    Vector2.zero,
                    new Vector2(0f, 40f * scale),
                    new Vector2(100f * scale, 40f * scale),
                    new Vector2(100f * scale, 0f),
                    out var desiredScale),
                Is.True);
            Assert.That(desiredScale, Is.EqualTo(scale).Within(0.0001f));
        }

        [Test]
        public void RotatedProjectionUsesTransformedEdgesInsteadOfAxisAlignedBounds()
        {
            var xEdge = new Vector2(173.20508f, 100f);
            var yEdge = new Vector2(-25f, 43.30127f);
            var bottomLeft = new Vector2(300f, 200f);
            var topLeft = bottomLeft + yEdge;
            var bottomRight = bottomLeft + xEdge;
            var topRight = bottomRight + yEdge;

            Assert.That(ScreenSpaceRasterMetrics.TryMeasureProjectedCorners(new Vector2(100f, 50f),
                    bottomLeft,
                    topLeft,
                    topRight,
                    bottomRight,
                    out var desiredScale),
                Is.True);
            Assert.That(desiredScale, Is.EqualTo(2f).Within(0.0001f));

            var aabbWidthDensity = (topRight.x - topLeft.x) / 100f;
            Assert.That(aabbWidthDensity, Is.Not.EqualTo(desiredScale).Within(0.01f));
        }

        [Test]
        public void DegenerateAndNonfiniteProjectionFailClosed()
        {
            Assert.That(ScreenSpaceRasterMetrics.TryMeasureProjectedCorners(new Vector2(100f, 50f),
                    Vector2.zero,
                    Vector2.zero,
                    new Vector2(100f, 0f),
                    new Vector2(100f, 0f),
                    out _),
                Is.False);
            Assert.That(ScreenSpaceRasterMetrics.TryMeasureProjectedCorners(new Vector2(100f, 50f),
                    Vector2.zero,
                    new Vector2(0f, 50f),
                    new Vector2(float.NaN, 50f),
                    new Vector2(100f, 0f),
                    out _),
                Is.False);
        }

        [Test]
        public void CanvasContextUsesCanvasEventCameraAndTargetDisplay()
        {
            var canvasObject = new GameObject("ScreenSpaceRasterCanvas", typeof(RectTransform), typeof(UnityCanvas));
            var cameraObject = new GameObject("ScreenSpaceRasterCamera", typeof(Camera));
            try
            {
                var canvas = canvasObject.GetComponent<UnityCanvas>();
                var camera = cameraObject.GetComponent<Camera>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.targetDisplay = 2;
                Assert.That(ScreenSpaceRasterMetrics.ResolveEventCamera(canvas), Is.Null);
                Assert.That(ScreenSpaceRasterMetrics.ResolveTargetDisplay(canvas, null), Is.EqualTo(2));

                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                camera.targetDisplay = 3;
                Assert.That(ScreenSpaceRasterMetrics.ResolveEventCamera(canvas), Is.SameAs(camera));
                Assert.That(ScreenSpaceRasterMetrics.ResolveTargetDisplay(canvas, camera), Is.EqualTo(3));
            }
            finally
            {
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(canvasObject);
            }
        }

        [Test]
        public void RasterViewportKeepsLogicalCoordinatesAndScalesOnlyVisiblePixels()
        {
            var viewport = TextBlockRenderViewport.Fixed(new Vector2Int(320, 80),
                    default,
                    new Vector2(17f, 9f),
                    new Vector2(3f, 2f))
                .WithScreenSpaceRasterization(1.5f);

            Assert.That(viewport.LayoutSizePixels, Is.EqualTo(new Vector2Int(320, 80)));
            Assert.That(viewport.OutputSizePixels, Is.EqualTo(new Vector2Int(320, 80)));
            Assert.That(viewport.VisibleOutputSizePixels, Is.EqualTo(new Vector2Int(320, 80)));
            Assert.That(viewport.RequestedScrollY, Is.EqualTo(9f));
            Assert.That(viewport.VisualScrollOffset, Is.EqualTo(new Vector2(3f, 2f)));
            Assert.That(viewport.DesiredRasterScale, Is.EqualTo(1.5f));
            Assert.That(ScreenSpaceRasterMetrics.RasterizeVisibleSize(new Vector2Int(320, 80),
                    1.5f,
                    new Vector2Int(480, 120)),
                Is.EqualTo(new Vector2Int(480, 120)));
        }

        [Test]
        public void QuantizedScaleRemainsStableAcrossThresholdJitter()
        {
            var configuration = new RenderSurfaceConfiguration();
            Assert.That(RenderSurfacePolicy.TryQuantizeDesiredScale(1.25f,
                    configuration.ScaleQuantum,
                    configuration.ScaleHysteresis,
                    configuration.MaxScreenSpaceRasterScale,
                    0f,
                    out var stableScale),
                Is.True);
            Assert.That(stableScale, Is.EqualTo(1.25f));

            foreach (var jitter in new[] { 1.249f, 1.251f, 1.299f, 1.201f })
            {
                Assert.That(RenderSurfacePolicy.TryQuantizeDesiredScale(jitter,
                        configuration.ScaleQuantum,
                        configuration.ScaleHysteresis,
                        configuration.MaxScreenSpaceRasterScale,
                        stableScale,
                        out var nextScale),
                    Is.True);
                Assert.That(nextScale, Is.EqualTo(stableScale));
            }
        }

        [Test]
        public void TextLabelProducerUsesSharedScreenSpaceRasterizationContext()
        {
            var duplicateNestedType = typeof(TextLabelRenderTextureProducer).GetNestedType("RasterizationContext",
                BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(duplicateNestedType, Is.Null,
                "TextLabelRenderTextureProducer must share ScreenSpaceRasterMetrics.RasterizationContext.");

            var cacheField = typeof(TextLabelRenderTextureProducer).GetField("rasterContextCache",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(cacheField, Is.Not.Null);
            Assert.That(cacheField!.FieldType, Is.EqualTo(typeof(ScreenSpaceRasterMetrics.RasterizationContext)));
        }

        [Test]
        public void OverlayTranslationPreservesContextWhileScaleRotationAndScaleFactorInvalidate()
        {
            var canvasObject = new GameObject("OverlayCanvas", typeof(RectTransform), typeof(UnityCanvas));
            try
            {
                var canvas = canvasObject.GetComponent<UnityCanvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.scaleFactor = 1.25f;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(800f, 600f);

                var itemObject = new GameObject("Item", typeof(RectTransform));
                itemObject.transform.SetParent(canvasObject.transform, false);
                var itemRect = (RectTransform)itemObject.transform;
                itemRect.sizeDelta = new Vector2(200f, 40f);

                Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var baseline), Is.True);

                foreach (var offset in new[]
                         {
                             new Vector2(0f, 1f),
                             new Vector2(0f, 37.5f),
                             new Vector2(-120.25f, 500f)
                         })
                {
                    itemRect.anchoredPosition = offset;
                    Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var translated), Is.True);
                    Assert.That(translated.Matches(baseline), Is.True,
                        $"Overlay XY translation {offset} must remain translation-invariant.");
                }

                itemRect.localScale = new Vector3(1.5f, 1.5f, 1f);
                Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var scaled), Is.True);
                Assert.That(scaled.Matches(baseline), Is.False);
                itemRect.localScale = Vector3.one;

                itemRect.localRotation = Quaternion.Euler(0f, 0f, 15f);
                Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var rotated), Is.True);
                Assert.That(rotated.Matches(baseline), Is.False);
                itemRect.localRotation = Quaternion.identity;

                canvas.scaleFactor = 2f;
                UnityCanvas.ForceUpdateCanvases();
                Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var dpiChanged), Is.True);
                Assert.That(dpiChanged.Matches(baseline), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
            }
        }

        [Test]
        public void OrthographicCameraTranslationPreservesContextWhileZoomAndScaleInvalidate()
        {
            var cameraObject = new GameObject("OrthoCamera", typeof(Camera));
            var canvasObject = new GameObject("OrthoCanvas", typeof(RectTransform), typeof(UnityCanvas));
            try
            {
                var camera = cameraObject.GetComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 5f;
                camera.transform.SetPositionAndRotation(new Vector3(10f, 20f, -30f),
                    Quaternion.Euler(15f, -25f, 0f));

                var canvas = canvasObject.GetComponent<UnityCanvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 10f;
                UnityCanvas.ForceUpdateCanvases();

                var itemObject = new GameObject("Item", typeof(RectTransform));
                itemObject.transform.SetParent(canvasObject.transform, false);
                var itemRect = (RectTransform)itemObject.transform;
                itemRect.sizeDelta = new Vector2(200f, 40f);

                Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var baseline), Is.True);

                itemRect.anchoredPosition = new Vector2(45f, -320f);
                Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var xyMoved), Is.True);
                Assert.That(xyMoved.Matches(baseline), Is.True);

                itemRect.localPosition += new Vector3(0f, 0f, 12f);
                Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var zMoved), Is.True);
                Assert.That(zMoved.Matches(baseline), Is.True,
                    "Orthographic projection has no Z foreshortening, so Z translation must remain invariant.");

                camera.orthographicSize = 7.5f;
                Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var zoomed), Is.True);
                Assert.That(zoomed.Matches(baseline), Is.False);
                camera.orthographicSize = 5f;

                itemRect.localScale = new Vector3(1.2f, 1f, 1f);
                Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var scaled), Is.True);
                Assert.That(scaled.Matches(baseline), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
                Object.DestroyImmediate(cameraObject);
            }
        }

        [Test]
        public void PerspectiveCameraScrollingPreservesContextWhileDepthTiltScaleAndFovInvalidate()
        {
            var cameraObject = new GameObject("PerspectiveCamera", typeof(Camera));
            var canvasObject = new GameObject("PerspectiveCanvas", typeof(RectTransform), typeof(UnityCanvas));
            try
            {
                var camera = cameraObject.GetComponent<Camera>();
                camera.orthographic = false;
                camera.fieldOfView = 60f;
                camera.transform.SetPositionAndRotation(new Vector3(-4f, 7f, -15f),
                    Quaternion.Euler(18f, -27f, 6f));

                var canvas = canvasObject.GetComponent<UnityCanvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 12f;
                UnityCanvas.ForceUpdateCanvases();

                var itemObject = new GameObject("Item", typeof(RectTransform));
                itemObject.transform.SetParent(canvasObject.transform, false);
                var itemRect = (RectTransform)itemObject.transform;
                itemRect.sizeDelta = new Vector2(200f, 40f);

                Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var baseline), Is.True);
                var worldCorners = new Vector3[4];
                Assert.That(ScreenSpaceRasterMetrics.TryMeasure(itemRect, canvas, worldCorners, out var baselineMeasure),
                    Is.True);

                foreach (var scrollOffset in new[]
                         {
                             new Vector2(0f, 1f),
                             new Vector2(0f, 37.5f),
                             new Vector2(180f, -500f)
                         })
                {
                    itemRect.anchoredPosition = scrollOffset;
                    Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var scrolled), Is.True);
                    Assert.That(scrolled.Matches(baseline), Is.True,
                        $"Perspective ScreenSpaceCamera XY scroll {scrollOffset} at constant depth must match.");
                    Assert.That(ScreenSpaceRasterMetrics.TryMeasure(itemRect, canvas, worldCorners,
                            out var scrolledMeasure),
                        Is.True);
                    Assert.That(scrolledMeasure.DesiredScale,
                        Is.EqualTo(baselineMeasure.DesiredScale).Within(0.0005f));
                }

                // Camera Z depth change (moving along local Z toward/away from camera) must invalidate.
                itemRect.localPosition += new Vector3(0f, 0f, 25f);
                Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var depthChanged), Is.True);
                Assert.That(depthChanged.Matches(baseline), Is.False,
                    "Changing camera-space depth Z under perspective projection must invalidate context.");
                itemRect.localPosition -= new Vector3(0f, 0f, 25f);

                // Camera FOV / projection change must invalidate.
                camera.fieldOfView = 45f;
                Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var fovChanged), Is.True);
                Assert.That(fovChanged.Matches(baseline), Is.False);
                camera.fieldOfView = 60f;

                // Scale and canvas scaleFactor changes must invalidate.
                itemRect.localScale = new Vector3(1.15f, 1.15f, 1f);
                Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var scaled), Is.True);
                Assert.That(scaled.Matches(baseline), Is.False);
                itemRect.localScale = Vector3.one;

                canvas.scaleFactor = 1.5f;
                UnityCanvas.ForceUpdateCanvases();
                Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var scaleFactorChanged),
                    Is.True);
                Assert.That(scaleFactorChanged.Matches(baseline), Is.False);
                canvas.scaleFactor = 1f;
                UnityCanvas.ForceUpdateCanvases();

                // 3D-tilted rect under perspective projection: tilting invalidates, and translating while tilted
                // across the frustum also invalidates because foreshortening varies with XY position.
                itemRect.localRotation = Quaternion.Euler(0f, 28f, 0f);
                Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var tiltedBaseline), Is.True);
                Assert.That(tiltedBaseline.Matches(baseline), Is.False);

                itemRect.anchoredPosition += new Vector2(90f, 0f);
                Assert.That(ScreenSpaceRasterMetrics.TryCapture(itemRect, canvas, out var tiltedTranslated), Is.True);
                Assert.That(tiltedTranslated.Matches(tiltedBaseline), Is.False,
                    "Translating a 3D-tilted rect across a perspective frustum must invalidate context.");
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
                Object.DestroyImmediate(cameraObject);
            }
        }

        [UnityTest]
        public IEnumerator HundredStaticTextItemsInScrollRectRemainIdleAndZeroRebuildAcrossScrolling()
        {
            var previousConfiguration = MilestroConfiguration.Configuration.RenderSurface;
            var previousDiagnostics = TextPipelineDiagnostics.Enabled;
            try
            {
                yield return RunHundredItemScrollRectAcceptanceGate(enableGlyphMesh: false);
                if (QualitySettings.activeColorSpace == ColorSpace.Gamma)
                {
                    yield return RunHundredItemScrollRectAcceptanceGate(enableGlyphMesh: true);
                }
            }
            finally
            {
                TextPipelineDiagnostics.Enabled = previousDiagnostics;
                MilestroConfiguration.Configuration.RenderSurface = previousConfiguration;
            }
        }

        private static IEnumerator RunHundredItemScrollRectAcceptanceGate(bool enableGlyphMesh)
        {
            MilestroConfiguration.Configuration.RenderSurface = new RenderSurfaceConfiguration
            {
                EnableAtlas = true,
                AtlasPageSize = 2048,
                EnableTextGlyphMesh = enableGlyphMesh
            };

            var canvasObject = new GameObject("GateCanvas", typeof(RectTransform), typeof(UnityCanvas));
            try
            {
                var canvas = canvasObject.GetComponent<UnityCanvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                ((RectTransform)canvasObject.transform).sizeDelta = new Vector2(800f, 600f);

                var scrollObject = new GameObject("ScrollRect",
                    typeof(RectTransform),
                    typeof(ScrollRect),
                    typeof(RectMask2D));
                scrollObject.transform.SetParent(canvasObject.transform, false);
                var scrollTransform = (RectTransform)scrollObject.transform;
                scrollTransform.sizeDelta = new Vector2(600f, 400f);

                var contentObject = new GameObject("Content", typeof(RectTransform));
                contentObject.transform.SetParent(scrollObject.transform, false);
                var contentRect = (RectTransform)contentObject.transform;
                contentRect.anchorMin = new Vector2(0f, 1f);
                contentRect.anchorMax = new Vector2(1f, 1f);
                contentRect.pivot = new Vector2(0.5f, 1f);
                contentRect.sizeDelta = new Vector2(0f, 4000f);

                var scrollRect = scrollObject.GetComponent<ScrollRect>();
                scrollRect.viewport = scrollTransform;
                scrollRect.content = contentRect;
                scrollRect.horizontal = false;
                scrollRect.vertical = true;

                const int blockCount = 50;
                const int labelCount = 50;
                var blocks = new TextBlock[blockCount];
                var blockProducers = new TextBlockRenderTextureProducer[blockCount];
                var labels = new TextLabel[labelCount];
                var labelProducers = new TextLabelRenderTextureProducer[labelCount];

                for (var i = 0; i < blockCount; ++i)
                {
                    var go = new GameObject($"GateBlock_{i}", typeof(RectTransform));
                    go.transform.SetParent(contentRect, false);
                    var rect = (RectTransform)go.transform;
                    rect.anchorMin = new Vector2(0f, 1f);
                    rect.anchorMax = new Vector2(0f, 1f);
                    rect.pivot = new Vector2(0f, 1f);
                    rect.anchoredPosition = new Vector2(16f, -i * 36f);
                    rect.sizeDelta = new Vector2(240f, 32f);

                    var block = go.AddComponent<TextBlock>();
                    var producer = go.GetComponent<TextBlockRenderTextureProducer>();
                    producer.textStyle.size = 16f;
                    block.Text = $"Block item {i}";
                    blocks[i] = block;
                    blockProducers[i] = producer;
                }

                for (var i = 0; i < labelCount; ++i)
                {
                    var go = new GameObject($"GateLabel_{i}", typeof(RectTransform), typeof(RawImage));
                    go.transform.SetParent(contentRect, false);
                    var rect = (RectTransform)go.transform;
                    rect.anchorMin = new Vector2(0f, 1f);
                    rect.anchorMax = new Vector2(0f, 1f);
                    rect.pivot = new Vector2(0f, 1f);
                    rect.anchoredPosition = new Vector2(280f, -i * 36f);
                    rect.sizeDelta = new Vector2(240f, 28f);

                    var label = go.AddComponent<TextLabel>();
                    label.Configure($"Label item {i}", 16f, TextLabelHorizontalAlign.Left, Color.white);
                    labels[i] = label;
                    labelProducers[i] = go.GetComponent<TextLabelRenderTextureProducer>();
                }

                UnityCanvas.ForceUpdateCanvases();
                for (var i = 0; i < blockCount; ++i)
                {
                    blockProducers[i].RebuildOutput(forceText: false);
                }
                for (var i = 0; i < labelCount; ++i)
                {
                    labelProducers[i].RebuildOutput(forceStyle: false);
                }
                if (enableGlyphMesh)
                {
                    TextGlyphAtlas.Flush();
                }

                // Wait for initial async GPU draws to complete so all 100 items stabilize with HasOutput == true.
                for (var frame = 0; frame < 60; ++frame)
                {
                    RenderTextureAtlas.Flush();
                    GL.Flush();
                    UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
                    if (AllHaveOutput(blockProducers, labelProducers))
                    {
                        break;
                    }
                    yield return null;
                }

                Assert.That(AllHaveOutput(blockProducers, labelProducers), Is.True,
                    $"All 100 static text items must complete initial output (glyphMesh={enableGlyphMesh}).");

                var blockVersions = new long[blockCount];
                var labelVersions = new long[labelCount];
                for (var i = 0; i < blockCount; ++i)
                {
                    blockVersions[i] = blockProducers[i].OutputVersion;
                }
                for (var i = 0; i < labelCount; ++i)
                {
                    labelVersions[i] = labelProducers[i].OutputVersion;
                }

                var blockUpdate = CreateClosedAction<TextBlock>("Update");
                var blockProducerUpdate = CreateClosedAction<TextBlockRenderTextureProducer>("Update");
                var labelProducerUpdate = CreateClosedAction<TextLabelRenderTextureProducer>("Update");

                // Warm up one idle tick so any first-call JIT stub is compiled before measuring GC and rebuild counters.
                RunIdleUpdateTick(blocks, blockProducers, labelProducers,
                    blockUpdate, blockProducerUpdate, labelProducerUpdate);

                TextPipelineDiagnostics.Enabled = true;
                var beforeIdle = TextPipelineDiagnostics.Capture();
                var allocBeforeIdle = GC.GetAllocatedBytesForCurrentThread();

                RunIdleUpdateTick(blocks, blockProducers, labelProducers,
                    blockUpdate, blockProducerUpdate, labelProducerUpdate);

                var idleAllocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocBeforeIdle;
                var idleDelta = TextPipelineDiagnostics.Capture().DeltaFrom(beforeIdle);

                Assert.That(idleDelta.ParagraphPreparations, Is.Zero,
                    "Idle Update across 50 TextBlocks must trigger 0 ParagraphPreparations.");
                Assert.That(idleDelta.TextLabelPreparations, Is.Zero,
                    "Idle Update across 50 TextLabels must trigger 0 TextLabelPreparations.");
                Assert.That(idleDelta.SchedulerRequests, Is.Zero,
                    "Idle Update across 100 static items must enqueue 0 scheduler requests.");
                Assert.That(idleDelta.TextureRegionsSubmitted, Is.Zero);
                Assert.That(idleDelta.GlyphMeshBuilds, Is.Zero);
                Assert.That(idleAllocatedBytes, Is.Zero,
                    $"Idle Update across 100 static items must allocate 0 bytes of managed GC (glyphMesh={enableGlyphMesh}).");

                // Gate #2: Scroll ScrollRect content across multiple subpixel and large pixel translations.
                var beforeScroll = TextPipelineDiagnostics.Capture();
                foreach (var deltaY in new[] { 1f, 37.5f, 500f, -210.25f })
                {
                    contentRect.anchoredPosition += new Vector2(0f, deltaY);
                    RunIdleUpdateTick(blocks, blockProducers, labelProducers,
                        blockUpdate, blockProducerUpdate, labelProducerUpdate);
                    UnityCanvas.ForceUpdateCanvases();
                }

                var scrollDelta = TextPipelineDiagnostics.Capture().DeltaFrom(beforeScroll);
                Assert.That(scrollDelta.ParagraphPreparations, Is.Zero,
                    "Scrolling 50 static TextBlocks inside ScrollRect must trigger 0 re-rasterizations.");
                Assert.That(scrollDelta.TextLabelPreparations, Is.Zero,
                    "Scrolling 50 static TextLabels inside ScrollRect must trigger 0 re-rasterizations.");
                Assert.That(scrollDelta.SchedulerRequests, Is.Zero,
                    "Scrolling 100 static text items inside ScrollRect must enqueue 0 scheduler requests.");
                Assert.That(scrollDelta.TextureRegionsSubmitted, Is.Zero);
                Assert.That(scrollDelta.GlyphMeshBuilds, Is.Zero);

                for (var i = 0; i < blockCount; ++i)
                {
                    Assert.That(blockProducers[i].OutputVersion, Is.EqualTo(blockVersions[i]));
                }
                for (var i = 0; i < labelCount; ++i)
                {
                    Assert.That(labelProducers[i].OutputVersion, Is.EqualTo(labelVersions[i]));
                }
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
                RenderTextureAtlas.Flush();
                GL.Flush();
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
            }
        }

        private static bool AllHaveOutput(TextBlockRenderTextureProducer[] blocks,
            TextLabelRenderTextureProducer[] labels)
        {
            for (var i = 0; i < blocks.Length; ++i)
            {
                if (!blocks[i].HasOutput)
                {
                    return false;
                }
            }

            for (var i = 0; i < labels.Length; ++i)
            {
                if (!labels[i].HasOutput)
                {
                    return false;
                }
            }

            return true;
        }

        private static Action<T> CreateClosedAction<T>(string methodName) where T : class
        {
            var method = typeof(T).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, $"Expected method {typeof(T).Name}.{methodName}");
            return (Action<T>)Delegate.CreateDelegate(typeof(Action<T>), method!);
        }

        private static void RunIdleUpdateTick(TextBlock[] blocks,
            TextBlockRenderTextureProducer[] blockProducers,
            TextLabelRenderTextureProducer[] labelProducers,
            Action<TextBlock> blockUpdate,
            Action<TextBlockRenderTextureProducer> blockProducerUpdate,
            Action<TextLabelRenderTextureProducer> labelProducerUpdate)
        {
            for (var i = 0; i < blocks.Length; ++i)
            {
                blockUpdate(blocks[i]);
                blockProducerUpdate(blockProducers[i]);
            }

            for (var i = 0; i < labelProducers.Length; ++i)
            {
                labelProducerUpdate(labelProducers[i]);
            }
        }
    }
}
