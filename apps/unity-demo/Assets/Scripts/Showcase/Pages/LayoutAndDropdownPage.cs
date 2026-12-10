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
    public sealed class LayoutAndDropdownPage : ShowcasePageBase, IDisposable
    {
        private readonly struct BubbleSpec
        {
            public readonly string Locale;
            public readonly string Speaker;
            public readonly string Message;
            public readonly bool IsOutgoing;

            public BubbleSpec(string locale, string speaker, string message, bool isOutgoing)
            {
                Locale = locale;
                Speaker = speaker;
                Message = message;
                IsOutgoing = isOutgoing;
            }
        }

        private sealed class BubbleRowBinding
        {
            public readonly BubbleSpec Spec;
            public readonly RectTransform RowRect;
            public readonly HorizontalLayoutGroup RowLayout;
            public readonly TextBlockRenderTextureProducer MessageProducer;

            public BubbleRowBinding(
                BubbleSpec spec,
                RectTransform rowRect,
                HorizontalLayoutGroup rowLayout,
                TextBlockRenderTextureProducer messageProducer)
            {
                Spec = spec;
                RowRect = rowRect;
                RowLayout = rowLayout;
                MessageProducer = messageProducer;
            }
        }

        private static readonly BubbleSpec[] DialogueSamples =
        {
            new BubbleSpec(
                "zh-Hans",
                "苏珊 · zh-Hans",
                "雨下个不停，先看看这条短消息的气泡宽度是否会自动贴合。",
                isOutgoing: false),
            new BubbleSpec(
                "ja",
                "佐藤 · ja",
                "日本語の会話バブルです。約物詰め（chws）と折り返し幅は TextBlockLayoutElement が自動で計算します。",
                isOutgoing: true),
            new BubbleSpec(
                "en",
                "Susan · en",
                "TextBlockLayoutElement measures both preferred width (FitContent) and wrapped height (Auto), so short replies hug their text while longer messages wrap inside the max width.",
                isOutgoing: false),
            new BubbleSpec(
                "zh-Hans",
                "小周 · zh-Hans",
                "中英混排长消息测试：当段落中同时出现 Skia、ICU 与全角标点「」『』时，标点挤压与中西文微间距会自动生效；拖动右侧检视器的最大气泡宽度滑杆可观察实时折行。",
                isOutgoing: true),
            new BubbleSpec(
                "ja",
                "佐藤 · ja",
                "了解しました。スクロールも問題なさそうです。",
                isOutgoing: false)
        };

        private static readonly string[] FilterLocaleCodes =
        {
            "all",
            "zh-Hans",
            "ja",
            "en"
        };

        public override string PageId => "layout";
        public override string NavTitleKey => "nav.layout";
        public override string InspectorTag => "Layout & UI";

        private TextBlock? _titleBlock;
        private TextBlock? _leadBlock;
        private TextBlock? _feedCardTitle;
        private MilestroDropdown? _filterDropdown;
        private TextLabel? _countPillLabel;
        private RectTransform? _feedViewport;
        private RectTransform? _feedContent;
        private TextBlock? _inspectorTypoTitle;
        private TextLabel? _inspectorFontSizeLabel;
        private TextBlock? _inspectorSectionTitle;
        private TextLabel? _inspectorSliderLabel;

        private readonly List<BubbleRowBinding> _bubbleRows = new List<BubbleRowBinding>();
        private int _selectedFilterIndex;
        private float _maxBubblePercent = 74f;

        public override void Build(RectTransform parent, ShowcaseUIFactory ui)
        {
            var root = CreatePageRoot(parent);

            ui.CreatePageHeader(
                root,
                "06 · LAYOUTELEMENT, SCROLLRECT & MILESTRODROPDOWN",
                "page.layout.title",
                "page.layout.lead",
                out _titleBlock,
                out _leadBlock);

            ui.CreateCard(
                root,
                "card.layout.feed",
                "FitContent · ScrollRect",
                out var body,
                out _feedCardTitle);

            BuildFilterBar(body, ui);
            BuildChatFeed(body, ui);
            ApplyFilter(_selectedFilterIndex);
            ShowcaseSharedState.OnFontSizeChanged += HandleSharedFontSizeChanged;
        }

        public void Dispose()
        {
            ShowcaseSharedState.OnFontSizeChanged -= HandleSharedFontSizeChanged;
        }

        private void HandleSharedFontSizeChanged(float newSize)
        {
            for (var i = 0; i < _bubbleRows.Count; ++i)
            {
                var prod = _bubbleRows[i].MessageProducer;
                if (prod != null)
                {
                    prod.textStyle.size = newSize;
                }
            }

            if (_feedContent != null)
            {
                LayoutRebuilder.MarkLayoutForRebuild(_feedContent);
            }
        }

        private void BuildFilterBar(RectTransform parent, ShowcaseUIFactory ui)
        {
            var rowGo = new GameObject("FilterRow", typeof(RectTransform));
            rowGo.layer = parent.gameObject.layer;
            var row = (RectTransform)rowGo.transform;
            row.SetParent(parent, false);

            var hlg = rowGo.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            _filterDropdown = ui.CreateMilestroDropdown(
                row,
                "LanguageFilterDropdown",
                BuildFilterOptions(),
                _selectedFilterIndex,
                ApplyFilter);
            var ddLe = _filterDropdown.GetComponent<LayoutElement>();
            if (ddLe != null)
            {
                ddLe.minWidth = 200f;
                ddLe.preferredWidth = 220f;
            }

            _countPillLabel = ui.CreateTextLabel(
                row,
                "VisibleCountLabel",
                string.Empty,
                13f,
                ui.Palette.TextMuted,
                TextLabelHorizontalAlign.Left,
                FontWeight.Medium);
            var countProd = _countPillLabel.GetComponent<TextLabelRenderTextureProducer>();
            countProd.widthMode = TextWidthMode.MaxContent;
            countProd.heightMode = TextHeightMode.Auto;
        }

        private void BuildChatFeed(RectTransform parent, ShowcaseUIFactory ui)
        {
            var frame = ui.CreatePanel(parent, "ChatFeedFrame", ui.Palette.Stage, ShowcaseTheme.RoundedRectSprite(12, false));
            ui.CreateBorderOverlay(frame, 12, ui.Palette.Border);

            var frameLe = frame.gameObject.AddComponent<LayoutElement>();
            frameLe.minHeight = 380f;
            frameLe.preferredHeight = 400f;

            var scrollRect = ui.CreateScrollView(frame, "ChatFeedScroll", out _feedContent, horizontal: false, vertical: true);
            ShowcaseUIFactory.SetInsets((RectTransform)scrollRect.transform, new Vector2(2f, 2f), new Vector2(-2f, -2f));
            _feedViewport = scrollRect.viewport;

            var vlg = _feedContent.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(16, 16, 16, 16);
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = _feedContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var resizeObserver = _feedViewport.gameObject.AddComponent<FeedViewportResizeObserver>();
            resizeObserver.OnResized = UpdateBubbleMaxWidths;

            _bubbleRows.Clear();
            for (var i = 0; i < DialogueSamples.Length; ++i)
            {
                var spec = DialogueSamples[i];
                var binding = CreateBubbleRow(_feedContent, ui, spec, i);
                _bubbleRows.Add(binding);
            }

            UpdateBubbleMaxWidths();
        }

        private BubbleRowBinding CreateBubbleRow(RectTransform parent, ShowcaseUIFactory ui, BubbleSpec spec, int index)
        {
            var rowGo = new GameObject($"BubbleRow_{index}_{spec.Locale}", typeof(RectTransform));
            rowGo.layer = parent.gameObject.layer;
            var rowRect = (RectTransform)rowGo.transform;
            rowRect.SetParent(parent, false);

            var rowLayout = rowGo.AddComponent<HorizontalLayoutGroup>();
            rowLayout.childAlignment = spec.IsOutgoing ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            rowLayout.childControlWidth = true;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.childForceExpandHeight = false;

            var bubbleBg = spec.IsOutgoing ? ui.Palette.AccentSoft : ui.Palette.Card;
            var bubbleBorder = spec.IsOutgoing ? ui.Palette.Accent : ui.Palette.Border;
            var bubble = ui.CreatePanel(rowRect, "Bubble", bubbleBg, ShowcaseTheme.RoundedRectSprite(14, false));
            ui.CreateBorderOverlay(bubble, 14, bubbleBorder);

            var bubbleVlg = bubble.gameObject.AddComponent<VerticalLayoutGroup>();
            bubbleVlg.padding = new RectOffset(14, 14, 10, 11);
            bubbleVlg.spacing = 5f;
            bubbleVlg.childControlWidth = true;
            bubbleVlg.childControlHeight = true;
            bubbleVlg.childForceExpandWidth = true;
            bubbleVlg.childForceExpandHeight = false;

            var speakerLabel = ui.CreateTextLabel(
                bubble,
                "Speaker",
                spec.Speaker,
                13f,
                spec.IsOutgoing ? ui.Palette.AccentVivid : ui.Palette.TextMuted,
                spec.IsOutgoing ? TextLabelHorizontalAlign.Right : TextLabelHorizontalAlign.Left,
                FontWeight.SemiBold);
            var speakerProd = speakerLabel.GetComponent<TextLabelRenderTextureProducer>();
            speakerProd.widthMode = TextWidthMode.FitContent;
            speakerProd.heightMode = TextHeightMode.Auto;

            var msgBlock = ui.CreateTextBlock(
                bubble,
                "Message",
                spec.Message,
                ShowcaseSharedState.FontSize,
                ui.Palette.TextPrimary,
                richText: false,
                weight: FontWeight.Normal);

            var msgProducer = msgBlock.GetComponent<TextBlockRenderTextureProducer>();
            msgProducer.textStyle.locale = spec.Locale;
            msgProducer.textStyle.lineHeight = 1.55f;

            var msgLayout = msgBlock.GetComponent<TextBlockLayoutElement>();
            msgLayout.widthMode = TextWidthMode.FitContent;
            msgLayout.heightMode = TextHeightMode.Auto;
            msgLayout.forwardPointerScrollToParent = true;

            return new BubbleRowBinding(spec, rowRect, rowLayout, msgProducer);
        }

        public override void BuildInspector(RectTransform inspectorContainer, ShowcaseUIFactory ui)
        {
            var typoBody = ui.CreateInspectorSection(inspectorContainer, "insp.typo");
            if (typoBody.parent != null)
            {
                var t = typoBody.parent.Find("SectionTitle");
                if (t != null) _inspectorTypoTitle = t.GetComponent<TextBlock>();
            }

            ui.CreateSharedFontSizeSlider(
                typoBody,
                HandleSharedFontSizeChanged,
                out _inspectorFontSizeLabel);

            var sectionBody = ui.CreateInspectorSection(inspectorContainer, "insp.layout");
            if (sectionBody.parent != null)
            {
                var titleTransform = sectionBody.parent.Find("SectionTitle");
                if (titleTransform != null)
                {
                    _inspectorSectionTitle = titleTransform.GetComponent<TextBlock>();
                }
            }

            var slider = ui.CreateInspectorSlider(
                sectionBody,
                "insp.maxBubble",
                45f,
                95f,
                _maxBubblePercent,
                v => $"{Mathf.RoundToInt(v)}%",
                v =>
                {
                    _maxBubblePercent = v;
                    UpdateBubbleMaxWidths();
                });

            if (slider.transform.parent != null)
            {
                var labelRow = slider.transform.parent.Find("LabelRow");
                if (labelRow != null)
                {
                    var nameTransform = labelRow.Find("Name");
                    if (nameTransform != null)
                    {
                        _inspectorSliderLabel = nameTransform.GetComponent<TextLabel>();
                    }
                }
            }
        }

        public override void OnShown()
        {
            base.OnShown();
            UpdateBubbleMaxWidths();
        }

        public override void RefreshLocalization()
        {
            if (_titleBlock != null) _titleBlock.Text = ShowcaseLocalization.T("page.layout.title");
            if (_leadBlock != null) _leadBlock.Text = ShowcaseLocalization.T("page.layout.lead");
            if (_feedCardTitle != null) _feedCardTitle.Text = ShowcaseLocalization.T("card.layout.feed");
            if (_inspectorTypoTitle != null) _inspectorTypoTitle.Text = ShowcaseLocalization.T("insp.typo");
            if (_inspectorFontSizeLabel != null) _inspectorFontSizeLabel.Text = ShowcaseLocalization.T("insp.fontSize");
            if (_inspectorSectionTitle != null) _inspectorSectionTitle.Text = ShowcaseLocalization.T("insp.layout");
            if (_inspectorSliderLabel != null) _inspectorSliderLabel.Text = ShowcaseLocalization.T("insp.maxBubble");

            if (_filterDropdown != null)
            {
                _filterDropdown.SetOptions(BuildFilterOptions(), _selectedFilterIndex);
            }
        }

        private void ApplyFilter(int filterIndex)
        {
            _selectedFilterIndex = Mathf.Clamp(filterIndex, 0, FilterLocaleCodes.Length - 1);
            var targetLocale = FilterLocaleCodes[_selectedFilterIndex];
            var visibleCount = 0;

            for (var i = 0; i < _bubbleRows.Count; ++i)
            {
                var row = _bubbleRows[i];
                var show = string.Equals(targetLocale, "all", StringComparison.Ordinal) ||
                           string.Equals(row.Spec.Locale, targetLocale, StringComparison.OrdinalIgnoreCase);
                row.RowRect.gameObject.SetActive(show);
                if (show)
                {
                    visibleCount++;
                }
            }

            if (_countPillLabel != null)
            {
                _countPillLabel.Text = $"{visibleCount} / {_bubbleRows.Count}";
            }

            if (_feedContent != null)
            {
                LayoutRebuilder.MarkLayoutForRebuild(_feedContent);
            }
        }

        private void UpdateBubbleMaxWidths()
        {
            var availableWidth = _feedViewport != null && _feedViewport.rect.width > 100f
                ? _feedViewport.rect.width - 32f
                : 760f;
            var ratio = Mathf.Clamp(_maxBubblePercent / 100f, 0.45f, 0.95f);
            var sidePadding = Mathf.Max(0, Mathf.RoundToInt(availableWidth * (1f - ratio)));

            for (var i = 0; i < _bubbleRows.Count; ++i)
            {
                var row = _bubbleRows[i];
                if (row.Spec.IsOutgoing)
                {
                    row.RowLayout.padding.left = sidePadding;
                    row.RowLayout.padding.right = 0;
                }
                else
                {
                    row.RowLayout.padding.left = 0;
                    row.RowLayout.padding.right = sidePadding;
                }

                LayoutRebuilder.MarkLayoutForRebuild(row.RowRect);
            }

            if (_feedContent != null)
            {
                LayoutRebuilder.MarkLayoutForRebuild(_feedContent);
            }
        }

        private static string[] BuildFilterOptions()
        {
            return new[]
            {
                ShowcaseLocalization.T("dd.all"),
                "简体中文 (zh-Hans)",
                "日本語 (ja)",
                "English (en)"
            };
        }

        private sealed class FeedViewportResizeObserver : MonoBehaviour
        {
            public Action? OnResized;

            private void OnRectTransformDimensionsChange()
            {
                OnResized?.Invoke();
            }
        }
    }
}
