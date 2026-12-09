#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using Milestro.RichTextParser;
using Milestro.Skia.TextLayout;
using Milestro.Util;
using UnityEngine;

namespace Milestro.Components.Internal
{
    internal readonly struct TextBlockContentSnapshot
    {
        internal TextBlockContentSnapshot(long contentVersion,
            string plainText,
            IReadOnlyList<LinkAnnotation> links)
        {
            ContentVersion = contentVersion;
            PlainText = plainText;
            Links = links;
        }

        internal long ContentVersion { get; }
        internal string PlainText { get; }
        internal IReadOnlyList<LinkAnnotation> Links { get; }

        internal bool TryGetLink(int occurrence, out LinkAnnotation link)
        {
            if (Links != null)
            {
                if ((uint)occurrence < (uint)Links.Count && Links[occurrence].Occurrence == occurrence)
                {
                    link = Links[occurrence];
                    return true;
                }

                for (var index = 0; index < Links.Count; ++index)
                {
                    var candidate = Links[index];
                    if (candidate.Occurrence == occurrence)
                    {
                        link = candidate;
                        return true;
                    }
                }
            }

            link = default;
            return false;
        }

        internal string GetLinkLabel(LinkAnnotation link)
        {
            if (link.StartUtf16 < 0 ||
                link.EndUtf16 < link.StartUtf16 ||
                link.EndUtf16 > PlainText.Length)
            {
                return "";
            }

            return PlainText.Substring(link.StartUtf16, link.EndUtf16 - link.StartUtf16);
        }
    }

    internal readonly struct TextBlockLinkGeometry
    {
        internal TextBlockLinkGeometry(int occurrence,
            IReadOnlyList<Rect> rects,
            IReadOnlyList<TextBlockLinkBlockRange> blockRanges)
        {
            Occurrence = occurrence;
            Rects = rects;
            BlockRanges = blockRanges;
            if (rects != null && rects.Count > 0)
            {
                var bounds = rects[0];
                for (var index = 1; index < rects.Count; ++index)
                {
                    var next = rects[index];
                    bounds = Rect.MinMaxRect(
                        Mathf.Min(bounds.xMin, next.xMin),
                        Mathf.Min(bounds.yMin, next.yMin),
                        Mathf.Max(bounds.xMax, next.xMax),
                        Mathf.Max(bounds.yMax, next.yMax));
                }

                HasRects = true;
                Bounds = bounds;
            }
            else
            {
                HasRects = false;
                Bounds = default;
            }
        }

        internal int Occurrence { get; }
        internal IReadOnlyList<Rect> Rects { get; }
        internal IReadOnlyList<TextBlockLinkBlockRange> BlockRanges { get; }
        internal bool HasRects { get; }
        internal Rect Bounds { get; }
    }

    internal enum TextBlockLinkProgressionAxis
    {
        HorizontalTbY = 0,
        VerticalLrX = 1,
        VerticalRlX = 2,
    }

    /// <summary>
    /// Immutable link-geometry list augmented with monotonic prefix/suffix bounds along the
    /// document's block-progression axis so pointer hit-testing narrows candidate links in O(log L).
    /// </summary>
    internal sealed class TextBlockLinkGeometrySearchList : IReadOnlyList<TextBlockLinkGeometry>
    {
        private readonly TextBlockLinkGeometry[] entries;
        private readonly TextBlockLinkProgressionAxis axis;
        private readonly float[] prefixBound;
        private readonly float[] suffixBound;

        internal TextBlockLinkGeometrySearchList(TextBlockLinkGeometry[] entries,
            TextBlockLinkProgressionAxis axis)
        {
            this.entries = entries ?? Array.Empty<TextBlockLinkGeometry>();
            this.axis = axis;
            var count = this.entries.Length;
            if (count == 0)
            {
                prefixBound = Array.Empty<float>();
                suffixBound = Array.Empty<float>();
                return;
            }

            prefixBound = new float[count];
            suffixBound = new float[count];

            if (axis == TextBlockLinkProgressionAxis.VerticalRlX)
            {
                // In vertical-rl, columns progress from right to left as index increases:
                // prefixBound[i] = min_{0 <= k <= i} Bounds[k].xMin (monotonically non-increasing)
                // suffixBound[i] = max_{i <= k < count} Bounds[k].xMax (monotonically non-increasing)
                var runningMin = float.PositiveInfinity;
                for (var index = 0; index < count; ++index)
                {
                    if (this.entries[index].HasRects)
                    {
                        runningMin = Mathf.Min(runningMin, this.entries[index].Bounds.xMin);
                    }

                    prefixBound[index] = runningMin;
                }

                var runningMax = float.NegativeInfinity;
                for (var index = count - 1; index >= 0; --index)
                {
                    if (this.entries[index].HasRects)
                    {
                        runningMax = Mathf.Max(runningMax, this.entries[index].Bounds.xMax);
                    }

                    suffixBound[index] = runningMax;
                }
            }
            else
            {
                // HorizontalTbY (Y increases with index) or VerticalLrX (X increases with index):
                // prefixBound[i] = max_{0 <= k <= i} maxCoord(k) (monotonically non-decreasing)
                // suffixBound[i] = min_{i <= k < count} minCoord(k) (monotonically non-decreasing)
                var useX = axis == TextBlockLinkProgressionAxis.VerticalLrX;
                var runningMax = float.NegativeInfinity;
                for (var index = 0; index < count; ++index)
                {
                    if (this.entries[index].HasRects)
                    {
                        var bounds = this.entries[index].Bounds;
                        runningMax = Mathf.Max(runningMax, useX ? bounds.xMax : bounds.yMax);
                    }

                    prefixBound[index] = runningMax;
                }

                var runningMin = float.PositiveInfinity;
                for (var index = count - 1; index >= 0; --index)
                {
                    if (this.entries[index].HasRects)
                    {
                        var bounds = this.entries[index].Bounds;
                        runningMin = Mathf.Min(runningMin, useX ? bounds.xMin : bounds.yMin);
                    }

                    suffixBound[index] = runningMin;
                }
            }
        }

        public int Count => entries.Length;

        public TextBlockLinkGeometry this[int index] => entries[index];

        internal void ResolveCandidateWindow(Vector2 paragraphPoint, out int startIndex, out int endIndex)
        {
            var count = entries.Length;
            if (count == 0)
            {
                startIndex = 0;
                endIndex = 0;
                return;
            }

            if (axis == TextBlockLinkProgressionAxis.VerticalRlX)
            {
                var px = paragraphPoint.x;
                // First index where prefixBound[i] <= px (prefixBound is non-increasing)
                var low = 0;
                var high = count;
                while (low < high)
                {
                    var mid = low + ((high - low) >> 1);
                    if (prefixBound[mid] > px)
                    {
                        low = mid + 1;
                    }
                    else
                    {
                        high = mid;
                    }
                }

                startIndex = low;
                if (startIndex >= count)
                {
                    endIndex = startIndex;
                    return;
                }

                // First index where suffixBound[i] < px (suffixBound is non-increasing)
                low = startIndex;
                high = count;
                while (low < high)
                {
                    var mid = low + ((high - low) >> 1);
                    if (suffixBound[mid] >= px)
                    {
                        low = mid + 1;
                    }
                    else
                    {
                        high = mid;
                    }
                }

                endIndex = low;
                return;
            }

            var coord = axis == TextBlockLinkProgressionAxis.VerticalLrX ? paragraphPoint.x : paragraphPoint.y;
            // First index where prefixBound[i] >= coord (prefixBound is non-decreasing)
            var lo = 0;
            var hi = count;
            while (lo < hi)
            {
                var mid = lo + ((hi - lo) >> 1);
                if (prefixBound[mid] < coord)
                {
                    lo = mid + 1;
                }
                else
                {
                    hi = mid;
                }
            }

            startIndex = lo;
            if (startIndex >= count)
            {
                endIndex = startIndex;
                return;
            }

            // First index where suffixBound[i] > coord (suffixBound is non-decreasing)
            lo = startIndex;
            hi = count;
            while (lo < hi)
            {
                var mid = lo + ((hi - lo) >> 1);
                if (suffixBound[mid] <= coord)
                {
                    lo = mid + 1;
                }
                else
                {
                    hi = mid;
                }
            }

            endIndex = lo;
        }

        public IEnumerator<TextBlockLinkGeometry> GetEnumerator()
        {
            for (var index = 0; index < entries.Length; ++index)
            {
                yield return entries[index];
            }
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    internal readonly struct ResolvedPlaceholderLayoutEntry
    {
        internal ResolvedPlaceholderLayoutEntry(PlaceholderAnnotation annotation,
            bool hasBox,
            Rect blockLocalBox,
            Vector2 baseOffset,
            float alignmentOffsetX)
        {
            Annotation = annotation;
            HasBox = hasBox;
            BlockLocalBox = blockLocalBox;
            BaseOffset = baseOffset;
            AlignmentOffsetX = alignmentOffsetX;
        }

        internal PlaceholderAnnotation Annotation { get; }
        internal bool HasBox { get; }
        internal Rect BlockLocalBox { get; }
        internal Vector2 BaseOffset { get; }
        internal float AlignmentOffsetX { get; }
    }

    internal sealed class CachedPlaceholderLayoutTable
    {
        internal readonly ResolvedPlaceholderLayoutEntry[] Entries;
        internal readonly TextBlockLinkProgressionAxis Axis;
        internal readonly float[] PrefixBound;
        internal readonly float[] SuffixBound;
        internal int[]? GraphemeIndices;

        internal CachedPlaceholderLayoutTable(ResolvedPlaceholderLayoutEntry[] entries,
            TextBlockLinkProgressionAxis axis)
        {
            Entries = entries;
            Axis = axis;
            var count = entries.Length;
            if (count == 0)
            {
                PrefixBound = Array.Empty<float>();
                SuffixBound = Array.Empty<float>();
                return;
            }

            PrefixBound = new float[count];
            SuffixBound = new float[count];

            if (axis == TextBlockLinkProgressionAxis.VerticalRlX)
            {
                var runningMin = float.PositiveInfinity;
                for (var index = 0; index < count; ++index)
                {
                    ref readonly var entry = ref entries[index];
                    if (entry.HasBox)
                    {
                        runningMin = Mathf.Min(runningMin, entry.BaseOffset.x + entry.BlockLocalBox.xMin);
                    }

                    PrefixBound[index] = runningMin;
                }

                var runningMax = float.NegativeInfinity;
                for (var index = count - 1; index >= 0; --index)
                {
                    ref readonly var entry = ref entries[index];
                    if (entry.HasBox)
                    {
                        runningMax = Mathf.Max(runningMax, entry.BaseOffset.x + entry.BlockLocalBox.xMax);
                    }

                    SuffixBound[index] = runningMax;
                }
            }
            else
            {
                var useX = axis == TextBlockLinkProgressionAxis.VerticalLrX;
                var runningMax = float.NegativeInfinity;
                for (var index = 0; index < count; ++index)
                {
                    ref readonly var entry = ref entries[index];
                    if (entry.HasBox)
                    {
                        var coordMax = useX
                            ? entry.BaseOffset.x + entry.BlockLocalBox.xMax
                            : entry.BaseOffset.y + entry.BlockLocalBox.yMax;
                        runningMax = Mathf.Max(runningMax, coordMax);
                    }

                    PrefixBound[index] = runningMax;
                }

                var runningMin = float.PositiveInfinity;
                for (var index = count - 1; index >= 0; --index)
                {
                    ref readonly var entry = ref entries[index];
                    if (entry.HasBox)
                    {
                        var coordMin = useX
                            ? entry.BaseOffset.x + entry.BlockLocalBox.xMin
                            : entry.BaseOffset.y + entry.BlockLocalBox.yMin;
                        runningMin = Mathf.Min(runningMin, coordMin);
                    }

                    SuffixBound[index] = runningMin;
                }
            }
        }

        internal void ResolveVisibleWindow(Vector2 paintPosition,
            Rect clipRect,
            float fitScale,
            out int visibleStartIndex,
            out int visibleEndIndex)
        {
            var count = Entries.Length;
            if (count == 0 || clipRect.width <= 0f || clipRect.height <= 0f)
            {
                visibleStartIndex = 0;
                visibleEndIndex = 0;
                return;
            }

            if (Axis == TextBlockLinkProgressionAxis.VerticalRlX)
            {
                // Need outputRect.xMin < clipRect.xMax and outputRect.xMax > clipRect.xMin.
                // PrefixBound[i] is non-increasing min xMin: first i where PrefixBound[i] * fitScale + paintPosition.x < clipRect.xMax
                var low = 0;
                var high = count;
                while (low < high)
                {
                    var mid = low + ((high - low) >> 1);
                    if (!(PrefixBound[mid] * fitScale + paintPosition.x < clipRect.xMax))
                    {
                        low = mid + 1;
                    }
                    else
                    {
                        high = mid;
                    }
                }

                visibleStartIndex = low;
                if (visibleStartIndex >= count)
                {
                    visibleEndIndex = visibleStartIndex;
                    return;
                }

                // SuffixBound[i] is non-increasing max xMax: first i where !(SuffixBound[i] * fitScale + paintPosition.x > clipRect.xMin)
                low = visibleStartIndex;
                high = count;
                while (low < high)
                {
                    var mid = low + ((high - low) >> 1);
                    if (SuffixBound[mid] * fitScale + paintPosition.x > clipRect.xMin)
                    {
                        low = mid + 1;
                    }
                    else
                    {
                        high = mid;
                    }
                }

                visibleEndIndex = low;
                return;
            }

            var useXAxis = Axis == TextBlockLinkProgressionAxis.VerticalLrX;
            var paintOffset = useXAxis ? paintPosition.x : paintPosition.y;
            var clipMin = useXAxis ? clipRect.xMin : clipRect.yMin;
            var clipMax = useXAxis ? clipRect.xMax : clipRect.yMax;

            // PrefixBound[i] is non-decreasing max coordMax: first i where PrefixBound[i] * fitScale + paintOffset > clipMin
            var lo = 0;
            var hi = count;
            while (lo < hi)
            {
                var mid = lo + ((hi - lo) >> 1);
                if (!(PrefixBound[mid] * fitScale + paintOffset > clipMin))
                {
                    lo = mid + 1;
                }
                else
                {
                    hi = mid;
                }
            }

            visibleStartIndex = lo;
            if (visibleStartIndex >= count)
            {
                visibleEndIndex = visibleStartIndex;
                return;
            }

            // SuffixBound[i] is non-decreasing min coordMin: first i where !(SuffixBound[i] * fitScale + paintOffset < clipMax)
            lo = visibleStartIndex;
            hi = count;
            while (lo < hi)
            {
                var mid = lo + ((hi - lo) >> 1);
                if (SuffixBound[mid] * fitScale + paintOffset < clipMax)
                {
                    lo = mid + 1;
                }
                else
                {
                    hi = mid;
                }
            }

            visibleEndIndex = lo;
        }
    }

    /// <summary>
    /// Immutable O(1)-indexable placeholder geometry list backed by a layout-generation table
    /// and a binary-searched [VisibleStartIndex, VisibleEndIndex) viewport window.
    /// </summary>
    internal sealed class TextBlockPlaceholderGeometryList : IReadOnlyList<TextBlockPlaceholderGeometry>,
        IList<TextBlockPlaceholderGeometry>
    {
        private readonly CachedPlaceholderLayoutTable table;
        private readonly Vector2 paintPosition;
        private readonly Rect clipRect;
        private readonly float fitScale;
        private readonly float scrollOffsetX;
        private readonly float visualScrollOffsetX;
        private readonly bool isVertical;
        private readonly bool isPaged;
        private readonly int activePageStartUtf16;
        private readonly int activePageEndUtf16;
        private readonly float revealGraphemes;
        private readonly float revealFadeGraphemes;
        private readonly int[]? graphemeIndices;

        internal TextBlockPlaceholderGeometryList(CachedPlaceholderLayoutTable table,
            Vector2 paintPosition,
            Rect clipRect,
            float fitScale,
            float scrollOffsetX,
            float visualScrollOffsetX,
            bool isVertical,
            bool isPaged,
            int activePageStartUtf16,
            int activePageEndUtf16,
            float revealGraphemes,
            float revealFadeGraphemes,
            int[]? graphemeIndices)
        {
            this.table = table;
            this.paintPosition = paintPosition;
            this.clipRect = clipRect;
            this.fitScale = fitScale;
            this.scrollOffsetX = scrollOffsetX;
            this.visualScrollOffsetX = visualScrollOffsetX;
            this.isVertical = isVertical;
            this.isPaged = isPaged;
            this.activePageStartUtf16 = activePageStartUtf16;
            this.activePageEndUtf16 = activePageEndUtf16;
            this.revealGraphemes = revealGraphemes;
            this.revealFadeGraphemes = revealFadeGraphemes;
            this.graphemeIndices = graphemeIndices;

            table.ResolveVisibleWindow(paintPosition, clipRect, fitScale, out var startIdx, out var endIdx);
            VisibleStartIndex = startIdx;
            VisibleEndIndex = endIdx;
        }

        public int Count => table.Entries.Length;

        public bool IsReadOnly => true;

        TextBlockPlaceholderGeometry IList<TextBlockPlaceholderGeometry>.this[int index]
        {
            get => this[index];
            set => throw new NotSupportedException();
        }

        internal int VisibleStartIndex { get; }
        internal int VisibleEndIndex { get; }

        public TextBlockPlaceholderGeometry this[int index]
        {
            get
            {
                if ((uint)index >= (uint)table.Entries.Length)
                {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }

                ref readonly var entry = ref table.Entries[index];
                var annotation = entry.Annotation;
                if (!entry.HasBox)
                {
                    return new TextBlockPlaceholderGeometry(annotation.Key,
                        annotation.StartUtf16,
                        default,
                        visible: false,
                        annotation.Source,
                        annotation.Presentation,
                        default);
                }

                Vector2 offset;
                if (isVertical)
                {
                    offset = entry.BaseOffset;
                }
                else
                {
                    var paintOffsetX = TextBlockNoWrapHorizontalLayout.ResolvePaintOffsetX(
                        entry.AlignmentOffsetX,
                        scrollOffsetX,
                        visualScrollOffsetX);
                    offset = new Vector2(entry.BaseOffset.x + paintOffsetX / fitScale, entry.BaseOffset.y);
                }

                var outerRect = new Rect(entry.BlockLocalBox.position + offset, entry.BlockLocalBox.size);
                var visible = false;
                if (index >= VisibleStartIndex && index < VisibleEndIndex)
                {
                    var onActivePage = !isPaged ||
                                       (annotation.StartUtf16 >= activePageStartUtf16 &&
                                        annotation.EndUtf16 <= activePageEndUtf16);
                    if (onActivePage)
                    {
                        var outputRect = new Rect(outerRect.position * fitScale + paintPosition,
                            outerRect.size * fitScale);
                        visible = OverlapsPositiveArea(outputRect, clipRect);
                        if (visible && revealGraphemes >= 0f && graphemeIndices != null &&
                            (uint)index < (uint)graphemeIndices.Length)
                        {
                            var weight = TextBlockRenderTarget.EvaluateRevealWeight(graphemeIndices[index],
                                revealGraphemes,
                                revealFadeGraphemes);
                            visible &= weight > 0f;
                        }
                    }
                }

                var rect = outerRect;
                if (annotation.Presentation is { } presentation)
                {
                    rect = new Rect(outerRect.position + presentation.ContentRect.position,
                        presentation.ContentRect.size);
                    visible &= presentation.Visible;
                }

                return new TextBlockPlaceholderGeometry(annotation.Key,
                    annotation.StartUtf16,
                    rect,
                    visible,
                    annotation.Source,
                    annotation.Presentation,
                    outerRect);
            }
        }

        internal static void GetIterationWindow(IReadOnlyList<TextBlockPlaceholderGeometry> placeholders,
            out int startIndex,
            out int endIndex)
        {
            if (placeholders is TextBlockPlaceholderGeometryList windowed)
            {
                startIndex = windowed.VisibleStartIndex;
                endIndex = windowed.VisibleEndIndex;
                return;
            }

            startIndex = 0;
            endIndex = placeholders.Count;
        }

        private static bool OverlapsPositiveArea(Rect left, Rect right)
        {
            var xMin = Mathf.Max(left.xMin, right.xMin);
            var yMin = Mathf.Max(left.yMin, right.yMin);
            var xMax = Mathf.Min(left.xMax, right.xMax);
            var yMax = Mathf.Min(left.yMax, right.yMax);
            return xMax > xMin && yMax > yMin;
        }

        public int IndexOf(TextBlockPlaceholderGeometry item)
        {
            var comparer = EqualityComparer<TextBlockPlaceholderGeometry>.Default;
            for (var index = 0; index < table.Entries.Length; ++index)
            {
                if (comparer.Equals(this[index], item))
                {
                    return index;
                }
            }

            return -1;
        }

        public bool Contains(TextBlockPlaceholderGeometry item)
        {
            return IndexOf(item) >= 0;
        }

        public void CopyTo(TextBlockPlaceholderGeometry[] array, int arrayIndex)
        {
            if (array == null)
            {
                throw new ArgumentNullException(nameof(array));
            }

            if (arrayIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(arrayIndex));
            }

            if (array.Length - arrayIndex < table.Entries.Length)
            {
                throw new ArgumentException("Destination array is not long enough.");
            }

            for (var index = 0; index < table.Entries.Length; ++index)
            {
                array[arrayIndex + index] = this[index];
            }
        }

        void ICollection<TextBlockPlaceholderGeometry>.Add(TextBlockPlaceholderGeometry item)
        {
            throw new NotSupportedException();
        }

        void ICollection<TextBlockPlaceholderGeometry>.Clear()
        {
            throw new NotSupportedException();
        }

        void IList<TextBlockPlaceholderGeometry>.Insert(int index, TextBlockPlaceholderGeometry item)
        {
            throw new NotSupportedException();
        }

        bool ICollection<TextBlockPlaceholderGeometry>.Remove(TextBlockPlaceholderGeometry item)
        {
            throw new NotSupportedException();
        }

        void IList<TextBlockPlaceholderGeometry>.RemoveAt(int index)
        {
            throw new NotSupportedException();
        }

        public IEnumerator<TextBlockPlaceholderGeometry> GetEnumerator()
        {
            for (var index = 0; index < table.Entries.Length; ++index)
            {
                yield return this[index];
            }
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    /// <summary>
    /// The portion of one link annotation that falls inside a single paragraph block,
    /// expressed in that block's local UTF-16 range.
    /// </summary>
    internal readonly struct TextBlockLinkBlockRange
    {
        internal TextBlockLinkBlockRange(int blockIndex,
            int startUtf16,
            int endUtf16,
            Vector2 frameOffset)
        {
            BlockIndex = blockIndex;
            StartUtf16 = startUtf16;
            EndUtf16 = endUtf16;
            FrameOffset = frameOffset;
        }

        internal int BlockIndex { get; }
        internal int StartUtf16 { get; }
        internal int EndUtf16 { get; }

        /// <summary>
        /// Offset in unscaled paragraph coordinates from the stacked-content origin to this
        /// block's paragraph origin.
        /// </summary>
        internal Vector2 FrameOffset { get; }
    }

    internal readonly struct TextBlockElementGeometry
    {
        internal TextBlockElementGeometry(int occurrence,
            bool hasGeometry,
            Rect contentRect,
            Rect outputRect)
        {
            Occurrence = occurrence;
            HasGeometry = hasGeometry;
            ContentRect = contentRect;
            OutputRect = outputRect;
        }

        internal int Occurrence { get; }
        internal bool HasGeometry { get; }
        internal Rect ContentRect { get; }
        internal Rect OutputRect { get; }
    }

    internal readonly struct TextBlockLinkGeometrySnapshot
    {
        internal TextBlockLinkGeometrySnapshot(long contentVersion,
            IReadOnlyList<Paragraph> paragraphs,
            IReadOnlyList<LinkAnnotation> links,
            IReadOnlyList<TextBlockLinkGeometry> geometry,
            Vector2 paintPosition,
            Rect clipRect,
            Vector2Int visibleOutputSize,
            float fitScale = 1f,
            IReadOnlyList<TextBlockPlaceholderGeometry>? placeholders = null,
            IReadOnlyList<ParagraphPayload.ElementAnnotation>? elements = null,
            IReadOnlyList<TextBlockElementGeometry>? elementGeometry = null,
            float flowStartY = float.NaN)
        {
            ContentVersion = contentVersion;
            Paragraphs = paragraphs;
            Links = links;
            Geometry = geometry;
            PaintPosition = paintPosition;
            ClipRect = clipRect;
            VisibleOutputSize = visibleOutputSize;
            FitScale = fitScale > 0f && float.IsFinite(fitScale) ? fitScale : 1f;
            Placeholders = placeholders ?? Array.Empty<TextBlockPlaceholderGeometry>();
            Elements = elements ?? Array.Empty<ParagraphPayload.ElementAnnotation>();
            ElementGeometry = elementGeometry ?? Array.Empty<TextBlockElementGeometry>();
            FlowStartY = float.IsFinite(flowStartY) ? flowStartY : float.NaN;
        }

        internal long ContentVersion { get; }
        internal IReadOnlyList<Paragraph> Paragraphs { get; }
        internal IReadOnlyList<LinkAnnotation> Links { get; }
        internal IReadOnlyList<TextBlockLinkGeometry> Geometry { get; }
        internal Vector2 PaintPosition { get; }
        internal Rect ClipRect { get; }
        internal Vector2Int VisibleOutputSize { get; }
        internal float FitScale { get; }
        internal IReadOnlyList<TextBlockPlaceholderGeometry> Placeholders { get; }
        internal IReadOnlyList<ParagraphPayload.ElementAnnotation> Elements { get; }
        internal IReadOnlyList<TextBlockElementGeometry> ElementGeometry { get; }

        /// <summary>
        /// Flow-mode visible range start used when this snapshot's paint offset was produced.
        /// NaN outside flow mode. Geometry published by an older render must be mapped with
        /// this value instead of the live range, otherwise it drifts by one scroll frame.
        /// </summary>
        internal float FlowStartY { get; }

        internal bool TryGetLink(int occurrence, out LinkAnnotation link)
        {
            if (Links != null)
            {
                if ((uint)occurrence < (uint)Links.Count && Links[occurrence].Occurrence == occurrence)
                {
                    link = Links[occurrence];
                    return true;
                }

                for (var index = 0; index < Links.Count; ++index)
                {
                    var candidate = Links[index];
                    if (candidate.Occurrence == occurrence)
                    {
                        link = candidate;
                        return true;
                    }
                }
            }

            link = default;
            return false;
        }

        internal bool TryGetGeometry(int occurrence, out TextBlockLinkGeometry geometry)
        {
            if (Geometry != null)
            {
                if ((uint)occurrence < (uint)Geometry.Count && Geometry[occurrence].Occurrence == occurrence)
                {
                    geometry = Geometry[occurrence];
                    return true;
                }

                for (var index = 0; index < Geometry.Count; ++index)
                {
                    var candidate = Geometry[index];
                    if (candidate.Occurrence == occurrence)
                    {
                        geometry = candidate;
                        return true;
                    }
                }
            }

            geometry = default;
            return false;
        }

        internal bool TryGetElementGeometry(int occurrence, out TextBlockElementGeometry geometry)
        {
            if (ElementGeometry != null)
            {
                if ((uint)occurrence < (uint)ElementGeometry.Count &&
                    ElementGeometry[occurrence].Occurrence == occurrence)
                {
                    geometry = ElementGeometry[occurrence];
                    return true;
                }

                for (var index = 0; index < ElementGeometry.Count; ++index)
                {
                    var candidate = ElementGeometry[index];
                    if (candidate.Occurrence == occurrence)
                    {
                        geometry = candidate;
                        return true;
                    }
                }
            }

            geometry = default;
            return false;
        }

        internal bool TryHitLink(Vector2 normalizedViewportPoint, out LinkAnnotation hitLink)
        {
            hitLink = default;
            if (Links == null ||
                Links.Count == 0 ||
                Paragraphs == null ||
                Paragraphs.Count == 0 ||
                !FloatUtil.IsFinite(normalizedViewportPoint.x) ||
                !FloatUtil.IsFinite(normalizedViewportPoint.y) ||
                normalizedViewportPoint.x < 0f ||
                normalizedViewportPoint.x > 1f ||
                normalizedViewportPoint.y < 0f ||
                normalizedViewportPoint.y > 1f)
            {
                return false;
            }

            var outputPoint = new Vector2(normalizedViewportPoint.x * VisibleOutputSize.x,
                normalizedViewportPoint.y * VisibleOutputSize.y);
            if (!ClipRect.Contains(outputPoint))
            {
                return false;
            }

            var scale = FitScale > 0f && float.IsFinite(FitScale) ? FitScale : 1f;
            var paragraphPoint = (outputPoint - PaintPosition) / scale;

            if (Geometry is TextBlockLinkGeometrySearchList searchList)
            {
                searchList.ResolveCandidateWindow(paragraphPoint, out var startIndex, out var endIndex);
                for (var index = startIndex; index < endIndex; ++index)
                {
                    var geometry = searchList[index];
                    if (!geometry.HasRects || !geometry.Bounds.Contains(paragraphPoint))
                    {
                        continue;
                    }

                    if (!TryGetLink(geometry.Occurrence, out var annotation))
                    {
                        continue;
                    }

                    if (HitTestBlockRanges(geometry.BlockRanges, paragraphPoint))
                    {
                        hitLink = annotation;
                        return true;
                    }
                }

                return false;
            }

            for (var index = 0; index < Links.Count; ++index)
            {
                var annotation = Links[index];
                if (!TryGetGeometry(annotation.Occurrence, out var geometry))
                {
                    continue;
                }

                if (HitTestBlockRanges(geometry.BlockRanges, paragraphPoint))
                {
                    hitLink = annotation;
                    return true;
                }
            }

            return false;
        }

        private bool HitTestBlockRanges(IReadOnlyList<TextBlockLinkBlockRange> blockRanges, Vector2 paragraphPoint)
        {
            for (var rangeIndex = 0; rangeIndex < blockRanges.Count; ++rangeIndex)
            {
                var blockRange = blockRanges[rangeIndex];
                if (blockRange.BlockIndex < 0 || blockRange.BlockIndex >= Paragraphs.Count)
                {
                    continue;
                }

                var blockPoint = paragraphPoint - blockRange.FrameOffset;
                if (Paragraphs[blockRange.BlockIndex].HitTestRange(blockRange.StartUtf16,
                        blockRange.EndUtf16,
                        blockPoint))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
