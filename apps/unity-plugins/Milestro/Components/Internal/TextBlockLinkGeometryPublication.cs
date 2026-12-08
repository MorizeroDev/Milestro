using Milestro.Skia;

namespace Milestro.Components.Internal
{
    internal struct TextBlockLinkGeometryPublication
    {
        private long nextToken;
        private long generation;
        private long pendingToken;
        private bool pending;
        private bool pendingHasGeometry;
        private bool rebuildRequested;
        private TextBlockLinkGeometrySnapshot pendingSnapshot;
        private int ordinarySubmissionsPending;
        private bool controlledSubmissionRequired;
        private bool published;
        private TextBlockLinkGeometrySnapshot publishedSnapshot;

        internal bool HasPending => pending;
        internal bool RequiresControlledSubmission => controlledSubmissionRequired;
        internal bool CanBeginControlledSubmission => !pending && ordinarySubmissionsPending == 0;

        internal void RequireControlledSubmission()
        {
            controlledSubmissionRequired = true;
        }

        internal void TrackOrdinarySubmission()
        {
            if (controlledSubmissionRequired || pending)
            {
                throw new System.InvalidOperationException(
                    "Ordinary TextBlock submissions cannot overlap controlled link publication.");
            }

            ++ordinarySubmissionsPending;
        }

        internal bool CompleteOrdinarySubmission()
        {
            if (ordinarySubmissionsPending <= 0)
            {
                return false;
            }

            --ordinarySubmissionsPending;
            return true;
        }

        internal bool TryBegin(bool hasGeometry,
            TextBlockLinkGeometrySnapshot snapshot,
            out long token)
        {
            token = 0;
            if (hasGeometry)
            {
                controlledSubmissionRequired = true;
            }
            if (!CanBeginControlledSubmission)
            {
                return false;
            }

            token = NextToken();
            pending = true;
            pendingToken = token;
            pendingHasGeometry = hasGeometry;
            pendingSnapshot = hasGeometry ? snapshot : default;
            rebuildRequested = false;
            return true;
        }

        internal void RequestRebuild()
        {
            if (pending)
            {
                rebuildRequested = true;
            }
        }

        internal bool Complete(long token,
            UnitySkiaRenderTextureSurface.RenderSubmissionStatus status,
            out bool needsRebuild)
        {
            needsRebuild = false;
            if (!pending || token == 0 || token != pendingToken)
            {
                return false;
            }

            needsRebuild = rebuildRequested;
            var completedWithGeometry = pendingHasGeometry;
            var publish = status == UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn &&
                          completedWithGeometry;
            var snapshot = pendingSnapshot;
            ClearPending();
            if (publish)
            {
                AdvanceGeneration();
                publishedSnapshot = snapshot;
                published = true;
            }
            else if (status == UnitySkiaRenderTextureSurface.RenderSubmissionStatus.Drawn &&
                     !completedWithGeometry)
            {
                InvalidatePublished();
                if (!needsRebuild)
                {
                    controlledSubmissionRequired = false;
                }
            }

            return true;
        }

        internal bool Cancel(long token, out bool needsRebuild)
        {
            needsRebuild = false;
            if (!pending || token == 0 || token != pendingToken)
            {
                return false;
            }

            needsRebuild = rebuildRequested;
            ClearPending();
            return true;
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
            if (pending)
            {
                snapshot = pendingSnapshot;
                return pendingHasGeometry;
            }

            snapshot = publishedSnapshot;
            return published;
        }

        internal void Reset()
        {
            InvalidatePublished();
            ClearPending();
            ordinarySubmissionsPending = 0;
            controlledSubmissionRequired = false;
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

        private void ClearPending()
        {
            pending = false;
            pendingToken = 0;
            pendingHasGeometry = false;
            pendingSnapshot = default;
            rebuildRequested = false;
        }
    }
}
