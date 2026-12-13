using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Text;
using AOT;
using Milestro.Binding;
using Milestro.Components.Internal;
using Milestro.Model;
using Paraparty.UnityNative.Base;
using UnityEngine;

namespace Milestro.Skia.TextLayout
{
    public class Paragraph : DisposableNativeObject
    {
        private static readonly MilestroCTypes.SkiaTextlayoutParagraphRectCallback s_collectRectCallback =
            CollectRectCallback;
        private static readonly MilestroCTypes.SkiaTextlayoutParagraphRectCallback s_collectMinMaxRectCallback =
            CollectMinMaxRectCallback;
        private static readonly MilestroCTypes.SkiaTextlayoutParagraphTextBoxCallback s_collectTextBoxCallback =
            CollectTextBoxCallback;

        [MonoPInvokeCallback(typeof(MilestroCTypes.SkiaTextlayoutParagraphRectCallback))]
        private static ulong CollectRectCallback(IntPtr context, float left, float top, float right, float bottom)
        {
            if (context != IntPtr.Zero && GCHandle.FromIntPtr(context).Target is List<Rect> rects)
            {
                rects.Add(new Rect(left, top, right - left, bottom - top));
            }

            return 0;
        }

        [MonoPInvokeCallback(typeof(MilestroCTypes.SkiaTextlayoutParagraphRectCallback))]
        private static ulong CollectMinMaxRectCallback(IntPtr context, float left, float top, float right, float bottom)
        {
            if (context != IntPtr.Zero && GCHandle.FromIntPtr(context).Target is List<Rect> rects)
            {
                rects.Add(Rect.MinMaxRect(left, top, right, bottom));
            }

            return 0;
        }

        [MonoPInvokeCallback(typeof(MilestroCTypes.SkiaTextlayoutParagraphTextBoxCallback))]
        private static ulong CollectTextBoxCallback(IntPtr context,
            float left, float top, float right, float bottom, int direction)
        {
            if (context != IntPtr.Zero && GCHandle.FromIntPtr(context).Target is List<ParagraphTextBox> boxes)
            {
                boxes.Add(new ParagraphTextBox(Rect.MinMaxRect(left, top, right, bottom),
                    direction == 0 ? TextDirection.Rtl : TextDirection.Ltr));
            }

            return 0;
        }

        internal Paragraph(IntPtr ptr)
            : base(ptr)
        {
        }

        internal IntPtr DetachNativePtr()
        {
            var nativePtr = NativePtr;
            ptr = IntPtr.Zero;
            return nativePtr;
        }

        protected override void DisposeUnmanaged()
        {
            if (ptr != IntPtr.Zero)
            {
                var nativePtr = ptr;
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphDestroy(out nativePtr));
                ptr = nativePtr;
            }

            base.DisposeUnmanaged();
        }

        public void Layout(float width)
        {
            ThrowIfDisposed();
            using var measurement = TextPipelineDiagnostics.Measure(TextPipelineStage.ParagraphLayout);
            TextPipelineDiagnostics.Record(TextPipelineCounter.ParagraphLayouts);
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphLayout(NativePtr, width));
        }

        public void LayoutWithInlineExtent(float inlineExtent)
        {
            using var measurement = TextPipelineDiagnostics.Measure(TextPipelineStage.ParagraphLayout);
            TextPipelineDiagnostics.Record(TextPipelineCounter.ParagraphLayouts);
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutParagraphLayoutWithInlineExtent(NativePtr, inlineExtent));
        }

        public WritingMode WritingMode
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphGetWritingMode(NativePtr, out var ret));
                return (WritingMode)ret;
            }
        }

        public bool IsVertical => WritingMode == WritingMode.VerticalRl || WritingMode == WritingMode.VerticalLr;

        public ParagraphLayoutMetrics LayoutMetrics
        {
            get
            {
                ThrowIfDisposed();
                if (!IsVertical)
                {
                    throw new NotSupportedException(
                        "Paragraph.LayoutMetrics is only supported for vertical-rl and vertical-lr. " +
                        "Use Height, LongestLine, and the existing horizontal metrics.");
                }

                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphGetLayoutMetrics(NativePtr,
                        out var physicalWidth,
                        out var physicalHeight,
                        out var contentLeft,
                        out var contentTop,
                        out var contentRight,
                        out var contentBottom,
                        out var inkLeft,
                        out var inkTop,
                        out var inkRight,
                        out var inkBottom,
                        out var longestInlineExtent,
                        out var minIntrinsicInlineExtent,
                        out var maxIntrinsicInlineExtent,
                        out var columnCount));

                if (columnCount > int.MaxValue)
                {
                    throw new InvalidOperationException("Native paragraph returned too many columns.");
                }

                var columns = new ParagraphColumnMetrics[(int)columnCount];
                for (var index = 0; index < columns.Length; ++index)
                {
                    ExitCodeUtil.ThrowIfFailed(
                        BindingC.SkiaTextlayoutParagraphGetColumnMetrics(NativePtr,
                            (ulong)index,
                            out var lineNumber,
                            out var hardBreak,
                            out var left,
                            out var top,
                            out var right,
                            out var bottom,
                            out var inlineExtent,
                            out var blockThickness,
                            out var physicalBaseline,
                            out var utf16Start,
                            out var utf16End,
                            out var utf16EndExcludingWhitespace,
                            out var utf16EndIncludingNewline));
                    columns[index] = new ParagraphColumnMetrics(lineNumber,
                        hardBreak != 0,
                        Rect.MinMaxRect(left, top, right, bottom),
                        inlineExtent,
                        blockThickness,
                        physicalBaseline,
                        utf16Start,
                        utf16End,
                        utf16EndExcludingWhitespace,
                        utf16EndIncludingNewline);
                }

                return new ParagraphLayoutMetrics(WritingMode,
                    new Vector2(physicalWidth, physicalHeight),
                    Rect.MinMaxRect(contentLeft, contentTop, contentRight, contentBottom),
                    Rect.MinMaxRect(inkLeft, inkTop, inkRight, inkBottom),
                    longestInlineExtent,
                    minIntrinsicInlineExtent,
                    maxIntrinsicInlineExtent,
                    columns);
            }
        }

        public float Height
        {
            get
            {
                ThrowIfDisposed();
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphGetHeight(NativePtr, out var ret));
                return ret;
            }
        }

        public float LongestLine
        {
            get
            {
                ThrowIfDisposed();
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphGetLongestLine(NativePtr, out var ret));
                return ret;
            }
        }

        public float MinIntrinsicWidth
        {
            get
            {
                ThrowIfVerticalLegacyEntryPoint("MinIntrinsicWidth");
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphGetMinIntrinsicWidth(NativePtr, out var ret));
                return ret;
            }
        }

        public float MaxIntrinsicWidth
        {
            get
            {
                ThrowIfVerticalLegacyEntryPoint("MaxIntrinsicWidth");
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphGetMaxIntrinsicWidth(NativePtr, out var ret));
                return ret;
            }
        }

        public float ResolveNoWrapContentWidth(string text)
        {
            ThrowIfVerticalLegacyEntryPoint("ResolveNoWrapContentWidth");
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutParagraphResolveNoWrapContentWidth(NativePtr,
                    (ulong)(text?.Length ?? 0),
                    out var ret));
            return ret;
        }

        public static float ResolveNoWrapProbeLayoutWidth(string text, float fontSize, float viewportWidth)
        {
            var textSize = Encoding.UTF8.GetByteCount(text ?? "");
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutResolveNoWrapProbeLayoutWidth((ulong)textSize,
                    fontSize,
                    viewportWidth,
                    out var ret));
            return ret;
        }

        public static float ResolveNoWrapLayoutWidth(float viewportWidth, float contentWidth)
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutResolveNoWrapLayoutWidth(viewportWidth, contentWidth, out var ret));
            return ret;
        }

        private void ThrowIfVerticalLegacyEntryPoint(string operation)
        {
            ThrowIfDisposed();
            if (IsVertical)
            {
                throw new NotSupportedException(
                    $"Paragraph.{operation} is not supported for vertical-rl. Use Layout(), LayoutWithInlineExtent(), and LayoutMetrics.");
            }
        }

        /// <summary>Returns true when <paramref name="position"/> lies inside a glyph box of the UTF-16 range.</summary>
        public bool HitTestRange(int startUtf16, int endUtf16, Vector2 position)
        {
            if (startUtf16 < 0 || endUtf16 <= startUtf16)
            {
                return false;
            }

            ThrowIfDisposed();

            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutParagraphHitTestRange(NativePtr,
                    (ulong)startUtf16,
                    (ulong)endUtf16,
                    position.x,
                    position.y,
                    out var hit));
            return hit != 0;
        }

        /// <summary>Tight paragraph-local rectangles covering the UTF-16 range, in visual order.</summary>
        public List<Rect> GetRectsForRange(int startUtf16, int endUtf16)
        {
            var rects = new List<Rect>();
            if (startUtf16 < 0 || endUtf16 <= startUtf16)
            {
                return rects;
            }

            ThrowIfDisposed();
            var handle = GCHandle.Alloc(rects);
            try
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphForEachRectInRange(NativePtr,
                    (ulong)startUtf16,
                    (ulong)endUtf16,
                    GCHandle.ToIntPtr(handle),
                    s_collectRectCallback));
            }
            finally
            {
                handle.Free();
            }
            return rects;
        }

        /// <summary>
        /// Like <see cref="GetRectsForRange(int, int)"/>, but reports CSS-style inline boxes (uniform text font
        /// thickness across the line or vertical column) used for hover and highlight painting. When
        /// <paramref name="excludePlaceholders"/> is true, atomic inline placeholder slots are omitted while retaining
        /// the line's unified inline metrics, matching CSS text-decoration skipping of atomic inlines.
        /// </summary>
        public List<Rect> GetInlineRectsForRange(int startUtf16, int endUtf16, bool excludePlaceholders = false)
        {
            var rects = new List<Rect>();
            if (startUtf16 < 0 || endUtf16 <= startUtf16)
            {
                return rects;
            }

            ThrowIfDisposed();
            var handle = GCHandle.Alloc(rects);
            try
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphForEachInlineRectInRange(NativePtr,
                    (ulong)startUtf16,
                    (ulong)endUtf16,
                    excludePlaceholders ? 1 : 0,
                    GCHandle.ToIntPtr(handle),
                    s_collectRectCallback));
            }
            finally
            {
                handle.Free();
            }
            return rects;
        }

        /// <summary>Paragraph-local caret anchor (leading edge, top) for a UTF-16 offset.</summary>
        public bool TryGetPositionAtUtf16(int utf16, out Vector2 position)
        {
            position = default;
            if (utf16 < 0)
            {
                return false;
            }

            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphGetPositionAtUtf16(NativePtr,
                (ulong)utf16,
                out var x,
                out var y,
                out var found));
            if (found == 0)
            {
                return false;
            }

            position = new Vector2(x, y);
            return true;
        }

        /// <summary>
        /// Boxes of the range with text direction, honouring height/width styles. A logical range that crosses
        /// LTR/RTL boundaries or line breaks yields several possibly non-adjacent boxes.
        /// </summary>
        public IReadOnlyList<ParagraphTextBox> GetTextBoxesForRange(int startUtf16,
            int endUtf16,
            RectHeightStyle heightStyle = RectHeightStyle.Tight,
            RectWidthStyle widthStyle = RectWidthStyle.Tight)
        {
            ThrowIfDisposed();
            var boxes = new List<ParagraphTextBox>();
            if (startUtf16 < 0 || endUtf16 <= startUtf16)
            {
                return boxes;
            }

            var handle = GCHandle.Alloc(boxes);
            try
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphForEachTextBoxInRange(NativePtr,
                    (ulong)startUtf16,
                    (ulong)endUtf16,
                    (int)heightStyle,
                    (int)widthStyle,
                    GCHandle.ToIntPtr(handle),
                    s_collectTextBoxCallback));
            }
            finally
            {
                handle.Free();
            }
            return boxes;
        }

        /// <summary>Grapheme cluster that contains the UTF-16 offset.</summary>
        public bool TryGetGraphemeClusterAt(int utf16, out ParagraphGraphemeCluster cluster)
        {
            cluster = default;
            if (utf16 < 0)
            {
                return false;
            }

            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphGetGlyphInfoAtUtf16(NativePtr,
                (ulong)utf16,
                out var left,
                out var top,
                out var right,
                out var bottom,
                out var start,
                out var end,
                out var direction,
                out var isEllipsis,
                out var found));
            if (found == 0)
            {
                return false;
            }

            cluster = CreateCluster(left, top, right, bottom, start, end, direction, isEllipsis);
            return true;
        }

        /// <summary>
        /// Enumerates grapheme clusters that overlap the UTF-16 range, in logical order. Clusters with no
        /// geometry (for example zero-width controls) are skipped.
        /// </summary>
        public List<ParagraphGraphemeCluster> GetGraphemeClusters(int startUtf16, int endUtf16)
        {
            var clusters = new List<ParagraphGraphemeCluster>();
            var offset = Math.Max(0, startUtf16);
            while (offset < endUtf16)
            {
                if (TryGetGraphemeClusterAt(offset, out var cluster))
                {
                    clusters.Add(cluster);
                    offset = Math.Max(cluster.EndUtf16, offset + 1);
                }
                else
                {
                    ++offset;
                }
            }

            return clusters;
        }

        /// <summary>
        /// Two-stage hit test: finds the grapheme cluster nearest to <paramref name="point"/> (paragraph-local) and
        /// reports whether the point is inside it, plus the nearest caret offset. Fails only for empty paragraphs.
        /// </summary>
        public bool TryHitTestPoint(Vector2 point, out ParagraphHitTestResult result)
        {
            result = default;
            if (!float.IsFinite(point.x) || !float.IsFinite(point.y))
            {
                return false;
            }

            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphGetClosestGlyphInfoAt(NativePtr,
                point.x,
                point.y,
                out var left,
                out var top,
                out var right,
                out var bottom,
                out var start,
                out var end,
                out var direction,
                out var isEllipsis,
                out var exact,
                out var found));
            if (found == 0)
            {
                return false;
            }

            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphGetGlyphPositionAtCoordinate(NativePtr,
                point.x,
                point.y,
                out var position,
                out var affinity));
            result = new ParagraphHitTestResult(exact != 0,
                CreateCluster(left, top, right, bottom, start, end, direction, isEllipsis),
                position,
                affinity == 0 ? TextAffinity.Upstream : TextAffinity.Downstream);
            return true;
        }

        /// <summary>Word range [start, end) containing the UTF-16 offset, using Unicode word boundaries.</summary>
        public bool TryGetWordBoundary(int utf16, out int startUtf16, out int endUtf16)
        {
            startUtf16 = 0;
            endUtf16 = 0;
            if (utf16 < 0)
            {
                return false;
            }

            ThrowIfDisposed();
            if (BindingC.SkiaTextlayoutParagraphGetWordBoundary(NativePtr, (ulong)utf16, out var start, out var end) < 0)
            {
                return false;
            }

            startUtf16 = (int)start;
            endUtf16 = (int)end;
            return true;
        }

        /// <summary>
        /// Per-line metrics for horizontal text, or per-column metrics for vertical-rl text (column zero is the
        /// rightmost). Unlike <see cref="LayoutMetrics"/> this works for both writing modes.
        /// </summary>
        public IReadOnlyList<ParagraphLineMetrics> GetLineMetrics()
        {
            ThrowIfDisposed();
            if (IsVertical)
            {
                var columns = LayoutMetrics.Columns;
                var verticalLines = new List<ParagraphLineMetrics>(columns.Count);
                foreach (var column in columns)
                {
                    verticalLines.Add(new ParagraphLineMetrics((int)column.LineNumber,
                        column.HardBreak,
                        column.PhysicalBounds,
                        column.PhysicalBaseline,
                        0f,
                        0f,
                        (int)column.Utf16Start,
                        (int)column.Utf16End,
                        (int)column.Utf16EndExcludingWhitespace,
                        (int)column.Utf16EndIncludingNewline));
                }

                return verticalLines;
            }

            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphGetLineCount(NativePtr, out var count));
            var lines = new List<ParagraphLineMetrics>((int)Math.Min(count, int.MaxValue));
            for (ulong index = 0; index < count; ++index)
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphGetLineMetricsAt(NativePtr,
                    index,
                    out var start,
                    out var end,
                    out var endExcludingWhitespace,
                    out var endIncludingNewline,
                    out var hardBreak,
                    out var left,
                    out var baseline,
                    out var ascent,
                    out var descent,
                    out var width,
                    out var height));
                lines.Add(new ParagraphLineMetrics((int)index,
                    hardBreak != 0,
                    new Rect(left, baseline - ascent, width, height),
                    baseline,
                    ascent,
                    descent,
                    (int)start,
                    (int)end,
                    (int)endExcludingWhitespace,
                    (int)endIncludingNewline));
            }

            return lines;
        }

        /// <summary>Line (or vertical column) index containing the UTF-16 offset, or -1.</summary>
        public int GetLineNumberAtUtf16(int utf16)
        {
            if (utf16 < 0)
            {
                return -1;
            }

            ThrowIfDisposed();
            if (IsVertical)
            {
                foreach (var column in LayoutMetrics.Columns)
                {
                    if ((ulong)utf16 >= column.Utf16Start && (ulong)utf16 < column.Utf16EndIncludingNewline)
                    {
                        return (int)column.LineNumber;
                    }
                }

                return -1;
            }

            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutParagraphGetLineNumberAtUtf16(NativePtr, (ulong)utf16, out var line));
            return line;
        }

        private static ParagraphGraphemeCluster CreateCluster(float left,
            float top,
            float right,
            float bottom,
            ulong start,
            ulong end,
            int direction,
            int isEllipsis)
        {
            return new ParagraphGraphemeCluster(Rect.MinMaxRect(left, top, right, bottom),
                (int)start,
                (int)end,
                direction == 0 ? TextDirection.Rtl : TextDirection.Ltr,
                isEllipsis != 0);
        }

        public IReadOnlyList<Rect> GetRectsForPlaceholders()
        {
            ThrowIfDisposed();
            var rects = new List<Rect>();
            var handle = GCHandle.Alloc(rects);
            try
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphGetRectsForPlaceholders(
                    NativePtr, GCHandle.ToIntPtr(handle), s_collectMinMaxRectCallback));
            }
            finally
            {
                handle.Free();
            }
            return rects.AsReadOnly();
        }

        public void Paint(Canvas canvas, Vector2 position)
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutParagraphPaint(NativePtr, canvas.NativePtr, position.x, position.y)
            );
        }

        public int GetGraphemeCount()
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphGetGraphemeCount(NativePtr, out var count));
            return checked((int)count);
        }

        public bool TryGetGraphemeUtf16Range(int graphemeIndex, out int startUtf16, out int endUtf16)
        {
            startUtf16 = 0;
            endUtf16 = 0;
            if (graphemeIndex < 0)
            {
                return false;
            }

            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphGetGraphemeUtf16Range(NativePtr,
                (ulong)graphemeIndex,
                out var s,
                out var e,
                out var found));
            if (found == 0)
            {
                return false;
            }

            startUtf16 = checked((int)s);
            endUtf16 = checked((int)e);
            return true;
        }

        public int GetGraphemeIndexAtUtf16(int utf16Offset)
        {
            ThrowIfDisposed();
            var clampedOffset = utf16Offset < 0 ? 0 : utf16Offset;
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphGetGraphemeIndexAtUtf16(NativePtr,
                (ulong)clampedOffset,
                out var idx));
            return checked((int)idx);
        }

        public void PaintRevealed(Canvas canvas,
            float x,
            float y,
            float revealedGraphemes,
            float fadeGraphemes = 0f,
            float fadeOffsetY = 0f)
        {
            if (canvas == null)
            {
                throw new ArgumentNullException(nameof(canvas));
            }

            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphPaintRevealed(NativePtr,
                canvas.NativePtr,
                x,
                y,
                revealedGraphemes,
                fadeGraphemes,
                fadeOffsetY));
        }

        public void PaintRevealed(Canvas canvas,
            Vector2 position,
            float revealedGraphemes,
            float fadeGraphemes = 0f,
            float fadeOffsetY = 0f)
        {
            PaintRevealed(canvas, position.x, position.y, revealedGraphemes, fadeGraphemes, fadeOffsetY);
        }

        internal GlyphLayoutSnapshot? CreateGlyphLayoutSnapshot()
        {
            ThrowIfDisposed();
            return GlyphLayoutSnapshot.TryCreate(this);
        }

        /// <summary>
        /// Emits every glyph of a horizontal paragraph with its bounds and advance. Not supported for vertical-rl
        /// paragraphs, which throw because the callback cannot describe rotated glyphs.
        /// </summary>
        public void SplitGlyph(IntPtr context, Vector2 position,
            MilestroCTypes.SkiaTextlayoutParagraphSplitGlyphCallback callback)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphSplitGlyph(NativePtr,
                context,
                position.x, position.y, callback
            ));
        }

        [Obsolete("Misspelled name; use SplitGlyph.")]
        public void SplitGlypl(IntPtr context, Vector2 position,
            MilestroCTypes.SkiaTextlayoutParagraphSplitGlyphCallback callback)
        {
            SplitGlyph(context, position, callback);
        }

        public unsafe void ToSDF(int sdfWidth,
            int sdfHeight,
            float sdfScale,
            float x, float y,
            void* distanceField)
        {
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphToSDF(NativePtr,
                sdfWidth, sdfHeight, sdfScale,
                x, y,
                distanceField
            ));
        }

        public Path ToPath(float x, float y)
        {
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphToPath(NativePtr, out var pathPtr, x, y));
            return new Path(pathPtr);
        }
    }
}
