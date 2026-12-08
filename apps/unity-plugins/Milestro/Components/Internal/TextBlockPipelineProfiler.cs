using Unity.Profiling;

namespace Milestro.Components.Internal
{
    internal static class TextBlockPipelineProfiler
    {
        internal static bool Enabled;

        internal static readonly ProfilerMarker UpdateMarker =
            new ProfilerMarker("Milestro.TextBlock.Update");
        internal static readonly ProfilerMarker RebuildMarker =
            new ProfilerMarker("Milestro.TextBlock.Rebuild");
        internal static readonly ProfilerMarker ApplyOutputMarker =
            new ProfilerMarker("Milestro.TextBlock.ApplyOutput");
        internal static readonly ProfilerMarker RasterMeasureMarker =
            new ProfilerMarker("Milestro.TextBlock.RasterMeasure");
        internal static readonly ProfilerMarker SettingsMarker =
            new ProfilerMarker("Milestro.TextBlock.Settings");
        internal static readonly ProfilerMarker ViewportMarker =
            new ProfilerMarker("Milestro.TextBlock.Viewport");
        internal static readonly ProfilerMarker TargetRebuildMarker =
            new ProfilerMarker("Milestro.TextBlock.TargetRebuild");
        internal static readonly ProfilerMarker SizeMarker =
            new ProfilerMarker("Milestro.TextBlock.Size");
        internal static readonly ProfilerMarker BuildParagraphsMarker =
            new ProfilerMarker("Milestro.TextBlock.BuildParagraphs");
        internal static readonly ProfilerMarker ResizeParagraphsMarker =
            new ProfilerMarker("Milestro.TextBlock.ResizeParagraphs");
        internal static readonly ProfilerMarker BuildCommandsMarker =
            new ProfilerMarker("Milestro.TextBlock.BuildCommands");
        internal static readonly ProfilerMarker SubmitMarker =
            new ProfilerMarker("Milestro.TextBlock.Submit");
        internal static readonly ProfilerMarker ParseRichTextMarker =
            new ProfilerMarker("Milestro.TextBlock.ParseRichText");
        internal static readonly ProfilerMarker ConvertRichTextMarker =
            new ProfilerMarker("Milestro.TextBlock.ConvertRichText");
        internal static readonly ProfilerMarker CreateNativeParagraphsMarker =
            new ProfilerMarker("Milestro.TextBlock.CreateNativeParagraphs");
        internal static readonly ProfilerMarker PlainTextMarker =
            new ProfilerMarker("Milestro.TextBlock.PlainText");
        internal static readonly ProfilerMarker BlockMetadataMarker =
            new ProfilerMarker("Milestro.TextBlock.BlockMetadata");
        internal static readonly ProfilerMarker ContentSnapshotMarker =
            new ProfilerMarker("Milestro.TextBlock.ContentSnapshot");
        internal static readonly ProfilerMarker RetireParagraphsMarker =
            new ProfilerMarker("Milestro.TextBlock.RetireParagraphs");
        internal static readonly ProfilerMarker CreateBaseStylesMarker =
            new ProfilerMarker("Milestro.TextBlock.CreateBaseStyles");
        internal static readonly ProfilerMarker NoWrapProbeLayoutMarker =
            new ProfilerMarker("Milestro.TextBlock.NoWrapProbeLayout");
        internal static readonly ProfilerMarker NoWrapMeasureMarker =
            new ProfilerMarker("Milestro.TextBlock.NoWrapMeasure");
        internal static readonly ProfilerMarker NoWrapFinalLayoutMarker =
            new ProfilerMarker("Milestro.TextBlock.NoWrapFinalLayout");
        internal static readonly ProfilerMarker NoWrapHeightMarker =
            new ProfilerMarker("Milestro.TextBlock.NoWrapHeight");
    }
}
