namespace Milestro.Configuration
{
    public class MilestroConfiguration
    {
        public static MilestroConfiguration Configuration { get; set; } = new MilestroConfiguration();

        public TextInputShortcutConfiguration TextInputShortcut { get; set; } = new TextInputShortcutConfiguration();

        public ScrollAxisLockConfiguration ScrollAxisLock { get; set; } = new ScrollAxisLockConfiguration();

        public ScrollTweenConfiguration ScrollTween { get; set; } = new ScrollTweenConfiguration();

        public FontFamilyConfiguration FontFamily { get; set; } = new FontFamilyConfiguration();

        public TextInputConfiguration TextInput { get; set; } = new TextInputConfiguration();

        public RenderSurfaceConfiguration RenderSurface { get; set; } = new RenderSurfaceConfiguration();

        public WorldSpaceTextBlockConfiguration WorldSpaceTextBlock { get; set; } = new WorldSpaceTextBlockConfiguration();

        public IcuConfiguration Icu { get; set; } = new IcuConfiguration();

        public RichTextConfiguration RichText { get; set; } = new RichTextConfiguration();
    }
}
