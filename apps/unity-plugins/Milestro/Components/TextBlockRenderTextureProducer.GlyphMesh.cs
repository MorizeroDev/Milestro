using Milestro.Components.Internal;
using Milestro.Configuration;
using Milestro.Skia;

namespace Milestro.Components
{
    public partial class TextBlockRenderTextureProducer
    {
        private TextPipelineFreshness retiredFreshness;
        internal TextGlyphMeshOutput? GlyphMeshOutput => (renderTarget as TextBlockRenderTarget)?.GlyphMeshOutput;
        internal TextPipelineFreshness Freshness => (renderTarget as TextBlockRenderTarget)?.Freshness ?? retiredFreshness;
        internal void BeginFreshnessWindow()
        {
            if (RenderTarget is TextBlockRenderTarget target)
            {
                target.Freshness.BeginWindow();
            }
        }

        private void UpdateGlyphMeshPresentationCapability()
        {
            if (renderTarget is not TextBlockRenderTarget target)
            {
                return;
            }

            var glyphMeshEnabled = MilestroConfiguration.Configuration?.RenderSurface?.EnableTextGlyphMesh == true;
            if (!glyphMeshEnabled && target.GlyphMeshOutput == null)
            {
                return;
            }

            var graphic = CanvasPresenterComponent();
            target.SetGlyphMeshPresentationAllowed(graphic != null && graphic.SupportsGlyphMeshPresentation);
        }
    }
}
