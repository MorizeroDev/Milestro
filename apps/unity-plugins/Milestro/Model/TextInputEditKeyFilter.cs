using Milestro.Components;

namespace Milestro.Model
{
    /// <summary>
    /// Decides whether <see cref="TextInput"/> handles an editing key.
    /// Return <c>false</c> to leave the key untouched so the caller can use it for something else.
    /// </summary>
    public delegate bool TextInputEditKeyFilter(TextInputEditKey key);
}
