using System;
using UnityEngine;

namespace Milestro.Model
{
    [Serializable]
    public sealed class ParagraphStyleSettings
    {
        public event Action? Changed;

        [SerializeField]
        private TextAlign m_textAlign = TextAlign.Start;

        [SerializeField]
        private TextDirection m_textDirection = TextDirection.Ltr;

        [SerializeField]
        private WritingMode m_writingMode = WritingMode.HorizontalTb;

        [SerializeField]
        private bool m_singleLine;

        [SerializeField, Min(0)]
        private int m_maxLines;

        [SerializeField]
        private string m_ellipsisString = "…";

        [SerializeField]
        private EllipsisPosition m_ellipsisPosition = EllipsisPosition.End;

        [SerializeField, Range(0f, 1f)]
        private float m_ellipsisMiddleRatio = 0.5f;

        [SerializeField]
        [Min(0f)]
        private float m_paragraphSpacing;

        [SerializeField]
        private bool m_renderSoftHyphens = true;

        [SerializeField]
        private TextAutospace m_textAutospace = TextAutospace.NoAutospace;

        [SerializeField]
        private LeadingDistribution m_leadingDistribution = LeadingDistribution.Proportional;

        [SerializeField]
        private TextBoxTrim m_textBoxTrim = TextBoxTrim.None;

        [SerializeField]
        private TextOverEdge m_textOverEdge = TextOverEdge.Text;

        [SerializeField]
        private TextUnderEdge m_textUnderEdge = TextUnderEdge.Text;

        [SerializeField]
        private WordBreak m_wordBreak = WordBreak.Normal;

        [SerializeField]
        private LineBreakStrictness m_lineBreakStrictness = LineBreakStrictness.Auto;

        [SerializeField]
        private TextWrapMode m_textWrapMode = TextWrapMode.Wrap;

        [SerializeField]
        private HangingPunctuation m_hangingPunctuation = HangingPunctuation.None;

        [SerializeField]
        private StrutStyleSettings m_strutStyle = new StrutStyleSettings();

        public TextAlign textAlign
        {
            get => m_textAlign;
            set => SetField(ref m_textAlign, value);
        }

        public TextDirection textDirection
        {
            get => m_textDirection;
            set => SetField(ref m_textDirection, value);
        }

        /// <summary>
        /// Physical writing mode. Missing values in old serialized data resolve to the
        /// enum's horizontal default and do not alter legacy horizontal layout.
        /// </summary>
        public WritingMode writingMode
        {
            get => m_writingMode;
            set => SetField(ref m_writingMode, value);
        }

        public bool singleLine
        {
            get => m_singleLine;
            set => SetField(ref m_singleLine, value);
        }

        public int maxLines
        {
            get => m_maxLines > 0 ? m_maxLines : 0;
            set
            {
                var nextValue = value > 0 ? value : 0;
                SetField(ref m_maxLines, nextValue);
            }
        }

        public string ellipsisString
        {
            get => m_ellipsisString;
            set
            {
                var nextValue = value ?? "";
                if (m_ellipsisString == nextValue)
                {
                    return;
                }

                m_ellipsisString = nextValue;
                NotifyChanged();
            }
        }

        public EllipsisPosition ellipsisPosition
        {
            get => m_ellipsisPosition;
            set => SetField(ref m_ellipsisPosition, value);
        }

        public float ellipsisMiddleRatio
        {
            get => float.IsNaN(m_ellipsisMiddleRatio) ? 0.5f : Mathf.Clamp01(m_ellipsisMiddleRatio);
            set
            {
                var nextValue = float.IsNaN(value) ? 0.5f : Mathf.Clamp01(value);
                SetField(ref m_ellipsisMiddleRatio, nextValue);
            }
        }

        /// <summary>
        /// Extra gap in points inserted between adjacent rich text paragraph blocks,
        /// equivalent to a default stylesheet rule of "p { margin-bottom: value }".
        /// </summary>
        public float paragraphSpacing
        {
            get => m_paragraphSpacing;
            set
            {
                var nextValue = float.IsFinite(value) && value > 0f ? value : 0f;
                SetField(ref m_paragraphSpacing, nextValue);
            }
        }

        /// <summary>
        /// Draws a hyphen where a line breaks at a U+00AD soft hyphen (CSS <c>hyphens: manual</c>).
        /// </summary>
        public bool renderSoftHyphens
        {
            get => m_renderSoftHyphens;
            set => SetField(ref m_renderSoftHyphens, value);
        }

        /// <summary>
        /// CSS <c>text-autospace</c>: extra spacing between ideographs and Latin letters or digits.
        /// </summary>
        public TextAutospace textAutospace
        {
            get => m_textAutospace;
            set => SetField(ref m_textAutospace, value);
        }

        public LeadingDistribution leadingDistribution
        {
            get => m_leadingDistribution;
            set => SetField(ref m_leadingDistribution, value);
        }

        public TextBoxTrim textBoxTrim
        {
            get => m_textBoxTrim;
            set => SetField(ref m_textBoxTrim, value);
        }

        public TextOverEdge textOverEdge
        {
            get => m_textOverEdge;
            set => SetField(ref m_textOverEdge, value);
        }

        public TextUnderEdge textUnderEdge
        {
            get => m_textUnderEdge;
            set => SetField(ref m_textUnderEdge, value);
        }

        public WordBreak wordBreak
        {
            get => m_wordBreak;
            set => SetField(ref m_wordBreak, value);
        }

        public LineBreakStrictness lineBreakStrictness
        {
            get => m_lineBreakStrictness;
            set => SetField(ref m_lineBreakStrictness, value);
        }

        public TextWrapMode textWrapMode
        {
            get => m_textWrapMode;
            set => SetField(ref m_textWrapMode, value);
        }

        public HangingPunctuation hangingPunctuation
        {
            get => m_hangingPunctuation;
            set => SetField(ref m_hangingPunctuation, value);
        }

        /// <summary>
        /// Minimum line box (strut) that locks the line height grid for mixed fonts and sizes.
        /// </summary>
        public StrutStyleSettings strutStyle
        {
            get => m_strutStyle ??= new StrutStyleSettings();
            set
            {
                var next = value ?? new StrutStyleSettings();
                if (m_strutStyle != null && m_strutStyle.ValueEquals(next))
                {
                    return;
                }

                m_strutStyle = next;
                NotifyChanged();
            }
        }

        public ParagraphStyleSettings Clone()
        {
            var sourceStrut = strutStyle;
            return new ParagraphStyleSettings
            {
                m_textAlign = m_textAlign,
                m_textDirection = m_textDirection,
                m_writingMode = m_writingMode,
                m_singleLine = m_singleLine,
                m_maxLines = maxLines,
                m_ellipsisString = m_ellipsisString ?? "",
                m_ellipsisPosition = m_ellipsisPosition,
                m_ellipsisMiddleRatio = ellipsisMiddleRatio,
                m_paragraphSpacing = float.IsFinite(m_paragraphSpacing) && m_paragraphSpacing > 0f
                    ? m_paragraphSpacing
                    : 0f,
                m_renderSoftHyphens = m_renderSoftHyphens,
                m_textAutospace = m_textAutospace,
                m_leadingDistribution = m_leadingDistribution,
                m_textBoxTrim = m_textBoxTrim,
                m_textOverEdge = m_textOverEdge,
                m_textUnderEdge = m_textUnderEdge,
                m_wordBreak = m_wordBreak,
                m_lineBreakStrictness = m_lineBreakStrictness,
                m_textWrapMode = m_textWrapMode,
                m_hangingPunctuation = m_hangingPunctuation,
                m_strutStyle = new StrutStyleSettings(
                    sourceStrut.enabled,
                    sourceStrut.fontSize,
                    sourceStrut.height,
                    sourceStrut.heightOverride,
                    sourceStrut.forceHeight,
                    sourceStrut.halfLeading)
            };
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
    }
}
