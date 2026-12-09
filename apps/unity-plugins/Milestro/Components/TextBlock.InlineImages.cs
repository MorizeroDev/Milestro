using System.Collections.Generic;
using Milestro.Components.Internal;
using UnityEngine;

namespace Milestro.Components
{
    public partial class TextBlock
    {
        private readonly List<InlineImageGraphic> inlineImageViews = new List<InlineImageGraphic>();
        private InlineImageLayout? inlineImageLayout;

        public void RefreshInlineImages()
        {
            ClearInlineImageLayout();
            ProducerComponent().RefreshInlineImages();
        }

        internal void RefreshInlineImagePresentation()
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            RefreshInlineImagePresentation(ProducerComponent());
        }

        internal void RefreshInlineImagePresentation(TextBlockRenderTextureProducer producer)
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            if (producer.TryGetContentSnapshot(out var currentContent) &&
                producer.TryGetInlineImageGeometrySnapshot(out var snapshot) &&
                currentContent.ContentVersion == snapshot.ContentVersion)
            {
                if (snapshot.Placeholders.Count == 0)
                {
                    if (inlineImageLayout != null || inlineImageViews.Count > 0)
                    {
                        HideInlineImages();
                    }
                    return;
                }

                var layout = InlineImageLayout.From(snapshot);
                inlineImageLayout = layout;
                PresentInlineImages(layout, producer);
                return;
            }

            if (inlineImageLayout is { } cached)
            {
                if (!producer.TryGetContentSnapshot(out var content) ||
                    content.ContentVersion == cached.ContentVersion)
                {
                    PresentInlineImages(cached, producer);
                    return;
                }
            }

            if (inlineImageLayout != null || inlineImageViews.Count > 0)
            {
                HideInlineImages();
            }
        }

        private void PresentInlineImages(InlineImageLayout layout, TextBlockRenderTextureProducer producer)
        {
            var used = 0;
            var activatedAny = false;
            var placeholders = layout.Placeholders;
            var defaultTextColor = producer.textStyle != null
                ? (Color32)producer.textStyle.textColor
                : new Color32(255, 255, 255, 255);
            var revealGraphemes = producer.revealGraphemes;
            var revealFade = producer.revealFadeGraphemes;
            var revealOffsetY = producer.revealFadeOffsetY;
            var isPaged = producer.textOverflow == Model.TextOverflow.Page ||
                          producer.textOverflow == Model.TextOverflow.Linked;
            TextBlockPageInfo activePage = default;
            if (isPaged)
            {
                var pageList = producer.pages;
                var pageIndex = producer.textOverflow == Model.TextOverflow.Linked
                    ? 0
                    : Mathf.Clamp(producer.currentPage, 0, Mathf.Max(0, pageList.Count - 1));
                if (pageIndex < pageList.Count)
                {
                    activePage = pageList[pageIndex];
                }
            }

            TextBlockPlaceholderGeometryList.GetIterationWindow(placeholders, out var startIndex, out var endIndex);
            for (var itemIndex = startIndex; itemIndex < endIndex; ++itemIndex)
            {
                var item = placeholders[itemIndex];
                var style = item.Presentation;
                var sprite = style?.Binding?.Sprite;
                if (style == null || !sprite || !item.Visible || !style.Visible) continue;
                if (isPaged && (item.StartUtf16 < activePage.StartUtf16 || item.EndUtf16 > activePage.EndUtf16))
                {
                    continue;
                }

                var revealAlpha = 1f;
                var itemFadeOffsetY = 0f;
                if (revealGraphemes >= 0f)
                {
                    var graphemeIndex = producer.GetGraphemeIndexAtUtf16(item.StartUtf16);
                    revealAlpha = TextBlockRenderTarget.EvaluateRevealWeight(graphemeIndex, revealGraphemes, revealFade);
                    if (revealAlpha <= 0f)
                    {
                        continue;
                    }

                    itemFadeOffsetY = revealOffsetY * (1f - revealAlpha) * layout.FitScale;
                }

                var created = false;
                if (used == inlineImageViews.Count)
                {
                    var viewObject = new GameObject("Milestro Inline Image", typeof(RectTransform), typeof(CanvasRenderer), typeof(InlineImageGraphic));
                    viewObject.hideFlags = HideFlags.HideAndDontSave;
                    viewObject.layer = gameObject.layer;
                    viewObject.transform.SetParent(transform, false);
                    var view = viewObject.GetComponent<InlineImageGraphic>();
                    view.raycastTarget = false;
                    view.rectTransform.anchorMin = Vector2.zero;
                    view.rectTransform.anchorMax = Vector2.one;
                    view.rectTransform.offsetMin = Vector2.zero;
                    view.rectTransform.offsetMax = Vector2.zero;
                    view.rectTransform.pivot = rectTransform.pivot;
                    inlineImageViews.Add(view);
                    created = true;
                }
                var graphic = inlineImageViews[used++];
                var wasActive = graphic.gameObject.activeSelf;
                var becameMaskable = !graphic.maskable && maskable;
                graphic.gameObject.layer = gameObject.layer;
                graphic.rectTransform.pivot = rectTransform.pivot;
                graphic.maskable = maskable;
                var outputRect = OffsetRect(ScaleRect(item.Rect, layout.FitScale),
                    layout.PaintPosition + new Vector2(0f, itemFadeOffsetY));
                var box = OutputRectToLocal(outputRect, layout.VisibleOutputSize);
                var clip = OutputRectToLocal(layout.ClipRect, layout.VisibleOutputSize);
                var pixelsToLocal = layout.FitScale * GetPixelAdjustedRect().width / Mathf.Max(1, layout.VisibleOutputSize.x);
                graphic.Present(sprite!, box, clip, style, pixelsToLocal, defaultTextColor, revealAlpha);
                if (!wasActive)
                {
                    graphic.gameObject.SetActive(true);
                }
                if ((created || !wasActive || becameMaskable) && graphic.maskable)
                {
                    activatedAny = true;
                }
            }
            for (var index = used; index < inlineImageViews.Count; ++index)
            {
                var view = inlineImageViews[index];
                if (!view.gameObject.activeSelf)
                {
                    continue;
                }

                view.Clear();
                view.gameObject.SetActive(false);
            }
            if (activatedAny)
            {
                RefreshParentRectMasks();
            }
        }

        private void HideInlineImages()
        {
            ClearInlineImageLayout();
            foreach (var view in inlineImageViews)
            {
                if (!view) continue;
                view.Clear();
                view.gameObject.SetActive(false);
            }
        }

        private void DestroyInlineImages()
        {
            ClearInlineImageLayout();
            foreach (var view in inlineImageViews)
            {
                if (!view) continue;
                view.Clear();
                if (Application.isPlaying) Destroy(view.gameObject);
                else DestroyImmediate(view.gameObject);
            }
            inlineImageViews.Clear();
        }

        private void ClearInlineImageLayout()
        {
            inlineImageLayout = null;
        }

        private readonly struct InlineImageLayout
        {
            private InlineImageLayout(long contentVersion,
                IReadOnlyList<TextBlockPlaceholderGeometry> placeholders,
                Vector2 paintPosition,
                Rect clipRect,
                Vector2Int visibleOutputSize,
                float fitScale)
            {
                ContentVersion = contentVersion;
                Placeholders = placeholders;
                PaintPosition = paintPosition;
                ClipRect = clipRect;
                VisibleOutputSize = visibleOutputSize;
                FitScale = fitScale > 0f && float.IsFinite(fitScale) ? fitScale : 1f;
            }

            internal long ContentVersion { get; }
            internal IReadOnlyList<TextBlockPlaceholderGeometry> Placeholders { get; }
            internal Vector2 PaintPosition { get; }
            internal Rect ClipRect { get; }
            internal Vector2Int VisibleOutputSize { get; }
            internal float FitScale { get; }

            internal static InlineImageLayout From(TextBlockLinkGeometrySnapshot snapshot)
            {
                return new InlineImageLayout(snapshot.ContentVersion,
                    snapshot.Placeholders,
                    snapshot.PaintPosition,
                    snapshot.ClipRect,
                    snapshot.VisibleOutputSize,
                    snapshot.FitScale);
            }
        }
    }
}
