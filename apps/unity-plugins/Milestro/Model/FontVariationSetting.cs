using System;
using UnityEngine;

namespace Milestro.Model
{
    /// <summary>
    /// One OpenType variation axis value, equivalent to an entry of CSS <c>font-variation-settings</c>.
    /// <see cref="Tag"/> is any four ASCII characters such as wght, wdth, opsz, slnt, GRAD or a custom axis.
    /// </summary>
    [Serializable]
    public struct FontVariationSetting : IEquatable<FontVariationSetting>
    {
        [SerializeField]
        private string m_tag;

        [SerializeField]
        private float m_value;

        public FontVariationSetting(string tag, float value)
        {
            m_tag = tag;
            m_value = value;
        }

        public string Tag => m_tag ?? string.Empty;
        public float Value => m_value;

        public bool IsValid => IsValidTag(m_tag) && float.IsFinite(m_value);

        public static bool IsValidTag(string tag)
        {
            if (tag == null || tag.Length != 4)
            {
                return false;
            }

            foreach (var c in tag)
            {
                if (c < ' ' || c > '~')
                {
                    return false;
                }
            }

            return true;
        }

        public bool Equals(FontVariationSetting other)
        {
            return Tag == other.Tag && m_value.Equals(other.m_value);
        }

        public override bool Equals(object? obj)
        {
            return obj is FontVariationSetting other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (Tag.GetHashCode() * 397) ^ m_value.GetHashCode();
            }
        }
    }
}
