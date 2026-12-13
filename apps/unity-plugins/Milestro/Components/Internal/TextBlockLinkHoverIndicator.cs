using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Components.Internal
{
    internal sealed class TextBlockLinkHoverIndicator : MaskableGraphic
    {
        private readonly List<Rect> fillRects = new List<Rect>();
        private readonly List<Rect> underlineRects = new List<Rect>();

        private Color fillColor;
        private Color underlineColor;
        private float underlineThickness;
        private bool vertical;

        internal void SetPresentation(IReadOnlyList<Rect> source,
            Color fill,
            Color underline,
            float thickness,
            bool isVerticalLayout)
        {
            SetPresentation(source, source, fill, underline, thickness, isVerticalLayout);
        }

        internal void SetPresentation(IReadOnlyList<Rect> fillSource,
            IReadOnlyList<Rect> underlineSource,
            Color fill,
            Color underline,
            float thickness,
            bool isVerticalLayout)
        {
            var changed = fillColor != fill || underlineColor != underline ||
                          underlineThickness != thickness || vertical != isVerticalLayout ||
                          fillRects.Count != fillSource.Count ||
                          underlineRects.Count != underlineSource.Count;
            for (var index = 0; !changed && index < fillSource.Count; ++index)
            {
                changed = fillRects[index] != fillSource[index];
            }
            for (var index = 0; !changed && index < underlineSource.Count; ++index)
            {
                changed = underlineRects[index] != underlineSource[index];
            }

            if (!changed)
            {
                return;
            }

            fillColor = fill;
            underlineColor = underline;
            underlineThickness = thickness;
            vertical = isVerticalLayout;
            fillRects.Clear();
            for (var index = 0; index < fillSource.Count; ++index)
            {
                fillRects.Add(fillSource[index]);
            }
            underlineRects.Clear();
            for (var index = 0; index < underlineSource.Count; ++index)
            {
                underlineRects.Add(underlineSource[index]);
            }

            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (fillColor.a > 0f)
            {
                foreach (var rect in fillRects)
                {
                    AddQuad(vh, rect, fillColor);
                }
            }

            if (underlineThickness <= 0f || underlineColor.a <= 0f)
            {
                return;
            }

            Rect? mergedCells = null;
            Rect? mergedUnderline = null;

            void FlushUnderline()
            {
                if (mergedUnderline.HasValue)
                {
                    AddQuad(vh, mergedUnderline.Value, underlineColor);
                }
                mergedCells = null;
                mergedUnderline = null;
            }

            if (!vertical)
            {
                foreach (var rect in underlineRects)
                {
                    var underline = Rect.MinMaxRect(rect.xMin,
                        rect.yMin,
                        rect.xMax,
                        Mathf.Min(rect.yMax, rect.yMin + underlineThickness));
                    if (mergedCells.HasValue)
                    {
                        var cells = mergedCells.Value;
                        var sameLine = cells.yMin < rect.yMax && rect.yMin < cells.yMax;
                        var adjacent = cells.xMin <= rect.xMax + 0.01f &&
                                       rect.xMin <= cells.xMax + 0.01f;
                        if (sameLine && adjacent)
                        {
                            var previous = mergedUnderline!.Value;
                            var bottom = Mathf.Min(previous.yMin, underline.yMin);
                            mergedCells = Rect.MinMaxRect(Mathf.Min(cells.xMin, rect.xMin),
                                Mathf.Min(cells.yMin, rect.yMin),
                                Mathf.Max(cells.xMax, rect.xMax),
                                Mathf.Max(cells.yMax, rect.yMax));
                            mergedUnderline = Rect.MinMaxRect(Mathf.Min(previous.xMin, underline.xMin),
                                bottom,
                                Mathf.Max(previous.xMax, underline.xMax),
                                Mathf.Min(mergedCells.Value.yMax, bottom + underlineThickness));
                            continue;
                        }
                    }

                    FlushUnderline();
                    mergedCells = rect;
                    mergedUnderline = underline;
                }

                FlushUnderline();
                return;
            }

            foreach (var rect in underlineRects)
            {
                var underline = Rect.MinMaxRect(rect.xMin,
                    rect.yMin,
                    Mathf.Min(rect.xMax, rect.xMin + underlineThickness),
                    rect.yMax);
                if (mergedCells.HasValue)
                {
                    var cells = mergedCells.Value;
                    var sameColumn = cells.xMin < rect.xMax && rect.xMin < cells.xMax;
                    var adjacent = cells.yMin <= rect.yMax + 0.01f &&
                                   rect.yMin <= cells.yMax + 0.01f;
                    if (sameColumn && adjacent)
                    {
                        var previous = mergedUnderline!.Value;
                        var left = Mathf.Min(previous.xMin, underline.xMin);
                        mergedCells = Rect.MinMaxRect(Mathf.Min(cells.xMin, rect.xMin),
                            Mathf.Min(cells.yMin, rect.yMin),
                            Mathf.Max(cells.xMax, rect.xMax),
                            Mathf.Max(cells.yMax, rect.yMax));
                        mergedUnderline = Rect.MinMaxRect(left,
                            Mathf.Min(previous.yMin, underline.yMin),
                            Mathf.Min(mergedCells.Value.xMax, left + underlineThickness),
                            Mathf.Max(previous.yMax, underline.yMax));
                        continue;
                    }
                }

                FlushUnderline();
                mergedCells = rect;
                mergedUnderline = underline;
            }

            FlushUnderline();
        }

        private static void AddQuad(VertexHelper vh, Rect rect, Color vertexColor)
        {
            if (rect.width <= 0f || rect.height <= 0f || vertexColor.a <= 0f)
            {
                return;
            }

            var start = vh.currentVertCount;
            vh.AddVert(new Vector3(rect.xMin, rect.yMin), vertexColor, Vector2.zero);
            vh.AddVert(new Vector3(rect.xMin, rect.yMax), vertexColor, Vector2.zero);
            vh.AddVert(new Vector3(rect.xMax, rect.yMax), vertexColor, Vector2.zero);
            vh.AddVert(new Vector3(rect.xMax, rect.yMin), vertexColor, Vector2.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start + 2, start + 3, start);
        }
    }
}
