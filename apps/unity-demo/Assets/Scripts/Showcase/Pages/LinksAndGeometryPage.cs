#nullable enable
using System;
using System.Collections.Generic;
using System.Text;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Model;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Milestro.Demo.Showcase.Pages
{
    public sealed class LinksAndGeometryPage : ShowcasePageBase, IDisposable
    {
        private const int MaxLogEntries = 10;

        public override string PageId => "geometry";
        public override string NavTitleKey => "nav.geometry";
        public override string InspectorTag => "Geometry";

        private ShowcaseUIFactory _ui = null!;
        private TextBlock? _titleBlock;
        private TextBlock? _leadBlock;
        private TextBlock? _paraCardTitle;
        private TextBlock? _logCardTitle;
        private TextBlock? _paragraphBlock;
        private TextBlock? _logTextBlock;
        private TextLabel? _overlayStatusLabel;
        private TextLabel? _clearButtonLabel;
        private TextBlock? _inspectorTypoTitle;
        private TextLabel? _inspectorFontSizeLabel;
        private TextBlock? _inspectorSectionTitle;
        private TextLabel? _inspectorToggleLabel;
        private TextBlock? _inspectorHintBlock;
        private GeometryAndPlaceholderOverlay? _overlayController;

        private readonly List<string> _logEntries = new List<string>(MaxLogEntries + 1);
        private bool _overlayEnabled;

        public override void Build(RectTransform parent, ShowcaseUIFactory ui)
        {
            _ui = ui;
            var root = CreatePageRoot(parent);

            ui.CreatePageHeader(
                root,
                "05 · LINKS, INLINE PLACEHOLDERS & TEXT GEOMETRY",
                "page.geometry.title",
                "page.geometry.lead",
                out _titleBlock,
                out _leadBlock);

            BuildParagraphCard(root, ui);
            ui.CreateDivider(root);
            BuildTelemetryCard(root, ui);

            AppendLog("Ready — click links, press inline badges, or enable Geometry Overlay.");
            ShowcaseSharedState.OnFontSizeChanged += HandleSharedFontSizeChanged;
        }

        public void Dispose()
        {
            ShowcaseSharedState.OnFontSizeChanged -= HandleSharedFontSizeChanged;
        }

        private void HandleSharedFontSizeChanged(float newSize)
        {
            if (_paragraphBlock != null)
            {
                _paragraphBlock.GetComponent<TextBlockRenderTextureProducer>().textStyle.size = newSize;
            }
        }

        private void BuildParagraphCard(RectTransform root, ShowcaseUIFactory ui)
        {
            var section = ui.CreateCard(
                root,
                "card.geometry.paragraph",
                null,
                out var body,
                out _paraCardTitle);

            var header = section.Find("CardHeader");
            if (header != null)
            {
                _overlayStatusLabel = ui.CreateTextLabel(
                    header,
                    "OverlayStatusLabel",
                    ShowcaseLocalization.T("geo.overlayOff"),
                    12.5f,
                    ui.Palette.TextMuted,
                    TextLabelHorizontalAlign.Right,
                    FontWeight.Medium);
                var prod = _overlayStatusLabel.GetComponent<TextLabelRenderTextureProducer>();
                prod.widthMode = TextWidthMode.MaxContent;
                prod.heightMode = TextHeightMode.Auto;
            }

            var stageBox = ui.CreateSurface(body, "ParagraphSurface", ui.Palette.Card, radius: 10);

            _paragraphBlock = ui.CreateTextBlock(
                stageBox,
                "InteractiveParagraph",
                BuildParagraphMarkup(ui.Palette),
                ShowcaseSharedState.FontSize,
                ui.Palette.TextPrimary,
                richText: true,
                weight: FontWeight.Normal);

            var producer = _paragraphBlock.GetComponent<TextBlockRenderTextureProducer>();
            producer.textStyle.lineHeight = 1.85f;
            _paragraphBlock.raycastTarget = true;
            _paragraphBlock.linkHoverColor = new Color(ui.Palette.AccentVivid.r, ui.Palette.AccentVivid.g, ui.Palette.AccentVivid.b, 0.14f);
            _paragraphBlock.linkHoverUnderlineColor = ui.Palette.AccentVivid;

            _paragraphBlock.onLinkClicked.AddListener(args =>
            {
                AppendLog($"[LinkClicked] id=\"{args.Id}\" href=\"{args.Href}\"");
            });

            _paragraphBlock.onLinkHoverChanged.AddListener(args =>
            {
                AppendLog($"[LinkHover] id=\"{args.Id}\" hovered={args.Hovered}");
            });

            _overlayController = _paragraphBlock.gameObject.AddComponent<GeometryAndPlaceholderOverlay>();
            _overlayController.Initialize(_paragraphBlock, ui, AppendLog);
            _overlayController.SetOverlayEnabled(_overlayEnabled);
        }

        private void BuildTelemetryCard(RectTransform root, ShowcaseUIFactory ui)
        {
            var section = ui.CreateCard(
                root,
                "card.geometry.log",
                null,
                out var body,
                out _logCardTitle);

            var header = section.Find("CardHeader");
            if (header != null)
            {
                var clearBtn = ui.CreateButton(header, "ClearLogBtn", ShowcaseLocalization.T("btn.clearLog"), ClearLog, fontSize: 12.5f);
                var clearLe = clearBtn.GetComponent<LayoutElement>();
                if (clearLe != null)
                {
                    clearLe.minHeight = 26f;
                    clearLe.preferredHeight = 26f;
                }
                _clearButtonLabel = clearBtn.GetComponentInChildren<TextLabel>(true);
            }

            var codeBox = ui.CreatePanel(body, "LogConsole", ui.Palette.CodeBg, ShowcaseTheme.RoundedRectSprite(10, false));
            ui.CreateBorderOverlay(codeBox, 10, ui.Palette.Border);

            var codeLayout = codeBox.gameObject.AddComponent<VerticalLayoutGroup>();
            codeLayout.padding = new RectOffset(14, 14, 12, 12);
            codeLayout.childControlWidth = true;
            codeLayout.childControlHeight = true;
            codeLayout.childForceExpandWidth = true;
            codeLayout.childForceExpandHeight = false;

            var codeLe = codeBox.gameObject.AddComponent<LayoutElement>();
            codeLe.minHeight = 132f;

            var codeFitter = codeBox.gameObject.AddComponent<ContentSizeFitter>();
            codeFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _logTextBlock = ui.CreateTextBlock(
                codeBox,
                "TelemetryText",
                string.Empty,
                14.5f,
                ui.Palette.CodeFg,
                richText: false,
                weight: FontWeight.Normal);
            _logTextBlock.GetComponent<TextBlockRenderTextureProducer>().textStyle.lineHeight = 1.48f;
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

            var sectionBody = ui.CreateInspectorSection(inspectorContainer, "insp.geo");
            if (sectionBody.parent != null)
            {
                var titleTransform = sectionBody.parent.Find("SectionTitle");
                if (titleTransform != null)
                {
                    _inspectorSectionTitle = titleTransform.GetComponent<TextBlock>();
                }
            }

            var toggle = ui.CreateInspectorToggle(
                sectionBody,
                "insp.geoDraw",
                _overlayEnabled,
                isOn =>
                {
                    _overlayEnabled = isOn;
                    if (_overlayController != null)
                    {
                        _overlayController.SetOverlayEnabled(isOn);
                    }

                    UpdateOverlayStatusPill();
                    AppendLog(isOn ? "[GeometryOverlay] Enabled (TryGetLines + TryHitTestPoint)" : "[GeometryOverlay] Disabled");
                });

            if (toggle.transform.parent != null)
            {
                var labelTransform = toggle.transform.parent.Find("Label");
                if (labelTransform != null)
                {
                    _inspectorToggleLabel = labelTransform.GetComponent<TextLabel>();
                }
            }

            _inspectorHintBlock = ui.CreateTextBlock(
                sectionBody,
                "GeoHint",
                ShowcaseLocalization.T("insp.geoHint"),
                12.5f,
                ui.Palette.TextMuted,
                richText: false,
                weight: FontWeight.Normal);
            _inspectorHintBlock.GetComponent<TextBlockRenderTextureProducer>().textStyle.lineHeight = 1.45f;
        }

        public override void RefreshLocalization()
        {
            if (_titleBlock != null) _titleBlock.Text = ShowcaseLocalization.T("page.geometry.title");
            if (_leadBlock != null) _leadBlock.Text = ShowcaseLocalization.T("page.geometry.lead");
            if (_paraCardTitle != null) _paraCardTitle.Text = ShowcaseLocalization.T("card.geometry.paragraph");
            if (_logCardTitle != null) _logCardTitle.Text = ShowcaseLocalization.T("card.geometry.log");
            if (_clearButtonLabel != null) _clearButtonLabel.Text = ShowcaseLocalization.T("btn.clearLog");
            if (_inspectorTypoTitle != null) _inspectorTypoTitle.Text = ShowcaseLocalization.T("insp.typo");
            if (_inspectorFontSizeLabel != null) _inspectorFontSizeLabel.Text = ShowcaseLocalization.T("insp.fontSize");
            if (_inspectorSectionTitle != null) _inspectorSectionTitle.Text = ShowcaseLocalization.T("insp.geo");
            if (_inspectorToggleLabel != null) _inspectorToggleLabel.Text = ShowcaseLocalization.T("insp.geoDraw");
            if (_inspectorHintBlock != null) _inspectorHintBlock.Text = ShowcaseLocalization.T("insp.geoHint");
            UpdateOverlayStatusPill();

            if (_paragraphBlock != null)
            {
                _paragraphBlock.GetComponent<TextBlockRenderTextureProducer>().textStyle.locale = ShowcaseLocalization.CurrentLocale;
            }
        }

        private void UpdateOverlayStatusPill()
        {
            if (_overlayStatusLabel != null)
            {
                _overlayStatusLabel.Text = ShowcaseLocalization.T(_overlayEnabled ? "geo.overlayOn" : "geo.overlayOff");
            }
        }

        private void AppendLog(string message)
        {
            var timestamp = DateTime.Now.ToString("HH:mm:ss");
            _logEntries.Add($"[{timestamp}] {message}");
            while (_logEntries.Count > MaxLogEntries)
            {
                _logEntries.RemoveAt(0);
            }

            if (_logTextBlock == null)
            {
                return;
            }

            var sb = new StringBuilder();
            for (var i = 0; i < _logEntries.Count; ++i)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(_logEntries[i]);
            }

            _logTextBlock.Text = sb.ToString();
        }

        private void ClearLog()
        {
            _logEntries.Clear();
            if (_logTextBlock != null)
            {
                _logTextBlock.Text = "(log cleared)";
            }
        }

        private static string BuildParagraphMarkup(ShowcaseThemePalette palette)
        {
            var linkHex = "#" + ColorUtility.ToHtmlStringRGB(palette.AccentVivid);
            return
                $"Milestro resolves hyperlinks and inline UI slots inside one Skia paragraph. " +
                $"Explore the <a id=\"link_skia\" href=\"milestro://docs/skia-pipeline\" style=\"color: {linkHex}; text-decoration: underline;\">Skia Paragraph Pipeline</a> " +
                $"or trigger an inline uGUI button <placeholder key=\"badge_action\" id=\"badge_action\" width=\"134\" height=\"30\" style=\"vertical-align: middle; margin: 0 4px;\" /> directly inside flowing text.\n\n" +
                $"中英日混排同样支持精确的词边界查询与状态徽章挂载：<placeholder key=\"badge_status\" id=\"badge_status\" width=\"122\" height=\"30\" style=\"vertical-align: middle; margin: 0 4px;\" /> " +
                $"点击链接 <a id=\"link_icu\" href=\"milestro://docs/icu-segmentation\" style=\"color: {linkHex}; text-decoration: underline;\">ICU Bidi &amp; Word Boundaries</a> " +
                $"或开启右侧「几何透视」并在文字上移动光标，实时查看 TryGetLines、TryHitTestPoint 与 TryGetWordRange 的命中结果。";
        }

        private static RectTransform CreateRow(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            var hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            return rect;
        }

        [DefaultExecutionOrder(1100)]
        private sealed class GeometryAndPlaceholderOverlay : MonoBehaviour, IPointerMoveHandler, IPointerExitHandler
        {
            private TextBlock _textBlock = null!;
            private ShowcaseUIFactory _ui = null!;
            private Action<string> _log = null!;

            private RectTransform _overlayRoot = null!;
            private RectTransform _badgeRoot = null!;
            private Button _actionBadge = null!;
            private TextLabel _actionBadgeLabel = null!;
            private Button _statusBadge = null!;
            private TextLabel _statusBadgeLabel = null!;
            private Image _statusBadgeBg = null!;
            private Image _statusBadgeBorder = null!;

            private readonly List<Image> _lineBoxPool = new List<Image>();
            private readonly List<Image> _wordBoxPool = new List<Image>();
            private Image? _clusterBox;

            private readonly List<TextBlockLineInfo> _linesScratch = new List<TextBlockLineInfo>();
            private readonly List<TextBlockTextBox> _wordBoxesScratch = new List<TextBlockTextBox>();

            private bool _overlayEnabled;
            private int _actionClicks;
            private bool _statusLive = true;
            private int _lastLoggedWordStart = -1;
            private int _lastLoggedWordEnd = -1;

            public void Initialize(TextBlock textBlock, ShowcaseUIFactory ui, Action<string> log)
            {
                _textBlock = textBlock;
                _ui = ui;
                _log = log;

                _overlayRoot = CreateOverlayLayer("GeometryOverlayRoot");
                _badgeRoot = CreateOverlayLayer("InlinePlaceholderBadges");

                _actionBadge = CreateInlineBadge(
                    _badgeRoot,
                    "Badge_Action",
                    "▶ Action (0)",
                    ui.Palette.AccentSoft,
                    ui.Palette.AccentVivid,
                    ui.Palette.TextPrimary,
                    out _actionBadgeLabel,
                    out _,
                    out _,
                    OnActionBadgeClicked);

                _statusBadge = CreateInlineBadge(
                    _badgeRoot,
                    "Badge_Status",
                    "● Live",
                    new Color(ui.Palette.Success.r, ui.Palette.Success.g, ui.Palette.Success.b, 0.16f),
                    ui.Palette.Success,
                    ui.Palette.Success,
                    out _statusBadgeLabel,
                    out _statusBadgeBg,
                    out _statusBadgeBorder,
                    OnStatusBadgeClicked);

                _actionBadge.gameObject.SetActive(false);
                _statusBadge.gameObject.SetActive(false);

                _clusterBox = CreateHighlightBox(_overlayRoot, "ClusterHighlight",
                    new Color(ui.Palette.AccentVivid.r, ui.Palette.AccentVivid.g, ui.Palette.AccentVivid.b, 0.34f));
                _clusterBox.gameObject.SetActive(false);
            }

            public void SetOverlayEnabled(bool enabled)
            {
                _overlayEnabled = enabled;
                if (!enabled)
                {
                    HideGeometryBoxes();
                    _lastLoggedWordStart = -1;
                    _lastLoggedWordEnd = -1;
                }
            }

            private void LateUpdate()
            {
                if (_textBlock == null || !_textBlock.isActiveAndEnabled)
                {
                    return;
                }

                SyncPlaceholderBadges();

                if (_overlayEnabled)
                {
                    SyncLineBoxes();
                }
            }

            public void OnPointerMove(PointerEventData eventData)
            {
                if (!_overlayEnabled || _textBlock == null || !_textBlock.isActiveAndEnabled)
                {
                    return;
                }

                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                        _textBlock.rectTransform,
                        eventData.position,
                        eventData.pressEventCamera,
                        out var localPoint))
                {
                    HideHoverBoxes();
                    return;
                }

                if (!_textBlock.TryHitTestPoint(localPoint, out var hit) || !hit.IsExactHit)
                {
                    HideHoverBoxes();
                    return;
                }

                if (_clusterBox != null)
                {
                    PlaceOverlayRect(_clusterBox.rectTransform, hit.Cluster.Rect);
                    _clusterBox.gameObject.SetActive(true);
                }

                if (_textBlock.TryGetWordRange(hit.Cluster.StartUtf16, out var wordStart, out var wordEnd) &&
                    wordEnd > wordStart)
                {
                    if (_textBlock.TryGetTextBoxes(wordStart, wordEnd, _wordBoxesScratch))
                    {
                        EnsurePoolSize(_wordBoxPool, _wordBoxesScratch.Count, "WordBox",
                            new Color(_ui.Palette.Success.r, _ui.Palette.Success.g, _ui.Palette.Success.b, 0.20f));
                        for (var i = 0; i < _wordBoxPool.Count; ++i)
                        {
                            var active = i < _wordBoxesScratch.Count;
                            _wordBoxPool[i].gameObject.SetActive(active);
                            if (active)
                            {
                                PlaceOverlayRect(_wordBoxPool[i].rectTransform, _wordBoxesScratch[i].Rect);
                            }
                        }
                    }

                    if (wordStart != _lastLoggedWordStart || wordEnd != _lastLoggedWordEnd)
                    {
                        _lastLoggedWordStart = wordStart;
                        _lastLoggedWordEnd = wordEnd;

                        var wordPreview = string.Empty;
                        if (_textBlock.TryGetPlainText(out var plain) &&
                            wordStart >= 0 &&
                            wordEnd <= plain.Length)
                        {
                            wordPreview = plain.Substring(wordStart, wordEnd - wordStart).Replace("\n", "\\n");
                        }

                        _log($"[HitTest] caret={hit.CaretOffsetUtf16} word=[{wordStart}..{wordEnd}] \"{wordPreview}\"");
                    }
                }
                else
                {
                    HideWordBoxes();
                }
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                HideHoverBoxes();
                _lastLoggedWordStart = -1;
                _lastLoggedWordEnd = -1;
            }

            private void SyncPlaceholderBadges()
            {
                var foundAction = false;
                var foundStatus = false;

                if (_textBlock.TryGetPlaceholderGeometrySnapshot(out var snapshot) && snapshot.Geometry.Count > 0)
                {
                    for (var i = 0; i < snapshot.Geometry.Count; ++i)
                    {
                        var item = snapshot.Geometry[i];
                        if (!_textBlock.TryGetPlaceholderLocalRect(snapshot, item, out var localRect))
                        {
                            continue;
                        }

                        if (string.Equals(item.Key, "badge_action", StringComparison.Ordinal))
                        {
                            PlaceOverlayRect((RectTransform)_actionBadge.transform, localRect);
                            if (!_actionBadge.gameObject.activeSelf) _actionBadge.gameObject.SetActive(true);
                            foundAction = true;
                        }
                        else if (string.Equals(item.Key, "badge_status", StringComparison.Ordinal))
                        {
                            PlaceOverlayRect((RectTransform)_statusBadge.transform, localRect);
                            if (!_statusBadge.gameObject.activeSelf) _statusBadge.gameObject.SetActive(true);
                            foundStatus = true;
                        }
                    }
                }

                if (!foundAction && _actionBadge.gameObject.activeSelf)
                {
                    _actionBadge.gameObject.SetActive(false);
                }

                if (!foundStatus && _statusBadge.gameObject.activeSelf)
                {
                    _statusBadge.gameObject.SetActive(false);
                }
            }

            private void SyncLineBoxes()
            {
                if (!_textBlock.TryGetLines(_linesScratch))
                {
                    HideLineBoxes();
                    return;
                }

                EnsurePoolSize(_lineBoxPool, _linesScratch.Count, "LineBox",
                    new Color(_ui.Palette.AccentVivid.r, _ui.Palette.AccentVivid.g, _ui.Palette.AccentVivid.b, 0.10f));

                for (var i = 0; i < _lineBoxPool.Count; ++i)
                {
                    var active = i < _linesScratch.Count;
                    _lineBoxPool[i].gameObject.SetActive(active);
                    if (active)
                    {
                        PlaceOverlayRect(_lineBoxPool[i].rectTransform, _linesScratch[i].Rect);
                    }
                }
            }

            private void OnActionBadgeClicked()
            {
                _actionClicks++;
                _actionBadgeLabel.Text = $"▶ Action ({_actionClicks})";
                _log($"[PlaceholderClick] key=\"badge_action\" clicks={_actionClicks}");
            }

            private void OnStatusBadgeClicked()
            {
                _statusLive = !_statusLive;
                var accent = _statusLive ? _ui.Palette.Success : _ui.Palette.Accent;
                _statusBadgeLabel.Text = _statusLive ? "● Live" : "❚❚ Paused";
                _statusBadgeLabel.TextColor = accent;
                _statusBadgeBg.color = new Color(accent.r, accent.g, accent.b, 0.16f);
                _statusBadgeBorder.color = accent;
                _log($"[PlaceholderClick] key=\"badge_status\" state={(_statusLive ? "Live" : "Paused")}");
            }

            private RectTransform CreateOverlayLayer(string name)
            {
                var go = new GameObject(name, typeof(RectTransform));
                go.layer = gameObject.layer;
                var rect = (RectTransform)go.transform;
                rect.SetParent(transform, false);
                ShowcaseUIFactory.SetFullStretch(rect);
                rect.pivot = _textBlock.rectTransform.pivot;
                var le = go.AddComponent<LayoutElement>();
                le.ignoreLayout = true;
                return rect;
            }

            private Button CreateInlineBadge(
                Transform parent,
                string name,
                string labelText,
                Color bgColor,
                Color borderColor,
                Color textColor,
                out TextLabel label,
                out Image bgImage,
                out Image borderImage,
                Action onClick)
            {
                var rect = _ui.CreatePanel(parent, name, bgColor, ShowcaseTheme.RoundedRectSprite(14, false));
                bgImage = rect.GetComponent<Image>();
                borderImage = _ui.CreateBorderOverlay(rect, 14, borderColor);

                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = bgImage;
                button.onClick.AddListener(() => onClick());

                label = _ui.CreateTextLabel(
                    rect,
                    "BadgeText",
                    labelText,
                    13f,
                    textColor,
                    TextLabelHorizontalAlign.Center,
                    FontWeight.SemiBold);
                var lblRect = (RectTransform)label.transform;
                ShowcaseUIFactory.SetFullStretch(lblRect);
                var lblGraphic = label.GetComponent<RawImage>();
                if (lblGraphic != null)
                {
                    lblGraphic.raycastTarget = false;
                }

                return button;
            }

            private Image CreateHighlightBox(Transform parent, string name, Color color)
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(Image));
                go.layer = gameObject.layer;
                var rect = (RectTransform)go.transform;
                rect.SetParent(parent, false);
                var image = go.GetComponent<Image>();
                image.sprite = ShowcaseTheme.RoundedRectSprite(3, false);
                image.type = Image.Type.Sliced;
                image.color = color;
                image.raycastTarget = false;
                return image;
            }

            private void EnsurePoolSize(List<Image> pool, int needed, string prefix, Color color)
            {
                while (pool.Count < needed)
                {
                    pool.Add(CreateHighlightBox(_overlayRoot, $"{prefix}_{pool.Count}", color));
                }
            }

            private void PlaceOverlayRect(RectTransform target, Rect localRect)
            {
                var blockPivot = _textBlock.rectTransform.pivot;
                if (target.parent is RectTransform parentRect && parentRect.pivot != blockPivot)
                {
                    parentRect.pivot = blockPivot;
                }

                target.anchorMin = blockPivot;
                target.anchorMax = blockPivot;
                target.pivot = new Vector2(0.5f, 0.5f);
                target.anchoredPosition = localRect.center;
                target.sizeDelta = new Vector2(Mathf.Max(2f, localRect.width), Mathf.Max(2f, localRect.height));
            }

            private void HideGeometryBoxes()
            {
                HideLineBoxes();
                HideHoverBoxes();
            }

            private void HideLineBoxes()
            {
                for (var i = 0; i < _lineBoxPool.Count; ++i)
                {
                    _lineBoxPool[i].gameObject.SetActive(false);
                }
            }

            private void HideHoverBoxes()
            {
                if (_clusterBox != null)
                {
                    _clusterBox.gameObject.SetActive(false);
                }

                HideWordBoxes();
            }

            private void HideWordBoxes()
            {
                for (var i = 0; i < _wordBoxPool.Count; ++i)
                {
                    _wordBoxPool[i].gameObject.SetActive(false);
                }
            }
        }
    }
}
