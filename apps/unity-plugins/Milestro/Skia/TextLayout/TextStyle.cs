using System;
using System.Collections.Generic;
using Milestro.Binding;
using Milestro.Model;
using Milestro.Skia;
using Paraparty.UnityNative;
using Paraparty.UnityNative.Base;
using UnityEngine;

namespace Milestro.Skia.TextLayout
{
    /// <summary>
    /// 虽然你看到这里是引用类型，但是实际上用的时候是值类型。也就是说你可以 PushStyle 之后改一下这个对象，然后再 Push 一次
    /// </summary>
    public class TextStyle : DisposableNativeObject
    {
        private readonly bool importedNativeStyle;

        internal TextStyle(IntPtr ptr)
            : base(ptr)
        {
            importedNativeStyle = true;
        }

        private TextStyle(IntPtr ptr, TextStyle source) : base(ptr)
        {
            _cachedFontFamilyTokens = source._cachedFontFamilyTokens;
            _cachedFontFamily = FontFamilyParser.ToSourceFamilyList(source._cachedFontFamilyTokens);
            _cachedLocale = source._cachedLocale;
            if (source._cachedTextShadow.Count != 0)
            {
                _cachedTextShadow.AddRange(source._cachedTextShadow);
            }
        }

        public TextStyle()
        {
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleCreate(out ptr));
        }

        internal TextStyle CreateRichTextBase()
        {
            ThrowIfDisposed();
            FontRegistry.SyncFontFamilyConfiguration();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleCreateRichTextBase(NativePtr,
                out var nativePtr));
            var result = new TextStyle(nativePtr, this);
            if (importedNativeStyle)
            {
                result.SetFontFamilyTokens(_cachedFontFamilyTokens);
                result.Locale = _cachedLocale;
                result.ResetShadow();
                result.AddShadows(_cachedTextShadow);
            }
            return result;
        }

        protected override void DisposeUnmanaged()
        {
            if (ptr != IntPtr.Zero)
            {
                var nativePtr = ptr;
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleDestroy(out nativePtr));
                ptr = nativePtr;
            }

            base.DisposeUnmanaged();
        }

        public Color32 Color
        {
            get
            {
                int r = 0;
                int g = 0;
                int b = 0;
                int a = 0;
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleGetColor(NativePtr, out r, out g, out b, out a));
                return new Color32((byte)r, (byte)g, (byte)b, (byte)a);
            }
            set
            {
                int r = value.r;
                int g = value.g;
                int b = value.b;
                int a = value.a;
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleSetColor(NativePtr, r, g, b, a));
            }
        }

        public bool HasBackground
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleHasBackground(NativePtr, out var ret));
                return ret != 0;
            }
        }

        public Color32 BackgroundColor
        {
            get
            {
                int r = 0;
                int g = 0;
                int b = 0;
                int a = 0;
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleGetBackgroundColor(NativePtr, out r, out g, out b, out a));
                return new Color32((byte)r, (byte)g, (byte)b, (byte)a);
            }
            set
            {
                int r = value.r;
                int g = value.g;
                int b = value.b;
                int a = value.a;
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleSetBackgroundColor(NativePtr, r, g, b, a));
            }
        }

        public void ClearBackgroundColor()
        {
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleClearBackgroundColor(NativePtr));
        }

        public TextDecoration Decoration
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleGetDecoration(NativePtr, out var ret));
                return (TextDecoration)ret;
            }
            set => ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleSetDecoration(NativePtr, (int)value));
        }

        public TextDecorationMode DecorationMode
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleGetDecorationMode(NativePtr, out var ret));
                return (TextDecorationMode)ret;
            }
            set => ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleSetDecorationMode(NativePtr, (int)value));
        }

        public Color32 DecorationColor
        {
            get
            {
                int r = 0;
                int g = 0;
                int b = 0;
                int a = 0;
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleGetDecorationColor(NativePtr, out r, out g, out b, out a));
                return new Color32((byte)r, (byte)g, (byte)b, (byte)a);
            }
            set
            {
                int r = value.r;
                int g = value.g;
                int b = value.b;
                int a = value.a;
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleSetDecorationColor(NativePtr, r, g, b, a));
            }
        }

        public TextDecorationStyle DecorationStyle
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleGetDecorationStyle(NativePtr, out var ret));
                return (TextDecorationStyle)ret;
            }
            set => ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleSetDecorationStyle(NativePtr, (int)value));
        }

        public float DecorationThicknessMultiplier
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleGetDecorationThicknessMultiplier(NativePtr, out var ret));
                return ret;
            }
            set => ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutTextStyleSetDecorationThicknessMultiplier(NativePtr, value)
            );
        }

        public void GetFontStyle(out int weight, out FontWidth width, out FontSlant slant)
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutTextStyleGetFontStyle(NativePtr, out weight, out var widthValue, out var slantValue)
            );
            width = (FontWidth)widthValue;
            slant = (FontSlant)slantValue;
        }

        public void SetFontStyle(int weight, FontWidth width, FontSlant slant)
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutTextStyleSetFontStyle(NativePtr, weight, (int)width, (int)slant)
            );
        }


        private List<TextShadowDescription> _cachedTextShadow = new List<TextShadowDescription>();

        public void AddShadows(List<TextShadowDescription> shadowList)
        {
            foreach (var item in shadowList)
            {
                AddShadow(item.Color, item.Offset, item.BlurSigma);
            }
        }

        public void AddShadow(Color32 color, Vector2 offset, double blurSigma = 0)
        {
            int colorR = color.r;
            int colorG = color.g;
            int colorB = color.b;
            int colorA = color.a;

            float offsetX = offset.x;
            float offsetY = offset.y;

            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutTextStyleAddShadow(NativePtr,
                    colorR, colorG, colorB, colorA,
                    offsetX, offsetY,
                    blurSigma
                )
            );
            _cachedTextShadow.Add(new TextShadowDescription(color, offset, blurSigma));
        }

        public void ResetShadow()
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutTextStyleResetShadow(NativePtr)
            );
            _cachedTextShadow.Clear();
        }

        public List<TextShadowDescription> GetShadows()
        {
            var ret = new List<TextShadowDescription>();
            ret.AddRange(_cachedTextShadow);
            return ret;
        }

        public ulong GetFontFeatureNumber()
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutTextStyleGetFontFeatureNumber(NativePtr, out var ret)
            );
            return ret;
        }

        public unsafe void AddFontFeature(string feature, int value)
        {
            var featureCStr = feature.CStr();
            fixed (byte* featurePtr = featureCStr)
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleAddFontFeature(NativePtr, featurePtr, value)
                );
            }
        }

        public unsafe void SetFontFeature(string feature, int value)
        {
            var featureCStr = feature.CStr();
            fixed (byte* featurePtr = featureCStr)
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleSetFontFeature(NativePtr, featurePtr, value)
                );
            }
        }

        public unsafe void RemoveFontFeature(string feature)
        {
            var featureCStr = feature.CStr();
            fixed (byte* featurePtr = featureCStr)
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleRemoveFontFeature(NativePtr, featurePtr)
                );
            }
        }

        public void CopyFontFeaturesFrom(TextStyle other)
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutTextStyleCopyFontFeaturesFrom(NativePtr, other.NativePtr)
            );
        }

        public void ResetFontFeature()
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutTextStyleResetFontFeatures(NativePtr)
            );
        }

        /// <summary>
        /// Visible outward width of the text outline in paragraph units. 0 disables the outline.
        /// The outline is a round-joined stroke drawn behind the glyph fill.
        /// </summary>
        public float OutlineWidth
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleGetOutline(NativePtr, out _, out _, out _, out _, out var width)
                );
                return width;
            }
            set => SetOutline(OutlineColor, value);
        }

        public Color32 OutlineColor
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleGetOutline(NativePtr, out var r, out var g, out var b, out var a,
                        out _)
                );
                return new Color32((byte)r, (byte)g, (byte)b, (byte)a);
            }
            set => SetOutline(value, OutlineWidth);
        }

        public void SetOutline(Color32 color, float width)
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutTextStyleSetOutline(NativePtr, color.r, color.g, color.b, color.a,
                    float.IsFinite(width) && width > 0f ? width : 0f)
            );
        }

        public void ClearOutline()
        {
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleClearOutline(NativePtr));
        }

        /// <summary>
        /// Convenience for a soft outer glow: a zero-offset blurred shadow.
        /// </summary>
        public void AddGlow(Color32 color, double blurSigma)
        {
            AddShadow(color, Vector2.zero, blurSigma);
        }

        public int FontVariationCount
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleGetFontVariationNumber(NativePtr, out var count)
                );
                return (int)count;
            }
        }

        public List<FontVariationSetting> GetFontVariations()
        {
            var count = FontVariationCount;
            var ret = new List<FontVariationSetting>(count);
            for (var index = 0; index < count; ++index)
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleGetFontVariationAt(NativePtr, (ulong)index, out var tag,
                        out var value)
                );
                ret.Add(new FontVariationSetting(TagToString(tag), value));
            }

            return ret;
        }

        /// <summary>
        /// Sets one variable-font axis (any four-character OpenType tag). Axes the font lacks are ignored.
        /// </summary>
        public void SetFontVariation(string tag, float value)
        {
            if (!FontVariationSetting.IsValidTag(tag))
            {
                throw new ArgumentException("A font variation tag must be four printable ASCII characters.",
                    nameof(tag));
            }

            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutTextStyleSetFontVariation(NativePtr, TagToUInt(tag), value)
            );
        }

        public void RemoveFontVariation(string tag)
        {
            if (!FontVariationSetting.IsValidTag(tag))
            {
                return;
            }

            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutTextStyleRemoveFontVariation(NativePtr, TagToUInt(tag))
            );
        }

        public void ResetFontVariations()
        {
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleResetFontVariations(NativePtr));
        }

        private static uint TagToUInt(string tag)
        {
            return ((uint)(byte)tag[0] << 24) | ((uint)(byte)tag[1] << 16) | ((uint)(byte)tag[2] << 8) |
                   (byte)tag[3];
        }

        private static string TagToString(uint tag)
        {
            return new string(new[]
            {
                (char)((tag >> 24) & 0xFF), (char)((tag >> 16) & 0xFF), (char)((tag >> 8) & 0xFF),
                (char)(tag & 0xFF),
            });
        }

        public float FontSize
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleGetFontSize(NativePtr, out var ret)
                );
                return ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleSetFontSize(NativePtr, value)
                );
        }


        private List<string> _cachedFontFamily = new List<string>() { "sans-serif" };
        private List<FontFamilyToken> _cachedFontFamilyTokens = new List<FontFamilyToken>()
        {
            FontFamilyToken.Bare("sans-serif")
        };

        public void SetFontFamilies(List<string> fontFamily)
        {
            var sourceTokens = FontFamilyDeclaration.ToBareTokens(fontFamily);
            SetFontFamilyTokens(sourceTokens);
        }

        public void SetFontFamilyTokens(List<FontFamilyToken> fontFamilies)
        {
            var sourceTokens = fontFamilies ?? new List<FontFamilyToken>();
            FontRegistry.ApplyTextStyleFontFamilyTokens(NativePtr, sourceTokens);
            _cachedFontFamilyTokens = new List<FontFamilyToken>(sourceTokens);
            _cachedFontFamily = FontFamilyParser.ToSourceFamilyList(sourceTokens);
        }

        public List<FontFamilyToken> GetFontFamilyTokens()
        {
            return new List<FontFamilyToken>(_cachedFontFamilyTokens);
        }

        public List<string> GetFontFamilies()
        {
            return _cachedFontFamily;
        }

        /// <summary>
        /// Skia baseline shift in pixels. Positive values move glyphs DOWN along the
        /// canvas Y axis (which grows downward). Rich text markup applies the TMPro
        /// convention (positive raises) and negates before assigning this property.
        /// </summary>
        public float BaselineShift
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleGetBaselineShift(NativePtr, out var ret)
                );
                return ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleSetBaselineShift(NativePtr, value)
                );
        }

        public float Height
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleGetHeight(NativePtr, out var ret)
                );
                return ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleSetHeight(NativePtr, value)
                );
        }


        public bool HeightOverride
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleGetHeightOverride(NativePtr, out var ret)
                );
                return ret != 0;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleSetHeightOverride(NativePtr, value ? 1 : 0)
                );
        }

        public bool HalfLeading
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleGetHalfLeading(NativePtr, out var ret)
                );
                return ret != 0;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleSetHalfLeading(NativePtr, value ? 1 : 0)
                );
        }

        public float LetterSpacing
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleGetLetterSpacing(NativePtr, out var ret)
                );
                return ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleSetLetterSpacing(NativePtr, value)
                );
        }

        public float WordSpacing
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleGetWordSpacing(NativePtr, out var ret)
                );
                return ret;
            }
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleSetWordSpacing(NativePtr, value)
                );
        }

        public TypeFace Typeface
        {
            set =>
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleSetTypeface(NativePtr, value.NativePtr)
                );
        }

        private string _cachedLocale = "";

        public unsafe string Locale
        {
            set
            {
                var s = value.CStr();
                fixed (byte* localePtr = s)
                {
                    ExitCodeUtil.ThrowIfFailed(
                        BindingC.SkiaTextlayoutTextStyleSetLocale(NativePtr, localePtr)
                    );
                }
                _cachedLocale = value;
            }
            get => _cachedLocale;
        }

        public TextBaseline TextBaseline
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleGetTextBaseline(NativePtr, out var ret));
                return (TextBaseline)ret;
            }
            set => ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutTextStyleSetTextBaseline(NativePtr, (int)value));
        }


        public bool IsPlaceholder
        {
            get
            {
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutTextStyleIsPlaceholder(NativePtr, out var ret)
                );
                return ret != 0;
            }
        }

        public void SetPlaceHolder()
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutTextStyleSetPlaceholder(NativePtr)
            );
        }
    }
}
