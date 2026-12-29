using System;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Model;
using Milestro.RichTextParser;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Milestro.Tests
{
    public class TextBlockStyleNotificationTests
    {
        private GameObject root = null!;
        private TextBlockRenderTextureProducer producer = null!;
        private CountingRenderTarget target = null!;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("TextBlock style notification test", typeof(RectTransform));
            root.SetActive(false);
            producer = root.AddComponent<TextBlockRenderTextureProducer>();
            target = new CountingRenderTarget();
            producer.DisposeRenderTarget();
            producer.renderTargetFactory = () => target;
            producer.screenSpaceRasterization = false;
            root.SetActive(true);
            Canvas.ForceUpdateCanvases();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
        }

        [Test]
        public void TextStyleMutationMarksProducerPropertiesChanged()
        {
            var before = target.PropertiesChangedCount;

            producer.textStyle.size = 48f;

            Assert.AreEqual(before + 1, target.PropertiesChangedCount);
        }

        [Test]
        public void FontFamilyMutationMarksProducerPropertiesChanged()
        {
            var before = target.PropertiesChangedCount;

            producer.textStyle.fontFamilies.Add("sans-serif");

            Assert.AreEqual(before + 1, target.PropertiesChangedCount);
        }

        [Test]
        public void ParagraphStyleMutationMarksProducerPropertiesChanged()
        {
            var before = target.PropertiesChangedCount;

            producer.paragraphStyle.textAlign = TextAlign.Center;

            Assert.AreEqual(before + 1, target.PropertiesChangedCount);
        }

        [Test]
        public void LineHeightMutationMarksProducerPropertiesChanged()
        {
            var before = target.PropertiesChangedCount;

            producer.textStyle.lineHeight = 1.5f;

            Assert.AreEqual(before + 1, target.PropertiesChangedCount);
        }

        [Test]
        public void ReplacedStyleObjectIsSubscribedAndOldOneIsDropped()
        {
            var oldStyle = producer.textStyle;
            var replacement = new TextStyleSettings();
            producer.textStyle = replacement;
            var before = target.PropertiesChangedCount;

            oldStyle.size = 100f;
            Assert.AreEqual(before, target.PropertiesChangedCount);

            replacement.size = 100f;
            Assert.AreEqual(before + 1, target.PropertiesChangedCount);
        }

        [Test]
        public void NoOpStyleAssignmentDoesNotNotify()
        {
            var before = target.PropertiesChangedCount;

            producer.textStyle.size = 36f;

            Assert.AreEqual(before, target.PropertiesChangedCount);
        }

        [Test]
        public void RichTextParserIsUnsetByDefaultAndPropagatesToRenderSettings()
        {
            Assert.That(producer.richTextParserId, Is.Null);
            Assert.That(TextBlockRenderTargetSettingsBuilder.BuildFrom(producer).ParserId, Is.Null);

            producer.richTextParserId = XmlRichTextParser.Id;

            Assert.That(TextBlockRenderTargetSettingsBuilder.BuildFrom(producer).ParserId,
                Is.EqualTo(XmlRichTextParser.Id));
        }

        private sealed class CountingRenderTarget : ITextBlockRenderTarget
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

            public event Action<Milestro.Skia.UnitySkiaRenderTextureSurface.RenderSubmissionStatus>?
                RenderEventCompleted;

            public void MarkPropertiesChanged()
            {
                ++PropertiesChangedCount;
            }

            public void MarkContentChanged()
            {
                ++PropertiesChangedCount;
            }

            public void MarkPaintChanged()
            {
            }

            public void InvalidateFailedOutput()
            {
            }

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
                return TryGetLinkGeometrySnapshot(out snapshot, out _);
            }

            public bool Rebuild(TextBlockRenderViewport viewport,
                ColorSpace colorSpace,
                TextBlockRenderTargetSettings settings,
                bool forceText,
                Object? logContext)
            {
                return true;
            }

            public void Dispose()
            {
            }
        }
    }
}
