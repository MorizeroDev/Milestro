using System.Collections.Generic;
using Milestro.RichTextParser;
using Milestro.Skia.TextLayout;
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
            foreach (var candidate in Links)
            {
                if (candidate.Occurrence == occurrence)
                {
                    link = candidate;
                    return true;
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
        }

        internal int Occurrence { get; }
        internal IReadOnlyList<Rect> Rects { get; }
        internal IReadOnlyList<TextBlockLinkBlockRange> BlockRanges { get; }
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
            Placeholders = placeholders ?? System.Array.Empty<TextBlockPlaceholderGeometry>();
            Elements = elements ?? System.Array.Empty<ParagraphPayload.ElementAnnotation>();
            ElementGeometry = elementGeometry ?? System.Array.Empty<TextBlockElementGeometry>();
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

        internal bool TryGetGeometry(int occurrence, out TextBlockLinkGeometry geometry)
        {
            foreach (var candidate in Geometry)
            {
                if (candidate.Occurrence == occurrence)
                {
                    geometry = candidate;
                    return true;
                }
            }

            geometry = default;
            return false;
        }

        internal bool TryGetElementGeometry(int occurrence, out TextBlockElementGeometry geometry)
        {
            foreach (var candidate in ElementGeometry)
            {
                if (candidate.Occurrence == occurrence)
                {
                    geometry = candidate;
                    return true;
                }
            }

            geometry = default;
            return false;
        }
    }
}
