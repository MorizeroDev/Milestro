using System;
using Milestro.Model;
using UnityEngine;

namespace Milestro.Components
{
    public partial class TextBlock
    {
        [Obsolete("Use Text instead.")]
        public string text
        {
            get => Text;
            set => Text = value;
        }

        [Obsolete("Use TextBlockRenderTextureProducer.textStyle.size instead.")]
        public float fontSize
        {
            get => ProducerComponent().textStyle.size;
            set => ProducerComponent().textStyle.size = value;
        }

        [Obsolete("Use TextBlockRenderTextureProducer.textStyle.textColor instead.")]
        public new Color color
        {
            get => ProducerComponent().textStyle.textColor;
            set => ProducerComponent().textStyle.textColor = value;
        }

        [Obsolete("Use TextBlockRenderTextureProducer.paragraphStyle.textAlign instead.")]
        public TextAlign alignment
        {
            get => ProducerComponent().paragraphStyle.textAlign;
            set => ProducerComponent().paragraphStyle.textAlign = value;
        }

        [Obsolete("Use TextBlockRenderTextureProducer.wrapMode instead. paragraphStyle.singleLine overrides wrapping.")]
        public bool enableWordWrapping
        {
            get => ProducerComponent().wrapMode == TextBlockWrapMode.Wrap;
            set => ProducerComponent().wrapMode = value ? TextBlockWrapMode.Wrap : TextBlockWrapMode.NoWrap;
        }

        [Obsolete("Use TextBlockRenderTextureProducer.textOverflow instead.")]
        public TextOverflow overflowMode
        {
            get => ProducerComponent().textOverflow;
            set => ProducerComponent().textOverflow = value;
        }

        [Obsolete("Use TextBlockRenderTextureProducer.margin instead.")]
        public Margin margin
        {
            get => ProducerComponent().margin;
            set => ProducerComponent().margin = value;
        }

        [Obsolete("Use TextBlockRenderTextureProducer.enableAutoFontSize instead.")]
        public bool enableAutoSizing
        {
            get => ProducerComponent().enableAutoFontSize;
            set => ProducerComponent().enableAutoFontSize = value;
        }

        [Obsolete("Use TextBlockRenderTextureProducer.fontSizeMin instead.")]
        public float fontSizeMin
        {
            get => ProducerComponent().fontSizeMin;
            set => ProducerComponent().fontSizeMin = value;
        }

        [Obsolete("Use TextBlockRenderTextureProducer.fontSizeMax instead.")]
        public float fontSizeMax
        {
            get => ProducerComponent().fontSizeMax;
            set => ProducerComponent().fontSizeMax = value;
        }
    }
}
