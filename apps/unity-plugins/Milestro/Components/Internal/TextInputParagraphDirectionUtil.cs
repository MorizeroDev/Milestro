namespace Milestro.Components.Internal
{
    internal static class TextInputParagraphDirectionUtil
    {
        /// <summary>True when the first strong directional character of the text is right-to-left.</summary>
        internal static bool IsFirstStrongRtl(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            for (var i = 0; i < text.Length; ++i)
            {
                var codePoint = char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])
                    ? char.ConvertToUtf32(text[i], text[i + 1])
                    : text[i];
                if (IsStrongRtl(codePoint))
                {
                    return true;
                }

                if (IsStrongLtr(codePoint))
                {
                    return false;
                }

                if (codePoint > 0xffff)
                {
                    ++i;
                }
            }

            return false;
        }

        private static bool IsStrongRtl(int cp)
        {
            return cp >= 0x0590 && cp <= 0x08ff ||
                   cp >= 0xfb1d && cp <= 0xfdff ||
                   cp >= 0xfe70 && cp <= 0xfeff ||
                   cp >= 0x10800 && cp <= 0x10fff ||
                   cp >= 0x1e800 && cp <= 0x1efff;
        }

        private static bool IsStrongLtr(int cp)
        {
            if (cp < 0x80)
            {
                return cp >= 'A' && cp <= 'Z' || cp >= 'a' && cp <= 'z';
            }

            return cp >= 0xc0 && !IsStrongRtl(cp) &&
                   !(cp >= 0x2000 && cp <= 0x2bff) &&
                   !(cp >= 0x3000 && cp <= 0x303f) &&
                   !(cp >= 0xff00 && cp <= 0xff0f);
        }
    }
}
