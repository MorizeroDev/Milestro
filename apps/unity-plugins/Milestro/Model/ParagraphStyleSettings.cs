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

        [SerializeField]
        private string m_ellipsisString = "…";

        [SerializeField]
        [Min(0f)]
        private float m_paragraphSpacing;

        [SerializeField]
        private bool m_renderSoftHyphens = true;

        [SerializeField]
        private TextAutospace m_textAutospace = TextAutospace.NoAutospace;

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
