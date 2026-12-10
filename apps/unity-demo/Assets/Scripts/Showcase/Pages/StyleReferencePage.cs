#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Demo.Showcase.Data;
using Milestro.Model;
using Milestro.RichTextParser;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Demo.Showcase.Pages
{
    public sealed class StyleReferencePage : ShowcasePageBase, IDisposable
    {
        private static readonly FieldInfo? s_textScrollbarTextBlockField =
            typeof(TextScrollbar).GetField("m_textBlock", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo? s_textScrollbarHorizontalField =
            typeof(TextScrollbar).GetField("m_horizontalScrollbar", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly StyleDocEntryAsset _entry;
        private ShowcaseUIFactory? m_ui;

        private readonly List<Button> m_presetButtons = new();
        private readonly Dictionary<TextAlign, Button> m_alignButtons = new();
        private readonly Dictionary<WritingMode, Button> m_verticalModeButtons = new();
        private readonly Dictionary<int, Button> m_maxLinesButtons = new();
        private readonly List<(TextLabel label, string key)> m_localizedLabels = new();

        private TextBlock? m_headerTitle;
        private TextBlock? m_headerLead;
        private TextBlock? m_previewSectionTitle;
        private TextBlock? m_playgroundSectionTitle;
        private TextLabel? m_resetButtonLabel;
        private TextBlock? m_inspTypoSectionTitle;
        private TextBlock? m_inspAlignSectionTitle;
        private TextBlock? m_inspModeSectionTitle;
        private TextBlock? m_inspClampSectionTitle;

        private RectTransform? m_verticalViewportRect;
        private LayoutElement? m_verticalViewportLayout;
        private TextBlock? m_previewBlock;
        private TextBlockRenderTextureProducer? m_previewProducer;

        private TextBlock? m_noteTextBlock;

        private TextInput? m_xmlEditor;
        private RectTransform? m_errorBanner;
        private TextBlock? m_errorTextBlock;

        private TextLabel? m_fontSizeLabel;
        private Slider? m_heightSlider;
        private TextLabel? m_heightLabel;

        private int m_activePresetIndex;
        private float m_containerHeight;
        private TextAlign m_activeAlign = TextAlign.Start;
        private WritingMode m_activeVerticalMode = WritingMode.VerticalRl;
        private int m_activeMaxLines = 1;
        private bool m_syncingEditor;

        // Per-feature interactive parameter states
        private int m_weightVal = 550;
        private int m_widthAxisVal = 100;
        private float m_letterSpacingVal = 2.0f;
        private float m_fontScaleVal = 1.15f;
        private int m_baselinePxVal = 8;
        private int m_oklchL = 62;
        private float m_oklchC = 0.16f;
        private int m_oklchH = 230;
        private int m_oklchAlpha = 100;
        private string m_decoStyle = "wavy";
        private int m_decoThicknessPct = 150;
        private readonly Dictionary<string, Button> m_decoStyleButtons = new(StringComparer.Ordinal);
        private float m_strokeWidthVal = 2.0f;
        private int m_shadowBlurVal = 8;
        private float m_indentEmVal = 2.0f;
        private float m_rubySizeVal = 0.50f;
        private int m_rubyGapVal = 2;

        public StyleReferencePage(StyleDocEntryAsset entry)
        {
            _entry = entry ?? throw new ArgumentNullException(nameof(entry));
            m_containerHeight = Mathf.Clamp(_entry.defaultContainerHeight > 0f ? Mathf.Min(_entry.defaultContainerHeight, 340f) : 340f, 240f, 500f);
            m_activeVerticalMode = IsVerticalMode(_entry.writingMode) ? _entry.writingMode : WritingMode.VerticalRl;
            m_activeMaxLines = IsEllipsisEntry ? 1 : 0;
        }

        public override string PageId => _entry.pageId;
        public override string NavTitleKey => $"doc.{_entry.pageId}.nav";
        public override string InspectorTag => _entry.navTitle;

        private static bool IsVerticalMode(WritingMode mode) =>
            mode == WritingMode.VerticalRl || mode == WritingMode.VerticalLr;

        private bool IsVertical => IsVerticalMode(_entry.writingMode);

        private bool IsEllipsisEntry =>
            string.Equals(_entry.pageId, "ellipsis-truncation", StringComparison.Ordinal);

        public override void Build(RectTransform parent, ShowcaseUIFactory ui)
        {
            m_ui = ui;
            m_presetButtons.Clear();
            m_localizedLabels.Clear();
            m_oklchL = ui.Palette.IsDark ? 75 : 56;

            var root = CreatePageRoot(parent);

            ui.CreatePageHeader(
                root,
                string.Empty,
                $"doc.{_entry.pageId}.title",
                $"doc.{_entry.pageId}.summary",
                out m_headerTitle,
                out m_headerLead);

            // Preset selector bar (auto-wrapping flow layout so multi-button rows never overflow stage width)
            if (_entry.presets != null && _entry.presets.Count > 0)
            {
                var presetBar = ui.CreateFlowRow(root, "PresetBar", spacingX: 8f, spacingY: 8f);
                for (var i = 0; i < _entry.presets.Count; ++i)
                {
                    var index = i;
                    var preset = _entry.presets[i];
                    var label = string.IsNullOrEmpty(preset.label) ? $"Preset {i + 1}" : preset.label;
                    var btn = ui.CreateButton(
                        presetBar,
                        $"Preset_{i}",
                        label,
                        () => SelectPreset(index),
                        activeStyle: i == 0);
                    m_presetButtons.Add(btn);
                }
            }

            // Optional page-specific interactive parameter sliders (e.g. Weight 100-1000, OKLCH, Spacing, Ruby...)
            BuildInteractiveParameterControlsIfApplicable(root, ui);

            // Flat Preview Section (single surface, no nested card box or tag pill)
            ui.CreateCard(root, "mdn.preview", null, out var previewBody, out m_previewSectionTitle);

            var initialXml = GetPresetXml(0);
            if (IsVertical)
            {
                BuildVerticalPreview(previewBody, ui, initialXml);
            }
            else
            {
                BuildHorizontalPreview(previewBody, ui, initialXml);
            }

            // Clean unboxed note caption
            m_noteTextBlock = ui.CreateTextBlock(
                previewBody,
                "NoteText",
                string.Empty,
                13.5f,
                ui.Palette.TextSecondary,
                richText: false,
                weight: FontWeight.Normal);
            m_noteTextBlock.GetComponent<TextBlockRenderTextureProducer>().textStyle.lineHeight = 1.5f;

            ui.CreateDivider(root);

            // Flat Editable XML Source Section
            var playgroundSection = ui.CreateCard(root, "mdn.playground", null, out var playgroundBody, out m_playgroundSectionTitle);
            var cardHeader = playgroundSection.Find("CardHeader");
            if (cardHeader != null)
            {
                var resetBtn = ui.CreateButton(cardHeader, "ResetPresetButton", ShowcaseLocalization.T("mdn.reset"), ResetActivePreset, activeStyle: false, fontSize: 12.5f);
                m_resetButtonLabel = resetBtn.GetComponentInChildren<TextLabel>(true);
                var resetLe = resetBtn.GetComponent<LayoutElement>();
                if (resetLe != null)
                {
                    resetLe.minHeight = 26f;
                    resetLe.preferredHeight = 26f;
                }
            }

            m_xmlEditor = ui.CreateTextInput(
                playgroundBody,
                "XmlPlaygroundEditor",
                initialXml,
                14.5f,
                multiline: true,
                underlineStyle: false);

            m_xmlEditor.fontFamilies = new List<string> { "monospace" };
            m_xmlEditor.textColor = ui.Palette.CodeFg;

            if (m_xmlEditor.transform.parent != null)
            {
                var editorContainer = m_xmlEditor.transform.parent;
                if (editorContainer.TryGetComponent<Image>(out var containerBg))
                {
                    containerBg.color = ui.Palette.CodeBg;
                }

                if (editorContainer.TryGetComponent<LayoutElement>(out var containerLe))
                {
                    containerLe.minHeight = 132f;
                    containerLe.preferredHeight = 150f;
                }
            }

            m_xmlEditor.onValueChanged.AddListener(OnEditorValueChanged);

            // Inline XML validation error banner (hidden unless invalid XML is typed)
            m_errorBanner = ui.CreatePanel(
                playgroundBody,
                "XmlErrorBanner",
                new Color(ui.Palette.Danger.r, ui.Palette.Danger.g, ui.Palette.Danger.b, 0.12f),
                ShowcaseTheme.RoundedRectSprite(8, false));
            ui.CreateBorderOverlay(m_errorBanner, 8, ui.Palette.Danger);
            var errVlg = m_errorBanner.gameObject.AddComponent<VerticalLayoutGroup>();
            errVlg.padding = new RectOffset(12, 12, 8, 8);
            errVlg.childControlWidth = true;
            errVlg.childControlHeight = true;
            errVlg.childForceExpandWidth = true;
            errVlg.childForceExpandHeight = false;

            m_errorTextBlock = ui.CreateTextBlock(
                m_errorBanner,
                "XmlErrorText",
                string.Empty,
                13.5f,
                ui.Palette.Danger,
                richText: false,
                weight: FontWeight.Medium);
            m_errorBanner.gameObject.SetActive(false);

            ApplyPresetState(0, updateEditor: true);
            ShowcaseSharedState.OnFontSizeChanged += HandleSharedFontSizeChanged;
        }

        public void Dispose()
        {
            ShowcaseSharedState.OnFontSizeChanged -= HandleSharedFontSizeChanged;
        }

        public override void BuildInspector(RectTransform inspectorContainer, ShowcaseUIFactory ui)
        {
            m_ui = ui;
            m_alignButtons.Clear();
            m_verticalModeButtons.Clear();
            m_maxLinesButtons.Clear();

            var typoBody = ui.CreateInspectorSection(inspectorContainer, "insp.typo");
            if (typoBody.parent != null)
            {
                var t = typoBody.parent.Find("SectionTitle");
                if (t != null) m_inspTypoSectionTitle = t.GetComponent<TextBlock>();
            }

            ui.CreateSharedFontSizeSlider(
                typoBody,
                newSize =>
                {
                    if (m_previewProducer != null)
                    {
                        m_previewProducer.textStyle.size = newSize;
                    }
                },
                out m_fontSizeLabel);

            if (IsVertical)
            {
                m_heightSlider = ui.CreateInspectorSlider(
                    typoBody,
                    "insp.containerHeight",
                    240f,
                    500f,
                    m_containerHeight,
                    v => $"{v:0}px",
                    v =>
                    {
                        m_containerHeight = Mathf.Round(v);
                        ApplyVerticalHeight(m_containerHeight);
                    },
                    wholeNumbers: true);
                m_heightLabel = FindSliderNameLabel(m_heightSlider);

                var modeBody = ui.CreateInspectorSection(inspectorContainer, "insp.writingMode");
                if (modeBody.parent != null)
                {
                    var t = modeBody.parent.Find("SectionTitle");
                    if (t != null) m_inspModeSectionTitle = t.GetComponent<TextBlock>();
                }

                var modeKeys = new[] { "chip.writingMode.rl", "chip.writingMode.lr" };
                var modeRow = ui.CreateInspectorChipRow(modeBody, new (string label, Action onClick, bool active)[]
                {
                    (ShowcaseLocalization.T(modeKeys[0]), () => SetVerticalWritingMode(WritingMode.VerticalRl), m_activeVerticalMode == WritingMode.VerticalRl),
                    (ShowcaseLocalization.T(modeKeys[1]), () => SetVerticalWritingMode(WritingMode.VerticalLr), m_activeVerticalMode == WritingMode.VerticalLr)
                });

                var modes = new[] { WritingMode.VerticalRl, WritingMode.VerticalLr };
                for (var i = 0; i < modes.Length; ++i)
                {
                    var chipTransform = modeRow.Find($"Chip_{i}");
                    if (chipTransform != null && chipTransform.TryGetComponent<Button>(out var btn))
                    {
                        m_verticalModeButtons[modes[i]] = btn;
                        var chipLabel = btn.GetComponentInChildren<TextLabel>(true);
                        if (chipLabel != null) m_localizedLabels.Add((chipLabel, modeKeys[i]));
                    }
                }
            }
            else
            {
                var alignBody = ui.CreateInspectorSection(inspectorContainer, "insp.align");
                if (alignBody.parent != null)
                {
                    var t = alignBody.parent.Find("SectionTitle");
                    if (t != null) m_inspAlignSectionTitle = t.GetComponent<TextBlock>();
                }

                var alignKeys = new[] { "chip.align.start", "chip.align.center", "chip.align.right", "chip.align.justify" };
                var row = ui.CreateInspectorChipRow(alignBody, new (string label, Action onClick, bool active)[]
                {
                    (ShowcaseLocalization.T(alignKeys[0]), () => SetAlignment(TextAlign.Start), m_activeAlign == TextAlign.Start),
                    (ShowcaseLocalization.T(alignKeys[1]), () => SetAlignment(TextAlign.Center), m_activeAlign == TextAlign.Center),
                    (ShowcaseLocalization.T(alignKeys[2]), () => SetAlignment(TextAlign.Right), m_activeAlign == TextAlign.Right),
                    (ShowcaseLocalization.T(alignKeys[3]), () => SetAlignment(TextAlign.Justify), m_activeAlign == TextAlign.Justify)
                });

                var aligns = new[] { TextAlign.Start, TextAlign.Center, TextAlign.Right, TextAlign.Justify };
                for (var i = 0; i < aligns.Length; ++i)
                {
                    var chipTransform = row.Find($"Chip_{i}");
                    if (chipTransform != null && chipTransform.TryGetComponent<Button>(out var btn))
                    {
                        m_alignButtons[aligns[i]] = btn;
                        var chipLabel = btn.GetComponentInChildren<TextLabel>(true);
                        if (chipLabel != null) m_localizedLabels.Add((chipLabel, alignKeys[i]));
                    }
                }

                if (IsEllipsisEntry)
                {
                    var clampBody = ui.CreateInspectorSection(inspectorContainer, "insp.maxLines");
                    if (clampBody.parent != null)
                    {
                        var t = clampBody.parent.Find("SectionTitle");
                        if (t != null) m_inspClampSectionTitle = t.GetComponent<TextBlock>();
                    }

                    var clampValues = new[] { 1, 2, 3, 0 };
                    var clampKeys = new[] { "chip.lines.1", "chip.lines.2", "chip.lines.3", "chip.lines.off" };
                    var clampRow = ui.CreateInspectorChipRow(clampBody, new (string label, Action onClick, bool active)[]
                    {
                        (ShowcaseLocalization.T(clampKeys[0]), () => SetMaxLines(1), m_activeMaxLines == 1),
                        (ShowcaseLocalization.T(clampKeys[1]), () => SetMaxLines(2), m_activeMaxLines == 2),
                        (ShowcaseLocalization.T(clampKeys[2]), () => SetMaxLines(3), m_activeMaxLines == 3),
                        (ShowcaseLocalization.T(clampKeys[3]), () => SetMaxLines(0), m_activeMaxLines == 0)
                    });

                    for (var i = 0; i < clampValues.Length; ++i)
                    {
                        var chipTransform = clampRow.Find($"Chip_{i}");
                        if (chipTransform != null && chipTransform.TryGetComponent<Button>(out var btn))
                        {
                            m_maxLinesButtons[clampValues[i]] = btn;
                            var chipLabel = btn.GetComponentInChildren<TextLabel>(true);
                            if (chipLabel != null) m_localizedLabels.Add((chipLabel, clampKeys[i]));
                        }
                    }
                }
            }
        }

        public override void RefreshLocalization()
        {
            if (m_headerTitle != null) m_headerTitle.Text = ShowcaseLocalization.T($"doc.{_entry.pageId}.title");
            if (m_headerLead != null) m_headerLead.Text = ShowcaseLocalization.T($"doc.{_entry.pageId}.summary");
            if (m_previewSectionTitle != null) m_previewSectionTitle.Text = ShowcaseLocalization.T("mdn.preview");
            if (m_playgroundSectionTitle != null) m_playgroundSectionTitle.Text = ShowcaseLocalization.T("mdn.playground");
            if (m_resetButtonLabel != null) m_resetButtonLabel.Text = ShowcaseLocalization.T("mdn.reset");
            if (m_inspTypoSectionTitle != null) m_inspTypoSectionTitle.Text = ShowcaseLocalization.T("insp.typo");
            if (m_inspAlignSectionTitle != null) m_inspAlignSectionTitle.Text = ShowcaseLocalization.T("insp.align");
            if (m_inspModeSectionTitle != null) m_inspModeSectionTitle.Text = ShowcaseLocalization.T("insp.writingMode");
            if (m_inspClampSectionTitle != null) m_inspClampSectionTitle.Text = ShowcaseLocalization.T("insp.maxLines");
            if (m_fontSizeLabel != null) m_fontSizeLabel.Text = ShowcaseLocalization.T("insp.fontSize");
            if (m_heightLabel != null) m_heightLabel.Text = ShowcaseLocalization.T("insp.containerHeight");

            for (var i = 0; i < m_localizedLabels.Count; ++i)
            {
                var (lbl, key) = m_localizedLabels[i];
                if (lbl != null)
                {
                    lbl.Text = ShowcaseLocalization.T(key);
                }
            }

            if (m_previewProducer != null && !IsVertical)
            {
                m_previewProducer.textStyle.locale = ShowcaseLocalization.CurrentLocale;
            }
        }

        private void HandleSharedFontSizeChanged(float newSize)
        {
            if (m_previewProducer != null)
            {
                m_previewProducer.textStyle.size = newSize;
            }
        }

        private void BuildInteractiveParameterControlsIfApplicable(RectTransform root, ShowcaseUIFactory ui)
        {
            switch (_entry.pageId)
            {
                case "font-size-weight":
                {
                    var row = CreateColumnsRow(root, "InteractiveWeightControls");
                    AddSliderInColumn(row, ui, "ctrl.fontWeight", 100f, 1000f, m_weightVal, true, v => $"{v:0}", v =>
                    {
                        m_weightVal = Mathf.Clamp(Mathf.RoundToInt(v), 100, 1000);
                        PushInteractiveXml(BuildInteractiveWeightXml(m_weightVal, m_widthAxisVal));
                    });
                    AddSliderInColumn(row, ui, "ctrl.fontWidthAxis", 75f, 125f, m_widthAxisVal, true, v => $"{v:0}%", v =>
                    {
                        m_widthAxisVal = Mathf.RoundToInt(v);
                        PushInteractiveXml(BuildInteractiveWeightXml(m_weightVal, m_widthAxisVal));
                    });
                    break;
                }
                case "letter-spacing":
                {
                    var row = CreateColumnsRow(root, "InteractiveSpacingControls");
                    AddSliderInColumn(row, ui, "ctrl.letterSpacing", -2f, 10f, m_letterSpacingVal, false, v => $"{v:0.0}px", v =>
                    {
                        m_letterSpacingVal = v;
                        PushInteractiveXml(BuildInteractiveSpacingXml(m_letterSpacingVal, m_fontScaleVal));
                    });
                    AddSliderInColumn(row, ui, "ctrl.fontScale", 0.5f, 1.75f, m_fontScaleVal, false, v => $"{v:0.00}×", v =>
                    {
                        m_fontScaleVal = v;
                        PushInteractiveXml(BuildInteractiveSpacingXml(m_letterSpacingVal, m_fontScaleVal));
                    });
                    break;
                }
                case "baseline-shift":
                {
                    var row = CreateColumnsRow(root, "InteractiveBaselineControls");
                    AddSliderInColumn(row, ui, "ctrl.baselinePx", -16f, 20f, m_baselinePxVal, true, v => $"{v:+0;-0;0}px", v =>
                    {
                        m_baselinePxVal = Mathf.RoundToInt(v);
                        PushInteractiveXml(BuildInteractiveBaselineXml(m_baselinePxVal));
                    });
                    break;
                }
                case "text-color":
                {
                    var row1 = CreateColumnsRow(root, "InteractiveColorControls1");
                    AddSliderInColumn(row1, ui, "ctrl.oklchLightness", 30f, 90f, m_oklchL, true, v => $"{v:0}%", v =>
                    {
                        m_oklchL = Mathf.RoundToInt(v);
                        PushInteractiveXml(BuildInteractiveColorXml(m_oklchL, m_oklchC, m_oklchH, m_oklchAlpha));
                    });
                    AddSliderInColumn(row1, ui, "ctrl.oklchChroma", 0f, 0.28f, m_oklchC, false, v => v.ToString("0.00", CultureInfo.InvariantCulture), v =>
                    {
                        m_oklchC = v;
                        PushInteractiveXml(BuildInteractiveColorXml(m_oklchL, m_oklchC, m_oklchH, m_oklchAlpha));
                    });

                    var row2 = CreateColumnsRow(root, "InteractiveColorControls2");
                    AddSliderInColumn(row2, ui, "ctrl.oklchHue", 0f, 360f, m_oklchH, true, v => $"{v:0}°", v =>
                    {
                        m_oklchH = Mathf.RoundToInt(v);
                        PushInteractiveXml(BuildInteractiveColorXml(m_oklchL, m_oklchC, m_oklchH, m_oklchAlpha));
                    });
                    AddSliderInColumn(row2, ui, "ctrl.oklchAlpha", 10f, 100f, m_oklchAlpha, true, v => $"{v:0}%", v =>
                    {
                        m_oklchAlpha = Mathf.RoundToInt(v);
                        PushInteractiveXml(BuildInteractiveColorXml(m_oklchL, m_oklchC, m_oklchH, m_oklchAlpha));
                    });
                    break;
                }
                case "text-decoration":
                {
                    m_decoStyleButtons.Clear();
                    var styles = new[] { "solid", "double", "dotted", "dashed", "wavy" };
                    var styleRow = ui.CreateFlowRow(root, "InteractiveDecoStyleChips", spacingX: 6f, spacingY: 6f);
                    for (var i = 0; i < styles.Length; ++i)
                    {
                        var st = styles[i];
                        var btn = ui.CreateButton(styleRow, $"DecoStyle_{st}", st, () =>
                        {
                            m_decoStyle = st;
                            foreach (var kv in m_decoStyleButtons)
                            {
                                ui.SetButtonActiveStyle(kv.Value, kv.Key == m_decoStyle);
                            }
                            PushInteractiveXml(BuildInteractiveDecorationXml(m_decoStyle, m_decoThicknessPct));
                        }, activeStyle: st == m_decoStyle, fontSize: 12.5f);
                        m_decoStyleButtons[st] = btn;
                    }

                    var sliderRow = CreateColumnsRow(root, "InteractiveDecoThicknessRow");
                    AddSliderInColumn(sliderRow, ui, "ctrl.decorationThickness", 50f, 300f, m_decoThicknessPct, true, v => $"{v:0}%", v =>
                    {
                        m_decoThicknessPct = Mathf.RoundToInt(v);
                        PushInteractiveXml(BuildInteractiveDecorationXml(m_decoStyle, m_decoThicknessPct));
                    });
                    break;
                }
                case "text-stroke-shadow":
                {
                    var row = CreateColumnsRow(root, "InteractiveStrokeControls");
                    AddSliderInColumn(row, ui, "ctrl.strokeWidth", 0f, 5f, m_strokeWidthVal, false, v => $"{v:0.0}px", v =>
                    {
                        m_strokeWidthVal = v;
                        PushInteractiveXml(BuildInteractiveStrokeXml(m_strokeWidthVal, m_shadowBlurVal));
                    });
                    AddSliderInColumn(row, ui, "ctrl.shadowBlur", 0f, 16f, m_shadowBlurVal, true, v => $"{v:0}px", v =>
                    {
                        m_shadowBlurVal = Mathf.RoundToInt(v);
                        PushInteractiveXml(BuildInteractiveStrokeXml(m_strokeWidthVal, m_shadowBlurVal));
                    });
                    break;
                }
                case "first-line-indent":
                {
                    var row = CreateColumnsRow(root, "InteractiveIndentControls");
                    AddSliderInColumn(row, ui, "ctrl.textIndent", -3f, 4f, m_indentEmVal, false, v => $"{v:0.0}em", v =>
                    {
                        m_indentEmVal = v;
                        PushInteractiveXml(BuildInteractiveIndentXml(m_indentEmVal));
                    });
                    break;
                }
                case "ruby-annotations":
                {
                    var row = CreateColumnsRow(root, "InteractiveRubyControls");
                    AddSliderInColumn(row, ui, "ctrl.rubySize", 0.35f, 0.85f, m_rubySizeVal, false, v => v.ToString("0.00", CultureInfo.InvariantCulture), v =>
                    {
                        m_rubySizeVal = v;
                        PushInteractiveXml(BuildInteractiveRubyXml(m_rubySizeVal, m_rubyGapVal));
                    });
                    AddSliderInColumn(row, ui, "ctrl.rubyGap", 0f, 12f, m_rubyGapVal, true, v => $"{v:0}px", v =>
                    {
                        m_rubyGapVal = Mathf.RoundToInt(v);
                        PushInteractiveXml(BuildInteractiveRubyXml(m_rubySizeVal, m_rubyGapVal));
                    });
                    break;
                }
            }
        }

        private void PushInteractiveXml(string xml)
        {
            if (m_ui != null)
            {
                for (var i = 0; i < m_presetButtons.Count; ++i)
                {
                    m_ui.SetButtonActiveStyle(m_presetButtons[i], active: false);
                }
            }

            if (m_xmlEditor != null)
            {
                m_syncingEditor = true;
                try
                {
                    m_xmlEditor.SetTextWithoutNotify(xml);
                }
                finally
                {
                    m_syncingEditor = false;
                }
            }

            ApplyXmlToPreview(xml);
        }

        private static string BuildInteractiveWeightXml(int weight, int wdth)
        {
            return
                $"<p><span face=\"&quot;Source Han Sans VF&quot;, system-ui\" weight=\"{weight}\" style=\"font-variation-settings: 'wght' {weight}, 'wdth' {wdth}\">" +
                $"weight = {weight}, wdth = {wdth} · 无级可变字重与字宽 Variable Font Axes 2026</span></p>\n" +
                "<p><font weight=\"400\">400 Regular 对照基准 · Baseline comparison text</font></p>";
        }

        private static string BuildInteractiveSpacingXml(float cspace, float fscale)
        {
            var cs = cspace.ToString("0.0", CultureInfo.InvariantCulture);
            var fs = fscale.ToString("0.00", CultureInfo.InvariantCulture);
            return
                $"<p><span cspace=\"{cs}\" fscale=\"{fs}\">cspace=\"{cs}\" fscale=\"{fs}\" · 字间距与相对缩放比例</span></p>\n" +
                "<p>cspace=\"0\" fscale=\"1.00\" · 默认字间距与基准字号对照</p>";
        }

        private static string BuildInteractiveBaselineXml(int px)
        {
            var em = (px / 24f).ToString("0.00", CultureInfo.InvariantCulture);
            return
                $"<p>基准线 Baseline · <span voffset=\"{px}\"><font color=\"oklch(62% 0.17 235)\" weight=\"600\">voffset=\"{px}\" (偏移段落)</font></span> · 恢复基准线</p>\n" +
                $"<p>相对单位对照 · <span voffset-em=\"{em}\">voffset-em=\"{em}\"</span> · H<sub>2</sub>O · E = mc<sup>2</sup></p>";
        }

        private static string BuildInteractiveColorXml(int l, float c, int h, int alphaPct)
        {
            var cStr = c.ToString("0.00", CultureInfo.InvariantCulture);
            var oklchExpr = alphaPct >= 100
                ? $"oklch({l}% {cStr} {h})"
                : $"oklch({l}% {cStr} {h} / {alphaPct}%)";
            var compH = (h + 150) % 360;
            var compExpr = $"oklch({l}% {cStr} {compH})";
            return
                $"<p><font color=\"{oklchExpr}\" weight=\"700\">● {oklchExpr} · 感知色彩空间实时取色</font></p>\n" +
                $"<p><font color=\"{compExpr}\" weight=\"600\">● {compExpr} · 等明度色相对比 (+150°)</font></p>";
        }

        private static string BuildInteractiveDecorationXml(string style, int thicknessPct)
        {
            return
                $"<p><span style=\"text-decoration: underline {style} oklch(62% 0.17 235) {thicknessPct}%\">underline {style} ({thicknessPct}%) · 下划线样式与粗细实时预览</span></p>\n" +
                $"<p><span style=\"text-decoration: line-through {style} oklch(62% 0.18 15) {thicknessPct}%\">line-through {style} ({thicknessPct}%) · 删除线样式</span></p>";
        }

        private static string BuildInteractiveStrokeXml(float strokePx, int blurPx)
        {
            var sw = strokePx.ToString("0.0", CultureInfo.InvariantCulture);
            return
                $"<p><font weight=\"700\" fscale=\"1.25\"><span style=\"-webkit-text-stroke: {sw}px #0f172a; text-shadow: 0px 2px {blurPx}px oklch(68% 0.18 230)\">" +
                $"stroke {sw}px + shadow blur {blurPx}px · 描边与发光</span></font></p>";
        }

        private static string BuildInteractiveIndentXml(float em)
        {
            var emStr = em.ToString("0.0", CultureInfo.InvariantCulture);
            var leftMargin = em < 0f ? $"{(-em).ToString("0.0", CultureInfo.InvariantCulture)}em" : "0px";
            return
                $"<p style=\"margin-left: {leftMargin}; text-indent: {emStr}em\">text-indent: {emStr}em —— 首行缩进（负值配合 margin-left 形成悬挂缩进）在段落折行时仅影响第一行，后续折行自动对齐段落起始边缘。</p>";
        }

        private static string BuildInteractiveRubyXml(float size, int gap)
        {
            var sz = size.ToString("0.00", CultureInfo.InvariantCulture);
            return
                $"<p><ruby style=\"--milestro-ruby-size: {sz}; --milestro-ruby-gap: {gap}\">文字組版<rt>もじくみはん</rt></ruby> · " +
                $"<ruby style=\"--milestro-ruby-size: {sz}; --milestro-ruby-gap: {gap}\">東京<rt>とうきょう</rt><rt><font color=\"oklch(60% 0.14 235)\">Tokyo</font></rt></ruby> " +
                $"(size={sz}, gap={gap}px)</p>";
        }

        private static RectTransform CreateColumnsRow(Transform parent, string name, bool forceExpand = true, float spacing = 16f)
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
            hlg.childForceExpandWidth = forceExpand;
            hlg.childForceExpandHeight = false;
            return rect;
        }

        private void AddSliderInColumn(
            Transform row,
            ShowcaseUIFactory ui,
            string labelKey,
            float min,
            float max,
            float initial,
            bool wholeNumbers,
            Func<float, string> format,
            Action<float> onChanged)
        {
            var colGo = new GameObject($"Col_{labelKey}", typeof(RectTransform));
            colGo.layer = row.gameObject.layer;
            var col = (RectTransform)colGo.transform;
            col.SetParent(row, false);
            colGo.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var vlg = colGo.AddComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var slider = ui.CreateInspectorSlider(col, labelKey, min, max, initial, format, onChanged, wholeNumbers);
            var nameLbl = FindSliderNameLabel(slider);
            if (nameLbl != null)
            {
                m_localizedLabels.Add((nameLbl, labelKey));
            }
        }

        private void BuildHorizontalPreview(RectTransform parent, ShowcaseUIFactory ui, string initialXml)
        {
            var stage = ui.CreateSurface(parent, "HorizontalPreviewStage", ui.Palette.Card, radius: 10);

            var textGo = new GameObject("PreviewTextBlock", typeof(RectTransform));
            textGo.layer = stage.gameObject.layer;
            var textRect = (RectTransform)textGo.transform;
            textRect.SetParent(stage, false);
            textGo.SetActive(false);

            m_previewProducer = textGo.AddComponent<TextBlockRenderTextureProducer>();
            m_previewProducer.content = initialXml;
            m_previewProducer.richTextParserId = XmlRichTextParser.Id;
            m_previewProducer.enableAutoFontSize = false;
            m_previewProducer.wrapMode = TextBlockWrapMode.Wrap;
            m_previewProducer.textOverflow = IsEllipsisEntry && m_activeMaxLines > 0
                ? TextOverflow.Ellipsis
                : TextOverflow.Clip;
            m_previewProducer.paragraphStyle.writingMode = WritingMode.HorizontalTb;
            m_previewProducer.paragraphStyle.textAlign = m_activeAlign;
            m_previewProducer.paragraphStyle.maxLines = IsEllipsisEntry ? m_activeMaxLines : 0;
            m_previewProducer.paragraphStyle.paragraphSpacing = 10f;
            m_previewProducer.textStyle.size = ShowcaseSharedState.FontSize;
            m_previewProducer.textStyle.textColor = ui.Palette.TextPrimary;
            m_previewProducer.textStyle.lineHeight = 1.55f;
            m_previewProducer.textStyle.locale = ShowcaseLocalization.CurrentLocale;

            m_previewBlock = textGo.AddComponent<TextBlock>();
            m_previewBlock.raycastTarget = true;

            var layout = textGo.AddComponent<TextBlockLayoutElement>();
            layout.widthMode = TextWidthMode.Fixed;
            layout.heightMode = TextHeightMode.Auto;
            layout.forwardPointerScrollToParent = true;

            textGo.SetActive(true);
        }

        private void BuildVerticalPreview(RectTransform parent, ShowcaseUIFactory ui, string initialXml)
        {
            m_verticalViewportRect = ui.CreatePanel(parent, "VerticalViewport", ui.Palette.Card, ShowcaseTheme.RoundedRectSprite(10, false));
            m_verticalViewportRect.sizeDelta = new Vector2(0f, m_containerHeight);
            ui.CreateBorderOverlay(m_verticalViewportRect, 10, ui.Palette.Border);

            m_verticalViewportLayout = m_verticalViewportRect.gameObject.AddComponent<LayoutElement>();
            m_verticalViewportLayout.minWidth = 0f;
            m_verticalViewportLayout.minHeight = m_containerHeight;
            m_verticalViewportLayout.preferredHeight = m_containerHeight;
            m_verticalViewportLayout.flexibleWidth = 1f;

            var textGo = new GameObject("VerticalPreviewTextBlock", typeof(RectTransform));
            textGo.layer = m_verticalViewportRect.gameObject.layer;
            var textRect = (RectTransform)textGo.transform;
            textRect.SetParent(m_verticalViewportRect, false);
            ShowcaseUIFactory.SetInsets(textRect, new Vector2(16f, 20f), new Vector2(-16f, -14f));
            textGo.SetActive(false);

            m_previewProducer = textGo.AddComponent<TextBlockRenderTextureProducer>();
            m_previewProducer.content = initialXml;
            m_previewProducer.richTextParserId = XmlRichTextParser.Id;
            m_previewProducer.enableAutoFontSize = false;
            m_previewProducer.wrapMode = TextBlockWrapMode.Wrap;
            m_previewProducer.textOverflow = TextOverflow.Overflow;
            m_previewProducer.paragraphStyle.writingMode = m_activeVerticalMode;
            m_previewProducer.paragraphStyle.textAlign = TextAlign.Start;
            m_previewProducer.paragraphStyle.paragraphSpacing = 14f;
            m_previewProducer.textStyle.size = ShowcaseSharedState.FontSize;
            m_previewProducer.textStyle.textColor = ui.Palette.TextPrimary;
            m_previewProducer.textStyle.lineHeight = 1.6f;
            m_previewProducer.textStyle.locale = "ja";

            m_previewBlock = textGo.AddComponent<TextBlock>();
            m_previewBlock.raycastTarget = true;

            var horizontalScrollbar = CreateHorizontalScrollbar(m_verticalViewportRect, ui);
            var textScrollbar = textGo.AddComponent<TextScrollbar>();
            BindHorizontalTextScrollbar(textScrollbar, m_previewBlock, horizontalScrollbar);

            textGo.SetActive(true);
        }

        private void SelectPreset(int index)
        {
            ApplyPresetState(index, updateEditor: true);
        }

        private void ResetActivePreset()
        {
            if (IsVertical)
            {
                m_containerHeight = Mathf.Clamp(_entry.defaultContainerHeight > 0f ? Mathf.Min(_entry.defaultContainerHeight, 340f) : 340f, 240f, 500f);
                if (m_heightSlider != null)
                {
                    m_heightSlider.value = m_containerHeight;
                }
                else
                {
                    ApplyVerticalHeight(m_containerHeight);
                }

                SetVerticalWritingMode(IsVerticalMode(_entry.writingMode) ? _entry.writingMode : WritingMode.VerticalRl);
            }
            else
            {
                SetAlignment(TextAlign.Start);
            }

            ApplyPresetState(m_activePresetIndex, updateEditor: true);
        }

        private void ApplyPresetState(int index, bool updateEditor)
        {
            var count = _entry.presets != null ? _entry.presets.Count : 0;
            m_activePresetIndex = count > 0 ? Mathf.Clamp(index, 0, count - 1) : 0;

            if (m_ui != null)
            {
                for (var i = 0; i < m_presetButtons.Count; ++i)
                {
                    m_ui.SetButtonActiveStyle(m_presetButtons[i], i == m_activePresetIndex);
                }
            }

            var xml = GetPresetXml(m_activePresetIndex);
            var note = GetPresetNote(m_activePresetIndex);

            if (IsEllipsisEntry)
            {
                SetMaxLines(m_activePresetIndex == 2 ? 2 : 1);
            }

            if (updateEditor && m_xmlEditor != null)
            {
                m_syncingEditor = true;
                try
                {
                    m_xmlEditor.SetTextWithoutNotify(xml);
                }
                finally
                {
                    m_syncingEditor = false;
                }
            }

            ApplyXmlToPreview(xml);
            UpdateNoteText(note);
        }

        private void OnEditorValueChanged(string nextXml)
        {
            if (m_syncingEditor)
            {
                return;
            }

            ApplyXmlToPreview(nextXml ?? string.Empty);
        }

        private void ApplyXmlToPreview(string xml)
        {
            try
            {
                var validator = new Milestro.RichTextParser.RichTextParser();
                validator.ParseText(xml);

                if (m_previewProducer != null)
                {
                    m_previewProducer.content = xml;
                    if (IsVertical)
                    {
                        m_previewProducer.scrollX = 0f;
                    }
                }

                SetXmlError(null);
            }
            catch (Exception ex)
            {
                SetXmlError($"XML parse error: {ex.Message}");
            }
        }

        private void SetXmlError(string? message)
        {
            if (m_errorBanner == null || m_errorTextBlock == null)
            {
                return;
            }

            var hasError = !string.IsNullOrEmpty(message);
            m_errorBanner.gameObject.SetActive(hasError);
            if (hasError)
            {
                m_errorTextBlock.Text = message!;
            }
        }

        private void UpdateNoteText(string note)
        {
            if (m_noteTextBlock == null)
            {
                return;
            }

            var hasNote = !string.IsNullOrWhiteSpace(note);
            m_noteTextBlock.gameObject.SetActive(hasNote);
            if (hasNote)
            {
                m_noteTextBlock.Text = note;
            }
        }

        private void SetAlignment(TextAlign align)
        {
            m_activeAlign = align;
            if (m_previewProducer != null && !IsVertical)
            {
                m_previewProducer.paragraphStyle.textAlign = align;
            }

            if (m_ui != null)
            {
                foreach (var pair in m_alignButtons)
                {
                    m_ui.SetButtonActiveStyle(pair.Value, pair.Key == align);
                }
            }
        }

        private void SetVerticalWritingMode(WritingMode mode)
        {
            if (!IsVerticalMode(mode))
            {
                return;
            }

            m_activeVerticalMode = mode;
            if (m_previewProducer != null && IsVertical)
            {
                m_previewProducer.paragraphStyle.writingMode = mode;
            }

            if (m_ui != null)
            {
                foreach (var pair in m_verticalModeButtons)
                {
                    m_ui.SetButtonActiveStyle(pair.Value, pair.Key == mode);
                }
            }
        }

        private void SetMaxLines(int maxLines)
        {
            m_activeMaxLines = Mathf.Max(0, maxLines);
            if (m_previewProducer != null && IsEllipsisEntry)
            {
                m_previewProducer.textOverflow = m_activeMaxLines > 0 ? TextOverflow.Ellipsis : TextOverflow.Clip;
                m_previewProducer.paragraphStyle.maxLines = m_activeMaxLines;
            }

            if (m_ui != null)
            {
                foreach (var pair in m_maxLinesButtons)
                {
                    m_ui.SetButtonActiveStyle(pair.Value, pair.Key == m_activeMaxLines);
                }
            }
        }

        private void ApplyVerticalHeight(float height)
        {
            if (m_verticalViewportLayout != null)
            {
                m_verticalViewportLayout.minHeight = height;
                m_verticalViewportLayout.preferredHeight = height;
            }

            if (m_verticalViewportRect != null)
            {
                m_verticalViewportRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            }

            if (Root != null)
            {
                LayoutRebuilder.MarkLayoutForRebuild(Root);
            }
        }

        private string GetPresetXml(int index)
        {
            if (_entry.presets == null || _entry.presets.Count == 0)
            {
                return string.Empty;
            }

            var clamped = Mathf.Clamp(index, 0, _entry.presets.Count - 1);
            return _entry.presets[clamped].xml ?? string.Empty;
        }

        private string GetPresetNote(int index)
        {
            if (_entry.presets == null || _entry.presets.Count == 0)
            {
                return string.Empty;
            }

            var clamped = Mathf.Clamp(index, 0, _entry.presets.Count - 1);
            return _entry.presets[clamped].note ?? string.Empty;
        }

        private static TextLabel? FindSliderNameLabel(Slider? slider)
        {
            if (slider == null || slider.transform.parent == null) return null;
            var labelRow = slider.transform.parent.Find("LabelRow");
            if (labelRow == null) return null;
            var nameTransform = labelRow.Find("Name");
            return nameTransform != null ? nameTransform.GetComponent<TextLabel>() : null;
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
    }
}
