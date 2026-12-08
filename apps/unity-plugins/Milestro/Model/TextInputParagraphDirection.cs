namespace Milestro.Model
{
    /// <summary>Base paragraph direction used by <c>TextInput</c> for bidirectional text.</summary>
    public enum TextInputParagraphDirection
    {
        /// <summary>Left-to-right.</summary>
        Ltr = 0,

        /// <summary>Right-to-left (Arabic, Hebrew, ...).</summary>
        Rtl = 1,

        /// <summary>Resolved from the first strong directional character of the text.</summary>
        Auto = 2,
    }
}
