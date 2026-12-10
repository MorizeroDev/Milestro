using System;
using System.Collections.Generic;
using Milestro.Model;
using Milestro.RichTextParser;
using Milestro.Skia;
using UnityEngine;

namespace Milestro.Components.Internal
{
    internal interface ITextBlockRenderTarget : IDisposable
    {
        Texture? OutputTexture { get; }
        Rect OutputUvRect { get; }
        int OutputWidth { get; }
        int OutputHeight { get; }
        bool HasOutput { get; }
        bool HasPendingWork { get; }
        long OutputVersion { get; }
        Vector2 ScrollOffset { get; }
        Vector2 ContentSize { get; }
        Vector2 ViewportSize { get; }
        Vector2 MaxScrollOffset { get; }
        TextBlockHorizontalScrollState HorizontalScrollState { get; }
        bool IsVertical { get; }
        bool IsVerticalRl => IsVertical;
        Exception? LastLayoutError { get; }

        bool NeedsLayoutPreparation => false;
        long LayoutGeneration => 0;
        int TotalGraphemeCount => 0;
        IReadOnlyList<NarrativeTimelineEvent> TimelineEvents => Array.Empty<NarrativeTimelineEvent>();
        IReadOnlyList<TextBlockPageInfo> Pages => Array.Empty<TextBlockPageInfo>();
        int ActivePageIndex => 0;
        ParagraphPayload? ActivePayload => null;

        event Action<UnitySkiaRenderTextureSurface.RenderSubmissionStatus>? RenderEventCompleted;
        event Action? SurfaceLost
        {
            add { }
            remove { }
        }

        void MarkPropertiesChanged();
        void MarkContentChanged();
        void MarkPaintChanged();
        void InvalidateFailedOutput();
        bool TryHitLink(Vector2 normalizedViewportPoint, out TextBlockLinkHit hit);
        bool TryGetContentSnapshot(out TextBlockContentSnapshot snapshot);
        bool TryGetLinkGeometrySnapshot(out TextBlockLinkGeometrySnapshot snapshot, out long generation);
        bool TryGetInlineImageGeometrySnapshot(out TextBlockLinkGeometrySnapshot snapshot);

        void SetRevealState(float revealGraphemes, float revealFadeGraphemes, float revealFadeOffsetY)
        {
            SetRevealState(revealGraphemes, revealFadeGraphemes, revealFadeOffsetY, 0f, default, 0);
        }

        void SetRevealState(float revealGraphemes,
            float revealFadeGraphemes,
            float revealFadeOffsetY,
            float revealSettledGraphemes,
            UnitySkiaRenderTextureSurface.RevealPauseBuffer revealPauses,
            int revealPauseCount)
        {
        }

        void SetActivePageIndex(int pageIndex)
        {
        }

        int GetGraphemeIndexAtUtf16(int globalUtf16Offset)
        {
            return 0;
        }

        bool TryGetGraphemeText(int globalGraphemeIndex, out string text)
        {
            text = string.Empty;
            return false;
        }

        bool TryGetTextQuerySnapshot(out TextBlockTextQuerySnapshot snapshot)
        {
            snapshot = default;
            return false;
        }

        bool TryGetOutputFlowSlice(out float startY, out float endY)
        {
            startY = 0f;
            endY = 0f;
            return false;
        }

        bool Rebuild(TextBlockRenderViewport viewport,
            ColorSpace colorSpace,
            TextBlockRenderTargetSettings settings,
            bool forceText,
            UnityEngine.Object? logContext);
    }
}
