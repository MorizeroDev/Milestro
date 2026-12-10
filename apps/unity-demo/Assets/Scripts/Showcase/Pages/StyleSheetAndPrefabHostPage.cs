#nullable enable
using System;
using System.Collections.Generic;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Configuration;
using Milestro.Model;
using Milestro.ResourceManagement;
using Milestro.RichTextParser;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Demo.Showcase.Pages
{
    public sealed class StyleSheetAndPrefabHostPage : ShowcasePageBase, IDisposable
    {
        private enum StyleThemePreset
        {
            MilthmIce,
            AmberGlow,
            EmeraldMint
        }

        private const string TagKbd = "kbd";
        private const string TagTopic = "topic";
        private const string PlaceholderKeyInteractiveChip = "interactive-chip";
        private const string TopicHrefTemplate = "milestro://topic/{text}";

        private const string SchemeKeyboardMouse = "Keyboard&Mouse";
        private const string SchemeXbox = "Xbox";
        private const string SchemeDualSense = "DualShock";

        public override string PageId => "stylesheet";
        public override string NavTitleKey => "nav.stylesheet";
        public override string InspectorTag => "StyleSheet & Host";

        private ShowcaseUIFactory? m_ui;
        private TextBlock? m_headerTitle;
        private TextBlock? m_headerLead;

        // Card 1: Reactive MilestroStyleSheet, Custom Tag & AutoUrlEmailRangeRule
        private TextBlock? m_reactiveCardTitle;
        private readonly Dictionary<StyleThemePreset, (Button cardBtn, TextLabel? cardLbl, string key)> m_cardPresetButtons = new();
        private readonly Dictionary<StyleThemePreset, (Button inspBtn, TextLabel? inspLbl, string key)> m_inspPresetButtons = new();
        private TextBlock? m_reactiveTextBlock;
        private TextBlockRenderTextureProducer? m_reactiveProducer;
        private TextBlock? m_linkClickLogBlock;

        // Card 2: TextBlockPrefabHost & InputPromptService
        private TextBlock? m_prefabCardTitle;
        private readonly Dictionary<string, (Button cardBtn, TextLabel? cardLbl, string key)> m_cardSchemeButtons = new(StringComparer.Ordinal);
        private readonly Dictionary<string, (Button inspBtn, TextLabel? inspLbl, string key)> m_inspSchemeButtons = new(StringComparer.Ordinal);
        private TextBlock? m_prefabHostTextBlock;
        private TextBlockRenderTextureProducer? m_prefabHostProducer;
        private TextBlockPrefabHost? m_prefabHost;
        private RectTransform? m_prefabTemplate;
        private TextBlock? m_prefabTelemetryBlock;

        // Inspector references
        private TextBlock? m_inspTypoSectionTitle;
        private TextLabel? m_inspFontSizeLabel;
        private TextBlock? m_inspThemeSectionTitle;
        private TextBlock? m_inspRangeSectionTitle;
        private Toggle? m_inspAutoUrlToggle;
        private TextLabel? m_inspAutoUrlLabel;
        private TextBlock? m_inspSchemeSectionTitle;

        // Runtime Milestro resources & saved global state
        private MilestroStyleSheet? m_styleSheet;
        private AutoUrlEmailRangeRule? m_autoUrlRule;
        private readonly KbdTagHandler m_kbdHandler = new KbdTagHandler();
        private readonly TopicTagHandler m_topicHandler = new TopicTagHandler();

        private StyleThemePreset m_activePreset = StyleThemePreset.MilthmIce;
        private string m_activeScheme = SchemeKeyboardMouse;
        private bool m_autoUrlEnabled = true;
        private bool m_isRangeRuleAttached;
        private bool m_isPageVisible;
        private bool m_promptsInitialized;
        private string? m_previousGlobalScheme;
        private bool m_disposed;

        public override void Build(RectTransform parent, ShowcaseUIFactory ui)
        {
            m_ui = ui;
            var root = CreatePageRoot(parent);

            EnsureRuntimeResourcesInitialized(ui.Palette);

            ui.CreatePageHeader(
                root,
                null,
                "page.stylesheet.title",
                "page.stylesheet.lead",
                out m_headerTitle,
                out m_headerLead);

            BuildReactiveStyleSheetCard(root, ui);
            ui.CreateDivider(root);
            BuildPrefabHostAndActionCard(root, ui);

            ApplyStylePreset(m_activePreset);
            ApplyInputScheme(m_activeScheme);
        }

        private void EnsureRuntimeResourcesInitialized(ShowcaseThemePalette palette)
        {
            if (m_styleSheet == null)
            {
                m_styleSheet = ScriptableObject.CreateInstance<MilestroStyleSheet>();
                m_styleSheet.name = "ShowcaseReactiveStyleSheet";
                m_styleSheet.hideFlags = HideFlags.DontSave;
            }

            if (m_autoUrlRule == null)
            {
                m_autoUrlRule = new AutoUrlEmailRangeRule(underline: true, textColor: palette.AccentVivid);
            }

            EnsureCustomTagsRegistered();
            EnsurePromptsRegistered();
        }

        private void BuildReactiveStyleSheetCard(RectTransform root, ShowcaseUIFactory ui)
        {
            ui.CreateCard(
                root,
                "card.stylesheet.reactive",
                null,
                out var body,
                out m_reactiveCardTitle);

            var presetRow = CreateHorizontalRow(body, "ThemePresetRow", spacing: 8f);
            m_cardPresetButtons.Clear();

            AddCardPresetButton(presetRow, ui, StyleThemePreset.MilthmIce, "preset.stylesheet.ice");
            AddCardPresetButton(presetRow, ui, StyleThemePreset.AmberGlow, "preset.stylesheet.amber");
            AddCardPresetButton(presetRow, ui, StyleThemePreset.EmeraldMint, "preset.stylesheet.emerald");

            var surface = ui.CreatePanel(
                body,
                "ReactiveDocumentSurface",
                ui.Palette.Card,
                ShowcaseTheme.RoundedRectSprite(10, false));
            ui.CreateBorderOverlay(surface, 10, ui.Palette.Border);

            var surfaceLayout = surface.gameObject.AddComponent<VerticalLayoutGroup>();
            surfaceLayout.padding = new RectOffset(18, 18, 16, 16);
            surfaceLayout.childControlWidth = true;
            surfaceLayout.childControlHeight = true;
            surfaceLayout.childForceExpandWidth = true;
            surfaceLayout.childForceExpandHeight = false;

            var surfaceFitter = surface.gameObject.AddComponent<ContentSizeFitter>();
            surfaceFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // XML source stays 100% constant across all theme preset changes!
            m_reactiveTextBlock = ui.CreateTextBlock(
                surface,
                "ReactiveStyledTextBlock",
                ReactiveSampleXml,
                ShowcaseSharedState.FontSize,
                ui.Palette.TextPrimary,
                richText: true,
                weight: FontWeight.Normal);

            m_reactiveProducer = m_reactiveTextBlock.GetComponent<TextBlockRenderTextureProducer>();
            m_reactiveProducer.richTextParserId = XmlRichTextParser.Id;
            m_reactiveProducer.textStyle.lineHeight = 1.78f;
            m_reactiveProducer.paragraphStyle.paragraphSpacing = 10f;
            m_reactiveProducer.paragraphStyle.textAutospace = TextAutospace.Normal;

            m_reactiveTextBlock.styleSheet = m_styleSheet;
            m_reactiveTextBlock.raycastTarget = true;
            m_reactiveTextBlock.linkHoverColor = new Color(
                ui.Palette.AccentVivid.r,
                ui.Palette.AccentVivid.g,
                ui.Palette.AccentVivid.b,
                0.15f);
            m_reactiveTextBlock.linkHoverUnderlineColor = ui.Palette.AccentVivid;

            m_reactiveTextBlock.onLinkClicked.AddListener(args =>
            {
                var idPart = string.IsNullOrEmpty(args.Id) ? "(auto-detected)" : $"\"{args.Id}\"";
                SetLinkLogText($"[onLinkClicked] href=\"{args.Href}\" · id={idPart} · styleSheet.Version={m_styleSheet?.Version ?? 0}");
            });

            m_linkClickLogBlock = ui.CreateTextBlock(
                body,
                "LinkClickLogText",
                "[Link Log] Click a .topic link (milestro://topic/{text}) or auto-detected https:// / email range above.",
                13.5f,
                ui.Palette.TextMuted,
                richText: false,
                weight: FontWeight.Normal);
        }

        private void BuildPrefabHostAndActionCard(RectTransform root, ShowcaseUIFactory ui)
        {
            ui.CreateCard(
                root,
                "card.stylesheet.prefab",
                null,
                out var body,
                out m_prefabCardTitle);

            var schemeRow = CreateHorizontalRow(body, "InputSchemeRow", spacing: 8f);
            m_cardSchemeButtons.Clear();

            AddCardSchemeButton(schemeRow, ui, SchemeKeyboardMouse, "scheme.stylesheet.kbm");
            AddCardSchemeButton(schemeRow, ui, SchemeXbox, "scheme.stylesheet.xbox");
            AddCardSchemeButton(schemeRow, ui, SchemeDualSense, "scheme.stylesheet.dualsense");

            var surface = ui.CreatePanel(
                body,
                "PrefabHostSurface",
                ui.Palette.Card,
                ShowcaseTheme.RoundedRectSprite(10, false));
            ui.CreateBorderOverlay(surface, 10, ui.Palette.Border);

            var surfaceLayout = surface.gameObject.AddComponent<VerticalLayoutGroup>();
            surfaceLayout.padding = new RectOffset(18, 18, 16, 16);
            surfaceLayout.childControlWidth = true;
            surfaceLayout.childControlHeight = true;
            surfaceLayout.childForceExpandWidth = true;
            surfaceLayout.childForceExpandHeight = false;

            var surfaceFitter = surface.gameObject.AddComponent<ContentSizeFitter>();
            surfaceFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            m_prefabTemplate = BuildInactiveChipPrefabTemplate(root, ui);

            m_prefabHostTextBlock = ui.CreateTextBlock(
                surface,
                "PrefabHostTextBlock",
                PrefabHostAndActionXml,
                ShowcaseSharedState.FontSize,
                ui.Palette.TextPrimary,
                richText: true,
                weight: FontWeight.Normal);

            m_prefabHostProducer = m_prefabHostTextBlock.GetComponent<TextBlockRenderTextureProducer>();
            m_prefabHostProducer.richTextParserId = XmlRichTextParser.Id;
            m_prefabHostProducer.textStyle.lineHeight = 1.92f;
            m_prefabHostProducer.paragraphStyle.paragraphSpacing = 10f;
            m_prefabHostProducer.paragraphStyle.textAutospace = TextAutospace.Normal;

            m_prefabHostTextBlock.styleSheet = m_styleSheet;
            m_prefabHostTextBlock.raycastTarget = true;

            var receiver = m_prefabHostTextBlock.gameObject.AddComponent<InlinePrefabHostTelemetryReceiver>();
            receiver.OnTelemetryEvent = SetPrefabTelemetryText;

            m_prefabHost = m_prefabHostTextBlock.gameObject.AddComponent<TextBlockPrefabHost>();
            m_prefabHost.prefabs.Add(new PrefabBindingEntry(PlaceholderKeyInteractiveChip, m_prefabTemplate));
            m_prefabHost.RefreshBindings(force: true);

            m_prefabTelemetryBlock = ui.CreateTextBlock(
                body,
                "PrefabTelemetryText",
                $"[PrefabHost & InputPromptService] Scheme=\"{m_activeScheme}\" · Click the inline pooled UI button above.",
                13.5f,
                ui.Palette.TextMuted,
                richText: false,
                weight: FontWeight.Normal);
        }

        public override void BuildInspector(RectTransform inspectorContainer, ShowcaseUIFactory ui)
        {
            m_ui = ui;

            var typoBody = ui.CreateInspectorSection(inspectorContainer, "insp.typo");
            m_inspTypoSectionTitle = FindSectionTitle(typoBody);
            ui.CreateSharedFontSizeSlider(
                typoBody,
                v =>
                {
                    if (m_reactiveProducer != null) m_reactiveProducer.textStyle.size = v;
                    if (m_prefabHostProducer != null) m_prefabHostProducer.textStyle.size = v;
                    if (m_prefabHost != null) m_prefabHost.RefreshBindings(force: true);
                },
                out m_inspFontSizeLabel);

            // 1. StyleSheet Preset chips
            var themeBody = ui.CreateInspectorSection(inspectorContainer, "insp.stylesheet.theme");
            m_inspThemeSectionTitle = FindSectionTitle(themeBody);
            m_inspPresetButtons.Clear();

            var themeChipsRow = CreateVerticalOrWrappedChipStack(themeBody, "InspThemeChips");
            AddInspectorPresetButton(themeChipsRow, ui, StyleThemePreset.MilthmIce, "preset.stylesheet.ice");
            AddInspectorPresetButton(themeChipsRow, ui, StyleThemePreset.AmberGlow, "preset.stylesheet.amber");
            AddInspectorPresetButton(themeChipsRow, ui, StyleThemePreset.EmeraldMint, "preset.stylesheet.emerald");

            // 2. Auto URL/Email toggle
            var rangeBody = ui.CreateInspectorSection(inspectorContainer, "insp.stylesheet.rangeRules");
            m_inspRangeSectionTitle = FindSectionTitle(rangeBody);

            m_inspAutoUrlToggle = ui.CreateInspectorToggle(
                rangeBody,
                "insp.stylesheet.autoUrl",
                m_autoUrlEnabled,
                isOn =>
                {
                    m_autoUrlEnabled = isOn;
                    SyncRangeRuleAttachment();
                    SetLinkLogText(isOn
                        ? "[AutoUrlEmailRangeRule] Enabled — tagless http(s):// and user@domain ranges auto-linked."
                        : "[AutoUrlEmailRangeRule] Disabled — plain URLs and emails render as regular text.");
                });
            m_inspAutoUrlLabel = FindToggleNameLabel(m_inspAutoUrlToggle);

            // 3. Input Device Scheme chips
            var schemeBody = ui.CreateInspectorSection(inspectorContainer, "insp.stylesheet.inputScheme");
            m_inspSchemeSectionTitle = FindSectionTitle(schemeBody);
            m_inspSchemeButtons.Clear();

            var schemeChipsStack = CreateVerticalOrWrappedChipStack(schemeBody, "InspSchemeChips");
            AddInspectorSchemeButton(schemeChipsStack, ui, SchemeKeyboardMouse, "scheme.stylesheet.kbm");
            AddInspectorSchemeButton(schemeChipsStack, ui, SchemeXbox, "scheme.stylesheet.xbox");
            AddInspectorSchemeButton(schemeChipsStack, ui, SchemeDualSense, "scheme.stylesheet.dualsense");

            UpdatePresetButtonStyles();
            UpdateSchemeButtonStyles();
        }

        public override void OnShown()
        {
            base.OnShown();
            m_isPageVisible = true;
            EnsureCustomTagsRegistered();
            EnsurePromptsRegistered();
            InputPromptService.ActiveControlScheme = m_activeScheme;
            SyncRangeRuleAttachment();
            if (m_prefabHost != null)
            {
                m_prefabHost.RefreshBindings(force: true);
            }
        }

        public override void OnHidden()
        {
            m_isPageVisible = false;
            // Restore global RichTextConfiguration range rules so other showcase pages are unaffected.
            DetachRangeRule();
            base.OnHidden();
        }

        public override void RefreshLocalization()
        {
            if (m_headerTitle != null) m_headerTitle.Text = ShowcaseLocalization.T("page.stylesheet.title");
            if (m_headerLead != null) m_headerLead.Text = ShowcaseLocalization.T("page.stylesheet.lead");
            if (m_reactiveCardTitle != null) m_reactiveCardTitle.Text = ShowcaseLocalization.T("card.stylesheet.reactive");
            if (m_prefabCardTitle != null) m_prefabCardTitle.Text = ShowcaseLocalization.T("card.stylesheet.prefab");

            if (m_inspTypoSectionTitle != null) m_inspTypoSectionTitle.Text = ShowcaseLocalization.T("insp.typo");
            if (m_inspFontSizeLabel != null) m_inspFontSizeLabel.Text = ShowcaseLocalization.T("insp.fontSize");
            if (m_inspThemeSectionTitle != null) m_inspThemeSectionTitle.Text = ShowcaseLocalization.T("insp.stylesheet.theme");
            if (m_inspRangeSectionTitle != null) m_inspRangeSectionTitle.Text = ShowcaseLocalization.T("insp.stylesheet.rangeRules");
            if (m_inspAutoUrlLabel != null) m_inspAutoUrlLabel.Text = ShowcaseLocalization.T("insp.stylesheet.autoUrl");
            if (m_inspSchemeSectionTitle != null) m_inspSchemeSectionTitle.Text = ShowcaseLocalization.T("insp.stylesheet.inputScheme");

            foreach (var kv in m_cardPresetButtons)
            {
                if (kv.Value.cardLbl != null) kv.Value.cardLbl.Text = ShowcaseLocalization.T(kv.Value.key);
            }

            foreach (var kv in m_inspPresetButtons)
            {
                if (kv.Value.inspLbl != null) kv.Value.inspLbl.Text = ShowcaseLocalization.T(kv.Value.key);
            }

            foreach (var kv in m_cardSchemeButtons)
            {
                if (kv.Value.cardLbl != null) kv.Value.cardLbl.Text = ShowcaseLocalization.T(kv.Value.key);
            }

            foreach (var kv in m_inspSchemeButtons)
            {
                if (kv.Value.inspLbl != null) kv.Value.inspLbl.Text = ShowcaseLocalization.T(kv.Value.key);
            }

            var locale = ShowcaseLocalization.CurrentLocale;
            if (m_reactiveProducer != null) m_reactiveProducer.textStyle.locale = locale;
            if (m_prefabHostProducer != null) m_prefabHostProducer.textStyle.locale = locale;
        }

        public void Dispose()
        {
            if (m_disposed)
            {
                return;
            }

            m_disposed = true;
            m_isPageVisible = false;

            DetachRangeRule();
            RichTextTagRegistry.Unregister(TagKbd);
            RichTextTagRegistry.Unregister(TagTopic);

            if (m_promptsInitialized)
            {
                InputPromptService.ClearRegisteredPrompts();
                InputPromptService.ActiveControlScheme = m_previousGlobalScheme;
                m_promptsInitialized = false;
            }

            if (m_styleSheet != null)
            {
                DestroyUnityObject(m_styleSheet);
                m_styleSheet = null;
            }

            if (m_prefabTemplate != null)
            {
                DestroyUnityObject(m_prefabTemplate.gameObject);
                m_prefabTemplate = null;
            }
        }

        private void ApplyStylePreset(StyleThemePreset preset)
        {
            m_activePreset = preset;
            if (m_styleSheet == null)
            {
                return;
            }

            var isDark = m_ui == null || m_ui.Palette.IsDark;
            string pillCss;
            string highlightCss;
            string codeCss;
            string kbdCss;
            string topicCss;
            string actionCss;
            Color autoLinkColor;

            switch (preset)
            {
                case StyleThemePreset.AmberGlow:
                    pillCss = isDark
                        ? "color: #fde68a; background-color: rgba(245, 158, 11, 0.24); font-weight: 700; letter-spacing: 0.6px"
                        : "color: #92400e; background-color: rgba(245, 158, 11, 0.20); font-weight: 700; letter-spacing: 0.6px";
                    highlightCss = isDark
                        ? "color: #fef3c7; background-color: rgba(251, 191, 36, 0.16); text-decoration: underline wavy #f59e0b"
                        : "color: #78350f; background-color: rgba(251, 191, 36, 0.22); text-decoration: underline wavy #d97706";
                    codeCss = isDark
                        ? "font-family: monospace; color: #fdba74; background-color: rgba(251, 146, 60, 0.14)"
                        : "font-family: monospace; color: #9a3412; background-color: rgba(251, 146, 60, 0.15)";
                    kbdCss = isDark
                        ? "font-family: monospace; font-weight: 700; color: #fef08a; background-color: rgba(234, 179, 8, 0.24)"
                        : "font-family: monospace; font-weight: 700; color: #854d0e; background-color: rgba(234, 179, 8, 0.22)";
                    topicCss = isDark
                        ? "color: #fbbf24; font-weight: 600; text-decoration: underline solid #fbbf24"
                        : "color: #b45309; font-weight: 600; text-decoration: underline solid #b45309";
                    actionCss = isDark
                        ? "font-family: monospace; font-weight: 700; color: #fde68a; background-color: rgba(245, 158, 11, 0.22)"
                        : "font-family: monospace; font-weight: 700; color: #92400e; background-color: rgba(245, 158, 11, 0.20)";
                    autoLinkColor = isDark ? new Color(0.98f, 0.75f, 0.14f, 1f) : new Color(0.71f, 0.33f, 0.04f, 1f);
                    break;

                case StyleThemePreset.EmeraldMint:
                    pillCss = isDark
                        ? "color: #a7f3d0; background-color: rgba(16, 185, 129, 0.24); font-weight: 700; letter-spacing: 0.6px"
                        : "color: #065f46; background-color: rgba(16, 185, 129, 0.18); font-weight: 700; letter-spacing: 0.6px";
                    highlightCss = isDark
                        ? "color: #d1fae5; background-color: rgba(52, 211, 153, 0.16); text-decoration: underline wavy #34d399"
                        : "color: #064e3b; background-color: rgba(52, 211, 153, 0.22); text-decoration: underline wavy #059669";
                    codeCss = isDark
                        ? "font-family: monospace; color: #6ee7b7; background-color: rgba(16, 185, 129, 0.15)"
                        : "font-family: monospace; color: #047857; background-color: rgba(16, 185, 129, 0.14)";
                    kbdCss = isDark
                        ? "font-family: monospace; font-weight: 700; color: #a7f3d0; background-color: rgba(5, 150, 105, 0.28)"
                        : "font-family: monospace; font-weight: 700; color: #065f46; background-color: rgba(16, 185, 129, 0.22)";
                    topicCss = isDark
                        ? "color: #34d399; font-weight: 600; text-decoration: underline solid #34d399"
                        : "color: #047857; font-weight: 600; text-decoration: underline solid #047857";
                    actionCss = isDark
                        ? "font-family: monospace; font-weight: 700; color: #a7f3d0; background-color: rgba(16, 185, 129, 0.22)"
                        : "font-family: monospace; font-weight: 700; color: #065f46; background-color: rgba(16, 185, 129, 0.18)";
                    autoLinkColor = isDark ? new Color(0.20f, 0.83f, 0.60f, 1f) : new Color(0.02f, 0.47f, 0.34f, 1f);
                    break;

                default: // MilthmIce
                    pillCss = isDark
                        ? "color: #bae6fd; background-color: rgba(56, 189, 248, 0.22); font-weight: 700; letter-spacing: 0.6px"
                        : "color: #075985; background-color: rgba(14, 165, 233, 0.16); font-weight: 700; letter-spacing: 0.6px";
                    highlightCss = isDark
                        ? "color: #e0f2fe; background-color: rgba(125, 211, 252, 0.16); text-decoration: underline wavy #38bdf8"
                        : "color: #0c4a6e; background-color: rgba(56, 189, 248, 0.20); text-decoration: underline wavy #0284c7";
                    codeCss = isDark
                        ? "font-family: monospace; color: #7dd3fc; background-color: rgba(148, 163, 184, 0.16)"
                        : "font-family: monospace; color: #0369a1; background-color: rgba(15, 23, 42, 0.08)";
                    kbdCss = isDark
                        ? "font-family: monospace; font-weight: 700; color: #e2e8f0; background-color: rgba(148, 163, 184, 0.24)"
                        : "font-family: monospace; font-weight: 700; color: #1e293b; background-color: rgba(15, 23, 42, 0.12)";
                    topicCss = isDark
                        ? "color: #7dd3fc; font-weight: 600; text-decoration: underline solid #7dd3fc"
                        : "color: #0369a1; font-weight: 600; text-decoration: underline solid #0369a1";
                    actionCss = isDark
                        ? "font-family: monospace; font-weight: 700; color: #bae6fd; background-color: rgba(56, 189, 248, 0.20)"
                        : "font-family: monospace; font-weight: 700; color: #075985; background-color: rgba(14, 165, 233, 0.16)";
                    autoLinkColor = isDark ? new Color(0.49f, 0.83f, 0.99f, 1f) : new Color(0.01f, 0.41f, 0.63f, 1f);
                    break;
            }

            if (m_autoUrlRule != null)
            {
                m_autoUrlRule.TextColor = autoLinkColor;
            }

            // Mutate MilestroStyleSheet rules directly — zero XML string changes!
            m_styleSheet.SetRule(".pill", pillCss);
            m_styleSheet.SetRule(".highlight", highlightCss);
            m_styleSheet.SetRule("code", codeCss);
            m_styleSheet.SetRule(TagKbd, kbdCss);
            m_styleSheet.SetRule(".topic", topicCss, TopicHrefTemplate);
            m_styleSheet.SetRule("action", actionCss);

            UpdatePresetButtonStyles();
        }

        private void ApplyInputScheme(string scheme)
        {
            m_activeScheme = scheme;
            EnsurePromptsRegistered();
            InputPromptService.ActiveControlScheme = scheme;

            UpdateSchemeButtonStyles();

            if (m_prefabHost != null && m_prefabHost.isActiveAndEnabled)
            {
                m_prefabHost.RefreshBindings(force: true);
            }

            InputPromptService.TryResolvePrompt("Interact", scheme, out var interactDesc);
            InputPromptService.TryResolvePrompt("Confirm", scheme, out var confirmDesc);
            SetPrefabTelemetryText(
                $"[InputPromptService] ActiveControlScheme=\"{scheme}\" · Interact={interactDesc.FallbackText?.Trim()} · Confirm={confirmDesc.FallbackText?.Trim()}");
        }

        private void EnsureCustomTagsRegistered()
        {
            if (!RichTextTagRegistry.TryGetHandler(TagKbd, out var existingKbd) || !ReferenceEquals(existingKbd, m_kbdHandler))
            {
                RichTextTagRegistry.Register(m_kbdHandler);
            }

            if (!RichTextTagRegistry.TryGetHandler(TagTopic, out var existingTopic) || !ReferenceEquals(existingTopic, m_topicHandler))
            {
                RichTextTagRegistry.Register(m_topicHandler);
            }
        }

        private void EnsurePromptsRegistered()
        {
            if (m_promptsInitialized)
            {
                return;
            }

            m_previousGlobalScheme = InputPromptService.ActiveControlScheme;
            m_promptsInitialized = true;

            // Keyboard & Mouse bindings (inline vector SVG keycaps)
            InputPromptService.RegisterPrompt(
                "Interact",
                SchemeKeyboardMouse,
                new InputPromptDescriptor(
                    spriteKey: null,
                    source: BuildKeycapSvgDataUri(
                        "<path d=\"M11 9.5H21.5M11 9.5V22.5M11 16H19.5M11 22.5H21.5\" fill=\"none\" stroke=\"#F8FAFC\" stroke-width=\"2.6\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>"),
                    fallbackText: "\u00A0[E]\u00A0"));
            InputPromptService.RegisterPrompt(
                "Confirm",
                SchemeKeyboardMouse,
                new InputPromptDescriptor(
                    spriteKey: null,
                    source: BuildKeycapSvgDataUri(
                        "<path d=\"M22 10.5V16.5C22 17.6 21.1 18.5 20 18.5H10.5M14.5 14.5L10.5 18.5L14.5 22.5\" fill=\"none\" stroke=\"#F8FAFC\" stroke-width=\"2.5\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>"),
                    fallbackText: "\u00A0[Enter]\u00A0"));

            // Xbox Controller bindings (inline vector SVG buttons)
            InputPromptService.RegisterPrompt(
                "Interact",
                SchemeXbox,
                new InputPromptDescriptor(
                    spriteKey: null,
                    source: BuildGamepadButtonSvgDataUri(
                        "#3B82F6",
                        "<path d=\"M11.5 10.5L20.5 21.5M20.5 10.5L11.5 21.5\" fill=\"none\" stroke=\"#60A5FA\" stroke-width=\"2.8\" stroke-linecap=\"round\"/>"),
                    fallbackText: "\u00A0(X\u00A0·\u00A0Xbox)\u00A0"));
            InputPromptService.RegisterPrompt(
                "Confirm",
                SchemeXbox,
                new InputPromptDescriptor(
                    spriteKey: null,
                    source: BuildGamepadButtonSvgDataUri(
                        "#22C55E",
                        "<path d=\"M10.8 21.5L16 9.8L21.2 21.5M12.5 18H19.5\" fill=\"none\" stroke=\"#4ADE80\" stroke-width=\"2.6\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>"),
                    fallbackText: "\u00A0(A\u00A0·\u00A0Xbox)\u00A0"));

            // DualSense bindings (inline vector SVG buttons)
            InputPromptService.RegisterPrompt(
                "Interact",
                SchemeDualSense,
                new InputPromptDescriptor(
                    spriteKey: null,
                    source: BuildGamepadButtonSvgDataUri(
                        "#F472B6",
                        "<rect x=\"10.5\" y=\"10.5\" width=\"11\" height=\"11\" rx=\"1.2\" fill=\"none\" stroke=\"#F472B6\" stroke-width=\"2.5\"/>"),
                    fallbackText: "\u00A0(□\u00A0·\u00A0DualSense)\u00A0"));
            InputPromptService.RegisterPrompt(
                "Confirm",
                SchemeDualSense,
                new InputPromptDescriptor(
                    spriteKey: null,
                    source: BuildGamepadButtonSvgDataUri(
                        "#60A5FA",
                        "<path d=\"M11 11L21 21M21 11L11 21\" fill=\"none\" stroke=\"#60A5FA\" stroke-width=\"2.6\" stroke-linecap=\"round\"/>"),
                    fallbackText: "\u00A0(×\u00A0·\u00A0DualSense)\u00A0"));
        }

        private static string BuildKeycapSvgDataUri(string innerGlyph)
        {
            var svg =
                "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"64\" height=\"64\" viewBox=\"0 0 32 32\">" +
                "<rect x=\"2.5\" y=\"2.5\" width=\"27\" height=\"27\" rx=\"6.5\" fill=\"#1E293B\" stroke=\"#64748B\" stroke-width=\"2\"/>" +
                "<rect x=\"4.5\" y=\"4.5\" width=\"23\" height=\"21\" rx=\"4.5\" fill=\"#334155\"/>" +
                innerGlyph +
                "</svg>";
            return "data:image/svg+xml;base64," + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(svg));
        }

        private static string BuildGamepadButtonSvgDataUri(string accentColor, string innerGlyph)
        {
            var svg =
                "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"64\" height=\"64\" viewBox=\"0 0 32 32\">" +
                $"<circle cx=\"16\" cy=\"16\" r=\"13.5\" fill=\"#0F172A\" stroke=\"{accentColor}\" stroke-width=\"2.2\"/>" +
                innerGlyph +
                "</svg>";
            return "data:image/svg+xml;base64," + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(svg));
        }

        private void SyncRangeRuleAttachment()
        {
            if (m_autoUrlRule == null)
            {
                return;
            }

            var shouldAttach = m_isPageVisible && m_autoUrlEnabled;
            if (shouldAttach && !m_isRangeRuleAttached)
            {
                MilestroConfiguration.Configuration.RichText.AddDefaultRangeRule(m_autoUrlRule);
                m_isRangeRuleAttached = true;
            }
            else if (!shouldAttach && m_isRangeRuleAttached)
            {
                MilestroConfiguration.Configuration.RichText.RemoveDefaultRangeRule(m_autoUrlRule);
                m_isRangeRuleAttached = false;
            }
        }

        private void DetachRangeRule()
        {
            if (m_isRangeRuleAttached && m_autoUrlRule != null)
            {
                MilestroConfiguration.Configuration.RichText.RemoveDefaultRangeRule(m_autoUrlRule);
            }
            m_isRangeRuleAttached = false;
        }

        private RectTransform BuildInactiveChipPrefabTemplate(RectTransform hostRoot, ShowcaseUIFactory ui)
        {
            var templateRect = ui.CreatePanel(
                hostRoot,
                "InlineInteractiveChipPrefab",
                ui.Palette.AccentSoft,
                ShowcaseTheme.RoundedRectSprite(14, false));

            var ignoreLayout = templateRect.gameObject.AddComponent<LayoutElement>();
            ignoreLayout.ignoreLayout = true;

            var bgImage = templateRect.GetComponent<Image>();
            var borderImage = ui.CreateBorderOverlay(templateRect, 14, ui.Palette.AccentVivid);
            borderImage.name = "ChipBorder";

            var button = templateRect.gameObject.AddComponent<Button>();
            button.targetGraphic = bgImage;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = ui.Palette.IsDark
                ? new Color(1.18f, 1.18f, 1.24f, 1f)
                : new Color(0.94f, 0.96f, 0.99f, 1f);
            colors.pressedColor = new Color(0.88f, 0.92f, 0.98f, 1f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            var label = ui.CreateTextLabel(
                templateRect,
                "ChipLabel",
                "⚡ Inspect (0)",
                13f,
                ui.Palette.TextPrimary,
                TextLabelHorizontalAlign.Center,
                FontWeight.SemiBold);
            ShowcaseUIFactory.SetFullStretch((RectTransform)label.transform);
            var rawImg = label.GetComponent<RawImage>();
            if (rawImg != null)
            {
                rawImg.raycastTarget = false;
            }

            templateRect.gameObject.AddComponent<InlineInteractiveChipPrefab>();
            templateRect.sizeDelta = new Vector2(126f, 30f);
            templateRect.gameObject.SetActive(false);
            return templateRect;
        }

        private void AddCardPresetButton(Transform parent, ShowcaseUIFactory ui, StyleThemePreset preset, string labelKey)
        {
            var btn = ui.CreateButton(
                parent,
                $"Btn_Preset_{preset}",
                ShowcaseLocalization.T(labelKey),
                () => ApplyStylePreset(preset),
                activeStyle: m_activePreset == preset);
            var lbl = btn.GetComponentInChildren<TextLabel>(true);
            m_cardPresetButtons[preset] = (btn, lbl, labelKey);
        }

        private void AddInspectorPresetButton(Transform parent, ShowcaseUIFactory ui, StyleThemePreset preset, string labelKey)
        {
            var btn = ui.CreateButton(
                parent,
                $"Insp_Preset_{preset}",
                ShowcaseLocalization.T(labelKey),
                () => ApplyStylePreset(preset),
                activeStyle: m_activePreset == preset);
            var le = btn.GetComponent<LayoutElement>();
            if (le != null)
            {
                le.minHeight = 28f;
                le.preferredHeight = 28f;
            }
            var lbl = btn.GetComponentInChildren<TextLabel>(true);
            m_inspPresetButtons[preset] = (btn, lbl, labelKey);
        }

        private void AddCardSchemeButton(Transform parent, ShowcaseUIFactory ui, string scheme, string labelKey)
        {
            var btn = ui.CreateButton(
                parent,
                $"Btn_Scheme_{scheme}",
                ShowcaseLocalization.T(labelKey),
                () => ApplyInputScheme(scheme),
                activeStyle: string.Equals(m_activeScheme, scheme, StringComparison.Ordinal));
            var lbl = btn.GetComponentInChildren<TextLabel>(true);
            m_cardSchemeButtons[scheme] = (btn, lbl, labelKey);
        }

        private void AddInspectorSchemeButton(Transform parent, ShowcaseUIFactory ui, string scheme, string labelKey)
        {
            var btn = ui.CreateButton(
                parent,
                $"Insp_Scheme_{scheme}",
                ShowcaseLocalization.T(labelKey),
                () => ApplyInputScheme(scheme),
                activeStyle: string.Equals(m_activeScheme, scheme, StringComparison.Ordinal));
            var le = btn.GetComponent<LayoutElement>();
            if (le != null)
            {
                le.minHeight = 28f;
                le.preferredHeight = 28f;
            }
            var lbl = btn.GetComponentInChildren<TextLabel>(true);
            m_inspSchemeButtons[scheme] = (btn, lbl, labelKey);
        }

        private void UpdatePresetButtonStyles()
        {
            if (m_ui == null) return;
            foreach (var kv in m_cardPresetButtons)
            {
                m_ui.SetButtonActiveStyle(kv.Value.cardBtn, kv.Key == m_activePreset);
            }
            foreach (var kv in m_inspPresetButtons)
            {
                m_ui.SetButtonActiveStyle(kv.Value.inspBtn, kv.Key == m_activePreset);
            }
        }

        private void UpdateSchemeButtonStyles()
        {
            if (m_ui == null) return;
            foreach (var kv in m_cardSchemeButtons)
            {
                m_ui.SetButtonActiveStyle(kv.Value.cardBtn, string.Equals(kv.Key, m_activeScheme, StringComparison.Ordinal));
            }
            foreach (var kv in m_inspSchemeButtons)
            {
                m_ui.SetButtonActiveStyle(kv.Value.inspBtn, string.Equals(kv.Key, m_activeScheme, StringComparison.Ordinal));
            }
        }

        private void SetLinkLogText(string message)
        {
            if (m_linkClickLogBlock != null)
            {
                m_linkClickLogBlock.Text = message;
            }
        }

        private void SetPrefabTelemetryText(string message)
        {
            if (m_prefabTelemetryBlock != null)
            {
                m_prefabTelemetryBlock.Text = message;
            }
        }

        private static RectTransform CreateHorizontalRow(Transform parent, string name, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);

            var hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            return rect;
        }

        private static RectTransform CreateVerticalOrWrappedChipStack(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);

            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            return rect;
        }

        private static TextBlock? FindSectionTitle(RectTransform sectionBody)
        {
            var section = sectionBody.parent;
            if (section == null) return null;
            var t = section.Find("SectionTitle");
            return t != null ? t.GetComponent<TextBlock>() : null;
        }

        private static TextLabel? FindToggleNameLabel(Toggle? toggle)
        {
            if (toggle == null || toggle.transform.parent == null) return null;
            var labelTransform = toggle.transform.parent.Find("Label");
            return labelTransform != null ? labelTransform.GetComponent<TextLabel>() : null;
        }

        private static void DestroyUnityObject(UnityEngine.Object? obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(obj);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(obj);
            }
        }

        private const string ReactiveSampleXml =
            "<p><span class=\"pill\">\u00A0STYLESHEET LIVE\u00A0</span>  " +
            "Switch theme presets above to call <code>styleSheet.SetRule(...)</code> with <span class=\"highlight\">zero XML mutation</span>. " +
            "Press custom tag <kbd>Ctrl+K</kbd> or <kbd>Alt+Enter</kbd> registered via <code>RichTextTagRegistry</code>.</p>" +
            "<p>样式表同样支持链接模板与零正则范围识别：点击主题词 <topic class=\"topic\">StyleSheet Cascade</topic> 或 <topic class=\"topic\">Custom Tag Pipeline</topic>（展开 <code>milestro://topic/{text}</code>），" +
            "也可直接点击纯文本网址 https://milestro.example/docs 与邮箱 contact@milestro.example 验证 <code>AutoUrlEmailRangeRule</code>。</p>";

        private const string PrefabHostAndActionXml =
            "<p><code>TextBlockPrefabHost</code> pools real uGUI prefabs directly over Skia inline slots: " +
            "<placeholder key=\"interactive-chip\" width=\"126\" height=\"30\" style=\"vertical-align: middle; margin: 0 4px;\" /> " +
            "implementing <code>ITextBlockInlinePrefab</code> with exact subpixel coordinate mapping and viewport clipping.</p>" +
            "<p>动态设备提示（<code>InputPromptService</code>）：靠近目标时按 <action name=\"Interact\" width=\"24\" height=\"24\" style=\"vertical-align: middle; margin: 0 3px;\" fallback=\"[E]\"/> 调查，" +
            "准备就绪后按 <action name=\"Confirm\" width=\"24\" height=\"24\" style=\"vertical-align: middle; margin: 0 3px;\" fallback=\"[Enter]\"/> 确认。切换上方键鼠 / Xbox / DualSense 方案即可实时刷新内联图标与宿主几何坐标。</p>";

        private sealed class KbdTagHandler : IXmlTagHandler
        {
            public string TagName => TagKbd;

            public void Handle(XmlTagContext tagContext)
            {
                var style = tagContext.CreateStyledState(
                    defaultClassName: TagKbd,
                    defaultCssDeclarations: "font-family: monospace; font-weight: 700;");
                tagContext.AppendText("\u00A0", style);
                tagContext.ParseChildren(style);
                tagContext.AppendText("\u00A0", style);
            }
        }

        private sealed class TopicTagHandler : IXmlTagHandler
        {
            public string TagName => TagTopic;

            public void Handle(XmlTagContext tagContext)
            {
                var style = tagContext.CreateStyledState(defaultClassName: "topic");
                var innerText = tagContext.GetInnerPlainText().Trim();
                var slug = Uri.EscapeDataString(innerText.ToLowerInvariant().Replace(' ', '-'));
                var template = ResolveTopicHrefTemplate(tagContext.StyleSheet) ?? TopicHrefTemplate;
                var href = template.Replace("{text}", string.IsNullOrEmpty(slug) ? "index" : slug);

                tagContext.BeginLink(href, innerText);
                tagContext.ParseChildren(style);
                tagContext.EndLink();
            }

            private static string? ResolveTopicHrefTemplate(MilestroStyleSheet? sheet)
            {
                var cursor = sheet;
                var safety = 0;
                while (cursor != null && safety++ < 8)
                {
                    var rules = cursor.Rules;
                    for (var i = rules.Count - 1; i >= 0; --i)
                    {
                        var rule = rules[i];
                        if (rule != null &&
                            !string.IsNullOrEmpty(rule.LinkHrefTemplate) &&
                            (string.Equals(rule.Selector, ".topic", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(rule.Selector, "topic", StringComparison.OrdinalIgnoreCase)))
                        {
                            return rule.LinkHrefTemplate;
                        }
                    }

                    cursor = cursor.ParentStyleSheet;
                }

                return null;
            }
        }

        private sealed class InlinePrefabHostTelemetryReceiver : MonoBehaviour
        {
            public Action<string>? OnTelemetryEvent;
            private int m_bindCount;

            public void NotifyBound(TextBlockPlaceholderGeometry geometry, int clickCount)
            {
                m_bindCount++;
                OnTelemetryEvent?.Invoke(
                    $"[ITextBlockInlinePrefab.OnBindPlaceholder #{m_bindCount}] key=\"{geometry.Key}\" utf16={geometry.StartUtf16} rect=({geometry.Rect.width:0}×{geometry.Rect.height:0}) clicks={clickCount}");
            }

            public void NotifyClicked(string key, int startUtf16, int clickCount)
            {
                OnTelemetryEvent?.Invoke(
                    $"[PrefabHost Button Click] key=\"{key}\" utf16={startUtf16} · clicks={clickCount} · scheme=\"{InputPromptService.ActiveControlScheme ?? "default"}\"");
            }
        }

        private sealed class InlineInteractiveChipPrefab : MonoBehaviour, ITextBlockInlinePrefab
        {
            private Button? m_button;
            private Image? m_bgImage;
            private Image? m_borderImage;
            private TextLabel? m_label;
            private InlinePrefabHostTelemetryReceiver? m_receiver;

            private bool m_initialized;
            private int m_clickCount;
            private string m_boundKey = string.Empty;
            private int m_boundStartUtf16;

            public void OnBindPlaceholder(TextBlock textBlock, TextBlockPlaceholderGeometry geometry)
            {
                EnsureInitialized();
                m_boundKey = geometry.Key;
                m_boundStartUtf16 = geometry.StartUtf16;
                m_receiver = textBlock != null ? textBlock.GetComponent<InlinePrefabHostTelemetryReceiver>() : null;
                ApplyVisualState();
                m_receiver?.NotifyBound(geometry, m_clickCount);
            }

            public void OnReleasePlaceholder()
            {
                m_receiver = null;
            }

            private void EnsureInitialized()
            {
                if (m_initialized)
                {
                    return;
                }

                m_initialized = true;
                m_bgImage = GetComponent<Image>();
                var borderTransform = transform.Find("ChipBorder");
                if (borderTransform != null)
                {
                    m_borderImage = borderTransform.GetComponent<Image>();
                }

                m_label = GetComponentInChildren<TextLabel>(includeInactive: true);
                m_button = GetComponent<Button>();
                if (m_button != null)
                {
                    m_button.onClick.AddListener(HandleClicked);
                }
            }

            private void HandleClicked()
            {
                m_clickCount++;
                ApplyVisualState();
                m_receiver?.NotifyClicked(m_boundKey, m_boundStartUtf16, m_clickCount);
            }

            private void ApplyVisualState()
            {
                var palette = ShowcaseTheme.Current;
                var activePulse = (m_clickCount & 1) == 1;
                var accent = activePulse ? palette.Success : palette.AccentVivid;

                if (m_bgImage != null)
                {
                    m_bgImage.color = new Color(accent.r, accent.g, accent.b, palette.IsDark ? 0.20f : 0.14f);
                }

                if (m_borderImage != null)
                {
                    m_borderImage.color = accent;
                }

                if (m_label != null)
                {
                    m_label.Configure(
                        $"⚡ Inspect ({m_clickCount})",
                        13f,
                        TextLabelHorizontalAlign.Center,
                        activePulse ? accent : palette.TextPrimary);
                    if (m_label.TryGetComponent<TextLabelRenderTextureProducer>(out var producer))
                    {
                        producer.fontWeight = FontWeight.SemiBold;
                    }
                }
            }
        }
    }
}
