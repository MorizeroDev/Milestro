using System.IO;
using System.Reflection;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Configuration;
using Milestro.Model;
using Milestro.Skia;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Canvas = UnityEngine.Canvas;

namespace Milestro.Tests
{
    public sealed class TextLabelGlyphMeshTests
    {
        private RenderSurfaceConfiguration previousConfiguration;
        private GameObject root;
        private bool previousFreshness;

        [SetUp]
        public void SetUp()
        {
            previousConfiguration = MilestroConfiguration.Configuration.RenderSurface;
            previousFreshness = TextPipelineDiagnostics.FreshnessEnabled;
            MilestroConfiguration.Configuration.RenderSurface = new RenderSurfaceConfiguration
            {
                EnableTextGlyphMesh = true
            };
        }

        [TearDown]
        public void TearDown()
        {
            if (root != null)
            {
                Object.DestroyImmediate(root);
            }
            MilestroConfiguration.Configuration.RenderSurface = previousConfiguration;
            TextPipelineDiagnostics.FreshnessEnabled = previousFreshness;
        }

        [TestCase((int)UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Skipped)]
        [TestCase((int)UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Failed)]
        public void NonDrawnCompletionKeepsPendingVersionUncompletedAndRetryPublishesItOnce(
            int statusValue)
        {
            var status = (UnitySkiaRenderTextureSurface.RenderSubmissionStatus)statusValue;
            TextPipelineDiagnostics.FreshnessEnabled = true;
            using var target = new TextLabelRenderTarget();
            target.Freshness.BeginWindow();
            target.Freshness.Request(10);
            target.Freshness.Prepare();
            target.Freshness.Accept();
            var completion = typeof(TextLabelRenderTarget).GetMethod("HandleRenderEventCompleted",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(completion, Is.Not.Null);

            completion.Invoke(target, new object[] { status });

            Assert.That(target.Freshness.CompletedVersion, Is.Zero);
            Assert.That(target.Freshness.Completions, Is.Zero);
            Assert.That(target.HasPendingWork, Is.True);
            Assert.That(Rebuild(target, "1234"), Is.True);
            Assert.That(target.Freshness.CompletedVersion, Is.EqualTo(1));
            Assert.That(target.Freshness.Completions, Is.EqualTo(1));
            target.MarkPaintChanged();
            Assert.That(Rebuild(target, "1234"), Is.True);
            Assert.That(target.Freshness.Completions, Is.EqualTo(2));
            Assert.That(target.Freshness.RequestedVersion, Is.EqualTo(1));
            Assert.That(target.Freshness.WindowCompletedVersions, Is.EqualTo(1));
            Assert.That(target.Freshness.WindowCarryoverCompletions, Is.Zero);
            target.Freshness.Request(11);
            target.Freshness.Prepare();
            target.Freshness.Accept();
            var beforeDispose = target.Freshness;
            target.Dispose();
            completion.Invoke(target, new object[] { UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn });
            Assert.That(target.Freshness.CompletedVersion, Is.EqualTo(beforeDispose.CompletedVersion));
            Assert.That(target.Freshness.Completions, Is.EqualTo(beforeDispose.Completions));
        }

        [Test]
        public void ComponentDisableAndDestroyDoNotInventContentVersionsOrCompletions()
        {
            TextPipelineDiagnostics.FreshnessEnabled = true;
            var text = CreateComponent();
            var producer = text.GetComponent<TextLabelRenderTextureProducer>();
            producer.RebuildOutput(false);
            var before = producer.Freshness;
            var target = (TextLabelRenderTarget)typeof(TextLabelRenderTextureProducer)
                .GetField("renderTarget", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(producer);

            producer.enabled = false;
            Assert.That(producer.Freshness.RequestedVersion, Is.EqualTo(before.RequestedVersion));
            producer.enabled = true;
            producer.RebuildOutput(false);
            Assert.That(producer.Freshness.RequestedVersion, Is.EqualTo(before.RequestedVersion));
            var beforeDestroy = producer.Freshness;
            Object.DestroyImmediate(root);
            Assert.That(target.Freshness.RequestedVersion, Is.EqualTo(beforeDestroy.RequestedVersion));
            Assert.That(target.Freshness.Completions, Is.EqualTo(beforeDestroy.Completions));
        }

        [Test]
        public void OptedInTargetBuildsMeshAndKeepsStaticOutput()
        {
            using var target = new TextLabelRenderTarget();
            Assert.That(Rebuild(target, "1234"), Is.True);
            Assert.That(target.HasOutput, Is.True);
            Assert.That(target.GlyphMeshOutput, Is.Not.Null);
            Assert.That(target.GlyphMeshOutput.Output.GlyphCount, Is.EqualTo(4));
            Assert.That(target.OutputTexture, Is.TypeOf<Texture2D>());
            Assert.That(target.OutputWidth, Is.EqualTo(240));
            Assert.That(target.OutputHeight, Is.EqualTo(60));
            var output = target.GlyphMeshOutput;
            var version = target.OutputVersion;

            Assert.That(Rebuild(target, "1234"), Is.True);

            Assert.That(target.GlyphMeshOutput, Is.SameAs(output));
            Assert.That(target.OutputVersion, Is.EqualTo(version));
            Assert.That(target.HasPendingWork, Is.False);
        }

        [Test]
        public void EmptyTextPublishesValidEmptyGeometry()
        {
            using var target = new TextLabelRenderTarget();
            Assert.That(Rebuild(target, ""), Is.True);
            Assert.That(target.HasOutput, Is.True);
            Assert.That(target.GlyphMeshOutput, Is.Not.Null);
            Assert.That(target.GlyphMeshOutput.Output.GlyphCount, Is.Zero);
            using var vertices = new VertexHelper();
            target.GlyphMeshOutput.Output.Populate(vertices, new Rect(0, 0, 240, 60), Color.white);
            Assert.That(vertices.currentVertCount, Is.Zero);
        }

        [Test]
        public void AlphaOnlyUpdateReusesLayoutAndCachedGlyphs()
        {
            using var target = new TextLabelRenderTarget();
            Assert.That(Rebuild(target, "1234"), Is.True);
            var layoutField = typeof(TextLabelRenderTarget).GetField("glyphLayout",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(layoutField, Is.Not.Null);
            var layout = layoutField.GetValue(target);
            var texture = target.OutputTexture;
            var rasterized = TextGlyphAtlas.RasterizedGlyphs;
            var oldOutput = target.GlyphMeshOutput;
            target.MarkPaintChanged();

            Assert.That(Rebuild(target, "1234", new Color(1f, 1f, 1f, 0.5f)), Is.True);

            Assert.That(layoutField.GetValue(target), Is.SameAs(layout));
            Assert.That(TextGlyphAtlas.RasterizedGlyphs, Is.EqualTo(rasterized));
            Assert.That(target.OutputTexture, Is.SameAs(texture));
            Assert.That(oldOutput.IsValid, Is.False);
            using var vertices = new VertexHelper();
            target.GlyphMeshOutput.Output.Populate(vertices, new Rect(0, 0, 240, 60), Color.white);
            var vertex = new UIVertex();
            vertices.PopulateUIVertex(ref vertex, 0);
            Assert.That(vertex.color, Is.EqualTo(new Color32(255, 255, 255, 128)));
        }

        [Test]
        public void ColoredSourceFallsBackAsWholeAndWhiteSourceReturnsToMesh()
        {
            using var target = new TextLabelRenderTarget();
            Assert.That(Rebuild(target, "1234"), Is.True);
            var previous = target.GlyphMeshOutput;
            Assert.That(previous, Is.Not.Null);
            var rasterized = TextGlyphAtlas.RasterizedGlyphs;
            target.MarkPaintChanged();
            Assert.That(Rebuild(target, "1234", Color.red), Is.True);
            Assert.That(target.GlyphMeshOutput, Is.Null);
            Assert.That(previous.IsValid, Is.False);
            AssertIsRenderSurfaceTexture(target.OutputTexture);
            Assert.That(TextGlyphAtlas.RasterizedGlyphs, Is.EqualTo(rasterized));
            target.MarkPaintChanged();
            Assert.That(Rebuild(target, "1234"), Is.True);
            Assert.That(target.GlyphMeshOutput, Is.Not.Null);
            Assert.That(TextGlyphAtlas.RasterizedGlyphs, Is.EqualTo(rasterized));
        }

        [Test]
        public void LabelsSharePrewarmedGlyphTexture()
        {
            using var first = new TextLabelRenderTarget();
            using var second = new TextLabelRenderTarget();
            Assert.That(Rebuild(first, "0123456789"), Is.True);
            first.MarkPaintChanged();
            Assert.That(Rebuild(first, "9876543210"), Is.True);
            var rasterized = TextGlyphAtlas.RasterizedGlyphs;

            Assert.That(Rebuild(second, "9876543210"), Is.True);

            Assert.That(second.OutputTexture, Is.SameAs(first.OutputTexture));
            Assert.That(TextGlyphAtlas.RasterizedGlyphs, Is.EqualTo(rasterized));
        }

        [Test]
        public void ChangingPrewarmedDigitsReusesSnapshotWithoutRasterOrUpload()
        {
            using var target = new TextLabelRenderTarget();
            Assert.That(Rebuild(target, "0123456789"), Is.True);
            var corpus = new[] { "1234", "9876", "543210", "0" };
            foreach (var content in corpus)
            {
                target.MarkPaintChanged();
                Assert.That(Rebuild(target, content), Is.True);
            }
            TextGlyphAtlas.Flush();
            var snapshotField = typeof(TextLabelRenderTarget).GetField("glyphTextSnapshot",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(snapshotField, Is.Not.Null);
            var snapshot = snapshotField.GetValue(target);
            var layoutField = typeof(TextLabelRenderTarget).GetField("glyphLayout",
                BindingFlags.Instance | BindingFlags.NonPublic);
            var layout = layoutField.GetValue(target);
            var rasterized = TextGlyphAtlas.RasterizedGlyphs;
            var uploads = TextGlyphAtlas.Uploads;

            foreach (var content in corpus)
            {
                target.MarkPaintChanged();
                Assert.That(Rebuild(target, content), Is.True);
                TextGlyphAtlas.Flush();
                Assert.That(snapshotField.GetValue(target), Is.SameAs(snapshot));
                Assert.That(layoutField.GetValue(target), Is.SameAs(layout));
                Assert.That(target.GlyphMeshOutput.Output.GlyphCount, Is.EqualTo(content.Length));
            }

            Assert.That(TextGlyphAtlas.RasterizedGlyphs, Is.EqualTo(rasterized));
            Assert.That(TextGlyphAtlas.Uploads, Is.EqualTo(uploads));
        }

        [Test]
        public void AtlasViewInvalidatesOnOwnerMutationAndDisposal()
        {
            using var target = new TextLabelRenderTarget();
            Assert.That(Rebuild(target, "1234"), Is.True);
            var source = (ReusableTextDrawSnapshot)typeof(TextLabelRenderTarget)
                .GetField("glyphTextSnapshot", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
            using var view = new GlyphLayoutSnapshot();
            Assert.That(view.RefreshAtlasView(source), Is.True);
            using var owned = GlyphLayoutSnapshot.TryCreate(source);
            for (var index = 0; index < view.GlyphCount; ++index)
            {
                var actual = view.GetAtlasGlyph(index);
                var expected = owned.GetGlyph(index);
                Assert.That(actual.GlyphId, Is.EqualTo(expected.GlyphId));
                Assert.That(actual.X, Is.EqualTo(expected.X));
                Assert.That(actual.Y, Is.EqualTo(expected.Y));
                Assert.That(actual.TypefaceId, Is.EqualTo(expected.TypefaceId));
                Assert.That(actual.FontFlags, Is.EqualTo(expected.FontFlags));
                Assert.That(actual.FontSize, Is.EqualTo(expected.FontSize));
            }
            Assert.Throws<System.InvalidOperationException>(() => view.GetGlyph(0));
            source.UpdateText(new byte[] { 57 }, 0, 1);
            Assert.That(view.IsValid, Is.False);
            Assert.Throws<System.ObjectDisposedException>(() => view.GetGlyph(0));
            Assert.Throws<System.ObjectDisposedException>(() => view.GetAtlasGlyph(0));
            Assert.That(view.TryGetRasterBounds(0, 1, 0, 0, out _), Is.False);
            Assert.That(owned.GlyphCount, Is.EqualTo(4));
            Assert.That(view.RefreshAtlasView(source), Is.True);
            Assert.That(view.GlyphCount, Is.EqualTo(1));
            source.Dispose();
            Assert.That(view.IsValid, Is.False);
            Assert.That(view.RefreshAtlasView(source), Is.False);
            view.Dispose();
            Assert.Throws<System.ObjectDisposedException>(() => view.RefreshAtlasView(source));
        }

        [Test]
        public void AtlasViewSurvivesCapacityGrowthFontReplacementAndEmptyUpdates()
        {
            using var target = new TextLabelRenderTarget();
            Assert.That(Rebuild(target, "12"), Is.True);
            var sourceField = typeof(TextLabelRenderTarget).GetField("glyphTextSnapshot",
                BindingFlags.Instance | BindingFlags.NonPublic);
            var layoutField = typeof(TextLabelRenderTarget).GetField("glyphLayout",
                BindingFlags.Instance | BindingFlags.NonPublic);
            var originalSource = (ReusableTextDrawSnapshot)sourceField.GetValue(target);
            var view = (GlyphLayoutSnapshot)layoutField.GetValue(target);
            using var observer = new GlyphLayoutSnapshot();
            Assert.That(observer.RefreshAtlasView(originalSource), Is.True);

            var expandedText = new string('1', originalSource.Capacity + 1);
            target.MarkPaintChanged();
            Assert.That(Rebuild(target, expandedText), Is.True);
            Assert.That(layoutField.GetValue(target), Is.SameAs(view));
            Assert.That(originalSource.IsAlive, Is.False);
            Assert.That(observer.IsValid, Is.False);
            Assert.That(view.IsValid, Is.True);
            Assert.That(view.GlyphCount, Is.EqualTo(expandedText.Length));
            var expandedSource = (ReusableTextDrawSnapshot)sourceField.GetValue(target);
            Assert.That(expandedSource.Capacity, Is.GreaterThanOrEqualTo(expandedText.Length));
            using (var owned = GlyphLayoutSnapshot.TryCreate(expandedSource))
            {
                Assert.That(view.GetAtlasGlyph(expandedText.Length - 1).X,
                    Is.EqualTo(owned.GetGlyph(expandedText.Length - 1).X));
            }

            Assert.That(observer.RefreshAtlasView(expandedSource), Is.True);
            target.MarkPaintChanged();
            Assert.That(target.Rebuild(new Vector2Int(240, 60), ColorSpace.Gamma,
                Settings("98", Color.white).WithFontSize(27f), false, 1f, null,
                allowGlyphMesh: true), Is.True);
            Assert.That(layoutField.GetValue(target), Is.SameAs(view));
            Assert.That(expandedSource.IsAlive, Is.False);
            Assert.That(observer.IsValid, Is.False);
            Assert.That(view.IsValid, Is.True);
            Assert.That(view.GetAtlasGlyph(0).FontSize, Is.EqualTo(27f));
            var replacementSource = (ReusableTextDrawSnapshot)sourceField.GetValue(target);

            foreach (var content in new[] { "", "7" })
            {
                target.MarkPaintChanged();
                Assert.That(target.Rebuild(new Vector2Int(240, 60), ColorSpace.Gamma,
                    Settings(content, Color.white).WithFontSize(27f), false, 1f, null,
                    allowGlyphMesh: true), Is.True);
                Assert.That(layoutField.GetValue(target), Is.SameAs(view));
                Assert.That(sourceField.GetValue(target), Is.SameAs(replacementSource));
                Assert.That(view.IsValid, Is.True);
                Assert.That(view.GlyphCount, Is.EqualTo(content.Length));
                if (content.Length == 0)
                {
                    Assert.Throws<System.ArgumentOutOfRangeException>(() => view.GetAtlasGlyph(0));
                }
                else
                {
                    Assert.That(view.GetAtlasGlyph(0).X, Is.Zero);
                    Assert.That(view.GetAtlasGlyph(0).FontSize, Is.EqualTo(27f));
                }
            }
        }

        [Test]
        public void RepeatedUpdatesKeepOtherLabelsStableAndRetiredOutputsEmpty()
        {
            using var stable = new TextLabelRenderTarget();
            using var changing = new TextLabelRenderTarget();
            Assert.That(Rebuild(stable, "12345678"), Is.True);
            Assert.That(Rebuild(changing, "87654321"), Is.True);
            var stableOutput = stable.GlyphMeshOutput.Output;
            var retiredOutput = changing.GlyphMeshOutput.Output;
            using var vertices = new VertexHelper();
            var display = new Rect(0f, 0f, 240f, 60f);
            stableOutput.Populate(vertices, display, Color.white);
            var originalVertex = new UIVertex();
            vertices.PopulateUIVertex(ref originalVertex, 0);

            foreach (var content in new[] { "1", "1234567", "", "98", "12345678" })
            {
                changing.MarkPaintChanged();
                Assert.That(Rebuild(changing, content), Is.True);
                changing.GlyphMeshOutput.Output.Populate(vertices, display, Color.white);
                Assert.That(vertices.currentVertCount, Is.EqualTo(content.Length * 4));
                retiredOutput.Dispose();
                retiredOutput.Populate(vertices, display, Color.white);
                Assert.That(vertices.currentVertCount, Is.Zero);
                Assert.That(retiredOutput.IsValid, Is.False);
                stableOutput.Populate(vertices, display, Color.white);
                Assert.That(vertices.currentVertCount, Is.EqualTo(32));
                var vertex = new UIVertex();
                vertices.PopulateUIVertex(ref vertex, 0);
                Assert.That(vertex.position, Is.EqualTo(originalVertex.position));
                Assert.That(vertex.uv0, Is.EqualTo(originalVertex.uv0));
                Assert.That(vertex.color, Is.EqualTo(originalVertex.color));
            }
        }

        [Test]
        public void NoAllocModeReleasesMeshAndManagedModeCanRestoreIt()
        {
            using var target = new TextLabelRenderTarget();
            Assert.That(Rebuild(target, "1234"), Is.True);
            var previous = target.GlyphMeshOutput;

            target.EnsureNoAllocCapacity(32);

            Assert.That(target.UsesManagedStringText, Is.False);
            Assert.That(target.GlyphMeshOutput, Is.Null);
            Assert.That(previous.IsValid, Is.False);
            Assert.That(target.UseManagedStringText(), Is.True);
            Assert.That(Rebuild(target, "1234"), Is.True);
            Assert.That(target.GlyphMeshOutput.IsValid, Is.True);
        }

        [Test]
        public void DirectUtf8UpdateAlsoLeavesGlyphMeshMode()
        {
            using var target = new TextLabelRenderTarget();
            Assert.That(Rebuild(target, "1234"), Is.True);
            var previous = target.GlyphMeshOutput;
            var bytes = System.Text.Encoding.UTF8.GetBytes("5678");

            target.SetTextUtf8NoAlloc(new Vector2Int(240, 60), ColorSpace.Gamma,
                Settings("1234", Color.white), false, 1f, null, bytes, 0, bytes.Length);

            Assert.That(target.UsesManagedStringText, Is.False);
            Assert.That(target.GlyphMeshOutput, Is.Null);
            Assert.That(previous.IsValid, Is.False);
        }

        [Test]
        public void ComponentPublishesChildLayerAndTintAndCleansUp()
        {
            var text = CreateComponent();
            var producer = text.GetComponent<TextLabelRenderTextureProducer>();
            producer.RebuildOutput(false);
            var graphic = text.GetComponentInChildren<TextGlyphMeshGraphic>(true);
            Assert.That(graphic, Is.Not.Null);
            Assert.That(graphic.gameObject.layer, Is.EqualTo(text.gameObject.layer));
            Assert.That(text.GetComponent<RawImage>().enabled, Is.False);
            text.GetComponent<RawImage>().color = Color.green;
            Canvas.ForceUpdateCanvases();
            graphic.Rebuild(CanvasUpdate.PreRender);
            var mesh = graphic.canvasRenderer.GetMesh();
            Assert.That(mesh.vertexCount, Is.EqualTo(16));
            foreach (var vertexColor in mesh.colors32)
            {
                Assert.That(vertexColor, Is.EqualTo(new Color32(0, 255, 0, 255)));
            }

            text.enabled = false;
            Assert.That(graphic.enabled, Is.False);
            Assert.That(text.GetComponent<RawImage>().texture, Is.Null);
            text.enabled = true;
            Assert.That(graphic.enabled, Is.True);
            Object.DestroyImmediate(text);
            Assert.That(graphic == null, Is.True);
        }

        [Test]
        public void QueuedPreparationPublishesChildBeforeTheSameCanvasRender()
        {
            var text = CreateComponent();
            var producer = text.GetComponent<TextLabelRenderTextureProducer>();

            Canvas.ForceUpdateCanvases();

            var graphic = text.GetComponentInChildren<TextGlyphMeshGraphic>(true);
            Assert.That(producer.GlyphMeshOutput, Is.Not.Null);
            Assert.That(graphic, Is.Not.Null);
            Assert.That(graphic.enabled, Is.True);
            Assert.That(text.GetComponent<RawImage>().enabled, Is.False);
            Assert.That(graphic.canvasRenderer.GetMesh().vertexCount, Is.EqualTo(16));
        }

        [Test]
        public void GlyphPresentationRendersBeforeExistingChildOverlays()
        {
            var text = CreateComponent();
            var group = text.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.childControlWidth = true;
            group.childForceExpandWidth = false;
            var overlay = new GameObject("Existing Overlay", typeof(RectTransform), typeof(Image),
                typeof(LayoutElement));
            overlay.GetComponent<LayoutElement>().preferredWidth = 40f;
            overlay.transform.SetParent(text.transform, false);

            Canvas.ForceUpdateCanvases();

            var graphic = text.GetComponentInChildren<TextGlyphMeshGraphic>(true);
            Assert.That(graphic, Is.Not.Null);
            Assert.That(graphic.transform.GetSiblingIndex(), Is.LessThan(overlay.transform.GetSiblingIndex()));
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)text.transform);
            Assert.That(graphic.rectTransform.rect.width, Is.EqualTo(((RectTransform)text.transform).rect.width));
            Assert.That(((RectTransform)overlay.transform).rect.width, Is.EqualTo(40f));
        }

        [Test]
        public void DeferredChildReceivesHardMaskDuringItsFirstCanvasRender()
        {
            var text = CreateComponent();
            var mask = root.AddComponent<RectMask2D>();
            mask.PerformClipping();

            Canvas.ForceUpdateCanvases();

            var graphic = text.GetComponentInChildren<TextGlyphMeshGraphic>(true);
            Assert.That(graphic, Is.Not.Null);
            Assert.That(graphic.canvasRenderer.hasRectClipping, Is.True);
        }

        [Test]
        public void ChildPreservesMaskabilityAndCanvasRendererTint()
        {
            var text = CreateComponent();
            text.GetComponent<TextLabelRenderTextureProducer>().RebuildOutput(false);
            var image = text.GetComponent<RawImage>();
            var graphic = text.GetComponentInChildren<TextGlyphMeshGraphic>(true);
            Assert.That(graphic, Is.Not.Null);
            image.maskable = false;
            var rendererColor = new Color(0.4f, 0.5f, 0.6f, 1f);
            image.canvasRenderer.SetColor(rendererColor);
            text.gameObject.layer = 0;

            Canvas.ForceUpdateCanvases();

            Assert.That(graphic.maskable, Is.False);
            Assert.That(graphic.canvasRenderer.GetColor(), Is.EqualTo(rendererColor));
            Assert.That(graphic.gameObject.layer, Is.EqualTo(0));
        }

        [Test]
        public void PresentationOpacityRejectsMeshAndRestoresAtRenderDeadline()
        {
            var text = CreateComponent();
            var producer = text.GetComponent<TextLabelRenderTextureProducer>();
            var image = text.GetComponent<RawImage>();
            producer.RebuildOutput(false);
            Assert.That(producer.GlyphMeshOutput, Is.Not.Null);
            image.color = new Color(1f, 1f, 1f, 0.5f);
            Assert.That(text.SupportsGlyphMesh, Is.False);
            image.color = Color.white;
            image.canvasRenderer.SetAlpha(0.5f);
            Assert.That(text.SupportsGlyphMesh, Is.False);
            image.canvasRenderer.SetAlpha(1f);
            var group = root.AddComponent<CanvasGroup>();
            group.alpha = 0.5f;

            Canvas.ForceUpdateCanvases();

            Assert.That(text.SupportsGlyphMesh, Is.False);
            Assert.That(producer.GlyphMeshOutput, Is.Null);
            group.alpha = 1f;
            Canvas.ForceUpdateCanvases();
            Assert.That(text.SupportsGlyphMesh, Is.True);
            Assert.That(producer.GlyphMeshOutput, Is.Not.Null);
        }

        [Test]
        public void SoftAncestorMaskRejectsMeshOnlyWhenMaskingApplies()
        {
            var text = CreateComponent();
            var image = text.GetComponent<RawImage>();
            var mask = root.AddComponent<RectMask2D>();
            Assert.That(text.SupportsGlyphMesh, Is.True);

            mask.softness = new Vector2Int(4, 0);
            Assert.That(text.SupportsGlyphMesh, Is.False);
            image.maskable = false;
            Assert.That(text.SupportsGlyphMesh, Is.True);
            image.maskable = true;
            mask.enabled = false;
            Assert.That(text.SupportsGlyphMesh, Is.True);
            mask.enabled = true;
            mask.softness = Vector2Int.zero;
            Assert.That(text.SupportsGlyphMesh, Is.True);
        }

        [Test]
        public void ComponentCapabilityTracksRaycastMaskAndCustomMaterial()
        {
            var text = CreateComponent();
            var image = text.GetComponent<RawImage>();
            Assert.That(text.SupportsGlyphMesh, Is.True);
            image.raycastTarget = true;
            Assert.That(text.SupportsGlyphMesh, Is.False);
            image.raycastTarget = false;
            var mask = text.gameObject.AddComponent<Mask>();
            Assert.That(text.SupportsGlyphMesh, Is.False);
            Object.DestroyImmediate(mask);
            Assert.That(text.SupportsGlyphMesh, Is.True);
            var material = new Material(image.defaultMaterial);
            try
            {
                image.material = material;
                Assert.That(text.SupportsGlyphMesh, Is.False);
                image.material = null;
                Assert.That(text.SupportsGlyphMesh, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(material);
            }
        }

        [Test]
        public void DefaultTextureMaterialIsOwnedOnlyWhileEnabledAndCustomMaterialIsPreserved()
        {
            var text = CreateComponent();
            var image = text.GetComponent<RawImage>();
            Assert.That(image.material.shader.name, Is.EqualTo("Milestro/TextPremultiplied"));
            text.enabled = false;
            Assert.That(image.material, Is.SameAs(image.defaultMaterial));
            text.enabled = true;
            Assert.That(image.material.shader.name, Is.EqualTo("Milestro/TextPremultiplied"));
            var customMaterial = new Material(image.defaultMaterial);
            try
            {
                image.material = customMaterial;
                text.enabled = false;
                Assert.That(image.material, Is.SameAs(customMaterial));
                text.enabled = true;
                Assert.That(image.material, Is.SameAs(customMaterial));
                Assert.That(text.SupportsGlyphMesh, Is.False);
            }
            finally
            {
                image.material = null;
                Object.DestroyImmediate(customMaterial);
            }
        }

        [Test]
        public void MixedFontFallbackResolvesFamilyListInGlyphMeshMeasurementAndEmojiFallback()
        {
            RegisterTestFont("LiberationSans-Bold.ttf.bytes");
            RegisterTestFont("SourceHanSans-VF.otf.woff2.bytes");
            RegisterTestFont("NotoColorEmoji.ttf.bytes");

            using var latinOnly = FontRegistry.ResolveFont("\"Liberation Sans\"", fallbackToSystem: false);
            using var fallbackChain = FontRegistry.ResolveFont(
                "\"Liberation Sans\", \"Source Han Sans VF\"",
                fallbackToSystem: false);
            Assert.That(fallbackChain.MeasureText("12 天 34").AdvanceX,
                Is.Not.EqualTo(latinOnly.MeasureText("12 天 34").AdvanceX));

            using (var intrinsicNoFallback = new TextLabelIntrinsicMeasurement(
                       "天", "\"Liberation Sans\"", FontWeight.Normal, false))
            using (var intrinsicWithFallback = new TextLabelIntrinsicMeasurement(
                       "天", "\"Liberation Sans\", \"Source Han Sans VF\"", FontWeight.Normal, false))
            {
                var tofuMetrics = intrinsicNoFallback.Measure(20f, 240f);
                var resolvedMetrics = intrinsicWithFallback.Measure(20f, 240f);
                Assert.That(resolvedMetrics.MaxContentWidth, Is.GreaterThan(0f));
                Assert.That(resolvedMetrics.MaxContentWidth, Is.Not.EqualTo(tofuMetrics.MaxContentWidth));
            }

            using var target = new TextLabelRenderTarget();
            var outlineSettings = new TextLabelRenderTargetSettings(
                "12 天 34",
                "\"Liberation Sans\", \"Source Han Sans VF\"",
                FontWeight.Normal,
                20f,
                Color.white,
                new RectOffset(),
                TextLabelHorizontalAlign.Left,
                TextLabelVerticalAlign.Top,
                false);
            Assert.That(target.Rebuild(new Vector2Int(240, 60), ColorSpace.Gamma,
                outlineSettings, false, 1f, null, allowGlyphMesh: true), Is.True);
            Assert.That(target.GlyphMeshOutput, Is.Not.Null);
            Assert.That(target.GlyphMeshOutput.IsValid, Is.True);

            var layoutField = typeof(TextLabelRenderTarget).GetField("glyphLayout",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(layoutField, Is.Not.Null);
            var view = (GlyphLayoutSnapshot)layoutField.GetValue(target);
            Assert.That(view, Is.Not.Null);
            Assert.That(view.GlyphCount, Is.EqualTo(7));
            var latinTypefaceId = view.GetAtlasGlyph(0).TypefaceId;
            var cjkTypefaceId = view.GetAtlasGlyph(3).TypefaceId;
            Assert.That(cjkTypefaceId, Is.Not.EqualTo(latinTypefaceId));
            for (var index = 0; index < view.GlyphCount; ++index)
            {
                Assert.That(view.GetAtlasGlyph(index).GlyphId, Is.Not.Zero);
            }

            // Switching between single-run and multi-run layouts reuses the same atlas view instance.
            target.MarkPaintChanged();
            var singleRunSettings = new TextLabelRenderTargetSettings(
                "1234",
                "\"Liberation Sans\", \"Source Han Sans VF\"",
                FontWeight.Normal,
                20f,
                Color.white,
                new RectOffset(),
                TextLabelHorizontalAlign.Left,
                TextLabelVerticalAlign.Top,
                false);
            Assert.That(target.Rebuild(new Vector2Int(240, 60), ColorSpace.Gamma,
                singleRunSettings, false, 1f, null, allowGlyphMesh: true), Is.True);
            Assert.That(layoutField.GetValue(target), Is.SameAs(view));
            Assert.That(view.GlyphCount, Is.EqualTo(4));

            target.MarkPaintChanged();
            Assert.That(target.Rebuild(new Vector2Int(240, 60), ColorSpace.Gamma,
                outlineSettings, false, 1f, null, allowGlyphMesh: true), Is.True);
            Assert.That(layoutField.GetValue(target), Is.SameAs(view));
            Assert.That(view.GlyphCount, Is.EqualTo(7));

            // Color emoji fallback run automatically switches presentation to Skia RenderTexture.
            target.MarkPropertiesChanged();
            var emojiSettings = new TextLabelRenderTargetSettings(
                "Hi \uD83D\uDE00",
                "\"Liberation Sans\", \"Noto Color Emoji\"",
                FontWeight.Normal,
                20f,
                Color.white,
                new RectOffset(),
                TextLabelHorizontalAlign.Left,
                TextLabelVerticalAlign.Top,
                false);
            Assert.That(target.Rebuild(new Vector2Int(240, 60), ColorSpace.Gamma,
                emojiSettings, false, 1f, null, allowGlyphMesh: true), Is.True);
            Assert.That(target.GlyphMeshOutput, Is.Null);
            AssertIsRenderSurfaceTexture(target.OutputTexture);
        }

        private static void AssertIsRenderSurfaceTexture(Texture texture)
        {
            var expectedSurfaceType = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Direct3D12
                ? typeof(Texture2D)
                : typeof(RenderTexture);
            Assert.That(texture, Is.TypeOf(expectedSurfaceType));
            if (texture is Texture2D d3d12Surface)
            {
                Assert.That(d3d12Surface.format, Is.Not.EqualTo(TextureFormat.Alpha8));
            }
        }

        private static void RegisterTestFont(string fileName)
        {
            for (var directory = new DirectoryInfo(Application.dataPath); directory != null;
                 directory = directory.Parent)
            {
                var path = System.IO.Path.Combine(directory.FullName, "tests", "data", "font", fileName);
                if (!File.Exists(path))
                {
                    continue;
                }

                FontRegistry.RegisterFontFromPath(path);
                return;
            }

            Assert.Fail($"The text fixture requires tests/data/font/{fileName}.");
        }

        private TextLabel CreateComponent()
        {
            root = new GameObject("Slim Glyph Canvas", typeof(RectTransform), typeof(Canvas));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var child = new GameObject("Slim Glyph Text", typeof(RectTransform), typeof(RawImage));
            child.SetActive(false);
            child.layer = 5;
            child.transform.SetParent(root.transform, false);
            ((RectTransform)child.transform).sizeDelta = new Vector2(240f, 60f);
            var text = child.AddComponent<TextLabel>();
            text.Configure("1234", 20f, TextLabelHorizontalAlign.Left, Color.white);
            child.SetActive(true);
            return text;
        }

        private static bool Rebuild(TextLabelRenderTarget target, string content, Color? color = null)
        {
            return target.Rebuild(new Vector2Int(240, 60), ColorSpace.Gamma,
                Settings(content, color ?? Color.white), false, 1f, null, allowGlyphMesh: true);
        }

        private static TextLabelRenderTargetSettings Settings(string content, Color color)
        {
            return new TextLabelRenderTargetSettings(content,
                TextLabelRenderTextureProducer.DefaultFontFamily, FontWeight.Normal, 20f,
                color, new RectOffset(), TextLabelHorizontalAlign.Left,
                TextLabelVerticalAlign.Top, true);
        }
    }
}
