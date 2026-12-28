// Transparent RGBA frame-sequence generator for README animated WebP headers:
//   - hero-frames/zh-light  -> hero-typewriter-zh-light.webp (single-line continuous reveal, fixed 「Milestro, chws on 」，, no float)
//   - hero-frames/zh-dark   -> hero-typewriter-zh-dark.webp  (single-line continuous reveal, fixed 「Milestro, chws on 」，, no float)
//   - hero-frames/en-light  -> hero-typewriter-en-light.webp (single-line continuous reveal, fixed "Milestro — ", no float)
//   - hero-frames/en-dark   -> hero-typewriter-en-dark.webp  (single-line continuous reveal, fixed "Milestro — ", no float)
//
// Assemble frames into lossless transparent Animated WebP via `assemble_webp.py`.

#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace MilestroDocsPreview
{
    internal static class HeroRenderer
    {
        private const string SansFams = "Source Han Sans VF,LXGW WenKai,Noto Color Emoji";

        private static int FindInkLeft(byte[] premul, int w, int h)
        {
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                    if (premul[(y * w + x) * 4 + 3] > 0) return x;
            return w;
        }

        private static int FindInkRight(byte[] premul, int w, int h)
        {
            for (int x = w - 1; x >= 0; x--)
                for (int y = 0; y < h; y++)
                    if (premul[(y * w + x) * 4 + 3] > 0) return x;
            return -1;
        }

        private static byte[] LerpPremul(byte[] a, byte[] b, float t)
        {
            var res = new byte[a.Length];
            float omt = 1f - t;
            for (int i = 0; i < a.Length; i++)
                res[i] = (byte)Math.Clamp((int)MathF.Round(a[i] * omt + b[i] * t), 0, 255);
            return res;
        }

        private static byte[] SplitJoinX(byte[] leftBuf, byte[] rightBuf, int w, int h, int splitX)
        {
            var res = new byte[w * h * 4];
            int sx = Math.Clamp(splitX, 0, w);
            int leftBytes = sx * 4;
            int rightBytes = (w - sx) * 4;
            int rowBytes = w * 4;
            for (int y = 0; y < h; y++)
            {
                int off = y * rowBytes;
                if (leftBytes > 0) Buffer.BlockCopy(leftBuf, off, res, off, leftBytes);
                if (rightBytes > 0) Buffer.BlockCopy(rightBuf, off + leftBytes, res, off + leftBytes, rightBytes);
            }
            return res;
        }

        private static float SmoothStep(float x)
        {
            x = Math.Clamp(x, 0f, 1f);
            return x * x * (3f - 2f * x);
        }

        private sealed class FrameWriter
        {
            private readonly string _dir;
            private readonly int _w, _h;
            private readonly List<(string file, int durationMs)> _entries = new();
            private int _idx;

            public FrameWriter(string dir, int w, int h)
            {
                _dir = dir;
                _w = w;
                _h = h;
                // Never recursively delete user files in output directories; only create and overwrite generated files.
                Directory.CreateDirectory(_dir);
            }

            public void Add(byte[] premul, int durationMs)
            {
                var name = $"f{_idx:D4}.png";
                EngineHost.WritePremulRgbaPng(System.IO.Path.Combine(_dir, name), _w, _h, premul);
                _entries.Add((name, durationMs));
                _idx++;
            }

            public void WriteManifest()
            {
                var utf8NoBom = new UTF8Encoding(false);
                var sb = new StringBuilder();
                sb.AppendLine("ffconcat version 1.0");
                int totalMs = 0;
                foreach (var (file, durMs) in _entries)
                {
                    sb.AppendLine($"file '{file}'");
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "duration {0:0.000}", durMs / 1000.0));
                    totalMs += durMs;
                }
                File.WriteAllText(System.IO.Path.Combine(_dir, "frames.txt"), sb.ToString(), utf8NoBom);

                var meta = new StringBuilder();
                meta.AppendLine($"w={_w}");
                meta.AppendLine($"h={_h}");
                meta.AppendLine($"frames={_entries.Count}");
                meta.AppendLine($"total_ms={totalMs}");
                if (_entries.Count > 0)
                {
                    meta.AppendLine($"first_ms={_entries[0].durationMs}");
                    meta.AppendLine($"last_ms={_entries[^1].durationMs}");
                }
                File.WriteAllText(System.IO.Path.Combine(_dir, "meta.txt"), meta.ToString(), utf8NoBom);
                Console.WriteLine($"  Wrote {_entries.Count} frames ({totalMs} ms) -> {_dir}");
            }
        }

        private static void RenderZhHero(string outDir, bool dark)
        {
            const int W = 1220;
            const int H = 112;
            const float TargetLeftPx = 2f;
            const float Line1Y = 12f;
            const float FontSize = 62f;
            const float ProbeX = 40f;

            string brandHex = dark ? "#58A6FF" : "#0969DA";
            string mainHex = dark ? "#F0F6FC" : "#1F2328";
            string bracketHex = dark ? "#8B949E" : "#57606A";

            // Single-line Chinese hero (no status bar, no vertical float, zero pause):
            //   1. Fixed prefix: 「Milestro
            //   2. chws=0: reveal 」 (「Milestro」)
            //   3. chws=1 (no pause): immediately continue into 「Milestro」，更好看的 Unity 文字组件。
            string prefixXml = $"<span style=\"color: {bracketHex}\">「</span><span style=\"font-weight: 700; color: {brandHex}\">Milestro</span>";
            string xmlAnchor     = $"<p><span style=\"font-feature-settings: 'chws' 0; font-weight: 500; color: {mainHex}\">{prefixXml}</span></p>";
            string xmlBracketOff = $"<p><span style=\"font-feature-settings: 'chws' 0; font-weight: 500; color: {mainHex}\">{prefixXml}<span style=\"color: {bracketHex}\">」</span></span></p>";
            string xmlFullOn     = $"<p><span style=\"font-feature-settings: 'chws' 1; font-weight: 500; color: {mainHex}\">{prefixXml}<span style=\"color: {bracketHex}\">」</span>，更好看的 Unity 文字组件。</span></p>";

            using var pAnchor     = EngineHost.BuildParagraph(xmlAnchor, "zh-Hans", FontSize, SansFams, Color.white, lineHeight: 1.25f, maxWidth: 2000f);
            using var pBracketOff = EngineHost.BuildParagraph(xmlBracketOff, "zh-Hans", FontSize, SansFams, Color.white, lineHeight: 1.25f, maxWidth: 2000f);
            using var pFullOn     = EngineHost.BuildParagraph(xmlFullOn, "zh-Hans", FontSize, SansFams, Color.white, lineHeight: 1.25f, maxWidth: 2000f);

            int anchorInkAtProbe = FindInkLeft(EngineHost.PaintParagraphBuffer(W, H, pAnchor, ProbeX, Line1Y), W, H);
            float line1X = TargetLeftPx - (anchorInkAtProbe - ProbeX);

            var anchorBuf = EngineHost.PaintParagraphBuffer(W, H, pAnchor, line1X, Line1Y);
            var fullOnBuf = EngineHost.PaintParagraphBuffer(W, H, pFullOn, line1X, Line1Y);

            int anchorSplitX = FindInkRight(anchorBuf, W, H) + 1;
            int totalG = pFullOn.GetGraphemeCount();

            var fw = new FrameWriter(outDir, W, H);
            fw.Add(anchorBuf, 480);

            const float fadeG = 1.5f;
            const float offsetY = 0f; // No upward float.
            const int totalRevealFrames = 28;
            // Single continuous zero-pause reveal: graphemes 9 ('」') under chws=0 then 10+ ('，更好看的...') under chws=1.
            // Because '」' stays at the exact same x and only its trailing space tightens when '，' appears,
            // switching from pBracketOff to pFullOn as r crosses grapheme 10 is completely continuous.
            for (int i = 1; i <= totalRevealFrames; i++)
            {
                float r = 9f + (totalG + fadeG - 9f) * (i / (float)(totalRevealFrames + 1));
                if (r <= 10f)
                {
                    var typedOff = EngineHost.PaintParagraphBuffer(W, H, pBracketOff, line1X, Line1Y, r, fadeG, offsetY);
                    fw.Add(SplitJoinX(anchorBuf, typedOff, W, H, anchorSplitX), 40);
                }
                else
                {
                    var typedOn = EngineHost.PaintParagraphBuffer(W, H, pFullOn, line1X, Line1Y, r, fadeG, offsetY);
                    fw.Add(SplitJoinX(anchorBuf, typedOn, W, H, anchorSplitX), 40);
                }
            }

            fw.Add(fullOnBuf, 3600);

            for (int i = 1; i <= 8; i++)
                fw.Add(LerpPremul(anchorBuf, fullOnBuf, 1f - SmoothStep(i / 9f)), 40);

            fw.WriteManifest();
        }

        private static void RenderEnHero(string outDir, bool dark)
        {
            const int W = 1220;
            const int H = 112;
            const float TargetLeftPx = 2f;
            const float Line1Y = 8f;
            const float Size1 = 56f;
            const float ProbeX = 40f;
            const string Tagline = "Better-looking text for Unity.";

            string brandHex = dark ? "#58A6FF" : "#0969DA";
            string mainHex = dark ? "#F0F6FC" : "#1F2328";

            // Single-line English hero matching the Chinese cadence (no vertical float, zero width shift):
            //   1. Fixed prefix: "Milestro — " (pixel-invariant across every frame)
            //   2. Smooth grapheme-by-grapheme fade-in across "Better-looking text for Unity."
            //   3. Hold on full line, then softly fade back to the fixed prefix to loop.
            string prefixInner = $"<span style=\"font-weight: 700; color: {brandHex}\">Milestro</span><span style=\"font-weight: 500; color: {mainHex}\"> — </span>";
            string xmlAnchor = $"<p>{prefixInner}</p>";
            string xmlFull   = $"<p>{prefixInner}<span style=\"font-weight: 500; color: {mainHex}\">{Tagline}</span></p>";

            using var pAnchor = EngineHost.BuildParagraph(xmlAnchor, "en-US", Size1, SansFams, Color.white, lineHeight: 1.25f, maxWidth: 2000f);
            using var pFull   = EngineHost.BuildParagraph(xmlFull, "en-US", Size1, SansFams, Color.white, lineHeight: 1.25f, maxWidth: 2000f);

            int anchorInkAtProbe = FindInkLeft(EngineHost.PaintParagraphBuffer(W, H, pAnchor, ProbeX, Line1Y), W, H);
            float line1X = TargetLeftPx - (anchorInkAtProbe - ProbeX);

            var anchorBuf = EngineHost.PaintParagraphBuffer(W, H, pAnchor, line1X, Line1Y);
            var fullBuf   = EngineHost.PaintParagraphBuffer(W, H, pFull, line1X, Line1Y);

            int prefixInkRight = FindInkRight(anchorBuf, W, H);
            pFull.TryGetGraphemeUtf16Range(11, out int sB, out int eB);
            var rB = pFull.GetRectsForRange(sB, eB);
            int bLeft = rB.Count > 0 ? (int)MathF.Floor(line1X + rB[0].x) : prefixInkRight + 10;
            int prefixSplitX = (prefixInkRight + 1 + bLeft) / 2;

            int totalG = pFull.GetGraphemeCount();

            var fw = new FrameWriter(outDir, W, H);
            fw.Add(anchorBuf, 480);

            const float fadeG = 1.5f;
            const float offsetY = 0f; // No upward float.
            const int totalRevealFrames = 28;
            for (int i = 1; i <= totalRevealFrames; i++)
            {
                float r = 11f + (totalG + fadeG - 11f) * (i / (float)(totalRevealFrames + 1));
                var typed = EngineHost.PaintParagraphBuffer(W, H, pFull, line1X, Line1Y, r, fadeG, offsetY);
                fw.Add(SplitJoinX(anchorBuf, typed, W, H, prefixSplitX), 40);
            }

            fw.Add(fullBuf, 3600);

            for (int i = 1; i <= 8; i++)
                fw.Add(LerpPremul(anchorBuf, fullBuf, 1f - SmoothStep(i / 9f)), 40);

            fw.WriteManifest();
        }

        public static int RenderAll(string outDir)
        {
            var root = System.IO.Path.Combine(outDir, "hero-frames");
            RenderZhHero(System.IO.Path.Combine(root, "zh-light"), dark: false);
            RenderZhHero(System.IO.Path.Combine(root, "zh-dark"), dark: true);
            RenderEnHero(System.IO.Path.Combine(root, "en-light"), dark: false);
            RenderEnHero(System.IO.Path.Combine(root, "en-dark"), dark: true);
            return 0;
        }
    }
}
