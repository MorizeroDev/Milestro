#nullable enable
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Milestro.RichTextParser
{
    /// <summary>
    /// Built-in zero-regex <see cref="ITextRangeRule"/> that scans plain text for
    /// <c>http://...</c>, <c>https://...</c>, and <c>user@domain.tld</c> ranges,
    /// skipping any ranges already covered by <see cref="ParagraphPayload.Links"/>.
    /// </summary>
    public sealed class AutoUrlEmailRangeRule : ITextRangeRule
    {
        public AutoUrlEmailRangeRule(bool underline = true, Color? textColor = null)
        {
            Underline = underline;
            TextColor = textColor;
        }

        public bool Underline { get; set; }

        public Color? TextColor { get; set; }

        public void Apply(ParagraphPayload payload, RichTextParseContext context)
        {
            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }

            var detected = new List<(int StartUtf16, int EndUtf16, string Href)>();
            var blocks = payload.Blocks;
            for (var blockIndex = 0; blockIndex < blocks.Count; ++blockIndex)
            {
                var block = blocks[blockIndex];
                if (block.LengthUtf16 <= 0)
                {
                    continue;
                }

                var plain = payload.GetPlainText(block);
                if (plain.Length == 0)
                {
                    continue;
                }

                ScanBlock(plain, block.StartUtf16, payload.Links, detected);
            }

            for (var index = 0; index < detected.Count; ++index)
            {
                var match = detected[index];
                var length = match.EndUtf16 - match.StartUtf16;
                payload.AddLinkRange(match.StartUtf16, length, match.Href);
                if (Underline || TextColor.HasValue)
                {
                    var applyUnderline = Underline;
                    var applyColor = TextColor;
                    payload.ApplyStyleRange(match.StartUtf16, length, style =>
                    {
                        if (applyUnderline)
                        {
                            style.Underline = true;
                        }

                        if (applyColor.HasValue)
                        {
                            style.Color = applyColor.Value;
                        }
                    });
                }
            }
        }

        private static void ScanBlock(
            string text,
            int blockStartUtf16,
            IReadOnlyList<LinkAnnotation> existingLinks,
            List<(int StartUtf16, int EndUtf16, string Href)> output)
        {
            var index = 0;
            while (index < text.Length)
            {
                if (TryMatchUrlAt(text, index, out var urlEnd))
                {
                    var globalStart = blockStartUtf16 + index;
                    var globalEnd = blockStartUtf16 + urlEnd;
                    if (!OverlapsAnyLink(globalStart, globalEnd, existingLinks, output))
                    {
                        output.Add((globalStart, globalEnd, text.Substring(index, urlEnd - index)));
                    }

                    index = urlEnd;
                    continue;
                }

                if (text[index] == '@' && TryMatchEmailAroundAt(text, index, out var emailStart, out var emailEnd))
                {
                    var globalStart = blockStartUtf16 + emailStart;
                    var globalEnd = blockStartUtf16 + emailEnd;
                    if (!OverlapsAnyLink(globalStart, globalEnd, existingLinks, output))
                    {
                        var address = text.Substring(emailStart, emailEnd - emailStart);
                        output.Add((globalStart, globalEnd, "mailto:" + address));
                    }

                    index = emailEnd;
                    continue;
                }

                index++;
            }
        }

        private static bool TryMatchUrlAt(string text, int start, out int end)
        {
            end = start;
            int schemeLength;
            if (StartsWithAsciiIgnoreCase(text, start, "https://"))
            {
                schemeLength = 8;
            }
            else if (StartsWithAsciiIgnoreCase(text, start, "http://"))
            {
                schemeLength = 7;
            }
            else
            {
                return false;
            }

            if (start > 0)
            {
                var prev = text[start - 1];
                if (IsAsciiLetterOrDigit(prev) || prev == '@' || prev == '/' || prev == '.')
                {
                    return false;
                }
            }

            var cursor = start + schemeLength;
            while (cursor < text.Length && IsAllowedUrlChar(text[cursor]))
            {
                cursor++;
            }

            cursor = TrimTrailingUrlPunctuation(text, start + schemeLength, cursor);
            var hostStart = start + schemeLength;
            if (cursor <= hostStart || !IsValidUrlHostStart(text[hostStart]))
            {
                return false;
            }

            end = cursor;
            return true;
        }

        private static int TrimTrailingUrlPunctuation(string text, int contentStart, int end)
        {
            while (end > contentStart)
            {
                var last = text[end - 1];
                if (last == '.' || last == ',' || last == ';' || last == ':' || last == '!' || last == '?')
                {
                    end--;
                    continue;
                }

                if (last == ')' && CountChar(text, contentStart, end - 1, '(') <= CountChar(text, contentStart, end - 1, ')'))
                {
                    end--;
                    continue;
                }

                if (last == ']' && CountChar(text, contentStart, end - 1, '[') <= CountChar(text, contentStart, end - 1, ']'))
                {
                    end--;
                    continue;
                }

                if (last == '}' && CountChar(text, contentStart, end - 1, '{') <= CountChar(text, contentStart, end - 1, '}'))
                {
                    end--;
                    continue;
                }

                break;
            }

            return end;
        }

        private static int CountChar(string text, int start, int end, char target)
        {
            var count = 0;
            for (var index = start; index < end; ++index)
            {
                if (text[index] == target)
                {
                    count++;
                }
            }

            return count;
        }

        private static bool TryMatchEmailAroundAt(string text, int atIndex, out int start, out int end)
        {
            start = atIndex;
            end = atIndex;

            var localStart = atIndex;
            while (localStart > 0 && IsAllowedEmailLocalChar(text[localStart - 1]))
            {
                localStart--;
            }

            while (localStart < atIndex && text[localStart] == '.')
            {
                localStart++;
            }

            if (localStart >= atIndex || text[atIndex - 1] == '.')
            {
                return false;
            }

            if (localStart > 0 && (text[localStart - 1] == '/' || text[localStart - 1] == ':'))
            {
                return false;
            }

            for (var index = localStart; index < atIndex - 1; ++index)
            {
                if (text[index] == '.' && text[index + 1] == '.')
                {
                    return false;
                }
            }

            var domainStart = atIndex + 1;
            var domainEnd = domainStart;
            while (domainEnd < text.Length && IsAllowedEmailDomainChar(text[domainEnd]))
            {
                domainEnd++;
            }

            while (domainEnd > domainStart && (text[domainEnd - 1] == '.' || text[domainEnd - 1] == '-'))
            {
                domainEnd--;
            }

            if (!IsValidEmailDomain(text, domainStart, domainEnd))
            {
                return false;
            }

            start = localStart;
            end = domainEnd;
            return true;
        }

        private static bool IsValidEmailDomain(string text, int start, int end)
        {
            if (end - start < 4)
            {
                return false;
            }

            var lastDot = -1;
            var labelStart = start;
            for (var index = start; index <= end; ++index)
            {
                if (index == end || text[index] == '.')
                {
                    var labelLen = index - labelStart;
                    if (labelLen <= 0 || text[labelStart] == '-' || text[index - 1] == '-')
                    {
                        return false;
                    }

                    if (index < end)
                    {
                        lastDot = index;
                    }

                    labelStart = index + 1;
                }
            }

            if (lastDot < 0)
            {
                return false;
            }

            var tldStart = lastDot + 1;
            var tldLength = end - tldStart;
            if (tldLength < 2)
            {
                return false;
            }

            for (var index = tldStart; index < end; ++index)
            {
                if (!IsAsciiLetter(text[index]))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool OverlapsAnyLink(
            int startUtf16,
            int endUtf16,
            IReadOnlyList<LinkAnnotation> existingLinks,
            List<(int StartUtf16, int EndUtf16, string Href)> pendingLinks)
        {
            for (var index = 0; index < existingLinks.Count; ++index)
            {
                var link = existingLinks[index];
                if (link.StartUtf16 < endUtf16 && link.EndUtf16 > startUtf16)
                {
                    return true;
                }
            }

            for (var index = 0; index < pendingLinks.Count; ++index)
            {
                var pending = pendingLinks[index];
                if (pending.StartUtf16 < endUtf16 && pending.EndUtf16 > startUtf16)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool StartsWithAsciiIgnoreCase(string text, int offset, string prefix)
        {
            if (offset < 0 || offset + prefix.Length > text.Length)
            {
                return false;
            }

            for (var index = 0; index < prefix.Length; ++index)
            {
                var ch = text[offset + index];
                if (ch >= 'A' && ch <= 'Z')
                {
                    ch = (char)(ch + ('a' - 'A'));
                }

                if (ch != prefix[index])
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsAllowedUrlChar(char c)
        {
            if (c <= 0x20 || c >= 0x7F)
            {
                return false;
            }

            return c != '<' && c != '>' && c != '"' && c != '\'' && c != '`';
        }

        private static bool IsValidUrlHostStart(char c)
        {
            return IsAsciiLetterOrDigit(c) || c == '[';
        }

        private static bool IsAllowedEmailLocalChar(char c)
        {
            if (IsAsciiLetterOrDigit(c))
            {
                return true;
            }

            switch (c)
            {
                case '.':
                case '!':
                case '#':
                case '$':
                case '%':
                case '&':
                case '\'':
                case '*':
                case '+':
                case '/':
                case '=':
                case '?':
                case '^':
                case '_':
                case '`':
                case '{':
                case '|':
                case '}':
                case '~':
                case '-':
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsAllowedEmailDomainChar(char c)
        {
            return IsAsciiLetterOrDigit(c) || c == '.' || c == '-';
        }

        private static bool IsAsciiLetter(char c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
        }

        private static bool IsAsciiLetterOrDigit(char c)
        {
            return IsAsciiLetter(c) || (c >= '0' && c <= '9');
        }
    }
}
