#nullable enable
using System;
using System.Collections.Generic;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Model;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Demo.Showcase.UI
{
    public sealed class ShowcaseSidebarView : MonoBehaviour
    {
        private sealed class NavGroupEntry
        {
            public readonly string GroupId;
            public readonly string TitleKey;
            public readonly RectTransform Root;
            public readonly RectTransform ItemsContainer;
            public readonly TextLabel ChevronLabel;
            public readonly TextLabel TitleLabel;
            public readonly List<NavItemEntry> Items = new List<NavItemEntry>();
            public bool Expanded = true;

            public NavGroupEntry(
                string groupId,
                string titleKey,
                RectTransform root,
                RectTransform itemsContainer,
                TextLabel chevronLabel,
                TextLabel titleLabel)
            {
                GroupId = groupId;
                TitleKey = titleKey;
                Root = root;
                ItemsContainer = itemsContainer;
                ChevronLabel = chevronLabel;
                TitleLabel = titleLabel;
            }
        }

        private sealed class NavItemEntry
        {
            public readonly NavGroupEntry Group;
            public readonly string PageId;
            public readonly string LabelOrKey;
            public readonly bool IsLocalizedKey;
            public readonly string SearchKeywords;
            public readonly RectTransform Root;
            public readonly Image Background;
            public readonly Image Border;
            public readonly Image Indicator;
            public readonly TextLabel TitleLabel;

            public NavItemEntry(
                NavGroupEntry group,
                string pageId,
                string labelOrKey,
                bool isLocalizedKey,
                string searchKeywords,
                RectTransform root,
                Image background,
                Image border,
                Image indicator,
                TextLabel titleLabel)
            {
                Group = group;
                PageId = pageId;
                LabelOrKey = labelOrKey;
                IsLocalizedKey = isLocalizedKey;
                SearchKeywords = searchKeywords;
                Root = root;
                Background = background;
                Border = border;
                Indicator = indicator;
                TitleLabel = titleLabel;
            }

            public string ResolvedLabel => IsLocalizedKey ? ShowcaseLocalization.T(LabelOrKey) : LabelOrKey;
        }

        private const float SidebarWidth = 240f;
        private static readonly char[] FilterSeparators = { ' ', '\t' };

        private ShowcaseUIFactory? _ui;
        private RectTransform? _navContent;
        private TextInput? _searchInput;
        private TextLabel? _searchPlaceholder;

        private readonly List<NavGroupEntry> _groups = new List<NavGroupEntry>();
        private readonly Dictionary<string, NavGroupEntry> _groupsById = new Dictionary<string, NavGroupEntry>(StringComparer.Ordinal);
        private readonly List<NavItemEntry> _items = new List<NavItemEntry>();
        private readonly Dictionary<string, NavItemEntry> _itemsById = new Dictionary<string, NavItemEntry>(StringComparer.Ordinal);

        private string? _activePageId;
        private string _currentFilter = string.Empty;

        public event Action<string>? OnPageSelected;

        public void Build(RectTransform parent, ShowcaseUIFactory ui)
        {
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));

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
            le.minWidth = SidebarWidth;
            le.preferredWidth = SidebarWidth;
            le.flexibleWidth = 0f;

            var rootVlg = GetComponent<VerticalLayoutGroup>();
            if (rootVlg == null)
            {
                rootVlg = gameObject.AddComponent<VerticalLayoutGroup>();
            }
            rootVlg.spacing = 0f;
            rootVlg.childControlWidth = true;
            rootVlg.childControlHeight = true;
            rootVlg.childForceExpandWidth = true;
            rootVlg.childForceExpandHeight = false;

            BuildSearchBar(rect, ui);

            var scroll = ui.CreateScrollView(rect, "SidebarScroll", out _navContent, horizontal: false, vertical: true);
            var scrollLe = scroll.gameObject.AddComponent<LayoutElement>();
            scrollLe.flexibleHeight = 1f;

            var navVlg = _navContent.gameObject.AddComponent<VerticalLayoutGroup>();
            navVlg.padding = new RectOffset(10, 10, 10, 20);
            navVlg.spacing = 3f;
            navVlg.childControlWidth = true;
            navVlg.childControlHeight = true;
            navVlg.childForceExpandWidth = true;
            navVlg.childForceExpandHeight = false;

            var fitter = _navContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _navContent.name = "NavItemsContent";

            // Right hairline divider.
            var divider = ui.CreatePanel(rect, "RightDivider", ui.Palette.Border);
            divider.anchorMin = new Vector2(1f, 0f);
            divider.anchorMax = new Vector2(1f, 1f);
            divider.pivot = new Vector2(1f, 0.5f);
            divider.offsetMin = new Vector2(-1f, 0f);
            divider.offsetMax = Vector2.zero;
            divider.GetComponent<Image>().raycastTarget = false;
            var divLe = divider.gameObject.AddComponent<LayoutElement>();
            divLe.ignoreLayout = true;
        }

        private void BuildSearchBar(RectTransform parent, ShowcaseUIFactory ui)
        {
            var searchBoxGo = new GameObject("SidebarSearchBox", typeof(RectTransform));
            searchBoxGo.layer = parent.gameObject.layer;
            var searchBox = (RectTransform)searchBoxGo.transform;
            searchBox.SetParent(parent, false);

            var boxVlg = searchBoxGo.AddComponent<VerticalLayoutGroup>();
            boxVlg.padding = new RectOffset(12, 12, 8, 8);
            boxVlg.spacing = 0f;
            boxVlg.childControlWidth = true;
            boxVlg.childControlHeight = true;
            boxVlg.childForceExpandWidth = true;
            boxVlg.childForceExpandHeight = false;

            _searchInput = ui.CreateTextInput(
                searchBox,
                "SidebarSearchInput",
                string.Empty,
                13.5f,
                multiline: false,
                underlineStyle: true);

            var inputContainer = _searchInput.transform.parent as RectTransform;
            if (inputContainer != null)
            {
                var inputLe = inputContainer.GetComponent<LayoutElement>();
                if (inputLe != null)
                {
                    inputLe.minHeight = 32f;
                    inputLe.preferredHeight = 32f;
                }

                _searchPlaceholder = ui.CreateTextLabel(
                    inputContainer,
                    "Placeholder",
                    ShowcaseLocalization.T("sidebar.search"),
                    13.5f,
                    ui.Palette.TextMuted,
                    TextLabelHorizontalAlign.Left,
                    FontWeight.Normal);
                var phRect = (RectTransform)_searchPlaceholder.transform;
                phRect.anchorMin = Vector2.zero;
                phRect.anchorMax = Vector2.one;
                phRect.offsetMin = new Vector2(2f, 4f);
                phRect.offsetMax = new Vector2(-2f, -4f);

                var phRaw = _searchPlaceholder.GetComponent<RawImage>();
                if (phRaw != null)
                {
                    phRaw.raycastTarget = false;
                    _searchInput.placeholder = phRaw;
                }
            }

            _searchInput.onValueChanged.AddListener(ApplyFilter);

            var bottomDiv = ui.CreatePanel(parent, "SearchDivider", ui.Palette.Border);
            var divLe = bottomDiv.gameObject.AddComponent<LayoutElement>();
            divLe.minHeight = 1f;
            divLe.preferredHeight = 1f;
        }

        public void RegisterGroup(string groupId, string titleKey)
        {
            if (_ui == null || _navContent == null || string.IsNullOrEmpty(groupId) || _groupsById.ContainsKey(groupId))
            {
                return;
            }

            var groupGo = new GameObject($"NavGroup_{groupId}", typeof(RectTransform));
            groupGo.layer = _navContent.gameObject.layer;
            var groupRect = (RectTransform)groupGo.transform;
            groupRect.SetParent(_navContent, false);

            var groupVlg = groupGo.AddComponent<VerticalLayoutGroup>();
            groupVlg.padding = new RectOffset(0, 0, _groups.Count == 0 ? 0 : 8, 2);
            groupVlg.spacing = 2f;
            groupVlg.childControlWidth = true;
            groupVlg.childControlHeight = true;
            groupVlg.childForceExpandWidth = true;
            groupVlg.childForceExpandHeight = false;

            var groupFitter = groupGo.AddComponent<ContentSizeFitter>();
            groupFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Collapsible header button row.
            var headerRect = _ui.CreatePanel(groupRect, "Header", Color.clear, ShowcaseTheme.RoundedRectSprite(6, false));
            var headerBg = headerRect.GetComponent<Image>();
            var headerLe = headerRect.gameObject.AddComponent<LayoutElement>();
            headerLe.minHeight = 26f;
            headerLe.preferredHeight = 26f;

            var headerHlg = headerRect.gameObject.AddComponent<HorizontalLayoutGroup>();
            headerHlg.padding = new RectOffset(8, 8, 2, 2);
            headerHlg.spacing = 6f;
            headerHlg.childAlignment = TextAnchor.MiddleLeft;
            headerHlg.childControlWidth = true;
            headerHlg.childControlHeight = true;
            headerHlg.childForceExpandWidth = false;
            headerHlg.childForceExpandHeight = false;

            var chevronLabel = _ui.CreateTextLabel(
                headerRect,
                "Chevron",
                "▾",
                12f,
                _ui.Palette.TextMuted,
                TextLabelHorizontalAlign.Center,
                FontWeight.Normal);
            var chevProd = chevronLabel.GetComponent<TextLabelRenderTextureProducer>();
            chevProd.widthMode = TextWidthMode.MaxContent;
            chevProd.heightMode = TextHeightMode.Auto;
            var chevRaw = chevronLabel.GetComponent<RawImage>();
            if (chevRaw != null) chevRaw.raycastTarget = false;

            var titleLabel = _ui.CreateTextLabel(
                headerRect,
                "GroupLabel",
                ShowcaseLocalization.T(titleKey),
                12f,
                _ui.Palette.TextMuted,
                TextLabelHorizontalAlign.Left,
                FontWeight.SemiBold);
            var titleLe = titleLabel.gameObject.AddComponent<LayoutElement>();
            titleLe.flexibleWidth = 1f;
            var titleRaw = titleLabel.GetComponent<RawImage>();
            if (titleRaw != null) titleRaw.raycastTarget = false;

            var itemsGo = new GameObject("Items", typeof(RectTransform));
            itemsGo.layer = groupGo.layer;
            var itemsRect = (RectTransform)itemsGo.transform;
            itemsRect.SetParent(groupRect, false);

            var itemsVlg = itemsGo.AddComponent<VerticalLayoutGroup>();
            itemsVlg.spacing = 2f;
            itemsVlg.childControlWidth = true;
            itemsVlg.childControlHeight = true;
            itemsVlg.childForceExpandWidth = true;
            itemsVlg.childForceExpandHeight = false;

            var itemsFitter = itemsGo.AddComponent<ContentSizeFitter>();
            itemsFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var group = new NavGroupEntry(groupId, titleKey, groupRect, itemsRect, chevronLabel, titleLabel);

            var headerBtn = headerRect.gameObject.AddComponent<Button>();
            headerBtn.targetGraphic = headerBg;
            var btnColors = headerBtn.colors;
            btnColors.normalColor = Color.white;
            btnColors.highlightedColor = Color.white;
            btnColors.pressedColor = Color.white;
            btnColors.selectedColor = Color.white;
            headerBtn.colors = btnColors;
            headerBtn.onClick.AddListener(() => ToggleGroup(group));

            groupRect.gameObject.SetActive(false);

            _groups.Add(group);
            _groupsById[groupId] = group;
        }

        public void AddItem(
            string groupId,
            string pageId,
            string labelOrKey,
            bool isLocalizedKey,
            string searchKeywords)
        {
            if (_ui == null || string.IsNullOrEmpty(pageId) || _itemsById.ContainsKey(pageId))
            {
                return;
            }

            if (!_groupsById.TryGetValue(groupId, out var group))
            {
                if (_groups.Count == 0)
                {
                    return;
                }
                group = _groups[0];
            }

            var itemRect = _ui.CreatePanel(group.ItemsContainer, $"NavItem_{pageId}", Color.clear, ShowcaseTheme.RoundedRectSprite(8, false));
            var bg = itemRect.GetComponent<Image>();
            var border = _ui.CreateBorderOverlay(itemRect, 8, Color.clear);

            var le = itemRect.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 32f;
            le.preferredHeight = 32f;

            var indicatorRect = _ui.CreatePanel(itemRect, "ActiveIndicator", _ui.Palette.AccentVivid, ShowcaseTheme.RoundedRectSprite(2, false));
            indicatorRect.anchorMin = new Vector2(0f, 0.5f);
            indicatorRect.anchorMax = new Vector2(0f, 0.5f);
            indicatorRect.pivot = new Vector2(0f, 0.5f);
            indicatorRect.sizeDelta = new Vector2(3f, 16f);
            indicatorRect.anchoredPosition = Vector2.zero;
            var indicator = indicatorRect.GetComponent<Image>();
            indicator.raycastTarget = false;
            indicator.gameObject.SetActive(false);
            var indLe = indicatorRect.gameObject.AddComponent<LayoutElement>();
            indLe.ignoreLayout = true;

            var hlg = itemRect.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 10, 0, 0);
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var displayText = isLocalizedKey ? ShowcaseLocalization.T(labelOrKey) : (labelOrKey ?? string.Empty);
            var titleLabel = _ui.CreateTextLabel(
                itemRect,
                "Title",
                displayText,
                13.5f,
                _ui.Palette.TextSecondary,
                TextLabelHorizontalAlign.Left,
                FontWeight.Normal);
            var titleLe = titleLabel.gameObject.AddComponent<LayoutElement>();
            titleLe.flexibleWidth = 1f;
            var titleRaw = titleLabel.GetComponent<RawImage>();
            if (titleRaw != null) titleRaw.raycastTarget = false;

            var button = itemRect.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.95f, 0.96f, 1f, 1f);
            colors.selectedColor = Color.white;
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            var capturedId = pageId;
            button.onClick.AddListener(() => OnPageSelected?.Invoke(capturedId));

            var entry = new NavItemEntry(
                group,
                pageId,
                labelOrKey ?? string.Empty,
                isLocalizedKey,
                searchKeywords ?? string.Empty,
                itemRect,
                bg,
                border,
                indicator,
                titleLabel);

            group.Items.Add(entry);
            group.Root.gameObject.SetActive(true);

            _items.Add(entry);
            _itemsById[pageId] = entry;

            if (!string.IsNullOrEmpty(_currentFilter))
            {
                ApplyFilter(_currentFilter);
            }
        }

        public void SetActivePage(string pageId)
        {
            if (_ui == null)
            {
                return;
            }

            _activePageId = pageId;

            if (!string.IsNullOrEmpty(pageId) && _itemsById.TryGetValue(pageId, out var activeItem))
            {
                if (!activeItem.Group.Expanded)
                {
                    activeItem.Group.Expanded = true;
                    activeItem.Group.ChevronLabel.Text = "▾";
                    activeItem.Group.ItemsContainer.gameObject.SetActive(true);
                }
            }

            var palette = _ui.Palette;
            for (var i = 0; i < _items.Count; ++i)
            {
                var item = _items[i];
                var active = string.Equals(item.PageId, _activePageId, StringComparison.Ordinal);
                item.Background.color = active ? palette.AccentSoft : Color.clear;
                item.Border.color = Color.clear;
                item.Indicator.gameObject.SetActive(active);
                item.TitleLabel.TextColor = active ? palette.TextPrimary : palette.TextSecondary;
                var prod = item.TitleLabel.GetComponent<TextLabelRenderTextureProducer>();
                if (prod != null)
                {
                    prod.fontWeight = active ? FontWeight.SemiBold : FontWeight.Normal;
                }
            }
        }

        public void RefreshLocalization()
        {
            if (_searchPlaceholder != null)
            {
                _searchPlaceholder.Text = ShowcaseLocalization.T("sidebar.search");
            }

            for (var i = 0; i < _groups.Count; ++i)
            {
                _groups[i].TitleLabel.Text = ShowcaseLocalization.T(_groups[i].TitleKey);
            }

            for (var i = 0; i < _items.Count; ++i)
            {
                var item = _items[i];
                if (item.IsLocalizedKey)
                {
                    item.TitleLabel.Text = ShowcaseLocalization.T(item.LabelOrKey);
                }
            }

            if (!string.IsNullOrEmpty(_currentFilter))
            {
                ApplyFilter(_currentFilter);
            }
        }

        private void ToggleGroup(NavGroupEntry group)
        {
            group.Expanded = !group.Expanded;
            group.ChevronLabel.Text = group.Expanded ? "▾" : "▸";
            group.ItemsContainer.gameObject.SetActive(group.Expanded);

            if (_navContent != null)
            {
                LayoutRebuilder.MarkLayoutForRebuild(_navContent);
            }
        }

        private void ApplyFilter(string rawQuery)
        {
            _currentFilter = rawQuery ?? string.Empty;
            var trimmed = _currentFilter.Trim();

            if (string.IsNullOrEmpty(trimmed))
            {
                for (var g = 0; g < _groups.Count; ++g)
                {
                    var group = _groups[g];
                    group.Root.gameObject.SetActive(group.Items.Count > 0);
                    group.ChevronLabel.Text = group.Expanded ? "▾" : "▸";
                    group.ItemsContainer.gameObject.SetActive(group.Expanded);
                    for (var i = 0; i < group.Items.Count; ++i)
                    {
                        group.Items[i].Root.gameObject.SetActive(true);
                    }
                }
            }
            else
            {
                var tokens = trimmed.Split(FilterSeparators, StringSplitOptions.RemoveEmptyEntries);
                for (var g = 0; g < _groups.Count; ++g)
                {
                    var group = _groups[g];
                    var matchedCount = 0;
                    for (var i = 0; i < group.Items.Count; ++i)
                    {
                        var item = group.Items[i];
                        var matched = MatchesAllTokens(item, tokens);
                        item.Root.gameObject.SetActive(matched);
                        if (matched)
                        {
                            ++matchedCount;
                        }
                    }

                    var hasMatch = matchedCount > 0;
                    group.Root.gameObject.SetActive(hasMatch);
                    if (hasMatch)
                    {
                        group.ChevronLabel.Text = "▾";
                        group.ItemsContainer.gameObject.SetActive(true);
                    }
                }
            }

            if (_navContent != null)
            {
                LayoutRebuilder.MarkLayoutForRebuild(_navContent);
            }
        }

        private static bool MatchesAllTokens(NavItemEntry item, string[] tokens)
        {
            var label = item.ResolvedLabel;
            for (var i = 0; i < tokens.Length; ++i)
            {
                var token = tokens[i];
                var hit = label.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0 ||
                          item.PageId.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0 ||
                          item.SearchKeywords.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!hit)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
