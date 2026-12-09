using System.Collections;
using System.Collections.Generic;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Configuration;
using Milestro.Model;
using Milestro.Skia;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Canvas = UnityEngine.Canvas;

namespace Milestro.Tests
{
    public class TextLabelUpdatePlayModeTests
    {
        private RenderSurfaceConfiguration previousConfiguration;
        private bool previousProfilerEnabled;
        private bool previousFreshnessEnabled;
        private GameObject canvasObject;

        [SetUp]
        public void SetUp()
        {
            previousConfiguration = MilestroConfiguration.Configuration.RenderSurface;
            previousProfilerEnabled = TextLabelPipelineProfiler.Enabled;
            previousFreshnessEnabled = TextPipelineDiagnostics.FreshnessEnabled;
            MilestroConfiguration.Configuration.RenderSurface = new RenderSurfaceConfiguration
            {
                AtlasPageSize = 128
            };
        }

        [TearDown]
        public void TearDown()
        {
            TextPipelineDiagnostics.FreshnessEnabled = previousFreshnessEnabled;
            TextLabelPipelineProfiler.Enabled = previousProfilerEnabled;
            MilestroConfiguration.Configuration.RenderSurface = previousConfiguration;
            if (canvasObject != null)
            {
                Object.Destroy(canvasObject);
            }
        }

        [UnityTest]
        public IEnumerator StaticTextLabelStopsRebuildingAfterInitialOutput()
        {
            canvasObject = new GameObject("Text Label Update Canvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;

            var textObject = new GameObject("Text Label", typeof(RectTransform), typeof(RawImage));
            textObject.transform.SetParent(canvasObject.transform, false);
            var rectTransform = textObject.GetComponent<RectTransform>();
            rectTransform.sizeDelta = new Vector2(320f, 48f);
            var producer = textObject.AddComponent<TextLabelRenderTextureProducer>();
            var textLabel = textObject.AddComponent<TextLabel>();
            textLabel.Configure("Static canvas slim text",
                20f,
                TextLabelHorizontalAlign.Left,
                Color.white);

            for (var frame = 0; frame < 180 && !producer.HasOutput; ++frame)
            {
                yield return null;
            }

            Assert.That(producer.HasOutput, Is.True);
            for (var frame = 0; frame < 12; ++frame)
            {
                yield return null;
            }

            TextLabelPipelineProfiler.Enabled = true;
            TextLabelPipelineProfiler.Reset();
            for (var frame = 0; frame < 24; ++frame)
            {
                yield return null;
            }

            Assert.That(TextLabelPipelineProfiler.ProducerRebuildCalls,
                Is.LessThanOrEqualTo(1),
                "A static Text Label must not run the rebuild pipeline every frame.");
        }

        [UnityTest]
        public IEnumerator M1Gate1_InitialEnableDynamicTextAndContinuousResize_HaveZeroBlankFrames()
        {
            MilestroConfiguration.Configuration.RenderSurface = new RenderSurfaceConfiguration
            {
                EnableAtlas = true,
                EnableTextGlyphMesh = false,
                AtlasPageSize = 1024
            };

            const int CaptureWidth = 512;
            const int CaptureHeight = 256;
            const int Layer = 5;
            var captureTarget = new RenderTexture(CaptureWidth, CaptureHeight, 24, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear)
            {
                antiAliasing = 1
            };
            captureTarget.Create();
            var readback = new Texture2D(CaptureWidth, CaptureHeight, TextureFormat.RGBA32, false, true);
            var cameraObject = new GameObject("M1Gate1 Capture Camera", typeof(Camera));
            try
            {
                var camera = cameraObject.GetComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.orthographicSize = CaptureHeight / 2f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << Layer;
                camera.targetTexture = captureTarget;
                camera.allowHDR = false;
                camera.allowMSAA = false;

                canvasObject = new GameObject("M1Gate1 Canvas", typeof(RectTransform), typeof(Canvas));
                canvasObject.layer = Layer;
                var canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 10f;
                canvas.scaleFactor = 1f;

                // Create both a TextLabel and a TextBlock initially inactive, then enable them on Frame 1.
                var labelObject = new GameObject("Gate1 TextLabel", typeof(RectTransform));
                labelObject.layer = Layer;
                labelObject.SetActive(false);
                labelObject.transform.SetParent(canvasObject.transform, false);
                var labelRect = labelObject.GetComponent<RectTransform>();
                labelRect.anchoredPosition = new Vector2(0f, 56f);
                labelRect.sizeDelta = new Vector2(360f, 56f);
                var textLabel = labelObject.AddComponent<TextLabel>();
                textLabel.Configure("M1 Gate 1 Initial Label", 24f, TextLabelHorizontalAlign.Left, Color.white);
                var labelProducer = labelObject.GetComponent<TextLabelRenderTextureProducer>();
                var labelImage = labelObject.GetComponent<RawImage>();

                var blockObject = new GameObject("Gate1 TextBlock", typeof(RectTransform));
                blockObject.layer = Layer;
                blockObject.SetActive(false);
                blockObject.transform.SetParent(canvasObject.transform, false);
                var blockRect = blockObject.GetComponent<RectTransform>();
                blockRect.anchoredPosition = new Vector2(0f, -48f);
                blockRect.sizeDelta = new Vector2(360f, 64f);
                var blockProducer = blockObject.AddComponent<TextBlockRenderTextureProducer>();
                blockProducer.textStyle.size = 24f;
                blockProducer.textStyle.textColor = Color.white;
                var textBlock = blockObject.AddComponent<TextBlock>();
                textBlock.Text = "M1 Gate 1 Initial Block";

                _ = CanvasUpdateRegistry.instance;
                var sameFramePresented = false;
                Canvas.WillRenderCanvases verifySameFrameWillRender = () =>
                {
                    if (labelObject != null && labelObject.activeInHierarchy &&
                        blockObject != null && blockObject.activeInHierarchy)
                    {
                        sameFramePresented = labelProducer.HasOutput &&
                                             labelImage.texture != null &&
                                             labelImage.mainTexture != null &&
                                             blockProducer.HasOutput &&
                                             textBlock.Texture != null &&
                                             textBlock.mainTexture != null;
                    }
                };
                Canvas.willRenderCanvases += verifySameFrameWillRender;
                try
                {
                    // 1. Initial Enable: Frame 1 must immediately present and render non-blank pixels for both components.
                    sameFramePresented = false;
                    labelObject.SetActive(true);
                    blockObject.SetActive(true);
                    yield return null;
                    Assert.That(sameFramePresented, Is.True,
                        "Initial enable Frame 1 must bind presentable textures during the same frame's willRenderCanvases.");
                    AssertNonBlankFrame(camera, captureTarget, readback, labelProducer, labelImage, blockProducer,
                        textBlock, "Initial enable Frame 1");

                    // 2. Dynamic text updates across 12 consecutive frames: 0 blank frames.
                    for (var frame = 0; frame < 12; ++frame)
                    {
                        sameFramePresented = false;
                        textLabel.Text = $"Dynamic Label Frame {frame:D2} ###";
                        textBlock.Text = $"Dynamic Block Frame {frame:D2} @@@";
                        yield return null;
                        Assert.That(sameFramePresented, Is.True,
                            $"Dynamic text frame {frame} must stay presentable during willRenderCanvases.");
                        AssertNonBlankFrame(camera, captureTarget, readback, labelProducer, labelImage, blockProducer,
                            textBlock, $"Dynamic text frame {frame}");
                    }

                    // 3. Continuous RectTransform.sizeDelta animation across 16 consecutive frames: 0 blank frames.
                    for (var frame = 0; frame < 16; ++frame)
                    {
                        sameFramePresented = false;
                        var width = 240f + frame * 14f;
                        var height = 44f + (frame % 6) * 8f;
                        labelRect.sizeDelta = new Vector2(width, height);
                        blockRect.sizeDelta = new Vector2(width, height + 12f);
                        yield return null;
                        Assert.That(sameFramePresented, Is.True,
                            $"Continuous resize frame {frame} must stay presentable during willRenderCanvases.");
                        AssertNonBlankFrame(camera, captureTarget, readback, labelProducer, labelImage, blockProducer,
                            textBlock, $"Continuous resize frame {frame} ({width}x{height})");
                    }
                }
                finally
                {
                    Canvas.willRenderCanvases -= verifySameFrameWillRender;
                }
            }
            finally
            {
                Object.Destroy(cameraObject);
                Object.Destroy(readback);
                captureTarget.Release();
                Object.Destroy(captureTarget);
            }
        }

        [UnityTest]
        public IEnumerator M1Gate3_ConsecutiveFrame9And100LabelUpdates_Achieve100PercentAcceptanceAndCompletionRate()
        {
            yield return VerifyConsecutiveFrameCompletionRate(count: 9, useParagraphBlock: false, sampleFrames: 24);
            yield return VerifyConsecutiveFrameCompletionRate(count: 100, useParagraphBlock: false, sampleFrames: 24);
            yield return VerifyConsecutiveFrameCompletionRate(count: 9, useParagraphBlock: true, sampleFrames: 24);
        }

        private IEnumerator VerifyConsecutiveFrameCompletionRate(int count, bool useParagraphBlock, int sampleFrames)
        {
            if (canvasObject != null)
            {
                Object.Destroy(canvasObject);
                canvasObject = null;
                yield return null;
            }

            MilestroConfiguration.Configuration.RenderSurface = new RenderSurfaceConfiguration
            {
                EnableAtlas = true,
                EnableTextGlyphMesh = false,
                AtlasPageSize = 2048
            };
            TextPipelineDiagnostics.FreshnessEnabled = true;

            canvasObject = new GameObject($"M1Gate3 Canvas ({(useParagraphBlock ? "Block" : "Label")}x{count})",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;

            var labels = useParagraphBlock ? null : new TextLabel[count];
            var labelImages = useParagraphBlock ? null : new RawImage[count];
            var labelProducers = useParagraphBlock ? null : new TextLabelRenderTextureProducer[count];
            var blocks = useParagraphBlock ? new TextBlock[count] : null;
            var blockProducers = useParagraphBlock ? new TextBlockRenderTextureProducer[count] : null;

            const int Columns = 10;
            for (var i = 0; i < count; ++i)
            {
                var item = new GameObject($"Item {i}", typeof(RectTransform));
                item.transform.SetParent(canvasObject.transform, false);
                var rect = item.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(i % Columns * 164f, -(i / Columns * 34f));
                rect.sizeDelta = new Vector2(160f, 32f);

                if (useParagraphBlock)
                {
                    var producer = item.AddComponent<TextBlockRenderTextureProducer>();
                    producer.textStyle.size = 18f;
                    producer.textStyle.textColor = Color.white;
                    producer.paragraphStyle.singleLine = true;
                    var block = item.AddComponent<TextBlock>();
                    block.raycastTarget = false;
                    block.Text = $"Warmup-{i:D3}";
                    blocks![i] = block;
                    blockProducers![i] = producer;
                }
                else
                {
                    var label = item.AddComponent<TextLabel>();
                    label.Configure($"Warmup-{i:D3}", 18f, TextLabelHorizontalAlign.Left, Color.white);
                    labels![i] = label;
                    labelImages![i] = item.GetComponent<RawImage>();
                    labelProducers![i] = item.GetComponent<TextLabelRenderTextureProducer>();
                }
            }

            yield return null;
            yield return null;

            // Drain warmup submissions before opening the freshness measurement window.
            for (var drain = 0; drain < 60; ++drain)
            {
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
                var allDrained = true;
                for (var i = 0; i < count; ++i)
                {
                    var state = useParagraphBlock ? blockProducers![i].Freshness : labelProducers![i].Freshness;
                    var hasOutput = useParagraphBlock ? blockProducers![i].HasOutput : labelProducers![i].HasOutput;
                    allDrained &= hasOutput && state.CompletedVersion == state.RequestedVersion;
                }
                if (allDrained)
                {
                    break;
                }
                yield return null;
            }

            if (count == 9)
            {
                var sharedPage = useParagraphBlock ? blockProducers![0].OutputTexture : labelProducers![0].OutputTexture;
                Assert.That(sharedPage, Is.Not.Null);
                for (var i = 1; i < count; ++i)
                {
                    var page = useParagraphBlock ? blockProducers![i].OutputTexture : labelProducers![i].OutputTexture;
                    Assert.That(page, Is.SameAs(sharedPage),
                        "All 9 160x32 items must share one 2048x2048 atlas page so multi-in-flight page sharing is exercised.");
                }
            }

            var baseline = new TextPipelineFreshness[count];
            for (var i = 0; i < count; ++i)
            {
                if (useParagraphBlock)
                {
                    blockProducers![i].BeginFreshnessWindow();
                    baseline[i] = blockProducers[i].Freshness;
                }
                else
                {
                    labelProducers![i].BeginFreshnessWindow();
                    baseline[i] = labelProducers[i].Freshness;
                }
            }

            var kindTag = useParagraphBlock ? "TextBlock" : "TextLabel";
            for (var frame = 0; frame < sampleFrames; ++frame)
            {
                for (var i = 0; i < count; ++i)
                {
                    var nextText = $"F{frame:D3}-I{i:D3}";
                    if (useParagraphBlock)
                    {
                        blocks![i].Text = nextText;
                    }
                    else
                    {
                        labels![i].Text = nextText;
                    }
                }

                yield return null;

                for (var i = 0; i < count; ++i)
                {
                    var state = useParagraphBlock ? blockProducers![i].Freshness : labelProducers![i].Freshness;
                    var hasOutput = useParagraphBlock ? blockProducers![i].HasOutput : labelProducers![i].HasOutput;
                    var texture = useParagraphBlock ? blocks![i].Texture : labelImages![i].texture;
                    Assert.That(hasOutput, Is.True, $"{kindTag}[{i}] dropped output on frame {frame}.");
                    Assert.That(texture, Is.Not.Null, $"{kindTag}[{i}] presented null texture on frame {frame}.");
                    Assert.That(state.DeferredAttempts - baseline[i].DeferredAttempts, Is.Zero,
                        $"{kindTag}[{i}] suffered a deferred/rejected atlas submission on frame {frame}.");
                    Assert.That(state.SubmittedVersion - baseline[i].RequestedVersion, Is.EqualTo(frame + 1),
                        $"{kindTag}[{i}] did not submit version {frame + 1} in-frame on frame {frame}.");
                }
            }

            // Drain remaining in-flight GPU work and verify 100% of requested versions completed.
            for (var drain = 0; drain < 120; ++drain)
            {
                UnitySkiaRenderTextureSurface.CollectCompletedEventsFromPump();
                var allCompleted = true;
                for (var i = 0; i < count; ++i)
                {
                    var state = useParagraphBlock ? blockProducers![i].Freshness : labelProducers![i].Freshness;
                    allCompleted &= state.CompletedVersion == state.RequestedVersion;
                }
                if (allCompleted)
                {
                    break;
                }
                yield return null;
            }

            for (var i = 0; i < count; ++i)
            {
                var state = useParagraphBlock ? blockProducers![i].Freshness : labelProducers![i].Freshness;
                var requested = state.RequestedVersion - baseline[i].RequestedVersion;
                var accepted = state.AcceptedSubmissions - baseline[i].AcceptedSubmissions;
                var completed = state.Completions - baseline[i].Completions;
                var deferred = state.DeferredAttempts - baseline[i].DeferredAttempts;
                Assert.That(requested, Is.EqualTo(sampleFrames), $"{kindTag}[{i}] requested count");
                Assert.That(accepted, Is.EqualTo(sampleFrames), $"{kindTag}[{i}] 100% submission acceptance");
                Assert.That(completed, Is.EqualTo(sampleFrames), $"{kindTag}[{i}] 100% GPU completion");
                Assert.That(state.WindowCompletedVersions, Is.EqualTo(sampleFrames),
                    $"{kindTag}[{i}] 100% distinct version completion rate");
                Assert.That(deferred, Is.Zero, $"{kindTag}[{i}] 0 deferred attempts");
            }
        }

        private static void AssertNonBlankFrame(Camera camera,
            RenderTexture captureTarget,
            Texture2D readback,
            TextLabelRenderTextureProducer labelProducer,
            RawImage labelImage,
            TextBlockRenderTextureProducer blockProducer,
            TextBlock textBlock,
            string context)
        {
            Assert.That(labelProducer.HasOutput, Is.True, $"{context}: TextLabel HasOutput");
            Assert.That(labelImage.texture, Is.Not.Null, $"{context}: TextLabel RawImage.texture");
            Assert.That(labelImage.mainTexture, Is.Not.Null, $"{context}: TextLabel RawImage.mainTexture");

            Assert.That(blockProducer.HasOutput, Is.True, $"{context}: TextBlock HasOutput");
            Assert.That(textBlock.Texture, Is.Not.Null, $"{context}: TextBlock Texture");
            Assert.That(textBlock.mainTexture, Is.Not.Null, $"{context}: TextBlock mainTexture");

            camera.Render();
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = captureTarget;
                readback.ReadPixels(new Rect(0, 0, captureTarget.width, captureTarget.height), 0, 0);
                readback.Apply();
            }
            finally
            {
                RenderTexture.active = previous;
            }

            var pixels = readback.GetPixels32();
            var halfRow = captureTarget.height / 2;
            var topHalfLit = 0;
            var bottomHalfLit = 0;
            for (var y = 0; y < captureTarget.height; ++y)
            {
                var rowOffset = y * captureTarget.width;
                for (var x = 0; x < captureTarget.width; ++x)
                {
                    var pixel = pixels[rowOffset + x];
                    if (pixel.r <= 16 && pixel.g <= 16 && pixel.b <= 16)
                    {
                        continue;
                    }

                    if (y >= halfRow)
                    {
                        ++topHalfLit;
                    }
                    else
                    {
                        ++bottomHalfLit;
                    }
                }
            }

            Assert.That(topHalfLit, Is.GreaterThanOrEqualTo(32),
                $"{context}: TextLabel region rendered blank (litPixels={topHalfLit}).");
            Assert.That(bottomHalfLit, Is.GreaterThanOrEqualTo(32),
                $"{context}: TextBlock region rendered blank (litPixels={bottomHalfLit}).");
        }
    }
}
