using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;

namespace Milestro.Model
{
    [Serializable]
    public sealed class TextStyleSettings
    {
        public event Action? Changed;

        [SerializeField]
        private List<string> m_fontFamilies = new List<string>() { "system-ui" };

        [NonSerialized]
        private FontFamilyList? m_fontFamiliesView;

        [SerializeField]
        private float m_size = 36;

        [SerializeField]
        [Range(0, 1000)]
        private int m_weight = FontWeight.Normal;

        [SerializeField]
        private FontWidth m_width = FontWidth.Normal;

        [SerializeField]
        private FontSlant m_slant = FontSlant.Upright;

        [SerializeField]
        private Color m_textColor = Color.white;

        [SerializeField]
        private List<TextShadowDescription> m_shadows = new List<TextShadowDescription>();

        [NonSerialized]
        private ReadOnlyCollection<TextShadowDescription>? m_shadowsView;

        [SerializeField]
        private float m_letterSpacing;

        [SerializeField]
        private float m_wordSpacing;

        [SerializeField]
        private float m_lineHeight;

        [SerializeField]
        private string m_locale = "zh-Hans";

        [SerializeField]
        private Color m_outlineColor = Color.black;

        [SerializeField]
        [Min(0f)]
        private float m_outlineWidth;

        [SerializeField]
        private Color m_glowColor = new Color(1f, 1f, 1f, 0.75f);

        [SerializeField]
        [Min(0f)]
        private float m_glowRadius;

        [SerializeField]
        private List<FontVariationSetting> m_fontVariations = new List<FontVariationSetting>();

        [NonSerialized]
        private ReadOnlyCollection<FontVariationSetting>? m_fontVariationsView;

        [SerializeField]
        private TextDecoration m_decoration = TextDecoration.NoDecoration;

        [SerializeField]
        private TextDecorationStyle m_decorationStyle = TextDecorationStyle.Solid;

        [SerializeField]
        private Color m_decorationColor = new Color(0f, 0f, 0f, 0f);

        [SerializeField]
        [Min(0f)]
        private float m_decorationThickness = 1f;

        public IList<string> fontFamilies
        {
            get => m_fontFamiliesView ??= new FontFamilyList(this, FontFamilies);
            set
            {
                m_fontFamilies = value == null ? new List<string>() : new List<string>(value);
                m_fontFamiliesView = null;
                NotifyChanged();
            }
        }

        public float size
        {
            get => m_size;
            set => SetField(ref m_size, value);
        }

        public int weight
        {
            get => m_weight;
            set => SetField(ref m_weight, value);
        }

        public FontWidth width
        {
            get => m_width;
            set => SetField(ref m_width, value);
        }

        public FontSlant slant
        {
            get => m_slant;
            set => SetField(ref m_slant, value);
        }

        public Color textColor
        {
            get => m_textColor;
            set => SetField(ref m_textColor, value);
        }

        public IReadOnlyList<TextShadowDescription> shadows
        {
            get => m_shadowsView ??= (m_shadows ??= new List<TextShadowDescription>()).AsReadOnly();
            set
            {
                m_shadows = value == null ? new List<TextShadowDescription>() : new List<TextShadowDescription>(value);
                m_shadowsView = null;
                NotifyChanged();
            }
        }

        public float letterSpacing
        {
            get => m_letterSpacing;
            set => SetField(ref m_letterSpacing, value);
        }

        public float wordSpacing
        {
            get => m_wordSpacing;
            set => SetField(ref m_wordSpacing, value);
        }

        public float lineHeight
        {
            get => m_lineHeight;
            set => SetField(ref m_lineHeight, value);
        }

        public string locale
        {
            get => m_locale;
            set
            {
                var nextValue = value ?? "";
                if (m_locale == nextValue)
                {
                    return;
                }

                m_locale = nextValue;
                NotifyChanged();
            }
        }

        /// <summary>
        /// Color of the text outline (stroke drawn behind the glyph fill).
        /// </summary>
        public Color outlineColor
        {
            get => m_outlineColor;
            set => SetField(ref m_outlineColor, value);
        }

        /// <summary>
        /// Visible outward width of the outline in text units. 0 disables the outline.
        /// </summary>
        public float outlineWidth
        {
            get => m_outlineWidth;
            set => SetField(ref m_outlineWidth, float.IsFinite(value) && value > 0f ? value : 0f);
        }

        public Color glowColor
        {
            get => m_glowColor;
            set => SetField(ref m_glowColor, value);
        }

        /// <summary>
        /// Blur sigma of a zero-offset glow drawn behind the text. 0 disables the glow.
        /// </summary>
        public float glowRadius
        {
            get => m_glowRadius;
            set => SetField(ref m_glowRadius, float.IsFinite(value) && value > 0f ? value : 0f);
        }

        /// <summary>
        /// OpenType variable-font axes applied on top of weight/width/slant, equivalent to CSS
        /// <c>font-variation-settings</c>. Any four-character axis tag is accepted.
        /// </summary>
        public IReadOnlyList<FontVariationSetting> fontVariations
        {
            get => m_fontVariationsView ??=
                (m_fontVariations ??= new List<FontVariationSetting>()).AsReadOnly();
            set
            {
                m_fontVariations = value == null
                    ? new List<FontVariationSetting>()
                    : new List<FontVariationSetting>(value);
                m_fontVariationsView = null;
                NotifyChanged();
            }
        }

        public TextDecoration decoration
        {
            get => m_decoration;
            set => SetField(ref m_decoration, value);
        }

        public TextDecorationStyle decorationStyle
        {
            get => m_decorationStyle;
            set => SetField(ref m_decorationStyle, value);
        }

        /// <summary>
        /// Decoration line color. A fully transparent color (default) follows the text color.
        /// </summary>
        public Color decorationColor
        {
            get => m_decorationColor;
            set => SetField(ref m_decorationColor, value);
        }

        /// <summary>
        /// Thickness multiplier applied to the font's default decoration thickness.
        /// </summary>
        public float decorationThickness
        {
            get => m_decorationThickness;
            set => SetField(ref m_decorationThickness, float.IsFinite(value) && value > 0f ? value : 1f);
        }

        private void SetField<T>(ref T field, T value)
        {
            if (System.Collections.Generic.EqualityComparer<T>.Default.Equals(field, value))
            {
                return;
            }

            field = value;
            NotifyChanged();
        }

        private void NotifyChanged()
        {
            Changed?.Invoke();
        }

        private List<string> FontFamilies => m_fontFamilies ??= new List<string>();

        private sealed class FontFamilyList : Collection<string>
        {
            private readonly TextStyleSettings m_owner;

            internal FontFamilyList(TextStyleSettings owner, IList<string> families)
                : base(families)
            {
                m_owner = owner;
            }

            protected override void InsertItem(int index, string item)
            {
                base.InsertItem(index, item);
                NotifyOwner();
            }

            protected override void SetItem(int index, string item)
            {
                if (this[index] == item)
                {
                    return;
                }

                base.SetItem(index, item);
                NotifyOwner();
            }

            protected override void RemoveItem(int index)
            {
                base.RemoveItem(index);
                NotifyOwner();
            }

            protected override void ClearItems()
            {
                if (Count == 0)
                {
                    return;
                }

                base.ClearItems();
                NotifyOwner();
            }

            private void NotifyOwner()
            {
                if (ReferenceEquals(m_owner.FontFamilies, Items))
                {
                    m_owner.NotifyChanged();
                }
            }
        }
    }
}
