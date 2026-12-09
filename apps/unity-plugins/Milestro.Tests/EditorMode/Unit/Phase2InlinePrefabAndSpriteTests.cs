#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Model;
using Milestro.ResourceManagement;
using Milestro.RichTextParser;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Milestro.Tests
{
    public sealed class Phase2InlinePrefabAndSpriteTests
    {
        private sealed class SyncImageProvider : IImageResourceProvider, ISpriteResourceProvider
        {
            internal ImageResource Resource;
            internal int Acquired;
            internal int Released;

            public Task<InlineResourceBorrow?> BorrowAsync(ImageRequest request, CancellationToken cancellationToken)
            {
                ++Acquired;
                return Task.FromResult<InlineResourceBorrow?>(
                    InlineResourceBorrow.Create(Resource, () => ++Released));
            }

            public Task<InlineResourceBorrow?> BorrowAsync(SpriteRequest request, CancellationToken cancellationToken)
            {
                return BorrowAsync(new ImageRequest(""), cancellationToken);
            }
        }

        private sealed class TrackingInlinePrefab : MonoBehaviour, ITextBlockInlinePrefab
        {
            internal int BindCount;
            internal int ReleaseCount;
            internal TextBlock? LastTextBlock;
            internal TextBlockPlaceholderGeometry LastGeometry;

            public void OnBindPlaceholder(TextBlock textBlock, TextBlockPlaceholderGeometry geometry)
            {
                ++BindCount;
                LastTextBlock = textBlock;
                LastGeometry = geometry;
            }

            public void OnReleasePlaceholder()
            {
                ++ReleaseCount;
            }
        }

        private sealed class FakePromptResolver : IInputPromptResolver
        {
            public bool TryResolvePrompt(string actionName, string? controlScheme, out InputPromptDescriptor prompt)
            {
                if (string.Equals(actionName, "Interact", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(controlScheme, "DualShock", StringComparison.OrdinalIgnoreCase))
                {
                    prompt = new InputPromptDescriptor("ps_cross", "icons://ps_cross", "Cross", tintWithTextColor: true);
                    return true;
                }

                prompt = default;
                return false;
            }
        }

        private static List<UIVertex> PopulateVertices(InlineImageGraphic graphic)
        {
            using var helper = new VertexHelper();
            var method = typeof(InlineImageGraphic).GetMethod(
                "OnPopulateMesh",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            Assert.That(method, Is.Not.Null);
            method!.Invoke(graphic, new object[] { helper });
            var stream = new List<UIVertex>();
            helper.GetUIVertexStream(stream);
            return stream;
        }

        private static ParagraphPayload ParseXml(string xml)
        {
            var parser = new RichTextParser.RichTextParser();
            parser.ParseText(xml);
            return parser.ConvertToSegments();
        }

        [Test]
        public void InlineImageGraphicAppliesTintColorAndTextColorWithOpacityAndRevealAlpha()
        {
            var texture = new Texture2D(8, 8);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f));
            var viewObject = new GameObject("Tint Test", typeof(RectTransform), typeof(CanvasRenderer), typeof(InlineImageGraphic));
            try
            {
                var graphic = viewObject.GetComponent<InlineImageGraphic>();
                var box = new Rect(0f, 0f, 16f, 16f);

                // 1. Explicit TintColor multiplied by Opacity * revealAlpha.
                var explicitTintStyle = new InlineObjectStyle
                {
                    Fit = InlineObjectFit.Fill,
                    TintColor = new Color32(255, 64, 128, 200),
                    TintWithTextColor = true,
                    InheritedTextColor = new Color32(10, 20, 30, 255),
                    Opacity = 0.5f
                };
                graphic.Present(sprite, box, box, explicitTintStyle, 1f, new Color32(0, 255, 0, 255), revealAlpha: 0.5f);
                var vertices = PopulateVertices(graphic);
                Assert.That(vertices, Is.Not.Empty);
                Assert.That(vertices[0].color.r, Is.EqualTo(255));
                Assert.That(vertices[0].color.g, Is.EqualTo(64));
                Assert.That(vertices[0].color.b, Is.EqualTo(128));
                Assert.That(vertices[0].color.a / 255f, Is.EqualTo((200f / 255f) * 0.25f).Within(0.015f));

                // 2. TintWithTextColor uses InheritedTextColor when present, else defaultTextColor, and falls back to white for default(Color32).
                var inheritedStyle = new InlineObjectStyle
                {
                    Fit = InlineObjectFit.Fill,
                    TintWithTextColor = true,
                    InheritedTextColor = new Color32(32, 160, 240, 255),
                    Opacity = 0.8f
                };
                graphic.Present(sprite, box, box, inheritedStyle, 1f, new Color32(250, 10, 10, 255), revealAlpha: 0.5f);
                vertices = PopulateVertices(graphic);
                Assert.That(vertices[0].color.r, Is.EqualTo(32));
                Assert.That(vertices[0].color.g, Is.EqualTo(160));
                Assert.That(vertices[0].color.b, Is.EqualTo(240));
                Assert.That(vertices[0].color.a / 255f, Is.EqualTo(0.4f).Within(0.015f));

                var defaultColorStyle = new InlineObjectStyle
                {
                    Fit = InlineObjectFit.Fill,
                    TintWithTextColor = true
                };
                graphic.Present(sprite, box, box, defaultColorStyle, 1f, new Color32(200, 100, 50, 255), revealAlpha: 0.6f);
                vertices = PopulateVertices(graphic);
                Assert.That(vertices[0].color.r, Is.EqualTo(200));
                Assert.That(vertices[0].color.g, Is.EqualTo(100));
                Assert.That(vertices[0].color.b, Is.EqualTo(50));
                Assert.That(vertices[0].color.a / 255f, Is.EqualTo(0.6f).Within(0.015f));

                // Unspecified default(Color32) caller falls back to opaque white.
                graphic.Present(sprite, box, box, defaultColorStyle, 1f);
                vertices = PopulateVertices(graphic);
                Assert.That(vertices[0].color.r, Is.EqualTo(255));
                Assert.That(vertices[0].color.g, Is.EqualTo(255));
                Assert.That(vertices[0].color.b, Is.EqualTo(255));
                Assert.That(vertices[0].color.a, Is.EqualTo(255));
            }
            finally
            {
                Object.DestroyImmediate(viewObject);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
        }

        [Test]
        public void InlineImageGraphicAnimatesMultiSpriteFramesAndUvGridDeterministically()
        {
            var tex0 = new Texture2D(8, 8);
            var tex1 = new Texture2D(8, 8);
            var tex2 = new Texture2D(8, 8);
            var frame0 = Sprite.Create(tex0, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f));
            var frame1 = Sprite.Create(tex1, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f));
            var frame2 = Sprite.Create(tex2, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f));
            var atlasTex = new Texture2D(16, 16);
            var atlasSprite = Sprite.Create(atlasTex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f));

            var previousSpriteProvider = SpriteResources.Provider;
            var viewObject = new GameObject("Anim Test", typeof(RectTransform), typeof(CanvasRenderer), typeof(InlineImageGraphic));
            try
            {
                // Case A: Multi-Sprite ImageResource.Frames
                var provider = new SyncImageProvider
                {
                    Resource = new ImageResource(frame0, frames: new[] { frame0, frame1, frame2 })
                };
                SpriteResources.Provider = provider;

                using var session = new InlineImageSession();
                var payload = ParseXml("<sprite/>");
                session.Bind(payload, "<sprite/>", "xml");
                var multiFrameStyle = payload.Placeholders[0].Presentation!;
                multiFrameStyle.Fit = InlineObjectFit.Fill;
                multiFrameStyle.Animation = new InlineSpriteAnimation(0, 2, framesPerSecond: 10f, loop: true);

                var graphic = viewObject.GetComponent<InlineImageGraphic>();
                var box = new Rect(0f, 0f, 20f, 20f);
                graphic.Present(frame0, box, box, multiFrameStyle, 1f);
                Assert.That(graphic.CurrentSprite, Is.SameAs(frame0));
                Assert.That(graphic.mainTexture, Is.SameAs(tex0));

                graphic.EvaluateAnimationAt(0.12f);
                Assert.That(graphic.CurrentSprite, Is.SameAs(frame1));
                Assert.That(graphic.mainTexture, Is.SameAs(tex1));

                graphic.EvaluateAnimationAt(0.22f);
                Assert.That(graphic.CurrentSprite, Is.SameAs(frame2));
                Assert.That(graphic.mainTexture, Is.SameAs(tex2));

                graphic.EvaluateAnimationAt(0.32f);
                Assert.That(graphic.CurrentSprite, Is.SameAs(frame0));
                Assert.That(graphic.mainTexture, Is.SameAs(tex0));

                // Case B: Sprite-sheet UV sub-grid (2x2, row 0 = top row, left-to-right, non-looping)
                var sheetStyle = new InlineObjectStyle
                {
                    Fit = InlineObjectFit.Contain,
                    Animation = new InlineSpriteAnimation(0, 3, framesPerSecond: 4f, columns: 2, rows: 2, loop: false)
                };
                graphic.Present(atlasSprite, box, box, sheetStyle, 1f);

                // Frame 0: top-left -> U [0.0, 0.5], V [0.5, 1.0]
                AssertUvBounds(PopulateVertices(graphic), 0f, 0.5f, 0.5f, 1f);

                // Frame 1: top-right -> U [0.5, 1.0], V [0.5, 1.0]
                graphic.EvaluateAnimationAt(0.30f);
                AssertUvBounds(PopulateVertices(graphic), 0.5f, 1f, 0.5f, 1f);

                // Frame 2: bottom-left -> U [0.0, 0.5], V [0.0, 0.5]
                graphic.EvaluateAnimationAt(0.55f);
                AssertUvBounds(PopulateVertices(graphic), 0f, 0.5f, 0f, 0.5f);

                // Frame 3 (and clamped after end when loop = false): bottom-right -> U [0.5, 1.0], V [0.0, 0.5]
                graphic.EvaluateAnimationAt(5.0f);
                AssertUvBounds(PopulateVertices(graphic), 0.5f, 1f, 0f, 0.5f);
            }
            finally
            {
                SpriteResources.Provider = previousSpriteProvider;
                Object.DestroyImmediate(viewObject);
                Object.DestroyImmediate(atlasSprite);
                Object.DestroyImmediate(atlasTex);
                Object.DestroyImmediate(frame2);
                Object.DestroyImmediate(frame1);
                Object.DestroyImmediate(frame0);
                Object.DestroyImmediate(tex2);
                Object.DestroyImmediate(tex1);
                Object.DestroyImmediate(tex0);
            }
        }

        private static void AssertUvBounds(List<UIVertex> vertices,
            float expectedUMin,
            float expectedUMax,
            float expectedVMin,
            float expectedVMax)
        {
            Assert.That(vertices, Is.Not.Empty);
            var min = (Vector2)vertices[0].uv0;
            var max = min;
            foreach (var vertex in vertices)
            {
                min = Vector2.Min(min, vertex.uv0);
                max = Vector2.Max(max, vertex.uv0);
            }

            Assert.That(min.x, Is.EqualTo(expectedUMin).Within(0.001f));
            Assert.That(max.x, Is.EqualTo(expectedUMax).Within(0.001f));
            Assert.That(min.y, Is.EqualTo(expectedVMin).Within(0.001f));
            Assert.That(max.y, Is.EqualTo(expectedVMax).Within(0.001f));
        }

        [Test]
        public void TextBlockPrefabHostRegistersMapsCoordinatesPoolsInvokesCallbacksAndCleansUp()
        {
            var canvasObject = new GameObject("Canvas", typeof(Canvas));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            var prefabObject = new GameObject("InlineButtonPrefab", typeof(RectTransform), typeof(TrackingInlinePrefab));
            prefabObject.SetActive(false);
            var prefabRect = prefabObject.GetComponent<RectTransform>();
            prefabRect.pivot = new Vector2(0.25f, 0.75f);

            var blockObject = new GameObject("TextBlockHost", typeof(RectTransform));
            blockObject.transform.SetParent(canvasObject.transform, false);
            var blockRect = blockObject.GetComponent<RectTransform>();
            blockRect.sizeDelta = new Vector2(220f, 60f);

            try
            {
                var producer = blockObject.AddComponent<TextBlockRenderTextureProducer>();
                producer.richTextParserId = XmlRichTextParser.Id;
                producer.content = "Press <placeholder key=\"action-btn\" width=\"44\" height=\"22\"/>" +
                                   "<p>Line 2</p><p>Line 3</p><p>Line 4</p><p>Line 5</p><p>Line 6</p>";

                var textBlock = blockObject.AddComponent<TextBlock>();
                var host = blockObject.AddComponent<TextBlockPrefabHost>();
                host.RegisterPrefab("action-btn", prefabRect);

                host.RefreshBindings();

                var activeInstances = new List<RectTransform>();
                Assert.That(host.TryGetActiveInstances("action-btn", activeInstances), Is.True);
                Assert.That(activeInstances, Has.Count.EqualTo(1));

                var firstInstance = activeInstances[0];
                var callback = firstInstance.GetComponent<TrackingInlinePrefab>();
                Assert.That(callback, Is.Not.Null);
                Assert.That(callback.BindCount, Is.EqualTo(1));
                Assert.That(callback.ReleaseCount, Is.Zero);
                Assert.That(callback.LastTextBlock, Is.SameAs(textBlock));
                Assert.That(callback.LastGeometry.Key, Is.EqualTo("action-btn"));

                // Verify local coordinates inside container match TextBlock local space 100%, accounting for custom prefab pivot.
                Assert.That(producer.TryGetInlineImageGeometrySnapshot(out var presentationSnapshot), Is.True);
                var placeholder = presentationSnapshot.Placeholders[0];
                var outputRect = new Rect(
                    placeholder.Rect.position * presentationSnapshot.FitScale + presentationSnapshot.PaintPosition,
                    placeholder.Rect.size * presentationSnapshot.FitScale);
                var expectedLocal = TextBlockPrefabHost.OutputRectToLocal(
                    textBlock.GetPixelAdjustedRect(),
                    outputRect,
                    presentationSnapshot.VisibleOutputSize,
                    presentationSnapshot.FlowStartY);

                var instanceMin = (Vector2)firstInstance.localPosition -
                                  Vector2.Scale(firstInstance.pivot, firstInstance.rect.size);
                var actualLocal = new Rect(instanceMin, firstInstance.rect.size);
                Assert.That(actualLocal.xMin, Is.EqualTo(expectedLocal.xMin).Within(0.01f));
                Assert.That(actualLocal.yMin, Is.EqualTo(expectedLocal.yMin).Within(0.01f));
                Assert.That(actualLocal.width, Is.EqualTo(expectedLocal.width).Within(0.01f));
                Assert.That(actualLocal.height, Is.EqualTo(expectedLocal.height).Within(0.01f));

                // Calling RefreshBindings() without force when nothing changed skips redundant rebinding.
                host.RefreshBindings();
                Assert.That(callback.BindCount, Is.EqualTo(1));

                // Scroll past the placeholder so it clips out -> instance returns to pool instead of being destroyed.
                Assert.That(producer.maxScrollY, Is.GreaterThan(40f));
                producer.scrollY = producer.maxScrollY;
                host.RefreshBindings();

                Assert.That(host.TryGetActiveInstances("action-btn", activeInstances), Is.False);
                Assert.That(callback.ReleaseCount, Is.EqualTo(1));
                Assert.That(firstInstance != null, Is.True);
                Assert.That(firstInstance!.gameObject.activeSelf, Is.False);

                // Scroll back to top -> exact pooled instance is reused!
                producer.scrollY = 0f;
                host.RefreshBindings();

                Assert.That(host.TryGetActiveInstances("action-btn", activeInstances), Is.True);
                Assert.That(activeInstances[0], Is.SameAs(firstInstance));
                Assert.That(firstInstance.gameObject.activeSelf, Is.True);
                Assert.That(callback.BindCount, Is.EqualTo(2));

                // UnregisterPrefab releases and destroys instances for that key.
                Assert.That(host.UnregisterPrefab("action-btn"), Is.True);
                Assert.That(callback.ReleaseCount, Is.EqualTo(2));
                Assert.That(firstInstance == null, Is.True);

                // Re-register and destroy host to verify OnDestroy cleans up container and pools.
                host.RegisterPrefab("action-btn", prefabRect);
                host.RefreshBindings(force: true);
                Assert.That(host.ContainerRectTransform != null, Is.True);
                var containerGo = host.ContainerRectTransform!.gameObject;
                Object.DestroyImmediate(host);
                Assert.That(containerGo == null, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(prefabObject);
                Object.DestroyImmediate(canvasObject);
            }
        }

        [Test]
        public void PlaceholderSnapshotCarriesFlowSliceMetadataAndMapsLocalCoordinatesWhenScrolled()
        {
            var canvasObject = new GameObject("Canvas", typeof(Canvas));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            var blockObject = new GameObject("FlowTextBlock", typeof(RectTransform));
            blockObject.transform.SetParent(canvasObject.transform, false);
            var blockRect = blockObject.GetComponent<RectTransform>();
            blockRect.pivot = new Vector2(0.5f, 0.5f);
            blockRect.sizeDelta = new Vector2(400f, 240f);

            try
            {
                var textBlock = blockObject.AddComponent<TextBlock>();
                var placeholder = new TextBlockPlaceholderGeometry(
                    key: "badge_status",
                    startUtf16: 12,
                    rect: new Rect(80f, 120f, 100f, 30f),
                    visible: true);

                // Full height: [-120..+120] Y. Paragraph Y=[120..150] maps to local Y=[-30..0] regardless of flow slice!
                var unslicedSnapshot = new TextBlockPlaceholderGeometrySnapshot(
                    contentVersion: 1,
                    generation: 1,
                    geometry: new[] { placeholder },
                    paintPosition: Vector2.zero,
                    clipRect: new Rect(0f, 0f, 400f, 240f),
                    fitScale: 1f,
                    visibleOutputSize: new Vector2Int(400, 240),
                    flowStartY: float.NaN);

                Assert.That(textBlock.TryGetPlaceholderLocalRect(unslicedSnapshot, placeholder, out var unslicedLocal), Is.True);
                Assert.That(unslicedLocal.xMin, Is.EqualTo(-120f).Within(0.01f));
                Assert.That(unslicedLocal.xMax, Is.EqualTo(-20f).Within(0.01f));
                Assert.That(unslicedLocal.yMin, Is.EqualTo(-30f).Within(0.01f));
                Assert.That(unslicedLocal.yMax, Is.EqualTo(0f).Within(0.01f));

                // Scrolled 60px off the top in flow mode: visible slice is [60..240] (height 180), paintPosition.y = -60.
                var slicedSnapshot = new TextBlockPlaceholderGeometrySnapshot(
                    contentVersion: 1,
                    generation: 2,
                    geometry: new[] { placeholder },
                    paintPosition: new Vector2(0f, -60f),
                    clipRect: new Rect(0f, 0f, 400f, 180f),
                    fitScale: 1f,
                    visibleOutputSize: new Vector2Int(400, 180),
                    flowStartY: 60f);

                Assert.That(slicedSnapshot.VisibleOutputSize, Is.EqualTo(new Vector2Int(400, 180)));
                Assert.That(slicedSnapshot.FlowStartY, Is.EqualTo(60f).Within(0.001f));
                Assert.That(textBlock.TryGetPlaceholderLocalRect(slicedSnapshot, placeholder, out var slicedLocal), Is.True);
                Assert.That(slicedLocal.xMin, Is.EqualTo(unslicedLocal.xMin).Within(0.01f));
                Assert.That(slicedLocal.xMax, Is.EqualTo(unslicedLocal.xMax).Within(0.01f));
                Assert.That(slicedLocal.yMin, Is.EqualTo(unslicedLocal.yMin).Within(0.01f));
                Assert.That(slicedLocal.yMax, Is.EqualTo(unslicedLocal.yMax).Within(0.01f));

                // Partially clipped at top (flowStartY = 135 -> outputRect.y = [-15..+15]):
                // clipToViewport=false preserves full 30px height for uGUI RectMask2D clipping; clipToViewport=true clips to 15px.
                var halfClippedSnapshot = new TextBlockPlaceholderGeometrySnapshot(
                    contentVersion: 1,
                    generation: 3,
                    geometry: new[] { placeholder },
                    paintPosition: new Vector2(0f, -135f),
                    clipRect: new Rect(0f, 0f, 400f, 105f),
                    fitScale: 1f,
                    visibleOutputSize: new Vector2Int(400, 105),
                    flowStartY: 135f);

                Assert.That(textBlock.TryGetPlaceholderLocalRect(halfClippedSnapshot, placeholder, out var unclippedBadge, clipToViewport: false), Is.True);
                Assert.That(unclippedBadge.height, Is.EqualTo(30f).Within(0.01f));
                Assert.That(unclippedBadge.yMin, Is.EqualTo(-30f).Within(0.01f));

                Assert.That(textBlock.TryGetPlaceholderLocalRect(halfClippedSnapshot, placeholder, out var clippedBadge, clipToViewport: true), Is.True);
                Assert.That(clippedBadge.height, Is.EqualTo(15f).Within(0.01f));
                Assert.That(clippedBadge.yMin, Is.EqualTo(-30f).Within(0.01f));
                Assert.That(clippedBadge.yMax, Is.EqualTo(-15f).Within(0.01f));

                // Scrolled completely past placeholder (flowStartY = 160 -> outputRect.y = [-40..-10]): returns false.
                var scrolledPastSnapshot = new TextBlockPlaceholderGeometrySnapshot(
                    contentVersion: 1,
                    generation: 4,
                    geometry: new[] { placeholder },
                    paintPosition: new Vector2(0f, -160f),
                    clipRect: new Rect(0f, 0f, 400f, 80f),
                    fitScale: 1f,
                    visibleOutputSize: new Vector2Int(400, 80),
                    flowStartY: 160f);

                Assert.That(textBlock.TryGetPlaceholderLocalRect(scrolledPastSnapshot, placeholder, out _), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(canvasObject);
            }
        }

        [Test]
        public void WorldSpaceTextBlockMapsCoordinatesRendersAnimatedSpritesAndRaycastsLinksAnalytically()
        {
            var tex0 = new Texture2D(8, 8);
            var tex1 = new Texture2D(8, 8);
            var sprite0 = Sprite.Create(tex0, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 100f);
            var sprite1 = Sprite.Create(tex1, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 100f);

            var previousImageProvider = ImageResources.Providers.DefaultProvider;
            var root = new GameObject("WorldText", typeof(RectTransform));
            try
            {
                var provider = new SyncImageProvider
                {
                    Resource = new ImageResource(sprite0, frames: new[] { sprite0, sprite1 })
                };
                ImageResources.Providers.DefaultProvider = provider;

                var worldBlock = root.AddComponent<WorldSpaceTextBlock>();
                worldBlock.textureSizePixels = new Vector2Int(400, 100);
                worldBlock.pixelsPerUnit = 100f; // 4.0 x 1.0 local quad: [-2..+2] x [-0.5..+0.5]

                // Top-left (0, 0) -> (-2, +0.5); bottom-right (400, 100) -> (+2, -0.5)
                var fullQuad = worldBlock.OutputRectToLocalQuadRect(new Rect(0f, 0f, 400f, 100f));
                Assert.That(fullQuad.xMin, Is.EqualTo(-2f).Within(0.001f));
                Assert.That(fullQuad.xMax, Is.EqualTo(2f).Within(0.001f));
                Assert.That(fullQuad.yMin, Is.EqualTo(-0.5f).Within(0.001f));
                Assert.That(fullQuad.yMax, Is.EqualTo(0.5f).Within(0.001f));

                var producer = root.GetComponent<TextBlockRenderTextureProducer>();
                producer.richTextParserId = XmlRichTextParser.Id;
                worldBlock.Text = "<img src=\"coin\" width=\"40\" height=\"20\"/> " +
                                  "<a href=\"https://example.org/guide\" id=\"guide-link\">Read Guide</a>";
                worldBlock.RefreshInlineImages();

                var spriteRenderers = root.GetComponentsInChildren<SpriteRenderer>(includeInactive: false);
                Assert.That(spriteRenderers.Length, Is.EqualTo(1));
                Assert.That(spriteRenderers[0].sprite, Is.SameAs(sprite0));

                // Verify world-space inline sprite frame switching and tint resolution.
                Assert.That(producer.TryGetInlineImageGeometrySnapshot(out var snapshot), Is.True);
                var imgStyle = snapshot.Placeholders[0].Presentation!;
                imgStyle.TintColor = new Color32(128, 255, 64, 255);
                imgStyle.Animation = new InlineSpriteAnimation(0, 1, framesPerSecond: 10f, loop: true);
                worldBlock.RefreshInlineImages();
                Assert.That(spriteRenderers[0].color.r, Is.EqualTo(128f / 255f).Within(0.01f));
                Assert.That(spriteRenderers[0].color.g, Is.EqualTo(1f).Within(0.01f));
                worldBlock.EvaluateInlineSpriteAnimationsAt(0.15f);
                Assert.That(spriteRenderers[0].sprite, Is.SameAs(sprite1));

                // Analytic raycasting on translated + rotated WorldSpaceTextBlock WITHOUT any Collider attached!
                Assert.That(root.GetComponent<Collider>(), Is.Null);
                var raycaster = root.AddComponent<WorldSpaceTextBlockLinkRaycaster>();
                root.transform.position = new Vector3(3f, 2f, 5f);
                root.transform.rotation = Quaternion.Euler(0f, 35f, 10f);

                // Shoot ray at top-left corner (-2, +0.5, 0) in local space -> pixel (0, 0).
                var topLeftWorld = root.transform.TransformPoint(new Vector3(-1.999f, 0.499f, 0f));
                var rayOrigin = root.transform.TransformPoint(new Vector3(-1.999f, 0.499f, -2f));
                var cornerRay = new Ray(rayOrigin, (topLeftWorld - rayOrigin).normalized);
                Assert.That(raycaster.TryRaycastToTexturePoint(cornerRay, out var cornerPixel), Is.True);
                Assert.That(cornerPixel.x, Is.EqualTo(0f).Within(0.5f));
                Assert.That(cornerPixel.y, Is.EqualTo(0f).Within(0.5f));

                // Max distance shorter than 2 world units rejects hit.
                Assert.That(raycaster.TryRaycastToTexturePoint(cornerRay, out _, maxDistance: 1.5f), Is.False);

                // Ray aimed outside quad bounds misses.
                var outsideTarget = root.transform.TransformPoint(new Vector3(2.5f, 0f, 0f));
                var outsideOrigin = root.transform.TransformPoint(new Vector3(2.5f, 0f, -2f));
                Assert.That(raycaster.TryRaycastToTexturePoint(
                    new Ray(outsideOrigin, (outsideTarget - outsideOrigin).normalized), out _), Is.False);

                // Find exact laid-out link rect from snapshot, map its center to world space, and raycast the link!
                Assert.That(snapshot.Geometry.Count, Is.EqualTo(1));
                var linkParagraphRect = snapshot.Geometry[0].Rects[0];
                var linkOutputCenter = linkParagraphRect.center * snapshot.FitScale + snapshot.PaintPosition;
                var linkLocalRect = worldBlock.OutputRectToLocalQuadRect(
                    new Rect(linkOutputCenter - Vector2.one, Vector2.one * 2f),
                    snapshot.VisibleOutputSize);
                var linkLocalCenter = new Vector3(linkLocalRect.center.x, linkLocalRect.center.y, 0f);
                var linkWorldTarget = root.transform.TransformPoint(linkLocalCenter);
                var linkRayOrigin = root.transform.TransformPoint(linkLocalCenter + new Vector3(0f, 0f, -3f));
                var linkRay = new Ray(linkRayOrigin, (linkWorldTarget - linkRayOrigin).normalized);

                Assert.That(raycaster.TryRaycastLink(linkRay, out var hitHref, out var hitId), Is.True);
                Assert.That(hitHref, Is.EqualTo("https://example.org/guide"));
                Assert.That(hitId, Is.EqualTo("guide-link"));

                string? clickedHref = null;
                raycaster.onLinkClicked.AddListener(url => clickedHref = url);

                var pointerEvent = new PointerEventData(null!)
                {
                    button = PointerEventData.InputButton.Left,
                    pointerCurrentRaycast = new RaycastResult
                    {
                        gameObject = root,
                        worldPosition = linkWorldTarget
                    }
                };
                raycaster.OnPointerClick(pointerEvent);
                Assert.That(clickedHref, Is.EqualTo("https://example.org/guide"));

                // Ray aimed at bottom-right empty area hits quad but returns false for TryRaycastLink.
                var emptyLocal = new Vector3(1.9f, -0.45f, 0f);
                var emptyWorld = root.transform.TransformPoint(emptyLocal);
                var emptyOrigin = root.transform.TransformPoint(emptyLocal + new Vector3(0f, 0f, -2f));
                Assert.That(raycaster.TryRaycastLink(
                    new Ray(emptyOrigin, (emptyWorld - emptyOrigin).normalized), out _, out _), Is.False);
            }
            finally
            {
                ImageResources.Providers.DefaultProvider = previousImageProvider;
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(sprite1);
                Object.DestroyImmediate(sprite0);
                Object.DestroyImmediate(tex1);
                Object.DestroyImmediate(tex0);
            }
        }

        [Test]
        public void InputPromptServiceResolvesSchemesAndNotifiesOnControlSchemeSwitch()
        {
            var previousResolver = InputPromptService.Resolver;
            var previousScheme = InputPromptService.ActiveControlScheme;
            var notifications = 0;
            void OnChanged() => ++notifications;

            try
            {
                InputPromptService.Resolver = null;
                InputPromptService.ClearRegisteredPrompts();
                InputPromptService.ActiveControlScheme = "Keyboard&Mouse";

                InputPromptService.PromptChanged += OnChanged;
                notifications = 0;
                var initialVersion = InputPromptService.Version;

                InputPromptService.RegisterPrompt(
                    "Jump",
                    "Keyboard&Mouse",
                    new InputPromptDescriptor("key_space", null, "Space"));
                InputPromptService.RegisterPrompt(
                    "Jump",
                    "Xbox",
                    new InputPromptDescriptor("xbox_a", null, "A"));
                InputPromptService.RegisterPrompt(
                    "Jump",
                    "*",
                    new InputPromptDescriptor("generic_jump", null, "Jump"));

                Assert.That(InputPromptService.TryResolvePrompt("Jump", null, out var kbPrompt), Is.True);
                Assert.That(kbPrompt.SpriteKey, Is.EqualTo("key_space"));
                Assert.That(kbPrompt.FallbackText, Is.EqualTo("Space"));

                // Redundant assignment with different casing must not fire duplicate notifications.
                var countBeforeNoOp = notifications;
                var versionBeforeNoOp = InputPromptService.Version;
                InputPromptService.ActiveControlScheme = "keyboard&mouse";
                Assert.That(notifications, Is.EqualTo(countBeforeNoOp));
                Assert.That(InputPromptService.Version, Is.EqualTo(versionBeforeNoOp));

                // Switching to Xbox updates resolution and increments Version + fires PromptChanged.
                InputPromptService.ActiveControlScheme = "Xbox";
                Assert.That(notifications, Is.EqualTo(countBeforeNoOp + 1));
                Assert.That(InputPromptService.Version, Is.GreaterThan(initialVersion));
                Assert.That(InputPromptService.TryResolvePrompt("Jump", null, out var xboxPrompt), Is.True);
                Assert.That(xboxPrompt.SpriteKey, Is.EqualTo("xbox_a"));

                // Unmapped specific scheme falls back to wildcard "*".
                InputPromptService.ActiveControlScheme = "Switch";
                Assert.That(InputPromptService.TryResolvePrompt("Jump", null, out var wildcardPrompt), Is.True);
                Assert.That(wildcardPrompt.SpriteKey, Is.EqualTo("generic_jump"));

                // Custom IInputPromptResolver takes precedence over static table.
                InputPromptService.Resolver = new FakePromptResolver();
                InputPromptService.ActiveControlScheme = "DualShock";
                Assert.That(InputPromptService.TryResolvePrompt("Interact", null, out var customPrompt), Is.True);
                Assert.That(customPrompt.SpriteKey, Is.EqualTo("ps_cross"));
                Assert.That(customPrompt.Source, Is.EqualTo("icons://ps_cross"));
                Assert.That(customPrompt.TintWithTextColor, Is.True);
            }
            finally
            {
                InputPromptService.PromptChanged -= OnChanged;
                InputPromptService.ClearRegisteredPrompts();
                InputPromptService.Resolver = previousResolver;
                InputPromptService.ActiveControlScheme = previousScheme;
            }
        }
    }
}
