using UnityEngine;

namespace Milestro.Model
{
    internal readonly struct TextLabelRenderTargetSettings
    {
        public TextLabelRenderTargetSettings(string text,
            string fontFamily,
            int fontWeight,
            float fontSize,
            Color textColor,
            RectOffset rectOffset,
            TextLabelHorizontalAlign horizontalAlign,
            TextLabelVerticalAlign verticalAlign,
            bool fallbackToSystemFont,
            bool autoFontSize = false,
            float minSize = 0f,
            float maxSize = 0f,
            TextSizingResult? sizing = null)
        {
            Text = text ?? "";
            FontFamily = fontFamily ?? "";
            FontWeight = fontWeight;
            FontSize = fontSize;
            TextColor = textColor;
            RectOffsetLeft = rectOffset != null ? Mathf.Max(0, rectOffset.left) : 0;
            RectOffsetRight = rectOffset != null ? Mathf.Max(0, rectOffset.right) : 0;
            RectOffsetTop = rectOffset != null ? Mathf.Max(0, rectOffset.top) : 0;
            RectOffsetBottom = rectOffset != null ? Mathf.Max(0, rectOffset.bottom) : 0;
            HorizontalAlign = horizontalAlign;
            VerticalAlign = verticalAlign;
            FallbackToSystemFont = fallbackToSystemFont;
            AutoFontSize = autoFontSize;
            MinSize = minSize;
            MaxSize = maxSize;
            Sizing = sizing;
        }

        public TextLabelRenderTargetSettings WithFontSize(float newFontSize)
        {
            return new TextLabelRenderTargetSettings(Text,
                FontFamily,
                FontWeight,
                newFontSize,
                TextColor,
                new RectOffset(RectOffsetLeft, RectOffsetRight, RectOffsetTop, RectOffsetBottom),
                HorizontalAlign,
                VerticalAlign,
                FallbackToSystemFont,
                AutoFontSize,
                MinSize,
                MaxSize,
                Sizing);
        }

        public TextLabelRenderTargetSettings WithSizing(TextSizingResult sizing)
        {
            return new TextLabelRenderTargetSettings(Text,
                FontFamily,
                FontWeight,
                FontSize,
                TextColor,
                new RectOffset(RectOffsetLeft, RectOffsetRight, RectOffsetTop, RectOffsetBottom),
                HorizontalAlign,
                VerticalAlign,
                FallbackToSystemFont,
                AutoFontSize,
                MinSize,
                MaxSize,
                sizing);
        }

        public string Text { get; }
        public string FontFamily { get; }
        public int FontWeight { get; }
        public float FontSize { get; }
        public Color TextColor { get; }
        public int RectOffsetLeft { get; }
        public int RectOffsetRight { get; }
        public int RectOffsetTop { get; }
        public int RectOffsetBottom { get; }
        public TextLabelHorizontalAlign HorizontalAlign { get; }
        public TextLabelVerticalAlign VerticalAlign { get; }
        public bool FallbackToSystemFont { get; }
        public bool AutoFontSize { get; }
        public float MinSize { get; }
        public float MaxSize { get; }
        public TextSizingResult? Sizing { get; }
    }
}
