#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using Milestro.Components;
using Milestro.Extensions;
using Milestro.Model;
#if NET_STANDARD_2_1
using Milestro.RichText.Markdown;
#endif
using Milestro.RichText.TMPro;
using Milestro.RichTextParser;
using Milestro.Skia.TextLayout;
using UnityEngine;
using UnityEngine.UI;
using SkiaParagraphStyle = Milestro.Skia.TextLayout.ParagraphStyle;
using SkiaTextStyle = Milestro.Skia.TextLayout.TextStyle;

namespace Milestro.Demo.Showcase.Pages
{
    public sealed class RichTextPage : ShowcasePageBase, IDisposable
    {
        private enum ParserTab
        {
            Xml,
#if NET_STANDARD_2_1
            Markdown,
#endif
            Tmpro
        }

#if NET_STANDARD_2_1
        private enum MarkdownThemePreset
        {
            Default,
            CyanDocs,
            Editorial
        }
#endif

        private const string HorizontalExampleResourcePath = "Demo/Examples/horizontal-example";

        private static readonly FieldInfo? s_textScrollbarTextBlockField =
            typeof(TextScrollbar).GetField("m_textBlock", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo? s_textScrollbarTextInputField =
            typeof(TextScrollbar).GetField("m_textInput", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo? s_textScrollbarVerticalField =
            typeof(TextScrollbar).GetField("m_verticalScrollbar", BindingFlags.Instance | BindingFlags.NonPublic);

        private ShowcaseUIFactory? m_ui;
        private TextBlock? m_headerTitle;
        private TextBlock? m_headerLead;

        private Button? m_xmlTabButton;
#if NET_STANDARD_2_1
        private Button? m_markdownTabButton;
#endif
        private Button? m_tmproTabButton;
        private TextLabel? m_tmproTabLabel;
        private Button? m_splitToggleButton;
        private TextLabel? m_splitToggleLabel;

        private TextBlock? m_renderedBlock;
        private TextBlockRenderTextureProducer? m_renderedProducer;
        private RectTransform? m_sourceCard;
        private TextInput? m_sourceInput;
        private RectTransform? m_errorBanner;
        private TextBlock? m_errorTextBlock;
        private DualScrollSync? m_scrollSync;

        // Inspector references
        private RectTransform? m_inspectorContainer;
        private TextBlock? m_typoSectionTitle;
        private TextLabel? m_fontSizeLabel;
        private TextBlock? m_alignSectionTitle;
        private readonly Dictionary<TextAlign, Button> m_alignButtons = new();
#if NET_STANDARD_2_1
        private RectTransform? m_markdownSectionRoot;
        private TextBlock? m_markdownSectionTitle;
        private readonly Dictionary<MarkdownThemePreset, Button> m_markdownPresetButtons = new();
        private Toggle? m_strikeTasksToggle;
        private TextLabel? m_strikeTasksLabel;
#endif

        private ParserTab m_activeTab = ParserTab.Xml;
#if NET_STANDARD_2_1
        private MarkdownThemePreset m_activeMarkdownPreset = MarkdownThemePreset.Default;
        private bool m_strikethroughCompletedTasks;
        private bool m_syncingMarkdownToggle;
#endif
        private bool m_syncingSourceEditor;
        private bool m_splitSourceVisible;
        private TextAlign m_activeAlign = TextAlign.Start;
        private string m_xmlSample = string.Empty;
        private string m_activeParserId = XmlRichTextParser.Id;
        private string m_activeSourceText = string.Empty;

        public override string PageId => "richtext";
        public override string NavTitleKey => "nav.richtext";
        public override string InspectorTag => "RichText";

        public override void Build(RectTransform parent, ShowcaseUIFactory ui)
        {
            m_ui = ui;
            m_xmlSample = LoadHorizontalXmlSample();

            var root = CreatePageRoot(parent);

            ui.CreatePageHeader(
                root,
                "02 · Rich Text & Parsers",
                "page.richtext.title",
                "page.richtext.lead",
                out m_headerTitle,
                out m_headerLead);

            // Tab bar (wrapping flow row)
            var tabBar = ui.CreateFlowRow(root, "ParserTabBar", spacingX: 8f, spacingY: 8f);

            m_xmlTabButton = ui.CreateButton(tabBar, "Tab_XML", "Milestro XML", () => SelectTab(ParserTab.Xml), activeStyle: true);
#if NET_STANDARD_2_1
            m_markdownTabButton = ui.CreateButton(tabBar, "Tab_Markdown", "Markdown", () => SelectTab(ParserTab.Markdown), activeStyle: false);
#endif
            m_tmproTabButton = ui.CreateButton(tabBar, "Tab_TMPro", ShowcaseLocalization.T("tab.tmpro"), () => SelectTab(ParserTab.Tmpro), activeStyle: false);
            m_tmproTabLabel = m_tmproTabButton.GetComponentInChildren<TextLabel>(true);

            m_splitToggleButton = ui.CreateButton(tabBar, "Btn_SplitSource", ShowcaseLocalization.T("btn.splitSource"), ToggleSplitSource, activeStyle: false);
            m_splitToggleLabel = m_splitToggleButton.GetComponentInChildren<TextLabel>(true);

            // Content row (single clean rendered surface + optional side-by-side source surface)
            var splitRowGo = new GameObject("SplitContentRow", typeof(RectTransform));
            splitRowGo.layer = root.gameObject.layer;
            var splitRow = (RectTransform)splitRowGo.transform;
            splitRow.SetParent(root, false);

            var splitHlg = splitRowGo.AddComponent<HorizontalLayoutGroup>();
            splitHlg.spacing = 12f;
            splitHlg.childControlWidth = true;
            splitHlg.childControlHeight = true;
            splitHlg.childForceExpandWidth = true;
            splitHlg.childForceExpandHeight = false;

            m_renderedBlock = CreateScrollableTextViewport(
                splitRow,
                ui,
                "RenderedViewport",
                ui.Palette.Card,
                ui.Palette.TextPrimary,
                fontSize: ShowcaseSharedState.FontSize,
                height: 440f,
                richText: true,
                monospace: false);
            m_renderedProducer = m_renderedBlock.GetComponent<TextBlockRenderTextureProducer>();

            // Editable source code viewport (initially hidden)
            m_sourceInput = CreateEditableSourceViewport(
                splitRow,
                ui,
                "SourceViewport",
                height: 440f);
            m_sourceInput.onValueChanged.AddListener(OnSourceTextChanged);
            m_sourceCard = m_sourceInput.transform.parent as RectTransform;
            if (m_sourceCard != null)
            {
                if (m_sourceCard.TryGetComponent<LayoutElement>(out var sourceLe))
                {
                    sourceLe.flexibleWidth = 0.85f;
                }
                m_sourceCard.gameObject.SetActive(false);
            }

            // Inline parse error banner (hidden unless invalid markup is typed)
            m_errorBanner = ui.CreatePanel(
                root,
                "RichTextErrorBanner",
                new Color(ui.Palette.Danger.r, ui.Palette.Danger.g, ui.Palette.Danger.b, 0.12f),
                ShowcaseTheme.RoundedRectSprite(8, false));
            ui.CreateBorderOverlay(m_errorBanner, 8, ui.Palette.Danger);
            var errHlg = m_errorBanner.gameObject.AddComponent<HorizontalLayoutGroup>();
            errHlg.padding = new RectOffset(12, 12, 8, 8);
            errHlg.childControlWidth = true;
            errHlg.childControlHeight = true;
            errHlg.childForceExpandWidth = true;
            errHlg.childForceExpandHeight = false;
            m_errorTextBlock = ui.CreateTextBlock(
                m_errorBanner,
                "ErrorText",
                string.Empty,
                12.5f,
                ui.Palette.Danger,
                richText: false);
            m_errorBanner.gameObject.SetActive(false);

            m_scrollSync = splitRowGo.AddComponent<DualScrollSync>();
            m_scrollSync.Bind(m_renderedBlock, m_renderedProducer, m_sourceInput);

            ApplyActiveTabContent();
            ShowcaseSharedState.OnFontSizeChanged += HandleSharedFontSizeChanged;
        }

        public override void BuildInspector(RectTransform inspectorContainer, ShowcaseUIFactory ui)
        {
            m_ui = ui;
            m_inspectorContainer = inspectorContainer;

            var typoBody = ui.CreateInspectorSection(inspectorContainer, "insp.typo");
            if (typoBody.parent != null)
            {
                var t = typoBody.parent.Find("SectionTitle");
                if (t != null) m_typoSectionTitle = t.GetComponent<TextBlock>();
            }

            ui.CreateSharedFontSizeSlider(
                typoBody,
                newSize =>
                {
                    if (m_renderedProducer != null)
                    {
                        m_renderedProducer.textStyle.size = newSize;
                    }
                    m_scrollSync?.MarkAnchorsDirty();
                },
                out m_fontSizeLabel);

            var alignBody = ui.CreateInspectorSection(inspectorContainer, "insp.align");
            var section = alignBody.parent;
            if (section != null)
            {
                var t = section.Find("SectionTitle");
                if (t != null) m_alignSectionTitle = t.GetComponent<TextBlock>();
            }

            m_alignButtons.Clear();
            var rowGo = new GameObject("AlignChipRow", typeof(RectTransform));
            rowGo.layer = alignBody.gameObject.layer;
            var row = (RectTransform)rowGo.transform;
            row.SetParent(alignBody, false);

            var hlg = rowGo.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = false;

            var alignments = new[]
            {
                (TextAlign.Start, "chip.align.start"),
                (TextAlign.Center, "chip.align.center"),
                (TextAlign.Right, "chip.align.right"),
                (TextAlign.Justify, "chip.align.justify"),
            };

            for (var i = 0; i < alignments.Length; ++i)
            {
                var (align, labelKey) = alignments[i];
                var btn = ui.CreateButton(row, $"Align_{align}", ShowcaseLocalization.T(labelKey), () => SetAlignment(align), align == m_activeAlign, fontSize: 12f);
                if (btn.TryGetComponent<HorizontalLayoutGroup>(out var btnHlg))
                {
                    btnHlg.padding = new RectOffset(6, 6, 4, 4);
                }
                var le = btn.GetComponent<LayoutElement>();
                if (le != null)
                {
                    le.minHeight = 27f;
                    le.preferredHeight = 27f;
                }
                m_alignButtons[align] = btn;
            }

#if NET_STANDARD_2_1
            // MarkdownStyleOptions Inspector Section (shown when viewing Markdown)
            var mdBody = ui.CreateInspectorSection(inspectorContainer, GetLocalizedMarkdownSectionTitle());
            m_markdownSectionRoot = mdBody.parent as RectTransform;
            if (m_markdownSectionRoot != null)
            {
                var mdTitleTransform = m_markdownSectionRoot.Find("SectionTitle");
                if (mdTitleTransform != null)
                {
                    m_markdownSectionTitle = mdTitleTransform.GetComponent<TextBlock>();
                }
            }

            m_markdownPresetButtons.Clear();
            var presets = new[]
            {
                (MarkdownThemePreset.Default, "Default"),
                (MarkdownThemePreset.CyanDocs, "Cyan Docs"),
                (MarkdownThemePreset.Editorial, "Editorial"),
            };

            var mdChipRow = ui.CreateInspectorChipRow(mdBody, new (string label, Action onClick, bool active)[]
            {
                (presets[0].Item2, () => SetMarkdownPreset(presets[0].Item1), m_activeMarkdownPreset == presets[0].Item1),
                (presets[1].Item2, () => SetMarkdownPreset(presets[1].Item1), m_activeMarkdownPreset == presets[1].Item1),
                (presets[2].Item2, () => SetMarkdownPreset(presets[2].Item1), m_activeMarkdownPreset == presets[2].Item1),
            });

            for (var i = 0; i < presets.Length; ++i)
            {
                var chipTransform = mdChipRow.Find($"Chip_{i}");
                if (chipTransform != null && chipTransform.TryGetComponent<Button>(out var btn))
                {
                    m_markdownPresetButtons[presets[i].Item1] = btn;
                }
            }

            m_strikeTasksToggle = ui.CreateInspectorToggle(
                mdBody,
                GetLocalizedStrikeTasksLabel(),
                m_strikethroughCompletedTasks,
                isOn =>
                {
                    if (m_syncingMarkdownToggle)
                    {
                        return;
                    }

                    m_strikethroughCompletedTasks = isOn;
                    ApplyMarkdownStyleOptions();
                });

            if (m_strikeTasksToggle.transform.parent != null)
            {
                var lbl = m_strikeTasksToggle.transform.parent.Find("Label");
                if (lbl != null)
                {
                    m_strikeTasksLabel = lbl.GetComponent<TextLabel>();
                }
            }

            UpdateMarkdownInspectorVisibility();
#endif
        }

        public override void RefreshLocalization()
        {
            if (m_headerTitle != null) m_headerTitle.Text = ShowcaseLocalization.T("page.richtext.title");
            if (m_headerLead != null) m_headerLead.Text = ShowcaseLocalization.T("page.richtext.lead");
            if (m_tmproTabLabel != null) m_tmproTabLabel.Text = ShowcaseLocalization.T("tab.tmpro");
            if (m_splitToggleLabel != null) m_splitToggleLabel.Text = ShowcaseLocalization.T("btn.splitSource");
            var alignKeyMap = new (TextAlign align, string key)[]
            {
                (TextAlign.Start, "chip.align.start"),
                (TextAlign.Center, "chip.align.center"),
                (TextAlign.Right, "chip.align.right"),
                (TextAlign.Justify, "chip.align.justify"),
            };
            for (var i = 0; i < alignKeyMap.Length; ++i)
            {
                if (m_alignButtons.TryGetValue(alignKeyMap[i].align, out var btn) && btn != null)
                {
                    var lbl = btn.GetComponentInChildren<TextLabel>(true);
                    if (lbl != null) lbl.Text = ShowcaseLocalization.T(alignKeyMap[i].key);
                }
            }
            if (m_typoSectionTitle != null) m_typoSectionTitle.Text = ShowcaseLocalization.T("insp.typo");
            if (m_fontSizeLabel != null) m_fontSizeLabel.Text = ShowcaseLocalization.T("insp.fontSize");
            if (m_alignSectionTitle != null) m_alignSectionTitle.Text = ShowcaseLocalization.T("insp.align");
#if NET_STANDARD_2_1
            if (m_markdownSectionTitle != null) m_markdownSectionTitle.Text = GetLocalizedMarkdownSectionTitle();
            if (m_strikeTasksLabel != null) m_strikeTasksLabel.Text = GetLocalizedStrikeTasksLabel();
#endif

            if (m_renderedProducer != null)
            {
                m_renderedProducer.textStyle.locale = ShowcaseLocalization.CurrentLocale;
            }
        }

        public void Dispose()
        {
            ShowcaseSharedState.OnFontSizeChanged -= HandleSharedFontSizeChanged;
#if NET_STANDARD_2_1
            MarkdownRichTextParser.DefaultOptions = new MarkdownStyleOptions();
#endif
        }

        private void HandleSharedFontSizeChanged(float newSize)
        {
            if (m_renderedProducer != null)
            {
                m_renderedProducer.textStyle.size = newSize;
            }
            m_scrollSync?.MarkAnchorsDirty();
        }

        private void SelectTab(ParserTab tab)
        {
            m_activeTab = tab;
            ApplyActiveTabContent();
        }

        private void ToggleSplitSource()
        {
            m_splitSourceVisible = !m_splitSourceVisible;
            if (m_sourceCard != null)
            {
                m_sourceCard.gameObject.SetActive(m_splitSourceVisible);
            }
            if (m_ui != null && m_splitToggleButton != null)
            {
                m_ui.SetButtonActiveStyle(m_splitToggleButton, m_splitSourceVisible);
            }
            if (Root != null)
            {
                LayoutRebuilder.MarkLayoutForRebuild(Root);
            }
            if (m_splitSourceVisible)
            {
                m_scrollSync?.QueueSyncSourceFromRendered();
            }
        }

        private void SetAlignment(TextAlign align)
        {
            m_activeAlign = align;
            if (m_renderedProducer != null)
            {
                m_renderedProducer.paragraphStyle.textAlign = align;
            }
            m_scrollSync?.MarkAnchorsDirty();

            if (m_ui != null)
            {
                foreach (var kv in m_alignButtons)
                {
                    m_ui.SetButtonActiveStyle(kv.Value, kv.Key == m_activeAlign);
                }
            }
        }

        private void ApplyActiveTabContent()
        {
            if (m_ui != null)
            {
                if (m_xmlTabButton != null) m_ui.SetButtonActiveStyle(m_xmlTabButton, m_activeTab == ParserTab.Xml);
#if NET_STANDARD_2_1
                if (m_markdownTabButton != null) m_ui.SetButtonActiveStyle(m_markdownTabButton, m_activeTab == ParserTab.Markdown);
#endif
                if (m_tmproTabButton != null) m_ui.SetButtonActiveStyle(m_tmproTabButton, m_activeTab == ParserTab.Tmpro);
            }

            string parserId;
            string sampleContent;

            switch (m_activeTab)
            {
#if NET_STANDARD_2_1
                case ParserTab.Markdown:
                    MarkdownRichTextParser.DefaultOptions = BuildMarkdownStyleOptions(
                        m_activeMarkdownPreset,
                        m_strikethroughCompletedTasks);
                    parserId = MarkdownRichTextParser.Id;
                    sampleContent = MarkdownSample;
                    break;
#endif
                case ParserTab.Tmpro:
                    parserId = TMProRichTextParser.Id;
                    sampleContent = TmproSample;
                    break;
                default:
                    parserId = XmlRichTextParser.Id;
                    sampleContent = m_xmlSample;
                    break;
            }

#if NET_STANDARD_2_1
            UpdateMarkdownInspectorVisibility();
#endif
            m_activeParserId = parserId;
            m_activeSourceText = sampleContent;
            SetErrorBanner(null);

            if (m_renderedProducer != null)
            {
                m_renderedProducer.richTextParserId = parserId;
                m_renderedProducer.textStyle.size = ShowcaseSharedState.FontSize;
                m_renderedProducer.paragraphStyle.textAlign = m_activeAlign;
                m_renderedProducer.content = sampleContent;
                m_renderedProducer.scrollY = 0f;
            }

            if (m_sourceInput != null)
            {
                m_syncingSourceEditor = true;
                try
                {
                    m_sourceInput.SetTextWithoutNotify(sampleContent);
                    m_sourceInput.ScrollToPercentY(0f, animated: false);
                }
                finally
                {
                    m_syncingSourceEditor = false;
                }
            }

            m_scrollSync?.SetDocument(parserId, sampleContent);
            m_scrollSync?.ResetTracking();
        }

        private void OnSourceTextChanged(string newText)
        {
            if (m_syncingSourceEditor)
            {
                return;
            }

            var text = newText ?? string.Empty;
            if (!TryValidateMarkup(m_activeParserId, text, out var errorMessage))
            {
                SetErrorBanner(errorMessage);
                return;
            }

            SetErrorBanner(null);
            m_activeSourceText = text;
            if (m_renderedProducer != null)
            {
                m_renderedProducer.content = text;
            }
            m_scrollSync?.SetDocument(m_activeParserId, text);
        }

        private static bool TryValidateMarkup(string parserId, string text, out string? error)
        {
            error = null;
            if (!RichTextParserService.TryCreate(parserId, out var parser) || parser == null)
            {
                return true;
            }

            try
            {
                parser.Parse(text, new RichTextParseContext(locale: ShowcaseLocalization.CurrentLocale));
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private void SetErrorBanner(string? message)
        {
            if (m_errorBanner == null || m_errorTextBlock == null)
            {
                return;
            }

            var visible = !string.IsNullOrEmpty(message);
            m_errorBanner.gameObject.SetActive(visible);
            if (visible)
            {
                m_errorTextBlock.Text = message!;
            }
        }

#if NET_STANDARD_2_1
        private void SetMarkdownPreset(MarkdownThemePreset preset)
        {
            m_activeMarkdownPreset = preset;
            m_strikethroughCompletedTasks = preset == MarkdownThemePreset.CyanDocs;

            if (m_strikeTasksToggle != null && m_strikeTasksToggle.isOn != m_strikethroughCompletedTasks)
            {
                m_syncingMarkdownToggle = true;
                try
                {
                    m_strikeTasksToggle.isOn = m_strikethroughCompletedTasks;
                }
                finally
                {
                    m_syncingMarkdownToggle = false;
                }
            }

            if (m_ui != null)
            {
                foreach (var kv in m_markdownPresetButtons)
                {
                    m_ui.SetButtonActiveStyle(kv.Value, kv.Key == m_activeMarkdownPreset);
                }
            }

            ApplyMarkdownStyleOptions();
        }

        private void ApplyMarkdownStyleOptions()
        {
            MarkdownRichTextParser.DefaultOptions = BuildMarkdownStyleOptions(
                m_activeMarkdownPreset,
                m_strikethroughCompletedTasks);

            if (m_activeTab == ParserTab.Markdown && m_renderedProducer != null)
            {
                m_renderedProducer.RefreshInlineImages();
                m_scrollSync?.MarkAnchorsDirty();
            }
        }

        private void UpdateMarkdownInspectorVisibility()
        {
            if (m_markdownSectionRoot == null)
            {
                return;
            }

            var visible = m_activeTab == ParserTab.Markdown;
            if (m_markdownSectionRoot.gameObject.activeSelf != visible)
            {
                m_markdownSectionRoot.gameObject.SetActive(visible);
                if (m_inspectorContainer != null)
                {
                    LayoutRebuilder.MarkLayoutForRebuild(m_inspectorContainer);
                }
            }
        }

        private static MarkdownStyleOptions BuildMarkdownStyleOptions(
            MarkdownThemePreset preset,
            bool strikethroughCompletedTasks)
        {
            switch (preset)
            {
                case MarkdownThemePreset.CyanDocs:
                    return new MarkdownStyleOptions
                    {
                        InlineCodeBackgroundColor = new Color32(14, 116, 144, 78),
                        CodeBlockBackgroundColor = new Color32(15, 23, 42, 168),
                        CodeFontSizeScale = 0.90f,
                        CheckedTaskPrefix = "✓ ",
                        UncheckedTaskPrefix = "○ ",
                        CheckedTaskColor = new Color32(52, 211, 153, 255),
                        UncheckedTaskColor = new Color32(148, 163, 184, 255),
                        StrikethroughCompletedTasks = strikethroughCompletedTasks,
                        ThematicBreakText = "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━",
                        ThematicBreakColor = new Color32(56, 189, 248, 160),
                        HeadingTextTransform = TextTransform.None
                    };
                case MarkdownThemePreset.Editorial:
                    return new MarkdownStyleOptions
                    {
                        InlineCodeBackgroundColor = new Color32(217, 119, 6, 64),
                        CodeBlockBackgroundColor = new Color32(69, 26, 3, 96),
                        CodeFontSizeScale = 0.88f,
                        CheckedTaskPrefix = "◆ ",
                        UncheckedTaskPrefix = "◇ ",
                        CheckedTaskColor = new Color32(251, 191, 36, 255),
                        UncheckedTaskColor = new Color32(167, 139, 250, 230),
                        StrikethroughCompletedTasks = strikethroughCompletedTasks,
                        ThematicBreakText = "✦  ·  ·  ·  ✦  ·  ·  ·  ✦",
                        ThematicBreakColor = new Color32(251, 191, 36, 190),
                        HeadingTextTransform = TextTransform.SmallCaps
                    };
                default:
                    return new MarkdownStyleOptions
                    {
                        StrikethroughCompletedTasks = strikethroughCompletedTasks
                    };
            }
        }

        private static string GetLocalizedMarkdownSectionTitle()
        {
            return ShowcaseLocalization.CurrentLocale switch
            {
                "zh-Hans" => "Markdown 样式",
                "zh-Hant" => "Markdown 樣式",
                "ja" => "Markdown スタイル",
                _ => "Markdown Style"
            };
        }

        private static string GetLocalizedStrikeTasksLabel()
        {
            return ShowcaseLocalization.CurrentLocale switch
            {
                "zh-Hans" => "已完成任务删除线（[x]）",
                "zh-Hant" => "已完成任務刪除線（[x]）",
                "ja" => "完了タスクに取り消し線（[x]）",
                _ => "Strikethrough Completed [x]"
            };
        }
#endif

        private static TextBlock CreateScrollableTextViewport(
            Transform parent,
            ShowcaseUIFactory ui,
            string name,
            Color bgColor,
            Color textColor,
            float fontSize,
            float height,
            bool richText,
            bool monospace)
        {
            var viewport = ui.CreatePanel(parent, name, bgColor, ShowcaseTheme.RoundedRectSprite(10, false));
            ui.CreateBorderOverlay(viewport, 10, ui.Palette.Border);

            var vpLe = viewport.gameObject.AddComponent<LayoutElement>();
            vpLe.minHeight = height;
            vpLe.preferredHeight = height;
            vpLe.flexibleWidth = 1f;

            var textGo = new GameObject("ScrollableTextBlock", typeof(RectTransform));
            textGo.layer = viewport.gameObject.layer;
            var textRect = (RectTransform)textGo.transform;
            textRect.SetParent(viewport, false);
            ShowcaseUIFactory.SetInsets(textRect, new Vector2(14f, 12f), new Vector2(-18f, -12f));
            textGo.SetActive(false);

            var producer = textGo.AddComponent<TextBlockRenderTextureProducer>();
            producer.content = string.Empty;
            producer.richTextParserId = richText ? XmlRichTextParser.Id : null;
            producer.enableAutoFontSize = false;
            producer.wrapMode = TextBlockWrapMode.Wrap;
            producer.textOverflow = TextOverflow.Overflow;
            producer.textStyle.size = fontSize;
            producer.textStyle.textColor = textColor;
            producer.textStyle.lineHeight = monospace ? 1.45f : 1.55f;
            producer.textStyle.locale = ShowcaseLocalization.CurrentLocale;
            if (monospace)
            {
                producer.textStyle.fontFamilies = new List<string> { "monospace", "system-ui" };
            }

            var block = textGo.AddComponent<TextBlock>();
            block.raycastTarget = true;

            var scrollbar = CreateVerticalScrollbar(viewport, ui);
            var textScrollbar = textGo.AddComponent<TextScrollbar>();
            BindVerticalTextScrollbar(textScrollbar, block, scrollbar);

            textGo.SetActive(true);
            return block;
        }

        private static TextInput CreateEditableSourceViewport(
            Transform parent,
            ShowcaseUIFactory ui,
            string name,
            float height)
        {
            var input = ui.CreateTextInput(
                parent,
                name,
                string.Empty,
                14.5f,
                multiline: true,
                underlineStyle: false);

            input.textColor = ui.Palette.CodeFg;
            input.fontFamilies = new List<string> { "monospace", "system-ui" };

            var margin = new Margin();
            margin.Left.Value = 14f;
            margin.Right.Value = 18f;
            margin.Top.Value = 12f;
            margin.Bottom.Value = 12f;
            input.margin = margin;

            var container = input.transform.parent as RectTransform;
            if (container != null)
            {
                if (container.TryGetComponent<Image>(out var bg))
                {
                    bg.color = ui.Palette.CodeBg;
                }
                if (container.TryGetComponent<LayoutElement>(out var le))
                {
                    le.minHeight = height;
                    le.preferredHeight = height;
                    le.flexibleWidth = 0.85f;
                }

                var scrollbar = CreateVerticalScrollbar(container, ui);
                var wasActive = input.gameObject.activeSelf;
                input.gameObject.SetActive(false);
                var textScrollbar = input.gameObject.AddComponent<TextScrollbar>();
                BindVerticalTextScrollbar(textScrollbar, input, scrollbar);
                input.gameObject.SetActive(wasActive);
            }

            return input;
        }

        private sealed class DualScrollSync : MonoBehaviour
        {
            private readonly struct ScrollAnchor
            {
                public readonly float RenderedY;
                public readonly float SourceY;

                public ScrollAnchor(float renderedY, float sourceY)
                {
                    RenderedY = renderedY;
                    SourceY = sourceY;
                }
            }

            private const float ScrollEpsilon = 0.05f;
            private const float OverflowEpsilon = 0.001f;
            private const float DimensionEpsilon = 0.5f;

            private TextBlock? m_rendered;
            private TextBlockRenderTextureProducer? m_renderedProducer;
            private TextInput? m_source;
            private string m_parserId = XmlRichTextParser.Id;
            private string m_sourceText = string.Empty;

            private readonly List<ScrollAnchor> m_anchors = new();
            private bool m_anchorsDirty = true;
            private float m_cachedRenderedWidth = -1f;
            private float m_cachedRenderedContentHeight = -1f;
            private float m_cachedRenderedViewportHeight = -1f;
            private float m_cachedSourceWidth = -1f;
            private float m_cachedSourceContentHeight = -1f;
            private float m_cachedSourceViewportHeight = -1f;

            private bool m_initialized;
            private bool m_pendingSyncSourceFromRendered;
            private float m_lastRenderedScrollY;
            private float m_lastSourceScrollY;

            public void Bind(TextBlock rendered, TextBlockRenderTextureProducer? renderedProducer, TextInput source)
            {
                m_rendered = rendered;
                m_renderedProducer = renderedProducer;
                m_source = source;
                m_anchorsDirty = true;
                ResetTracking();
            }

            public void SetDocument(string parserId, string sourceText)
            {
                m_parserId = parserId;
                m_sourceText = sourceText ?? string.Empty;
                m_anchorsDirty = true;
            }

            public void MarkAnchorsDirty()
            {
                m_anchorsDirty = true;
            }

            public void ResetTracking()
            {
                m_initialized = false;
                m_pendingSyncSourceFromRendered = false;
                m_lastRenderedScrollY = 0f;
                m_lastSourceScrollY = 0f;
            }

            public void QueueSyncSourceFromRendered()
            {
                m_pendingSyncSourceFromRendered = true;
                m_anchorsDirty = true;
            }

            private void LateUpdate()
            {
                if (m_rendered == null || m_source == null ||
                    !m_rendered.isActiveAndEnabled || !m_source.isActiveAndEnabled)
                {
                    m_initialized = false;
                    return;
                }

                if (!m_rendered.TryGetScrollState(out var renderedState) ||
                    !m_source.TryGetScrollState(out var sourceState))
                {
                    m_initialized = false;
                    return;
                }

                EnsureAnchorsUpToDate(renderedState, sourceState);

                if (m_pendingSyncSourceFromRendered)
                {
                    m_pendingSyncSourceFromRendered = false;
                    var mappedSourceY = MapRenderedToSource(renderedState.ScrollY, renderedState, sourceState);
                    SyncTargetY(m_source, mappedSourceY, ref sourceState);
                    m_lastRenderedScrollY = renderedState.ScrollY;
                    m_lastSourceScrollY = sourceState.ScrollY;
                    m_initialized = true;
                    return;
                }

                if (!m_initialized)
                {
                    m_lastRenderedScrollY = renderedState.ScrollY;
                    m_lastSourceScrollY = sourceState.ScrollY;
                    m_initialized = true;
                    return;
                }

                var renderedChanged = Mathf.Abs(renderedState.ScrollY - m_lastRenderedScrollY) > ScrollEpsilon;
                var sourceChanged = Mathf.Abs(sourceState.ScrollY - m_lastSourceScrollY) > ScrollEpsilon;

                if (renderedChanged && !sourceChanged)
                {
                    var mappedSourceY = MapRenderedToSource(renderedState.ScrollY, renderedState, sourceState);
                    SyncTargetY(m_source, mappedSourceY, ref sourceState);
                }
                else if (sourceChanged && !renderedChanged)
                {
                    var mappedRenderedY = MapSourceToRendered(sourceState.ScrollY, renderedState, sourceState);
                    SyncTargetY(m_rendered, mappedRenderedY, ref renderedState);
                }

                m_lastRenderedScrollY = renderedState.ScrollY;
                m_lastSourceScrollY = sourceState.ScrollY;
            }

            private void EnsureAnchorsUpToDate(TextScrollState renderedState, TextScrollState sourceState)
            {
                var dimensionsChanged =
                    Mathf.Abs(renderedState.ViewportWidth - m_cachedRenderedWidth) > DimensionEpsilon ||
                    Mathf.Abs(renderedState.ContentHeight - m_cachedRenderedContentHeight) > DimensionEpsilon ||
                    Mathf.Abs(renderedState.ViewportHeight - m_cachedRenderedViewportHeight) > DimensionEpsilon ||
                    Mathf.Abs(sourceState.ViewportWidth - m_cachedSourceWidth) > DimensionEpsilon ||
                    Mathf.Abs(sourceState.ContentHeight - m_cachedSourceContentHeight) > DimensionEpsilon ||
                    Mathf.Abs(sourceState.ViewportHeight - m_cachedSourceViewportHeight) > DimensionEpsilon;

                if (!m_anchorsDirty && !dimensionsChanged)
                {
                    return;
                }

                m_anchorsDirty = false;
                m_cachedRenderedWidth = renderedState.ViewportWidth;
                m_cachedRenderedContentHeight = renderedState.ContentHeight;
                m_cachedRenderedViewportHeight = renderedState.ViewportHeight;
                m_cachedSourceWidth = sourceState.ViewportWidth;
                m_cachedSourceContentHeight = sourceState.ContentHeight;
                m_cachedSourceViewportHeight = sourceState.ViewportHeight;

                RebuildAnchors(renderedState, sourceState);
            }

            private void RebuildAnchors(TextScrollState renderedState, TextScrollState sourceState)
            {
                m_anchors.Clear();

                var renderedMaxScroll = Mathf.Max(0f, renderedState.ContentHeight - renderedState.ViewportHeight);
                var sourceMaxScroll = Mathf.Max(0f, sourceState.ContentHeight - sourceState.ViewportHeight);
                m_anchors.Add(new ScrollAnchor(0f, 0f));

                if (renderedMaxScroll <= OverflowEpsilon || sourceMaxScroll <= OverflowEpsilon ||
                    string.IsNullOrEmpty(m_sourceText) ||
                    renderedState.ViewportWidth <= 1f || sourceState.ViewportWidth <= 1f)
                {
                    if (renderedMaxScroll > OverflowEpsilon || sourceMaxScroll > OverflowEpsilon)
                    {
                        m_anchors.Add(new ScrollAnchor(renderedMaxScroll, sourceMaxScroll));
                    }
                    return;
                }

                if (!RichTextParserService.TryCreate(m_parserId, out var parser) || parser == null)
                {
                    m_anchors.Add(new ScrollAnchor(renderedMaxScroll, sourceMaxScroll));
                    return;
                }

                ParagraphPayload payload;
                try
                {
                    payload = parser.Parse(m_sourceText, new RichTextParseContext(locale: ShowcaseLocalization.CurrentLocale));
                }
                catch
                {
                    m_anchors.Add(new ScrollAnchor(renderedMaxScroll, sourceMaxScroll));
                    return;
                }

                var matchedOffsets = CollectBlockSourceMatches(payload, m_sourceText);
                if (matchedOffsets.Count == 0)
                {
                    m_anchors.Add(new ScrollAnchor(renderedMaxScroll, sourceMaxScroll));
                    return;
                }

                try
                {
                    var renderedFontSize = m_renderedProducer != null ? m_renderedProducer.textStyle.size : ShowcaseSharedState.FontSize;
                    var renderedLineHeight = m_renderedProducer != null ? m_renderedProducer.textStyle.lineHeight : 1.55f;
                    var renderedAlign = m_renderedProducer != null ? m_renderedProducer.paragraphStyle.textAlign : TextAlign.Start;
                    var sourceFontSize = m_source != null ? m_source.size : 14.5f;

                    using var renderedParaStyle = new SkiaParagraphStyle { TextAlign = renderedAlign };
                    using var renderedTextStyle = new SkiaTextStyle
                    {
                        FontSize = renderedFontSize,
                        Height = renderedLineHeight,
                        HeightOverride = true,
                        Locale = ShowcaseLocalization.CurrentLocale
                    };
                    using var renderedParagraph = payload.ToParagraph(renderedParaStyle, renderedTextStyle);
                    renderedParagraph.Layout(renderedState.ViewportWidth);

                    using var sourceParaStyle = new SkiaParagraphStyle { TextAlign = TextAlign.Start };
                    using var sourceTextStyle = new SkiaTextStyle
                    {
                        FontSize = sourceFontSize,
                        Locale = ShowcaseLocalization.CurrentLocale
                    };
                    sourceTextStyle.SetFontFamilies(new List<string> { "monospace", "system-ui" });
                    using var sourceBuilder = new ParagraphBuilder(sourceParaStyle);
                    sourceBuilder.PushStyle(sourceTextStyle);
                    sourceBuilder.AddText(m_sourceText);
                    using var sourceParagraph = sourceBuilder.Build();
                    sourceParagraph.Layout(sourceState.ViewportWidth);

                    var renderedScaleY = renderedParagraph.Height > OverflowEpsilon
                        ? renderedState.ContentHeight / renderedParagraph.Height
                        : 1f;
                    var sourceScaleY = sourceParagraph.Height > OverflowEpsilon
                        ? sourceState.ContentHeight / sourceParagraph.Height
                        : 1f;

                    var prevRenderedY = 0f;
                    var prevSourceY = 0f;
                    for (var i = 0; i < matchedOffsets.Count; ++i)
                    {
                        var (renderedUtf16, sourceUtf16) = matchedOffsets[i];
                        var rRects = renderedParagraph.GetRectsForRange(renderedUtf16, renderedUtf16 + 1);
                        var sRects = sourceParagraph.GetRectsForRange(sourceUtf16, sourceUtf16 + 1);
                        if (rRects.Count == 0 || sRects.Count == 0)
                        {
                            continue;
                        }

                        var rY = rRects[0].y * renderedScaleY;
                        var sY = sRects[0].y * sourceScaleY;
                        if (rY <= prevRenderedY + 1f || sY <= prevSourceY + 1f)
                        {
                            continue;
                        }
                        if (rY >= renderedMaxScroll - 1f || sY >= sourceMaxScroll - 1f)
                        {
                            break;
                        }

                        m_anchors.Add(new ScrollAnchor(rY, sY));
                        prevRenderedY = rY;
                        prevSourceY = sY;
                    }
                }
                catch
                {
                    // Fall back to proportional endpoints below if measurement fails.
                }

                m_anchors.Add(new ScrollAnchor(renderedMaxScroll, sourceMaxScroll));
            }

            private static List<(int RenderedUtf16, int SourceUtf16)> CollectBlockSourceMatches(
                ParagraphPayload payload,
                string sourceText)
            {
                var matches = new List<(int RenderedUtf16, int SourceUtf16)>();
                var renderedCursor = 0;
                var sourceCursor = 0;

                for (var b = 0; b < payload.Blocks.Count; ++b)
                {
                    if (b > 0)
                    {
                        renderedCursor += 1; // '\n' separator inserted between blocks by ToParagraph
                    }

                    var block = payload.Blocks[b];
                    var blockStart = renderedCursor;
                    var blockTextBuilder = new System.Text.StringBuilder();
                    for (var s = 0; s < block.Segments.Count; ++s)
                    {
                        var seg = block.Segments[s];
                        if (!string.IsNullOrEmpty(seg.Content))
                        {
                            blockTextBuilder.Append(seg.Content);
                            renderedCursor += seg.Content.Length;
                        }
                    }

                    var blockText = blockTextBuilder.ToString();
                    var lineStart = 0;
                    while (lineStart < blockText.Length)
                    {
                        var newlineIndex = blockText.IndexOf('\n', lineStart);
                        var lineEnd = newlineIndex >= 0 ? newlineIndex : blockText.Length;
                        var line = blockText.Substring(lineStart, lineEnd - lineStart);
                        if (TryMatchLineInSource(line, sourceText, ref sourceCursor, out var sourceOffset))
                        {
                            matches.Add((blockStart + lineStart, sourceOffset));
                        }

                        lineStart = newlineIndex >= 0 ? newlineIndex + 1 : blockText.Length;
                    }
                }

                return matches;
            }

            private static bool TryMatchLineInSource(
                string renderedLine,
                string sourceText,
                ref int sourceCursor,
                out int matchedOffset)
            {
                matchedOffset = -1;
                var trimmed = StripListPrefix(renderedLine.Trim());
                if (trimmed.Length < 2)
                {
                    return false;
                }

                // Try progressively shorter prefixes so inline markup splitting doesn't break matching.
                var probeLen = Math.Min(trimmed.Length, 20);
                for (var attempt = 0; attempt < 3; ++attempt)
                {
                    var len = attempt switch
                    {
                        0 => probeLen,
                        1 => Math.Min(trimmed.Length, 8),
                        _ => FirstTokenLength(trimmed)
                    };
                    if (len < 2)
                    {
                        continue;
                    }

                    var probe = trimmed.Substring(0, len);
                    var found = sourceText.IndexOf(probe, sourceCursor, StringComparison.Ordinal);
                    if (found >= 0)
                    {
                        matchedOffset = found;
                        sourceCursor = found + probe.Length;
                        return true;
                    }
                }

                return false;
            }

            private static string StripListPrefix(string text)
            {
                var i = 0;
                while (i < text.Length)
                {
                    var ch = text[i];
                    if (ch == '•' || ch == '◦' || ch == '▪' || ch == '☑' || ch == '☐' ||
                        ch == '✓' || ch == '○' || ch == '◆' || ch == '◇' || ch == '-' ||
                        ch == '*' || char.IsWhiteSpace(ch))
                    {
                        i++;
                        continue;
                    }
                    break;
                }
                return i > 0 ? text.Substring(i).TrimStart() : text;
            }

            private static int FirstTokenLength(string text)
            {
                var len = 0;
                while (len < text.Length && !char.IsWhiteSpace(text[len]) && len < 16)
                {
                    len++;
                }
                return len;
            }

            private float MapRenderedToSource(float renderedScrollY, TextScrollState renderedState, TextScrollState sourceState)
            {
                if (m_anchors.Count < 2)
                {
                    var maxR = Mathf.Max(0f, renderedState.ContentHeight - renderedState.ViewportHeight);
                    var maxS = Mathf.Max(0f, sourceState.ContentHeight - sourceState.ViewportHeight);
                    return maxR > OverflowEpsilon ? Mathf.Clamp01(renderedScrollY / maxR) * maxS : 0f;
                }

                if (renderedScrollY <= m_anchors[0].RenderedY)
                {
                    return m_anchors[0].SourceY;
                }

                var last = m_anchors.Count - 1;
                if (renderedScrollY >= m_anchors[last].RenderedY)
                {
                    return m_anchors[last].SourceY;
                }

                for (var i = 0; i < last; ++i)
                {
                    var a = m_anchors[i];
                    var b = m_anchors[i + 1];
                    if (renderedScrollY >= a.RenderedY && renderedScrollY <= b.RenderedY)
                    {
                        var span = b.RenderedY - a.RenderedY;
                        var t = span > OverflowEpsilon ? (renderedScrollY - a.RenderedY) / span : 0f;
                        return Mathf.Lerp(a.SourceY, b.SourceY, t);
                    }
                }

                return m_anchors[last].SourceY;
            }

            private float MapSourceToRendered(float sourceScrollY, TextScrollState renderedState, TextScrollState sourceState)
            {
                if (m_anchors.Count < 2)
                {
                    var maxR = Mathf.Max(0f, renderedState.ContentHeight - renderedState.ViewportHeight);
                    var maxS = Mathf.Max(0f, sourceState.ContentHeight - sourceState.ViewportHeight);
                    return maxS > OverflowEpsilon ? Mathf.Clamp01(sourceScrollY / maxS) * maxR : 0f;
                }

                if (sourceScrollY <= m_anchors[0].SourceY)
                {
                    return m_anchors[0].RenderedY;
                }

                var last = m_anchors.Count - 1;
                if (sourceScrollY >= m_anchors[last].SourceY)
                {
                    return m_anchors[last].RenderedY;
                }

                for (var i = 0; i < last; ++i)
                {
                    var a = m_anchors[i];
                    var b = m_anchors[i + 1];
                    if (sourceScrollY >= a.SourceY && sourceScrollY <= b.SourceY)
                    {
                        var span = b.SourceY - a.SourceY;
                        var t = span > OverflowEpsilon ? (sourceScrollY - a.SourceY) / span : 0f;
                        return Mathf.Lerp(a.RenderedY, b.RenderedY, t);
                    }
                }

                return m_anchors[last].RenderedY;
            }

            private static void SyncTargetY(ITextScrollTarget target, float targetScrollY, ref TextScrollState targetState)
            {
                var maxScroll = targetState.ContentHeight - targetState.ViewportHeight;
                var percentY = maxScroll > OverflowEpsilon ? Mathf.Clamp01(targetScrollY / maxScroll) : 0f;
                target.ScrollToPercentY(percentY, animated: false);
                if (target.TryGetScrollState(out var updatedState))
                {
                    targetState = updatedState;
                }
            }
        }

        private static Scrollbar CreateVerticalScrollbar(Transform parent, ShowcaseUIFactory ui)
        {
            var sbRect = ui.CreatePanel(parent, "VerticalScrollbar", ui.Palette.ScrollTrack, ShowcaseTheme.RoundedRectSprite(3, false));
            sbRect.anchorMin = new Vector2(1f, 0f);
            sbRect.anchorMax = new Vector2(1f, 1f);
            sbRect.pivot = new Vector2(1f, 0.5f);
            sbRect.sizeDelta = new Vector2(6f, -16f);
            sbRect.anchoredPosition = new Vector2(-4f, 0f);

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
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.size = 1f;
            return scrollbar;
        }

        private static void BindVerticalTextScrollbar(TextScrollbar textScrollbar, TextBlock block, Scrollbar verticalScrollbar)
        {
            s_textScrollbarTextBlockField?.SetValue(textScrollbar, block);
            s_textScrollbarVerticalField?.SetValue(textScrollbar, verticalScrollbar);
        }

        private static void BindVerticalTextScrollbar(TextScrollbar textScrollbar, TextInput input, Scrollbar verticalScrollbar)
        {
            s_textScrollbarTextInputField?.SetValue(textScrollbar, input);
            s_textScrollbarVerticalField?.SetValue(textScrollbar, verticalScrollbar);
        }

        private static string LoadHorizontalXmlSample()
        {
            var asset = Resources.Load<TextAsset>(HorizontalExampleResourcePath);
            if (asset != null && !string.IsNullOrWhiteSpace(asset.text))
            {
                var trimmed = asset.text.Trim();
                const string prefix = "<font size=\"32\">";
                const string suffix = "</font>";
                if (trimmed.StartsWith(prefix, StringComparison.Ordinal) &&
                    trimmed.EndsWith(suffix, StringComparison.Ordinal))
                {
                    trimmed = trimmed.Substring(prefix.Length, trimmed.Length - prefix.Length - suffix.Length).Trim();
                }

                return trimmed
                    .Replace("size=\"56\"", "size=\"34\"")
                    .Replace("margin-top: 64px", "margin-top: 32px");
            }

            return
                "<p><font color=\"#7dd3fc\" size=\"30\" weight=\"700\">Milestro XML Rich Text</font></p>" +
                "<p><b>Bold</b> / <i>Italic</i> / <u>Underline</u> / <s>Strikethrough</s> / H<sub>2</sub>O / E = mc<sup>2</sup></p>" +
                "<p><font color=\"oklch(74% 0.16 230)\">OKLCH Color</font> · <ruby>漢字<rt>かんじ</rt></ruby> · " +
                "<span style=\"font-feature-settings: 'chws' 1\">「标点挤压」，测试。</span></p>";
        }

#if NET_STANDARD_2_1
        private const string MarkdownSample =
@"# Milestro Markdown & `MarkdownStyleOptions`

CommonMark + Markdig emphasis extras & task lists rendered directly through **Milestro's Skia paragraph pipeline**. Switch **MarkdownStyleOptions** presets in the Inspector to restyle code tints, task markers, thematic breaks, and heading transforms live!

---

" + @"## Inline Code & Multilingual Mixing

- **Bold**, *Italic*, ***Bold Italic***, and ~~Strikethrough~~
- Literal case inside headings & inline code: `producer.richTextParserId = MarkdownRichTextParser.Id;`
- Multilingual: 简体中文、繁體中文、日本語、한국어与 English 混排

" + @"## Release Checklist (Task Lists)

- [x] BudouX phrase breaking (`word-break: auto-phrase`) & `text-wrap: pretty`
- [x] Vertical-RL / Vertical-LR & dual-side `<ruby>` annotations
- [x] Configurable `MarkdownStyleOptions` (code pills, task icons, rules)
- [ ] Try switching **Default / Cyan Docs / Editorial** in the Inspector

---

```text
Option                        Default        Cyan Docs       Editorial
────────────────────────────  ─────────────  ──────────────  ──────────────
InlineCodeBackgroundColor     rgba(128,42)   #0e7490 (cyan)  #d97706 (warm)
CheckedTaskPrefix             ☑              ✓ (#34d399)     ◆ (#fbbf24)
StrikethroughCompletedTasks   false          true            toggleable
HeadingTextTransform          None           None            SmallCaps
```

```csharp
var parser = new MarkdownRichTextParser(new MarkdownStyleOptions {
    StrikethroughCompletedTasks = true,
    HeadingTextTransform = TextTransform.SmallCaps,
});
```

> Blockquotes inherit the active paragraph style and apply left indentation automatically.

Visit [Milestro Documentation](https://example.com/milestro) for full parser options.
";
#endif

        private const string TmproSample =
@"<size=145%><b><color=#7DD3FC>TMPro Compatibility Layer</color></b></size>

Switch existing TextMesh Pro markup onto Milestro without rewriting every string asset:

<b>Bold</b> · <i>Italic</i> · <u>Underline</u> · <s>Strikethrough</s> · <mark=#3366FF55>Highlighted Mark</mark>

<font-weight=300>Weight 300</font-weight> · <font-weight=600>Weight 600</font-weight> · <font-weight=900>Weight 900</font-weight>

Chemistry & Math: H<sub>2</sub>O, CO<sub>2</sub>, E = mc<sup>2</sup> · <voffset=0.25em>Raised voffset</voffset>

<cspace=2px>Wide character spacing</cspace> · <uppercase>uppercase transform</uppercase> · <smallcaps>Small Caps Title</smallcaps>

<align=center><color=#86EFAC>Centered TMPro block with <noparse><b>literal noparse tags</b></noparse></color></align>
";
    }
}
