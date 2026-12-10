#nullable enable
using System;
using System.Reflection;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Model;
using Milestro.RichTextParser;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Demo.Showcase.Pages
{
    public sealed class VerticalWritingPage : ShowcasePageBase, IDisposable
    {
        private enum VerticalLanguage
        {
            Japanese,
            TraditionalChinese
        }

        private const string JapaneseResourcePath = "Demo/Examples/vertical-rl-ja-example";
        private const string TraditionalChineseResourcePath = "Demo/Examples/vertical-rl-zh-Hant-example";

        private static readonly FieldInfo? s_textScrollbarTextBlockField =
            typeof(TextScrollbar).GetField("m_textBlock", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo? s_textScrollbarHorizontalField =
            typeof(TextScrollbar).GetField("m_horizontalScrollbar", BindingFlags.Instance | BindingFlags.NonPublic);

        private ShowcaseUIFactory? m_ui;
        private TextBlock? m_headerTitle;
        private TextBlock? m_headerLead;

        private Button? m_jaTabButton;
        private TextLabel? m_jaTabLabel;
        private Button? m_zhHantTabButton;
        private TextLabel? m_zhHantTabLabel;
        private Button? m_verticalRlTabButton;
        private Button? m_verticalLrTabButton;
        private Button? m_inspVerticalRlButton;
        private Button? m_inspVerticalLrButton;

        private RectTransform? m_verticalContainerRect;
        private LayoutElement? m_verticalContainerLayout;
        private TextBlock? m_verticalTextBlock;
        private TextBlockRenderTextureProducer? m_verticalProducer;

        // Inspector references
        private TextBlock? m_verticalSectionTitle;
        private Slider? m_heightSlider;
        private TextLabel? m_heightLabel;
        private TextLabel? m_fontSizeLabel;

        private VerticalLanguage m_activeLanguage = VerticalLanguage.Japanese;
        private WritingMode m_activeWritingMode = WritingMode.VerticalRl;
        private float m_containerHeight = 380f;
        private string m_jaSample = string.Empty;
        private string m_zhHantSample = string.Empty;

        public override string PageId => "vertical";
        public override string NavTitleKey => "nav.vertical";
        public override string InspectorTag => m_activeWritingMode == WritingMode.VerticalLr ? "VerticalLr" : "VerticalRl";

        public override void Build(RectTransform parent, ShowcaseUIFactory ui)
        {
            m_ui = ui;
            m_jaSample = LoadVerticalSample(JapaneseResourcePath, FallbackJapaneseXml);
            m_zhHantSample = LoadVerticalSample(TraditionalChineseResourcePath, FallbackTraditionalChineseXml);

            var root = CreatePageRoot(parent);

            ui.CreatePageHeader(
                root,
                "03 · East Asian Vertical-RL / LR & Ruby",
                "page.vertical.title",
                "page.vertical.lead",
                out m_headerTitle,
                out m_headerLead);

            // Language & writing-mode tabs (wrapping flow row)
            var tabBar = ui.CreateFlowRow(root, "VerticalLangTabBar", spacingX: 8f, spacingY: 8f);

            m_jaTabButton = ui.CreateButton(
                tabBar,
                "Tab_JA",
                ShowcaseLocalization.T("tab.vertical.ja"),
                () => SelectLanguage(VerticalLanguage.Japanese),
                activeStyle: m_activeLanguage == VerticalLanguage.Japanese);
            m_jaTabLabel = m_jaTabButton.GetComponentInChildren<TextLabel>(true);

            m_zhHantTabButton = ui.CreateButton(
                tabBar,
                "Tab_ZhHant",
                ShowcaseLocalization.T("tab.vertical.zhHant"),
                () => SelectLanguage(VerticalLanguage.TraditionalChinese),
                activeStyle: m_activeLanguage == VerticalLanguage.TraditionalChinese);
            m_zhHantTabLabel = m_zhHantTabButton.GetComponentInChildren<TextLabel>(true);

            m_verticalRlTabButton = ui.CreateButton(
                tabBar,
                "Mode_VerticalRl",
                ShowcaseLocalization.T("chip.writingMode.rl"),
                () => SelectWritingMode(WritingMode.VerticalRl),
                activeStyle: m_activeWritingMode == WritingMode.VerticalRl);

            m_verticalLrTabButton = ui.CreateButton(
                tabBar,
                "Mode_VerticalLr",
                ShowcaseLocalization.T("chip.writingMode.lr"),
                () => SelectWritingMode(WritingMode.VerticalLr),
                activeStyle: m_activeWritingMode == WritingMode.VerticalLr);

            // Single fixed-height vertical viewport surface (no nested outer card wrapper)
            m_verticalContainerRect = ui.CreatePanel(root, "VerticalViewport", ui.Palette.Card, ShowcaseTheme.RoundedRectSprite(10, false));
            m_verticalContainerRect.sizeDelta = new Vector2(0f, m_containerHeight);
            ui.CreateBorderOverlay(m_verticalContainerRect, 10, ui.Palette.Border);

            m_verticalContainerLayout = m_verticalContainerRect.gameObject.AddComponent<LayoutElement>();
            m_verticalContainerLayout.minWidth = 0f;
            m_verticalContainerLayout.minHeight = m_containerHeight;
            m_verticalContainerLayout.preferredHeight = m_containerHeight;
            m_verticalContainerLayout.flexibleWidth = 1f;

            var textGo = new GameObject("VerticalTextBlock", typeof(RectTransform));
            textGo.layer = m_verticalContainerRect.gameObject.layer;
            var textRect = (RectTransform)textGo.transform;
            textRect.SetParent(m_verticalContainerRect, false);
            ShowcaseUIFactory.SetInsets(textRect, new Vector2(16f, 20f), new Vector2(-16f, -14f));
            textGo.SetActive(false);

            m_verticalProducer = textGo.AddComponent<TextBlockRenderTextureProducer>();
            m_verticalProducer.content = m_jaSample;
            m_verticalProducer.richTextParserId = XmlRichTextParser.Id;
            m_verticalProducer.enableAutoFontSize = false;
            m_verticalProducer.wrapMode = TextBlockWrapMode.Wrap;
            m_verticalProducer.textOverflow = TextOverflow.Overflow;
            m_verticalProducer.paragraphStyle.writingMode = m_activeWritingMode;
            m_verticalProducer.paragraphStyle.textAlign = TextAlign.Start;
            m_verticalProducer.paragraphStyle.paragraphSpacing = 14f;
            m_verticalProducer.textStyle.size = ShowcaseSharedState.FontSize;
            m_verticalProducer.textStyle.textColor = ui.Palette.TextPrimary;
            m_verticalProducer.textStyle.lineHeight = 1.6f;
            m_verticalProducer.textStyle.locale = "ja";

            m_verticalTextBlock = textGo.AddComponent<TextBlock>();
            m_verticalTextBlock.raycastTarget = true;

            var horizontalScrollbar = CreateHorizontalScrollbar(m_verticalContainerRect, ui);
            var textScrollbar = textGo.AddComponent<TextScrollbar>();
            BindHorizontalTextScrollbar(textScrollbar, m_verticalTextBlock, horizontalScrollbar);

            textGo.SetActive(true);
            ShowcaseSharedState.OnFontSizeChanged += HandleSharedFontSizeChanged;
        }

        public void Dispose()
        {
            ShowcaseSharedState.OnFontSizeChanged -= HandleSharedFontSizeChanged;
        }

        private void HandleSharedFontSizeChanged(float newSize)
        {
            if (m_verticalProducer != null)
            {
                m_verticalProducer.textStyle.size = newSize;
            }
        }

        public override void BuildInspector(RectTransform inspectorContainer, ShowcaseUIFactory ui)
        {
            m_ui = ui;

            var body = ui.CreateInspectorSection(inspectorContainer, "insp.vertical");
            var section = body.parent;
            if (section != null)
            {
                var t = section.Find("SectionTitle");
                if (t != null) m_verticalSectionTitle = t.GetComponent<TextBlock>();
            }

            var modeRow = ui.CreateInspectorChipRow(body, new (string label, Action onClick, bool active)[]
            {
                (ShowcaseLocalization.T("chip.writingMode.rl"), () => SelectWritingMode(WritingMode.VerticalRl), m_activeWritingMode == WritingMode.VerticalRl),
                (ShowcaseLocalization.T("chip.writingMode.lr"), () => SelectWritingMode(WritingMode.VerticalLr), m_activeWritingMode == WritingMode.VerticalLr)
            });
            var chip0 = modeRow.Find("Chip_0");
            if (chip0 != null) m_inspVerticalRlButton = chip0.GetComponent<Button>();
            var chip1 = modeRow.Find("Chip_1");
            if (chip1 != null) m_inspVerticalLrButton = chip1.GetComponent<Button>();

            m_heightSlider = ui.CreateInspectorSlider(
                body,
                "insp.containerHeight",
                240f,
                520f,
                m_containerHeight,
                v => $"{v:0}px",
                v =>
                {
                    m_containerHeight = Mathf.Round(v);
                    ApplyContainerHeight(m_containerHeight);
                },
                wholeNumbers: true);
            m_heightLabel = FindSliderNameLabel(m_heightSlider);

            ui.CreateSharedFontSizeSlider(
                body,
                newSize =>
                {
                    if (m_verticalProducer != null)
                    {
                        m_verticalProducer.textStyle.size = newSize;
                    }
                },
                out m_fontSizeLabel);
        }

        public override void RefreshLocalization()
        {
            if (m_headerTitle != null) m_headerTitle.Text = ShowcaseLocalization.T("page.vertical.title");
            if (m_headerLead != null) m_headerLead.Text = ShowcaseLocalization.T("page.vertical.lead");
            if (m_jaTabLabel != null) m_jaTabLabel.Text = ShowcaseLocalization.T("tab.vertical.ja");
            if (m_zhHantTabLabel != null) m_zhHantTabLabel.Text = ShowcaseLocalization.T("tab.vertical.zhHant");
            var rlText = ShowcaseLocalization.T("chip.writingMode.rl");
            var lrText = ShowcaseLocalization.T("chip.writingMode.lr");
            SetButtonLabel(m_verticalRlTabButton, rlText);
            SetButtonLabel(m_verticalLrTabButton, lrText);
            SetButtonLabel(m_inspVerticalRlButton, rlText);
            SetButtonLabel(m_inspVerticalLrButton, lrText);
            if (m_verticalSectionTitle != null) m_verticalSectionTitle.Text = ShowcaseLocalization.T("insp.vertical");
            if (m_heightLabel != null) m_heightLabel.Text = ShowcaseLocalization.T("insp.containerHeight");
            if (m_fontSizeLabel != null) m_fontSizeLabel.Text = ShowcaseLocalization.T("insp.fontSize");
        }

        private static void SetButtonLabel(Button? button, string text)
        {
            var lbl = button != null ? button.GetComponentInChildren<TextLabel>(true) : null;
            if (lbl != null) lbl.Text = text;
        }

        private void SelectLanguage(VerticalLanguage lang)
        {
            m_activeLanguage = lang;

            if (m_ui != null)
            {
                if (m_jaTabButton != null) m_ui.SetButtonActiveStyle(m_jaTabButton, lang == VerticalLanguage.Japanese);
                if (m_zhHantTabButton != null) m_ui.SetButtonActiveStyle(m_zhHantTabButton, lang == VerticalLanguage.TraditionalChinese);
            }

            if (m_verticalProducer != null)
            {
                m_verticalProducer.textStyle.locale = lang == VerticalLanguage.Japanese ? "ja" : "zh-Hant";
                m_verticalProducer.content = lang == VerticalLanguage.Japanese ? m_jaSample : m_zhHantSample;
                m_verticalProducer.scrollX = 0f;
            }
        }

        private void SelectWritingMode(WritingMode mode)
        {
            if (mode != WritingMode.VerticalRl && mode != WritingMode.VerticalLr)
            {
                return;
            }

            m_activeWritingMode = mode;

            if (m_ui != null)
            {
                var isRl = mode == WritingMode.VerticalRl;
                if (m_verticalRlTabButton != null) m_ui.SetButtonActiveStyle(m_verticalRlTabButton, isRl);
                if (m_verticalLrTabButton != null) m_ui.SetButtonActiveStyle(m_verticalLrTabButton, !isRl);
                if (m_inspVerticalRlButton != null) m_ui.SetButtonActiveStyle(m_inspVerticalRlButton, isRl);
                if (m_inspVerticalLrButton != null) m_ui.SetButtonActiveStyle(m_inspVerticalLrButton, !isRl);
            }

            if (m_verticalProducer != null)
            {
                m_verticalProducer.paragraphStyle.writingMode = mode;
            }
        }

        private void ApplyContainerHeight(float height)
        {
            if (m_verticalContainerLayout != null)
            {
                m_verticalContainerLayout.minHeight = height;
                m_verticalContainerLayout.preferredHeight = height;
            }

            if (m_verticalContainerRect != null)
            {
                m_verticalContainerRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            }

            if (Root != null)
            {
                LayoutRebuilder.MarkLayoutForRebuild(Root);
            }
        }

        private static Scrollbar CreateHorizontalScrollbar(Transform parent, ShowcaseUIFactory ui)
        {
            var sbRect = ui.CreatePanel(parent, "HorizontalScrollbar", ui.Palette.ScrollTrack, ShowcaseTheme.RoundedRectSprite(3, false));
            sbRect.anchorMin = new Vector2(0f, 0f);
            sbRect.anchorMax = new Vector2(1f, 0f);
            sbRect.pivot = new Vector2(0.5f, 0f);
            sbRect.sizeDelta = new Vector2(-24f, 6f);
            sbRect.anchoredPosition = new Vector2(0f, 5f);

            var slidingAreaGo = new GameObject("SlidingArea", typeof(RectTransform));
            slidingAreaGo.layer = sbRect.gameObject.layer;
            var slidingArea = (RectTransform)slidingAreaGo.transform;
            slidingArea.SetParent(sbRect, false);
            ShowcaseUIFactory.SetFullStretch(slidingArea);

            var handle = ui.CreatePanel(slidingArea, "Handle", ui.Palette.ScrollThumb, ShowcaseTheme.RoundedRectSprite(3, false));
            handle.sizeDelta = Vector2.zero;
            handle.anchoredPosition = Vector2.zero;

            var scrollbar = sbRect.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handle.GetComponent<Image>();
            scrollbar.direction = Scrollbar.Direction.LeftToRight;
            scrollbar.size = 1f;
            return scrollbar;
        }

        private static void BindHorizontalTextScrollbar(TextScrollbar textScrollbar, TextBlock block, Scrollbar horizontalScrollbar)
        {
            s_textScrollbarTextBlockField?.SetValue(textScrollbar, block);
            s_textScrollbarHorizontalField?.SetValue(textScrollbar, horizontalScrollbar);
        }

        private static string LoadVerticalSample(string resourcePath, string fallback)
        {
            var asset = Resources.Load<TextAsset>(resourcePath);
            if (asset == null || string.IsNullOrWhiteSpace(asset.text))
            {
                return fallback;
            }

            // Strip the outer <font size="32">...</font> wrapper so the Inspector Font Size slider
            // dynamically controls the base font size of the vertical specimen.
            var trimmed = asset.text.Trim();
            const string prefix = "<font size=\"32\">";
            const string suffix = "</font>";
            if (trimmed.StartsWith(prefix, StringComparison.Ordinal) &&
                trimmed.EndsWith(suffix, StringComparison.Ordinal))
            {
                return trimmed.Substring(prefix.Length, trimmed.Length - prefix.Length - suffix.Length);
            }

            return trimmed;
        }

        private static TextLabel? FindSliderNameLabel(Slider? slider)
        {
            if (slider == null || slider.transform.parent == null) return null;
            var labelRow = slider.transform.parent.Find("LabelRow");
            if (labelRow == null) return null;
            var nameTransform = labelRow.Find("Name");
            return nameTransform != null ? nameTransform.GetComponent<TextLabel>() : null;
        }

        private const string FallbackJapaneseXml =
            "<span lang=\"ja\">" +
            "<p><font color=\"#7dd3fc\" weight=\"700\">Milestro 縦書き見本帳</font></p>" +
            "<p>文字は上から下へ、列は右から左へ進みます。<ruby>縦組<rt>たてぐみ</rt></ruby>とルビの基本表示です。</p>" +
            "<p>縦中横の日付：<span style=\"text-combine-upright: all\">2026</span>年<span style=\"text-combine-upright: all\">11</span>月<span style=\"text-combine-upright: all\">01</span>日・第<span style=\"text-combine-upright: all\">12</span>回。</p>" +
            "</span>";

        private const string FallbackTraditionalChineseXml =
            "<span lang=\"zh-Hant\">" +
            "<p><font color=\"#7dd3fc\" weight=\"700\">Milestro 直排展示</font></p>" +
            "<p>文字由上而下，欄由右向左排列。調整容器高度可觀察自動換欄與橫向捲動。</p>" +
            "<p>縱中橫日期：<span style=\"text-combine-upright: all\">2026</span>年<span style=\"text-combine-upright: all\">11</span>月<span style=\"text-combine-upright: all\">01</span>日・第<span style=\"text-combine-upright: all\">12</span>回。</p>" +
            "</span>";
    }
}
