using Milestro.Components;
using Milestro.Model;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Tests
{
    public sealed class RenderTextureGraphicTests
    {
        private GameObject root;
        private Texture2D texture;
        private TextGradientAsset preset;

        [TearDown]
        public void TearDown()
        {
            if (preset != null)
            {
                Object.DestroyImmediate(preset);
            }

            if (texture != null)
            {
                Object.DestroyImmediate(texture);
            }

            if (root != null)
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TextBlockWithoutOutputDoesNotBuildFallbackQuad()
        {
            root = new GameObject("Test Canvas", typeof(RectTransform), typeof(Canvas));
            var textObject = new GameObject("Text Block", typeof(RectTransform));
            textObject.transform.SetParent(root.transform, false);
            ((RectTransform)textObject.transform).sizeDelta = new Vector2(400, 100);
            var textBlock = textObject.AddComponent<TextBlock>();
            textBlock.Texture = null;

            textBlock.Rebuild(CanvasUpdate.PreRender);

            Assert.That(textBlock.canvasRenderer.GetMesh().vertexCount, Is.Zero);
        }

        [Test]
        public void TextBlockColorChangesSourceTextIndependentlyOfGraphicTint()
        {
            var textBlock = CreateTextBlock();
            var sourceColor = new Color(0.2f, 0.4f, 0.6f, 0.8f);
            var tint = new Color(0.5f, 0.25f, 1f, 0.75f);
            textBlock.color = sourceColor;
            ((Graphic)textBlock).color = tint;

            Assert.That(textBlock.GetComponent<Milestro.Components.Internal.TextBlockRenderTextureProducer>()
                .textStyle.textColor, Is.EqualTo(sourceColor));
            Assert.That(textBlock.color, Is.EqualTo(sourceColor));
            var (_, colors) = RebuildMesh(textBlock);
            foreach (var vertexColor in colors)
            {
                AssertColorClose(vertexColor, tint);
            }

            textBlock.color = Color.red;
            Assert.That(((Graphic)textBlock).color, Is.EqualTo(tint));
        }

        [Test]
        public void DisabledColorGradientKeepsUniformVertexColors()
        {
            var textBlock = CreateTextBlock();
            ((Graphic)textBlock).color = Color.white;

            var (vertices, colors) = RebuildMesh(textBlock);

            Assert.That(vertices, Has.Length.EqualTo(4));
            foreach (var vertexColor in colors)
            {
                AssertColorClose(vertexColor, Color.white);
            }
        }

        [Test]
        public void FourCornersGradientAppliesPerCornerColors()
        {
            var textBlock = CreateTextBlock();
            ((Graphic)textBlock).color = Color.white;
            textBlock.enableColorGradient = true;
            textBlock.colorGradient = TextGradient.ForCorners(new TextColorGradient(
                Color.red,
                Color.green,
                Color.blue,
                Color.yellow));

            var (vertices, colors) = RebuildMesh(textBlock);

            Assert.That(vertices, Has.Length.EqualTo(4));
            AssertColorClose(CornerColor(vertices, colors, left: true, top: true), Color.red);
            AssertColorClose(CornerColor(vertices, colors, left: false, top: true), Color.green);
            AssertColorClose(CornerColor(vertices, colors, left: true, top: false), Color.blue);
            AssertColorClose(CornerColor(vertices, colors, left: false, top: false), Color.yellow);
        }

        [Test]
        public void FourCornersGradientMultipliesGraphicColor()
        {
            var textBlock = CreateTextBlock();
            ((Graphic)textBlock).color = new Color(0.5f, 0.25f, 1f, 1f);
            textBlock.enableColorGradient = true;
            textBlock.colorGradient = TextGradient.ForCorners(new TextColorGradient(
                Color.white,
                Color.white,
                Color.white,
                Color.white));

            var (_, colors) = RebuildMesh(textBlock);

            foreach (var vertexColor in colors)
            {
                AssertColorClose(vertexColor, new Color(0.5f, 0.25f, 1f, 1f));
            }
        }

        [Test]
        public void GradientPresetAssetOverridesInlineGradient()
        {
            var textBlock = CreateTextBlock();
            ((Graphic)textBlock).color = Color.white;
            textBlock.enableColorGradient = true;
            textBlock.colorGradient = TextGradient.ForCorners(new TextColorGradient(
                Color.red,
                Color.red,
                Color.red,
                Color.red));
            preset = ScriptableObject.CreateInstance<TextGradientAsset>();
            preset.Gradient = TextGradient.ForCorners(new TextColorGradient(
                Color.green,
                Color.green,
                Color.green,
                Color.green));
            textBlock.colorGradientPreset = preset;

            var (_, colors) = RebuildMesh(textBlock);

            foreach (var vertexColor in colors)
            {
                AssertColorClose(vertexColor, Color.green);
            }
        }

        [Test]
        public void LinearGradientZeroAngleFillsLeftToRight()
        {
            var textBlock = CreateTextBlock();
            ((Graphic)textBlock).color = Color.white;
            textBlock.enableColorGradient = true;
            textBlock.colorGradient = TextGradient.Linear(CreateTwoStopGradient(Color.red, Color.blue), 0f);

            var (vertices, colors) = RebuildMesh(textBlock);

            AssertColorClose(EdgeColor(vertices, colors, horizontal: true, nearSide: true), Color.red);
            AssertColorClose(EdgeColor(vertices, colors, horizontal: true, nearSide: false), Color.blue);
        }

        [Test]
        public void LinearGradientNinetyDegreesFillsTopToBottom()
        {
            var textBlock = CreateTextBlock();
            ((Graphic)textBlock).color = Color.white;
            textBlock.enableColorGradient = true;
            textBlock.colorGradient = TextGradient.Linear(CreateTwoStopGradient(Color.red, Color.blue), 90f);

            var (vertices, colors) = RebuildMesh(textBlock);

            AssertColorClose(EdgeColor(vertices, colors, horizontal: false, nearSide: true), Color.red);
            AssertColorClose(EdgeColor(vertices, colors, horizontal: false, nearSide: false), Color.blue);
        }

        [Test]
        public void RadialGradientReachesLastStopAtCorners()
        {
            var textBlock = CreateTextBlock();
            ((Graphic)textBlock).color = Color.white;
            textBlock.enableColorGradient = true;
            textBlock.colorGradient = TextGradient.Radial(CreateTwoStopGradient(Color.white, Color.black));

            var (vertices, colors) = RebuildMesh(textBlock);

            AssertColorClose(InnermostColor(vertices, colors), Color.white);
            AssertColorClose(CornerColor(vertices, colors, left: true, top: true), Color.black);
            AssertColorClose(CornerColor(vertices, colors, left: false, top: false), Color.black);
        }

        [Test]
        public void GradientMeshResolutionControlsVertexCount()
        {
            var textBlock = CreateTextBlock();
            ((Graphic)textBlock).color = Color.white;
            textBlock.enableColorGradient = true;
            var gradient = TextGradient.Linear(CreateTwoStopGradient(Color.red, Color.blue), 0f);
            gradient.MeshResolution = 4;
            textBlock.colorGradient = gradient;

            var (vertices, _) = RebuildMesh(textBlock);

            Assert.That(vertices, Has.Length.EqualTo(25));
        }

        [TestCase(TextWidthMode.Fixed, TextGradientMode.FourCorners)]
        [TestCase(TextWidthMode.Fixed, TextGradientMode.Linear)]
        [TestCase(TextWidthMode.Fixed, TextGradientMode.Radial)]
        [TestCase(TextWidthMode.MaxContent, TextGradientMode.FourCorners)]
        [TestCase(TextWidthMode.MaxContent, TextGradientMode.Linear)]
        [TestCase(TextWidthMode.MaxContent, TextGradientMode.Radial)]
        [TestCase(TextWidthMode.FitContent, TextGradientMode.FourCorners)]
        [TestCase(TextWidthMode.FitContent, TextGradientMode.Linear)]
        [TestCase(TextWidthMode.FitContent, TextGradientMode.Radial)]
        public void LayoutElementPreservesGradientColorsAndAtlasUvs(TextWidthMode widthMode,
            TextGradientMode gradientMode)
        {
            var textBlock = CreateTextBlock();
            var layout = textBlock.gameObject.AddComponent<TextBlockLayoutElement>();
            layout.widthMode = widthMode;
            layout.heightMode = TextHeightMode.Fixed;
            textBlock.SetFlowModeActive(true);
            textBlock.SetFlowVisibleRange(true, 0f, 100f);
            textBlock.Texture = texture;
            textBlock.UvRect = new Rect(0.2f, 0.3f, 0.4f, 0.5f);
            ((Graphic)textBlock).color = new Color(0.8f, 0.6f, 0.4f, 0.5f);
            textBlock.enableColorGradient = true;
            textBlock.colorGradient = CreateGradient(gradientMode);

            var (vertices, colors) = RebuildMesh(textBlock);

            AssertGradientMatchesRect(textBlock, vertices, colors);
            var mesh = textBlock.canvasRenderer.GetMesh();
            Assert.That(mesh.uv[0].x, Is.EqualTo(0.2f).Within(0.0001f));
            Assert.That(mesh.uv[0].y, Is.EqualTo(0.3f).Within(0.0001f));
            var expectedVertices = gradientMode == TextGradientMode.FourCorners ? 4 : 289;
            Assert.That(vertices, Has.Length.EqualTo(expectedVertices));
        }

        [TestCase(TextGradientMode.FourCorners)]
        [TestCase(TextGradientMode.Linear)]
        [TestCase(TextGradientMode.Radial)]
        public void VisibleSliceKeepsGradientAnchoredToFullRect(TextGradientMode gradientMode)
        {
            var textBlock = CreateTextBlock();
            textBlock.gameObject.AddComponent<TextBlockLayoutElement>();
            textBlock.SetFlowModeActive(true);
            textBlock.SetFlowVisibleRange(true, 25f, 75f);
            textBlock.Texture = texture;
            textBlock.enableColorGradient = true;
            textBlock.colorGradient = CreateGradient(gradientMode);

            var (vertices, colors) = RebuildMesh(textBlock);

            AssertGradientMatchesRect(textBlock, vertices, colors);
            var bounds = textBlock.canvasRenderer.GetMesh().bounds;
            Assert.That(bounds.size.y, Is.EqualTo(50f));
            textBlock.SetFlowVisibleRange(true, 0f, 50f);
            textBlock.Texture = texture;
            (vertices, colors) = RebuildMesh(textBlock);
            AssertGradientMatchesRect(textBlock, vertices, colors);
        }

        private static TextGradient CreateGradient(TextGradientMode mode)
        {
            if (mode == TextGradientMode.Linear)
                return TextGradient.Linear(CreateTwoStopGradient(Color.red, Color.blue), 90f);
            if (mode == TextGradientMode.Radial)
                return TextGradient.Radial(CreateTwoStopGradient(Color.white, Color.black));
            return TextGradient.ForCorners(new TextColorGradient(
                Color.red, Color.green, Color.blue, Color.yellow));
        }

        private static void AssertGradientMatchesRect(TextBlock textBlock, Vector3[] vertices, Color32[] colors)
        {
            Assert.That(vertices, Is.Not.Empty);
            var rect = textBlock.GetPixelAdjustedRect();
            for (var index = 0; index < vertices.Length; ++index)
            {
                var position = vertices[index];
                var expected = Milestro.Components.Internal.RenderTextureGraphic.SampleGradient(
                    textBlock.colorGradient,
                    (position.x - rect.xMin) / rect.width,
                    (position.y - rect.yMin) / rect.height);
                AssertColorClose(colors[index], ((Graphic)textBlock).color * expected);
            }
        }

        private TextBlock CreateTextBlock()
        {
            root = new GameObject("Test Canvas", typeof(RectTransform), typeof(Canvas));
            var textObject = new GameObject("Text Block", typeof(RectTransform));
            textObject.transform.SetParent(root.transform, false);
            ((RectTransform)textObject.transform).sizeDelta = new Vector2(400, 100);
            var textBlock = textObject.AddComponent<TextBlock>();
            texture = new Texture2D(4, 4);
            textBlock.Texture = texture;
            return textBlock;
        }

        private static (Vector3[] Vertices, Color32[] Colors) RebuildMesh(TextBlock textBlock)
        {
            textBlock.Rebuild(CanvasUpdate.PreRender);
            var mesh = textBlock.canvasRenderer.GetMesh();
            return (mesh.vertices, mesh.colors32);
        }

        private static Gradient CreateTwoStopGradient(Color start, Color end)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return gradient;
        }

        private static Color32 CornerColor(Vector3[] vertices, Color32[] colors, bool left, bool top)
        {
            var bestIndex = 0;
            var bestScore = float.MinValue;
            for (var i = 0; i < vertices.Length; ++i)
            {
                var vertex = vertices[i];
                var score = (left ? -vertex.x : vertex.x) + (top ? vertex.y : -vertex.y);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIndex = i;
                }
            }

            return colors[bestIndex];
        }

        private static Color32 EdgeColor(Vector3[] vertices, Color32[] colors, bool horizontal, bool nearSide)
        {
            var bestIndex = 0;
            var bestScore = float.MinValue;
            for (var i = 0; i < vertices.Length; ++i)
            {
                var vertex = vertices[i];
                float score;
                if (horizontal)
                {
                    score = nearSide ? -vertex.x : vertex.x;
                }
                else
                {
                    // Office angle 90 fills top to bottom: the near side is the top edge.
                    score = nearSide ? vertex.y : -vertex.y;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestIndex = i;
                }
            }

            return colors[bestIndex];
        }

        private static Color32 InnermostColor(Vector3[] vertices, Color32[] colors)
        {
            var minX = float.MaxValue;
            var maxX = float.MinValue;
            var minY = float.MaxValue;
            var maxY = float.MinValue;
            foreach (var vertex in vertices)
            {
                minX = Mathf.Min(minX, vertex.x);
                maxX = Mathf.Max(maxX, vertex.x);
                minY = Mathf.Min(minY, vertex.y);
                maxY = Mathf.Max(maxY, vertex.y);
            }

            var center = new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
            var bestIndex = 0;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < vertices.Length; ++i)
            {
                var distance = Vector2.Distance(vertices[i], center);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestIndex = i;
                }
            }

            return colors[bestIndex];
        }

        private static void AssertColorClose(Color32 actual, Color expected)
        {
            Color32 expected32 = expected;
            Assert.That(Mathf.Abs(actual.r - expected32.r), Is.LessThanOrEqualTo(1), "red channel");
            Assert.That(Mathf.Abs(actual.g - expected32.g), Is.LessThanOrEqualTo(1), "green channel");
            Assert.That(Mathf.Abs(actual.b - expected32.b), Is.LessThanOrEqualTo(1), "blue channel");
            Assert.That(Mathf.Abs(actual.a - expected32.a), Is.LessThanOrEqualTo(1), "alpha channel");
        }
    }
}
