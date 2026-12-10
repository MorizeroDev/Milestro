#nullable enable
using System;
using UnityEngine;

namespace Milestro.Demo.Showcase
{
    public static class ShowcaseSharedState
    {
        public const float MinFontSize = 14f;
        public const float MaxFontSize = 40f;
        public const float DefaultFontSize = 20f;

        private static float s_fontSize = DefaultFontSize;

        public static float FontSize => s_fontSize;

        public static event Action<float>? OnFontSizeChanged;

        public static void SetFontSize(float value)
        {
            var clamped = Mathf.Clamp(Mathf.Round(value), MinFontSize, MaxFontSize);
            if (Mathf.Approximately(s_fontSize, clamped))
            {
                return;
            }

            s_fontSize = clamped;
            OnFontSizeChanged?.Invoke(s_fontSize);
        }
    }
}
