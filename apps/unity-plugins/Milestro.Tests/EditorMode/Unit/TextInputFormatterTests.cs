using Milestro.Components.Internal;
using Milestro.Model;
using NUnit.Framework;

namespace Milestro.Tests
{
    public class TextInputFormatterTests
    {
        [Test]
        public void Mask_InsertsLiteralsBeforeNextSlotAndKeepsCaretAfterTypedCharacter()
        {
            var mask = new TextInputMask("XXXX-XXXX-XXXX", upperCase: true);

            Assert.AreEqual("ABCD", mask.Format("abcd", 4, out var caret));
            Assert.AreEqual(4, caret);

            Assert.AreEqual("ABCD-E", mask.Format("ABCDe", 5, out caret));
            Assert.AreEqual(6, caret);

            Assert.AreEqual("ABCD-EFGH-IJKL", mask.Format("abcdefghijklmnop", 16, out caret));
            Assert.AreEqual(14, caret);
        }

        [Test]
        public void Mask_RejectsInvalidCharactersAndHandlesPaste()
        {
            var mask = new TextInputMask("(999) 999-9999");

            Assert.AreEqual("(123) 456-7890", mask.Format("1-2-3 4a5b6 7890 99", 19, out _));
            Assert.AreEqual("(12", mask.Format("1x2", 3, out _));
            Assert.AreEqual(string.Empty, mask.Format("abc", 3, out var caret));
            Assert.AreEqual(0, caret);
        }

        [Test]
        public void Mask_CaretInMiddleStaysNextToSameCharacter()
        {
            var mask = new TextInputMask("XXXX-XXXX");

            // Insert "Z" after the second character of "ABCD-EFGH".
            Assert.AreEqual("ABZC-DEFG", mask.Format("ABZCD-EFGH", 3, out var caret));
            Assert.AreEqual(3, caret);

            // Delete the dash with backspace: caret ends after "D".
            Assert.AreEqual("ABCD-EFGH", mask.Format("ABCDEFGH", 4, out caret));
            Assert.AreEqual(4, caret);
        }

        [Test]
        public void Mask_EscapedPatternCharactersAreLiterals()
        {
            var mask = new TextInputMask("\\999-99");
            Assert.AreEqual(4, mask.SlotCount);
            Assert.AreEqual("912-34", mask.Format("1234", 4, out _));
        }

        [Test]
        public void Thousands_GroupsDigitsAndMapsCaret()
        {
            var formatter = new TextInputThousandsFormatter(allowNegative: true);

            Assert.AreEqual("1,234", formatter.Format("1234", 4, out var caret));
            Assert.AreEqual(5, caret);

            Assert.AreEqual("12,345", formatter.Format("1,2345", 3, out caret));
            Assert.AreEqual(2, caret);

            Assert.AreEqual("-1,234,567.89", formatter.Format("-1234567.899", 12, out caret));
            Assert.AreEqual(13, caret);

            Assert.AreEqual("1,000", formatter.Format("1,000abc", 8, out _));
            Assert.AreEqual("0.5", formatter.Format("0.5", 3, out _));
            Assert.AreEqual(string.Empty, formatter.Format("abc", 3, out _));
        }

        [Test]
        public void Thousands_TryParseRoundTrips()
        {
            var formatter = new TextInputThousandsFormatter();
            Assert.IsTrue(formatter.TryParse("1,234,567.50", out var value));
            Assert.AreEqual(1234567.50m, value);
        }

        [Test]
        public void FirstStrongDirection_DetectsRtlAndLtr()
        {
            Assert.IsTrue(TextInputParagraphDirectionUtil.IsFirstStrongRtl("\u0645\u0631\u062d\u0628\u0627 abc"));
            Assert.IsTrue(TextInputParagraphDirectionUtil.IsFirstStrongRtl("  123 \u05e9\u05dc\u05d5\u05dd"));
            Assert.IsFalse(TextInputParagraphDirectionUtil.IsFirstStrongRtl("abc \u0645\u0631\u062d\u0628\u0627"));
            Assert.IsFalse(TextInputParagraphDirectionUtil.IsFirstStrongRtl("123 456"));
            Assert.IsFalse(TextInputParagraphDirectionUtil.IsFirstStrongRtl(string.Empty));
        }
    }
}
