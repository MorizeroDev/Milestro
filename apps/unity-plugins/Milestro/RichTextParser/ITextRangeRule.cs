#nullable enable

namespace Milestro.RichTextParser
{
    public interface ITextRangeRule
    {
        void Apply(ParagraphPayload payload, RichTextParseContext context);
    }
}
