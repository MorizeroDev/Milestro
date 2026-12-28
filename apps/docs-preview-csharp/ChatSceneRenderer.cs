// Multilingual chat scene preview generator (`preview-chat-scene.png`) using Milestro's
// declarative XmlRichTextParser + Skia + ICU rendering pipeline.
//
// Visual design mirrors Milestro Unity Demo (`apps/unity-demo`):
//   - Palette: ShowcaseTheme.Dark (Canvas #1A1B26, Shell/Stage #12141F,
//     Card #191C2B, AccentSoft rgba(174,194,224,0.14), Accent #AEC2E0,
//     AccentVivid #7DD3FC, Border rgba(255,255,255,0.14), BorderStrong rgba(174,194,224,0.48))
//   - Topbar: ShowcaseTopbarView (brand title + divider + scene label)
//   - Chat feed & bubbles: LayoutAndDropdownPage (Stage frame r=12, bubbles r=14,
//     speaker header inside each bubble, incoming Card/Border, outgoing AccentSoft/Accent)
//   - Composer & button: ShowcaseUIFactory CreateTextInput + CreateButton(activeStyle: true)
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
        // Exact ShowcaseTheme.Dark palette from apps/unity-demo/Assets/Scripts/Showcase/ShowcaseTheme.cs
        private static readonly Rgba CanvasBg = Rgba.Hex(0x1A1B26);
        private static readonly Rgba ShellBg = Rgba.Hex(0x12141F, 235);
        private static readonly Rgba StageBg = Rgba.Hex(0x12141F);
        private static readonly Rgba CardBg = Rgba.Hex(0x191C2B);
        private static readonly Rgba Border = new(255, 255, 255, 36);        // 0.14f
        private static readonly Rgba BorderStrong = new(174, 194, 224, 122); // 0.48f
        private static readonly Rgba Accent = Rgba.Hex(0xAEC2E0);
        private static readonly Rgba AccentBorder = new(174, 194, 224, 190);
        private static readonly Rgba AccentVivid = Rgba.Hex(0x7DD3FC);
        private static readonly Rgba AccentSoft = new(174, 194, 224, 36);    // 0.14f

        private static readonly Color TextPrimaryColor = new(0xF1 / 255f, 0xF5 / 255f, 0xF9 / 255f, 1f);
        private static readonly Color TextSecondaryColor = new(0xB8 / 255f, 0xC5 / 255f, 0xD9 / 255f, 1f);
        private static readonly Color TextMutedColor = new(0x8A / 255f, 0x98 / 255f, 0xB1 / 255f, 1f);
        private static readonly Color AccentVividColor = new(0x7D / 255f, 0xD3 / 255f, 0xFC / 255f, 1f);

        private const string SansFams = "Source Han Sans VF,LXGW WenKai,Liberation Sans,Noto Color Emoji";
        private const string KaiFams = "LXGW WenKai,Source Han Sans VF,Liberation Sans,Noto Color Emoji";
        private const string HebrewFams = "Liberation Sans,Source Han Sans VF,Noto Color Emoji";

        private sealed record ChatItem(
            bool IsOutgoing,
            string Speaker,
            string Locale,
            string FontFamilies,
            string XmlBody,
            TextDirection Direction = TextDirection.Ltr,
            float FontSize = 18.5f,
            float LetterSpacing = 0f);

        public static int Render(string outDir)
        {
            const int W = 940;
            const int TopbarH = 52;
            const int OuterPadX = 18;
            const int StagePadX = 18;
            const int StagePadY = 18;
            const float BubbleMaxTextW = 620f;
            const float BubblePadX = 16f;
            const float BubblePadTop = 11f;
            const float BubblePadBot = 12f;
            const float SpeakerGap = 5f;
            const float RowGap = 14f;
            const float BodyLineH = 1.55f;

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
                        "<span style=\"color: #FDE68A; font-weight: 600; text-shadow: 0 0 7px rgba(251, 191, 36, 0.55)\">sun</span>. " +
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
                        "<ruby style=\"ruby-align: center\">罗<rt style=\"color: #7DD3FC\">luó</rt></ruby>" +
                        "<ruby style=\"ruby-align: center\">密<rt style=\"color: #7DD3FC\">mì</rt></ruby>" +
                        "<ruby style=\"ruby-align: center\">欧<rt style=\"color: #7DD3FC\">ōu</rt></ruby>？" +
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
                        "<p><ruby>言葉<rt style=\"color: #AEC2E0\">ことば</rt></ruby>どおりに受け取ろう。<br />" +
                        "ただ「<span style=\"color: #FBCFE8; text-decoration: underline wavy #F472B6\">" +
                        "<ruby style=\"ruby-align: center\">愛<rt style=\"color: #F9A8D4\">いと</rt></ruby>" +
                        "しい" +
                        "<ruby style=\"ruby-align: center\">人<rt style=\"color: #F9A8D4\">ひと</rt></ruby>" +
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
                        "<span style=\"color: #7DD3FC; font-weight: 600; letter-spacing: 0px\">" +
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

            float feedContentH = StagePadY * 2f;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                var pBody = EngineHost.BuildParagraph(
                    it.XmlBody, it.Locale, it.FontSize, it.FontFamilies,
                    TextPrimaryColor, weight: 400, lineHeight: BodyLineH,
                    maxWidth: BubbleMaxTextW, direction: it.Direction, letterSpacing: it.LetterSpacing);

                float textW = MathF.Min(BubbleMaxTextW, MathF.Ceiling(pBody.MaxIntrinsicWidth) + 4f);
                pBody.Layout(textW);

                var pSpeaker = EngineHost.BuildParagraph(
                    $"<p>{it.Speaker}</p>", "en-US", 13.0f, SansFams,
                    it.IsOutgoing ? AccentVividColor : TextMutedColor,
                    weight: 600, lineHeight: 1.2f, maxWidth: 300f);

                float speakerW = MathF.Ceiling(pSpeaker.MaxIntrinsicWidth) + 2f;
                float innerW = MathF.Max(textW, speakerW);
                float boxW = innerW + BubblePadX * 2f;
                float boxH = BubblePadTop + pSpeaker.Height + SpeakerGap + pBody.Height + BubblePadBot;

                bodyParas.Add(pBody);
                speakerParas.Add(pSpeaker);
                metrics.Add((textW, boxW, boxH));

                feedContentH += boxH;
                if (i + 1 < items.Count) feedContentH += RowGap;
            }

            const int StageTopGap = 16;
            const int ComposerGap = 14;
            const int ComposerH = 44;
            const int BottomPad = 18;

            int stageY0 = TopbarH + StageTopGap;
            int stageH = (int)MathF.Ceiling(feedContentH);
            int stageY1 = stageY0 + stageH;
            int composerY0 = stageY1 + ComposerGap;
            int composerY1 = composerY0 + ComposerH;
            int H = composerY1 + BottomPad;

            var surf = new Surface(W, H, CanvasBg);

            // Topbar matching ShowcaseTopbarView (Shell fill + bottom 1px Border hairline, zero macOS dots).
            surf.FillRect(0, 0, W, TopbarH, ShellBg);
            surf.FillRect(0, TopbarH - 1, W, TopbarH, Border);

            using (var pBrand = EngineHost.BuildParagraph(
                "<p>Milestro</p>", "en-US", 18.0f, SansFams, TextPrimaryColor, weight: 600, lineHeight: 1.2f, maxWidth: 200f))
            {
                const float bx = 22f;
                surf.CompositeParagraph(pBrand, bx, (TopbarH - pBrand.Height) * 0.5f);

                int sepX = (int)MathF.Ceiling(bx + pBrand.MaxIntrinsicWidth + 14f);
                int sepY0 = (TopbarH - 16) / 2;
                surf.FillRect(sepX, sepY0, sepX + 1, sepY0 + 16, Border);

                using var pScene = EngineHost.BuildParagraph(
                    "<p>Verona · Act II, Scene II&#160;<font face=\"&quot;Noto Color Emoji&quot;\">🌙</font></p>",
                    "en-US", 14.5f, SansFams, TextSecondaryColor, weight: 500, lineHeight: 1.2f, maxWidth: 360f);
                surf.CompositeParagraph(pScene, sepX + 15f, (TopbarH - pScene.Height) * 0.5f);
            }

            // Chat Feed Stage matching LayoutAndDropdownPage.BuildChatFeed (Stage #12141F, r=12, 1px Border).
            float stageX0 = OuterPadX;
            float stageX1 = W - OuterPadX;
            surf.FillRoundedRect(stageX0, stageY0, stageX1, stageY1, 12f, StageBg, Border, 1f);

            float curY = stageY0 + StagePadY;
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                var (textW, boxW, boxH) = metrics[i];
                float bx0 = it.IsOutgoing ? (stageX1 - StagePadX - boxW) : (stageX0 + StagePadX);
                float bx1 = bx0 + boxW;
                float by0 = curY;
                float by1 = by0 + boxH;

                var bg = it.IsOutgoing ? AccentSoft : CardBg;
                var bd = it.IsOutgoing ? AccentBorder : Border;
                surf.FillRoundedRect(bx0, by0, bx1, by1, 14f, bg, bd, 1f);

                float spY = by0 + BubblePadTop;
                float spX = it.IsOutgoing
                    ? (bx1 - BubblePadX - speakerParas[i].MaxIntrinsicWidth)
                    : (bx0 + BubblePadX);
                surf.CompositeParagraph(speakerParas[i], spX, spY);

                float bodyY = spY + speakerParas[i].Height + SpeakerGap;
                float bodyX = it.IsOutgoing ? (bx1 - BubblePadX - textW) : (bx0 + BubblePadX);
                surf.CompositeParagraph(bodyParas[i], bodyX, bodyY);

                curY = by1 + RowGap;
            }

            // Bottom composer row matching ShowcaseUIFactory CreateTextInput + CreateButton(activeStyle: true).
            const float sendBtnW = 78f;
            const float compGap = 10f;
            float inputX0 = stageX0;
            float inputX1 = stageX1 - sendBtnW - compGap;
            surf.FillRoundedRect(inputX0, composerY0, inputX1, composerY1, 10f, StageBg, BorderStrong, 1f);

            // Korean Hangul input (project direct translation of "Good night, good night! Parting is such sweet sorrow...")
            using (var pInput = EngineHost.BuildParagraph(
                "<p>잘 자요, 잘 자요! 이별은 이토록 달콤한 슬픔이네요…</p>",
                "ko", 15.5f, KaiFams, TextPrimaryColor, weight: 400, lineHeight: 1.2f, maxWidth: inputX1 - inputX0 - 32f))
            {
                float ix = inputX0 + 14f;
                float iy = composerY0 + (ComposerH - pInput.Height) * 0.5f;
                surf.CompositeParagraph(pInput, ix, iy);

                float caretX = ix + pInput.MaxIntrinsicWidth + 2.5f;
                surf.FillRoundedRect(caretX, composerY0 + 11f, caretX + 2f, composerY1 - 11f, 1f, AccentVivid);
            }

            float btnX0 = inputX1 + compGap;
            float btnX1 = stageX1;
            surf.FillRoundedRect(btnX0, composerY0, btnX1, composerY1, 8f, AccentSoft, Accent, 1f);
            using (var pSend = EngineHost.BuildParagraph(
                "<p>Send</p>", "en-US", 14.0f, SansFams, TextPrimaryColor, weight: 600, lineHeight: 1.15f, maxWidth: 70f))
            {
                float sx = btnX0 + (sendBtnW - pSend.MaxIntrinsicWidth) * 0.5f;
                float sy = composerY0 + (ComposerH - pSend.Height) * 0.5f;
                surf.CompositeParagraph(pSend, sx, sy);
            }

            surf.StrokeRect(0, 0, W, H, Border, 1);

            foreach (var p in bodyParas) p.Dispose();
            foreach (var p in speakerParas) p.Dispose();

            var outPng = System.IO.Path.Combine(outDir, "preview-chat-scene.png");
            EngineHost.WriteStraightRgbaPng(outPng, W, H, surf.Rgba);
            Console.WriteLine($"Wrote {outPng} ({W}x{H}, {new FileInfo(outPng).Length:N0} B)");
            return 0;
        }
    }
}
