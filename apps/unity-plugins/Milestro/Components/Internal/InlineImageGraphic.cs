using System;
using System.Collections.Generic;
using Milestro.RichTextParser;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Components.Internal
{
    internal sealed class InlineImageGraphic : MaskableGraphic
    {
        private Sprite? sprite;
        private Sprite? baseSprite;
        private InlineObjectStyle? activeStyle;
        private Rect lastBox;
        private Rect lastClip;
        private float lastPixelsToLocal = 1f;
        private Color32 lastDefaultColor = new Color32(255, 255, 255, 255);
        private float lastRevealAlpha = 1f;
        private int currentFrameIndex = -1;
        private bool usingUvGrid;
        private int currentGridColumns;
        private int currentGridRows;
        private Rect imageRect;
        private Rect clippedRect;
        private Vector2[] positions = Array.Empty<Vector2>();
        private Vector2[] textureCoordinates = Array.Empty<Vector2>();
        private ushort[] triangles = Array.Empty<ushort>();
        private List<UIVertex> polygon = new List<UIVertex>(8);
        private List<UIVertex> clippedPolygon = new List<UIVertex>(8);

        public override Texture mainTexture => sprite ? sprite!.texture : Texture2D.whiteTexture;
        internal Sprite? CurrentSprite => sprite;
        internal int CurrentFrameIndex => currentFrameIndex;

        private void Update()
        {
            if (activeStyle?.Animation is { IsAnimated: true })
            {
                EvaluateAnimationAt(Time.unscaledTime);
            }
        }

        internal void Present(Sprite value,
            Rect box,
            Rect clip,
            InlineObjectStyle style,
            float pixelsToLocal,
            Color32 defaultTextColor = default,
            float revealAlpha = 1f)
        {
            if (!value || style == null)
            {
                Clear();
                return;
            }

            if (defaultTextColor.a == 0 &&
                defaultTextColor.r == 0 &&
                defaultTextColor.g == 0 &&
                defaultTextColor.b == 0)
            {
                defaultTextColor = new Color32(255, 255, 255, 255);
            }

            baseSprite = value;
            activeStyle = style;
            lastBox = box;
            lastClip = clip;
            lastPixelsToLocal = pixelsToLocal;
            lastDefaultColor = defaultTextColor;
            lastRevealAlpha = revealAlpha;

            var frameIndex = 0;
            if (style.Animation is { } anim)
            {
                frameIndex = anim.IsAnimated && Application.isPlaying
                    ? anim.EvaluateFrame(Time.unscaledTime)
                    : anim.StartFrame;
            }

            ApplyPresentation(value, box, clip, style, pixelsToLocal, defaultTextColor, revealAlpha, frameIndex);
        }

        internal void EvaluateAnimationAt(float timeSeconds)
        {
            if (activeStyle == null || !baseSprite || activeStyle.Animation is not { } anim)
            {
                return;
            }

            var nextFrame = anim.EvaluateFrame(timeSeconds);
            if (nextFrame == currentFrameIndex && sprite != null)
            {
                return;
            }

            ApplyPresentation(baseSprite!,
                lastBox,
                lastClip,
                activeStyle,
                lastPixelsToLocal,
                lastDefaultColor,
                lastRevealAlpha,
                nextFrame);
        }

        private void ApplyPresentation(Sprite sourceSprite,
            Rect box,
            Rect clip,
            InlineObjectStyle style,
            float pixelsToLocal,
            Color32 defaultTextColor,
            float revealAlpha,
            int frameIndex)
        {
            var targetSprite = sourceSprite;
            var hasMultiSpriteFrames = false;
            if (style.Binding?.Resource is { Frames: { Count: > 0 } } resource)
            {
                targetSprite = resource.ResolveFrame(frameIndex);
                hasMultiSpriteFrames = true;
            }

            var hasUvGrid = !hasMultiSpriteFrames &&
                            style.Animation is { Columns: > 0, Rows: > 0 };

            var spriteRectSize = targetSprite.rect.size;
            if (hasUvGrid && style.Animation is { } gridForSize)
            {
                spriteRectSize = new Vector2(
                    spriteRectSize.x / gridForSize.Columns,
                    spriteRectSize.y / gridForSize.Rows);
            }

            var natural = spriteRectSize * pixelsToLocal;
            var size = box.size;
            if (style.Fit != InlineObjectFit.Fill && natural.x > 0f && natural.y > 0f)
            {
                var contain = Mathf.Min(box.width / natural.x, box.height / natural.y);
                var scale = style.Fit switch
                {
                    InlineObjectFit.Cover => Mathf.Max(box.width / natural.x, box.height / natural.y),
                    InlineObjectFit.None => 1f,
                    InlineObjectFit.ScaleDown => Mathf.Min(1f, contain),
                    _ => contain
                };
                size = natural * scale;
            }

            var nextImage = new Rect(
                box.xMin + (box.width - size.x) * style.Position.x,
                box.yMax - (box.height - size.y) * style.Position.y - size.y,
                size.x,
                size.y);
            var nextClip = Intersect(Intersect(box, clip), nextImage);
            var nextColor = style.ResolveEffectiveColor(defaultTextColor, revealAlpha);

            if (hasUvGrid && style.Animation is { } grid)
            {
                var totalCells = grid.Columns * grid.Rows;
                var clampedCell = Mathf.Clamp(frameIndex, 0, totalCells - 1);
                if (sprite != targetSprite ||
                    !usingUvGrid ||
                    currentFrameIndex != frameIndex ||
                    currentGridColumns != grid.Columns ||
                    currentGridRows != grid.Rows)
                {
                    var materialChanged = sprite != targetSprite;
                    sprite = targetSprite;
                    usingUvGrid = true;
                    currentFrameIndex = frameIndex;
                    currentGridColumns = grid.Columns;
                    currentGridRows = grid.Rows;

                    var tex = targetSprite.texture;
                    var texW = tex != null && tex.width > 0 ? (float)tex.width : Mathf.Max(1f, targetSprite.rect.xMax);
                    var texH = tex != null && tex.height > 0 ? (float)tex.height : Mathf.Max(1f, targetSprite.rect.yMax);
                    var spriteUMin = targetSprite.rect.xMin / texW;
                    var spriteUMax = targetSprite.rect.xMax / texW;
                    var spriteVMin = targetSprite.rect.yMin / texH;
                    var spriteVMax = targetSprite.rect.yMax / texH;

                    var column = clampedCell % grid.Columns;
                    var row = clampedCell / grid.Columns;
                    var cellWidth = (spriteUMax - spriteUMin) / grid.Columns;
                    var cellHeight = (spriteVMax - spriteVMin) / grid.Rows;
                    var uMin = spriteUMin + column * cellWidth;
                    var uMax = uMin + cellWidth;
                    var vMax = spriteVMax - row * cellHeight;
                    var vMin = vMax - cellHeight;

                    positions = new[]
                    {
                        new Vector2(0f, 0f),
                        new Vector2(0f, 1f),
                        new Vector2(1f, 1f),
                        new Vector2(1f, 0f)
                    };
                    textureCoordinates = new[]
                    {
                        new Vector2(uMin, vMin),
                        new Vector2(uMin, vMax),
                        new Vector2(uMax, vMax),
                        new Vector2(uMax, vMin)
                    };
                    triangles = new ushort[] { 0, 1, 2, 2, 3, 0 };

                    if (materialChanged)
                    {
                        SetMaterialDirty();
                    }

                    SetVerticesDirty();
                }
            }
            else
            {
                if (sprite != targetSprite || usingUvGrid)
                {
                    var materialChanged = sprite != targetSprite;
                    sprite = targetSprite;
                    usingUvGrid = false;
                    currentGridColumns = 0;
                    currentGridRows = 0;
                    positions = targetSprite.vertices;
                    textureCoordinates = targetSprite.uv;
                    triangles = targetSprite.triangles;
                    for (var index = 0; index < positions.Length; ++index)
                    {
                        var pixel = positions[index] * targetSprite.pixelsPerUnit + targetSprite.pivot;
                        positions[index] = new Vector2(pixel.x / targetSprite.rect.width, pixel.y / targetSprite.rect.height);
                    }

                    if (materialChanged)
                    {
                        SetMaterialDirty();
                    }

                    SetVerticesDirty();
                }

                currentFrameIndex = frameIndex;
            }

            if (imageRect != nextImage || clippedRect != nextClip || color != nextColor)
            {
                imageRect = nextImage;
                clippedRect = nextClip;
                color = nextColor;
                SetVerticesDirty();
            }
        }

        internal void Clear()
        {
            sprite = null;
            baseSprite = null;
            activeStyle = null;
            currentFrameIndex = -1;
            usingUvGrid = false;
            currentGridColumns = 0;
            currentGridRows = 0;
            positions = Array.Empty<Vector2>();
            textureCoordinates = Array.Empty<Vector2>();
            triangles = Array.Empty<ushort>();
            SetMaterialDirty();
            SetVerticesDirty();
        }

        private static Rect Intersect(Rect left, Rect right)
        {
            var min = Vector2.Max(left.min, right.min);
            var max = Vector2.Max(min, Vector2.Min(left.max, right.max));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            if (!sprite || clippedRect.width <= 0 || clippedRect.height <= 0 || imageRect.width <= 0 || imageRect.height <= 0) return;
            for (var triangle = 0; triangle < triangles.Length; triangle += 3)
            {
                polygon.Clear();
                for (var corner = 0; corner < 3; ++corner)
                {
                    var index = triangles[triangle + corner];
                    var vertex = UIVertex.simpleVert;
                    vertex.position = imageRect.min + Vector2.Scale(positions[index], imageRect.size);
                    vertex.uv0 = textureCoordinates[index];
                    vertex.color = color;
                    polygon.Add(vertex);
                }
                Clip(0, clippedRect.xMin, true);
                Clip(0, clippedRect.xMax, false);
                Clip(1, clippedRect.yMin, true);
                Clip(1, clippedRect.yMax, false);
                if (polygon.Count < 3) continue;
                var start = helper.currentVertCount;
                foreach (var vertex in polygon) helper.AddVert(vertex);
                for (var corner = 1; corner + 1 < polygon.Count; ++corner)
                    helper.AddTriangle(start, start + corner, start + corner + 1);
            }
        }

        private void Clip(int axis, float edge, bool minimum)
        {
            clippedPolygon.Clear();
            if (polygon.Count == 0) return;
            var previous = polygon[polygon.Count - 1];
            var previousInside = minimum ? previous.position[axis] >= edge : previous.position[axis] <= edge;
            foreach (var current in polygon)
            {
                var currentInside = minimum ? current.position[axis] >= edge : current.position[axis] <= edge;
                if (previousInside != currentInside)
                {
                    var fraction = (edge - previous.position[axis]) / (current.position[axis] - previous.position[axis]);
                    var intersection = previous;
                    intersection.position = Vector3.LerpUnclamped(previous.position, current.position, fraction);
                    intersection.uv0 = Vector4.LerpUnclamped(previous.uv0, current.uv0, fraction);
                    clippedPolygon.Add(intersection);
                }
                if (currentInside) clippedPolygon.Add(current);
                previous = current;
                previousInside = currentInside;
            }
            (polygon, clippedPolygon) = (clippedPolygon, polygon);
        }
    }
}
