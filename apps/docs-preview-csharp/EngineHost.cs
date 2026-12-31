#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Milestro.Binding;
using Milestro.Components.Internal;
using Milestro.Configuration;
using Milestro.Extensions;
using Milestro.Model;
using Milestro.RichTextParser;
using Milestro.Skia;
using Milestro.Skia.TextLayout;
using Milestro.Unicode;
using UnityEngine;

namespace MilestroDocsPreview
{
    internal readonly struct Rgba
    {
        public readonly byte R, G, B, A;
        public Rgba(byte r, byte g, byte b, byte a = 255) { R = r; G = g; B = b; A = a; }
        public static Rgba Hex(uint rgb, byte a = 255) => new(
            (byte)((rgb >> 16) & 0xFF),
            (byte)((rgb >> 8) & 0xFF),
            (byte)(rgb & 0xFF),
            a);
    }

    internal static class EngineHost
    {
        private static readonly uint[] CrcTable = BuildCrcTable();
        private static bool _initialized;

        private static uint[] BuildCrcTable()
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++)
                    c = (c & 1) != 0 ? (0xEDB88320u ^ (c >> 1)) : (c >> 1);
                t[n] = c;
            }
            return t;
        }

        private static uint Crc32(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
        {
            uint c = 0xFFFFFFFFu;
            foreach (byte v in a) c = CrcTable[(c ^ v) & 0xFF] ^ (c >> 8);
            foreach (byte v in b) c = CrcTable[(c ^ v) & 0xFF] ^ (c >> 8);
            return c ^ 0xFFFFFFFFu;
        }

        private static void WriteBe32(Stream s, uint v)
        {
            s.WriteByte((byte)((v >> 24) & 0xFF));
            s.WriteByte((byte)((v >> 16) & 0xFF));
            s.WriteByte((byte)((v >> 8) & 0xFF));
            s.WriteByte((byte)(v & 0xFF));
        }

        private static void WriteChunk(Stream s, string type, byte[] data)
        {
            var tb = Encoding.ASCII.GetBytes(type);
            WriteBe32(s, (uint)data.Length);
            s.Write(tb, 0, 4);
            if (data.Length > 0) s.Write(data, 0, data.Length);
            WriteBe32(s, Crc32(tb, data));
        }

        /// <summary>
        /// Writes a clean 8-bit RGBA PNG containing strictly IHDR, IDAT, and IEND chunks (zero metadata).
        /// Expects straight (non-premultiplied) RGBA bytes.
        /// </summary>
        public static void WriteStraightRgbaPng(string path, int w, int h, byte[] straightRgba)
        {
            var parent = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);

            int stride = w * 4;
            var raw = new byte[h * (stride + 1)];
            for (int y = 0; y < h; y++)
            {
                int dr = y * (stride + 1);
                raw[dr] = 0;
                Buffer.BlockCopy(straightRgba, y * stride, raw, dr + 1, stride);
            }

            byte[] compressed;
            using (var ms = new MemoryStream())
            {
                using (var zs = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true))
                    zs.Write(raw, 0, raw.Length);
                compressed = ms.ToArray();
            }

            using var fs = File.Create(path);
            fs.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
            var ihdr = new byte[13];
            ihdr[0] = (byte)((w >> 24) & 0xFF);
            ihdr[1] = (byte)((w >> 16) & 0xFF);
            ihdr[2] = (byte)((w >> 8) & 0xFF);
            ihdr[3] = (byte)(w & 0xFF);
            ihdr[4] = (byte)((h >> 24) & 0xFF);
            ihdr[5] = (byte)((h >> 16) & 0xFF);
            ihdr[6] = (byte)((h >> 8) & 0xFF);
            ihdr[7] = (byte)(h & 0xFF);
            ihdr[8] = 8;
            ihdr[9] = 6;
            WriteChunk(fs, "IHDR", ihdr);
            WriteChunk(fs, "IDAT", compressed);
            WriteChunk(fs, "IEND", Array.Empty<byte>());
        }

        /// <summary>
        /// Converts Skia premultiplied RGBA8888 pixels to straight RGBA and writes a clean PNG.
        /// </summary>
        public static void WritePremulRgbaPng(string path, int w, int h, byte[] premul)
        {
            var straight = new byte[w * h * 4];
            int count = w * h;
            for (int i = 0; i < count; i++)
            {
                int off = i * 4;
                byte a = premul[off + 3];
                if (a == 0)
                {
                    straight[off] = straight[off + 1] = straight[off + 2] = straight[off + 3] = 0;
                }
                else if (a == 255)
                {
                    straight[off] = premul[off];
                    straight[off + 1] = premul[off + 1];
                    straight[off + 2] = premul[off + 2];
                    straight[off + 3] = 255;
                }
                else
                {
                    int r = (premul[off] * 255 + (a >> 1)) / a;
                    int g = (premul[off + 1] * 255 + (a >> 1)) / a;
                    int b = (premul[off + 2] * 255 + (a >> 1)) / a;
                    straight[off] = (byte)(r > 255 ? 255 : r);
                    straight[off + 1] = (byte)(g > 255 ? 255 : g);
                    straight[off + 2] = (byte)(b > 255 ? 255 : b);
                    straight[off + 3] = a;
                }
            }
            WriteStraightRgbaPng(path, w, h, straight);
        }

        public static void Init(string libPath, string icuPath, string fontsDir)
        {
            if (_initialized) return;
            var fullLib = System.IO.Path.GetFullPath(libPath);
            if (!File.Exists(fullLib))
                throw new FileNotFoundException($"Milestro native library not found: {fullLib}");
            if (!File.Exists(icuPath))
                throw new FileNotFoundException($"ICU data file not found: {icuPath}");
            if (!Directory.Exists(fontsDir))
                throw new DirectoryNotFoundException($"Font directory not found: {fontsDir}");

            NativeLibrary.SetDllImportResolver(typeof(BindingC).Assembly, (name, _, _) =>
            {
                if (name == "libMilestro" || name == "Milestro")
                    return NativeLibrary.Load(fullLib);
                return IntPtr.Zero;
            });

            Icu.LoadIcuFronMemory(File.ReadAllBytes(icuPath));

            foreach (var fp in Directory.GetFiles(fontsDir).OrderBy(p => p, StringComparer.Ordinal))
            {
                if (fp.EndsWith(".LICENSE.txt", StringComparison.OrdinalIgnoreCase)) continue;
                FontRegistry.RegisterFontFromMemory(File.ReadAllBytes(fp), System.IO.Path.GetFileName(fp));
            }

            var ffCfg = MilestroConfiguration.Configuration.FontFamily;
            ffCfg.SetKeywordMapping("system-ui", new[] { "Source Han Sans VF", "LXGW WenKai", "Liberation Sans", "Noto Color Emoji" });
            ffCfg.SetKeywordMapping("sans-serif", new[] { "Source Han Sans VF", "LXGW WenKai", "Liberation Sans", "Noto Color Emoji" });
            ffCfg.SetKeywordMapping("serif", new[] { "LXGW WenKai", "Source Han Sans VF", "Noto Color Emoji" });
            ffCfg.SetKeywordMapping("monospace", new[] { "Fira Code", "Source Han Sans VF" });
            _initialized = true;
        }

        public static Paragraph BuildParagraph(
            string xml,
            string locale,
            float fontSize,
            string fontFamiliesCsv,
            Color baseColor,
            int weight = 400,
            float lineHeight = 1.45f,
            float maxWidth = 1000f,
            TextDirection direction = TextDirection.Ltr,
            TextAlign? textAlign = null,
            float letterSpacing = 0f,
            bool autospace = true)
        {
            var families = fontFamiliesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var parser = new XmlRichTextParser();
            var tSettings = new TextStyleSettings
            {
                size = fontSize,
                fontFamilies = families,
                textColor = baseColor,
                locale = locale,
                weight = weight,
                lineHeight = lineHeight,
                letterSpacing = letterSpacing,
            };
            var pSettings = new ParagraphStyleSettings
            {
                writingMode = WritingMode.HorizontalTb,
                textDirection = direction,
                textAlign = textAlign ?? (direction == TextDirection.Rtl ? TextAlign.Right : TextAlign.Left),
                textAutospace = autospace ? TextAutospace.Normal : TextAutospace.NoAutospace,
                paragraphSpacing = 0f,
            };
            var issues = new List<string>();
            var ctx = new RichTextParseContext(allowViewportBlockMargins: false, issues: issues, locale: locale);
            var payload = parser.Parse(xml, ctx);
            using var pStyle = pSettings.ToParagraphStyle(false);
            using var tStyle = tSettings.ToTextStyle();
            var paragraphs = payload.ToParagraphs(pStyle, tStyle);
            if (paragraphs.Count == 0)
                throw new InvalidOperationException($"XML produced 0 paragraphs: {xml}");
            var p = paragraphs[0];
            for (int i = 1; i < paragraphs.Count; i++) paragraphs[i].Dispose();
            p.Layout(maxWidth);
            return p;
        }

        public static unsafe byte[] PaintParagraphBuffer(
            int w,
            int h,
            Paragraph para,
            float x,
            float y,
            float? revealedGraphemes = null,
            float fadeGraphemes = 2.5f,
            float fadeOffsetY = 6f)
        {
            var pixels = new byte[w * h * 4];
            fixed (byte* pBuf = pixels)
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaCanvasCreateWithMemory(out var canvasPtr, w, h, pBuf, 0, 1));
                try
                {
                    if (revealedGraphemes.HasValue)
                    {
                        ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphPaintRevealed(
                            para.NativePtr, canvasPtr, x, y, revealedGraphemes.Value, fadeGraphemes, fadeOffsetY));
                    }
                    else
                    {
                        ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphPaint(para.NativePtr, canvasPtr, x, y));
                    }
                }
                finally
                {
                    ExitCodeUtil.ThrowIfFailed(BindingC.SkiaCanvasDestroy(out canvasPtr));
                }
            }
            return pixels;
        }

        /// <summary>
        /// Renders a multi-block XML document (horizontal or vertical-rl/vertical-lr) using Milestro's
        /// exact Unity TextBlock block-stacking and vertical column layout algorithms.
        /// </summary>
        public static unsafe (int Width, int Height, byte[] Rgba) RenderXmlDocument(
            string xml,
            WritingMode writingMode,
            string locale,
            int width,
            int height,
            float fontSize,
            string bgHex,
            string fontFamiliesCsv,
            int pad,
            float lineHeight = 0f)
        {
            var families = fontFamiliesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var parser = new XmlRichTextParser();
            var tSettings = new TextStyleSettings
            {
                size = fontSize,
                fontFamilies = families,
                textColor = Color.white,
                locale = locale,
                lineHeight = lineHeight,
            };
            var pSettings = new ParagraphStyleSettings
            {
                writingMode = writingMode,
                paragraphSpacing = 8f,
            };

            var issues = new List<string>();
            var parseCtx = new RichTextParseContext(allowViewportBlockMargins: false, issues: issues, locale: locale);
            var payload = parser.Parse(xml, parseCtx);

            using var pStyle = pSettings.ToParagraphStyle(false);
            using var tStyle = tSettings.ToTextStyle();
            var paragraphs = payload.ToParagraphs(pStyle, tStyle);
            var blocks = payload.Blocks;

            ColorUtility.TryParseHtmlString(bgHex, out var bgColor);
            Color32 bg32 = bgColor;

            int finalW = width;
            int finalH = height;
            var drawOffsets = new Vector2[paragraphs.Count];

            if (writingMode == WritingMode.HorizontalTb)
            {
                float availW = width - pad * 2;
                var heights = new List<float>(paragraphs.Count);
                var tops = new List<float>(paragraphs.Count);
                var bottoms = new List<float>(paragraphs.Count);
                var lefts = new List<float>(paragraphs.Count);
                var mCtx = new MarginResolveContext(availW, height > 0 ? height : 800, fontSize);
                for (int i = 0; i < paragraphs.Count; i++)
                {
                    float mTop = blocks[i].Style.MarginTop.Resolve(mCtx, MarginAxis.Vertical);
                    float mBottom = blocks[i].Style.MarginBottom.Resolve(mCtx, MarginAxis.Vertical);
                    float mLeft = blocks[i].Style.MarginLeft.Resolve(mCtx, MarginAxis.Horizontal);
                    float mRight = blocks[i].Style.MarginRight.Resolve(mCtx, MarginAxis.Horizontal);
                    float bw = MathF.Max(1f, availW - mLeft - mRight);
                    paragraphs[i].Layout(bw);
                    heights.Add(MathF.Max(0f, paragraphs[i].Height));
                    tops.Add(mTop);
                    bottoms.Add(mBottom);
                    lefts.Add(mLeft);
                }
                var blockTops = new List<float>(paragraphs.Count);
                float totalH = TextBlockBlockStack.Layout(heights, tops, bottoms, pSettings.paragraphSpacing, blockTops);
                if (finalH <= 0) finalH = (int)MathF.Ceiling(totalH + pad * 2);
                for (int i = 0; i < paragraphs.Count; i++)
                    drawOffsets[i] = new Vector2(pad + lefts[i], pad + blockTops[i]);
            }
            else
            {
                float availH = height - pad * 2;
                var mCtx = new MarginResolveContext(width > 0 ? width : 1200, availH, fontSize);
                var inlineMargins = new Vector2[paragraphs.Count];
                var blockMargins = new Vector2[paragraphs.Count];
                for (int i = 0; i < paragraphs.Count; i++)
                {
                    float mTop = blocks[i].Style.MarginTop.Resolve(mCtx, MarginAxis.Vertical);
                    float mBottom = blocks[i].Style.MarginBottom.Resolve(mCtx, MarginAxis.Vertical);
                    float mRight = blocks[i].Style.MarginRight.Resolve(mCtx, MarginAxis.Horizontal);
                    float mLeft = blocks[i].Style.MarginLeft.Resolve(mCtx, MarginAxis.Horizontal);
                    inlineMargins[i] = new Vector2(mTop, mBottom);
                    blockMargins[i] = new Vector2(mRight, mLeft);
                }
                var vLayout = TextBlockVerticalBlockLayout.Layout(
                    paragraphs, availH, pSettings.paragraphSpacing, inlineMargins, blockMargins);
                float contentW = MathF.Max(vLayout.PhysicalSize.x, vLayout.ContentBounds.width);
                if (finalW <= 0) finalW = (int)MathF.Ceiling(contentW + pad * 2);
                float shiftX = writingMode == WritingMode.VerticalRl
                    ? finalW - pad - vLayout.PhysicalSize.x
                    : pad;
                for (int i = 0; i < paragraphs.Count; i++)
                    drawOffsets[i] = new Vector2(shiftX + vLayout.FrameOffsets[i].x, pad + vLayout.FrameOffsets[i].y);
            }

            var pixels = new byte[finalW * finalH * 4];
            for (int i = 0; i < finalW * finalH; i++)
            {
                pixels[i * 4 + 0] = bg32.r;
                pixels[i * 4 + 1] = bg32.g;
                pixels[i * 4 + 2] = bg32.b;
                pixels[i * 4 + 3] = bg32.a;
            }

            fixed (byte* pBuf = pixels)
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaCanvasCreateWithMemory(out var canvasPtr, finalW, finalH, pBuf, 0, 0));
                try
                {
                    for (int i = 0; i < paragraphs.Count; i++)
                    {
                        ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutParagraphPaint(
                            paragraphs[i].NativePtr, canvasPtr, drawOffsets[i].x, drawOffsets[i].y));
                    }
                }
                finally
                {
                    ExitCodeUtil.ThrowIfFailed(BindingC.SkiaCanvasDestroy(out canvasPtr));
                }
            }

            foreach (var p in paragraphs) p.Dispose();
            return (finalW, finalH, pixels);
        }
    }

    internal sealed class Surface
    {
        public readonly int Width;
        public readonly int Height;
        public readonly byte[] Rgba;

        public Surface(int width, int height, Rgba fill)
        {
            Width = width;
            Height = height;
            Rgba = new byte[width * height * 4];
            for (int i = 0; i < width * height; i++)
            {
                int off = i * 4;
                Rgba[off] = fill.R;
                Rgba[off + 1] = fill.G;
                Rgba[off + 2] = fill.B;
                Rgba[off + 3] = 255;
            }
        }

        public void BlendPixel(int x, int y, byte r, byte g, byte b, float alpha)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height || alpha <= 0f) return;
            if (alpha > 1f) alpha = 1f;
            int idx = (y * Width + x) * 4;
            float inv = 1f - alpha;
            Rgba[idx] = (byte)MathF.Round(r * alpha + Rgba[idx] * inv);
            Rgba[idx + 1] = (byte)MathF.Round(g * alpha + Rgba[idx + 1] * inv);
            Rgba[idx + 2] = (byte)MathF.Round(b * alpha + Rgba[idx + 2] * inv);
            Rgba[idx + 3] = 255;
        }

        public void FillRect(int x0, int y0, int x1, int y1, Rgba c)
        {
            float a = c.A / 255f;
            for (int y = Math.Max(0, y0); y < Math.Min(Height, y1); y++)
                for (int x = Math.Max(0, x0); x < Math.Min(Width, x1); x++)
                    BlendPixel(x, y, c.R, c.G, c.B, a);
        }

        public void StrokeRect(int x0, int y0, int x1, int y1, Rgba c, int thick = 1)
        {
            FillRect(x0, y0, x1, y0 + thick, c);
            FillRect(x0, y1 - thick, x1, y1, c);
            FillRect(x0, y0, x0 + thick, y1, c);
            FillRect(x1 - thick, y0, x1, y1, c);
        }

        public void VLineDashed(int x, int y0, int y1, Rgba c, int dash = 4, int gap = 3)
        {
            float a = c.A / 255f;
            int y = y0;
            while (y < y1)
            {
                for (int dy = 0; dy < Math.Min(dash, y1 - y); dy++)
                    BlendPixel(x, y + dy, c.R, c.G, c.B, a);
                y += dash + gap;
            }
        }

        private static float SdfRoundedBox(float px, float py, float cx, float cy, float hx, float hy, float r)
        {
            float qx = MathF.Abs(px - cx) - hx + r;
            float qy = MathF.Abs(py - cy) - hy + r;
            return MathF.Min(MathF.Max(qx, qy), 0f) +
                   MathF.Sqrt(MathF.Max(qx, 0f) * MathF.Max(qx, 0f) + MathF.Max(qy, 0f) * MathF.Max(qy, 0f)) - r;
        }

        public void FillRoundedRect(
            float x0, float y0, float x1, float y1, float radius,
            Rgba fill, Rgba? border = null, float borderW = 0f)
        {
            float cx = (x0 + x1) * 0.5f;
            float cy = (y0 + y1) * 0.5f;
            float hx = (x1 - x0) * 0.5f;
            float hy = (y1 - y0) * 0.5f;
            int minX = Math.Max(0, (int)MathF.Floor(x0 - 2));
            int maxX = Math.Min(Width - 1, (int)MathF.Ceiling(x1 + 2));
            int minY = Math.Max(0, (int)MathF.Floor(y0 - 2));
            int maxY = Math.Min(Height - 1, (int)MathF.Ceiling(y1 + 2));
            float fillA = fill.A / 255f;

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float d = SdfRoundedBox(x + 0.5f, y + 0.5f, cx, cy, hx, hy, radius);
                    float outerCov = Math.Clamp(0.5f - d, 0f, 1f);
                    if (outerCov <= 0f) continue;

                    if (fillA > 0f)
                        BlendPixel(x, y, fill.R, fill.G, fill.B, outerCov * fillA);

                    if (border.HasValue && borderW > 0f && border.Value.A > 0)
                    {
                        float innerCov = Math.Clamp(0.5f - (d + borderW), 0f, 1f);
                        float ringCov = Math.Clamp(outerCov - innerCov, 0f, 1f);
                        if (ringCov > 0f)
                        {
                            var bd = border.Value;
                            BlendPixel(x, y, bd.R, bd.G, bd.B, ringCov * (bd.A / 255f));
                        }
                    }
                }
            }
        }

        public void CompositeParagraph(Paragraph para, float x, float y)
        {
            var premul = EngineHost.PaintParagraphBuffer(Width, Height, para, x, y);
            int n = Width * Height;
            for (int i = 0; i < n; i++)
            {
                int off = i * 4;
                byte sa = premul[off + 3];
                if (sa == 0) continue;
                if (sa == 255)
                {
                    Rgba[off] = premul[off];
                    Rgba[off + 1] = premul[off + 1];
                    Rgba[off + 2] = premul[off + 2];
                    Rgba[off + 3] = 255;
                    continue;
                }
                float inv = 1f - sa / 255f;
                int r = (int)MathF.Round(premul[off] + Rgba[off] * inv);
                int g = (int)MathF.Round(premul[off + 1] + Rgba[off + 1] * inv);
                int b = (int)MathF.Round(premul[off + 2] + Rgba[off + 2] * inv);
                Rgba[off] = (byte)(r > 255 ? 255 : r);
                Rgba[off + 1] = (byte)(g > 255 ? 255 : g);
                Rgba[off + 2] = (byte)(b > 255 ? 255 : b);
                Rgba[off + 3] = 255;
            }
        }
    }

    /// <summary>
    /// Premultiplied-alpha floating-point drawing surface supporting true Porter-Duff SrcOver
    /// compositing on a transparent canvas without dark/light fringe artifacts.
    /// </summary>
    internal sealed class PremulSurface
    {
        public readonly int Width;
        public readonly int Height;
        private readonly float[] _pr;
        private readonly float[] _pg;
        private readonly float[] _pb;
        private readonly float[] _pa;

        public PremulSurface(int width, int height)
        {
            Width = width;
            Height = height;
            int n = width * height;
            _pr = new float[n];
            _pg = new float[n];
            _pb = new float[n];
            _pa = new float[n];
        }

        public void BlendPixel(int x, int y, byte r, byte g, byte b, float alpha)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height || alpha <= 0f) return;
            if (alpha > 1f) alpha = 1f;
            int idx = y * Width + x;
            float inv = 1f - alpha;
            _pr[idx] = (r / 255f) * alpha + _pr[idx] * inv;
            _pg[idx] = (g / 255f) * alpha + _pg[idx] * inv;
            _pb[idx] = (b / 255f) * alpha + _pb[idx] * inv;
            _pa[idx] = alpha + _pa[idx] * inv;
        }

        public void FillRect(int x0, int y0, int x1, int y1, Rgba c)
        {
            float a = c.A / 255f;
            for (int y = Math.Max(0, y0); y < Math.Min(Height, y1); y++)
                for (int x = Math.Max(0, x0); x < Math.Min(Width, x1); x++)
                    BlendPixel(x, y, c.R, c.G, c.B, a);
        }

        private static float SdfRoundedBox(float px, float py, float cx, float cy, float hx, float hy, float r)
        {
            float qx = MathF.Abs(px - cx) - hx + r;
            float qy = MathF.Abs(py - cy) - hy + r;
            return MathF.Min(MathF.Max(qx, qy), 0f) +
                   MathF.Sqrt(MathF.Max(qx, 0f) * MathF.Max(qx, 0f) + MathF.Max(qy, 0f) * MathF.Max(qy, 0f)) - r;
        }

        public void FillRoundedRect(
            float x0, float y0, float x1, float y1, float radius,
            Rgba fill, Rgba? border = null, float borderW = 0f,
            int? clipY0 = null, int? clipY1 = null)
        {
            float cx = (x0 + x1) * 0.5f;
            float cy = (y0 + y1) * 0.5f;
            float hx = (x1 - x0) * 0.5f;
            float hy = (y1 - y0) * 0.5f;
            int minX = Math.Max(0, (int)MathF.Floor(x0 - 2));
            int maxX = Math.Min(Width - 1, (int)MathF.Ceiling(x1 + 2));
            int minY = Math.Max(clipY0 ?? 0, (int)MathF.Floor(y0 - 2));
            int maxY = Math.Min((clipY1 ?? Height) - 1, (int)MathF.Ceiling(y1 + 2));
            float fillA = fill.A / 255f;

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float d = SdfRoundedBox(x + 0.5f, y + 0.5f, cx, cy, hx, hy, radius);
                    float outerCov = Math.Clamp(0.5f - d, 0f, 1f);
                    if (outerCov <= 0f) continue;

                    if (fillA > 0f)
                        BlendPixel(x, y, fill.R, fill.G, fill.B, outerCov * fillA);

                    if (border.HasValue && borderW > 0f && border.Value.A > 0)
                    {
                        float innerCov = Math.Clamp(0.5f - (d + borderW), 0f, 1f);
                        float ringCov = Math.Clamp(outerCov - innerCov, 0f, 1f);
                        if (ringCov > 0f)
                        {
                            var bd = border.Value;
                            BlendPixel(x, y, bd.R, bd.G, bd.B, ringCov * (bd.A / 255f));
                        }
                    }
                }
            }
        }

        public void CompositeParagraph(Paragraph para, float x, float y)
        {
            var premul = EngineHost.PaintParagraphBuffer(Width, Height, para, x, y);
            CompositePremulBuffer(premul);
        }

        public void CompositePremulBuffer(byte[] premul)
        {
            int n = Width * Height;
            for (int i = 0; i < n; i++)
            {
                int off = i * 4;
                byte saByte = premul[off + 3];
                if (saByte == 0) continue;
                float sa = saByte / 255f;
                float inv = 1f - sa;
                _pr[i] = (premul[off] / 255f) + _pr[i] * inv;
                _pg[i] = (premul[off + 1] / 255f) + _pg[i] * inv;
                _pb[i] = (premul[off + 2] / 255f) + _pb[i] * inv;
                _pa[i] = sa + _pa[i] * inv;
            }
        }

        public void FillCircle(float cx, float cy, float radius, Rgba c)
        {
            float a = c.A / 255f;
            if (a <= 0f) return;
            int minX = Math.Max(0, (int)MathF.Floor(cx - radius - 2));
            int maxX = Math.Min(Width - 1, (int)MathF.Ceiling(cx + radius + 2));
            int minY = Math.Max(0, (int)MathF.Floor(cy - radius - 2));
            int maxY = Math.Min(Height - 1, (int)MathF.Ceiling(cy + radius + 2));
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = (x + 0.5f) - cx;
                    float dy = (y + 0.5f) - cy;
                    float d = MathF.Sqrt(dx * dx + dy * dy) - radius;
                    float cov = Math.Clamp(0.5f - d, 0f, 1f);
                    if (cov > 0f) BlendPixel(x, y, c.R, c.G, c.B, cov * a);
                }
            }
        }

        public void DrawPolyline(ReadOnlySpan<(float x, float y)> pts, float width, Rgba c)
        {
            float a = c.A / 255f;
            if (a <= 0f || width <= 0f || pts.Length < 2) return;
            float halfW = width * 0.5f;
            float minXf = float.MaxValue, maxXf = float.MinValue;
            float minYf = float.MaxValue, maxYf = float.MinValue;
            for (int i = 0; i < pts.Length; i++)
            {
                minXf = MathF.Min(minXf, pts[i].x);
                maxXf = MathF.Max(maxXf, pts[i].x);
                minYf = MathF.Min(minYf, pts[i].y);
                maxYf = MathF.Max(maxYf, pts[i].y);
            }
            int minX = Math.Max(0, (int)MathF.Floor(minXf - halfW - 2));
            int maxX = Math.Min(Width - 1, (int)MathF.Ceiling(maxXf + halfW + 2));
            int minY = Math.Max(0, (int)MathF.Floor(minYf - halfW - 2));
            int maxY = Math.Min(Height - 1, (int)MathF.Ceiling(maxYf + halfW + 2));

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float bestD = float.MaxValue;
                    for (int i = 0; i + 1 < pts.Length; i++)
                    {
                        float x0 = pts[i].x, y0 = pts[i].y;
                        float vx = pts[i + 1].x - x0, vy = pts[i + 1].y - y0;
                        float lenSq = vx * vx + vy * vy;
                        float px = (x + 0.5f) - x0;
                        float py = (y + 0.5f) - y0;
                        float t = lenSq > 1e-6f ? Math.Clamp((px * vx + py * vy) / lenSq, 0f, 1f) : 0f;
                        float dx = px - t * vx;
                        float dy = py - t * vy;
                        float d = MathF.Sqrt(dx * dx + dy * dy);
                        if (d < bestD) bestD = d;
                    }
                    float cov = Math.Clamp(0.5f - (bestD - halfW), 0f, 1f);
                    if (cov > 0f) BlendPixel(x, y, c.R, c.G, c.B, cov * a);
                }
            }
        }

        public byte[] ToStraightRgba()
        {
            int n = Width * Height;
            var straight = new byte[n * 4];
            for (int i = 0; i < n; i++)
            {
                float a = _pa[i];
                if (a <= 1e-6f) continue;
                int off = i * 4;
                float clampedA = Math.Clamp(a, 0f, 1f);
                straight[off] = (byte)Math.Clamp((int)MathF.Round((_pr[i] / a) * 255f), 0, 255);
                straight[off + 1] = (byte)Math.Clamp((int)MathF.Round((_pg[i] / a) * 255f), 0, 255);
                straight[off + 2] = (byte)Math.Clamp((int)MathF.Round((_pb[i] / a) * 255f), 0, 255);
                straight[off + 3] = (byte)Math.Clamp((int)MathF.Round(clampedA * 255f), 0, 255);
            }
            return straight;
        }
    }
}
