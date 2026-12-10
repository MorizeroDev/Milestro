#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Milestro.Demo.Showcase
{
    public sealed class ShowcaseThemePalette
    {
        public bool IsDark { get; }
        public Color Canvas { get; }
        public Color Shell { get; }
        public Color Stage { get; }
        public Color Card { get; }
        public Color CardHover { get; }
        public Color Elevated { get; }
        public Color CodeBg { get; }
        public Color CodeFg { get; }
        public Color Border { get; }
        public Color BorderStrong { get; }
        public Color Accent { get; }
        public Color AccentVivid { get; }
        public Color AccentSoft { get; }
        public Color TextPrimary { get; }
        public Color TextSecondary { get; }
        public Color TextMuted { get; }
        public Color Danger { get; }
        public Color Success { get; }
        public Color ScrollThumb { get; }
        public Color ScrollTrack { get; }

        public ShowcaseThemePalette(
            bool isDark,
            Color canvas,
            Color shell,
            Color stage,
            Color card,
            Color cardHover,
            Color elevated,
            Color codeBg,
            Color codeFg,
            Color border,
            Color borderStrong,
            Color accent,
            Color accentVivid,
            Color accentSoft,
            Color textPrimary,
            Color textSecondary,
            Color textMuted,
            Color danger,
            Color success,
            Color scrollThumb,
            Color scrollTrack)
        {
            IsDark = isDark;
            Canvas = canvas;
            Shell = shell;
            Stage = stage;
            Card = card;
            CardHover = cardHover;
            Elevated = elevated;
            CodeBg = codeBg;
            CodeFg = codeFg;
            Border = border;
            BorderStrong = borderStrong;
            Accent = accent;
            AccentVivid = accentVivid;
            AccentSoft = accentSoft;
            TextPrimary = textPrimary;
            TextSecondary = textSecondary;
            TextMuted = textMuted;
            Danger = danger;
            Success = success;
            ScrollThumb = scrollThumb;
            ScrollTrack = scrollTrack;
        }
    }

    public static class ShowcaseTheme
    {
        private readonly struct RoundedSpriteKey : IEquatable<RoundedSpriteKey>
        {
            public readonly int Radius;
            public readonly bool WithBorder;

            public RoundedSpriteKey(int radius, bool withBorder)
            {
                Radius = radius;
                WithBorder = withBorder;
            }

            public bool Equals(RoundedSpriteKey other) => Radius == other.Radius && WithBorder == other.WithBorder;
            public override bool Equals(object? obj) => obj is RoundedSpriteKey other && Equals(other);
            public override int GetHashCode() => (Radius * 397) ^ (WithBorder ? 1 : 0);
        }

        private static readonly Dictionary<RoundedSpriteKey, Sprite> RoundedSpriteCache = new();
        private static readonly Dictionary<int, Sprite> CircleSpriteCache = new();
        private static ShowcaseThemePalette? s_current;

        public static ShowcaseThemePalette Dark { get; } = new ShowcaseThemePalette(
            isDark: true,
            canvas: Hex(0x1A1B26),
            shell: Hex(0x12141F, 0.92f),
            stage: Hex(0x12141F),
            card: Hex(0x191C2B),
            cardHover: Hex(0x212538),
            elevated: Hex(0x1C2033),
            codeBg: Hex(0x0D0F18),
            codeFg: Hex(0xAEC2E0),
            border: new Color(1f, 1f, 1f, 0.14f),
            borderStrong: Rgba(174, 194, 224, 0.48f),
            accent: Hex(0xAEC2E0),
            accentVivid: Hex(0x7DD3FC),
            accentSoft: Rgba(174, 194, 224, 0.14f),
            textPrimary: Hex(0xF1F5F9),
            textSecondary: Hex(0xB8C5D9),
            textMuted: Hex(0x8A98B1),
            danger: Hex(0xFCA5A5),
            success: Hex(0x86EFAC),
            scrollThumb: Rgba(174, 194, 224, 0.42f),
            scrollTrack: new Color(1f, 1f, 1f, 0.04f));

        public static ShowcaseThemePalette Light { get; } = new ShowcaseThemePalette(
            isDark: false,
            canvas: Hex(0xEBF0F7),
            shell: Hex(0xFFFFFF, 0.94f),
            stage: Hex(0xFAF9F6),
            card: Hex(0xFFFFFF),
            cardHover: Hex(0xF4F7FB),
            elevated: Hex(0xFFFFFF),
            codeBg: Hex(0xF1F5F9),
            codeFg: Hex(0x1E3A5F),
            border: Rgba(26, 27, 38, 0.14f),
            borderStrong: Rgba(55, 84, 128, 0.52f),
            accent: Hex(0x3B5B8A),
            accentVivid: Hex(0x0369A1),
            accentSoft: Rgba(59, 91, 138, 0.11f),
            textPrimary: Hex(0x1A1B26),
            textSecondary: Hex(0x3A465C),
            textMuted: Hex(0x58657D),
            danger: Hex(0xB91C1C),
            success: Hex(0x15803D),
            scrollThumb: Rgba(59, 91, 138, 0.38f),
            scrollTrack: Rgba(26, 27, 38, 0.05f));

        public static ShowcaseThemePalette Current => s_current ??= IsSystemDarkTheme() ? Dark : Light;

        public static ShowcaseThemePalette RefreshSystemTheme()
        {
            s_current = IsSystemDarkTheme() ? Dark : Light;
            return s_current;
        }

        public static bool IsSystemDarkTheme()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (TryReadWindowsAppsUseLightTheme(out var appsUseLightTheme))
            {
                return appsUseLightTheme == 0;
            }
#endif
#if UNITY_EDITOR
            return UnityEditor.EditorGUIUtility.isProSkin;
#else
            return true;
#endif
        }

        /// <summary>
        /// Generates and caches a crisp 9-slice rounded rectangle sprite.
        /// When <paramref name="withBorder"/> is false, returns a filled rounded rectangle.
        /// When <paramref name="withBorder"/> is true, returns a 1px hollow rounded outline frame
        /// suitable for independent border tinting.
        /// </summary>
        public static Sprite RoundedRectSprite(int radius, bool withBorder = false)
        {
            var clampedRadius = Mathf.Clamp(radius, 0, 32);
            var key = new RoundedSpriteKey(clampedRadius, withBorder);
            if (RoundedSpriteCache.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }

            var border = Mathf.Max(2, clampedRadius + 2);
            var size = border * 2 + 4;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = $"ShowcaseRoundedRect_r{clampedRadius}_{(withBorder ? "border" : "fill")}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };

            var pixels = new Color32[size * size];
            var half = (size - 1) * 0.5f;
            var innerHalf = half - clampedRadius;

            for (var y = 0; y < size; ++y)
            {
                var py = Mathf.Abs(y - half) - innerHalf;
                for (var x = 0; x < size; ++x)
                {
                    var px = Mathf.Abs(x - half) - innerHalf;
                    var dx = Mathf.Max(px, 0f);
                    var dy = Mathf.Max(py, 0f);
                    var outside = Mathf.Sqrt(dx * dx + dy * dy);
                    var inside = Mathf.Min(Mathf.Max(px, py), 0f);
                    var sdf = outside + inside - clampedRadius;

                    float alpha;
                    if (withBorder)
                    {
                        var outerMask = Mathf.Clamp01(0.5f - sdf);
                        var innerMask = Mathf.Clamp01(0.5f - (sdf + 1.15f));
                        alpha = Mathf.Clamp01(outerMask - innerMask);
                    }
                    else
                    {
                        alpha = Mathf.Clamp01(0.5f - sdf);
                    }

                    var aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, aByte);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);

            var sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            sprite.name = texture.name;
            sprite.hideFlags = HideFlags.DontSave;

            RoundedSpriteCache[key] = sprite;
            return sprite;
        }

        public static Sprite CircleSprite(int diameter = 24)
        {
            var size = Mathf.Clamp(diameter, 8, 64);
            if (CircleSpriteCache.TryGetValue(size, out var cached) && cached != null)
            {
                return cached;
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = $"ShowcaseCircle_{size}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };

            var pixels = new Color32[size * size];
            var center = (size - 1) * 0.5f;
            var radius = size * 0.5f - 1f;

            for (var y = 0; y < size; ++y)
            {
                var dy = y - center;
                for (var x = 0; x < size; ++x)
                {
                    var dx = x - center;
                    var dist = Mathf.Sqrt(dx * dx + dy * dy);
                    var alpha = Mathf.Clamp01(0.5f + radius - dist);
                    var aByte = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, aByte);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);

            var sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f),
                100f);
            sprite.name = texture.name;
            sprite.hideFlags = HideFlags.DontSave;

            CircleSpriteCache[size] = sprite;
            return sprite;
        }

        public static void DisposeSprites()
        {
            foreach (var sprite in RoundedSpriteCache.Values)
            {
                DestroySpriteAndTexture(sprite);
            }
            RoundedSpriteCache.Clear();

            foreach (var sprite in CircleSpriteCache.Values)
            {
                DestroySpriteAndTexture(sprite);
            }
            CircleSpriteCache.Clear();
        }

        private static void DestroySpriteAndTexture(Sprite? sprite)
        {
            if (sprite == null)
            {
                return;
            }

            var tex = sprite.texture;
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(sprite);
                if (tex != null) UnityEngine.Object.Destroy(tex);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(sprite);
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static Color Hex(int rgb, float alpha = 1f)
        {
            return new Color(
                ((rgb >> 16) & 0xFF) / 255f,
                ((rgb >> 8) & 0xFF) / 255f,
                (rgb & 0xFF) / 255f,
                alpha);
        }

        private static Color Rgba(int r, int g, int b, float a)
        {
            return new Color(r / 255f, g / 255f, b / 255f, a);
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private static readonly IntPtr HkeyCurrentUser = new IntPtr(unchecked((int)0x80000001));
        private const uint RrfRtRegDword = 0x00000010;

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = false)]
        private static extern int RegGetValueW(
            IntPtr hkey,
            string lpSubKey,
            string lpValue,
            uint dwFlags,
            out uint pdwType,
            out int pvData,
            ref uint pcbData);

        private static bool TryReadWindowsAppsUseLightTheme(out int value)
        {
            value = 0;
            try
            {
                uint size = sizeof(int);
                var result = RegGetValueW(
                    HkeyCurrentUser,
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme",
                    RrfRtRegDword,
                    out _,
                    out var data,
                    ref size);
                if (result == 0)
                {
                    value = data;
                    return true;
                }
            }
            catch
            {
                // Ignore registry access failures and fall back to default dark theme.
            }

            return false;
        }
#endif
    }
}
