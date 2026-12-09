using System.Collections.Generic;
using UnityEngine;

namespace Milestro.Components
{
    public readonly struct TextBlockPlaceholderGeometry
    {
        internal TextBlockPlaceholderGeometry(string key, int startUtf16, Rect rect, bool visible,
            string? source = null, RichTextParser.InlineObjectStyle? presentation = null, Rect outerRect = default)
        {
            Key = key;
            StartUtf16 = startUtf16;
            Rect = rect;
            Visible = visible;
            Source = source;
            Presentation = presentation;
            OuterRect = outerRect;
        }

        public string Key { get; }
        public int StartUtf16 { get; }
        public int EndUtf16 => StartUtf16 + 1;
        public Rect Rect { get; }
        public bool Visible { get; }
        public string? Source { get; }
        public Rect OuterRect { get; }
        internal RichTextParser.InlineObjectStyle? Presentation { get; }
    }

    public readonly struct TextBlockPlaceholderGeometrySnapshot
    {
        internal TextBlockPlaceholderGeometrySnapshot(long contentVersion, long generation,
            IReadOnlyList<TextBlockPlaceholderGeometry> geometry, Vector2 paintPosition, Rect clipRect, float fitScale,
            Vector2Int visibleOutputSize = default, float flowStartY = float.NaN)
        {
            ContentVersion = contentVersion;
            Generation = generation;
            Geometry = geometry;
            PaintPosition = paintPosition;
            ClipRect = clipRect;
            FitScale = fitScale;
            VisibleOutputSize = visibleOutputSize;
            FlowStartY = float.IsFinite(flowStartY) ? flowStartY : float.NaN;
        }

        public long ContentVersion { get; }
        public long Generation { get; }
        public IReadOnlyList<TextBlockPlaceholderGeometry> Geometry { get; }
        public Vector2 PaintPosition { get; }
        public Rect ClipRect { get; }
        public float FitScale { get; }
        public Vector2Int VisibleOutputSize { get; }
        public float FlowStartY { get; }
    }
}
