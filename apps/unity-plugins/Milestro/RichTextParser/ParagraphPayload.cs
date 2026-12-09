#nullable enable
using System;
using System.Collections.Generic;
using System.Text;
using Milestro.Model;
using Milestro.Skia.TextLayout;
using UnityEngine;

namespace Milestro.RichTextParser
{
    internal readonly struct TateChuYokoAnnotation
    {
        internal TateChuYokoAnnotation(int startUtf16, int endUtf16,
            TateChuYokoSizing sizing = TateChuYokoSizing.Squeeze)
        {
            StartUtf16 = startUtf16;
            EndUtf16 = endUtf16;
            Sizing = sizing;
        }

        internal int StartUtf16 { get; }
        internal int EndUtf16 { get; }
        internal TateChuYokoSizing Sizing { get; }
    }

    internal readonly struct OrientationAnnotation
    {
        internal OrientationAnnotation(int startUtf16, int endUtf16,
            VerticalTextOrientation orientation)
        {
            StartUtf16 = startUtf16;
            EndUtf16 = endUtf16;
            Orientation = orientation;
        }

        internal int StartUtf16 { get; }
        internal int EndUtf16 { get; }
        internal VerticalTextOrientation Orientation { get; }
    }

    internal readonly struct NoWrapAnnotation
    {
        internal NoWrapAnnotation(int startUtf16, int endUtf16)
        {
            StartUtf16 = startUtf16;
            EndUtf16 = endUtf16;
        }

        internal int StartUtf16 { get; }
        internal int EndUtf16 { get; }
    }

    public class ParagraphPayload
    {
        internal readonly struct ElementAnnotation
        {
            internal ElementAnnotation(string id,
                int startUtf16,
                int endUtf16,
                int occurrence,
                int blockIndex)
            {
                Id = id;
                StartUtf16 = startUtf16;
                EndUtf16 = endUtf16;
                Occurrence = occurrence;
                BlockIndex = blockIndex;
            }

            internal string Id { get; }
            internal int StartUtf16 { get; }
            internal int EndUtf16 { get; }
            internal int Occurrence { get; }
            internal int BlockIndex { get; }
        }

        private static readonly IReadOnlyList<LinkAnnotation> EmptyLinks = Array.Empty<LinkAnnotation>();
        private static readonly IReadOnlyList<ElementAnnotation> EmptyElements =
            Array.Empty<ElementAnnotation>();
        private static readonly IReadOnlyList<RubyAnnotation> EmptyRubyAnnotations = Array.Empty<RubyAnnotation>();
        private static readonly IReadOnlyList<TateChuYokoAnnotation> EmptyTateChuYokoAnnotations =
            Array.Empty<TateChuYokoAnnotation>();
        private static readonly IReadOnlyList<OrientationAnnotation> EmptyOrientationAnnotations =
            Array.Empty<OrientationAnnotation>();
        private static readonly IReadOnlyList<NoWrapAnnotation> EmptyNoWrapAnnotations =
            Array.Empty<NoWrapAnnotation>();
        private static readonly IReadOnlyList<NarrativeTimelineEvent> EmptyTimelineEvents =
            Array.Empty<NarrativeTimelineEvent>();

        private List<LinkAnnotation>? links;
        private List<ElementAnnotation>? elements;
        private List<RubyAnnotation>? rubyAnnotations;
        private List<TateChuYokoAnnotation>? tateChuYokoAnnotations;
        private List<OrientationAnnotation>? orientationAnnotations;
        private List<NoWrapAnnotation>? noWrapAnnotations;
        private List<NarrativeTimelineEvent>? timelineEvents;
        private List<ParagraphBlock>? blocks;
        private bool hasInitializedFirstBlock;
        private readonly List<PlaceholderAnnotation> placeholders = new List<PlaceholderAnnotation>();

        public IReadOnlyList<PlaceholderAnnotation> Placeholders => placeholders.AsReadOnly();

        public bool UsesInputPrompts { get; internal set; }

        public IReadOnlyList<NarrativeTimelineEvent> TimelineEvents => timelineEvents ?? EmptyTimelineEvents;

        public int TotalLengthUtf16
        {
            get
            {
                var list = Blocks;
                return list.Count == 0 ? 0 : list[list.Count - 1].EndUtf16;
            }
        }

        internal void AddPlaceholder(PlaceholderAnnotation annotation) => placeholders.Add(annotation);

        public string GetPlainText()
        {
            var list = Blocks;
            if (list.Count == 0)
            {
                return string.Empty;
            }

            if (list.Count == 1)
            {
                return GetPlainText(list[0]);
            }

            var sortedPlaceholders = EnsureSortedPlaceholders();
            var blocksSorted = AreBlocksSorted(list);
            var placeholderCursor = 0;
            var builder = new StringBuilder();
            for (var blockIndex = 0; blockIndex < list.Count; ++blockIndex)
            {
                var block = list[blockIndex];
                if (!blocksSorted || sortedPlaceholders.Count == 0)
                {
                    if (sortedPlaceholders.Count == 0)
                    {
                        for (var segIndex = 0; segIndex < block.Segments.Count; ++segIndex)
                        {
                            builder.Append(block.Segments[segIndex].Content);
                        }
                    }
                    else
                    {
                        builder.Append(GetPlainText(block));
                    }
                    continue;
                }

                var nextBlockStart = blockIndex + 1 < list.Count
                    ? list[blockIndex + 1].StartUtf16
                    : int.MaxValue;
                ResolveBlockPlaceholderSlice(block,
                    nextBlockStart,
                    sortedPlaceholders,
                    ref placeholderCursor,
                    out var pStart,
                    out var pEnd);
                builder.Append(FormatBlockPlainText(block, sortedPlaceholders, pStart, pEnd));
            }

            return builder.ToString();
        }

        internal string PopulateBlockPlainTexts(List<string> destination)
        {
            destination.Clear();
            var list = Blocks;
            if (list.Count == 0)
            {
                return string.Empty;
            }

            if (destination.Capacity < list.Count)
            {
                destination.Capacity = list.Count;
            }

            var sortedPlaceholders = EnsureSortedPlaceholders();
            var blocksSorted = AreBlocksSorted(list);
            var placeholderCursor = 0;
            var totalLength = 0;
            for (var blockIndex = 0; blockIndex < list.Count; ++blockIndex)
            {
                var block = list[blockIndex];
                string blockText;
                if (sortedPlaceholders.Count == 0)
                {
                    blockText = FormatBlockPlainTextNoPlaceholders(block);
                }
                else if (blocksSorted)
                {
                    var nextBlockStart = blockIndex + 1 < list.Count
                        ? list[blockIndex + 1].StartUtf16
                        : int.MaxValue;
                    ResolveBlockPlaceholderSlice(block,
                        nextBlockStart,
                        sortedPlaceholders,
                        ref placeholderCursor,
                        out var pStart,
                        out var pEnd);
                    blockText = FormatBlockPlainText(block, sortedPlaceholders, pStart, pEnd);
                }
                else
                {
                    blockText = GetPlainText(block);
                }

                destination.Add(blockText);
                totalLength += blockText.Length;
            }

            if (destination.Count == 1)
            {
                return destination[0];
            }

            var fullBuilder = new StringBuilder(totalLength);
            for (var index = 0; index < destination.Count; ++index)
            {
                fullBuilder.Append(destination[index]);
            }

            return fullBuilder.ToString();
        }

        public string GetPlainText(ParagraphBlock block)
        {
            if (block == null)
            {
                throw new ArgumentNullException(nameof(block));
            }

            if (placeholders.Count == 0)
            {
                return FormatBlockPlainTextNoPlaceholders(block);
            }

            var blockPlaceholders = GetSortedPlaceholdersForBlock(block);
            return FormatBlockPlainText(block, blockPlaceholders, 0, blockPlaceholders.Count);
        }

        public ParagraphStyleState ParagraphStyle { get; set; } = new ParagraphStyleState();

        /// <summary>
        /// Block-level paragraphs in document order. A payload always contains at least one
        /// block; leading text that is not wrapped in a &lt;p&gt; element forms an anonymous
        /// block. Blocks join with no implicit separator: link and ruby annotation ranges
        /// index into the concatenation of all block texts.
        /// </summary>
        public IReadOnlyList<ParagraphBlock> Blocks => blocks ??= new List<ParagraphBlock> { new ParagraphBlock() };

        /// <summary>
        /// Read-only flattened snapshot of every block's segments, kept for single-paragraph
        /// consumers. Paragraph structure and content mutations belong on <see cref="Blocks"/>
        /// and each block's <see cref="ParagraphBlock.Segments"/> collection.
        /// </summary>
        public IReadOnlyList<TextSegment> Body
        {
            get
            {
                var all = new List<TextSegment>();
                foreach (var block in Blocks)
                {
                    all.AddRange(block.Segments);
                }
                return all;
            }
        }

        public IReadOnlyList<LinkAnnotation> Links => links ?? EmptyLinks;

        internal IReadOnlyList<ElementAnnotation> Elements => elements ?? EmptyElements;

        public IReadOnlyList<RubyAnnotation> RubyAnnotations => rubyAnnotations ?? EmptyRubyAnnotations;

        internal IReadOnlyList<TateChuYokoAnnotation> TateChuYokoAnnotations =>
            tateChuYokoAnnotations ?? EmptyTateChuYokoAnnotations;

        internal IReadOnlyList<OrientationAnnotation> OrientationAnnotations =>
            orientationAnnotations ?? EmptyOrientationAnnotations;

        internal IReadOnlyList<NoWrapAnnotation> NoWrapAnnotations =>
            noWrapAnnotations ?? EmptyNoWrapAnnotations;

        internal ParagraphBlock AddBlock(bool isExplicit, int startUtf16)
        {
            var list = blocks ??= new List<ParagraphBlock> { new ParagraphBlock() };
            if (!hasInitializedFirstBlock &&
                list.Count == 1 &&
                !list[0].IsExplicit &&
                !list[0].ForcePageBreak &&
                list[0].LengthUtf16 == 0 &&
                list[0].Segments.Count == 0)
            {
                hasInitializedFirstBlock = true;
                list[0].StartUtf16 = startUtf16;
                if (isExplicit)
                {
                    list[0].IsExplicit = true;
                }

                return list[0];
            }

            hasInitializedFirstBlock = true;
            var block = new ParagraphBlock
            {
                IsExplicit = isExplicit,
                StartUtf16 = startUtf16,
            };
            list.Add(block);
            return block;
        }

        internal ParagraphBlock AddPageBreakBlock(int startUtf16)
        {
            var list = blocks ??= new List<ParagraphBlock> { new ParagraphBlock() };
            if (!hasInitializedFirstBlock &&
                list.Count == 1 &&
                !list[0].IsExplicit &&
                !list[0].ForcePageBreak &&
                list[0].LengthUtf16 == 0 &&
                list[0].Segments.Count == 0)
            {
                hasInitializedFirstBlock = true;
                list[0].IsExplicit = true;
                list[0].ForcePageBreak = true;
                list[0].StartUtf16 = startUtf16;
                return list[0];
            }

            hasInitializedFirstBlock = true;
            var block = new ParagraphBlock
            {
                IsExplicit = true,
                ForcePageBreak = true,
                StartUtf16 = startUtf16,
            };
            list.Add(block);
            return block;
        }

        internal void AddLink(LinkAnnotation link)
        {
            links ??= new List<LinkAnnotation>();
            links.Add(link);
        }

        public void AddLinkRange(int startUtf16, int lengthUtf16, string href, string id = "")
        {
            if (string.IsNullOrEmpty(href))
            {
                throw new ArgumentException("Link href must be a non-empty string.", nameof(href));
            }

            if (startUtf16 < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(startUtf16), "Start UTF-16 offset must be non-negative.");
            }

            if (lengthUtf16 < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(lengthUtf16), "Length UTF-16 must be non-negative.");
            }

            if (lengthUtf16 == 0)
            {
                return;
            }

            var totalLength = TotalLengthUtf16;
            if (startUtf16 >= totalLength)
            {
                return;
            }

            var endUtf16 = (long)startUtf16 + lengthUtf16 > totalLength ? totalLength : startUtf16 + lengthUtf16;
            if (endUtf16 <= startUtf16)
            {
                return;
            }

            links ??= new List<LinkAnnotation>();
            var insertIndex = links.Count;
            while (insertIndex > 0 && links[insertIndex - 1].StartUtf16 > startUtf16)
            {
                insertIndex--;
            }

            links.Insert(insertIndex, new LinkAnnotation(href, id ?? string.Empty, startUtf16, endUtf16, insertIndex));
            for (var index = insertIndex + 1; index < links.Count; ++index)
            {
                var existing = links[index];
                links[index] = new LinkAnnotation(existing.Href, existing.Id, existing.StartUtf16, existing.EndUtf16, index);
            }
        }

        public void ApplyStyleRange(int startUtf16, int lengthUtf16, Action<TextStyleState> styleModifier)
        {
            if (styleModifier == null)
            {
                throw new ArgumentNullException(nameof(styleModifier));
            }

            if (startUtf16 < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(startUtf16), "Start UTF-16 offset must be non-negative.");
            }

            if (lengthUtf16 < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(lengthUtf16), "Length UTF-16 must be non-negative.");
            }

            if (lengthUtf16 == 0)
            {
                return;
            }

            var totalLength = TotalLengthUtf16;
            if (startUtf16 >= totalLength)
            {
                return;
            }

            var rangeStart = startUtf16;
            var rangeEnd = (long)startUtf16 + lengthUtf16 > totalLength ? totalLength : startUtf16 + lengthUtf16;
            if (rangeEnd <= rangeStart)
            {
                return;
            }

            var needsAnnotationRefresh = false;

            for (var index = 0; index < placeholders.Count; ++index)
            {
                var placeholder = placeholders[index];
                if (placeholder.StartUtf16 < rangeStart || placeholder.EndUtf16 > rangeEnd)
                {
                    continue;
                }

                var originalStyle = placeholder.TextStyle ?? new TextStyleState();
                var modifiedStyle = originalStyle.Clone();
                styleModifier(modifiedStyle);
                if (DidRangeAnnotationsChange(originalStyle, modifiedStyle))
                {
                    needsAnnotationRefresh = true;
                }

                if (placeholder.Presentation != null)
                {
                    placeholder.Presentation.Visible = modifiedStyle.InlineVisible;
                    placeholder.Presentation.InheritedTextColor = modifiedStyle.Color.HasValue
                        ? (Color32)modifiedStyle.Color.Value
                        : (Color32?)null;
                }

                placeholders[index] = new PlaceholderAnnotation(
                    placeholder.StartUtf16,
                    placeholder.Width,
                    placeholder.Height,
                    placeholder.Key,
                    modifiedStyle,
                    placeholder.Source,
                    placeholder.Presentation,
                    placeholder.SpriteRequest);
            }

            var blockList = Blocks;
            for (var blockIndex = 0; blockIndex < blockList.Count; ++blockIndex)
            {
                var block = blockList[blockIndex];
                if (block.LengthUtf16 <= 0 || block.EndUtf16 <= rangeStart || block.StartUtf16 >= rangeEnd)
                {
                    continue;
                }

                var blockPlaceholders = GetSortedPlaceholdersForBlock(block);
                var nextPlaceholder = 0;
                var cursor = block.StartUtf16;
                var updatedSegments = new List<TextSegment>(block.Segments.Count + 2);

                void ConsumePlaceholdersAtCursor()
                {
                    while (nextPlaceholder < blockPlaceholders.Count &&
                           blockPlaceholders[nextPlaceholder].StartUtf16 == cursor)
                    {
                        cursor++;
                        nextPlaceholder++;
                    }
                }

                for (var segIndex = 0; segIndex < block.Segments.Count; ++segIndex)
                {
                    var segment = block.Segments[segIndex];
                    var content = segment.Content ?? string.Empty;
                    if (content.Length == 0)
                    {
                        continue;
                    }

                    var originalStyle = segment.TextStyle ?? new TextStyleState();
                    TextStyleState? modifiedStyle = null;
                    var offset = 0;

                    while (offset < content.Length)
                    {
                        ConsumePlaceholdersAtCursor();
                        var count = content.Length - offset;
                        if (nextPlaceholder < blockPlaceholders.Count)
                        {
                            count = Math.Min(count, blockPlaceholders[nextPlaceholder].StartUtf16 - cursor);
                        }

                        if (count <= 0)
                        {
                            throw new InvalidOperationException("Invalid placeholder source position while splitting segments.");
                        }

                        var chunkStart = cursor;
                        var chunkEnd = cursor + count;

                        if (chunkEnd <= rangeStart || chunkStart >= rangeEnd)
                        {
                            AppendOrMergeSegment(updatedSegments, originalStyle, content.Substring(offset, count));
                        }
                        else
                        {
                            var overlapStart = Math.Max(chunkStart, rangeStart);
                            var overlapEnd = Math.Min(chunkEnd, rangeEnd);

                            if (overlapStart > chunkStart)
                            {
                                var prefixLen = overlapStart - chunkStart;
                                AppendOrMergeSegment(updatedSegments, originalStyle, content.Substring(offset, prefixLen));
                            }

                            if (overlapEnd > overlapStart)
                            {
                                if (modifiedStyle == null)
                                {
                                    modifiedStyle = originalStyle.Clone();
                                    styleModifier(modifiedStyle);
                                    if (DidRangeAnnotationsChange(originalStyle, modifiedStyle))
                                    {
                                        needsAnnotationRefresh = true;
                                    }
                                }

                                var midOffset = offset + (overlapStart - chunkStart);
                                var midLen = overlapEnd - overlapStart;
                                AppendOrMergeSegment(updatedSegments, modifiedStyle, content.Substring(midOffset, midLen));
                            }

                            if (chunkEnd > overlapEnd)
                            {
                                var suffixOffset = offset + (overlapEnd - chunkStart);
                                var suffixLen = chunkEnd - overlapEnd;
                                AppendOrMergeSegment(updatedSegments, originalStyle, content.Substring(suffixOffset, suffixLen));
                            }
                        }

                        cursor += count;
                        offset += count;
                    }
                }

                block.Segments.Clear();
                block.Segments.AddRange(updatedSegments);
            }

            if (needsAnnotationRefresh)
            {
                RebuildInlineRangeAnnotations();
            }
        }

        public ParagraphPayload SliceUtf16(int startUtf16, int endUtf16 = int.MaxValue)
        {
            if (startUtf16 < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(startUtf16), "Start UTF-16 offset must be non-negative.");
            }

            if (endUtf16 < startUtf16)
            {
                throw new ArgumentOutOfRangeException(nameof(endUtf16), "End UTF-16 offset must not be less than start.");
            }

            var totalLength = TotalLengthUtf16;
            var actualStart = Math.Min(startUtf16, totalLength);
            var actualEnd = Math.Min(endUtf16, totalLength);

            var sliced = new ParagraphPayload
            {
                ParagraphStyle = ParagraphStyle.Clone(),
                UsesInputPrompts = UsesInputPrompts,
            };

            var sourceBlocks = Blocks;
            var blockIndexMap = new Dictionary<int, int>(sourceBlocks.Count);

            if (actualEnd > actualStart)
            {
                for (var sourceBlockIndex = 0; sourceBlockIndex < sourceBlocks.Count; ++sourceBlockIndex)
                {
                    var block = sourceBlocks[sourceBlockIndex];
                    bool includeBlock;
                    if (block.LengthUtf16 > 0)
                    {
                        includeBlock = block.EndUtf16 > actualStart && block.StartUtf16 < actualEnd;
                    }
                    else
                    {
                        includeBlock = block.StartUtf16 >= actualStart && block.StartUtf16 < actualEnd;
                    }

                    if (!includeBlock)
                    {
                        continue;
                    }

                    var blockSliceStart = Math.Max(block.StartUtf16, actualStart);
                    var blockSliceEnd = Math.Min(block.EndUtf16, actualEnd);
                    var slicedBlockIndex = sliced.blocks?.Count ?? 0;
                    var slicedBlock = sliced.AddBlock(block.IsExplicit, blockSliceStart - actualStart);
                    if (sliced.blocks != null)
                    {
                        slicedBlockIndex = sliced.blocks.Count - 1;
                    }

                    blockIndexMap[sourceBlockIndex] = slicedBlockIndex;
                    slicedBlock.LengthUtf16 = blockSliceEnd - blockSliceStart;
                    slicedBlock.Style.CopyFrom(block.Style);
                    slicedBlock.ForcePageBreak = block.ForcePageBreak;

                    if (blockSliceStart > block.StartUtf16)
                    {
                        slicedBlock.Style.MarginTop = new MarginValue();
                        slicedBlock.Style.TextIndent = null;
                        slicedBlock.Style.TextIndentEm = null;
                        slicedBlock.ForcePageBreak = false;
                    }

                    if (block.LengthUtf16 > 0 && blockSliceEnd > blockSliceStart)
                    {
                        SliceBlockSegments(block, blockSliceStart, blockSliceEnd, slicedBlock);
                    }
                }
            }
            else
            {
                var emptyBlock = sliced.AddBlock(false, 0);
                emptyBlock.LengthUtf16 = 0;
            }

            for (var index = 0; index < placeholders.Count; ++index)
            {
                var placeholder = placeholders[index];
                if (placeholder.StartUtf16 >= actualStart && placeholder.EndUtf16 <= actualEnd)
                {
                    sliced.AddPlaceholder(new PlaceholderAnnotation(
                        placeholder.StartUtf16 - actualStart,
                        placeholder.Width,
                        placeholder.Height,
                        placeholder.Key,
                        placeholder.TextStyle?.Clone() ?? new TextStyleState(),
                        placeholder.Source,
                        placeholder.Presentation?.Clone(),
                        placeholder.SpriteRequest));
                }
            }

            if (links != null)
            {
                for (var index = 0; index < links.Count; ++index)
                {
                    var link = links[index];
                    if (link.EndUtf16 > actualStart && link.StartUtf16 < actualEnd)
                    {
                        var newStart = Math.Max(link.StartUtf16, actualStart) - actualStart;
                        var newEnd = Math.Min(link.EndUtf16, actualEnd) - actualStart;
                        sliced.AddLink(new LinkAnnotation(link.Href, link.Id, newStart, newEnd, sliced.Links.Count));
                    }
                }
            }

            if (rubyAnnotations != null)
            {
                for (var index = 0; index < rubyAnnotations.Count; ++index)
                {
                    var ruby = rubyAnnotations[index];
                    if (ruby.EndUtf16 > actualStart && ruby.StartUtf16 < actualEnd)
                    {
                        var newStart = Math.Max(ruby.StartUtf16, actualStart) - actualStart;
                        var newEnd = Math.Min(ruby.EndUtf16, actualEnd) - actualStart;
                        sliced.AddRuby(new RubyAnnotation(newStart, newEnd, ruby.Text, ruby.Style, ruby.Runs));
                    }
                }
            }

            if (tateChuYokoAnnotations != null)
            {
                for (var index = 0; index < tateChuYokoAnnotations.Count; ++index)
                {
                    var tcy = tateChuYokoAnnotations[index];
                    if (tcy.EndUtf16 > actualStart && tcy.StartUtf16 < actualEnd)
                    {
                        var newStart = Math.Max(tcy.StartUtf16, actualStart) - actualStart;
                        var newEnd = Math.Min(tcy.EndUtf16, actualEnd) - actualStart;
                        sliced.AddTateChuYoko(new TateChuYokoAnnotation(newStart, newEnd, tcy.Sizing));
                    }
                }
            }

            if (orientationAnnotations != null)
            {
                for (var index = 0; index < orientationAnnotations.Count; ++index)
                {
                    var orientation = orientationAnnotations[index];
                    if (orientation.EndUtf16 > actualStart && orientation.StartUtf16 < actualEnd)
                    {
                        var newStart = Math.Max(orientation.StartUtf16, actualStart) - actualStart;
                        var newEnd = Math.Min(orientation.EndUtf16, actualEnd) - actualStart;
                        sliced.AddOrientation(new OrientationAnnotation(newStart, newEnd, orientation.Orientation));
                    }
                }
            }

            if (noWrapAnnotations != null)
            {
                for (var index = 0; index < noWrapAnnotations.Count; ++index)
                {
                    var noWrap = noWrapAnnotations[index];
                    if (noWrap.EndUtf16 > actualStart && noWrap.StartUtf16 < actualEnd)
                    {
                        var newStart = Math.Max(noWrap.StartUtf16, actualStart) - actualStart;
                        var newEnd = Math.Min(noWrap.EndUtf16, actualEnd) - actualStart;
                        sliced.AddNoWrap(new NoWrapAnnotation(newStart, newEnd));
                    }
                }
            }

            if (elements != null)
            {
                for (var index = 0; index < elements.Count; ++index)
                {
                    var element = elements[index];
                    bool includeElement;
                    if (element.EndUtf16 > element.StartUtf16)
                    {
                        includeElement = element.EndUtf16 > actualStart && element.StartUtf16 < actualEnd;
                    }
                    else if (actualStart == actualEnd)
                    {
                        includeElement = element.StartUtf16 == actualStart;
                    }
                    else
                    {
                        includeElement = element.StartUtf16 >= actualStart &&
                                         (element.StartUtf16 < actualEnd ||
                                          (actualEnd == totalLength && element.StartUtf16 == totalLength));
                    }

                    if (!includeElement)
                    {
                        continue;
                    }

                    var newStart = Math.Max(element.StartUtf16, actualStart) - actualStart;
                    var newEnd = Math.Min(element.EndUtf16, actualEnd) - actualStart;
                    var mappedBlockIndex = element.BlockIndex >= 0 && blockIndexMap.TryGetValue(element.BlockIndex, out var targetBlock)
                        ? targetBlock
                        : -1;
                    sliced.elements ??= new List<ElementAnnotation>();
                    var occurrence = sliced.elements.Count;
                    sliced.elements.Add(new ElementAnnotation(element.Id, newStart, newEnd, occurrence, mappedBlockIndex));
                }
            }

            if (timelineEvents != null)
            {
                for (var index = 0; index < timelineEvents.Count; ++index)
                {
                    var ev = timelineEvents[index];
                    bool includeEvent;
                    if (actualStart == actualEnd)
                    {
                        includeEvent = ev.Utf16Offset == actualStart;
                    }
                    else
                    {
                        includeEvent = ev.Utf16Offset >= actualStart &&
                                       (ev.Utf16Offset < actualEnd ||
                                        (actualEnd == totalLength && ev.Utf16Offset == totalLength));
                    }

                    if (includeEvent)
                    {
                        sliced.AddTimelineEvent(ev.WithUtf16Offset(ev.Utf16Offset - actualStart));
                    }
                }
            }

            return sliced;
        }

        public void AddTimelineEvent(NarrativeTimelineEvent timelineEvent)
        {
            timelineEvents ??= new List<NarrativeTimelineEvent>();
            if (timelineEvents.Count == 0 ||
                timelineEvents[timelineEvents.Count - 1].Utf16Offset <= timelineEvent.Utf16Offset)
            {
                timelineEvents.Add(timelineEvent);
                return;
            }

            var insertIndex = timelineEvents.Count;
            while (insertIndex > 0 && timelineEvents[insertIndex - 1].Utf16Offset > timelineEvent.Utf16Offset)
            {
                insertIndex--;
            }

            timelineEvents.Insert(insertIndex, timelineEvent);
        }

        internal int BeginElement(string id, int startUtf16)
        {
            elements ??= new List<ElementAnnotation>();
            var occurrence = elements.Count;
            elements.Add(new ElementAnnotation(id, startUtf16, startUtf16, occurrence, -1));
            return occurrence;
        }

        internal void EndElement(int occurrence, int endUtf16, int blockIndex)
        {
            if (elements == null || occurrence < 0 || occurrence >= elements.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(occurrence));
            }

            var element = elements[occurrence];
            elements[occurrence] = new ElementAnnotation(element.Id,
                element.StartUtf16,
                endUtf16,
                occurrence,
                blockIndex);
        }

        public void AddRuby(RubyAnnotation annotation)
        {
            rubyAnnotations ??= new List<RubyAnnotation>();
            rubyAnnotations.Add(annotation);
        }

        internal void AddTateChuYoko(TateChuYokoAnnotation annotation)
        {
            tateChuYokoAnnotations ??= new List<TateChuYokoAnnotation>();
            tateChuYokoAnnotations.Add(annotation);
        }

        internal void AddOrientation(OrientationAnnotation annotation)
        {
            orientationAnnotations ??= new List<OrientationAnnotation>();
            orientationAnnotations.Add(annotation);
        }

        internal void AddNoWrap(NoWrapAnnotation annotation)
        {
            noWrapAnnotations ??= new List<NoWrapAnnotation>();
            noWrapAnnotations.Add(annotation);
        }

        internal void RebuildInlineRangeAnnotations()
        {
            tateChuYokoAnnotations?.Clear();
            orientationAnnotations?.Clear();
            noWrapAnnotations?.Clear();
            RichTextParser.CollectTateChuYokoRanges(this);
            RichTextParser.CollectOrientationRanges(this);
            RichTextParser.CollectNoWrapRanges(this);
        }

        public static ParagraphPayload MakeText(string text)
        {
            var ret = new ParagraphPayload();
            var block = ret.AddBlock(false, 0);
            block.Segments.Add(TextSegment.MakeText(text));
            block.LengthUtf16 = text.Length;
            return ret;
        }

        private static string FormatBlockPlainTextNoPlaceholders(ParagraphBlock block)
        {
            var segmentCount = block.Segments.Count;
            if (segmentCount == 0)
            {
                return string.Empty;
            }

            if (segmentCount == 1)
            {
                return block.Segments[0].Content ?? string.Empty;
            }

            var text = new StringBuilder();
            for (var segIndex = 0; segIndex < segmentCount; ++segIndex)
            {
                text.Append(block.Segments[segIndex].Content);
            }

            return text.ToString();
        }

        private static string FormatBlockPlainText(ParagraphBlock block,
            IReadOnlyList<PlaceholderAnnotation> sortedPlaceholders,
            int placeholderStart,
            int placeholderEnd)
        {
            if (placeholderStart >= placeholderEnd)
            {
                return FormatBlockPlainTextNoPlaceholders(block);
            }

            var text = new StringBuilder();
            for (var segIndex = 0; segIndex < block.Segments.Count; ++segIndex)
            {
                text.Append(block.Segments[segIndex].Content);
            }

            for (var index = placeholderStart; index < placeholderEnd; ++index)
            {
                var insertOffset = sortedPlaceholders[index].StartUtf16 - block.StartUtf16;
                if (insertOffset >= 0 && insertOffset <= text.Length)
                {
                    text.Insert(insertOffset, '\uFFFC');
                }
            }

            return text.ToString();
        }

        private static bool AreBlocksSorted(IReadOnlyList<ParagraphBlock> list)
        {
            for (var index = 1; index < list.Count; ++index)
            {
                if (list[index].StartUtf16 < list[index - 1].StartUtf16)
                {
                    return false;
                }
            }

            return true;
        }

        private IReadOnlyList<PlaceholderAnnotation> EnsureSortedPlaceholders()
        {
            if (placeholders.Count <= 1)
            {
                return placeholders;
            }

            for (var index = 1; index < placeholders.Count; ++index)
            {
                if (placeholders[index].StartUtf16 < placeholders[index - 1].StartUtf16)
                {
                    var copy = new (int Start, int Index, PlaceholderAnnotation Item)[placeholders.Count];
                    for (var i = 0; i < placeholders.Count; ++i)
                    {
                        var item = placeholders[i];
                        copy[i] = (item.StartUtf16, i, item);
                    }

                    Array.Sort(copy, (left, right) =>
                    {
                        var cmp = left.Start.CompareTo(right.Start);
                        return cmp != 0 ? cmp : left.Index.CompareTo(right.Index);
                    });

                    var sorted = new PlaceholderAnnotation[placeholders.Count];
                    for (var i = 0; i < copy.Length; ++i)
                    {
                        sorted[i] = copy[i].Item;
                    }

                    return sorted;
                }
            }

            return placeholders;
        }

        private static void ResolveBlockPlaceholderSlice(ParagraphBlock block,
            int nextBlockStart,
            IReadOnlyList<PlaceholderAnnotation> sortedPlaceholders,
            ref int cursor,
            out int startIndex,
            out int endIndex)
        {
            var blockStart = block.StartUtf16;
            var blockEnd = block.EndUtf16;
            if (blockEnd <= blockStart || sortedPlaceholders.Count == 0)
            {
                startIndex = 0;
                endIndex = 0;
                return;
            }

            while (cursor < sortedPlaceholders.Count && sortedPlaceholders[cursor].StartUtf16 < blockStart)
            {
                ++cursor;
            }

            startIndex = cursor;
            endIndex = startIndex;
            while (endIndex < sortedPlaceholders.Count && sortedPlaceholders[endIndex].StartUtf16 < blockEnd)
            {
                ++endIndex;
            }

            if (nextBlockStart >= blockEnd)
            {
                cursor = endIndex;
            }
            else
            {
                while (cursor < endIndex && sortedPlaceholders[cursor].StartUtf16 < nextBlockStart)
                {
                    ++cursor;
                }
            }
        }

        private List<PlaceholderAnnotation> GetSortedPlaceholdersForBlock(ParagraphBlock block)
        {
            var result = new List<PlaceholderAnnotation>();
            if (placeholders.Count == 0 || block.EndUtf16 <= block.StartUtf16)
            {
                return result;
            }

            var isSorted = true;
            for (var index = 1; index < placeholders.Count; ++index)
            {
                if (placeholders[index].StartUtf16 < placeholders[index - 1].StartUtf16)
                {
                    isSorted = false;
                    break;
                }
            }

            if (isSorted)
            {
                var low = 0;
                var high = placeholders.Count;
                while (low < high)
                {
                    var mid = low + ((high - low) >> 1);
                    if (placeholders[mid].StartUtf16 < block.StartUtf16)
                    {
                        low = mid + 1;
                    }
                    else
                    {
                        high = mid;
                    }
                }

                for (var index = low; index < placeholders.Count && placeholders[index].StartUtf16 < block.EndUtf16; ++index)
                {
                    var placeholder = placeholders[index];
                    if (block.ContainsRange(placeholder.StartUtf16, placeholder.EndUtf16))
                    {
                        result.Add(placeholder);
                    }
                }

                return result;
            }

            for (var index = 0; index < placeholders.Count; ++index)
            {
                var placeholder = placeholders[index];
                if (block.ContainsRange(placeholder.StartUtf16, placeholder.EndUtf16))
                {
                    result.Add(placeholder);
                }
            }

            result.Sort((left, right) => left.StartUtf16.CompareTo(right.StartUtf16));
            return result;
        }

        private void SliceBlockSegments(ParagraphBlock block, int sliceStart, int sliceEnd, ParagraphBlock targetBlock)
        {
            var blockPlaceholders = GetSortedPlaceholdersForBlock(block);
            var nextPlaceholder = 0;
            var cursor = block.StartUtf16;

            void ConsumePlaceholdersAtCursor()
            {
                while (nextPlaceholder < blockPlaceholders.Count &&
                       blockPlaceholders[nextPlaceholder].StartUtf16 == cursor)
                {
                    cursor++;
                    nextPlaceholder++;
                }
            }

            for (var segIndex = 0; segIndex < block.Segments.Count; ++segIndex)
            {
                var segment = block.Segments[segIndex];
                var content = segment.Content ?? string.Empty;
                if (content.Length == 0)
                {
                    continue;
                }

                TextStyleState? clonedStyle = null;
                var offset = 0;
                while (offset < content.Length)
                {
                    ConsumePlaceholdersAtCursor();
                    var count = content.Length - offset;
                    if (nextPlaceholder < blockPlaceholders.Count)
                    {
                        count = Math.Min(count, blockPlaceholders[nextPlaceholder].StartUtf16 - cursor);
                    }

                    if (count <= 0)
                    {
                        throw new InvalidOperationException("Invalid placeholder source position while slicing block.");
                    }

                    var chunkStart = cursor;
                    var chunkEnd = cursor + count;
                    var overlapStart = Math.Max(chunkStart, sliceStart);
                    var overlapEnd = Math.Min(chunkEnd, sliceEnd);
                    if (overlapEnd > overlapStart)
                    {
                        clonedStyle ??= segment.TextStyle?.Clone() ?? new TextStyleState();
                        var subOffset = offset + (overlapStart - chunkStart);
                        var subLen = overlapEnd - overlapStart;
                        AppendOrMergeSegment(targetBlock.Segments, clonedStyle, content.Substring(subOffset, subLen));
                    }

                    cursor += count;
                    offset += count;
                }
            }
        }

        private static void AppendOrMergeSegment(List<TextSegment> segments, TextStyleState style, string text)
        {
            if (text.Length == 0)
            {
                return;
            }

            if (segments.Count > 0 && ReferenceEquals(segments[segments.Count - 1].TextStyle, style))
            {
                segments[segments.Count - 1].Content += text;
                return;
            }

            segments.Add(TextSegment.MakeText(style, text));
        }

        private static bool DidRangeAnnotationsChange(TextStyleState before, TextStyleState after)
        {
            return before.NoWrap != after.NoWrap ||
                   before.TextOrientation != after.TextOrientation ||
                   before.TextCombineUprightAll != after.TextCombineUprightAll ||
                   before.CombineUprightDigits != after.CombineUprightDigits ||
                   before.TextCombineUprightSizing != after.TextCombineUprightSizing;
        }
    }
}
