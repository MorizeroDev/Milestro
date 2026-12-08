using System;
using Milestro.Model;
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
        Exception? LastLayoutError { get; }

        event Action<UnitySkiaRenderTextureSurface.RenderSubmissionStatus>? RenderEventCompleted;

        void MarkPropertiesChanged();
        void MarkContentChanged();
        void MarkPaintChanged();
        void InvalidateFailedOutput();
        bool TryHitLink(Vector2 normalizedViewportPoint, out TextBlockLinkHit hit);
        bool TryGetContentSnapshot(out TextBlockContentSnapshot snapshot);
        bool TryGetLinkGeometrySnapshot(out TextBlockLinkGeometrySnapshot snapshot, out long generation);
        bool TryGetInlineImageGeometrySnapshot(out TextBlockLinkGeometrySnapshot snapshot);

        bool TryGetTextQuerySnapshot(out TextBlockTextQuerySnapshot snapshot)
        {
            snapshot = default;
            return false;
        }
        bool Rebuild(TextBlockRenderViewport viewport,
            ColorSpace colorSpace,
            TextBlockRenderTargetSettings settings,
            bool forceText,
            UnityEngine.Object? logContext);
    }
}
