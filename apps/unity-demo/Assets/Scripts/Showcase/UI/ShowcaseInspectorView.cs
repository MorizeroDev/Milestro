#nullable enable
using System;
using System.Collections.Generic;
using Milestro.Components;
using Milestro.Model;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Demo.Showcase.UI
{
    public sealed class ShowcaseInspectorView : MonoBehaviour
    {
        private const float InspectorWidth = 296f;

        private readonly Dictionary<string, RectTransform> _rootsById =
            new Dictionary<string, RectTransform>(StringComparer.Ordinal);

        private MilestroScrollRect? _scrollRect;
        private RectTransform? _contentRoot;
        private TextLabel? _headerTitle;
        private string? _activePageId;

        public void Build(RectTransform parent, ShowcaseUIFactory ui)
        {
            if (ui == null) throw new ArgumentNullException(nameof(ui));

            var rect = transform as RectTransform ?? gameObject.AddComponent<RectTransform>();
            if (rect.parent != parent)
            {
                rect.SetParent(parent, false);
            }

            gameObject.layer = parent.gameObject.layer;

            var bg = GetComponent<Image>();
            if (bg == null)
            {
                bg = gameObject.AddComponent<Image>();
            }
            bg.color = ui.Palette.Shell;

            var le = GetComponent<LayoutElement>();
            if (le == null)
            {
                le = gameObject.AddComponent<LayoutElement>();
            }
            le.minWidth = InspectorWidth;
            le.preferredWidth = InspectorWidth;
            le.flexibleWidth = 0f;

            var vlg = GetComponent<VerticalLayoutGroup>();
            if (vlg == null)
            {
                vlg = gameObject.AddComponent<VerticalLayoutGroup>();
            }
            vlg.spacing = 0f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Inspector header row.
            var header = new GameObject("InspectorHeader", typeof(RectTransform));
            header.layer = gameObject.layer;
            var headerRect = (RectTransform)header.transform;
            headerRect.SetParent(rect, false);
            var headerLe = header.AddComponent<LayoutElement>();
            headerLe.minHeight = 44f;
            headerLe.preferredHeight = 44f;

            var headerHlg = header.AddComponent<HorizontalLayoutGroup>();
            headerHlg.padding = new RectOffset(15, 14, 0, 0);
            headerHlg.spacing = 8f;
            headerHlg.childAlignment = TextAnchor.MiddleLeft;
            headerHlg.childControlWidth = true;
            headerHlg.childControlHeight = true;
            headerHlg.childForceExpandWidth = false;
            headerHlg.childForceExpandHeight = false;

            _headerTitle = ui.CreateTextLabel(
                headerRect,
                "InspectorTitle",
                ShowcaseLocalization.T("insp.title"),
                13.5f,
                ui.Palette.TextPrimary,
                TextLabelHorizontalAlign.Left,
                FontWeight.SemiBold);
            var titleLe = _headerTitle.gameObject.AddComponent<LayoutElement>();
            titleLe.flexibleWidth = 1f;

            var headerDivider = ui.CreatePanel(rect, "HeaderDivider", ui.Palette.Border);
            var hdLe = headerDivider.gameObject.AddComponent<LayoutElement>();
            hdLe.minHeight = 1f;
            hdLe.preferredHeight = 1f;

            // Scrollable inspector body.
            _scrollRect = ui.CreateScrollView(rect, "InspectorScroll", out _contentRoot, horizontal: false, vertical: true);
            var scrollLe = _scrollRect.gameObject.AddComponent<LayoutElement>();
            scrollLe.flexibleHeight = 1f;

            var inspVlg = _contentRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            inspVlg.padding = new RectOffset(14, 14, 14, 20);
            inspVlg.spacing = 12f;
            inspVlg.childControlWidth = true;
            inspVlg.childControlHeight = true;
            inspVlg.childForceExpandWidth = true;
            inspVlg.childForceExpandHeight = false;

            var inspFitter = _contentRoot.gameObject.AddComponent<ContentSizeFitter>();
            inspFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _contentRoot.name = "InspectorPagesContent";

            // Left hairline divider.
            var leftDiv = ui.CreatePanel(rect, "LeftDivider", ui.Palette.Border);
            leftDiv.anchorMin = new Vector2(0f, 0f);
            leftDiv.anchorMax = new Vector2(0f, 1f);
            leftDiv.pivot = new Vector2(0f, 0.5f);
            leftDiv.offsetMin = Vector2.zero;
            leftDiv.offsetMax = new Vector2(1f, 0f);
            leftDiv.GetComponent<Image>().raycastTarget = false;
            var leftDivLe = leftDiv.gameObject.AddComponent<LayoutElement>();
            leftDivLe.ignoreLayout = true;
        }

        public RectTransform CreatePageInspectorRoot(string pageId)
        {
            if (_contentRoot == null)
            {
                throw new InvalidOperationException("ShowcaseInspectorView.Build must be called before CreatePageInspectorRoot.");
            }

            if (_rootsById.TryGetValue(pageId, out var existing))
            {
                return existing;
            }

            var go = new GameObject($"Inspector_{pageId}", typeof(RectTransform));
            go.layer = _contentRoot.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(_contentRoot, false);

            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = go.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            go.SetActive(false);
            _rootsById[pageId] = rect;
            return rect;
        }

        public void ShowPage(string pageId, string tagText)
        {
            _ = tagText;
            if (!string.IsNullOrEmpty(_activePageId) &&
                _rootsById.TryGetValue(_activePageId!, out var prevRoot) &&
                prevRoot != null)
            {
                prevRoot.gameObject.SetActive(false);
            }

            _activePageId = pageId;

            if (!string.IsNullOrEmpty(pageId) &&
                _rootsById.TryGetValue(pageId, out var nextRoot) &&
                nextRoot != null)
            {
                nextRoot.gameObject.SetActive(true);
            }

            if (_scrollRect != null)
            {
                _scrollRect.SetLogicalVerticalNormalizedPosition(1f);
            }
        }

        public void SetOpen(bool open)
        {
            gameObject.SetActive(open);
        }

        public void RefreshLocalization()
        {
            if (_headerTitle != null)
            {
                _headerTitle.Text = ShowcaseLocalization.T("insp.title");
            }
        }
    }
}
