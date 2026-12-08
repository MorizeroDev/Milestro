namespace Milestro.Components.Internal
{
    internal readonly struct TextBlockHorizontalScrollRequest
    {
        private TextBlockHorizontalScrollRequest(float value)
        {
            HasValue = true;
            Value = value;
        }

        internal bool HasValue { get; }
        internal float Value { get; }

        internal static TextBlockHorizontalScrollRequest None => default;

        internal static TextBlockHorizontalScrollRequest FromValue(float value)
        {
            return new TextBlockHorizontalScrollRequest(value);
        }
    }
}
