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
    public sealed class TextLabelAutoSizePage : ShowcasePageBase, IDisposable
    {
        private const string AutoSizeSampleText = "Milestro TextLabel · Single-Line Auto Font Size 2026 · 自动字号缩放";

        private ShowcaseUIFactory? m_ui;
        private TextBlock? m_headerTitle;
        private TextBlock? m_headerLead;
        private TextBlock? m_autoCardTitle;
        private TextBlock? m_alignCardTitle;

        private TextBlock? m_inspAutoSectionTitle;
        private Slider? m_widthSlider;
        private TextLabel? m_inspWidthLabel;
        private TextLabel? m_inspWidthValueLabel;
        private TextLabel? m_inspFontSizeLabel;
        private TextLabel? m_inspAutoToggleLabel;
        private TextBlock? m_inspAlignSectionTitle;

        private readonly Dictionary<TextLabelHorizontalAlign, Button> m_alignButtons = new();
        private readonly List<(TextLabel label, string key)> m_localizedLabels = new();

        private RectTransform? m_stageWrapperRect;
        private RectTransform? m_autoSizeBoxRect;
        private TextLabel? m_autoSizeLabel;
        private TextLabelRenderTextureProducer? m_autoSizeProducer;
        private TextLabel? m_metricsLabel;

        private readonly List<TextLabelRenderTextureProducer> m_alignmentProducers = new();

        private float m_containerWidth = 500f;
        private float m_effectiveContainerWidth = 500f;
        private bool m_autoFontSizeEnabled = true;
        private TextLabelHorizontalAlign m_activeAlign = TextLabelHorizontalAlign.Center;

        public override string PageId => "textlabel";
        public override string NavTitleKey => "nav.textlabel";
        public override string InspectorTag => "TextLabel";

        public override void Build(RectTransform parent, ShowcaseUIFactory ui)
        {
            m_ui = ui;
            m_alignmentProducers.Clear();
            m_localizedLabels.Clear();
            var root = CreatePageRoot(parent);

            ui.CreatePageHeader(
                root,
                string.Empty,
                "page.textlabel.title",
                "page.textlabel.lead",
                out m_headerTitle,
                out m_headerLead);

            // Section 1: Auto Font Size resizable container
            ui.CreateCard(root, "card.textlabel.autosize", null, out var autoBody, out m_autoCardTitle);

            var stageWrapperGo = new GameObject("AutoSizeStageWrapper", typeof(RectTransform));
            stageWrapperGo.layer = autoBody.gameObject.layer;
            m_stageWrapperRect = (RectTransform)stageWrapperGo.transform;
            m_stageWrapperRect.SetParent(autoBody, false);

            var wrapperLe = stageWrapperGo.AddComponent<LayoutElement>();
            wrapperLe.minWidth = 0f;
            wrapperLe.flexibleWidth = 1f;
            wrapperLe.minHeight = 72f;
            wrapperLe.preferredHeight = 72f;

            var resizeObserver = stageWrapperGo.AddComponent<StageWrapperResizeObserver>();
            resizeObserver.OnResized = SyncContainerWidthBounds;

            m_autoSizeBoxRect = ui.CreatePanel(
                m_stageWrapperRect,
                "AutoSizeBox",
                ui.Palette.Card,
                ShowcaseTheme.RoundedRectSprite(10, false));
            ui.CreateBorderOverlay(m_autoSizeBoxRect, 10, ui.Palette.BorderStrong);

            m_autoSizeBoxRect.anchorMin = new Vector2(0f, 0f);
            m_autoSizeBoxRect.anchorMax = new Vector2(0f, 1f);
            m_autoSizeBoxRect.pivot = new Vector2(0f, 0.5f);
            m_autoSizeBoxRect.anchoredPosition = Vector2.zero;
            m_autoSizeBoxRect.sizeDelta = new Vector2(m_containerWidth, 0f);

            var boxVlg = m_autoSizeBoxRect.gameObject.AddComponent<VerticalLayoutGroup>();
            boxVlg.padding = new RectOffset(14, 14, 12, 12);
            boxVlg.childAlignment = TextAnchor.MiddleCenter;
            boxVlg.childControlWidth = true;
            boxVlg.childControlHeight = true;
            boxVlg.childForceExpandWidth = true;
            boxVlg.childForceExpandHeight = true;

            var baseFontSize = ShowcaseSharedState.FontSize;
            m_autoSizeLabel = ui.CreateTextLabel(
                m_autoSizeBoxRect,
                "AutoSizeLabel",
                AutoSizeSampleText,
                baseFontSize,
                ui.Palette.TextPrimary,
                m_activeAlign,
                FontWeight.SemiBold);

            m_autoSizeProducer = m_autoSizeLabel.GetComponent<TextLabelRenderTextureProducer>();
            m_autoSizeProducer.widthMode = TextWidthMode.Fixed;
            m_autoSizeProducer.heightMode = TextHeightMode.Fixed;
            m_autoSizeProducer.fontSizeMin = 10f;
            m_autoSizeProducer.fontSizeMax = Mathf.Max(48f, baseFontSize);
            m_autoSizeProducer.enableAutoFontSize = m_autoFontSizeEnabled;

            m_metricsLabel = ui.CreateTextLabel(
                autoBody,
                "AutoSizeMetrics",
                string.Empty,
                13f,
                ui.Palette.TextMuted,
                TextLabelHorizontalAlign.Left,
                FontWeight.Medium);

            UpdateAutoSizeMetrics();

            ui.CreateDivider(root);

            // Section 2: Horizontal Alignment & Weight rows (flat divider-separated list, no island boxes)
            ui.CreateCard(root, "card.textlabel.align", null, out var alignBody, out m_alignCardTitle);

            CreateAlignmentRow(
                alignBody,
                ui,
                "label.textlabel.row.left",
                "Left-aligned lightweight label · 左对齐轻量标签",
                TextLabelHorizontalAlign.Left,
                FontWeight.Light,
                addBottomDivider: true);

            CreateAlignmentRow(
                alignBody,
                ui,
                "label.textlabel.row.center",
                "Centered headline label · 居中半粗体标题",
                TextLabelHorizontalAlign.Center,
                FontWeight.SemiBold,
                addBottomDivider: true);

            CreateAlignmentRow(
                alignBody,
                ui,
                "label.textlabel.row.right",
                "Right-aligned numeric readout · 1,280.00 ms",
                TextLabelHorizontalAlign.Right,
                FontWeight.Bold,
                addBottomDivider: false);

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

            var boxBody = ui.CreateInspectorSection(inspectorContainer, "insp.autoFontSize");
            if (boxBody.parent != null)
            {
                var t = boxBody.parent.Find("SectionTitle");
                if (t != null) m_inspAutoSectionTitle = t.GetComponent<TextBlock>();
            }

            m_widthSlider = ui.CreateInspectorSlider(
                boxBody,
                "insp.containerWidth",
                180f,
                720f,
                m_containerWidth,
                v => $"{v:0}px",
                v =>
                {
                    m_containerWidth = Mathf.Round(v);
                    ApplyContainerWidth(m_containerWidth);
                },
                wholeNumbers: true);
            m_inspWidthLabel = FindSliderChildLabel(m_widthSlider, "Name");
            m_inspWidthValueLabel = FindSliderChildLabel(m_widthSlider, "Value");
            SyncContainerWidthBounds();

            ui.CreateSharedFontSizeSlider(
                boxBody,
                ApplySharedFontSize,
                out m_inspFontSizeLabel);

            var autoToggle = ui.CreateInspectorToggle(
                boxBody,
                "insp.autoFontSize",
                m_autoFontSizeEnabled,
                enabled =>
                {
                    m_autoFontSizeEnabled = enabled;
                    if (m_autoSizeProducer != null)
                    {
                        m_autoSizeProducer.enableAutoFontSize = enabled;
                    }
                    UpdateAutoSizeMetrics();
                });
            if (autoToggle.transform.parent != null)
            {
                var lbl = autoToggle.transform.parent.Find("Label");
                if (lbl != null) m_inspAutoToggleLabel = lbl.GetComponent<TextLabel>();
            }

            var alignBody = ui.CreateInspectorSection(inspectorContainer, "insp.align");
            if (alignBody.parent != null)
            {
                var t = alignBody.parent.Find("SectionTitle");
                if (t != null) m_inspAlignSectionTitle = t.GetComponent<TextBlock>();
            }

            var alignKeys = new[] { "chip.align.left", "chip.align.center", "chip.align.right" };
            var row = ui.CreateInspectorChipRow(alignBody, new (string label, Action onClick, bool active)[]
            {
                (ShowcaseLocalization.T(alignKeys[0]), () => SetAlignment(TextLabelHorizontalAlign.Left), m_activeAlign == TextLabelHorizontalAlign.Left),
                (ShowcaseLocalization.T(alignKeys[1]), () => SetAlignment(TextLabelHorizontalAlign.Center), m_activeAlign == TextLabelHorizontalAlign.Center),
                (ShowcaseLocalization.T(alignKeys[2]), () => SetAlignment(TextLabelHorizontalAlign.Right), m_activeAlign == TextLabelHorizontalAlign.Right)
            });

            var aligns = new[]
            {
                TextLabelHorizontalAlign.Left,
                TextLabelHorizontalAlign.Center,
                TextLabelHorizontalAlign.Right
            };
            for (var i = 0; i < aligns.Length; ++i)
            {
                var chipTransform = row.Find($"Chip_{i}");
                if (chipTransform != null && chipTransform.TryGetComponent<Button>(out var btn))
                {
                    m_alignButtons[aligns[i]] = btn;
                    var chipLbl = btn.GetComponentInChildren<TextLabel>(true);
                    if (chipLbl != null) m_localizedLabels.Add((chipLbl, alignKeys[i]));
                }
            }
        }

        public override void RefreshLocalization()
        {
            if (m_headerTitle != null) m_headerTitle.Text = ShowcaseLocalization.T("page.textlabel.title");
            if (m_headerLead != null) m_headerLead.Text = ShowcaseLocalization.T("page.textlabel.lead");
            if (m_autoCardTitle != null) m_autoCardTitle.Text = ShowcaseLocalization.T("card.textlabel.autosize");
            if (m_alignCardTitle != null) m_alignCardTitle.Text = ShowcaseLocalization.T("card.textlabel.align");
            if (m_inspAutoSectionTitle != null) m_inspAutoSectionTitle.Text = ShowcaseLocalization.T("insp.autoFontSize");
            if (m_inspWidthLabel != null) m_inspWidthLabel.Text = ShowcaseLocalization.T("insp.containerWidth");
            if (m_inspFontSizeLabel != null) m_inspFontSizeLabel.Text = ShowcaseLocalization.T("insp.fontSize");
            if (m_inspAutoToggleLabel != null) m_inspAutoToggleLabel.Text = ShowcaseLocalization.T("insp.autoFontSize");
            if (m_inspAlignSectionTitle != null) m_inspAlignSectionTitle.Text = ShowcaseLocalization.T("insp.align");
            for (var i = 0; i < m_localizedLabels.Count; ++i)
            {
                var (lbl, key) = m_localizedLabels[i];
                if (lbl != null) lbl.Text = ShowcaseLocalization.T(key);
            }
            UpdateAutoSizeMetrics();
        }

        private void HandleSharedFontSizeChanged(float newSize)
        {
            ApplySharedFontSize(newSize);
        }

        private void ApplySharedFontSize(float fontSize)
        {
            if (m_autoSizeProducer != null)
            {
                m_autoSizeProducer.fontSize = fontSize;
                m_autoSizeProducer.fontSizeMax = Mathf.Max(fontSize, 48f);
            }

            for (var i = 0; i < m_alignmentProducers.Count; ++i)
            {
                if (m_alignmentProducers[i] != null)
                {
                    m_alignmentProducers[i].fontSize = fontSize;
                }
            }

            UpdateAutoSizeMetrics();
        }

        private void CreateAlignmentRow(
            RectTransform parent,
            ShowcaseUIFactory ui,
            string badge,
            string sampleText,
            TextLabelHorizontalAlign align,
            int weight,
            bool addBottomDivider)
        {
            var stripGo = new GameObject($"AlignRow_{align}", typeof(RectTransform));
            stripGo.layer = parent.gameObject.layer;
            var strip = (RectTransform)stripGo.transform;
            strip.SetParent(parent, false);

            var vlg = stripGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(0, 0, 6, 8);
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var caption = ui.CreateTextLabel(
                strip,
                "Caption",
                ShowcaseLocalization.T(badge),
                12.5f,
                ui.Palette.TextMuted,
                TextLabelHorizontalAlign.Left,
                FontWeight.Medium);
            m_localizedLabels.Add((caption, badge));

            var label = ui.CreateTextLabel(
                strip,
                "Sample",
                sampleText,
                ShowcaseSharedState.FontSize,
                ui.Palette.TextPrimary,
                align,
                weight);

            var producer = label.GetComponent<TextLabelRenderTextureProducer>();
            producer.widthMode = TextWidthMode.Fixed;
            producer.heightMode = TextHeightMode.Auto;
            m_alignmentProducers.Add(producer);

            if (addBottomDivider)
            {
                ui.CreateDivider(parent);
            }
        }

        private void ApplyContainerWidth(float width)
        {
            var maxAvailable = ResolveAvailableStageWidth();
            m_effectiveContainerWidth = Mathf.Clamp(width, 180f, maxAvailable);

            if (m_autoSizeBoxRect != null)
            {
                m_autoSizeBoxRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, m_effectiveContainerWidth);
                LayoutRebuilder.MarkLayoutForRebuild(m_autoSizeBoxRect);
            }

            if (m_inspWidthValueLabel != null)
            {
                m_inspWidthValueLabel.Text = $"{m_effectiveContainerWidth:0}px";
            }

            UpdateAutoSizeMetrics();
        }

        private void SyncContainerWidthBounds()
        {
            var maxAvailable = ResolveAvailableStageWidth();
            if (m_widthSlider != null)
            {
                var clampedVal = Mathf.Clamp(m_containerWidth, m_widthSlider.minValue, maxAvailable);
                if (maxAvailable < m_widthSlider.value)
                {
                    m_widthSlider.SetValueWithoutNotify(clampedVal);
                    m_widthSlider.maxValue = maxAvailable;
                }
                else
                {
                    m_widthSlider.maxValue = maxAvailable;
                    m_widthSlider.SetValueWithoutNotify(clampedVal);
                }
            }

            ApplyContainerWidth(m_containerWidth);
        }

        private float ResolveAvailableStageWidth()
        {
            if (m_stageWrapperRect != null && m_stageWrapperRect.rect.width >= 200f)
            {
                return Mathf.Clamp(Mathf.Floor(m_stageWrapperRect.rect.width), 200f, 860f);
            }

            return 720f;
        }

        private void SetAlignment(TextLabelHorizontalAlign align)
        {
            m_activeAlign = align;
            if (m_autoSizeProducer != null)
            {
                m_autoSizeProducer.horizontalAlign = align;
            }

            if (m_ui != null)
            {
                foreach (var pair in m_alignButtons)
                {
                    m_ui.SetButtonActiveStyle(pair.Value, pair.Key == align);
                }
            }
        }

        private void UpdateAutoSizeMetrics()
        {
            if (m_metricsLabel == null)
            {
                return;
            }

            var baseSize = ShowcaseSharedState.FontSize;
            var effective = m_autoSizeProducer != null ? m_autoSizeProducer.effectiveFontSize : baseSize;
            var mode = ShowcaseLocalization.T(m_autoFontSizeEnabled ? "metrics.textlabel.autoOn" : "metrics.textlabel.autoOff");
            m_metricsLabel.Text = ShowcaseLocalization.T(
                "metrics.textlabel.autosize",
                ("w", $"{m_effectiveContainerWidth:0}"),
                ("base", $"{baseSize:0}"),
                ("eff", $"{effective:0.0}"),
                ("mode", mode));
        }

        private static TextLabel? FindSliderNameLabel(Slider? slider) =>
            FindSliderChildLabel(slider, "Name");

        private static TextLabel? FindSliderChildLabel(Slider? slider, string childName)
        {
            if (slider == null || slider.transform.parent == null) return null;
            var labelRow = slider.transform.parent.Find("LabelRow");
            if (labelRow == null) return null;
            var childTransform = labelRow.Find(childName);
            return childTransform != null ? childTransform.GetComponent<TextLabel>() : null;
        }

        private sealed class StageWrapperResizeObserver : MonoBehaviour
        {
            public Action? OnResized;
            private float m_lastWidth = -1f;
            private bool m_pending;

            private void OnRectTransformDimensionsChange()
            {
                if (transform is not RectTransform rt)
                {
                    return;
                }

                var w = rt.rect.width;
                if (Mathf.Approximately(w, m_lastWidth))
                {
                    return;
                }

                m_lastWidth = w;
                if (CanvasUpdateRegistry.IsRebuildingLayout())
                {
                    m_pending = true;
                    return;
                }

                OnResized?.Invoke();
            }

            private void LateUpdate()
            {
                if (!m_pending)
                {
                    return;
                }

                m_pending = false;
                OnResized?.Invoke();
            }
        }
    }
}
