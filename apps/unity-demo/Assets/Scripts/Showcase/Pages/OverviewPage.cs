#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Model;
using Milestro.RichTextParser;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Demo.Showcase.Pages
{
    public sealed class OverviewPage : ShowcasePageBase, IDisposable
    {
        private readonly Action<string>? m_onJumpToPage;

        private ShowcaseUIFactory? m_ui;
        private TextBlock? m_headerTitle;
        private TextBlock? m_headerLead;
        private TextBlock? m_specimenSectionTitle;
        private TextBlock? m_weightsSectionTitle;
        private TextBlock? m_colorsSectionTitle;
        private TextBlock? m_exploreSectionTitle;
        private TextBlock? m_communitySectionTitle;
        private TextLabel? m_qqGroupButtonLabel;
        private TextLabel? m_milthmButtonLabel;

        private TextBlock? m_specimenBlock;
        private TextBlockRenderTextureProducer? m_specimenProducer;

        private TextBlock? m_weightsBlock;
        private TextBlockRenderTextureProducer? m_weightsProducer;
        private TextLabel? m_weightSliderNameLabel;

        private TextBlock? m_colorsBlock;
        private TextBlockRenderTextureProducer? m_colorsProducer;
        private TextLabel? m_lightnessNameLabel;
        private TextLabel? m_chromaNameLabel;
        private TextLabel? m_hueNameLabel;

        private readonly List<(string titleKey, string descKey, TextBlock titleBlock, TextBlock descBlock)> m_featureTiles = new();

        // Inspector references
        private TextBlock? m_presetsSectionTitle;
        private TextBlock? m_typoSectionTitle;
        private readonly Dictionary<string, (Button button, TextLabel? label, string key)> m_presetButtons = new();
        private TextLabel? m_fontSizeLabel;
        private Slider? m_lineHeightSlider;
        private TextLabel? m_lineHeightLabel;
        private Toggle? m_chwsToggle;
        private TextLabel? m_chwsLabel;

        // Live typography & interactive specimen state
        private float m_lineHeight = 1.65f;
        private bool m_chwsEnabled = true;
        private string m_activePreset = "book";
        private bool m_applyingPreset;

        private int m_interactiveWeight = 520;
        private int m_oklchLightness = 58;
        private float m_oklchChroma = 0.16f;
        private int m_oklchHue = 235;

        public override string PageId => "overview";
        public override string NavTitleKey => "nav.overview";
        public override string InspectorTag => "Overview";

        public OverviewPage(Action<string>? onJumpToPage = null)
        {
            m_onJumpToPage = onJumpToPage;
        }

        public override void Build(RectTransform parent, ShowcaseUIFactory ui)
        {
            m_ui = ui;
            m_oklchLightness = ui.Palette.IsDark ? 75 : 56;

            var root = CreatePageRoot(parent);

            ui.CreatePageHeader(
                root,
                string.Empty,
                "page.overview.title",
                "page.overview.lead",
                out m_headerTitle,
                out m_headerLead);

            // Section 1: Multilingual Reading Specimen (flows directly on stage, no island box)
            ui.CreateCard(
                root,
                "card.overview.specimen",
                null,
                out var specimenBody,
                out m_specimenSectionTitle);

            m_specimenBlock = ui.CreateTextBlock(
                specimenBody,
                "SpecimenText",
                BuildSpecimenXml(m_chwsEnabled),
                ShowcaseSharedState.FontSize,
                ui.Palette.TextPrimary,
                richText: true,
                weight: FontWeight.Normal);

            m_specimenProducer = m_specimenBlock.GetComponent<TextBlockRenderTextureProducer>();
            m_specimenProducer.richTextParserId = XmlRichTextParser.Id;
            m_specimenProducer.textStyle.size = ShowcaseSharedState.FontSize;
            m_specimenProducer.textStyle.lineHeight = m_lineHeight;
            m_specimenProducer.paragraphStyle.textAutospace = TextAutospace.Normal;
            m_specimenProducer.paragraphStyle.paragraphSpacing = 10f;

            ui.CreateDivider(root);

            // Section 2: Interactive Continuous Font Weight (100–1000)
            ui.CreateCard(
                root,
                "card.overview.weights",
                null,
                out var weightsBody,
                out m_weightsSectionTitle);

            var weightSlider = ui.CreateInspectorSlider(
                weightsBody,
                "ctrl.fontWeight",
                100f,
                1000f,
                m_interactiveWeight,
                v => $"{v:0}",
                v =>
                {
                    m_interactiveWeight = Mathf.Clamp(Mathf.RoundToInt(v), 100, 1000);
                    RefreshWeightsSpecimen();
                },
                wholeNumbers: true);
            m_weightSliderNameLabel = FindSliderNameLabel(weightSlider);

            m_weightsBlock = ui.CreateTextBlock(
                weightsBody,
                "InteractiveWeightsText",
                BuildWeightsXml(m_interactiveWeight),
                ShowcaseSharedState.FontSize,
                ui.Palette.TextPrimary,
                richText: true,
                weight: FontWeight.Normal);
            m_weightsProducer = m_weightsBlock.GetComponent<TextBlockRenderTextureProducer>();
            m_weightsProducer.richTextParserId = XmlRichTextParser.Id;
            m_weightsProducer.textStyle.lineHeight = 1.6f;
            m_weightsProducer.paragraphStyle.paragraphSpacing = 8f;

            ui.CreateDivider(root);

            // Section 3: Interactive OKLCH & OKLab Perceptual Color Spaces
            ui.CreateCard(
                root,
                "card.overview.colors",
                null,
                out var colorsBody,
                out m_colorsSectionTitle);

            var colorSlidersRow = CreateHorizontalRow(colorsBody, "OklchSlidersRow", 16f, forceExpandWidth: true);

            var lCol = CreateSliderColumn(colorSlidersRow, "Col_L");
            var lSlider = ui.CreateInspectorSlider(
                lCol,
                "ctrl.oklchLightness",
                35f,
                88f,
                m_oklchLightness,
                v => $"{v:0}%",
                v =>
                {
                    m_oklchLightness = Mathf.RoundToInt(v);
                    RefreshColorsSpecimen();
                },
                wholeNumbers: true);
            m_lightnessNameLabel = FindSliderNameLabel(lSlider);

            var cCol = CreateSliderColumn(colorSlidersRow, "Col_C");
            var cSlider = ui.CreateInspectorSlider(
                cCol,
                "ctrl.oklchChroma",
                0f,
                0.26f,
                m_oklchChroma,
                v => v.ToString("0.00", CultureInfo.InvariantCulture),
                v =>
                {
                    m_oklchChroma = v;
                    RefreshColorsSpecimen();
                });
            m_chromaNameLabel = FindSliderNameLabel(cSlider);

            var hCol = CreateSliderColumn(colorSlidersRow, "Col_H");
            var hSlider = ui.CreateInspectorSlider(
                hCol,
                "ctrl.oklchHue",
                0f,
                360f,
                m_oklchHue,
                v => $"{v:0}°",
                v =>
                {
                    m_oklchHue = Mathf.RoundToInt(v);
                    RefreshColorsSpecimen();
                },
                wholeNumbers: true);
            m_hueNameLabel = FindSliderNameLabel(hSlider);

            m_colorsBlock = ui.CreateTextBlock(
                colorsBody,
                "InteractiveColorsText",
                BuildColorsXml(m_oklchLightness, m_oklchChroma, m_oklchHue, ui.Palette.IsDark),
                ShowcaseSharedState.FontSize * 0.95f,
                ui.Palette.TextPrimary,
                richText: true,
                weight: FontWeight.Normal);
            m_colorsProducer = m_colorsBlock.GetComponent<TextBlockRenderTextureProducer>();
            m_colorsProducer.richTextParserId = XmlRichTextParser.Id;
            m_colorsProducer.textStyle.lineHeight = 1.65f;
            m_colorsProducer.paragraphStyle.paragraphSpacing = 8f;

            ui.CreateDivider(root);

            // Section 4: Quiet Feature Directory (no island boxes)
            ui.CreateCard(
                root,
                "card.overview.explore",
                null,
                out var exploreBody,
                out m_exploreSectionTitle);
            BuildFeatureDirectory(exploreBody, ui);

            ui.CreateDivider(root);

            // Section 5: Community & Links
            ui.CreateCard(
                root,
                "card.overview.community",
                null,
                out var communityBody,
                out m_communitySectionTitle);
            var communityRow = ui.CreateFlowRow(communityBody, "CommunityLinksRow", spacingX: 10f, spacingY: 8f);
            ui.CreateButton(
                communityRow,
                "Link_GitHub",
                "GitHub",
                () => Application.OpenURL("https://github.com/MorizeroDev/Milestro"),
                activeStyle: false,
                fontSize: 13f);
            var qqBtn = ui.CreateButton(
                communityRow,
                "Link_QQGroup",
                ShowcaseLocalization.T("topbar.qqGroup"),
                () => Application.OpenURL("https://qm.qq.com/q/t7100Tmifm"),
                activeStyle: false,
                fontSize: 13f);
            m_qqGroupButtonLabel = qqBtn.GetComponentInChildren<TextLabel>(true);
            ui.CreateButton(
                communityRow,
                "Link_Discord",
                "Discord",
                () => Application.OpenURL("https://discord.gg/milthm"),
                activeStyle: false,
                fontSize: 13f);
            var milthmBtn = ui.CreateButton(
                communityRow,
                "Link_Milthm",
                ShowcaseLocalization.T("link.milthmMainProject"),
                () => Application.OpenURL("https://milthm.com"),
                activeStyle: false,
                fontSize: 13f);
            m_milthmButtonLabel = milthmBtn.GetComponentInChildren<TextLabel>(true);

            ShowcaseSharedState.OnFontSizeChanged += HandleSharedFontSizeChanged;
        }

        public void Dispose()
        {
            ShowcaseSharedState.OnFontSizeChanged -= HandleSharedFontSizeChanged;
        }

        public override void BuildInspector(RectTransform inspectorContainer, ShowcaseUIFactory ui)
        {
            m_ui = ui;

            // Section 1: Typography Presets
            var presetsBody = ui.CreateInspectorSection(inspectorContainer, "insp.presets");
            m_presetsSectionTitle = FindSectionTitle(presetsBody);

            m_presetButtons.Clear();
            CreateCustomChipRow(
                presetsBody,
                ui,
                new[]
                {
                    ("book", "insp.preset.book", (Action)(() => ApplyPreset("book", 20f, 1.75f, true))),
                    ("compact", "insp.preset.compact", (Action)(() => ApplyPreset("compact", 17f, 1.45f, true))),
                    ("poster", "insp.preset.poster", (Action)(() => ApplyPreset("poster", 26f, 1.45f, true))),
                });
            UpdatePresetChipVisuals();

            // Section 2: Typography controls (shared font size across all tabs)
            var typoBody = ui.CreateInspectorSection(inspectorContainer, "insp.typo");
            m_typoSectionTitle = FindSectionTitle(typoBody);

            ui.CreateSharedFontSizeSlider(
                typoBody,
                newSize =>
                {
                    ApplyFontSizeToSpecimens(newSize);
                    if (!m_applyingPreset)
                    {
                        m_activePreset = string.Empty;
                        UpdatePresetChipVisuals();
                    }
                },
                out m_fontSizeLabel);

            m_lineHeightSlider = ui.CreateInspectorSlider(
                typoBody,
                "insp.lineHeight",
                1.3f,
                2.2f,
                m_lineHeight,
                v => v.ToString("0.00", CultureInfo.InvariantCulture),
                v =>
                {
                    m_lineHeight = v;
                    if (m_specimenProducer != null)
                    {
                        m_specimenProducer.textStyle.lineHeight = m_lineHeight;
                    }
                    if (!m_applyingPreset)
                    {
                        m_activePreset = string.Empty;
                        UpdatePresetChipVisuals();
                    }
                });
            m_lineHeightLabel = FindSliderNameLabel(m_lineHeightSlider);

            m_chwsToggle = ui.CreateInspectorToggle(
                typoBody,
                "insp.chws",
                m_chwsEnabled,
                isOn =>
                {
                    m_chwsEnabled = isOn;
                    if (m_specimenProducer != null)
                    {
                        m_specimenProducer.content = BuildSpecimenXml(m_chwsEnabled);
                    }
                    if (!m_applyingPreset)
                    {
                        m_activePreset = string.Empty;
                        UpdatePresetChipVisuals();
                    }
                });
            m_chwsLabel = FindToggleNameLabel(m_chwsToggle);
        }

        public override void RefreshLocalization()
        {
            if (m_headerTitle != null) m_headerTitle.Text = ShowcaseLocalization.T("page.overview.title");
            if (m_headerLead != null) m_headerLead.Text = ShowcaseLocalization.T("page.overview.lead");
            if (m_specimenSectionTitle != null) m_specimenSectionTitle.Text = ShowcaseLocalization.T("card.overview.specimen");
            if (m_weightsSectionTitle != null) m_weightsSectionTitle.Text = ShowcaseLocalization.T("card.overview.weights");
            if (m_colorsSectionTitle != null) m_colorsSectionTitle.Text = ShowcaseLocalization.T("card.overview.colors");
            if (m_exploreSectionTitle != null) m_exploreSectionTitle.Text = ShowcaseLocalization.T("card.overview.explore");
            if (m_communitySectionTitle != null) m_communitySectionTitle.Text = ShowcaseLocalization.T("card.overview.community");
            if (m_qqGroupButtonLabel != null) m_qqGroupButtonLabel.Text = ShowcaseLocalization.T("topbar.qqGroup");
            if (m_milthmButtonLabel != null) m_milthmButtonLabel.Text = ShowcaseLocalization.T("link.milthmMainProject");

            if (m_weightSliderNameLabel != null) m_weightSliderNameLabel.Text = ShowcaseLocalization.T("ctrl.fontWeight");
            if (m_lightnessNameLabel != null) m_lightnessNameLabel.Text = ShowcaseLocalization.T("ctrl.oklchLightness");
            if (m_chromaNameLabel != null) m_chromaNameLabel.Text = ShowcaseLocalization.T("ctrl.oklchChroma");
            if (m_hueNameLabel != null) m_hueNameLabel.Text = ShowcaseLocalization.T("ctrl.oklchHue");

            var locale = ShowcaseLocalization.CurrentLocale;
            if (m_specimenProducer != null) m_specimenProducer.textStyle.locale = locale;
            if (m_weightsProducer != null) m_weightsProducer.textStyle.locale = locale;
            if (m_colorsProducer != null) m_colorsProducer.textStyle.locale = locale;

            for (var i = 0; i < m_featureTiles.Count; ++i)
            {
                var tile = m_featureTiles[i];
                if (tile.titleBlock != null) tile.titleBlock.Text = ShowcaseLocalization.T(tile.titleKey);
                if (tile.descBlock != null) tile.descBlock.Text = ShowcaseLocalization.T(tile.descKey);
            }

            if (m_presetsSectionTitle != null) m_presetsSectionTitle.Text = ShowcaseLocalization.T("insp.presets");
            if (m_typoSectionTitle != null) m_typoSectionTitle.Text = ShowcaseLocalization.T("insp.typo");

            foreach (var kv in m_presetButtons)
            {
                if (kv.Value.label != null)
                {
                    kv.Value.label.Text = ShowcaseLocalization.T(kv.Value.key);
                }
            }

            if (m_fontSizeLabel != null) m_fontSizeLabel.Text = ShowcaseLocalization.T("insp.fontSize");
            if (m_lineHeightLabel != null) m_lineHeightLabel.Text = ShowcaseLocalization.T("insp.lineHeight");
            if (m_chwsLabel != null) m_chwsLabel.Text = ShowcaseLocalization.T("insp.chws");
        }

        private void HandleSharedFontSizeChanged(float newSize)
        {
            ApplyFontSizeToSpecimens(newSize);
        }

        private void ApplyFontSizeToSpecimens(float fontSize)
        {
            if (m_specimenProducer != null)
            {
                m_specimenProducer.textStyle.size = fontSize;
            }

            if (m_weightsProducer != null)
            {
                m_weightsProducer.textStyle.size = fontSize;
            }

            if (m_colorsProducer != null)
            {
                m_colorsProducer.textStyle.size = Mathf.Max(14f, fontSize * 0.95f);
            }
        }

        private void RefreshWeightsSpecimen()
        {
            if (m_weightsProducer != null)
            {
                m_weightsProducer.content = BuildWeightsXml(m_interactiveWeight);
            }
        }

        private void RefreshColorsSpecimen()
        {
            if (m_colorsProducer != null && m_ui != null)
            {
                m_colorsProducer.content = BuildColorsXml(m_oklchLightness, m_oklchChroma, m_oklchHue, m_ui.Palette.IsDark);
            }
        }

        private void ApplyPreset(string presetId, float fontSize, float lineHeight, bool chws)
        {
            m_applyingPreset = true;
            try
            {
                m_activePreset = presetId;
                m_lineHeight = lineHeight;
                m_chwsEnabled = chws;

                ShowcaseSharedState.SetFontSize(fontSize);
                ApplyFontSizeToSpecimens(ShowcaseSharedState.FontSize);

                if (m_lineHeightSlider != null) m_lineHeightSlider.value = lineHeight;
                if (m_chwsToggle != null) m_chwsToggle.isOn = chws;

                if (m_specimenProducer != null)
                {
                    m_specimenProducer.textStyle.lineHeight = m_lineHeight;
                    m_specimenProducer.content = BuildSpecimenXml(m_chwsEnabled);
                }
            }
            finally
            {
                m_applyingPreset = false;
            }

            UpdatePresetChipVisuals();
        }

        private void UpdatePresetChipVisuals()
        {
            if (m_ui == null) return;
            foreach (var kv in m_presetButtons)
            {
                var isActive = string.Equals(kv.Key, m_activePreset, StringComparison.Ordinal);
                m_ui.SetButtonActiveStyle(kv.Value.button, isActive);
            }
        }

        private void CreateCustomChipRow(
            Transform parent,
            ShowcaseUIFactory ui,
            (string id, string labelKey, Action onClick)[] items)
        {
            var row = ui.CreateFlowRow(parent, "PresetChipRow", spacingX: 6f, spacingY: 6f);

            for (var i = 0; i < items.Length; ++i)
            {
                var item = items[i];
                var active = string.Equals(item.id, m_activePreset, StringComparison.Ordinal);
                var btn = ui.CreateButton(row, $"Preset_{item.id}", ShowcaseLocalization.T(item.labelKey), item.onClick, active, fontSize: 12.5f);
                if (btn.TryGetComponent<HorizontalLayoutGroup>(out var btnHlg))
                {
                    btnHlg.padding = new RectOffset(8, 8, 4, 4);
                }
                var le = btn.GetComponent<LayoutElement>();
                if (le != null)
                {
                    le.minHeight = 28f;
                    le.preferredHeight = 28f;
                }
                var lbl = btn.GetComponentInChildren<TextLabel>(true);
                m_presetButtons[item.id] = (btn, lbl, item.labelKey);
            }
        }

        private void BuildFeatureDirectory(RectTransform parent, ShowcaseUIFactory ui)
        {
            m_featureTiles.Clear();

            var row1 = CreateHorizontalRow(parent, "FeatureRow1", 20f, forceExpandWidth: true);
            CreateFeatureLink(row1, ui, "richtext", "tile.richtext.title", "tile.richtext.desc");
            CreateFeatureLink(row1, ui, "vertical", "tile.vertical.title", "tile.vertical.desc");

            var row2 = CreateHorizontalRow(parent, "FeatureRow2", 20f, forceExpandWidth: true);
            CreateFeatureLink(row2, ui, "input", "tile.input.title", "tile.input.desc");
            CreateFeatureLink(row2, ui, "world", "tile.world.title", "tile.world.desc");
        }

        private static RectTransform CreateHorizontalRow(Transform parent, string name, float spacing, bool forceExpandWidth)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);

            var hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childAlignment = TextAnchor.UpperLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = forceExpandWidth;
            hlg.childForceExpandHeight = false;

            return rect;
        }

        private static RectTransform CreateSliderColumn(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);

            var le = go.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;

            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            return rect;
        }

        private void CreateFeatureLink(
            Transform parent,
            ShowcaseUIFactory ui,
            string targetPageId,
            string titleKey,
            string descKey)
        {
            var item = ui.CreatePanel(parent, $"NavLink_{targetPageId}", Color.clear, ShowcaseTheme.RoundedRectSprite(8, false));

            var le = item.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;

            var vlg = item.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(8, 8, 8, 8);
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var bg = item.GetComponent<Image>();
            bg.color = new Color(ui.Palette.AccentSoft.r, ui.Palette.AccentSoft.g, ui.Palette.AccentSoft.b, 0f);

            var btn = item.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.pressedColor = Color.white;
            colors.fadeDuration = 0.08f;
            btn.colors = colors;
            btn.onClick.AddListener(() => m_onJumpToPage?.Invoke(targetPageId));

            var hoverTint = item.gameObject.AddComponent<FeatureLinkHoverVisual>();
            hoverTint.Initialize(bg, ui.Palette.AccentSoft);

            var titleBlock = ui.CreateTextBlock(
                item,
                "LinkTitle",
                ShowcaseLocalization.T(titleKey),
                15f,
                ui.Palette.AccentVivid,
                richText: false,
                weight: FontWeight.SemiBold);
            titleBlock.raycastTarget = false;

            var descBlock = ui.CreateTextBlock(
                item,
                "LinkDesc",
                ShowcaseLocalization.T(descKey),
                13.5f,
                ui.Palette.TextSecondary,
                richText: false,
                weight: FontWeight.Normal);
            descBlock.raycastTarget = false;

            m_featureTiles.Add((titleKey, descKey, titleBlock, descBlock));
        }

        private sealed class FeatureLinkHoverVisual : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
        {
            private Image? _bg;
            private Color _hoverColor;

            public void Initialize(Image bg, Color hoverColor)
            {
                _bg = bg;
                _hoverColor = hoverColor;
            }

            public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData eventData)
            {
                if (_bg != null) _bg.color = _hoverColor;
            }

            public void OnPointerExit(UnityEngine.EventSystems.PointerEventData eventData)
            {
                if (_bg != null) _bg.color = new Color(_hoverColor.r, _hoverColor.g, _hoverColor.b, 0f);
            }
        }

        private static string BuildSpecimenXml(bool chwsEnabled)
        {
            var chwsVal = chwsEnabled ? "1" : "0";
            return
                $"<span style=\"font-feature-settings: 'chws' {chwsVal}\">" +
                "<p>在 <b>Milestro</b> 中，「中文」、English 与 " +
                "<ruby>日本語<rt>にほんご</rt></ruby> 混排时会自动应用全角标点挤压（<code>chws</code>）与中西文微间距，无需手工插入空格。</p>" +
                "<p>例如：<ruby>東京<rt>とうきょう</rt></ruby>、<ruby>排版<rt>pái bǎn</rt></ruby>与 " +
                "<i>Skia + ICU + HarfBuzz</i> 可以在同一段落里完成字形塑形、字体回退与 Emoji（🌧️ 🎵）混排。</p>" +
                "</span>";
        }

        private static string BuildWeightsXml(int weight)
        {
            return
                "<p>" +
                $"<span face=\"&quot;Source Han Sans VF&quot;, system-ui\" fscale=\"1.25\" weight=\"{weight}\" style=\"font-variation-settings: 'wght' {weight}\">" +
                $"weight = {weight} · 无级字重与笔画层次 Variable Typography 2026" +
                "</span>" +
                "</p>" +
                "<p>" +
                "<font weight=\"100\">100 Thin</font> · " +
                "<font weight=\"300\">300 Light</font> · " +
                "<font weight=\"400\">400 Regular</font> · " +
                "<font weight=\"500\">500 Medium</font> · " +
                "<font weight=\"600\">600 SemiBold</font> · " +
                "<font weight=\"700\">700 Bold</font> · " +
                "<font weight=\"800\">800 ExtraBold</font> · " +
                "<font weight=\"1000\">1000 ExtraBlack</font>" +
                "</p>";
        }

        private static string BuildColorsXml(int lightnessPct, float chroma, int hueDeg, bool isDark)
        {
            var cStr = chroma.ToString("0.00", CultureInfo.InvariantCulture);
            var h1 = ((hueDeg % 360) + 360) % 360;
            var h2 = (h1 + 120) % 360;
            var h3 = (h1 + 240) % 360;
            var primary = $"oklch({lightnessPct}% {cStr} {h1})";
            var translucent = $"oklch({lightnessPct}% {cStr} {h1} / 55%)";
            var triadA = $"oklch({lightnessPct}% {cStr} {h2})";
            var triadB = $"oklch({lightnessPct}% {cStr} {h3})";

            var paletteL = isDark ? "75%" : "55%";
            var oklabL = isDark ? "0.74" : "0.56";

            const string gap = "\u00A0\u00A0 ";
            return
                "<p style=\"margin-top: 6px; margin-bottom: 10px\">" +
                $"<span style=\"white-space: nowrap\"><font color=\"{primary}\" weight=\"700\"><span fscale=\"1.12\">● {primary}</span></font></span>{gap}" +
                $"<span style=\"white-space: nowrap\"><font color=\"{translucent}\" weight=\"600\">● 55% Alpha</font></span>{gap}" +
                $"<span style=\"white-space: nowrap\"><font color=\"{triadA}\" weight=\"600\">● +120° ({h2}°)</font></span>{gap}" +
                $"<span style=\"white-space: nowrap\"><font color=\"{triadB}\" weight=\"600\">● +240° ({h3}°)</font></span>" +
                "</p>" +
                "<p style=\"margin-bottom: 6px\">" +
                $"<span style=\"white-space: nowrap\"><font color=\"oklch({paletteL} 0.16 230)\" weight=\"600\">● Sky  oklch({paletteL} 0.16 230)</font></span>{gap}" +
                $"<span style=\"white-space: nowrap\"><font color=\"oklch({paletteL} 0.16 155)\" weight=\"600\">● Mint  oklch({paletteL} 0.16 155)</font></span>{gap}" +
                $"<span style=\"white-space: nowrap\"><font color=\"oklch({paletteL} 0.16 70)\" weight=\"600\">● Amber  oklch({paletteL} 0.16 70)</font></span>" +
                "</p>" +
                "<p>" +
                $"<span style=\"white-space: nowrap\"><font color=\"oklch({paletteL} 0.18 335)\" weight=\"600\">● Rose  oklch({paletteL} 0.18 335)</font></span>{gap}" +
                $"<span style=\"white-space: nowrap\"><font color=\"oklab({oklabL} 0.11 -0.11)\" weight=\"600\">● Orchid  oklab({oklabL} 0.11 -0.11)</font></span>" +
                "</p>";
        }

        private static TextBlock? FindSectionTitle(RectTransform sectionBody)
        {
            var section = sectionBody.parent;
            if (section == null) return null;
            var t = section.Find("SectionTitle");
            return t != null ? t.GetComponent<TextBlock>() : null;
        }

        private static TextLabel? FindSliderNameLabel(Slider? slider)
        {
            if (slider == null || slider.transform.parent == null) return null;
            var labelRow = slider.transform.parent.Find("LabelRow");
            if (labelRow == null) return null;
            var nameTransform = labelRow.Find("Name");
            return nameTransform != null ? nameTransform.GetComponent<TextLabel>() : null;
        }

        private static TextLabel? FindToggleNameLabel(Toggle? toggle)
        {
            if (toggle == null || toggle.transform.parent == null) return null;
            var labelTransform = toggle.transform.parent.Find("Label");
            return labelTransform != null ? labelTransform.GetComponent<TextLabel>() : null;
        }
    }
}
