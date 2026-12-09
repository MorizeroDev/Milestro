using System;
using Milestro.Binding;
using Milestro.Model;
using Paraparty.UnityNative;
using Paraparty.UnityNative.Base;

namespace Milestro.Skia.TextLayout
{
    public readonly struct TextIndent
    {
        public TextIndent(float value, bool isPercentage)
        {
            Value = value;
            IsPercentage = isPercentage;
        }

        public float Value { get; }
        public bool IsPercentage { get; }

        public static TextIndent Pixels(float value)
        {
            return new TextIndent(value, false);
        }

        public static TextIndent Percentage(float value)
        {
            return new TextIndent(value, true);
        }
    }

    /// <summary>
    /// 虽然你看到这里是引用类型，但是实际上用的时候是值类型
    /// </summary>
    public class ParagraphStyle : DisposableNativeObject
    {
        private string _cachedEllipsis = "";

        public ParagraphStyle()
        {
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphStyleCreate(out ptr));
        }

        protected override void DisposeUnmanaged()
        {
            if (ptr != IntPtr.Zero)
            {
                var nativePtr = ptr;
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphStyleDestroy(out nativePtr));
                ptr = nativePtr;
            }

            base.DisposeUnmanaged();
        }


        /// <summary>
        /// 你 Get 了之后记得 Set 回去
        /// </summary>
        /// <returns></returns>
        public StrutStyle GetStrutStyle()
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutParagraphStyleGetStrutStyle(NativePtr, out var ret)
            );
            return new StrutStyle(ret);
        }

        public void SetStrutStyle(StrutStyle strutStyle)
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutParagraphStyleSetStrutStyle(NativePtr, strutStyle.NativePtr)
            );
        }

        /// <summary>
        /// 你 Get 了之后记得 Set 回去
        /// </summary>
        /// <returns></returns>
        public TextStyle GetTextStyle()
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutParagraphStyleGetTextStyle(NativePtr, out var ret)
            );
            return new TextStyle(ret);
        }

        public void SetTextStyle(TextStyle textStyle)
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutParagraphStyleSetTextStyle(NativePtr, textStyle.NativePtr)
            );
        }


        public TextDirection TextDirection
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetTextDirection(NativePtr, out var ret)
                );
                return (TextDirection)ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetTextDirection(NativePtr, (int)value)
                );
        }

        public WritingMode WritingMode
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetWritingMode(NativePtr, out var ret)
                );
                return (WritingMode)ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetWritingMode(NativePtr, (int)value)
                );
        }

        public TextAlign TextAlign
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetTextAlign(NativePtr, out var ret)
                );
                return (TextAlign)ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetTextAlign(NativePtr, (int)value)
                );
        }


        public TextIndent TextIndent
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetTextIndent(NativePtr, out var value, out var isPercentage)
                );
                return new TextIndent(value, isPercentage != 0);
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetTextIndent(NativePtr, value.Value,
                        value.IsPercentage ? 1 : 0)
                );
        }


        public ulong MaxLines
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetMaxLines(NativePtr, out var ret)
                );
                return ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetMaxLines(NativePtr, value)
                );
        }

        public void ClearMaxLines()
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutParagraphStyleClearMaxLines(NativePtr)
            );
        }

        public unsafe void SetEllipsis(string s)
        {
            s = s ?? "";
            var cstr = s.CStr();
            fixed (byte* ellipsisPtr = cstr)
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetEllipsis(NativePtr, ellipsisPtr)
                );
            }
            _cachedEllipsis = s;
        }

        public string Ellipsis => _cachedEllipsis;

        public float Height
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetHeight(NativePtr, out var ret)
                );
                return ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetHeight(NativePtr, value)
                );
        }

        public TextHeightBehavior TextHeightBehavior
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetTextHeightBehavior(NativePtr, out var ret)
                );
                return (TextHeightBehavior)ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetTextHeightBehavior(NativePtr, (int)value)
                );
        }

        public bool IsUnlimitedLines
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleIsUnlimitedLines(NativePtr, out var ret)
                );
                return ret != 0;
            }
        }

        public bool IsEllipsized
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleIsEllipsized(NativePtr, out var ret)
                );
                return ret != 0;
            }
        }

        public bool IsHintingOn
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleIsHintingOn(NativePtr, out var ret)
                );
                return ret != 0;
            }
        }

        public void TurnHintingOff()
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutParagraphStyleTurnHintingOff(NativePtr)
            );
        }

        public bool ReplaceTabCharacters
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetReplaceTabCharacters(NativePtr, out var ret)
                );
                return ret != 0;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetReplaceTabCharacters(NativePtr, value ? 1 : 0)
                );
        }

        public bool ApplyRoundingHack
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetApplyRoundingHack(NativePtr, out var ret)
                );
                return ret != 0;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetApplyRoundingHack(NativePtr, value ? 1 : 0)
                );
        }

        /// <summary>
        /// Draws a hyphen where a line breaks at a U+00AD soft hyphen. The hyphen is only drawn
        /// at an actual break; unbroken soft hyphens stay invisible.
        /// </summary>
        public bool RenderSoftHyphens
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetRenderSoftHyphens(NativePtr, out var ret)
                );
                return ret != 0;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetRenderSoftHyphens(NativePtr, value ? 1 : 0)
                );
        }

        /// <summary>
        /// CSS <c>text-autospace</c>. Applies to horizontal layout only.
        /// </summary>
        public TextAutospace TextAutospace
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetTextAutospace(NativePtr, out var ret)
                );
                return (TextAutospace)ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetTextAutospace(NativePtr, (int)value)
                );
        }

        public EllipsisPosition EllipsisPosition
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetEllipsisPosition(NativePtr, out var ret)
                );
                return (EllipsisPosition)ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetEllipsisPosition(NativePtr, (int)value)
                );
        }

        public float EllipsisMiddleRatio
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetEllipsisMiddleRatio(NativePtr, out var ret)
                );
                return ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetEllipsisMiddleRatio(NativePtr, value)
                );
        }

        public LeadingDistribution LeadingDistribution
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetLeadingDistribution(NativePtr, out var ret)
                );
                return (LeadingDistribution)ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetLeadingDistribution(NativePtr, (int)value)
                );
        }

        public TextBoxTrim TextBoxTrim
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetTextBoxTrim(NativePtr, out var ret)
                );
                return (TextBoxTrim)ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetTextBoxTrim(NativePtr, (int)value)
                );
        }

        public TextOverEdge TextOverEdge
        {
            get
            {
                GetTextBoxEdge(out var overEdge, out _);
                return overEdge;
            }
            set
            {
                GetTextBoxEdge(out _, out var underEdge);
                SetTextBoxEdge(value, underEdge);
            }
        }

        public TextUnderEdge TextUnderEdge
        {
            get
            {
                GetTextBoxEdge(out _, out var underEdge);
                return underEdge;
            }
            set
            {
                GetTextBoxEdge(out var overEdge, out _);
                SetTextBoxEdge(overEdge, value);
            }
        }

        public void GetTextBoxEdge(out TextOverEdge overEdge, out TextUnderEdge underEdge)
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutParagraphStyleGetTextBoxEdge(NativePtr, out var rawOverEdge, out var rawUnderEdge)
            );
            overEdge = (TextOverEdge)rawOverEdge;
            underEdge = (TextUnderEdge)rawUnderEdge;
        }

        public void SetTextBoxEdge(TextOverEdge overEdge, TextUnderEdge underEdge)
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutParagraphStyleSetTextBoxEdge(NativePtr, (int)overEdge, (int)underEdge)
            );
        }

        public WordBreak WordBreak
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetWordBreak(NativePtr, out var ret)
                );
                return (WordBreak)ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetWordBreak(NativePtr, (int)value)
                );
        }

        public LineBreakStrictness LineBreakStrictness
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetLineBreakStrictness(NativePtr, out var ret)
                );
                return (LineBreakStrictness)ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetLineBreakStrictness(NativePtr, (int)value)
                );
        }

        public TextWrapMode TextWrapMode
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetTextWrapMode(NativePtr, out var ret)
                );
                return (TextWrapMode)ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetTextWrapMode(NativePtr, (int)value)
                );
        }

        public HangingPunctuation HangingPunctuation
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleGetHangingPunctuation(NativePtr, out var ret)
                );
                return (HangingPunctuation)ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutParagraphStyleSetHangingPunctuation(NativePtr, (int)value)
                );
        }
    }
}
