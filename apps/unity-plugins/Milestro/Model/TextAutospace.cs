namespace Milestro.Model
{
    /// <summary>
    /// CSS Text Level 4 <c>text-autospace</c>: extra 1/8 em spacing where ideographs meet Latin letters or digits
    /// without whitespace. The text buffer is never modified, so selection and copy stay pure.
    /// Maps to <c>skia::textlayout::TextAutospace</c>. Horizontal text only.
    /// </summary>
    public enum TextAutospace
    {
        NoAutospace = 0,
        Normal = 1,
        IdeographAlpha = 2,
        IdeographNumeric = 3,
    }
}
