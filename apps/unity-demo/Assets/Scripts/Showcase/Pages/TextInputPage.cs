#nullable enable
using System;
using System.Collections.Generic;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Model;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Demo.Showcase.Pages
{
    public sealed class TextInputPage : ShowcasePageBase, IDisposable
    {
        private enum FormatterPreset
        {
            TokenMask,
            IsoDate,
            Thousands
        }

        private const string DefaultDisplayName = "Susan · 苏珊";
        private const string DefaultPassword = "Milestro2026";
        private const string DefaultEditorText =
            "欢迎体验 Milestro TextInput 多语言编辑器。\n" +
            "Supports IME composition (中文 / 日本語 / 한국어), smooth scrolling, selection, and live mirroring.\n" +
            "مرحباً بالعالم — Bidirectional Auto / LTR / RTL paragraph direction.\n" +
            "日本語の入力と折り返しも滑らかに動作します。";

        private ShowcaseUIFactory? m_ui;
        private TextBlock? m_headerTitle;
        private TextBlock? m_headerLead;

        private TextBlock? m_formCardTitle;
        private TextBlock? m_mirrorCardTitle;
        private TextBlock? m_editorCardTitle;

        private TextLabel? m_usernameLabel;
        private TextInput? m_usernameInput;
        private TextLabel? m_usernameStatusLabel;

        private TextLabel? m_passwordLabel;
        private TextInput? m_passwordInput;
        private Button? m_passwordToggleButton;
        private TextLabel? m_passwordToggleLabel;

        private TextLabel? m_formatterLabel;
        private TextInput? m_formatterInput;
        private Button? m_formatterModeButton;
        private TextLabel? m_formatterModeLabel;
        private TextLabel? m_formatterStatusLabel;

        private TextInput? m_mirrorInput;
        private TextInput? m_editorInput;
        private TextLabel? m_editorMetricsLabel;

        // Collapsible Inspector sections
        private TextLabel? m_appearanceHeaderLabel;
        private RectTransform? m_appearanceBody;
        private bool m_appearanceExpanded = true;

        private TextLabel? m_formHeaderLabel;
        private RectTransform? m_formBody;
        private bool m_formExpanded = true;

        private Slider? m_editorSizeSlider;
        private TextLabel? m_editorSizeLabel;
        private readonly Dictionary<TextInputAlignment, Button> m_alignButtons = new();
        private TextLabel? m_directionLabel;
        private readonly Dictionary<TextInputParagraphDirection, Button> m_directionButtons = new();
        private Toggle? m_readOnlyToggle;
        private TextLabel? m_readOnlyLabel;
        private Toggle? m_maskInputToggle;
        private TextLabel? m_maskInputLabel;

        private TextInputAlignment m_activeAlignment = TextInputAlignment.Left;
        private TextInputParagraphDirection m_activeDirection = TextInputParagraphDirection.Auto;
        private FormatterPreset m_activeFormatterPreset = FormatterPreset.TokenMask;
        private readonly TextInputMask m_tokenMaskFormatter = new("XXXX-XXXX-XXXX", upperCase: true);
        private readonly TextInputMask m_dateMaskFormatter = new("9999-99-99");
        private readonly TextInputThousandsFormatter m_thousandsFormatter = new(',', '.', 2, allowNegative: true);
        private bool m_readOnly;
        private bool m_maskInput = true;
        private bool m_syncingMask;

        public override string PageId => "input";
        public override string NavTitleKey => "nav.input";
        public override string InspectorTag => "TextInput";

        public override void Build(RectTransform parent, ShowcaseUIFactory ui)
        {
            m_ui = ui;
            var root = CreatePageRoot(parent);

            ui.CreatePageHeader(
                root,
                "04 · TextInput & Forms",
                "page.input.title",
                "page.input.lead",
                out m_headerTitle,
                out m_headerLead);

            // Top 2-column row
            var topRowGo = new GameObject("TopFormRow", typeof(RectTransform));
            topRowGo.layer = root.gameObject.layer;
            var topRow = (RectTransform)topRowGo.transform;
            topRow.SetParent(root, false);

            var topHlg = topRowGo.AddComponent<HorizontalLayoutGroup>();
            topHlg.spacing = 14f;
            topHlg.childControlWidth = true;
            topHlg.childControlHeight = true;
            topHlg.childForceExpandWidth = true;
            topHlg.childForceExpandHeight = false;

            // Left card: Underline form fields
            var formCard = ui.CreateCard(
                topRow,
                "card.input.form",
                "Underline",
                out var formBody,
                out m_formCardTitle);
            formCard.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            m_usernameLabel = ui.CreateTextLabel(
                formBody,
                "UsernameLabel",
                ShowcaseLocalization.T("label.username"),
                13f,
                ui.Palette.TextSecondary,
                TextLabelHorizontalAlign.Left,
                FontWeight.Medium);

            m_usernameInput = ui.CreateTextInput(
                formBody,
                "UsernameField",
                DefaultDisplayName,
                18f,
                multiline: false,
                underlineStyle: true);
            m_usernameInput.onValueChanged.AddListener(_ => UpdateUsernameValidation());

            m_usernameStatusLabel = ui.CreateTextLabel(
                formBody,
                "UsernameStatus",
                string.Empty,
                13f,
                ui.Palette.Success,
                TextLabelHorizontalAlign.Left,
                FontWeight.Medium);

            // Small vertical spacer between fields
            var fieldGap = new GameObject("FieldGap", typeof(RectTransform));
            fieldGap.layer = formBody.gameObject.layer;
            fieldGap.transform.SetParent(formBody, false);
            var gapLe = fieldGap.AddComponent<LayoutElement>();
            gapLe.minHeight = 6f;
            gapLe.preferredHeight = 6f;

            m_passwordLabel = ui.CreateTextLabel(
                formBody,
                "PasswordLabel",
                ShowcaseLocalization.T("label.password"),
                13f,
                ui.Palette.TextSecondary,
                TextLabelHorizontalAlign.Left,
                FontWeight.Medium);

            var passRowGo = new GameObject("PasswordRow", typeof(RectTransform));
            passRowGo.layer = formBody.gameObject.layer;
            var passRow = (RectTransform)passRowGo.transform;
            passRow.SetParent(formBody, false);

            var passHlg = passRowGo.AddComponent<HorizontalLayoutGroup>();
            passHlg.spacing = 8f;
            passHlg.childAlignment = TextAnchor.MiddleLeft;
            passHlg.childControlWidth = true;
            passHlg.childControlHeight = true;
            passHlg.childForceExpandWidth = false;
            passHlg.childForceExpandHeight = false;

            m_passwordInput = ui.CreateTextInput(
                passRow,
                "PasswordField",
                DefaultPassword,
                18f,
                multiline: false,
                underlineStyle: true);
            m_passwordInput.maskChar = '•';
            m_passwordInput.maskInput = m_maskInput;

            m_passwordToggleButton = ui.CreateButton(
                passRow,
                "PasswordToggleBtn",
                ShowcaseLocalization.T("btn.showPass"),
                () => SetMaskInput(!m_maskInput),
                activeStyle: false);
            m_passwordToggleLabel = m_passwordToggleButton.GetComponentInChildren<TextLabel>(true);

            // Third underline field: Live TextInputFormatter (Mask / Date / Thousands)
            var fieldGap2 = new GameObject("FieldGap2", typeof(RectTransform));
            fieldGap2.layer = formBody.gameObject.layer;
            fieldGap2.transform.SetParent(formBody, false);
            var gapLe2 = fieldGap2.AddComponent<LayoutElement>();
            gapLe2.minHeight = 6f;
            gapLe2.preferredHeight = 6f;

            m_formatterLabel = ui.CreateTextLabel(
                formBody,
                "FormatterLabel",
                GetLocalizedFormatterTitle(),
                13f,
                ui.Palette.TextSecondary,
                TextLabelHorizontalAlign.Left,
                FontWeight.Medium);

            var formatterRowGo = new GameObject("FormatterRow", typeof(RectTransform));
            formatterRowGo.layer = formBody.gameObject.layer;
            var formatterRow = (RectTransform)formatterRowGo.transform;
            formatterRow.SetParent(formBody, false);

            var formatterHlg = formatterRowGo.AddComponent<HorizontalLayoutGroup>();
            formatterHlg.spacing = 8f;
            formatterHlg.childAlignment = TextAnchor.MiddleLeft;
            formatterHlg.childControlWidth = true;
            formatterHlg.childControlHeight = true;
            formatterHlg.childForceExpandWidth = false;
            formatterHlg.childForceExpandHeight = false;

            m_formatterInput = ui.CreateTextInput(
                formatterRow,
                "FormattedTokenField",
                string.Empty,
                18f,
                multiline: false,
                underlineStyle: true);
            m_formatterInput.fontFamilies = new List<string> { "monospace", "system-ui" };
            m_formatterInput.onValueChanged.AddListener(_ => UpdateFormatterStatus());

            m_formatterModeButton = ui.CreateButton(
                formatterRow,
                "FormatterModeBtn",
                string.Empty,
                CycleFormatterPreset,
                activeStyle: false);
            m_formatterModeLabel = m_formatterModeButton.GetComponentInChildren<TextLabel>(true);

            m_formatterStatusLabel = ui.CreateTextLabel(
                formBody,
                "FormatterStatus",
                string.Empty,
                13f,
                ui.Palette.Accent,
                TextLabelHorizontalAlign.Left,
                FontWeight.Medium);

            // Right section: Live Read-Only Mirror
            var mirrorCard = ui.CreateCard(
                topRow,
                "card.input.mirror",
                null,
                out var mirrorBody,
                out m_mirrorCardTitle);
            mirrorCard.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var initialSize = ShowcaseSharedState.FontSize;
            m_mirrorInput = ui.CreateTextInput(
                mirrorBody,
                "ReadOnlyMirrorField",
                DefaultEditorText,
                initialSize,
                multiline: true,
                underlineStyle: false);
            m_mirrorInput.readOnly = true;
            m_mirrorInput.paragraphDirection = m_activeDirection;
            if (m_mirrorInput.transform.parent != null)
            {
                if (m_mirrorInput.transform.parent.TryGetComponent<Image>(out var mirrorBg))
                {
                    mirrorBg.color = ui.Palette.Card;
                }
                if (m_mirrorInput.transform.parent.TryGetComponent<LayoutElement>(out var mirrorContainerLe))
                {
                    mirrorContainerLe.minHeight = 172f;
                    mirrorContainerLe.preferredHeight = 186f;
                }
            }

            ui.CreateDivider(root);

            // Bottom section: Multiline Multilingual Editor
            var editorCard = ui.CreateCard(
                root,
                "card.input.editor",
                null,
                out var editorBody,
                out m_editorCardTitle);

            var editorHeader = editorCard.Find("CardHeader");
            if (editorHeader != null)
            {
                m_editorMetricsLabel = ui.CreateTextLabel(
                    editorHeader,
                    "EditorMetricsLabel",
                    string.Empty,
                    12.5f,
                    ui.Palette.TextMuted,
                    TextLabelHorizontalAlign.Right,
                    FontWeight.Medium);
                var metricsProd = m_editorMetricsLabel.GetComponent<TextLabelRenderTextureProducer>();
                metricsProd.widthMode = TextWidthMode.MaxContent;
                metricsProd.heightMode = TextHeightMode.Auto;
            }

            m_editorInput = ui.CreateTextInput(
                editorBody,
                "MultilineEditorField",
                DefaultEditorText,
                initialSize,
                multiline: true,
                underlineStyle: false);
            m_editorInput.paragraphDirection = m_activeDirection;
            if (m_editorInput.transform.parent != null)
            {
                if (m_editorInput.transform.parent.TryGetComponent<Image>(out var editorBg))
                {
                    editorBg.color = ui.Palette.Card;
                }
                var editorContainerLe = m_editorInput.transform.parent.GetComponent<LayoutElement>();
                if (editorContainerLe != null)
                {
                    editorContainerLe.minHeight = 160f;
                    editorContainerLe.preferredHeight = 176f;
                }
            }

            m_editorInput.onValueChanged.AddListener(text =>
            {
                if (m_mirrorInput != null)
                {
                    m_mirrorInput.SetTextWithoutNotify(text);
                }
                UpdateEditorMetrics(text);
            });

            UpdateUsernameValidation();
            UpdatePasswordToggleLabel();
            ApplyFormatterPreset(m_activeFormatterPreset, resetSampleText: true);
            UpdateEditorMetrics(DefaultEditorText);

            ShowcaseSharedState.OnFontSizeChanged += HandleSharedFontSizeChanged;
        }

        public void Dispose()
        {
            ShowcaseSharedState.OnFontSizeChanged -= HandleSharedFontSizeChanged;
        }

        private void HandleSharedFontSizeChanged(float newSize)
        {
            ApplyEditorFontSize(newSize);
        }

        public override void BuildInspector(RectTransform inspectorContainer, ShowcaseUIFactory ui)
        {
            m_ui = ui;

            // Collapsible Section 1: Appearance
            m_appearanceBody = CreateCollapsibleSection(
                inspectorContainer,
                ui,
                "insp.appearance",
                m_appearanceExpanded,
                out m_appearanceHeaderLabel,
                expanded =>
                {
                    m_appearanceExpanded = expanded;
                    UpdateCollapsibleHeader(m_appearanceHeaderLabel, "insp.appearance", m_appearanceExpanded);
                });

            m_editorSizeSlider = ui.CreateSharedFontSizeSlider(
                m_appearanceBody,
                ApplyEditorFontSize,
                out m_editorSizeLabel);

            m_alignButtons.Clear();
            var alignRowGo = new GameObject("EditorAlignRow", typeof(RectTransform));
            alignRowGo.layer = m_appearanceBody.gameObject.layer;
            var alignRow = (RectTransform)alignRowGo.transform;
            alignRow.SetParent(m_appearanceBody, false);

            var alignHlg = alignRowGo.AddComponent<HorizontalLayoutGroup>();
            alignHlg.spacing = 6f;
            alignHlg.childAlignment = TextAnchor.MiddleLeft;
            alignHlg.childControlWidth = true;
            alignHlg.childControlHeight = true;
            alignHlg.childForceExpandWidth = true;
            alignHlg.childForceExpandHeight = false;

            var aligns = new[]
            {
                (TextInputAlignment.Left, "Left"),
                (TextInputAlignment.Center, "Center"),
                (TextInputAlignment.Right, "Right"),
            };

            for (var i = 0; i < aligns.Length; ++i)
            {
                var (alignment, label) = aligns[i];
                var btn = ui.CreateButton(
                    alignRow,
                    $"InputAlign_{alignment}",
                    label,
                    () => SetEditorAlignment(alignment),
                    alignment == m_activeAlignment,
                    fontSize: 12f);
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
                m_alignButtons[alignment] = btn;
            }

            m_directionLabel = ui.CreateTextLabel(
                m_appearanceBody,
                "ParagraphDirectionLabel",
                GetLocalizedDirectionTitle(),
                12.5f,
                ui.Palette.TextSecondary);

            m_directionButtons.Clear();
            var dirRowGo = new GameObject("EditorDirectionRow", typeof(RectTransform));
            dirRowGo.layer = m_appearanceBody.gameObject.layer;
            var dirRow = (RectTransform)dirRowGo.transform;
            dirRow.SetParent(m_appearanceBody, false);

            var dirHlg = dirRowGo.AddComponent<HorizontalLayoutGroup>();
            dirHlg.spacing = 6f;
            dirHlg.childAlignment = TextAnchor.MiddleLeft;
            dirHlg.childControlWidth = true;
            dirHlg.childControlHeight = true;
            dirHlg.childForceExpandWidth = true;
            dirHlg.childForceExpandHeight = false;

            var directions = new[]
            {
                (TextInputParagraphDirection.Auto, "Auto"),
                (TextInputParagraphDirection.Ltr, "Ltr"),
                (TextInputParagraphDirection.Rtl, "Rtl"),
            };

            for (var i = 0; i < directions.Length; ++i)
            {
                var (direction, label) = directions[i];
                var btn = ui.CreateButton(
                    dirRow,
                    $"InputDir_{direction}",
                    label,
                    () => SetEditorParagraphDirection(direction),
                    direction == m_activeDirection,
                    fontSize: 12f);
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
                m_directionButtons[direction] = btn;
            }

            // Collapsible Section 2: Form Behavior
            m_formBody = CreateCollapsibleSection(
                inspectorContainer,
                ui,
                "insp.form",
                m_formExpanded,
                out m_formHeaderLabel,
                expanded =>
                {
                    m_formExpanded = expanded;
                    UpdateCollapsibleHeader(m_formHeaderLabel, "insp.form", m_formExpanded);
                });

            m_readOnlyToggle = ui.CreateInspectorToggle(
                m_formBody,
                "insp.readOnly",
                m_readOnly,
                isOn =>
                {
                    m_readOnly = isOn;
                    if (m_editorInput != null) m_editorInput.readOnly = isOn;
                    if (m_usernameInput != null) m_usernameInput.readOnly = isOn;
                    if (m_passwordInput != null) m_passwordInput.readOnly = isOn;
                    if (m_formatterInput != null) m_formatterInput.readOnly = isOn;
                });
            m_readOnlyLabel = FindToggleNameLabel(m_readOnlyToggle);

            m_maskInputToggle = ui.CreateInspectorToggle(
                m_formBody,
                "insp.maskInput",
                m_maskInput,
                isOn =>
                {
                    if (!m_syncingMask)
                    {
                        SetMaskInput(isOn);
                    }
                });
            m_maskInputLabel = FindToggleNameLabel(m_maskInputToggle);
        }

        public override void RefreshLocalization()
        {
            if (m_headerTitle != null) m_headerTitle.Text = ShowcaseLocalization.T("page.input.title");
            if (m_headerLead != null) m_headerLead.Text = ShowcaseLocalization.T("page.input.lead");
            if (m_formCardTitle != null) m_formCardTitle.Text = ShowcaseLocalization.T("card.input.form");
            if (m_mirrorCardTitle != null) m_mirrorCardTitle.Text = ShowcaseLocalization.T("card.input.mirror");
            if (m_editorCardTitle != null) m_editorCardTitle.Text = ShowcaseLocalization.T("card.input.editor");

            if (m_usernameLabel != null) m_usernameLabel.Text = ShowcaseLocalization.T("label.username");
            if (m_passwordLabel != null) m_passwordLabel.Text = ShowcaseLocalization.T("label.password");
            if (m_formatterLabel != null) m_formatterLabel.Text = GetLocalizedFormatterTitle();
            if (m_directionLabel != null) m_directionLabel.Text = GetLocalizedDirectionTitle();

            UpdateUsernameValidation();
            UpdatePasswordToggleLabel();
            UpdateFormatterButtonAndStatus();
            UpdateEditorMetrics(m_editorInput != null ? m_editorInput.Text : DefaultEditorText);

            UpdateCollapsibleHeader(m_appearanceHeaderLabel, "insp.appearance", m_appearanceExpanded);
            UpdateCollapsibleHeader(m_formHeaderLabel, "insp.form", m_formExpanded);

            if (m_editorSizeLabel != null) m_editorSizeLabel.Text = ShowcaseLocalization.T("insp.editorSize");
            if (m_readOnlyLabel != null) m_readOnlyLabel.Text = ShowcaseLocalization.T("insp.readOnly");
            if (m_maskInputLabel != null) m_maskInputLabel.Text = ShowcaseLocalization.T("insp.maskInput");
        }

        private void UpdateUsernameValidation()
        {
            if (m_usernameStatusLabel == null || m_ui == null) return;
            var currentText = m_usernameInput != null ? m_usernameInput.Text : string.Empty;
            var trimmedLength = currentText.Trim().Length;
            var isValid = trimmedLength >= 2;

            m_usernameStatusLabel.Text = isValid
                ? ShowcaseLocalization.T("status.valid", ("n", trimmedLength))
                : ShowcaseLocalization.T("status.tooShort");

            var producer = m_usernameStatusLabel.GetComponent<TextLabelRenderTextureProducer>();
            if (producer != null)
            {
                producer.color = isValid ? m_ui.Palette.Success : m_ui.Palette.Danger;
            }
        }

        private void SetMaskInput(bool masked)
        {
            m_maskInput = masked;
            if (m_passwordInput != null)
            {
                m_passwordInput.maskInput = masked;
            }

            if (m_maskInputToggle != null && m_maskInputToggle.isOn != masked)
            {
                m_syncingMask = true;
                try
                {
                    m_maskInputToggle.isOn = masked;
                }
                finally
                {
                    m_syncingMask = false;
                }
            }

            UpdatePasswordToggleLabel();
        }

        private void UpdatePasswordToggleLabel()
        {
            if (m_passwordToggleLabel == null) return;
            m_passwordToggleLabel.Text = ShowcaseLocalization.T(m_maskInput ? "btn.showPass" : "btn.hidePass");
        }

        private void UpdateEditorMetrics(string? text)
        {
            if (m_editorMetricsLabel == null) return;
            var value = text ?? string.Empty;
            var chars = value.Length;
            var lines = 1;
            for (var i = 0; i < value.Length; ++i)
            {
                if (value[i] == '\n')
                {
                    ++lines;
                }
            }

            m_editorMetricsLabel.Text = ShowcaseLocalization.T(
                "metrics.editor",
                ("lines", lines),
                ("chars", chars));
        }

        private void ApplyEditorFontSize(float fontSize)
        {
            ApplyTextInputFontSize(m_editorInput, fontSize);
            ApplyTextInputFontSize(m_mirrorInput, fontSize);
        }

        private static void ApplyTextInputFontSize(TextInput? input, float fontSize)
        {
            if (input == null) return;
            input.size = fontSize;
            // TextInput.size updates m_size directly; toggling textAlignment marks style/layout/paint dirty cleanly.
            var current = input.textAlignment;
            input.textAlignment = current == TextInputAlignment.Left
                ? TextInputAlignment.Center
                : TextInputAlignment.Left;
            input.textAlignment = current;
        }

        private void SetEditorAlignment(TextInputAlignment alignment)
        {
            m_activeAlignment = alignment;
            if (m_editorInput != null) m_editorInput.textAlignment = alignment;
            if (m_mirrorInput != null) m_mirrorInput.textAlignment = alignment;

            if (m_ui != null)
            {
                foreach (var kv in m_alignButtons)
                {
                    m_ui.SetButtonActiveStyle(kv.Value, kv.Key == m_activeAlignment);
                }
            }
        }

        private void SetEditorParagraphDirection(TextInputParagraphDirection direction)
        {
            m_activeDirection = direction;
            if (m_editorInput != null) m_editorInput.paragraphDirection = direction;
            if (m_mirrorInput != null) m_mirrorInput.paragraphDirection = direction;

            if (m_ui != null)
            {
                foreach (var kv in m_directionButtons)
                {
                    m_ui.SetButtonActiveStyle(kv.Value, kv.Key == m_activeDirection);
                }
            }
        }

        private void CycleFormatterPreset()
        {
            var next = m_activeFormatterPreset switch
            {
                FormatterPreset.TokenMask => FormatterPreset.IsoDate,
                FormatterPreset.IsoDate => FormatterPreset.Thousands,
                _ => FormatterPreset.TokenMask
            };
            ApplyFormatterPreset(next, resetSampleText: true);
        }

        private void ApplyFormatterPreset(FormatterPreset preset, bool resetSampleText)
        {
            m_activeFormatterPreset = preset;
            if (m_formatterInput != null)
            {
                TextInputFormatter formatter;
                string sample;
                switch (preset)
                {
                    case FormatterPreset.IsoDate:
                        formatter = m_dateMaskFormatter;
                        sample = "2026-12-09";
                        break;
                    case FormatterPreset.Thousands:
                        formatter = m_thousandsFormatter;
                        sample = "1284500.50";
                        break;
                    default:
                        formatter = m_tokenMaskFormatter;
                        sample = "MLST-2026-SKIA";
                        break;
                }

                m_formatterInput.inputFormatter = formatter;
                if (resetSampleText)
                {
                    m_formatterInput.SetTextWithoutNotify(sample);
                }
            }

            UpdateFormatterButtonAndStatus();
        }

        private void UpdateFormatterButtonAndStatus()
        {
            if (m_formatterModeLabel != null)
            {
                m_formatterModeLabel.Text = m_activeFormatterPreset switch
                {
                    FormatterPreset.IsoDate => "Date ↻",
                    FormatterPreset.Thousands => "1,000 ↻",
                    _ => "Mask ↻"
                };
            }

            UpdateFormatterStatus();
        }

        private void UpdateFormatterStatus()
        {
            if (m_formatterStatusLabel == null)
            {
                return;
            }

            var current = m_formatterInput != null ? m_formatterInput.Text : string.Empty;
            m_formatterStatusLabel.Text = m_activeFormatterPreset switch
            {
                FormatterPreset.IsoDate => $"TextInputMask(\"9999-99-99\") · {current.Length}/10",
                FormatterPreset.Thousands => m_thousandsFormatter.TryParse(current, out var parsed)
                    ? $"TextInputThousandsFormatter · value = {parsed:G}"
                    : "TextInputThousandsFormatter(',', '.', 2)",
                _ => $"TextInputMask(\"XXXX-XXXX-XXXX\", upperCase: true) · {current.Length}/14"
            };
        }

        private static string GetLocalizedFormatterTitle()
        {
            return ShowcaseLocalization.CurrentLocale switch
            {
                "zh-Hans" => "格式化输入（切换掩码 / 日期 / 千分位）",
                "zh-Hant" => "格式化輸入（切換遮罩 / 日期 / 千分位）",
                "ja" => "入力フォーマット（マスク／日付／桁区切り）",
                _ => "Formatted Input (Mask / Date / Thousands)"
            };
        }

        private static string GetLocalizedDirectionTitle()
        {
            return ShowcaseLocalization.CurrentLocale switch
            {
                "zh-Hans" => "段落书写方向",
                "zh-Hant" => "段落書寫方向",
                "ja" => "段落の書字方向",
                _ => "Paragraph Direction"
            };
        }

        private static RectTransform CreateCollapsibleSection(
            Transform parent,
            ShowcaseUIFactory ui,
            string titleKey,
            bool initiallyExpanded,
            out TextLabel headerLabel,
            Action<bool> onToggled)
        {
            var sectionGo = new GameObject($"Collapsible_{titleKey}", typeof(RectTransform));
            sectionGo.layer = parent.gameObject.layer;
            var section = (RectTransform)sectionGo.transform;
            section.SetParent(parent, false);

            var vlg = sectionGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(2, 2, 2, 12);
            vlg.spacing = 9f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = sectionGo.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var headerGo = new GameObject("HeaderButton", typeof(RectTransform));
            headerGo.layer = section.gameObject.layer;
            var headerRect = (RectTransform)headerGo.transform;
            headerRect.SetParent(section, false);

            var headerBg = headerGo.AddComponent<Image>();
            headerBg.color = new Color(0f, 0f, 0f, 0f);

            var headerHlg = headerGo.AddComponent<HorizontalLayoutGroup>();
            headerHlg.padding = new RectOffset(0, 0, 2, 2);
            headerHlg.childAlignment = TextAnchor.MiddleLeft;
            headerHlg.childControlWidth = true;
            headerHlg.childControlHeight = true;
            headerHlg.childForceExpandWidth = true;
            headerHlg.childForceExpandHeight = false;

            headerLabel = ui.CreateTextLabel(
                headerRect,
                "Title",
                FormatCollapsibleTitle(titleKey, initiallyExpanded),
                13f,
                ui.Palette.TextPrimary,
                TextLabelHorizontalAlign.Left,
                FontWeight.SemiBold);

            var bodyGo = new GameObject("SectionBody", typeof(RectTransform));
            bodyGo.layer = section.gameObject.layer;
            var body = (RectTransform)bodyGo.transform;
            body.SetParent(section, false);

            var bodyVlg = bodyGo.AddComponent<VerticalLayoutGroup>();
            bodyVlg.spacing = 9f;
            bodyVlg.childControlWidth = true;
            bodyVlg.childControlHeight = true;
            bodyVlg.childForceExpandWidth = true;
            bodyVlg.childForceExpandHeight = false;

            var expanded = initiallyExpanded;
            bodyGo.SetActive(expanded);

            var button = headerGo.AddComponent<Button>();
            button.targetGraphic = headerBg;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() =>
            {
                expanded = !expanded;
                bodyGo.SetActive(expanded);
                onToggled(expanded);
                LayoutRebuilder.MarkLayoutForRebuild(section);
            });

            ui.CreateDivider(section, topSpace: 2f);
            return body;
        }

        private static void UpdateCollapsibleHeader(TextLabel? label, string titleKey, bool expanded)
        {
            if (label != null)
            {
                label.Text = FormatCollapsibleTitle(titleKey, expanded);
            }
        }

        private static string FormatCollapsibleTitle(string titleKey, bool expanded)
        {
            var chevron = expanded ? "▾ " : "▸ ";
            return chevron + ShowcaseLocalization.T(titleKey);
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
