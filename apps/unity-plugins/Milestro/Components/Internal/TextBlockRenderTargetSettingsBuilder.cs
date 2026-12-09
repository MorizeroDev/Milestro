using Milestro.Model;

namespace Milestro.Components.Internal
{
    internal static class TextBlockRenderTargetSettingsBuilder
    {
        public static TextBlockRenderTargetSettings BuildFrom(TextBlockRenderTextureProducer producer)
        {
            return new TextBlockRenderTargetSettings(producer.content,
                producer.margin,
                producer.paragraphStyle,
                producer.textStyle,
                producer.richTextParserId,
                producer.wrapMode,
                producer.textOverflow,
                producer.enableAutoFontSize,
                producer.fontSizeMin,
                producer.fontSizeMax,
                images: producer.InlineImages,
                styleSheet: producer.styleSheet,
                overridePayload: producer.linkedInputPayload,
                overridePayloadVersion: producer.linkedInputVersion);
        }
    }
}
