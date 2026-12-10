#nullable enable
using System;
using System.Collections.Generic;
using Milestro.Components;
using Milestro.Demo.Showcase.Data;
using Milestro.Demo.Showcase.Pages;
using Milestro.Demo.Showcase.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Milestro.Demo.Showcase
{
    public sealed class MilestroShowcaseController : MonoBehaviour
    {
        private const float StandardStageMaxWidth = 860f;
        private const float WideStageMaxWidth = 1020f;
        private const float AutoOpenInspectorMinLogicalWidth = 920f;
        private const string StyleCatalogResourcePath = "Demo/StyleDocs/StyleCatalog";

        private ShowcaseThemePalette _palette = null!;
        private ShowcaseUIFactory _ui = null!;

        private readonly List<IShowcasePage> _pages = new List<IShowcasePage>();
        private readonly Dictionary<string, IShowcasePage> _pagesById = new Dictionary<string, IShowcasePage>(StringComparer.Ordinal);
        private readonly HashSet<string> _builtPageIds = new HashSet<string>(StringComparer.Ordinal);

        private ShowcaseTopbarView? _topbarView;
        private ShowcaseSidebarView? _sidebarView;
        private ShowcaseInspectorView? _inspectorView;
        private ShowcaseDpiScaler? _dpiScaler;

        private MilestroScrollRect? _stageScrollRect;
        private RectTransform? _studioBody;
        private RectTransform? _stageViewport;
        private RectTransform? _stageInnerColumn;
        private LayoutElement? _stageInnerLayout;

        private IShowcasePage? _activePage;
        private bool _inspectorOpen = true;
        private int _lastWindowedWidth = 1440;
        private int _lastWindowedHeight = 900;

        private void Start()
        {
            _palette = ShowcaseTheme.RefreshSystemTheme();
            _ui = new ShowcaseUIFactory(_palette);

            ApplyCameraBackground();
            EnsureEventSystem();

            var canvasRoot = EnsureCanvasRoot();
            var initialLogicalWidth = _dpiScaler != null
                ? _dpiScaler.LogicalScreenSize.x
                : (canvasRoot.rect.width > 1f ? canvasRoot.rect.width : Screen.width);
            _inspectorOpen = initialLogicalWidth >= AutoOpenInspectorMinLogicalWidth;

            BuildShell(canvasRoot);
            RegisterPages();

            ShowcaseLocalization.OnLocaleChanged += HandleLocaleChanged;

            if (_pages.Count > 0)
            {
                SelectPage(_pages[0].PageId);
            }
        }

        private void OnDestroy()
        {
            ShowcaseLocalization.OnLocaleChanged -= HandleLocaleChanged;

            for (var i = 0; i < _pages.Count; ++i)
            {
                if (_pages[i] is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }
        }

        public void SelectPage(string pageId)
        {
            if (string.IsNullOrEmpty(pageId) || !_pagesById.TryGetValue(pageId, out var nextPage))
            {
                return;
            }

            if (ReferenceEquals(_activePage, nextPage))
            {
                return;
            }

            EnsurePageBuilt(nextPage);

            _activePage?.OnHidden();
            _activePage = nextPage;
            _activePage.OnShown();

            _inspectorView?.ShowPage(_activePage.PageId, _activePage.InspectorTag);
            _sidebarView?.SetActivePage(_activePage.PageId);

            UpdateStageWidth();

            if (_stageScrollRect != null)
            {
                _stageScrollRect.SetLogicalVerticalNormalizedPosition(1f);
            }
        }

        private void EnsurePageBuilt(IShowcasePage page)
        {
            if (_stageInnerColumn == null || _inspectorView == null || !_builtPageIds.Add(page.PageId))
            {
                return;
            }

            page.Build(_stageInnerColumn, _ui);
            page.OnHidden();

            var inspRoot = _inspectorView.CreatePageInspectorRoot(page.PageId);
            page.BuildInspector(inspRoot, _ui);
        }

        private void BuildShell(RectTransform canvasRoot)
        {
            var shellRoot = _ui.CreatePanel(canvasRoot, "ShowcaseRoot", _palette.Canvas);
            ShowcaseUIFactory.SetFullStretch(shellRoot);

            var rootVlg = shellRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            rootVlg.spacing = 0f;
            rootVlg.childControlWidth = true;
            rootVlg.childControlHeight = true;
            rootVlg.childForceExpandWidth = true;
            rootVlg.childForceExpandHeight = false;

            var topbarGo = new GameObject("Topbar", typeof(RectTransform));
            _topbarView = topbarGo.AddComponent<ShowcaseTopbarView>();
            _topbarView.Build(shellRoot, _ui);
            _topbarView.SetInspectorOpen(_inspectorOpen);
            _topbarView.OnLocaleSelected += ShowcaseLocalization.SetLocaleByIndex;
            _topbarView.OnInspectorToggleClicked += ToggleInspector;

            var bodyGo = new GameObject("StudioBody", typeof(RectTransform));
            bodyGo.layer = shellRoot.gameObject.layer;
            var body = (RectTransform)bodyGo.transform;
            body.SetParent(shellRoot, false);
            _studioBody = body;

            var bodyLe = bodyGo.AddComponent<LayoutElement>();
            bodyLe.flexibleHeight = 1f;
            bodyLe.flexibleWidth = 1f;

            var bodyHlg = bodyGo.AddComponent<HorizontalLayoutGroup>();
            bodyHlg.spacing = 0f;
            bodyHlg.childControlWidth = true;
            bodyHlg.childControlHeight = true;
            bodyHlg.childForceExpandWidth = false;
            bodyHlg.childForceExpandHeight = true;

            var sidebarGo = new GameObject("Sidebar", typeof(RectTransform));
            _sidebarView = sidebarGo.AddComponent<ShowcaseSidebarView>();
            _sidebarView.Build(body, _ui);
            _sidebarView.OnPageSelected += SelectPage;

            BuildReadingStage(body);

            var inspectorGo = new GameObject("InspectorPanel", typeof(RectTransform));
            _inspectorView = inspectorGo.AddComponent<ShowcaseInspectorView>();
            _inspectorView.Build(body, _ui);
            _inspectorView.SetOpen(_inspectorOpen);
        }

        private void BuildReadingStage(RectTransform parent)
        {
            var stage = _ui.CreatePanel(parent, "ReadingStage", _palette.Stage);
            var le = stage.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            le.minWidth = 340f;

            _stageScrollRect = _ui.CreateScrollView(stage, "StageScroll", out var scrollContent, horizontal: false, vertical: true);
            ShowcaseUIFactory.SetFullStretch((RectTransform)_stageScrollRect.transform);
            _stageViewport = _stageScrollRect.viewport;

            var outerLayout = scrollContent.gameObject.AddComponent<HorizontalLayoutGroup>();
            outerLayout.padding = new RectOffset(24, 24, 22, 32);
            outerLayout.childAlignment = TextAnchor.UpperCenter;
            outerLayout.childControlWidth = true;
            outerLayout.childControlHeight = true;
            outerLayout.childForceExpandWidth = false;
            outerLayout.childForceExpandHeight = false;

            var outerFitter = scrollContent.gameObject.AddComponent<ContentSizeFitter>();
            outerFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            outerFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var innerGo = new GameObject("StageInnerColumn", typeof(RectTransform));
            innerGo.layer = scrollContent.gameObject.layer;
            _stageInnerColumn = (RectTransform)innerGo.transform;
            _stageInnerColumn.SetParent(scrollContent, false);

            _stageInnerLayout = innerGo.AddComponent<LayoutElement>();
            _stageInnerLayout.minWidth = 0f;
            _stageInnerLayout.preferredWidth = StandardStageMaxWidth;
            _stageInnerLayout.flexibleWidth = 0f;

            var innerVlg = innerGo.AddComponent<VerticalLayoutGroup>();
            innerVlg.spacing = 0f;
            innerVlg.childControlWidth = true;
            innerVlg.childControlHeight = true;
            innerVlg.childForceExpandWidth = true;
            innerVlg.childForceExpandHeight = false;

            var innerFitter = innerGo.AddComponent<ContentSizeFitter>();
            innerFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var resizeObserver = _stageViewport.gameObject.AddComponent<StageViewportResizeObserver>();
            resizeObserver.OnResized = UpdateStageWidth;
        }

        private void RegisterPages()
        {
            if (_sidebarView == null)
            {
                return;
            }

            _sidebarView.RegisterGroup("overview", "nav.group.overview");
            _sidebarView.RegisterGroup("narrative", "nav.group.narrative");
            _sidebarView.RegisterGroup("typography", "nav.group.typography");
            _sidebarView.RegisterGroup("effects", "nav.group.effects");
            _sidebarView.RegisterGroup("paragraph", "nav.group.paragraph");
            _sidebarView.RegisterGroup("eastasian", "nav.group.eastasian");
            _sidebarView.RegisterGroup("interactive", "nav.group.interactive");

            RegisterPage("overview", new OverviewPage(SelectPage), true, "overview reading specimen cjk ruby chws 概览 阅读");
            RegisterPage("overview", new RichTextPage(), true, "richtext xml markdown tmpro parser 富文本 解析器");
            RegisterPage("narrative", new NarrativeAndPaginationPage(), true, "typewriter wait speed event page pagination linked flow 打字机 分页 双栏 联排 タイプライター 改ページ");
            RegisterPage("narrative", new StyleSheetAndPrefabHostPage(), true, "stylesheet css custom tag kbd range rule url email prefabhost action prompt 样式表 按键 宿主");

            var catalog = Resources.Load<StyleCatalogAsset>(StyleCatalogResourcePath);
            if (catalog != null && catalog.entries != null)
            {
                for (var i = 0; i < catalog.entries.Count; ++i)
                {
                    var entry = catalog.entries[i];
                    if (entry == null || string.IsNullOrEmpty(entry.pageId))
                    {
                        continue;
                    }

                    var page = new StyleReferencePage(entry);
                    var keywords = $"{entry.searchKeywords} {entry.navTitle} {entry.title}".Trim();
                    RegisterPage(entry.groupId, page, true, keywords);
                }
            }

            RegisterPage("eastasian", new VerticalWritingPage(), true, "vertical-rl tate-chu-yoko ruby tcy 竖排 纵中横 注音 縦書き");
            RegisterPage("interactive", new LinksAndGeometryPage(), true, "link placeholder hit-test geometry lines 链接 占位 几何");
            RegisterPage("interactive", new TextLabelAutoSizePage(), true, "textlabel autosize shrink fit 缩字 自动字号");
            RegisterPage("interactive", new TextInputPage(), true, "textinput form ime password mask editor 输入 表单 密码");
            RegisterPage("interactive", new LayoutAndDropdownPage(), true, "layout scroll dropdown bubble fitcontent 布局 滚动 下拉");
            RegisterPage("interactive", new WorldSpacePage(), true, "3d worldspace batching mesh label 世界空间 合批");
        }

        private void RegisterPage(string groupId, IShowcasePage page, bool isLocalizedNavKey, string searchKeywords)
        {
            if (string.IsNullOrEmpty(page.PageId) || _pagesById.ContainsKey(page.PageId))
            {
                return;
            }

            _pages.Add(page);
            _pagesById[page.PageId] = page;
            _sidebarView?.AddItem(groupId, page.PageId, page.NavTitleKey, isLocalizedNavKey, searchKeywords);
        }

        private void ToggleInspector()
        {
            _inspectorOpen = !_inspectorOpen;
            _inspectorView?.SetOpen(_inspectorOpen);
            _topbarView?.SetInspectorOpen(_inspectorOpen);
            if (_studioBody != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_studioBody);
            }
            UpdateStageWidth();
            if (_stageInnerColumn != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_stageInnerColumn);
            }
        }

        private void UpdateStageWidth()
        {
            if (_stageInnerLayout == null)
            {
                return;
            }

            var isWidePage = _activePage != null &&
                             (_activePage.PageId == "richtext" ||
                              _activePage.PageId == "narrative" ||
                              _activePage.PageId == "vertical" ||
                              _activePage.PageId == "world");
            var maxWidth = isWidePage ? WideStageMaxWidth : StandardStageMaxWidth;

            var available = _stageViewport != null && _stageViewport.rect.width > 120f
                ? _stageViewport.rect.width - 48f
                : maxWidth;

            _stageInnerLayout.preferredWidth = Mathf.Clamp(available, 320f, maxWidth);
            if (_stageInnerColumn != null)
            {
                LayoutRebuilder.MarkLayoutForRebuild(_stageInnerColumn);
            }
        }

        private void HandleLocaleChanged(string newLocale)
        {
            _topbarView?.RefreshLocalization();
            _sidebarView?.RefreshLocalization();
            _inspectorView?.RefreshLocalization();

            for (var i = 0; i < _pages.Count; ++i)
            {
                var page = _pages[i];
                if (_builtPageIds.Contains(page.PageId))
                {
                    page.RefreshLocalization();
                }
            }
        }

        private void Update()
        {
            if (!Screen.fullScreen && Screen.width >= 320 && Screen.height >= 240)
            {
                _lastWindowedWidth = Screen.width;
                _lastWindowedHeight = Screen.height;
            }

            if (Keyboard.current != null && Keyboard.current.f11Key.wasPressedThisFrame)
            {
                ToggleFullscreen();
            }
        }

        private void ToggleFullscreen()
        {
            if (Screen.fullScreen || Screen.fullScreenMode != FullScreenMode.Windowed)
            {
                Screen.SetResolution(
                    Mathf.Max(640, _lastWindowedWidth),
                    Mathf.Max(480, _lastWindowedHeight),
                    FullScreenMode.Windowed);
            }
            else
            {
                Screen.SetResolution(
                    Display.main.systemWidth,
                    Display.main.systemHeight,
                    FullScreenMode.FullScreenWindow);
            }
        }

        private void ApplyCameraBackground()
        {
            var mainCamera = Camera.main;
            if (mainCamera != null)
            {
                mainCamera.clearFlags = CameraClearFlags.SolidColor;
                mainCamera.backgroundColor = _palette.Canvas;
            }
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null)
            {
                return;
            }

            var esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            esGo.transform.SetAsLastSibling();
        }

        private RectTransform EnsureCanvasRoot()
        {
            var canvas = GetComponent<Canvas>();
            if (canvas == null)
            {
                canvas = gameObject.AddComponent<Canvas>();
            }
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;

            var scaler = GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                scaler = gameObject.AddComponent<CanvasScaler>();
            }

            _dpiScaler = GetComponent<ShowcaseDpiScaler>();
            if (_dpiScaler == null)
            {
                _dpiScaler = gameObject.AddComponent<ShowcaseDpiScaler>();
            }
            _dpiScaler.Initialize(scaler, UpdateStageWidth);

            if (GetComponent<GraphicRaycaster>() == null)
            {
                gameObject.AddComponent<GraphicRaycaster>();
            }

            return (RectTransform)canvas.transform;
        }

        private sealed class StageViewportResizeObserver : MonoBehaviour
        {
            public Action? OnResized;
            private bool _pendingResize;

            private void OnRectTransformDimensionsChange()
            {
                if (CanvasUpdateRegistry.IsRebuildingLayout())
                {
                    _pendingResize = true;
                    return;
                }
                OnResized?.Invoke();
            }

            private void LateUpdate()
            {
                if (!_pendingResize)
                {
                    return;
                }
                _pendingResize = false;
                OnResized?.Invoke();
            }
        }
    }
}
