#nullable enable
using System;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Model;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Demo.Showcase.UI
{
    public sealed class ShowcaseTopbarView : MonoBehaviour
    {
        private const float TopbarHeight = 52f;

        private ShowcaseUIFactory? _ui;
        private MilestroDropdown? _languageDropdown;
        private Button? _inspectorToggleButton;
        private TextLabel? _inspectorToggleLabel;
        private bool _inspectorOpen = true;

        public event Action<int>? OnLocaleSelected;
        public event Action? OnInspectorToggleClicked;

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

            var topLe = GetComponent<LayoutElement>();
            if (topLe == null)
            {
                topLe = gameObject.AddComponent<LayoutElement>();
            }
            topLe.minHeight = TopbarHeight;
            topLe.preferredHeight = TopbarHeight;
            topLe.flexibleHeight = 0f;

            var hlg = GetComponent<HorizontalLayoutGroup>();
            if (hlg == null)
            {
                hlg = gameObject.AddComponent<HorizontalLayoutGroup>();
            }
            hlg.padding = new RectOffset(22, 18, 0, 0);
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            // Plain "Milestro" brand title on the left (no icon or badge capsule).
            var brandLabel = ui.CreateTextLabel(
                rect,
                "BrandTitle",
                "Milestro",
                18f,
                ui.Palette.TextPrimary,
                TextLabelHorizontalAlign.Left,
                FontWeight.SemiBold);
            var brandProd = brandLabel.GetComponent<TextLabelRenderTextureProducer>();
            brandProd.widthMode = TextWidthMode.MaxContent;
            brandProd.heightMode = TextHeightMode.Auto;

            var brandSep = ui.CreatePanel(rect, "BrandDivider", ui.Palette.Border);
            brandSep.GetComponent<Image>().raycastTarget = false;
            var brandSepLe = brandSep.gameObject.AddComponent<LayoutElement>();
            brandSepLe.minWidth = 1f;
            brandSepLe.preferredWidth = 1f;
            brandSepLe.minHeight = 16f;
            brandSepLe.preferredHeight = 16f;

            CreateTopbarLinkButton(rect, ui, "Link_GitHub", "GitHub", "https://github.com/MorizeroDev/Milestro");

            // Flexible spacer pushing controls to the right.
            var spacerGo = new GameObject("Spacer", typeof(RectTransform));
            spacerGo.layer = gameObject.layer;
            spacerGo.transform.SetParent(rect, false);
            var spacerLe = spacerGo.AddComponent<LayoutElement>();
            spacerLe.flexibleWidth = 1f;

            _languageDropdown = ui.CreateMilestroDropdown(
                rect,
                "LanguageDropdown",
                ShowcaseLocalization.LocaleDisplayNames,
                ShowcaseLocalization.CurrentLocaleIndex,
                index => OnLocaleSelected?.Invoke(index));
            var ddLe = _languageDropdown.GetComponent<LayoutElement>();
            if (ddLe != null)
            {
                ddLe.minWidth = 136f;
                ddLe.preferredWidth = 148f;
                ddLe.minHeight = 32f;
                ddLe.preferredHeight = 32f;
            }

            _inspectorToggleButton = ui.CreateButton(
                rect,
                "InspectorToggleButton",
                ShowcaseLocalization.T("topbar.inspector"),
                () => OnInspectorToggleClicked?.Invoke(),
                activeStyle: _inspectorOpen);
            _inspectorToggleLabel = _inspectorToggleButton.GetComponentInChildren<TextLabel>(true);

            // Bottom hairline divider.
            var divider = ui.CreatePanel(rect, "BottomDivider", ui.Palette.Border);
            divider.anchorMin = new Vector2(0f, 0f);
            divider.anchorMax = new Vector2(1f, 0f);
            divider.pivot = new Vector2(0.5f, 0f);
            divider.offsetMin = Vector2.zero;
            divider.offsetMax = new Vector2(0f, 1f);
            divider.GetComponent<Image>().raycastTarget = false;
            var divLe = divider.gameObject.AddComponent<LayoutElement>();
            divLe.ignoreLayout = true;
        }

        public void SetInspectorOpen(bool open)
        {
            _inspectorOpen = open;
            if (_ui != null && _inspectorToggleButton != null)
            {
                _ui.SetButtonActiveStyle(_inspectorToggleButton, open);
            }
        }

        public void RefreshLocalization()
        {
            if (_languageDropdown != null)
            {
                _languageDropdown.SetValueWithoutNotify(ShowcaseLocalization.CurrentLocaleIndex);
            }

            if (_inspectorToggleLabel != null)
            {
                _inspectorToggleLabel.Text = ShowcaseLocalization.T("topbar.inspector");
            }
        }

        private static TextLabel CreateTopbarLinkButton(
            RectTransform parent,
            ShowcaseUIFactory ui,
            string name,
            string label,
            string url)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);

            var bg = go.AddComponent<Image>();
            bg.sprite = ShowcaseTheme.RoundedRectSprite(6, false);
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;

            var hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(9, 9, 5, 5);
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var le = go.AddComponent<LayoutElement>();
            le.minHeight = 28f;
            le.preferredHeight = 28f;

            var textLabel = ui.CreateTextLabel(
                rect,
                "Label",
                label,
                13f,
                ui.Palette.TextSecondary,
                TextLabelHorizontalAlign.Center,
                FontWeight.Medium);
            var prod = textLabel.GetComponent<TextLabelRenderTextureProducer>();
            prod.widthMode = TextWidthMode.MaxContent;
            prod.heightMode = TextHeightMode.Auto;

            var button = go.AddComponent<Button>();
            button.targetGraphic = bg;
            button.transition = Selectable.Transition.ColorTint;
            var cb = ColorBlock.defaultColorBlock;
            cb.normalColor = new Color(ui.Palette.CardHover.r, ui.Palette.CardHover.g, ui.Palette.CardHover.b, 0f);
            cb.highlightedColor = ui.Palette.CardHover;
            cb.pressedColor = ui.Palette.AccentSoft;
            cb.selectedColor = cb.normalColor;
            cb.fadeDuration = 0.08f;
            button.colors = cb;
            button.onClick.AddListener(() => Application.OpenURL(url));

            return textLabel;
        }
    }
}
