using System;
using System.Collections.Generic;
using Milestro.Components.Internal;
using Milestro.RichTextParser;
using UnityEngine;

namespace Milestro.Components
{
    public partial class WorldSpaceTextBlock
    {
        private const float InlineSpriteLocalZ = -0.001f;
        private const string InlineSpriteObjectName = "Milestro World Inline Sprite";

        [NonSerialized]
        private readonly List<WorldInlineSpriteSlot> inlineSpriteSlots = new List<WorldInlineSpriteSlot>();

        [NonSerialized] private bool hasSyncedInlineImageSnapshot;
        [NonSerialized] private long syncedInlineContentVersion;
        [NonSerialized] private Vector2 syncedInlinePaintPosition;
        [NonSerialized] private Rect syncedInlineClipRect;
        [NonSerialized] private Vector2Int syncedInlineVisibleOutputSize;
        [NonSerialized] private float syncedInlineFitScale;
        [NonSerialized] private Vector2Int syncedInlineTextureSize;
        [NonSerialized] private float syncedInlinePixelsPerUnit;
        [NonSerialized] private Color32 syncedInlineDefaultTextColor;

        /// <summary>
        /// Immediately rebuilds layout if needed and refreshes pooled world-space inline <see cref="SpriteRenderer"/> children.
        /// </summary>
        public void RefreshInlineImages()
        {
            if (!this || gameObject == null)
            {
                return;
            }

            var producer = EnsureReadyProducer();
            if (!isActiveAndEnabled)
            {
                return;
            }

            RefreshInlineImagePresentation(producer, force: true);
        }

        /// <summary>
        /// Converts an output pixel rectangle (where <c>(0, 0)</c> is top-left and <c>(width, height)</c> is bottom-right)
        /// into local quad coordinates on the <c>Z = 0</c> plane of this <see cref="WorldSpaceTextBlock"/>.
        /// </summary>
        internal Rect OutputRectToLocalQuadRect(Rect outputRect, Vector2Int visibleOutputSize = default)
        {
            var texSize = NormalizeTextureSize(m_textureSizePixels);
            var ppu = Mathf.Max(1f, m_pixelsPerUnit);
            var quadWidth = texSize.x / ppu;
            var quadHeight = texSize.y / ppu;
            var halfWidth = quadWidth * 0.5f;
            var halfHeight = quadHeight * 0.5f;

            var outWidth = Mathf.Max(1f, visibleOutputSize.x > 0 ? visibleOutputSize.x : texSize.x);
            var outHeight = Mathf.Max(1f, visibleOutputSize.y > 0 ? visibleOutputSize.y : texSize.y);

            var xMin = -halfWidth + (outputRect.xMin / outWidth) * quadWidth;
            var xMax = -halfWidth + (outputRect.xMax / outWidth) * quadWidth;
            var yMax = halfHeight - (outputRect.yMin / outHeight) * quadHeight;
            var yMin = halfHeight - (outputRect.yMax / outHeight) * quadHeight;
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        /// <summary>
        /// Converts a local point on the <c>Z = 0</c> quad into texture pixel coordinates <c>(px, py)</c>
        /// and normalized viewport coordinates <c>(nx, ny)</c> in <c>[0, 1]</c>.
        /// </summary>
        internal bool TryLocalQuadPointToOutput(Vector2 localPoint,
            out Vector2 texturePixelPoint,
            out Vector2 normalizedPoint)
        {
            texturePixelPoint = default;
            normalizedPoint = default;
            if (!float.IsFinite(localPoint.x) || !float.IsFinite(localPoint.y))
            {
                return false;
            }

            var texSize = NormalizeTextureSize(m_textureSizePixels);
            var ppu = Mathf.Max(1f, m_pixelsPerUnit);
            var quadWidth = texSize.x / ppu;
            var quadHeight = texSize.y / ppu;
            var halfWidth = quadWidth * 0.5f;
            var halfHeight = quadHeight * 0.5f;

            if (quadWidth <= 0f || quadHeight <= 0f ||
                localPoint.x < -halfWidth || localPoint.x > halfWidth ||
                localPoint.y < -halfHeight || localPoint.y > halfHeight)
            {
                return false;
            }

            var nx = Mathf.Clamp01((localPoint.x + halfWidth) / quadWidth);
            var ny = Mathf.Clamp01((halfHeight - localPoint.y) / quadHeight);
            normalizedPoint = new Vector2(nx, ny);
            texturePixelPoint = new Vector2(nx * texSize.x, ny * texSize.y);
            return true;
        }

        internal void EvaluateInlineSpriteAnimationsAt(float timeSeconds)
        {
            var quadRenderer = meshRendererCache != null ? meshRendererCache : GetComponent<MeshRenderer>();
            for (var index = 0; index < inlineSpriteSlots.Count; ++index)
            {
                var slot = inlineSpriteSlots[index];
                if (!slot.IsActive ||
                    slot.Style == null ||
                    slot.BaseSprite == null ||
                    slot.Style.Animation is not { } anim)
                {
                    continue;
                }

                var nextFrame = anim.EvaluateFrame(timeSeconds);
                if (nextFrame == slot.CurrentFrameIndex && slot.Renderer != null && slot.Renderer.sprite != null)
                {
                    continue;
                }

                PresentSlot(slot,
                    slot.BaseSprite,
                    slot.LocalBox,
                    slot.Style,
                    slot.PixelsToLocal,
                    slot.DefaultTextColor,
                    nextFrame,
                    quadRenderer);
            }
        }

        private void TickInlineImages()
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            var producer = producerCache != null ? producerCache : GetComponent<TextBlockRenderTextureProducer>();
            if (producer == null)
            {
                return;
            }

            RefreshInlineImagePresentation(producer, force: false);

            for (var index = 0; index < inlineSpriteSlots.Count; ++index)
            {
                var slot = inlineSpriteSlots[index];
                if (slot.IsActive && slot.Style?.Animation is { IsAnimated: true })
                {
                    EvaluateInlineSpriteAnimationsAt(Time.unscaledTime);
                    break;
                }
            }
        }

        private void RefreshInlineImagePresentation(TextBlockRenderTextureProducer producer, bool force)
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            if (!producer.TryGetContentSnapshot(out var content) ||
                !producer.TryGetInlineImageGeometrySnapshot(out var snapshot) ||
                content.ContentVersion != snapshot.ContentVersion)
            {
                if (hasSyncedInlineImageSnapshot || inlineSpriteSlots.Count > 0)
                {
                    HideInlineImages();
                }

                return;
            }

            if (snapshot.Placeholders.Count == 0)
            {
                if (hasSyncedInlineImageSnapshot || inlineSpriteSlots.Count > 0)
                {
                    HideInlineImages();
                }

                return;
            }

            var defaultTextColor = ResolveDefaultTextColor(producer);
            var fitScale = snapshot.FitScale > 0f && float.IsFinite(snapshot.FitScale) ? snapshot.FitScale : 1f;
            if (!force &&
                hasSyncedInlineImageSnapshot &&
                syncedInlineContentVersion == snapshot.ContentVersion &&
                syncedInlinePaintPosition == snapshot.PaintPosition &&
                syncedInlineClipRect == snapshot.ClipRect &&
                syncedInlineVisibleOutputSize == snapshot.VisibleOutputSize &&
                Mathf.Approximately(syncedInlineFitScale, fitScale) &&
                syncedInlineTextureSize == m_textureSizePixels &&
                Mathf.Approximately(syncedInlinePixelsPerUnit, m_pixelsPerUnit) &&
                ColorsEqual(syncedInlineDefaultTextColor, defaultTextColor))
            {
                return;
            }

            PresentInlineImages(snapshot, fitScale, defaultTextColor);

            hasSyncedInlineImageSnapshot = true;
            syncedInlineContentVersion = snapshot.ContentVersion;
            syncedInlinePaintPosition = snapshot.PaintPosition;
            syncedInlineClipRect = snapshot.ClipRect;
            syncedInlineVisibleOutputSize = snapshot.VisibleOutputSize;
            syncedInlineFitScale = fitScale;
            syncedInlineTextureSize = m_textureSizePixels;
            syncedInlinePixelsPerUnit = m_pixelsPerUnit;
            syncedInlineDefaultTextColor = defaultTextColor;
        }

        private void PresentInlineImages(TextBlockLinkGeometrySnapshot snapshot,
            float fitScale,
            Color32 defaultTextColor)
        {
            var used = 0;
            var placeholders = snapshot.Placeholders;
            var texSize = NormalizeTextureSize(m_textureSizePixels);
            var ppu = Mathf.Max(1f, m_pixelsPerUnit);
            var quadWidth = texSize.x / ppu;
            var outWidth = Mathf.Max(1f, snapshot.VisibleOutputSize.x > 0 ? snapshot.VisibleOutputSize.x : texSize.x);
            var pixelsToLocal = fitScale * (quadWidth / outWidth);
            var quadRenderer = MeshRendererComponent();

            TextBlockPlaceholderGeometryList.GetIterationWindow(placeholders, out var startIndex, out var endIndex);
            for (var itemIndex = startIndex; itemIndex < endIndex; ++itemIndex)
            {
                var item = placeholders[itemIndex];
                var style = item.Presentation;
                var sprite = style?.Binding?.Sprite;
                if (style == null || !sprite || !item.Visible || !style.Visible)
                {
                    continue;
                }

                var outputRect = OffsetInlineRect(ScaleInlineRect(item.Rect, fitScale), snapshot.PaintPosition);
                if (!OverlapsPositive(outputRect, snapshot.ClipRect))
                {
                    continue;
                }

                var slot = AcquireInlineSpriteSlot(ref used);
                var localBox = OutputRectToLocalQuadRect(outputRect, snapshot.VisibleOutputSize);
                var frameIndex = 0;
                if (style.Animation is { } anim)
                {
                    frameIndex = anim.IsAnimated && Application.isPlaying
                        ? anim.EvaluateFrame(Time.unscaledTime)
                        : anim.StartFrame;
                }

                slot.BaseSprite = sprite;
                slot.Style = style;
                slot.LocalBox = localBox;
                slot.PixelsToLocal = pixelsToLocal;
                slot.DefaultTextColor = defaultTextColor;

                PresentSlot(slot, sprite!, localBox, style, pixelsToLocal, defaultTextColor, frameIndex, quadRenderer);
            }

            for (var index = used; index < inlineSpriteSlots.Count; ++index)
            {
                var slot = inlineSpriteSlots[index];
                if (!slot.IsActive && (slot.Renderer == null || !slot.Renderer.gameObject.activeSelf))
                {
                    continue;
                }

                slot.Deactivate(destroySlicedSprites: false);
            }
        }

        private WorldInlineSpriteSlot AcquireInlineSpriteSlot(ref int used)
        {
            while (used < inlineSpriteSlots.Count)
            {
                var existing = inlineSpriteSlots[used];
                if (existing.Renderer == null)
                {
                    existing.Deactivate(destroySlicedSprites: true);
                    inlineSpriteSlots.RemoveAt(used);
                    continue;
                }

                used++;
                return existing;
            }

            var child = new GameObject(InlineSpriteObjectName, typeof(SpriteRenderer));
            child.hideFlags = HideFlags.HideAndDontSave;
            child.layer = gameObject.layer;
            child.transform.SetParent(transform, false);
            var rendererComponent = child.GetComponent<SpriteRenderer>();
            var created = new WorldInlineSpriteSlot(rendererComponent);
            inlineSpriteSlots.Add(created);
            used++;
            return created;
        }

        private void PresentSlot(WorldInlineSpriteSlot slot,
            Sprite baseSprite,
            Rect localBox,
            InlineObjectStyle style,
            float pixelsToLocal,
            Color32 defaultTextColor,
            int frameIndex,
            MeshRenderer? quadRenderer)
        {
            var rendererComponent = slot.Renderer;
            if (rendererComponent == null)
            {
                return;
            }

            var targetSprite = baseSprite;
            var hasMultiSpriteFrames = false;
            if (style.Binding?.Resource is { Frames: { Count: > 0 } } resource)
            {
                targetSprite = resource.ResolveFrame(frameIndex);
                hasMultiSpriteFrames = true;
            }

            if (!hasMultiSpriteFrames && style.Animation is { Columns: > 0, Rows: > 0 } grid)
            {
                targetSprite = slot.ResolveGridFrame(baseSprite, grid.Columns, grid.Rows, frameIndex);
            }

            slot.CurrentFrameIndex = frameIndex;

            var spriteRect = targetSprite.rect;
            var natural = spriteRect.size * pixelsToLocal;
            var size = localBox.size;
            if (style.Fit != InlineObjectFit.Fill && natural.x > 0f && natural.y > 0f)
            {
                var contain = Mathf.Min(localBox.width / natural.x, localBox.height / natural.y);
                var scale = style.Fit switch
                {
                    InlineObjectFit.Cover => Mathf.Max(localBox.width / natural.x, localBox.height / natural.y),
                    InlineObjectFit.None => 1f,
                    InlineObjectFit.ScaleDown => Mathf.Min(1f, contain),
                    _ => contain
                };
                size = natural * scale;
            }

            var imageBox = new Rect(
                localBox.xMin + (localBox.width - size.x) * style.Position.x,
                localBox.yMax - (localBox.height - size.y) * style.Position.y - size.y,
                size.x,
                size.y);

            var normPivot = spriteRect.width > 0f && spriteRect.height > 0f
                ? new Vector2(targetSprite.pivot.x / spriteRect.width, targetSprite.pivot.y / spriteRect.height)
                : new Vector2(0.5f, 0.5f);
            var localPosition = new Vector3(
                imageBox.xMin + normPivot.x * imageBox.width,
                imageBox.yMin + normPivot.y * imageBox.height,
                InlineSpriteLocalZ);

            var sppu = Mathf.Max(0.0001f, targetSprite.pixelsPerUnit);
            var unscaledWidth = spriteRect.width / sppu;
            var unscaledHeight = spriteRect.height / sppu;
            var scaleX = unscaledWidth > 0f ? imageBox.width / unscaledWidth : 1f;
            var scaleY = unscaledHeight > 0f ? imageBox.height / unscaledHeight : 1f;

            rendererComponent.gameObject.layer = gameObject.layer;
            if (quadRenderer != null)
            {
                rendererComponent.sortingLayerID = quadRenderer.sortingLayerID;
                rendererComponent.sortingOrder = quadRenderer.sortingOrder + 1;
            }

            rendererComponent.sprite = targetSprite;
            rendererComponent.color = style.ResolveEffectiveColor(defaultTextColor, 1f);

            var slotTransform = rendererComponent.transform;
            slotTransform.localPosition = localPosition;
            slotTransform.localRotation = Quaternion.identity;
            slotTransform.localScale = new Vector3(scaleX, scaleY, 1f);

            slot.IsActive = true;
            if (!rendererComponent.gameObject.activeSelf)
            {
                rendererComponent.gameObject.SetActive(true);
            }
        }

        private void HideInlineImages()
        {
            InvalidateInlineImageSyncState();
            for (var index = 0; index < inlineSpriteSlots.Count; ++index)
            {
                inlineSpriteSlots[index].Deactivate(destroySlicedSprites: false);
            }
        }

        private void DestroyInlineImages()
        {
            InvalidateInlineImageSyncState();
            for (var index = 0; index < inlineSpriteSlots.Count; ++index)
            {
                var slot = inlineSpriteSlots[index];
                slot.Deactivate(destroySlicedSprites: true);
                if (slot.Renderer != null)
                {
                    DestroyUnityObject(slot.Renderer.gameObject);
                }
            }

            inlineSpriteSlots.Clear();
        }

        private void InvalidateInlineImageSyncState()
        {
            hasSyncedInlineImageSnapshot = false;
        }

        private static Color32 ResolveDefaultTextColor(TextBlockRenderTextureProducer producer)
        {
            return producer.textStyle != null
                ? (Color32)producer.textStyle.textColor
                : new Color32(255, 255, 255, 255);
        }

        private static bool ColorsEqual(Color32 left, Color32 right)
        {
            return left.r == right.r && left.g == right.g && left.b == right.b && left.a == right.a;
        }

        private static Rect OffsetInlineRect(Rect rect, Vector2 offset)
        {
            return new Rect(rect.x + offset.x, rect.y + offset.y, rect.width, rect.height);
        }

        private static Rect ScaleInlineRect(Rect rect, float scale)
        {
            if (Mathf.Approximately(scale, 1f))
            {
                return rect;
            }

            return new Rect(rect.x * scale, rect.y * scale, rect.width * scale, rect.height * scale);
        }

        private static bool OverlapsPositive(Rect left, Rect right)
        {
            var xMin = Mathf.Max(left.xMin, right.xMin);
            var yMin = Mathf.Max(left.yMin, right.yMin);
            var xMax = Mathf.Min(left.xMax, right.xMax);
            var yMax = Mathf.Min(left.yMax, right.yMax);
            return xMax > xMin && yMax > yMin;
        }

        private sealed class WorldInlineSpriteSlot
        {
            private Sprite? cachedAtlas;
            private int cachedColumns;
            private int cachedRows;
            private Sprite?[] cachedFrames = Array.Empty<Sprite?>();

            internal WorldInlineSpriteSlot(SpriteRenderer renderer)
            {
                Renderer = renderer;
            }

            internal SpriteRenderer? Renderer { get; }
            internal Sprite? BaseSprite { get; set; }
            internal InlineObjectStyle? Style { get; set; }
            internal Rect LocalBox { get; set; }
            internal float PixelsToLocal { get; set; } = 1f;
            internal Color32 DefaultTextColor { get; set; } = new Color32(255, 255, 255, 255);
            internal int CurrentFrameIndex { get; set; } = -1;
            internal bool IsActive { get; set; }

            internal Sprite ResolveGridFrame(Sprite atlas, int columns, int rows, int frameIndex)
            {
                if (cachedAtlas != atlas || cachedColumns != columns || cachedRows != rows)
                {
                    ReleaseSlicedSprites();
                    cachedAtlas = atlas;
                    cachedColumns = columns;
                    cachedRows = rows;
                    cachedFrames = new Sprite?[columns * rows];
                }

                if (cachedFrames.Length == 0 || atlas.texture == null)
                {
                    return atlas;
                }

                var clamped = Mathf.Clamp(frameIndex, 0, cachedFrames.Length - 1);
                var existing = cachedFrames[clamped];
                if (existing != null)
                {
                    return existing;
                }

                var atlasRect = atlas.rect;
                var cellWidth = atlasRect.width / columns;
                var cellHeight = atlasRect.height / rows;
                if (cellWidth <= 0f || cellHeight <= 0f)
                {
                    return atlas;
                }

                var column = clamped % columns;
                var row = clamped / columns;
                var cellX = atlasRect.xMin + column * cellWidth;
                var cellY = atlasRect.yMax - (row + 1) * cellHeight;
                var created = Sprite.Create(
                    atlas.texture,
                    new Rect(cellX, cellY, cellWidth, cellHeight),
                    new Vector2(0.5f, 0.5f),
                    Mathf.Max(1f, atlas.pixelsPerUnit));
                created.hideFlags = HideFlags.HideAndDontSave;
                cachedFrames[clamped] = created;
                return created;
            }

            internal void Deactivate(bool destroySlicedSprites)
            {
                IsActive = false;
                BaseSprite = null;
                Style = null;
                CurrentFrameIndex = -1;
                if (Renderer != null)
                {
                    Renderer.sprite = null;
                    if (Renderer.gameObject.activeSelf)
                    {
                        Renderer.gameObject.SetActive(false);
                    }
                }

                if (destroySlicedSprites)
                {
                    ReleaseSlicedSprites();
                }
            }

            private void ReleaseSlicedSprites()
            {
                for (var index = 0; index < cachedFrames.Length; ++index)
                {
                    DestroyUnityObject(cachedFrames[index]);
                    cachedFrames[index] = null;
                }

                cachedFrames = Array.Empty<Sprite?>();
                cachedAtlas = null;
                cachedColumns = 0;
                cachedRows = 0;
            }
        }
    }
}
