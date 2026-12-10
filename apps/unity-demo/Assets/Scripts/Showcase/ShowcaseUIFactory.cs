#nullable enable
using System;
using System.Collections.Generic;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Demo.Showcase.UI;
using Milestro.Model;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Demo.Showcase
{
    public sealed class ShowcaseUIFactory
    {
        public ShowcaseThemePalette Palette { get; }

        public ShowcaseUIFactory(ShowcaseThemePalette palette)
        {
            Palette = palette ?? throw new ArgumentNullException(nameof(palette));
        }

        public RectTransform CreatePanel(Transform parent, string name, Color bg, Sprite? sprite = null)
        {
            var rect = CreateRect(parent, name);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = bg;
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = Image.Type.Sliced;
            }

            return rect;
        }

        public Image CreateBorderOverlay(Transform parent, int radius, Color borderColor, string name = "Border")
        {
            var rect = CreateRect(parent, name);
            SetFullStretch(rect);
            var le = rect.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;

            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = ShowcaseTheme.RoundedRectSprite(radius, withBorder: true);
            image.type = Image.Type.Sliced;
            image.color = borderColor;
            image.raycastTarget = false;
            return image;
        }

        public RectTransform CreatePageHeader(
            Transform parent,
            string eyebrow,
            string titleKey,
            string leadKey,
            out TextBlock titleBlock,
            out TextBlock leadBlock)
        {
            _ = eyebrow;
            var header = CreateRect(parent, "PageHeader");
            var vlg = header.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.padding = new RectOffset(0, 0, 0, 8);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = header.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            titleBlock = CreateTextBlock(header, "Title", ShowcaseLocalization.T(titleKey), 25f, Palette.TextPrimary, false, FontWeight.SemiBold);
            titleBlock.GetComponent<TextBlockRenderTextureProducer>().textStyle.lineHeight = 1.3f;

            leadBlock = CreateTextBlock(header, "Lead", ShowcaseLocalization.T(leadKey), 14.5f, Palette.TextSecondary, false, FontWeight.Normal);
            leadBlock.GetComponent<TextBlockRenderTextureProducer>().textStyle.lineHeight = 1.6f;

            CreateDivider(header, topSpace: 6f);

            return header;
        }

        public RectTransform CreateDivider(Transform parent, float topSpace = 0f, string name = "Divider")
        {
            if (topSpace > 0f)
            {
                var spacer = CreateRect(parent, $"{name}_Spacer");
                var spacerLe = spacer.gameObject.AddComponent<LayoutElement>();
                spacerLe.minHeight = topSpace;
                spacerLe.preferredHeight = topSpace;
            }

            var divider = CreatePanel(parent, name, Palette.Border);
            divider.GetComponent<Image>().raycastTarget = false;
            var divLe = divider.gameObject.AddComponent<LayoutElement>();
            divLe.minHeight = 1f;
            divLe.preferredHeight = 1f;
            return divider;
        }

        public RectTransform CreateFlowRow(
            Transform parent,
            string name,
            float spacingX = 8f,
            float spacingY = 8f,
            TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var rect = CreateRect(parent, name);
            var flow = rect.gameObject.AddComponent<ShowcaseFlowLayoutGroup>();
            flow.SpacingX = spacingX;
            flow.SpacingY = spacingY;
            flow.childAlignment = alignment;
            return rect;
        }

        public RectTransform CreateCard(
            Transform parent,
            string titleKey,
            string? tagText,
            out RectTransform body,
            out TextBlock titleBlock)
        {
            _ = tagText;
            var section = CreateRect(parent, $"Section_{titleKey}");

            var vlg = section.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(0, 0, 2, 4);
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = section.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var headerRow = CreateRect(section, "CardHeader");
            var hlg = headerRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            titleBlock = CreateTextBlock(headerRow, "CardTitle", ShowcaseLocalization.T(titleKey), 16f, Palette.TextPrimary, false, FontWeight.SemiBold);
            var titleLe = titleBlock.gameObject.AddComponent<LayoutElement>();
            titleLe.flexibleWidth = 1f;

            if (string.IsNullOrEmpty(titleKey))
            {
                headerRow.gameObject.SetActive(false);
            }

            body = CreateRect(section, "CardBody");
            var bodyLayout = body.gameObject.AddComponent<VerticalLayoutGroup>();
            bodyLayout.spacing = 10f;
            bodyLayout.childControlWidth = true;
            bodyLayout.childControlHeight = true;
            bodyLayout.childForceExpandWidth = true;
            bodyLayout.childForceExpandHeight = false;

            return section;
        }

        public RectTransform CreateSurface(Transform parent, string name, Color? bgColor = null, int radius = 10, RectOffset? padding = null, float spacing = 10f)
        {
            var surface = CreatePanel(parent, name, bgColor ?? Palette.Card, ShowcaseTheme.RoundedRectSprite(radius, false));
            CreateBorderOverlay(surface, radius, Palette.Border);

            var vlg = surface.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = padding ?? new RectOffset(18, 18, 16, 16);
            vlg.spacing = spacing;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = surface.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return surface;
        }

        public RectTransform CreateTagPill(Transform parent, string name, string text, out TextLabel label)
        {
            var pill = CreatePanel(parent, name, Palette.Stage, ShowcaseTheme.RoundedRectSprite(10, false));
            CreateBorderOverlay(pill, 10, Palette.Border);

            var hlg = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(10, 10, 3, 3);
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var fitter = pill.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            label = CreateTextLabel(pill, "PillLabel", text, 12.5f, Palette.TextSecondary, TextLabelHorizontalAlign.Center, FontWeight.Medium);
            var producer = label.GetComponent<TextLabelRenderTextureProducer>();
            producer.widthMode = TextWidthMode.MaxContent;
            producer.heightMode = TextHeightMode.Auto;

            return pill;
        }

        public RectTransform CreateTagPill(Transform parent, string name, string text)
        {
            return CreateTagPill(parent, name, text, out _);
        }

        public TextBlock CreateTextBlock(
            Transform parent,
            string name,
            string content,
            float fontSize,
            Color color,
            bool richText = false,
            int? weight = null)
        {
            var rect = CreateRect(parent, name);
            rect.gameObject.SetActive(false);

            var producer = rect.gameObject.AddComponent<TextBlockRenderTextureProducer>();
            producer.content = content ?? string.Empty;
            producer.richTextParserId = richText ? "milestro_rich_text" : null;
            producer.wrapMode = TextBlockWrapMode.Wrap;
            producer.textStyle.size = fontSize;
            producer.textStyle.textColor = color;
            producer.textStyle.weight = weight ?? FontWeight.Normal;
            producer.textStyle.lineHeight = 1.55f;
            producer.textStyle.locale = ShowcaseLocalization.CurrentLocale;

            var block = rect.gameObject.AddComponent<TextBlock>();
            block.raycastTarget = richText;

            var layout = rect.gameObject.AddComponent<TextBlockLayoutElement>();
            layout.widthMode = TextWidthMode.Fixed;
            layout.heightMode = TextHeightMode.Auto;
            layout.forwardPointerScrollToParent = true;

            rect.gameObject.SetActive(true);
            return block;
        }

        public TextLabel CreateTextLabel(
            Transform parent,
            string name,
            string text,
            float fontSize,
            Color color,
            TextLabelHorizontalAlign horizontalAlign = TextLabelHorizontalAlign.Left,
            int? weight = null)
        {
            var rect = CreateRect(parent, name);
            rect.gameObject.SetActive(false);

            rect.gameObject.AddComponent<RawImage>();
            var producer = rect.gameObject.AddComponent<TextLabelRenderTextureProducer>();
            var label = rect.gameObject.AddComponent<TextLabel>();
            label.Configure(text ?? string.Empty, fontSize, horizontalAlign, color);

            if (weight.HasValue)
            {
                producer.fontWeight = weight.Value;
            }

            producer.widthMode = TextWidthMode.Fixed;
            producer.heightMode = TextHeightMode.Auto;

            rect.gameObject.SetActive(true);
            return label;
        }

        public Button CreateButton(
            Transform parent,
            string name,
            string labelText,
            Action? onClick,
            bool activeStyle = false,
            float fontSize = 13.5f)
        {
            var btnRect = CreatePanel(
                parent,
                name,
                activeStyle ? Palette.AccentSoft : Palette.Card,
                ShowcaseTheme.RoundedRectSprite(8, false));

            var bgImage = btnRect.GetComponent<Image>();
            var borderImage = CreateBorderOverlay(
                btnRect,
                8,
                activeStyle ? Palette.Accent : Palette.Border);

            var button = btnRect.gameObject.AddComponent<Button>();
            button.targetGraphic = bgImage;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Palette.IsDark
                ? new Color(1.15f, 1.15f, 1.2f, 1f)
                : new Color(0.95f, 0.96f, 0.98f, 1f);
            colors.pressedColor = Palette.IsDark
                ? new Color(0.9f, 0.92f, 0.96f, 1f)
                : new Color(0.90f, 0.92f, 0.96f, 1f);
            colors.selectedColor = Color.white;
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            var hlg = btnRect.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(12, 12, 6, 6);
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var le = btnRect.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 32f;
            le.preferredHeight = 32f;

            var label = CreateTextLabel(
                btnRect,
                "Label",
                labelText,
                fontSize,
                Palette.TextPrimary,
                TextLabelHorizontalAlign.Center,
                activeStyle ? FontWeight.SemiBold : FontWeight.Medium);
            var producer = label.GetComponent<TextLabelRenderTextureProducer>();
            producer.widthMode = TextWidthMode.MaxContent;
            producer.heightMode = TextHeightMode.Auto;

            if (onClick != null)
            {
                button.onClick.AddListener(() => onClick());
            }

            // Keep border reference accessible by name for SetButtonActiveStyle.
            borderImage.name = "Border";
            return button;
        }

        public void SetButtonActiveStyle(Button button, bool active)
        {
            if (button == null)
            {
                return;
            }

            if (button.targetGraphic is Image bg)
            {
                bg.color = active ? Palette.AccentSoft : Palette.Card;
            }

            var borderTransform = button.transform.Find("Border");
            if (borderTransform != null && borderTransform.TryGetComponent<Image>(out var border))
            {
                border.color = active ? Palette.Accent : Palette.Border;
            }

            var label = button.GetComponentInChildren<TextLabel>(true);
            if (label != null && label.TryGetComponent<TextLabelRenderTextureProducer>(out var producer))
            {
                producer.fontWeight = active ? FontWeight.SemiBold : FontWeight.Medium;
            }
        }

        public TextInput CreateTextInput(
            Transform parent,
            string name,
            string initialText,
            float fontSize,
            bool multiline,
            bool underlineStyle = false)
        {
            var container = CreateRect(parent, name);
            var containerLe = container.gameObject.AddComponent<LayoutElement>();
            containerLe.minHeight = multiline ? 136f : 36f;
            containerLe.preferredHeight = multiline ? 156f : 36f;
            containerLe.flexibleWidth = 1f;

            Image focusAccentImage;
            if (underlineStyle)
            {
                var lineRect = CreatePanel(container, "Underline", Palette.BorderStrong);
                lineRect.anchorMin = new Vector2(0f, 0f);
                lineRect.anchorMax = new Vector2(1f, 0f);
                lineRect.pivot = new Vector2(0.5f, 0f);
                lineRect.offsetMin = new Vector2(0f, 0f);
                lineRect.offsetMax = new Vector2(0f, 1.5f);
                focusAccentImage = lineRect.GetComponent<Image>();
                focusAccentImage.raycastTarget = false;
            }
            else
            {
                var bg = container.gameObject.AddComponent<Image>();
                bg.sprite = ShowcaseTheme.RoundedRectSprite(10, false);
                bg.type = Image.Type.Sliced;
                bg.color = Palette.Stage;
                bg.raycastTarget = false;
                focusAccentImage = CreateBorderOverlay(container, 10, Palette.BorderStrong);
            }

            var inputRect = CreateRect(container, "InputField");
            SetFullStretch(inputRect);
            inputRect.gameObject.SetActive(false);

            var input = inputRect.gameObject.AddComponent<TextInput>();
            input.size = fontSize;
            input.textColor = Palette.TextPrimary;
            input.caretColor = Palette.AccentVivid;
            input.selectionColor = Palette.IsDark
                ? new Color(0.49f, 0.83f, 0.99f, 0.28f)
                : new Color(0.01f, 0.41f, 0.63f, 0.22f);
            input.caretWidth = 2f;
            input.lineMode = multiline ? TextInputLineMode.MultiLine : TextInputLineMode.SingleLine;
            input.wrapMode = multiline ? TextInputWrapMode.Wrap : TextInputWrapMode.NoWrap;

            var padH = underlineStyle ? 2f : 12f;
            var padV = multiline ? 10f : 6f;
            var margin = new Margin();
            margin.Left.Value = padH;
            margin.Right.Value = padH;
            margin.Top.Value = padV;
            margin.Bottom.Value = padV;
            input.margin = margin;
            input.raycastTarget = true;
            input.SetTextWithoutNotify(initialText ?? string.Empty);

            input.onFocusGained.AddListener(() =>
            {
                if (focusAccentImage != null)
                {
                    focusAccentImage.color = Palette.AccentVivid;
                }
            });
            input.onFocusLost.AddListener(() =>
            {
                if (focusAccentImage != null)
                {
                    focusAccentImage.color = Palette.BorderStrong;
                }
            });

            inputRect.gameObject.SetActive(true);
            return input;
        }

        public MilestroDropdown CreateMilestroDropdown(
            Transform parent,
            string name,
            IList<string> options,
            int initialIndex,
            Action<int>? onChanged)
        {
            var root = CreatePanel(parent, name, Palette.Card, ShowcaseTheme.RoundedRectSprite(8, false));
            root.gameObject.SetActive(false);
            root.sizeDelta = new Vector2(160f, 34f);

            var le = root.gameObject.AddComponent<LayoutElement>();
            le.minWidth = 128f;
            le.preferredWidth = 160f;
            le.minHeight = 34f;
            le.preferredHeight = 34f;

            var bgImage = root.GetComponent<Image>();
            CreateBorderOverlay(root, 8, Palette.Border);

            var caption = CreateTextLabel(root, "Caption", string.Empty, 13.5f, Palette.TextPrimary, TextLabelHorizontalAlign.Left, FontWeight.Medium);
            var captionRect = (RectTransform)caption.transform;
            SetInsets(captionRect, new Vector2(12f, 0f), new Vector2(-30f, 0f));

            var arrow = CreateTextLabel(root, "Arrow", "▾", 12f, Palette.TextMuted, TextLabelHorizontalAlign.Center, FontWeight.Normal);
            var arrowRect = (RectTransform)arrow.transform;
            arrowRect.anchorMin = new Vector2(1f, 0f);
            arrowRect.anchorMax = Vector2.one;
            arrowRect.pivot = new Vector2(1f, 0.5f);
            arrowRect.sizeDelta = new Vector2(24f, 0f);
            arrowRect.anchoredPosition = new Vector2(-6f, 0f);

            var dropdown = root.gameObject.AddComponent<MilestroDropdown>();
            dropdown.targetGraphic = bgImage;
            dropdown.captionText = caption;

            var colors = dropdown.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Palette.IsDark
                ? new Color(1.15f, 1.15f, 1.2f, 1f)
                : new Color(0.95f, 0.96f, 0.98f, 1f);
            colors.pressedColor = Palette.IsDark
                ? new Color(0.92f, 0.94f, 0.98f, 1f)
                : new Color(0.90f, 0.92f, 0.96f, 1f);
            colors.selectedColor = Color.white;
            colors.fadeDuration = 0.08f;
            dropdown.colors = colors;

            // Build the internal MilestroDropdownItem prototype via the public default template builder,
            // then restyle all template surfaces to match the Milthm elevated palette.
            dropdown.CreateDefaultTemplate();
            StyleDropdownTemplate(dropdown.template);

            dropdown.SetOptions(options, initialIndex);
            if (onChanged != null)
            {
                dropdown.onValueChanged.AddListener(index => onChanged(index));
            }

            root.gameObject.SetActive(true);
            return dropdown;
        }

        public MilestroScrollRect CreateScrollView(
            Transform parent,
            string name,
            out RectTransform content,
            bool horizontal = false,
            bool vertical = true)
        {
            var root = CreateRect(parent, name);
            var scrollRect = root.gameObject.AddComponent<MilestroScrollRect>();
            scrollRect.horizontal = horizontal;
            scrollRect.vertical = vertical;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.inertia = true;
            scrollRect.decelerationRate = 0.135f;
            scrollRect.smoothScroll = true;

            var viewport = CreateRect(root, "Viewport");
            SetFullStretch(viewport);
            var vpImage = viewport.gameObject.AddComponent<Image>();
            vpImage.color = Color.clear;
            vpImage.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();

            content = CreateRect(viewport, "Content");
            if (vertical && !horizontal)
            {
                content.anchorMin = new Vector2(0f, 1f);
                content.anchorMax = new Vector2(1f, 1f);
                content.pivot = new Vector2(0.5f, 1f);
            }
            else if (horizontal && !vertical)
            {
                content.anchorMin = new Vector2(0f, 0f);
                content.anchorMax = new Vector2(0f, 1f);
                content.pivot = new Vector2(0f, 0.5f);
            }
            else
            {
                content.anchorMin = new Vector2(0f, 1f);
                content.anchorMax = new Vector2(0f, 1f);
                content.pivot = new Vector2(0f, 1f);
            }
            content.sizeDelta = Vector2.zero;
            content.anchoredPosition = Vector2.zero;

            scrollRect.viewport = viewport;
            scrollRect.content = content;

            if (vertical)
            {
                var vScrollbar = CreateSleekScrollbar(root, "VerticalScrollbar", isVertical: true);
                scrollRect.verticalScrollbar = vScrollbar;
                scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
                scrollRect.verticalScrollbarSpacing = 2f;
            }

            if (horizontal)
            {
                var hScrollbar = CreateSleekScrollbar(root, "HorizontalScrollbar", isVertical: false);
                scrollRect.horizontalScrollbar = hScrollbar;
                scrollRect.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
                scrollRect.horizontalScrollbarSpacing = 2f;
            }

            return scrollRect;
        }

        public RectTransform CreateInspectorSection(Transform parent, string titleKey)
        {
            var section = CreateRect(parent, $"InspSection_{titleKey}");

            var vlg = section.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(2, 2, 2, 12);
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = section.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            CreateTextBlock(section, "SectionTitle", ShowcaseLocalization.T(titleKey), 13f, Palette.TextPrimary, false, FontWeight.SemiBold);

            var body = CreateRect(section, "SectionBody");
            var bodyLayout = body.gameObject.AddComponent<VerticalLayoutGroup>();
            bodyLayout.spacing = 10f;
            bodyLayout.childControlWidth = true;
            bodyLayout.childControlHeight = true;
            bodyLayout.childForceExpandWidth = true;
            bodyLayout.childForceExpandHeight = false;

            CreateDivider(section, topSpace: 4f);

            return body;
        }

        public Slider CreateInspectorSlider(
            Transform parent,
            string labelKey,
            float min,
            float max,
            float value,
            Func<float, string>? format,
            Action<float>? onChanged,
            bool wholeNumbers = false)
        {
            var row = CreateRect(parent, $"Slider_{labelKey}");
            var rowLe = row.gameObject.AddComponent<LayoutElement>();
            rowLe.minWidth = 0f;
            rowLe.preferredWidth = 0f;
            rowLe.flexibleWidth = 1f;
            var vlg = row.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var labelRow = CreateRect(row, "LabelRow");
            var hlg = labelRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var nameLabel = CreateTextLabel(labelRow, "Name", ShowcaseLocalization.T(labelKey), 13f, Palette.TextSecondary);
            var nameLe = nameLabel.gameObject.AddComponent<LayoutElement>();
            nameLe.flexibleWidth = 1f;

            string FormatValue(float v) => format != null ? format(v) : v.ToString("0.##");

            var clampedInitial = Mathf.Clamp(value, min, max);
            if (wholeNumbers)
            {
                clampedInitial = Mathf.Round(clampedInitial);
            }

            var valLabel = CreateTextLabel(labelRow, "Value", FormatValue(clampedInitial), 13f, Palette.AccentVivid, TextLabelHorizontalAlign.Right, FontWeight.Medium);
            var valProducer = valLabel.GetComponent<TextLabelRenderTextureProducer>();
            valProducer.widthMode = TextWidthMode.MaxContent;
            valProducer.heightMode = TextHeightMode.Auto;

            const float sliderHitHeight = 20f;
            const float trackHeight = 4f;
            const float halfTrack = trackHeight * 0.5f;
            const float thumbSize = 16f;
            const float halfThumb = thumbSize * 0.5f;

            var sliderRect = CreateRect(row, "Slider");
            var sliderLe = sliderRect.gameObject.AddComponent<LayoutElement>();
            sliderLe.minHeight = sliderHitHeight;
            sliderLe.preferredHeight = sliderHitHeight;

            var track = CreatePanel(sliderRect, "Track", Palette.Border, ShowcaseTheme.RoundedRectSprite(2, false));
            track.anchorMin = new Vector2(0f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.pivot = new Vector2(0.5f, 0.5f);
            track.sizeDelta = new Vector2(0f, trackHeight);
            track.GetComponent<Image>().raycastTarget = false;

            var fillArea = CreateRect(sliderRect, "FillArea");
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.pivot = new Vector2(0.5f, 0.5f);
            fillArea.offsetMin = new Vector2(0f, -halfTrack);
            fillArea.offsetMax = new Vector2(0f, halfTrack);
            var fill = CreatePanel(fillArea, "Fill", Palette.Accent, ShowcaseTheme.RoundedRectSprite(2, false));
            fill.sizeDelta = Vector2.zero;
            fill.GetComponent<Image>().raycastTarget = false;

            // Unity's Slider.UpdateVisuals anchors Handle vertically from 0 to 1 of HandleSlideArea.
            // Fixing HandleSlideArea's vertical height to thumbSize with Handle.sizeDelta.y = 0 keeps
            // the thumb an exact thumbSize x thumbSize square (perfect circle) at every layout height.
            var handleArea = CreateRect(sliderRect, "HandleSlideArea");
            handleArea.anchorMin = new Vector2(0f, 0.5f);
            handleArea.anchorMax = new Vector2(1f, 0.5f);
            handleArea.pivot = new Vector2(0.5f, 0.5f);
            handleArea.offsetMin = new Vector2(halfThumb, -halfThumb);
            handleArea.offsetMax = new Vector2(-halfThumb, halfThumb);

            var handle = CreateRect(handleArea, "Handle");
            handle.sizeDelta = new Vector2(thumbSize, 0f);
            var handleImg = handle.gameObject.AddComponent<Image>();
            handleImg.sprite = ShowcaseTheme.CircleSprite(32);
            handleImg.preserveAspect = true;
            handleImg.color = Palette.AccentVivid;

            var slider = sliderRect.gameObject.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = wholeNumbers;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;
            slider.SetValueWithoutNotify(clampedInitial);

            slider.onValueChanged.AddListener(v =>
            {
                valLabel.Text = FormatValue(v);
                onChanged?.Invoke(v);
            });

            return slider;
        }

        public Slider CreateSharedFontSizeSlider(
            Transform parent,
            Action<float>? onFontSizeApplied,
            out TextLabel? nameLabel)
        {
            var slider = CreateInspectorSlider(
                parent,
                "insp.fontSize",
                ShowcaseSharedState.MinFontSize,
                ShowcaseSharedState.MaxFontSize,
                ShowcaseSharedState.FontSize,
                v => $"{v:0}px",
                v =>
                {
                    var rounded = Mathf.Round(v);
                    ShowcaseSharedState.SetFontSize(rounded);
                },
                wholeNumbers: true);

            nameLabel = null;
            TextLabel? valLabel = null;
            if (slider.transform.parent != null)
            {
                var labelRow = slider.transform.parent.Find("LabelRow");
                if (labelRow != null)
                {
                    var n = labelRow.Find("Name");
                    if (n != null) nameLabel = n.GetComponent<TextLabel>();
                    var v = labelRow.Find("Value");
                    if (v != null) valLabel = v.GetComponent<TextLabel>();
                }
            }

            var binder = slider.gameObject.AddComponent<SharedFontSizeSliderBinder>();
            binder.Initialize(slider, valLabel, onFontSizeApplied);
            return slider;
        }

        private sealed class SharedFontSizeSliderBinder : MonoBehaviour
        {
            private Slider? _slider;
            private TextLabel? _valueLabel;
            private Action<float>? _onApplied;

            public void Initialize(Slider slider, TextLabel? valueLabel, Action<float>? onApplied)
            {
                _slider = slider;
                _valueLabel = valueLabel;
                _onApplied = onApplied;
                ShowcaseSharedState.OnFontSizeChanged += HandleSharedFontSizeChanged;
            }

            private void OnDestroy()
            {
                ShowcaseSharedState.OnFontSizeChanged -= HandleSharedFontSizeChanged;
            }

            private void HandleSharedFontSizeChanged(float newSize)
            {
                if (_slider != null)
                {
                    _slider.SetValueWithoutNotify(newSize);
                }

                if (_valueLabel != null)
                {
                    _valueLabel.Text = $"{newSize:0}px";
                }

                _onApplied?.Invoke(newSize);
            }
        }

        public Toggle CreateInspectorToggle(
            Transform parent,
            string labelKey,
            bool value,
            Action<bool>? onChanged)
        {
            var row = CreateRect(parent, $"Toggle_{labelKey}");
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var label = CreateTextLabel(row, "Label", ShowcaseLocalization.T(labelKey), 13f, Palette.TextSecondary);
            var labelLe = label.gameObject.AddComponent<LayoutElement>();
            labelLe.flexibleWidth = 1f;

            var switchRect = CreatePanel(
                row,
                "Switch",
                value ? Palette.AccentSoft : Palette.Stage,
                ShowcaseTheme.RoundedRectSprite(10, false));
            var switchLe = switchRect.gameObject.AddComponent<LayoutElement>();
            switchLe.minWidth = 36f;
            switchLe.preferredWidth = 36f;
            switchLe.minHeight = 20f;
            switchLe.preferredHeight = 20f;

            var switchBg = switchRect.GetComponent<Image>();
            var switchBorder = CreateBorderOverlay(switchRect, 10, value ? Palette.AccentVivid : Palette.BorderStrong);

            var knob = CreateRect(switchRect, "Knob");
            knob.anchorMin = new Vector2(0f, 0.5f);
            knob.anchorMax = new Vector2(0f, 0.5f);
            knob.pivot = new Vector2(0.5f, 0.5f);
            knob.sizeDelta = new Vector2(14f, 14f);
            knob.anchoredPosition = new Vector2(value ? 26f : 10f, 0f);
            var knobImg = knob.gameObject.AddComponent<Image>();
            knobImg.sprite = ShowcaseTheme.CircleSprite(24);
            knobImg.color = value ? Palette.AccentVivid : Palette.TextMuted;
            knobImg.raycastTarget = false;

            var toggle = switchRect.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = switchBg;
            toggle.graphic = null;
            toggle.transition = Selectable.Transition.None;
            toggle.SetIsOnWithoutNotify(value);

            void ApplySwitchVisual(bool isOn)
            {
                switchBg.color = isOn ? Palette.AccentSoft : Palette.Stage;
                switchBorder.color = isOn ? Palette.AccentVivid : Palette.BorderStrong;
                knobImg.color = isOn ? Palette.AccentVivid : Palette.TextMuted;
                knob.anchoredPosition = new Vector2(isOn ? 26f : 10f, 0f);
            }

            toggle.onValueChanged.AddListener(isOn =>
            {
                ApplySwitchVisual(isOn);
                onChanged?.Invoke(isOn);
            });

            return toggle;
        }

        public RectTransform CreateInspectorChipRow(
            Transform parent,
            (string label, Action onClick, bool active)[] chips)
        {
            var row = CreateRect(parent, "ChipRow");
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 5f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = false;

            if (chips != null)
            {
                for (var i = 0; i < chips.Length; ++i)
                {
                    var chip = chips[i];
                    var btn = CreateButton(row, $"Chip_{i}", chip.label, chip.onClick, chip.active, fontSize: 12.5f);
                    if (btn.TryGetComponent<HorizontalLayoutGroup>(out var btnHlg))
                    {
                        btnHlg.padding = new RectOffset(8, 8, 4, 4);
                    }

                    var le = btn.GetComponent<LayoutElement>();
                    if (le != null)
                    {
                        le.minHeight = 28f;
                        le.preferredHeight = 28f;
                    }
                }
            }

            return row;
        }

        private void StyleDropdownTemplate(RectTransform? template)
        {
            if (template == null)
            {
                return;
            }

            if (template.TryGetComponent<Image>(out var templateBg))
            {
                templateBg.sprite = ShowcaseTheme.RoundedRectSprite(10, false);
                templateBg.type = Image.Type.Sliced;
                templateBg.color = Palette.Elevated;
            }
            CreateBorderOverlay(template, 10, Palette.BorderStrong);

            var scrollRect = template.GetComponentInChildren<ScrollRect>(true);
            if (scrollRect != null)
            {
                scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
                if (scrollRect.viewport != null && scrollRect.viewport.TryGetComponent<Image>(out var vpImg))
                {
                    vpImg.color = Color.clear;
                }

                if (scrollRect.verticalScrollbar != null)
                {
                    var sb = scrollRect.verticalScrollbar;
                    if (sb.TryGetComponent<Image>(out var sbBg))
                    {
                        sbBg.color = Palette.ScrollTrack;
                    }

                    if (sb.handleRect != null && sb.handleRect.TryGetComponent<Image>(out var handleImg))
                    {
                        handleImg.sprite = ShowcaseTheme.RoundedRectSprite(4, false);
                        handleImg.type = Image.Type.Sliced;
                        handleImg.color = Palette.ScrollThumb;
                    }
                }
            }

            var labels = template.GetComponentsInChildren<TextLabel>(true);
            foreach (var lbl in labels)
            {
                var isCheckmark = string.Equals(lbl.gameObject.name, "Checkmark", StringComparison.Ordinal);
                lbl.Configure(
                    isCheckmark ? "✓" : string.Empty,
                    13.5f,
                    isCheckmark ? TextLabelHorizontalAlign.Center : TextLabelHorizontalAlign.Left,
                    isCheckmark ? Palette.AccentVivid : Palette.TextPrimary);
            }
        }

        private Scrollbar CreateSleekScrollbar(Transform parent, string name, bool isVertical)
        {
            var sbRect = CreatePanel(parent, name, Palette.ScrollTrack, ShowcaseTheme.RoundedRectSprite(3, false));
            if (isVertical)
            {
                sbRect.anchorMin = new Vector2(1f, 0f);
                sbRect.anchorMax = new Vector2(1f, 1f);
                sbRect.pivot = new Vector2(1f, 0.5f);
                sbRect.sizeDelta = new Vector2(6f, -8f);
                sbRect.anchoredPosition = new Vector2(-3f, 0f);
            }
            else
            {
                sbRect.anchorMin = new Vector2(0f, 0f);
                sbRect.anchorMax = new Vector2(1f, 0f);
                sbRect.pivot = new Vector2(0.5f, 0f);
                sbRect.sizeDelta = new Vector2(-8f, 6f);
                sbRect.anchoredPosition = new Vector2(0f, 3f);
            }

            var slidingArea = CreateRect(sbRect, "SlidingArea");
            SetFullStretch(slidingArea);

            var handle = CreatePanel(slidingArea, "Handle", Palette.ScrollThumb, ShowcaseTheme.RoundedRectSprite(3, false));
            handle.sizeDelta = Vector2.zero;
            handle.anchoredPosition = Vector2.zero;

            var scrollbar = sbRect.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handle.GetComponent<Image>();
            scrollbar.direction = isVertical ? Scrollbar.Direction.BottomToTop : Scrollbar.Direction.LeftToRight;
            scrollbar.size = 1f;
            return scrollbar;
        }

        private static RectTransform CreateRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent != null ? parent.gameObject.layer : 0;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.localScale = Vector3.one;
            return rect;
        }

        public static void SetFullStretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public static void SetInsets(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }
    }
}
