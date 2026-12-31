// Multilingual chat scene preview generator (`preview-chat-scene-{en,zh}-{light,dark}.png`)
// using Milestro's declarative XmlRichTextParser + Skia + ICU rendering pipeline.
//
// Visual design mirrors Milestro Unity Demo (`apps/unity-demo`):
//   - Transparent outer canvas with a light rounded glass container (r=14), subtle translucent
//     topbar + bubbles + composer, and two high-contrast themes aligned with ShowcaseTheme.Light
//     (black ink for GitHub Light) and ShowcaseTheme.Dark (white ink for GitHub Dark).
//   - Localized UI chrome & subtle hairline callouts: EN (`Verona · Act II, Scene II` + `Send`)
//     and ZH (`维罗纳 · 第二幕第二场` + `发送`), with minimal leader lines (no boxes/circles)
//     pointing into the 4 open margins for per-span text glow, Pinyin Ruby, Furigana + wavy
//     underline, and Hebrew RTL/BiDi.
//
// Literary dialogue provenance & copyright notice:
//   - Source work: William Shakespeare, *Romeo and Juliet*, Act II, Scene II
//     (1597 Q1 / 1623 First Folio, public domain).
//   - English bubble uses the public-domain original text.
//   - Chinese, Japanese, Hebrew, and Korean lines are newly translated directly
//     from the public-domain text for this project (no modern copyrighted
//     translations or modern scholarly editions are copied).
//   - If dialogue text is ever changed or non-public-domain text is introduced,
//     update this header comment, `apps/docs-preview-csharp/README.md`, and the
//     corresponding commit message (and clear copyright before committing).

#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Milestro.Model;
using Milestro.Skia.TextLayout;
using UnityEngine;

namespace MilestroDocsPreview
{
    internal static class ChatSceneRenderer
    {
        private const string SansFams = "Source Han Sans VF,LXGW WenKai,Liberation Sans,Noto Color Emoji";
        private const string KaiFams = "LXGW WenKai,Source Han Sans VF,Liberation Sans,Noto Color Emoji";
        private const string HebrewFams = "Liberation Sans,Source Han Sans VF,Noto Color Emoji";

        private sealed record ChatPalette(
            string ThemeKey,
            Rgba ContainerBg,
            Rgba ContainerBorder,
            Rgba TopbarBg,
            Rgba TopbarDivider,
            Rgba IncomingBg,
            Rgba IncomingBorder,
            Rgba OutgoingBg,
            Rgba OutgoingBorder,
            Rgba InputBg,
            Rgba InputBorder,
            Rgba ButtonBg,
            Rgba ButtonBorder,
            Rgba Caret,
            Color TextPrimary,
            Color TextMuted,
            Color OutgoingSpeaker,
            Color ButtonText,
            string SunColorHex,
            string SunGlowRgba,
            string PinyinRtHex,
            string JaWordRtHex,
            string JaLoveTextHex,
            string JaLoveRtHex,
            string JaLoveWavyHex,
            string HebrewNameHex,
            Rgba LeaderLine,
            Rgba LeaderDotAmber,
            Rgba LeaderDotBlue,
            Rgba LeaderDotPink,
            Color CalloutText);

        private static readonly ChatPalette DarkPalette = new(
            ThemeKey: "dark",
            ContainerBg: new(255, 255, 255, 7),         // ~0.027f subtle glass on #0d1117
            ContainerBorder: new(255, 255, 255, 38),    // ~0.15f light frame
            TopbarBg: new(255, 255, 255, 9),            // ~0.035f
            TopbarDivider: new(255, 255, 255, 28),      // ~0.11f
            IncomingBg: new(255, 255, 255, 14),         // ~0.055f
            IncomingBorder: new(255, 255, 255, 36),     // ~0.14f
            OutgoingBg: new(174, 194, 224, 31),         // ~0.12f ShowcaseTheme.Dark AccentSoft
            OutgoingBorder: new(174, 194, 224, 88),     // ~0.34f
            InputBg: new(255, 255, 255, 10),            // ~0.04f
            InputBorder: new(174, 194, 224, 92),        // ~0.36f
            ButtonBg: new(174, 194, 224, 42),           // ~0.16f
            ButtonBorder: new(174, 194, 224, 140),      // ~0.55f
            Caret: Rgba.Hex(0x7DD3FC),
            TextPrimary: HexColor(0xF1F5F9),
            TextMuted: HexColor(0x8A98B1),
            OutgoingSpeaker: HexColor(0x7DD3FC),
            ButtonText: HexColor(0xF1F5F9),
            SunColorHex: "#FDE68A",
            SunGlowRgba: "rgba(251, 191, 36, 0.55)",
            PinyinRtHex: "#7DD3FC",
            JaWordRtHex: "#AEC2E0",
            JaLoveTextHex: "#FBCFE8",
            JaLoveRtHex: "#F9A8D4",
            JaLoveWavyHex: "#F472B6",
            HebrewNameHex: "#7DD3FC",
            LeaderLine: new(184, 197, 217, 115),        // soft hairline matching TextSecondary
            LeaderDotAmber: new(251, 191, 36, 225),
            LeaderDotBlue: new(125, 211, 252, 220),
            LeaderDotPink: new(244, 114, 182, 220),
            CalloutText: HexColor(0xB8C5D9));

        private static readonly ChatPalette LightPalette = new(
            ThemeKey: "light",
            ContainerBg: new(26, 27, 38, 6),            // ~0.024f subtle glass on #ffffff
            ContainerBorder: new(26, 27, 38, 36),       // ~0.14f ShowcaseTheme.Light.Border
            TopbarBg: new(26, 27, 38, 8),               // ~0.031f
            TopbarDivider: new(26, 27, 38, 28),         // ~0.11f
            IncomingBg: new(26, 27, 38, 10),            // ~0.039f
            IncomingBorder: new(26, 27, 38, 33),        // ~0.13f
            OutgoingBg: new(59, 91, 138, 24),           // ~0.094f ShowcaseTheme.Light.AccentSoft
            OutgoingBorder: new(59, 91, 138, 74),       // ~0.29f
            InputBg: new(26, 27, 38, 7),                // ~0.027f
            InputBorder: new(55, 84, 128, 88),          // ~0.35f
            ButtonBg: new(59, 91, 138, 31),             // ~0.12f
            ButtonBorder: new(59, 91, 138, 126),        // ~0.49f
            Caret: Rgba.Hex(0x0369A1),
            TextPrimary: HexColor(0x1A1B26),            // ShowcaseTheme.Light.TextPrimary
            TextMuted: HexColor(0x58657D),              // ShowcaseTheme.Light.TextMuted
            OutgoingSpeaker: HexColor(0x0369A1),        // ShowcaseTheme.Light.AccentVivid
            ButtonText: HexColor(0x1E3A5F),             // ShowcaseTheme.Light.CodeFg
            SunColorHex: "#B45309",
            SunGlowRgba: "rgba(245, 158, 11, 0.45)",
            PinyinRtHex: "#0369A1",
            JaWordRtHex: "#3B5B8A",
            JaLoveTextHex: "#BE185D",
            JaLoveRtHex: "#DB2777",
            JaLoveWavyHex: "#EC4899",
            HebrewNameHex: "#0369A1",
            LeaderLine: new(88, 101, 125, 120),         // soft hairline matching TextMuted
            LeaderDotAmber: new(180, 83, 9, 215),
            LeaderDotBlue: new(3, 105, 161, 215),
            LeaderDotPink: new(219, 39, 119, 215),
            CalloutText: HexColor(0x475569));

        private sealed record ChatLocaleChrome(
            string LangKey,
            string UiLocale,
            string SceneLabelXml,
            string SendButtonText,
            string CalloutGlow,
            string CalloutPinyin,
            string CalloutWavy,
            string CalloutBidi);

        private static readonly ChatLocaleChrome EnChrome = new(
            LangKey: "en",
            UiLocale: "en-US",
            SceneLabelXml: "<p>Verona · Act II, Scene II&#160;<font face=\"&quot;Noto Color Emoji&quot;\">🌙</font></p>",
            SendButtonText: "Send",
            CalloutGlow: "Per-span text glow",
            CalloutPinyin: "Pinyin Ruby",
            CalloutWavy: "Furigana &amp; wavy underline",
            CalloutBidi: "LTR \"Romeo\" in Hebrew RTL");

        private static readonly ChatLocaleChrome ZhChrome = new(
            LangKey: "zh",
            UiLocale: "zh-Hans",
            SceneLabelXml: "<p>维罗纳 · 第二幕第二场&#160;<font face=\"&quot;Noto Color Emoji&quot;\">🌙</font></p>",
            SendButtonText: "发送",
            CalloutGlow: "单片段文字发光",
            CalloutPinyin: "汉字拼音注音",
            CalloutWavy: "假名注音与波浪下划线",
            CalloutBidi: "希伯来语 RTL 双向混排");

        private sealed record ChatItem(
            bool IsOutgoing,
            string Speaker,
            string Locale,
            string FontFamilies,
            string XmlBody,
            TextDirection Direction = TextDirection.Ltr,
            float FontSize = 18.5f,
            float LetterSpacing = 0f);

        private readonly record struct RectF(float X0, float Y0, float X1, float Y1)
        {
            public float CenterX => (X0 + X1) * 0.5f;
            public float CenterY => (Y0 + Y1) * 0.5f;
        }

        private static Color HexColor(uint rgb) => new(
            ((rgb >> 16) & 0xFF) / 255f,
            ((rgb >> 8) & 0xFF) / 255f,
            (rgb & 0xFF) / 255f,
            1f);

        private static RectF FindColorInkBounds(
            byte[] premul, int w, int h,
            Func<int, int, int, bool> colorPredicate,
            int yMin = 0, int yMax = int.MaxValue,
            int xMin = 0, int xMax = int.MaxValue,
            byte minAlpha = 28)
        {
            int minX = w, minY = h, maxX = -1, maxY = -1;
            int yEnd = Math.Min(h, yMax);
            int xEnd = Math.Min(w, xMax);
            for (int y = Math.Max(0, yMin); y < yEnd; y++)
            {
                for (int x = Math.Max(0, xMin); x < xEnd; x++)
                {
                    int off = (y * w + x) * 4;
                    byte a = premul[off + 3];
                    if (a < minAlpha) continue;
                    int r = Math.Min(255, (premul[off] * 255) / a);
                    int g = Math.Min(255, (premul[off + 1] * 255) / a);
                    int b = Math.Min(255, (premul[off + 2] * 255) / a);
                    if (colorPredicate(r, g, b))
                    {
                        if (x < minX) minX = x;
                        if (y < minY) minY = y;
                        if (x > maxX) maxX = x;
                        if (y > maxY) maxY = y;
                    }
                }
            }
            if (maxX < minX)
                throw new InvalidOperationException("Failed to locate target ink bounds for callout annotation.");
            return new RectF(minX, minY, maxX + 1, maxY + 1);
        }

        private static RectF DrawPlainCalloutLabel(
            PremulSurface surf,
            string labelXml,
            string uiLocale,
            float x,
            float y,
            bool alignRight,
            Color textColor)
        {
            using var p = EngineHost.BuildParagraph(
                $"<p>{labelXml}</p>", uiLocale, 12.5f, SansFams, textColor,
                weight: 500, lineHeight: 1.2f, maxWidth: 300f);
            float w = MathF.Ceiling(p.MaxIntrinsicWidth);
            float h = MathF.Ceiling(p.Height);
            float lx0 = alignRight ? (x - w) : x;
            surf.CompositeParagraph(p, lx0, y);
            return new RectF(lx0, y, lx0 + w, y + h);
        }

        public static int Render(string outDir)
        {
            RenderVariant(outDir, EnChrome, LightPalette);
            RenderVariant(outDir, EnChrome, DarkPalette);
            RenderVariant(outDir, ZhChrome, LightPalette);
            RenderVariant(outDir, ZhChrome, DarkPalette);
            return 0;
        }

        private static void RenderVariant(string outDir, ChatLocaleChrome chrome, ChatPalette pal)
        {
            const int W = 940;
            const float FrameMargin = 1f;
            const float FrameRadius = 14f;
            const int TopbarH = 50;
            const int PadX = 22;
            const int FeedPadTop = 18;
            const int FeedPadBot = 18;
            const float BubbleMaxTextW = 620f;
            const float BubblePadX = 16f;
            const float BubblePadTop = 11f;
            const float BubblePadBot = 12f;
            const float SpeakerGap = 5f;
            const float RowGap = 16f;
            const float BodyLineH = 1.55f;
            const int ComposerH = 44;
            const int BottomPad = 18;

            var items = new List<ChatItem>
            {
                // 1. Romeo (en, incoming) — 1597/1623 public-domain original
                new(
                    IsOutgoing: false,
                    Speaker: "Romeo · en",
                    Locale: "en-US",
                    FontFamilies: SansFams,
                    XmlBody:
                        "<p>But soft! What light through yonder window breaks?<br />" +
                        "It is the east, and Juliet is the " +
                        $"<span style=\"color: {pal.SunColorHex}; font-weight: 600; text-shadow: 0 0 7px {pal.SunGlowRgba}\">sun</span>. " +
                        "<font face=\"&quot;Noto Color Emoji&quot;\">☀️</font></p>"
                ),
                // 2. Juliet (zh-Hans, outgoing) — project direct translation, chws + per-character centered Pinyin Ruby
                new(
                    IsOutgoing: true,
                    Speaker: "Juliet · zh-Hans",
                    Locale: "zh-Hans",
                    FontFamilies: SansFams,
                    XmlBody:
                        "<p><span style=\"font-feature-settings: 'chws' 1\">" +
                        "「罗密欧，罗密欧！」——你为何偏是" +
                        $"<ruby style=\"ruby-align: center\">罗<rt style=\"color: {pal.PinyinRtHex}\">luó</rt></ruby>" +
                        $"<ruby style=\"ruby-align: center\">密<rt style=\"color: {pal.PinyinRtHex}\">mì</rt></ruby>" +
                        $"<ruby style=\"ruby-align: center\">欧<rt style=\"color: {pal.PinyinRtHex}\">ōu</rt></ruby>？" +
                        "<br />只要你起誓爱我，我便不再姓凯普莱特。</span>" +
                        "<font face=\"&quot;Noto Color Emoji&quot;\">🌙</font></p>"
                ),
                // 3. Romeo (ja, incoming) — project direct translation, Furigana Ruby + wavy underline
                new(
                    IsOutgoing: false,
                    Speaker: "Romeo · ja",
                    Locale: "ja",
                    FontFamilies: SansFams,
                    XmlBody:
                        $"<p><ruby>言葉<rt style=\"color: {pal.JaWordRtHex}\">ことば</rt></ruby>どおりに受け取ろう。<br />" +
                        $"ただ「<span style=\"color: {pal.JaLoveTextHex}; text-decoration: underline wavy {pal.JaLoveWavyHex}\">" +
                        $"<ruby style=\"ruby-align: center\">愛<rt style=\"color: {pal.JaLoveRtHex}\">いと</rt></ruby>" +
                        "しい" +
                        $"<ruby style=\"ruby-align: center\">人<rt style=\"color: {pal.JaLoveRtHex}\">ひと</rt></ruby>" +
                        "</span>」と呼んでくれれば、今日から名を変えよう。" +
                        "<font face=\"&quot;Noto Color Emoji&quot;\">✨</font></p>"
                ),
                // 4. Juliet (he, outgoing) — project direct translation, RTL + ICU BiDi embedding LTR "Romeo"
                // Singular Hebrew "בשם" (U+05D1 U+05E9 U+05DD, "in a name").
                new(
                    IsOutgoing: true,
                    Speaker: "Juliet · he",
                    Locale: "he",
                    FontFamilies: HebrewFams,
                    XmlBody:
                        "<p>\u05DE\u05D4 \u05D9\u05E9 \u05D1\u05E9\u05DD? " +
                        "\u05D4\u05D5\u05D5\u05E8\u05D3 \u05D9\u05E8\u05D9\u05D7 \u05DE\u05EA\u05D5\u05E7 " +
                        "\u05D1\u05DB\u05DC \u05E9\u05DD \u05D0\u05D7\u05E8, " +
                        $"<span style=\"color: {pal.HebrewNameHex}; font-weight: 600; letter-spacing: 0px\">" +
                        "<font face=\"&quot;Source Han Sans VF&quot;\">Romeo</font></span>. " +
                        "<font face=\"&quot;Noto Color Emoji&quot;\">🌹</font></p>",
                    Direction: TextDirection.Rtl,
                    FontSize: 18.0f,
                    LetterSpacing: 0.35f
                ),
            };

            var bodyParas = new List<Paragraph>(items.Count);
            var speakerParas = new List<Paragraph>(items.Count);
            var metrics = new List<(float textW, float boxW, float boxH)>(items.Count);

            float feedH = FeedPadTop + FeedPadBot;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                var pBody = EngineHost.BuildParagraph(
                    it.XmlBody, it.Locale, it.FontSize, it.FontFamilies,
                    pal.TextPrimary, weight: 400, lineHeight: BodyLineH,
                    maxWidth: BubbleMaxTextW, direction: it.Direction, letterSpacing: it.LetterSpacing);

                float textW = MathF.Min(BubbleMaxTextW, MathF.Ceiling(pBody.MaxIntrinsicWidth) + 4f);
                pBody.Layout(textW);

                var pSpeaker = EngineHost.BuildParagraph(
                    $"<p>{it.Speaker}</p>", "en-US", 13.0f, SansFams,
                    it.IsOutgoing ? pal.OutgoingSpeaker : pal.TextMuted,
                    weight: 600, lineHeight: 1.2f, maxWidth: 300f);

                float speakerW = MathF.Ceiling(pSpeaker.MaxIntrinsicWidth) + 2f;
                float innerW = MathF.Max(textW, speakerW);
                float boxW = innerW + BubblePadX * 2f;
                float boxH = BubblePadTop + pSpeaker.Height + SpeakerGap + pBody.Height + BubblePadBot;

                bodyParas.Add(pBody);
                speakerParas.Add(pSpeaker);
                metrics.Add((textW, boxW, boxH));

                feedH += boxH;
                if (i + 1 < items.Count) feedH += RowGap;
            }

            int topbarY0 = (int)FrameMargin;
            int topbarY1 = topbarY0 + TopbarH;
            int feedY0 = topbarY1;
            int composerY0 = feedY0 + (int)MathF.Ceiling(feedH);
            int composerY1 = composerY0 + ComposerH;
            int H = composerY1 + BottomPad + (int)FrameMargin;

            float fx0 = FrameMargin;
            float fy0 = FrameMargin;
            float fx1 = W - FrameMargin;
            float fy1 = H - FrameMargin;

            var surf = new PremulSurface(W, H);

            // Light outer rounded container fill (border drawn last for crisp edges).
            surf.FillRoundedRect(fx0, fy0, fx1, fy1, FrameRadius, pal.ContainerBg);

            // Topbar strip clipped cleanly to the top rounded corners of the outer container.
            surf.FillRoundedRect(fx0, fy0, fx1, fy1, FrameRadius, pal.TopbarBg, clipY0: topbarY0, clipY1: topbarY1);
            surf.FillRect((int)fx0 + 1, topbarY1 - 1, (int)fx1 - 1, topbarY1, pal.TopbarDivider);

            using (var pScene = EngineHost.BuildParagraph(
                chrome.SceneLabelXml, chrome.UiLocale, 15.5f, SansFams, pal.TextPrimary,
                weight: 600, lineHeight: 1.2f, maxWidth: 460f))
            {
                const float sx = 24f;
                surf.CompositeParagraph(pScene, sx, topbarY0 + (TopbarH - pScene.Height) * 0.5f);
            }

            // Render chat bubbles cleanly without any boxes around dialogue text.
            float contentX0 = fx0 + PadX;
            float contentX1 = fx1 - PadX;
            float curY = feedY0 + FeedPadTop;

            var bubbleRects = new RectF[items.Count];
            var speakerRects = new RectF[items.Count];
            var bodyBuffers = new byte[items.Count][];
            var bodyYs = new float[items.Count];

            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                var (textW, boxW, boxH) = metrics[i];
                float bx0 = it.IsOutgoing ? (contentX1 - boxW) : contentX0;
                float bx1 = bx0 + boxW;
                float by0 = curY;
                float by1 = by0 + boxH;
                bubbleRects[i] = new RectF(bx0, by0, bx1, by1);

                var bg = it.IsOutgoing ? pal.OutgoingBg : pal.IncomingBg;
                var bd = it.IsOutgoing ? pal.OutgoingBorder : pal.IncomingBorder;
                surf.FillRoundedRect(bx0, by0, bx1, by1, 14f, bg, bd, 1f);

                float spY = by0 + BubblePadTop;
                float spX = it.IsOutgoing
                    ? (bx1 - BubblePadX - speakerParas[i].MaxIntrinsicWidth)
                    : (bx0 + BubblePadX);
                speakerRects[i] = new RectF(spX, spY, spX + speakerParas[i].MaxIntrinsicWidth, spY + speakerParas[i].Height);

                float bodyY = spY + speakerParas[i].Height + SpeakerGap;
                float bodyX = it.IsOutgoing ? (bx1 - BubblePadX - textW) : (bx0 + BubblePadX);
                bodyYs[i] = bodyY;

                surf.CompositeParagraph(speakerParas[i], spX, spY);
                bodyBuffers[i] = EngineHost.PaintParagraphBuffer(W, H, bodyParas[i], bodyX, bodyY);
                surf.CompositePremulBuffer(bodyBuffers[i]);

                curY = by1 + RowGap;
            }

            // Locate exact rendered ink bounds for minimal hairline callouts (no circles/boxes around text).
            static bool IsWarmAmber(int r, int g, int b) => r - b > 60 && r > 140 && g > 65;
            static bool IsSkyBlue(int r, int g, int b) => b - r > 40 && b > 120;
            static bool IsRosePink(int r, int g, int b) => r - g > 30 && r > 130 && b > 60;

            // Isolate "sun" glyph ink (high alpha >= 160 excludes faint outer glow halo; xMax excludes trailing ☀️ emoji).
            var enSunInk = FindColorInkBounds(
                bodyBuffers[0], W, H, IsWarmAmber,
                yMin: (int)MathF.Round(bodyYs[0] + bodyParas[0].Height * 0.45f),
                xMax: (int)MathF.Round(bubbleRects[0].X1 - 46f),
                minAlpha: 160);
            int zhLine1CutY = (int)MathF.Round(bodyYs[1] + bodyParas[1].Height * 0.56f);
            var zhRtInk = FindColorInkBounds(bodyBuffers[1], W, H, IsSkyBlue, yMin: (int)bodyYs[1] - 4, yMax: zhLine1CutY);
            var jaLoveInk = FindColorInkBounds(bodyBuffers[2], W, H, IsRosePink);
            var heRomeoInk = FindColorInkBounds(bodyBuffers[3], W, H, IsSkyBlue);

            // Hairline callout 1: Per-span text glow ("sun") — straight hairline down into the wide-open mid-left pocket beside Bubble 2.
            float enDotX = enSunInk.CenterX;
            float enDotY = enSunInk.Y1 + 7f;
            float enLabelY = bubbleRects[1].CenterY - 8f;
            using var pEnMeasure = EngineHost.BuildParagraph(
                $"<p>{chrome.CalloutGlow}</p>", chrome.UiLocale, 12.5f, SansFams, pal.CalloutText,
                weight: 500, lineHeight: 1.2f, maxWidth: 300f);
            float enLabelX = MathF.Max(contentX0 + 8f, enDotX - pEnMeasure.MaxIntrinsicWidth * 0.5f);
            var enLabel = DrawPlainCalloutLabel(
                surf, chrome.CalloutGlow, chrome.UiLocale,
                x: enLabelX, y: enLabelY, alignRight: false, pal.CalloutText);
            ReadOnlySpan<(float, float)> enPts = stackalloc (float, float)[]
            {
                (enDotX, enDotY),
                (enDotX, enLabel.Y0 - 6f),
            };
            surf.DrawPolyline(enPts, 1.1f, pal.LeaderLine);
            surf.FillCircle(enDotX, enDotY, 2.3f, pal.LeaderDotAmber);

            // Hairline callout 2: Pinyin Ruby — thin L-leader from just left of `luó` past "Juliet · zh-Hans" up into open top-right.
            float zhDotX = zhRtInk.X0 - 7f;
            float zhDotY = zhRtInk.CenterY;
            float zhTurnX = MathF.Min(zhDotX - 10f, speakerRects[1].X0 - 14f);
            float zhLabelY = bubbleRects[0].CenterY - 8f;
            var zhLabel = DrawPlainCalloutLabel(
                surf, chrome.CalloutPinyin, chrome.UiLocale,
                x: zhTurnX + 10f, y: zhLabelY, alignRight: false, pal.CalloutText);
            ReadOnlySpan<(float, float)> zhPts = stackalloc (float, float)[]
            {
                (zhDotX, zhDotY),
                (zhTurnX, zhDotY),
                (zhTurnX, zhLabel.CenterY),
                (zhTurnX + 5f, zhLabel.CenterY),
            };
            surf.DrawPolyline(zhPts, 1.1f, pal.LeaderLine);
            surf.FillCircle(zhDotX, zhDotY, 2.3f, pal.LeaderDotBlue);

            // Hairline callout 2: Furigana & wavy underline — straight hairline down from below wavy underline into bottom-left pocket.
            float jaDotX = jaLoveInk.CenterX;
            float jaDotY = jaLoveInk.Y1 + 5f;
            float jaLabelY = bubbleRects[3].CenterY - 8f;
            using var pJaMeasure = EngineHost.BuildParagraph(
                $"<p>{chrome.CalloutWavy}</p>", chrome.UiLocale, 12.5f, SansFams, pal.CalloutText,
                weight: 500, lineHeight: 1.2f, maxWidth: 300f);
            float jaLabelX = MathF.Max(contentX0 + 8f, jaDotX - pJaMeasure.MaxIntrinsicWidth * 0.5f);
            var jaLabel = DrawPlainCalloutLabel(
                surf, chrome.CalloutWavy, chrome.UiLocale,
                x: jaLabelX, y: jaLabelY, alignRight: false, pal.CalloutText);
            ReadOnlySpan<(float, float)> jaPts = stackalloc (float, float)[]
            {
                (jaDotX, jaDotY),
                (jaDotX, jaLabel.Y0 - 5f),
            };
            surf.DrawPolyline(jaPts, 1.1f, pal.LeaderLine);
            surf.FillCircle(jaDotX, jaDotY, 2.3f, pal.LeaderDotPink);

            // Hairline callout 3: LTR "Romeo" inside Hebrew RTL — thin hairline up from above Romeo along inter-bubble gap to right pocket.
            float heDotX = heRomeoInk.CenterX;
            float heDotY = heRomeoInk.Y0 - 5f;
            float heGapY = (bubbleRects[2].Y1 + bubbleRects[3].Y0) * 0.5f;
            float heLabelY = bubbleRects[2].Y1 - 28f;
            float heLabelX = bubbleRects[2].X1 + 30f;
            var heLabel = DrawPlainCalloutLabel(
                surf, chrome.CalloutBidi, chrome.UiLocale,
                x: heLabelX, y: heLabelY, alignRight: false, pal.CalloutText);
            float heTurnX = heLabelX - 10f;
            ReadOnlySpan<(float, float)> hePts = stackalloc (float, float)[]
            {
                (heDotX, heDotY),
                (heDotX, heGapY),
                (heTurnX, heGapY),
                (heTurnX, heLabel.CenterY),
                (heTurnX + 5f, heLabel.CenterY),
            };
            surf.DrawPolyline(hePts, 1.1f, pal.LeaderLine);
            surf.FillCircle(heDotX, heDotY, 2.3f, pal.LeaderDotBlue);

            // Bottom composer row (Korean Hangul input + localized Send / 发送 button).
            const float sendBtnW = 78f;
            const float compGap = 10f;
            float inputX0 = contentX0;
            float inputX1 = contentX1 - sendBtnW - compGap;
            surf.FillRoundedRect(inputX0, composerY0, inputX1, composerY1, 10f, pal.InputBg, pal.InputBorder, 1f);

            // Korean Hangul input (project direct translation of "Good night, good night! Parting is such sweet sorrow...")
            using (var pInput = EngineHost.BuildParagraph(
                "<p>잘 자요, 잘 자요! 이별은 이토록 달콤한 슬픔이네요…</p>",
                "ko", 15.5f, KaiFams, pal.TextPrimary, weight: 400, lineHeight: 1.2f, maxWidth: inputX1 - inputX0 - 32f))
            {
                float ix = inputX0 + 14f;
                float iy = composerY0 + (ComposerH - pInput.Height) * 0.5f;
                surf.CompositeParagraph(pInput, ix, iy);

                float caretX = ix + pInput.MaxIntrinsicWidth + 2.5f;
                surf.FillRoundedRect(caretX, composerY0 + 11f, caretX + 2f, composerY1 - 11f, 1f, pal.Caret);
            }

            float btnX0 = inputX1 + compGap;
            float btnX1 = contentX1;
            surf.FillRoundedRect(btnX0, composerY0, btnX1, composerY1, 9f, pal.ButtonBg, pal.ButtonBorder, 1f);
            using (var pSend = EngineHost.BuildParagraph(
                $"<p>{chrome.SendButtonText}</p>", chrome.UiLocale, 14.0f, SansFams, pal.ButtonText,
                weight: 600, lineHeight: 1.15f, maxWidth: 70f))
            {
                float sx = btnX0 + (sendBtnW - pSend.MaxIntrinsicWidth) * 0.5f;
                float sy = composerY0 + (ComposerH - pSend.Height) * 0.5f;
                surf.CompositeParagraph(pSend, sx, sy);
            }

            // Crisp 1px outer rounded border drawn last over the container.
            surf.FillRoundedRect(fx0, fy0, fx1, fy1, FrameRadius, new Rgba(0, 0, 0, 0), pal.ContainerBorder, 1f);

            foreach (var p in bodyParas) p.Dispose();
            foreach (var p in speakerParas) p.Dispose();

            var fileName = $"preview-chat-scene-{chrome.LangKey}-{pal.ThemeKey}.png";
            var outPng = System.IO.Path.Combine(outDir, fileName);
            EngineHost.WriteStraightRgbaPng(outPng, W, H, surf.ToStraightRgba());
            Console.WriteLine($"Wrote {outPng} ({W}x{H}, {new FileInfo(outPng).Length:N0} B)");
        }
    }
}
