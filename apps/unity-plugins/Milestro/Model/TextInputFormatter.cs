using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Milestro.Model
{
    /// <summary>
    /// Reformats the whole text of a <c>TextInput</c> after every edit (typing, paste, delete, undo) and
    /// maps the caret to the reformatted text. Typical uses are input masks (<c>XXXX-XXXX-XXXX</c>) and
    /// thousands separators.
    /// </summary>
    public abstract class TextInputFormatter
    {
        /// <param name="text">Text after the edit.</param>
        /// <param name="caret">Caret position (UTF-16 index) in <paramref name="text"/>.</param>
        /// <param name="newCaret">Caret position (UTF-16 index) in the returned text.</param>
        public abstract string Format(string text, int caret, out int newCaret);
    }

    /// <summary>
    /// Pattern based input mask. Pattern characters: <c>9</c> digit, <c>A</c> letter, <c>X</c> letter or digit,
    /// <c>*</c> any character, <c>\</c> escapes the next pattern character into a literal, anything else is a
    /// literal that is inserted automatically before the next slot character.
    /// </summary>
    public sealed class TextInputMask : TextInputFormatter
    {
        private readonly List<(char Symbol, bool IsSlot)> m_pattern = new List<(char, bool)>();

        public TextInputMask(string pattern, bool upperCase = false)
        {
            if (string.IsNullOrEmpty(pattern))
            {
                throw new ArgumentException("The mask pattern cannot be empty.", nameof(pattern));
            }

            UpperCase = upperCase;
            for (var i = 0; i < pattern.Length; ++i)
            {
                var c = pattern[i];
                if (c == '\\' && i + 1 < pattern.Length)
                {
                    m_pattern.Add((pattern[++i], false));
                }
                else if (c == '9' || c == 'A' || c == 'X' || c == '*')
                {
                    m_pattern.Add((c, true));
                }
                else
                {
                    m_pattern.Add((c, false));
                }
            }
        }

        public bool UpperCase { get; }

        public int SlotCount
        {
            get
            {
                var count = 0;
                foreach (var entry in m_pattern)
                {
                    if (entry.IsSlot) ++count;
                }

                return count;
            }
        }

        public override string Format(string text, int caret, out int newCaret)
        {
            text ??= string.Empty;
            caret = Math.Max(0, Math.Min(caret, text.Length));
            var output = new StringBuilder(m_pattern.Count);
            var pending = new StringBuilder();
            var patternIndex = 0;
            var consumedBeforeCaret = 0;
            var slotsBeforeCaret = 0;
            for (var i = 0; i < text.Length; ++i)
            {
                var c = text[i];
                var literalConsumed = false;
                // Literals are only emitted once a slot character follows them, so a trailing literal is
                // dropped (backspace over "ABCD-E" leaves "ABCD") and invalid input never leaves literals.
                while (patternIndex < m_pattern.Count && !m_pattern[patternIndex].IsSlot)
                {
                    pending.Append(m_pattern[patternIndex].Symbol);
                    if (m_pattern[patternIndex++].Symbol == c)
                    {
                        literalConsumed = true;
                        break;
                    }
                }

                if (literalConsumed)
                {
                    continue;
                }

                if (patternIndex >= m_pattern.Count)
                {
                    break;
                }

                if (!Accepts(m_pattern[patternIndex].Symbol, c))
                {
                    continue;
                }

                output.Append(pending);
                pending.Clear();
                output.Append(UpperCase ? char.ToUpperInvariant(c) : c);
                ++patternIndex;
                if (i < caret)
                {
                    ++slotsBeforeCaret;
                    consumedBeforeCaret = output.Length;
                }
            }

            // Place the caret right after the last slot character that was before the caret.
            newCaret = slotsBeforeCaret == 0 ? 0 : consumedBeforeCaret;
            if (caret >= text.Length)
            {
                newCaret = output.Length;
            }

            return output.ToString();
        }

        private static bool Accepts(char symbol, char c)
        {
            switch (symbol)
            {
                case '9':
                    return c >= '0' && c <= '9';
                case 'A':
                    return char.IsLetter(c);
                case 'X':
                    return char.IsLetterOrDigit(c);
                default:
                    return !char.IsControl(c);
            }
        }
    }

    /// <summary>
    /// Inserts thousands separators into a (signed, optionally fractional) number while typing and keeps the
    /// caret next to the same digit.
    /// </summary>
    public sealed class TextInputThousandsFormatter : TextInputFormatter
    {
        public TextInputThousandsFormatter(char groupSeparator = ',', char decimalSeparator = '.',
            int maxFractionDigits = 2, bool allowNegative = false)
        {
            GroupSeparator = groupSeparator;
            DecimalSeparator = decimalSeparator;
            MaxFractionDigits = Math.Max(0, maxFractionDigits);
            AllowNegative = allowNegative;
        }

        public char GroupSeparator { get; }
        public char DecimalSeparator { get; }
        public int MaxFractionDigits { get; }
        public bool AllowNegative { get; }

        public override string Format(string text, int caret, out int newCaret)
        {
            text ??= string.Empty;
            caret = Math.Max(0, Math.Min(caret, text.Length));
            var negative = false;
            var integer = new StringBuilder();
            var fraction = new StringBuilder();
            var hasDecimal = false;
            // Number of "significant" characters (digits, decimal point) before the caret.
            var significantBeforeCaret = 0;
            for (var i = 0; i < text.Length; ++i)
            {
                var c = text[i];
                var counted = false;
                if (c == '-' && AllowNegative && !negative && integer.Length == 0 && !hasDecimal)
                {
                    negative = true;
                }
                else if (c >= '0' && c <= '9')
                {
                    if (hasDecimal)
                    {
                        if (fraction.Length < MaxFractionDigits)
                        {
                            fraction.Append(c);
                            counted = true;
                        }
                    }
                    else
                    {
                        integer.Append(c);
                        counted = true;
                    }
                }
                else if (c == DecimalSeparator && MaxFractionDigits > 0 && !hasDecimal)
                {
                    hasDecimal = true;
                    counted = true;
                }

                if (counted && i < caret)
                {
                    ++significantBeforeCaret;
                }
            }

            var result = new StringBuilder();
            if (negative)
            {
                result.Append('-');
            }

            var caretAfterSignificant = new int[integer.Length + (hasDecimal ? 1 + fraction.Length : 0) + 1];
            caretAfterSignificant[0] = result.Length;
            var significant = 0;
            for (var i = 0; i < integer.Length; ++i)
            {
                if (i > 0 && (integer.Length - i) % 3 == 0)
                {
                    result.Append(GroupSeparator);
                }

                result.Append(integer[i]);
                caretAfterSignificant[++significant] = result.Length;
            }

            if (hasDecimal)
            {
                result.Append(DecimalSeparator);
                caretAfterSignificant[++significant] = result.Length;
                for (var i = 0; i < fraction.Length; ++i)
                {
                    result.Append(fraction[i]);
                    caretAfterSignificant[++significant] = result.Length;
                }
            }

            newCaret = caretAfterSignificant[Math.Min(significantBeforeCaret, significant)];
            if (caret >= text.Length)
            {
                newCaret = result.Length;
            }

            return result.ToString();
        }

        /// <summary>Parses text produced by this formatter.</summary>
        public bool TryParse(string text, out decimal value)
        {
            var normalized = (text ?? string.Empty).Replace(GroupSeparator.ToString(), string.Empty)
                .Replace(DecimalSeparator, '.');
            return decimal.TryParse(normalized, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out value);
        }
    }
}
