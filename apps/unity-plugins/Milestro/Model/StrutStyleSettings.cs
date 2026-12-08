using System;
using UnityEngine;

namespace Milestro.Model
{
    /// <summary>
    /// Serializable strut (minimum line box) settings for <see cref="ParagraphStyleSettings"/>.
    /// A strut locks the minimum line height grid when mixing fonts or sizes in one paragraph.
    /// </summary>
    [Serializable]
    public sealed class StrutStyleSettings
    {
        [SerializeField]
        private bool m_enabled;

        [SerializeField]
        [Min(0f)]
        private float m_fontSize = 36f;

        [SerializeField]
        [Min(0f)]
        private float m_height = 1f;

        [SerializeField]
        private bool m_heightOverride = true;

        [SerializeField]
        private bool m_forceHeight;

        [SerializeField]
        private bool m_halfLeading;

        public bool enabled => m_enabled;
        public float fontSize => m_fontSize;
        public float height => m_height;
        public bool heightOverride => m_heightOverride;
        public bool forceHeight => m_forceHeight;
        public bool halfLeading => m_halfLeading;

        public StrutStyleSettings()
        {
        }

        public StrutStyleSettings(bool enabled, float fontSize, float height, bool heightOverride = true,
            bool forceHeight = false, bool halfLeading = false)
        {
            m_enabled = enabled;
            m_fontSize = fontSize;
            m_height = height;
            m_heightOverride = heightOverride;
            m_forceHeight = forceHeight;
            m_halfLeading = halfLeading;
        }

        public bool ValueEquals(StrutStyleSettings? other)
        {
            return other != null &&
                   m_enabled == other.m_enabled &&
                   m_fontSize.Equals(other.m_fontSize) &&
                   m_height.Equals(other.m_height) &&
                   m_heightOverride == other.m_heightOverride &&
                   m_forceHeight == other.m_forceHeight &&
                   m_halfLeading == other.m_halfLeading;
        }
    }
}
