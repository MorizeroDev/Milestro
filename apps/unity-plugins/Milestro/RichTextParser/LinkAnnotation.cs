#nullable enable

namespace Milestro.RichTextParser
{
    public readonly struct LinkAnnotation
    {
        public LinkAnnotation(string href,
            string id,
            int startUtf16,
            int endUtf16,
            int occurrence)
        {
            Href = href ?? string.Empty;
            Id = id ?? string.Empty;
            StartUtf16 = startUtf16;
            EndUtf16 = endUtf16;
            Occurrence = occurrence;
        }

        public string Href { get; }
        public string Id { get; }
        public int StartUtf16 { get; }
        public int EndUtf16 { get; }
        public int Occurrence { get; }
    }
}
