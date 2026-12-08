using Milestro.Skia;

namespace Milestro.Components.Internal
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
            if (renderTarget is TextBlockRenderTarget target)
            {
                var graphic = GetComponent<TextBlock>();
                target.SetGlyphMeshPresentationAllowed(graphic != null && graphic.SupportsGlyphMeshPresentation);
            }
        }
    }
}
