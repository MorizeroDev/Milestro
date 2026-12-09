#nullable enable

namespace Milestro.RichTextParser
{
    public interface IXmlTagHandler
    {
        string TagName { get; }

        void Handle(XmlTagContext tagContext);
    }
}
