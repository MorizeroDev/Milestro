using System;

namespace Milestro.Model
{
    /// <summary>
    /// CSS <c>hanging-punctuation</c> flags.
    /// </summary>
    [Flags]
    public enum HangingPunctuation
    {
        None = 0,
        First = 1,
        Last = 2,
        AllowEnd = 4,
    }
}
