// Native static showcase preview generators driven directly by Milestro's XmlRichTextParser,
// TextBlockBlockStack, and TextBlockVerticalBlockLayout:
//   - preview-opentype-diff.png / preview-opentype-diff-zh.png
//   - preview-ruby.png / preview-ruby-zh.png
//   - preview-horizontal.png / preview-horizontal-zh.png
//   - preview-vertical-rl-ja.png / preview-vertical-rl-zh-hant.png
//   - arbitrary XML file rendering via RenderXmlFile(...)
//
// Literary text provenance (vertical previews):
//   - preview-vertical-rl-ja.png: Kenji Miyazawa (1896-1933), "Night on the Galactic Railroad"
//     (銀河鉄道の夜, Chapter 9, Aozora Bunko public-domain text).
//   - preview-vertical-rl-zh-hant.png: Zhang Dai (1597-c. 1689), "Dream Reminiscences of Tao-an"
//     (陶庵夢憶, Vol. 3, 湖心亭看雪, Ming Dynasty public-domain text).

#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Milestro.Model;
using Milestro.Skia.TextLayout;
using UnityEngine;

namespace MilestroDocsPreview
{
    internal static class ShowcaseRenderer
    {
        private static readonly Rgba Bg = Rgba.Hex(0x0F172A);
        private static readonly Rgba CardBg = Rgba.Hex(0x141F38);
        private static readonly Rgba Border = Rgba.Hex(0x334155);

        private const string AllFams = "Source Han Sans VF,LXGW WenKai,Liberation Sans,Noto Color Emoji,Fira Code";
        private const string SansFams = "Source Han Sans VF,LXGW WenKai,Liberation Sans";
        private const string KaiFams = "LXGW WenKai,Source Han Sans VF,Liberation Sans,Noto Color Emoji,Fira Code";

        private static (int minX, int maxX, int minY, int maxY) MeasureInk(Paragraph p, int w, int h)
        {
            var premul = EngineHost.PaintParagraphBuffer(w, h, p, 0f, 0f);
            int minX = w, maxX = -1, minY = h, maxY = -1;
            for (int y = 0; y < h; y++)
            {
                int row = y * w * 4;
                for (int x = 0; x < w; x++)
                {
                    if (premul[row + x * 4 + 3] > 10)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }
            return (minX, maxX, minY, maxY);
        }

        private static void RenderOpenTypeCard(string outPath, bool isZh)
        {
            string loc = isZh ? "zh-Hans" : "en-US";
            const int W = 1000, H = 395;
            var c = new Surface(W, H, Bg);

            string title = isZh ? "Milestro 横排 OpenType 特性前后对照" : "Milestro Horizontal OpenType Before / After";
            string sub = isZh
                ? "Milestro 原生 Skia + ICU 引擎实渲 · 同一段原文，按字体支持的 OpenType 规则局部开关效果"
                : "Rendered by Milestro native Skia + ICU · toggle font-provided OpenType rules on the same text";

            using (var pTitle = EngineHost.BuildParagraph($"<p><span style=\"color: #7DD3FC; font-weight: 700\">{title}</span></p>", loc, 28f, SansFams, Color.white, 700, 1.25f, 940f))
            using (var pSub = EngineHost.BuildParagraph($"<p><span style=\"color: #94A3B8\">{sub}</span></p>", loc, 16f, SansFams, Color.white, 400, 1.3f, 940f))
            {
                c.CompositeParagraph(pTitle, 30f, 20f);
                c.CompositeParagraph(pSub, 30f, 60f);
            }

            const int py0 = 106, py1 = 372, p1x0 = 30, p1x1 = 505, p2x0 = 525, p2x1 = 970;
            c.FillRect(p1x0, py0, p1x1, py1, CardBg);
            c.StrokeRect(p1x0, py0, p1x1, py1, Border, 1);
            c.FillRect(p2x0, py0, p2x1, py1, CardBg);
            c.StrokeRect(p2x0, py0, p2x1, py1, Border, 1);

            // Panel 1: chws (Source Han Sans VF)
            string p1h = isZh ? "01 · 相邻全角标点挤压（chws）" : "01 · CJK Punctuation Compression (chws)";
            string p1s = isZh ? "Source Han Sans VF v2.004 · Milestro 默认开启" : "Source Han Sans VF v2.004 · Enabled by default";
            using (var ph = EngineHost.BuildParagraph($"<p><span style=\"color: #E2E8F0; font-weight: 600\">{p1h}</span></p>", loc, 19f, SansFams, Color.white, 600, 1.25f, 440f))
            using (var ps = EngineHost.BuildParagraph($"<p><span style=\"color: #94A3B8\">{p1s}</span></p>", loc, 15f, SansFams, Color.white, 400, 1.25f, 440f))
            {
                c.CompositeParagraph(ph, p1x0 + 20f, py0 + 16f);
                c.CompositeParagraph(ps, p1x0 + 20f, py0 + 44f);
            }

            using var chws0 = EngineHost.BuildParagraph("<p><span style=\"font-feature-settings: 'chws' 0\">「真的？」他说。</span></p>", "zh-Hans", 38f, SansFams, Color.white, 400, 1.25f, 430f);
            using var chws1 = EngineHost.BuildParagraph("<p><span style=\"font-feature-settings: 'chws' 1\">「真的？」他说。</span></p>", "zh-Hans", 38f, SansFams, Color.white, 400, 1.25f, 430f);
            using var pre = EngineHost.BuildParagraph("<p><span style=\"font-feature-settings: 'chws' 0\">「真的</span></p>", "zh-Hans", 38f, SansFams, Color.white, 400, 1.25f, 430f);
            using var q0 = EngineHost.BuildParagraph("<p><span style=\"font-feature-settings: 'chws' 0\">「真的？</span></p>", "zh-Hans", 38f, SansFams, Color.white, 400, 1.25f, 430f);
            using var qb0 = EngineHost.BuildParagraph("<p><span style=\"font-feature-settings: 'chws' 0\">「真的？」</span></p>", "zh-Hans", 38f, SansFams, Color.white, 400, 1.25f, 430f);
            using var qb1 = EngineHost.BuildParagraph("<p><span style=\"font-feature-settings: 'chws' 1\">「真的？」</span></p>", "zh-Hans", 38f, SansFams, Color.white, 400, 1.25f, 430f);

            int sh0 = (int)MathF.Ceiling(chws0.Height);
            int sh1 = (int)MathF.Ceiling(chws1.Height);
            var b0 = MeasureInk(chws0, 430, sh0 + 4);
            var b1 = MeasureInk(chws1, 430, sh1 + 4);
            int qStart = MeasureInk(pre, 430, sh0 + 4).maxX + 2;
            int qEnd0 = MeasureInk(q0, 430, sh0 + 4).maxX;
            int bEnd0 = MeasureInk(qb0, 430, sh0 + 4).maxX;
            int bEnd1 = MeasureInk(qb1, 430, sh1 + 4).maxX;

            int sx = p1x0 + 22;
            int y0 = py0 + 82;
            int y1 = py0 + 162;

            c.FillRect(sx + qEnd0 + 2, y0 + 24, sx + bEnd0 - 10, y0 + 24 + sh0 - 4, new Rgba(245, 158, 11, 55));
            c.StrokeRect(sx + qStart, y0 + 22, sx + bEnd0 + 4, y0 + 24 + sh0, new Rgba(245, 158, 11, 145), 1);
            c.FillRect(sx + qStart, y1 + 22, sx + bEnd1 + 4, y1 + 24 + sh1, new Rgba(56, 189, 248, 35));
            c.StrokeRect(sx + qStart, y1 + 22, sx + bEnd1 + 4, y1 + 24 + sh1, new Rgba(56, 189, 248, 175), 1);
            c.VLineDashed(sx + b1.maxX + 2, y0 + 24, y1 + 24 + sh1, new Rgba(56, 189, 248, 130));
            c.VLineDashed(sx + b0.maxX + 2, y0 + 24, y1 + 24 + sh1, new Rgba(245, 158, 11, 115));

            string l0Txt = isZh ? "关闭（'chws' 0）" : "Off ('chws' 0)";
            string l1Txt = isZh ? "默认开启（'chws' 1）" : "Default on ('chws' 1)";
            using (var l0 = EngineHost.BuildParagraph($"<p><span style=\"color: #FBBF24; font-weight: 600\">{l0Txt}</span></p>", loc, 15f, SansFams, Color.white, 600, 1.2f, 240f))
            using (var l1 = EngineHost.BuildParagraph($"<p><span style=\"color: #38BDF8; font-weight: 600\">{l1Txt}</span></p>", loc, 15f, SansFams, Color.white, 600, 1.2f, 240f))
            {
                c.CompositeParagraph(l0, sx, y0);
                c.CompositeParagraph(chws0, sx, y0 + 22);
                c.CompositeParagraph(l1, sx, y1);
                c.CompositeParagraph(chws1, sx, y1 + 22);
            }

            string fn1 = isZh ? "相邻标点自动收紧，消除多余半字空白" : "Adjacent full-width marks tighten automatically";
            using (var pFn1 = EngineHost.BuildParagraph($"<p><span style=\"color: #94A3B8\">{fn1}</span></p>", loc, 14f, SansFams, Color.white, 400, 1.2f, 430f))
                c.CompositeParagraph(pFn1, sx, py1 - 28);

            // Panel 2: frac (LXGW WenKai)
            string p2h = isZh ? "02 · 局部斜线分数（frac）" : "02 · Diagonal Fractions (frac)";
            string p2s = isZh ? "LXGW WenKai v1.530 · 默认关闭，按需开启" : "LXGW WenKai v1.530 · Off by default, per span";
            using (var ph2 = EngineHost.BuildParagraph($"<p><span style=\"color: #E2E8F0; font-weight: 600\">{p2h}</span></p>", loc, 19f, SansFams, Color.white, 600, 1.25f, 405f))
            using (var ps2 = EngineHost.BuildParagraph($"<p><span style=\"color: #94A3B8\">{p2s}</span></p>", loc, 15f, SansFams, Color.white, 400, 1.25f, 405f))
            {
                c.CompositeParagraph(ph2, p2x0 + 20f, py0 + 16f);
                c.CompositeParagraph(ps2, p2x0 + 20f, py0 + 44f);
            }

            const string specFrac = "HP 1/2 · MP 3/4 · 5/8";
            using var fr0 = EngineHost.BuildParagraph($"<p><span style=\"font-feature-settings: 'frac' 0\">{specFrac}</span></p>", "en-US", 34f, KaiFams, Color.white, 400, 1.25f, 405f);
            using var fr1 = EngineHost.BuildParagraph($"<p><span style=\"font-feature-settings: 'frac' 1\">{specFrac}</span></p>", "en-US", 34f, KaiFams, Color.white, 400, 1.25f, 405f);
            int fh0 = (int)MathF.Ceiling(fr0.Height);
            int fh1 = (int)MathF.Ceiling(fr1.Height);

            int fx = p2x0 + 22;
            var pairs = new[] { ("HP ", "HP 1/2"), ("HP 1/2 · MP ", "HP 1/2 · MP 3/4"), ("HP 1/2 · MP 3/4 · ", "HP 1/2 · MP 3/4 · 5/8") };
            foreach (var (preS, fullS) in pairs)
            {
                using var pa0 = EngineHost.BuildParagraph($"<p><span style=\"font-feature-settings: 'frac' 0\">{preS}</span></p>", "en-US", 34f, KaiFams, Color.white, 400, 1.25f, 405f);
                using var pb0 = EngineHost.BuildParagraph($"<p><span style=\"font-feature-settings: 'frac' 0\">{fullS}</span></p>", "en-US", 34f, KaiFams, Color.white, 400, 1.25f, 405f);
                int x0 = MeasureInk(pa0, 405, fh0 + 4).maxX + 5;
                int x1 = MeasureInk(pb0, 405, fh0 + 4).maxX + 4;
                c.FillRect(fx + x0, y0 + 22, fx + x1, y0 + 24 + fh0, new Rgba(245, 158, 11, 35));
                c.StrokeRect(fx + x0, y0 + 22, fx + x1, y0 + 24 + fh0, new Rgba(245, 158, 11, 145), 1);

                using var pa1 = EngineHost.BuildParagraph($"<p><span style=\"font-feature-settings: 'frac' 1\">{preS}</span></p>", "en-US", 34f, KaiFams, Color.white, 400, 1.25f, 405f);
                using var pb1 = EngineHost.BuildParagraph($"<p><span style=\"font-feature-settings: 'frac' 1\">{fullS}</span></p>", "en-US", 34f, KaiFams, Color.white, 400, 1.25f, 405f);
                int bx0 = MeasureInk(pa1, 405, fh1 + 4).maxX + 5;
                int bx1 = MeasureInk(pb1, 405, fh1 + 4).maxX + 4;
                c.FillRect(fx + bx0, y1 + 22, fx + bx1, y1 + 24 + fh1, new Rgba(56, 189, 248, 35));
                c.StrokeRect(fx + bx0, y1 + 22, fx + bx1, y1 + 24 + fh1, new Rgba(56, 189, 248, 175), 1);
            }

            string fl0Txt = isZh ? "默认关闭（'frac' 0）" : "Default off ('frac' 0)";
            string fl1Txt = isZh ? "局部开启（'frac' 1）" : "Enabled ('frac' 1)";
            using (var fl0 = EngineHost.BuildParagraph($"<p><span style=\"color: #FBBF24; font-weight: 600\">{fl0Txt}</span></p>", loc, 15f, SansFams, Color.white, 600, 1.2f, 240f))
            using (var fl1 = EngineHost.BuildParagraph($"<p><span style=\"color: #38BDF8; font-weight: 600\">{fl1Txt}</span></p>", loc, 15f, SansFams, Color.white, 600, 1.2f, 240f))
            {
                c.CompositeParagraph(fl0, fx, y0);
                c.CompositeParagraph(fr0, fx, y0 + 22);
                c.CompositeParagraph(fl1, fx, y1);
                c.CompositeParagraph(fr1, fx, y1 + 22);
            }

            string fn2 = isZh ? "仅在分数片段开启，避免误伤日期与版本号" : "Enable per span to avoid affecting dates/versions";
            using (var pFn2 = EngineHost.BuildParagraph($"<p><span style=\"color: #94A3B8\">{fn2}</span></p>", loc, 14f, SansFams, Color.white, 400, 1.2f, 405f))
                c.CompositeParagraph(pFn2, fx, py1 - 28);

            EngineHost.WriteStraightRgbaPng(outPath, W, H, c.Rgba);
            Console.WriteLine($"Wrote {outPath} ({W}x{H}, {new FileInfo(outPath).Length:N0} B)");
        }

        public static int RenderOpenTypeDiffs(string outDir)
        {
            RenderOpenTypeCard(System.IO.Path.Combine(outDir, "preview-opentype-diff.png"), isZh: false);
            RenderOpenTypeCard(System.IO.Path.Combine(outDir, "preview-opentype-diff-zh.png"), isZh: true);
            return 0;
        }

        public static int RenderRubyPreviews(string outDir)
        {
            const string rubyEn = """
                <font size="34">
                  <p style="margin-top: 6px; margin-bottom: 12px"><font color="#94a3b8" size="20">Basic:&#160;&#160;</font><ruby>漢字<rt>かんじ</rt></ruby><font color="#475569">&#160;&#160;&#160;|&#160;&#160;&#160;</font><font color="#94a3b8" size="20">Dual-side:&#160;&#160;</font><ruby>東京<rt>とうきょう</rt><rt><font color="#94a3b8">Tokyo</font></rt></ruby><font color="#475569">&#160;&#160;&#160;|&#160;&#160;&#160;</font><font color="#94a3b8" size="20">Styled &lt;rt&gt;:&#160;&#160;</font><ruby>漢字<rt><font color="#38bdf8"><b>かんじ</b></font></rt></ruby></p>
                </font>
                """;
            const string rubyZh = """
                <font size="34">
                  <p style="margin-top: 6px; margin-bottom: 12px"><font color="#94a3b8" size="20">基础：&#160;</font><ruby>汉字<rt>hàn zì</rt></ruby><font color="#475569">&#160;&#160;&#160;|&#160;&#160;&#160;</font><font color="#94a3b8" size="20">双侧：&#160;</font><ruby>上海<rt>shàng hǎi</rt><rt><font color="#94a3b8">Shanghai</font></rt></ruby><font color="#475569">&#160;&#160;&#160;|&#160;&#160;&#160;</font><font color="#94a3b8" size="20">带样式：&#160;</font><ruby>汉字<rt><font color="#38bdf8"><b>hàn zì</b></font></rt></ruby></p>
                </font>
                """;

            WriteDoc(System.IO.Path.Combine(outDir, "preview-ruby.png"), rubyEn, WritingMode.HorizontalTb, "ja", 665, 0, 34f, "#0f172a", SansFams, 28);
            WriteDoc(System.IO.Path.Combine(outDir, "preview-ruby-zh.png"), rubyZh, WritingMode.HorizontalTb, "zh-Hans", 590, 0, 34f, "#0f172a", SansFams, 28);
            return 0;
        }

        public static int RenderHorizontalPreviews(string outDir)
        {
            const string horizEn = """
                <font size="26">
                  <p style="margin-bottom: 14px"><font color="#7dd3fc" size="40"><b>Milestro Horizontal Rich Text Showcase</b></font></p>
                  <p style="margin-top: 8px; margin-bottom: 4px"><font color="#94a3b8" size="19" weight="600">01 · Multilingual &amp; Font Fallback</font></p>
                  <p style="margin-bottom: 10px"><font face="&quot;Google Sans&quot;, &quot;Source Han Sans VF&quot;, &quot;Noto Color Emoji&quot;, system-ui">Ordered fallback: Hello World · 你好世界 · 日本語 · 😀 🎉 🌈</font></p>
                  <p style="margin-top: 12px; margin-bottom: 4px"><font color="#94a3b8" size="19" weight="600">02 · Ruby &amp; Dual-Side Annotations</font></p>
                  <p style="margin-top: 6px; margin-bottom: 10px">Basic: <ruby>漢字<rt>かんじ</rt></ruby> / <ruby>Milestro<rt>mi-les-tro</rt></ruby> · Dual-side: <ruby>東京<rt>とうきょう</rt><rt><font color="#94a3b8">Tokyo</font></rt></ruby> / <ruby>漢字<rt>かんじ</rt><rt><font color="#38bdf8">Hanzi</font></rt></ruby></p>
                  <p style="margin-top: 6px; margin-bottom: 10px">Styled: <ruby><font color="#f59e0b"><b>漢字</b></font><rt>かんじ</rt></ruby> / <ruby>漢字<rt><font color="#38bdf8"><b>かん</b></font><font color="#fbbf24">じ</font></rt></ruby> · Position: <ruby style="ruby-position: over">東京<rt>とうきょう</rt></ruby> (above) / <ruby style="ruby-position: under">東京<rt>とうきょう</rt></ruby> (below)</p>
                  <p style="margin-top: 12px; margin-bottom: 4px"><font color="#94a3b8" size="19" weight="600">03 · Stroke, Glow &amp; Shadow</font></p>
                  <p style="margin-bottom: 8px"><span style="-webkit-text-stroke: 2px #ef4444">Red outline</span>&#160;·&#160;<span style="--milestro-text-stroke: 3px #0284c7">Thick blue outline</span>&#160;·&#160;<span style="text-shadow: 0px 0px 8px #38bdf8">Cyan glow</span></p>
                  <p style="margin-bottom: 10px"><span style="-webkit-text-stroke: 2px #0f172a; text-shadow: 0px 0px 8px #fbbf24">Outline &amp; golden glow</span>&#160;·&#160;<span style="text-shadow: 2px 3px 5px #000000">Soft shadow</span>&#160;·&#160;<span style="text-shadow: 2px 2px 4px #2563eb">Blue drop shadow</span></p>
                  <p style="margin-top: 12px; margin-bottom: 4px"><font color="#94a3b8" size="19" weight="600">04 · Text Decoration Styles</font></p>
                  <p style="margin-bottom: 8px"><span style="text-decoration: underline solid #38bdf8">Solid underline</span>&#160;·&#160;<span style="text-decoration: underline double #fbbf24">Double underline</span>&#160;·&#160;<span style="text-decoration: underline dotted #34d399">Dotted underline</span></p>
                  <p style="margin-bottom: 10px"><span style="text-decoration: underline dashed #a78bfa">Dashed underline</span>&#160;·&#160;<span style="text-decoration: underline wavy #f43f5e">Wavy underline</span>&#160;·&#160;<span style="text-decoration: overline solid #38bdf8">Overline</span></p>
                  <p style="margin-top: 12px; margin-bottom: 4px"><font color="#94a3b8" size="19" weight="600">05 · Variable Font Weights</font></p>
                  <p style="margin-bottom: 4px"><span face="&quot;Source Han Sans VF&quot;, sans-serif" style="font-variation-settings: 'wght' 250">Source Han Sans Light</span>&#160;·&#160;<span face="&quot;Source Han Sans VF&quot;, sans-serif" style="font-variation-settings: 'wght' 400">Regular</span>&#160;·&#160;<span face="&quot;Source Han Sans VF&quot;, sans-serif" style="font-variation-settings: 'wght' 600">SemiBold</span>&#160;·&#160;<span face="&quot;Source Han Sans VF&quot;, sans-serif" style="font-variation-settings: 'wght' 900">Heavy</span></p>
                </font>
                """;
            const string horizZh = """
                <font size="26">
                  <p style="margin-bottom: 14px"><font color="#7dd3fc" size="40"><b>Milestro 横排富文本展示</b></font></p>
                  <p style="margin-top: 8px; margin-bottom: 4px"><font color="#94a3b8" size="19" weight="600">01 · 多语言混排与字体回退</font></p>
                  <p style="margin-bottom: 10px"><font face="&quot;Google Sans&quot;, &quot;Source Han Sans VF&quot;, &quot;Noto Color Emoji&quot;, system-ui">按序回退：你好世界 · Hello World · 日本語 · 😀 🎉 🌈</font></p>
                  <p style="margin-top: 12px; margin-bottom: 4px"><font color="#94a3b8" size="19" weight="600">02 · 注音与双侧标注</font></p>
                  <p style="margin-top: 6px; margin-bottom: 10px">拼音：<ruby style="ruby-align: center">上<rt>shàng</rt></ruby><ruby style="ruby-align: center">海<rt>hǎi</rt></ruby>自来水来自海上 · 生僻字：<ruby style="ruby-align: center">饕<rt>tāo</rt></ruby><ruby style="ruby-align: center">餮<rt>tiè</rt></ruby> · 双侧：<ruby>汉字<rt>hàn zì</rt><rt><font color="#38bdf8">Hanzi</font></rt></ruby></p>
                  <p style="margin-top: 6px; margin-bottom: 10px">样式：<ruby style="ruby-align: center"><font color="#f59e0b"><b>长安</b></font><rt>cháng ān</rt></ruby> / <ruby>江南<rt><font color="#38bdf8"><b>jiāng</b></font>&#160;<font color="#fbbf24">nán</font></rt></ruby> · 位置：<ruby style="ruby-position: over">星河<rt>xīng hé</rt></ruby>（上） / <ruby style="ruby-position: under">星河<rt>xīng hé</rt></ruby>（下）</p>
                  <p style="margin-top: 12px; margin-bottom: 4px"><font color="#94a3b8" size="19" weight="600">03 · 描边、发光与阴影</font></p>
                  <p style="margin-bottom: 8px"><span style="-webkit-text-stroke: 2px #ef4444">红色描边</span>&#160;·&#160;<span style="--milestro-text-stroke: 3px #0284c7">蓝色粗描边</span>&#160;·&#160;<span style="text-shadow: 0px 0px 8px #38bdf8">青色外发光</span></p>
                  <p style="margin-bottom: 10px"><span style="-webkit-text-stroke: 2px #0f172a; text-shadow: 0px 0px 8px #fbbf24">描边与金色发光</span>&#160;·&#160;<span style="text-shadow: 2px 3px 5px #000000">柔和阴影</span>&#160;·&#160;<span style="text-shadow: 2px 2px 4px #2563eb">蓝色投影</span></p>
                  <p style="margin-top: 12px; margin-bottom: 4px"><font color="#94a3b8" size="19" weight="600">04 · 装饰线样式</font></p>
                  <p style="margin-bottom: 8px"><span style="text-decoration: underline solid #38bdf8">实线下划线</span>&#160;·&#160;<span style="text-decoration: underline double #fbbf24">双线下划线</span>&#160;·&#160;<span style="text-decoration: underline dotted #34d399">点状下划线</span></p>
                  <p style="margin-bottom: 10px"><span style="text-decoration: underline dashed #a78bfa">虚线下划线</span>&#160;·&#160;<span style="text-decoration: underline wavy #f43f5e">波浪下划线</span>&#160;·&#160;<span style="text-decoration: overline solid #38bdf8">上划线</span></p>
                  <p style="margin-top: 12px; margin-bottom: 4px"><font color="#94a3b8" size="19" weight="600">05 · 可变字体字重</font></p>
                  <p style="margin-bottom: 4px"><span face="&quot;Source Han Sans VF&quot;, sans-serif" style="font-variation-settings: 'wght' 200">思源黑体 纤细</span>&#160;·&#160;<span face="&quot;Source Han Sans VF&quot;, sans-serif" style="font-variation-settings: 'wght' 400">常规</span>&#160;·&#160;<span face="&quot;Source Han Sans VF&quot;, sans-serif" style="font-variation-settings: 'wght' 600">半粗</span>&#160;·&#160;<span face="&quot;Source Han Sans VF&quot;, sans-serif" style="font-variation-settings: 'wght' 900">特粗</span></p>
                </font>
                """;

            WriteDoc(System.IO.Path.Combine(outDir, "preview-horizontal.png"), horizEn, WritingMode.HorizontalTb, "en-US", 860, 0, 26f, "#0f172a", AllFams, 36);
            WriteDoc(System.IO.Path.Combine(outDir, "preview-horizontal-zh.png"), horizZh, WritingMode.HorizontalTb, "zh-Hans", 780, 0, 26f, "#0f172a", AllFams, 36);
            return 0;
        }

        public static int RenderVerticalPreviews(string outDir)
        {
            const string vertJa = """
                <font size="27"><span lang="ja">
                  <p style="margin-left: 10px"><span style="color: #7dd3fc; text-shadow: 0px 0px 10px rgba(56, 189, 248, 0.55)"><font size="38" weight="700">銀河鉄道の夜</font></span></p>
                  <p style="margin-left: 22px"><font color="#94a3b8" size="21">宮沢賢治・第<span style="text-combine-upright: all">09</span>章・1934年・Kenji Miyazawa</font></p>
                  <p style="word-break: auto-phrase; text-wrap: pretty; hanging-punctuation: first allow-end; margin-left: 14px">「なんだか<ruby>苹果<rt>りんご</rt></ruby>のにおいがする。僕いま<ruby>苹果<rt>りんご</rt></ruby>のことを考えたためだろうか」カムパネルラが不思議そうにあたりを見まわしました。</p>
                  <p style="word-break: auto-phrase; text-wrap: pretty; hanging-punctuation: first allow-end; margin-left: 14px">「ほんとうに<ruby>苹果<rt>りんご</rt></ruby>のにおいだよ。それから<ruby>野茨<rt>のいばら</rt></ruby>のにおいもする」</p>
                  <p style="word-break: auto-phrase; text-wrap: pretty; hanging-punctuation: first allow-end; margin-left: 6px">「いかがですか。こういう<ruby>苹果<rt>りんご</rt></ruby>はおはじめてでしょう。」向うの席の<ruby>燈台看守<rt>とうだいかんしゅ</rt></ruby>が、いつか<span style="color: #fbbf24; text-shadow: 0px 0px 8px #f59e0b"><b>黄金</b></span>と<span style="color: #fb7185; text-shadow: 0px 0px 8px #e11d48"><b>紅</b></span>でうつくしくいろどられた大きな<ruby>苹果<rt>りんご</rt><rt><font color="#94a3b8">Apple</font></rt></ruby>を落さないように両手で膝の上にかかえていました。</p>
                </span></font>
                """;
            const string vertZh = """
                <font size="27"><span lang="zh-Hant">
                  <p style="margin-left: 10px"><span style="color: #7dd3fc; text-shadow: 0px 0px 10px rgba(56, 189, 248, 0.55)"><font size="38" weight="700">湖心亭看雪</font></span></p>
                  <p style="margin-left: 22px"><font color="#94a3b8" size="21">明・張岱・1632年<span style="text-combine-upright: all">12</span>月・Zhang Dai</font></p>
                  <p style="word-break: auto-phrase; text-wrap: pretty; hanging-punctuation: first allow-end; margin-left: 14px">崇禎五年十二月，余住西湖。大雪三日，湖中人鳥聲俱絕。是日更定矣，余<ruby style="ruby-overhang: none">拏<rt>ㄋㄚˊ</rt></ruby>一小舟，擁<ruby style="ruby-overhang: none; --milestro-ruby-size: 0.44">毳衣<rt>ㄘㄨㄟˋ ㄧ</rt></ruby>爐火，獨往湖心亭看雪。</p>
                  <p style="word-break: auto-phrase; text-wrap: pretty; hanging-punctuation: first allow-end; margin-left: 14px"><ruby style="ruby-overhang: none; --milestro-ruby-size: 0.44"><font color="#7dd3fc"><b>霧凇</b></font><rt><font color="#38bdf8">ㄨˋ ㄙㄨㄥ</font></rt><rt><font color="#94a3b8">Rime</font></rt></ruby><ruby style="ruby-overhang: none; --milestro-ruby-size: 0.44">沆碭<rt>ㄏㄤˋ ㄉㄤˋ</rt></ruby>，天與雲、與山、與水，上下一白。湖上影子，惟長堤一痕，湖心亭一點，與余舟一芥，舟中人兩三粒而已。</p>
                  <p style="word-break: auto-phrase; text-wrap: pretty; hanging-punctuation: first allow-end; margin-left: 6px">到亭上，見余大喜曰：「湖中焉得更有此人！」及下船，舟子喃喃曰：「莫說相公癡，更有癡似相公者。」</p>
                </span></font>
                """;

            WriteDoc(System.IO.Path.Combine(outDir, "preview-vertical-rl-ja.png"), vertJa, WritingMode.VerticalRl, "ja", 0, 620, 27f, "#0f172a", AllFams, 40, 1.65f);
            WriteDoc(System.IO.Path.Combine(outDir, "preview-vertical-rl-zh-hant.png"), vertZh, WritingMode.VerticalRl, "zh-Hant", 0, 595, 27f, "#0f172a", AllFams, 40, 1.65f);
            return 0;
        }

        public static int RenderXmlFile(
            string xmlPath,
            string outPng,
            WritingMode mode,
            string locale,
            int width,
            int height,
            float fontSize,
            string bgHex,
            int pad)
        {
            var xml = File.ReadAllText(xmlPath, System.Text.Encoding.UTF8);
            WriteDoc(outPng, xml, mode, locale, width, height, fontSize, bgHex, AllFams, pad);
            return 0;
        }

        private static void WriteDoc(
            string outPath,
            string xml,
            WritingMode mode,
            string locale,
            int width,
            int height,
            float fontSize,
            string bgHex,
            string families,
            int pad,
            float lineHeight = 0f)
        {
            var (rw, rh, rgba) = EngineHost.RenderXmlDocument(
                xml, mode, locale, width, height, fontSize, bgHex, families, pad, lineHeight);
            EngineHost.WriteStraightRgbaPng(outPath, rw, rh, rgba);
            Console.WriteLine($"Wrote {outPath} ({rw}x{rh}, {new FileInfo(outPath).Length:N0} B)");
        }
    }
}
