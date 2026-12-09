using System.Collections.Generic;
using Milestro.Skia;

namespace Milestro.Components.Internal
{
    internal struct TextBlockLinkGeometryPublication
    {
        private const int InlineTokenCapacity = 4;

        private long nextToken;
        private long generation;
        private long latestSubmittedToken;
        private long inFlightToken0;
        private long inFlightToken1;
        private long inFlightToken2;
        private long inFlightToken3;
        private int inlineHead;
        private int inlineCount;
        private Queue<long>? overflowTokens;
        private bool published;
        private TextBlockLinkGeometrySnapshot publishedSnapshot;

        internal bool HasInFlight => InFlightCount > 0;
        internal int InFlightCount => inlineCount + (overflowTokens?.Count ?? 0);
        internal long LatestSubmittedToken => latestSubmittedToken;

        internal void PublishImmediate(TextBlockLinkGeometrySnapshot snapshot)
        {
            AdvanceGeneration();
            publishedSnapshot = snapshot;
            published = true;
        }

        internal long Submit(bool hasGeometry,
            TextBlockLinkGeometrySnapshot snapshot,
            bool replaceLastInFlight = false)
        {
            var token = NextToken();
            latestSubmittedToken = token;
            if (replaceLastInFlight && HasInFlight)
            {
                ReplaceTailToken(token);
            }
            else
            {
                EnqueueToken(token);
            }

            if (hasGeometry)
            {
                PublishImmediate(snapshot);
            }
            else
            {
                InvalidatePublished();
            }

            return token;
        }

        internal bool TryCompleteNext(UnitySkiaRenderTextureSurface.RenderSubmissionStatus status,
            out long completedToken,
            out bool isLatest)
        {
            _ = status;
            if (!TryDequeueToken(out completedToken))
            {
                isLatest = false;
                return false;
            }

            isLatest = completedToken != 0 && completedToken == latestSubmittedToken;
            return true;
        }

        internal bool TryComplete(long token,
            UnitySkiaRenderTextureSurface.RenderSubmissionStatus status,
            out bool isLatest)
        {
            _ = status;
            isLatest = false;
            if (token == 0 || !TryPeekHeadToken(out var headToken) || headToken != token)
            {
                return false;
            }

            TryDequeueToken(out _);
            isLatest = token == latestSubmittedToken;
            return true;
        }

        internal void ClearInFlight()
        {
            inlineHead = 0;
            inlineCount = 0;
            overflowTokens?.Clear();
            latestSubmittedToken = 0;
        }

        internal void InvalidatePublished()
        {
            if (!published)
            {
                return;
            }

            AdvanceGeneration();
            published = false;
            publishedSnapshot = default;
        }

        internal bool TryGetPublished(out TextBlockLinkGeometrySnapshot snapshot, out long publishedGeneration)
        {
            snapshot = publishedSnapshot;
            publishedGeneration = generation;
            return published;
        }

        internal bool TryGetPresentation(out TextBlockLinkGeometrySnapshot snapshot)
        {
            snapshot = publishedSnapshot;
            return published;
        }

        internal void Reset()
        {
            InvalidatePublished();
            ClearInFlight();
        }

        private long NextToken()
        {
            unchecked
            {
                ++nextToken;
                if (nextToken == 0)
                {
                    ++nextToken;
                }

                return nextToken;
            }
        }

        private void AdvanceGeneration()
        {
            unchecked
            {
                ++generation;
                if (generation == 0)
                {
                    ++generation;
                }
            }
        }

        private void EnqueueToken(long token)
        {
            if (inlineCount < InlineTokenCapacity && (overflowTokens == null || overflowTokens.Count == 0))
            {
                var slot = (inlineHead + inlineCount) % InlineTokenCapacity;
                WriteInlineToken(slot, token);
                ++inlineCount;
                return;
            }

            overflowTokens ??= new Queue<long>();
            overflowTokens.Enqueue(token);
        }

        private void ReplaceTailToken(long token)
        {
            if (overflowTokens != null && overflowTokens.Count > 0)
            {
                var count = overflowTokens.Count;
                for (var i = 0; i < count - 1; ++i)
                {
                    overflowTokens.Enqueue(overflowTokens.Dequeue());
                }
                overflowTokens.Dequeue();
                overflowTokens.Enqueue(token);
                return;
            }

            if (inlineCount > 0)
            {
                var tailSlot = (inlineHead + inlineCount - 1) % InlineTokenCapacity;
                WriteInlineToken(tailSlot, token);
            }
        }

        private bool TryPeekHeadToken(out long token)
        {
            if (inlineCount > 0)
            {
                token = ReadInlineToken(inlineHead);
                return true;
            }

            if (overflowTokens != null && overflowTokens.Count > 0)
            {
                token = overflowTokens.Peek();
                return true;
            }

            token = 0;
            return false;
        }

        private bool TryDequeueToken(out long token)
        {
            if (inlineCount > 0)
            {
                token = ReadInlineToken(inlineHead);
                inlineHead = (inlineHead + 1) % InlineTokenCapacity;
                --inlineCount;
                if (overflowTokens != null && overflowTokens.Count > 0)
                {
                    var next = overflowTokens.Dequeue();
                    var tailSlot = (inlineHead + inlineCount) % InlineTokenCapacity;
                    WriteInlineToken(tailSlot, next);
                    ++inlineCount;
                }
                return true;
            }

            if (overflowTokens != null && overflowTokens.Count > 0)
            {
                token = overflowTokens.Dequeue();
                return true;
            }

            token = 0;
            return false;
        }

        private void WriteInlineToken(int slot, long token)
        {
            switch (slot)
            {
                case 0:
                    inFlightToken0 = token;
                    break;
                case 1:
                    inFlightToken1 = token;
                    break;
                case 2:
                    inFlightToken2 = token;
                    break;
                default:
                    inFlightToken3 = token;
                    break;
            }
        }

        private long ReadInlineToken(int slot)
        {
            switch (slot)
            {
                case 0:
                    return inFlightToken0;
                case 1:
                    return inFlightToken1;
                case 2:
                    return inFlightToken2;
                default:
                    return inFlightToken3;
            }
        }
    }
}
