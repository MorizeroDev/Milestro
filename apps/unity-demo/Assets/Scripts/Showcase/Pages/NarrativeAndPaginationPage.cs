#nullable enable
using System;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Events;
using Milestro.Model;
using Milestro.RichTextParser;
using UnityEngine;
using UnityEngine.UI;

namespace Milestro.Demo.Showcase.Pages
{
    public sealed class NarrativeAndPaginationPage : ShowcasePageBase
    {
        private enum FlowDemoMode
        {
            PaginatedBook,
            LinkedTwoColumn
        }

        private const float DialogueViewportMinHeight = 152f;
        private const float BookViewportHeight = 236f;
        private const float LinkedColumnHeight = 236f;

        public override string PageId => "narrative";
        public override string NavTitleKey => "nav.narrative";
        public override string InspectorTag => "Narrative & Flow";

        private ShowcaseUIFactory? m_ui;
        private TextBlock? m_headerTitle;
        private TextBlock? m_headerLead;

        // Card 1: Typewriter & Timeline Studio
        private TextBlock? m_typewriterCardTitle;
        private Button? m_playButton;
        private TextLabel? m_playButtonLabel;
        private Button? m_pauseResumeButton;
        private TextLabel? m_pauseResumeButtonLabel;
        private Button? m_skipButton;
        private TextLabel? m_skipButtonLabel;
        private TextBlock? m_timelineStatusBlock;
        private TextBlock? m_dialogueBlock;
        private TextBlockRenderTextureProducer? m_dialogueProducer;
        private TextBlockTypewriter? m_typewriter;

        // Card 2: Pagination & Linked Flow
        private TextBlock? m_flowCardTitle;
        private Button? m_bookModeButton;
        private TextLabel? m_bookModeLabel;
        private Button? m_linkedModeButton;
        private TextLabel? m_linkedModeLabel;

        private RectTransform? m_bookViewRoot;
        private TextBlock? m_paginatedBlock;
        private TextBlockRenderTextureProducer? m_paginatedProducer;
        private Button? m_prevPageButton;
        private TextLabel? m_prevPageButtonLabel;
        private Button? m_nextPageButton;
        private TextLabel? m_nextPageButtonLabel;
        private TextLabel? m_pageIndicatorLabel;
        private TextLabel? m_pageSliceTelemetryLabel;

        private RectTransform? m_linkedViewRoot;
        private TextLabel? m_col1HeaderLabel;
        private TextLabel? m_col2HeaderLabel;
        private TextBlock? m_linkedCol1Block;
        private TextBlockRenderTextureProducer? m_linkedCol1Producer;
        private TextBlock? m_linkedCol2Block;
        private TextBlockRenderTextureProducer? m_linkedCol2Producer;
        private TextLabel? m_linkedTelemetryLabel;

        // Inspector controls
        private TextBlock? m_inspTypewriterSectionTitle;
        private TextLabel? m_inspCpsLabel;
        private TextLabel? m_inspFadeGraphemesLabel;
        private TextLabel? m_inspFadeOffsetYLabel;
        private TextLabel? m_inspPunctPausesLabel;
        private TextBlock? m_inspPaginationSectionTitle;
        private TextLabel? m_inspFlowFontSizeLabel;

        // State
        private float m_cps = 34f;
        private float m_fadeGraphemes = 3.5f;
        private float m_fadeOffsetY = 4f;
        private bool m_punctuationPauses = true;
        private float m_flowFontSize = ShowcaseSharedState.FontSize;
        private FlowDemoMode m_flowMode = FlowDemoMode.PaginatedBook;

        private string m_lastFiredEventText = "—";
        private int m_firedEventCount;
        private int m_observedPageIndex = -1;
        private int m_observedPageCount = -1;
        private int m_observedCol1Chars = -1;
        private int m_observedCol2Chars = -1;

        public override void Build(RectTransform parent, ShowcaseUIFactory ui)
        {
            m_ui = ui;
            m_flowFontSize = ShowcaseSharedState.FontSize;
            var root = CreatePageRoot(parent);

            ui.CreatePageHeader(
                root,
                null,
                "page.narrative.title",
                "page.narrative.lead",
                out m_headerTitle,
                out m_headerLead);

            BuildTypewriterCard(root, ui);
            ui.CreateDivider(root);
            BuildPaginationAndLinkedCard(root, ui);

            var tracker = root.gameObject.AddComponent<NarrativeTelemetryDriver>();
            tracker.OnTick = TickLiveTelemetry;
        }

        private void BuildTypewriterCard(RectTransform root, ShowcaseUIFactory ui)
        {
            ui.CreateCard(
                root,
                "card.narrative.typewriter",
                null,
                out var body,
                out m_typewriterCardTitle);

            // Transport bar
            var transportRow = CreateHorizontalRow(body, "TransportRow", spacing: 8f);

            m_playButton = ui.CreateButton(
                transportRow,
                "Btn_PlayReplay",
                ShowcaseLocalization.T("btn.narrative.play"),
                PlayDialogue,
                activeStyle: true);
            m_playButtonLabel = m_playButton.GetComponentInChildren<TextLabel>(true);

            m_pauseResumeButton = ui.CreateButton(
                transportRow,
                "Btn_PauseResume",
                ShowcaseLocalization.T("btn.narrative.pause"),
                TogglePauseResume,
                activeStyle: false);
            m_pauseResumeButtonLabel = m_pauseResumeButton.GetComponentInChildren<TextLabel>(true);

            m_skipButton = ui.CreateButton(
                transportRow,
                "Btn_Skip",
                ShowcaseLocalization.T("btn.narrative.skip"),
                SkipDialogue,
                activeStyle: false);
            m_skipButtonLabel = m_skipButton.GetComponentInChildren<TextLabel>(true);

            // Dialogue Stage Surface
            var dialogueSurface = ui.CreatePanel(
                body,
                "DialogueSurface",
                ui.Palette.Card,
                ShowcaseTheme.RoundedRectSprite(10, false));
            ui.CreateBorderOverlay(dialogueSurface, 10, ui.Palette.Border);

            var surfaceLayout = dialogueSurface.gameObject.AddComponent<VerticalLayoutGroup>();
            surfaceLayout.padding = new RectOffset(20, 20, 16, 18);
            surfaceLayout.spacing = 8f;
            surfaceLayout.childControlWidth = true;
            surfaceLayout.childControlHeight = true;
            surfaceLayout.childForceExpandWidth = true;
            surfaceLayout.childForceExpandHeight = false;

            var surfaceLe = dialogueSurface.gameObject.AddComponent<LayoutElement>();
            surfaceLe.minHeight = DialogueViewportMinHeight;

            var surfaceFitter = dialogueSurface.gameObject.AddComponent<ContentSizeFitter>();
            surfaceFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            m_dialogueBlock = ui.CreateTextBlock(
                dialogueSurface,
                "NarrativeDialogueBlock",
                BuildTypewriterDialogueXml(ui.Palette),
                m_flowFontSize,
                ui.Palette.TextPrimary,
                richText: true,
                weight: FontWeight.Normal);

            m_dialogueProducer = m_dialogueBlock.GetComponent<TextBlockRenderTextureProducer>();
            m_dialogueProducer.richTextParserId = XmlRichTextParser.Id;
            m_dialogueProducer.textStyle.lineHeight = 1.72f;
            m_dialogueProducer.paragraphStyle.paragraphSpacing = 10f;
            m_dialogueProducer.paragraphStyle.textAutospace = TextAutospace.Normal;

            m_timelineStatusBlock = ui.CreateTextBlock(
                body,
                "TimelineStatusText",
                "Ready",
                13f,
                ui.Palette.TextMuted,
                richText: false,
                weight: FontWeight.Normal);

            m_typewriter = m_dialogueBlock.gameObject.AddComponent<TextBlockTypewriter>();
            m_typewriter.playOnEnable = false;
            m_typewriter.useUnscaledTime = true;
            m_typewriter.charactersPerSecond = m_cps;
            m_typewriter.fadeGraphemes = m_fadeGraphemes;
            m_typewriter.fadeOffsetY = m_fadeOffsetY;
            m_typewriter.enablePunctuationPauses = m_punctuationPauses;
            m_typewriter.onEvent.AddListener(HandleTimelineEvent);
            m_typewriter.onCompleted.AddListener(HandleDialogueCompleted);

            RefreshTypewriterControlsAndStatus();
        }

        private void BuildPaginationAndLinkedCard(RectTransform root, ShowcaseUIFactory ui)
        {
            ui.CreateCard(
                root,
                "card.narrative.flow",
                null,
                out var body,
                out m_flowCardTitle);

            var modeRow = CreateHorizontalRow(body, "FlowModeSwitchRow", spacing: 8f);

            m_bookModeButton = ui.CreateButton(
                modeRow,
                "Chip_PaginatedBook",
                ShowcaseLocalization.T("tab.narrative.book"),
                () => SetFlowMode(FlowDemoMode.PaginatedBook),
                activeStyle: m_flowMode == FlowDemoMode.PaginatedBook);
            m_bookModeLabel = m_bookModeButton.GetComponentInChildren<TextLabel>(true);

            m_linkedModeButton = ui.CreateButton(
                modeRow,
                "Chip_LinkedFlow",
                ShowcaseLocalization.T("tab.narrative.linked"),
                () => SetFlowMode(FlowDemoMode.LinkedTwoColumn),
                activeStyle: m_flowMode == FlowDemoMode.LinkedTwoColumn);
            m_linkedModeLabel = m_linkedModeButton.GetComponentInChildren<TextLabel>(true);

            BuildPaginatedBookView(body, ui);
            BuildLinkedTwoColumnView(body, ui);

            SetFlowMode(m_flowMode);
        }

        private void BuildPaginatedBookView(RectTransform parent, ShowcaseUIFactory ui)
        {
            var viewGo = new GameObject("PaginatedBookView", typeof(RectTransform));
            viewGo.layer = parent.gameObject.layer;
            m_bookViewRoot = (RectTransform)viewGo.transform;
            m_bookViewRoot.SetParent(parent, false);

            var vlg = viewGo.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var viewport = ui.CreatePanel(
                m_bookViewRoot,
                "BookPageViewport",
                ui.Palette.Card,
                ShowcaseTheme.RoundedRectSprite(10, false));
            ui.CreateBorderOverlay(viewport, 10, ui.Palette.Border);

            var vpLe = viewport.gameObject.AddComponent<LayoutElement>();
            vpLe.minHeight = BookViewportHeight;
            vpLe.preferredHeight = BookViewportHeight;
            vpLe.flexibleWidth = 1f;

            m_paginatedBlock = CreateFixedViewportTextBlock(
                viewport,
                "PaginatedTextBlock",
                BuildPaginatedBookXml(ui.Palette),
                m_flowFontSize,
                ui.Palette.TextPrimary,
                TextOverflow.Page,
                out m_paginatedProducer);

            m_paginatedBlock.onPageChanged.AddListener(HandleBookPageChanged);

            // Navigation Bar: <- Prev | Page X / Y | UTF-16 slice | Next ->
            var navBar = CreateHorizontalRow(m_bookViewRoot, "BookNavBar", spacing: 10f);

            m_prevPageButton = ui.CreateButton(
                navBar,
                "Btn_PrevPage",
                ShowcaseLocalization.T("btn.narrative.prev"),
                () =>
                {
                    if (m_paginatedBlock != null)
                    {
                        m_paginatedBlock.PreviousPage();
                        RefreshPaginationTelemetry(force: true);
                    }
                });
            m_prevPageButtonLabel = m_prevPageButton.GetComponentInChildren<TextLabel>(true);

            m_pageIndicatorLabel = ui.CreateTextLabel(
                navBar,
                "PageIndicatorText",
                "Page 1 / 1",
                13f,
                ui.Palette.TextSecondary,
                TextLabelHorizontalAlign.Left,
                FontWeight.Medium);
            var pageIndProd = m_pageIndicatorLabel.GetComponent<TextLabelRenderTextureProducer>();
            pageIndProd.widthMode = TextWidthMode.MaxContent;
            pageIndProd.heightMode = TextHeightMode.Auto;

            CreateSpacer(navBar);

            m_pageSliceTelemetryLabel = ui.CreateTextLabel(
                navBar,
                "PageSliceText",
                "UTF-16 [0..0]",
                12.5f,
                ui.Palette.TextMuted,
                TextLabelHorizontalAlign.Right,
                FontWeight.Normal);
            var sliceProd = m_pageSliceTelemetryLabel.GetComponent<TextLabelRenderTextureProducer>();
            sliceProd.widthMode = TextWidthMode.MaxContent;
            sliceProd.heightMode = TextHeightMode.Auto;

            m_nextPageButton = ui.CreateButton(
                navBar,
                "Btn_NextPage",
                ShowcaseLocalization.T("btn.narrative.next"),
                () =>
                {
                    if (m_paginatedBlock != null)
                    {
                        m_paginatedBlock.NextPage();
                        RefreshPaginationTelemetry(force: true);
                    }
                });
            m_nextPageButtonLabel = m_nextPageButton.GetComponentInChildren<TextLabel>(true);
        }

        private void BuildLinkedTwoColumnView(RectTransform parent, ShowcaseUIFactory ui)
        {
            var viewGo = new GameObject("LinkedTwoColumnView", typeof(RectTransform));
            viewGo.layer = parent.gameObject.layer;
            m_linkedViewRoot = (RectTransform)viewGo.transform;
            m_linkedViewRoot.SetParent(parent, false);

            var vlg = viewGo.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var columnsRow = new GameObject("ColumnsRow", typeof(RectTransform));
            columnsRow.layer = viewGo.layer;
            var columnsRect = (RectTransform)columnsRow.transform;
            columnsRect.SetParent(m_linkedViewRoot, false);

            var hlg = columnsRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 14f;
            hlg.childAlignment = TextAnchor.UpperLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = false;

            // Column 1 (TextOverflow.Linked)
            var col1Card = CreateLinkedColumnFrame(
                columnsRect,
                ui,
                "Column1Frame",
                ShowcaseLocalization.T("label.narrative.col1"),
                ui.Palette.BorderStrong,
                out var col1Viewport,
                out m_col1HeaderLabel);

            _ = col1Card;

            m_linkedCol1Block = CreateFixedViewportTextBlock(
                col1Viewport,
                "LinkedColumn1Block",
                BuildMagazineLinkedXml(ui.Palette),
                m_flowFontSize,
                ui.Palette.TextPrimary,
                TextOverflow.Linked,
                out m_linkedCol1Producer);

            // Column 2 (Linked overflow target, TextOverflow.Ellipsis)
            var col2Card = CreateLinkedColumnFrame(
                columnsRect,
                ui,
                "Column2Frame",
                ShowcaseLocalization.T("label.narrative.col2"),
                ui.Palette.Border,
                out var col2Viewport,
                out m_col2HeaderLabel);

            _ = col2Card;

            m_linkedCol2Block = CreateFixedViewportTextBlock(
                col2Viewport,
                "LinkedColumn2Block",
                string.Empty,
                m_flowFontSize,
                ui.Palette.TextPrimary,
                TextOverflow.Ellipsis,
                out m_linkedCol2Producer);

            m_linkedCol1Block.linkedTextBlock = m_linkedCol2Block;
            m_linkedCol1Block.SynchronizeLinkedFlow();

            var footerRow = CreateHorizontalRow(m_linkedViewRoot, "LinkedFlowTelemetryRow", spacing: 8f);
            m_linkedTelemetryLabel = ui.CreateTextLabel(
                footerRow,
                "LinkedFlowTelemetryText",
                "Column 1 → Column 2",
                12.5f,
                ui.Palette.TextMuted,
                TextLabelHorizontalAlign.Left,
                FontWeight.Normal);
            var linkedProd = m_linkedTelemetryLabel.GetComponent<TextLabelRenderTextureProducer>();
            linkedProd.widthMode = TextWidthMode.MaxContent;
            linkedProd.heightMode = TextHeightMode.Auto;
        }

        public override void BuildInspector(RectTransform inspectorContainer, ShowcaseUIFactory ui)
        {
            m_ui = ui;

            // Section 1: Shared Typography
            var flowSection = ui.CreateInspectorSection(inspectorContainer, "insp.typo");
            m_inspPaginationSectionTitle = FindSectionTitle(flowSection);

            ui.CreateSharedFontSizeSlider(
                flowSection,
                v =>
                {
                    m_flowFontSize = Mathf.Round(v);
                    ApplyFlowFontSize(m_flowFontSize);
                },
                out m_inspFlowFontSizeLabel);

            // Section 2: Typewriter Timeline
            var twBody = ui.CreateInspectorSection(inspectorContainer, "insp.narrative.typewriter");
            m_inspTypewriterSectionTitle = FindSectionTitle(twBody);

            var cpsSlider = ui.CreateInspectorSlider(
                twBody,
                "insp.narrative.cps",
                10f,
                90f,
                m_cps,
                v => $"{v:0} cps",
                v =>
                {
                    m_cps = Mathf.Round(v);
                    if (m_typewriter != null)
                    {
                        m_typewriter.charactersPerSecond = m_cps;
                        if (m_typewriter.IsCompleted)
                        {
                            PlayDialogue();
                            return;
                        }
                    }
                    RefreshTypewriterControlsAndStatus();
                });
            m_inspCpsLabel = FindSliderNameLabel(cpsSlider);

            var fadeSlider = ui.CreateInspectorSlider(
                twBody,
                "insp.narrative.fadeGraphemes",
                0f,
                8f,
                m_fadeGraphemes,
                v => v.ToString("0.0"),
                v =>
                {
                    m_fadeGraphemes = v;
                    if (m_typewriter != null)
                    {
                        m_typewriter.fadeGraphemes = m_fadeGraphemes;
                        if (m_typewriter.IsCompleted)
                        {
                            PlayDialogue();
                        }
                    }
                });
            m_inspFadeGraphemesLabel = FindSliderNameLabel(fadeSlider);

            var driftSlider = ui.CreateInspectorSlider(
                twBody,
                "insp.narrative.fadeOffsetY",
                -12f,
                12f,
                m_fadeOffsetY,
                v => $"{v:+0.0;-0.0;0}px",
                v =>
                {
                    m_fadeOffsetY = v;
                    if (m_typewriter != null)
                    {
                        m_typewriter.fadeOffsetY = m_fadeOffsetY;
                        if (m_typewriter.IsCompleted)
                        {
                            PlayDialogue();
                        }
                    }
                });
            m_inspFadeOffsetYLabel = FindSliderNameLabel(driftSlider);

            var punctToggle = ui.CreateInspectorToggle(
                twBody,
                "insp.narrative.punctPauses",
                m_punctuationPauses,
                isOn =>
                {
                    m_punctuationPauses = isOn;
                    if (m_typewriter != null)
                    {
                        m_typewriter.enablePunctuationPauses = m_punctuationPauses;
                    }
                });
            m_inspPunctPausesLabel = FindToggleNameLabel(punctToggle);
        }

        public override void OnShown()
        {
            base.OnShown();
            PlayDialogue();
            if (m_linkedCol1Block != null)
            {
                m_linkedCol1Block.SynchronizeLinkedFlow();
            }
            RefreshPaginationTelemetry(force: true);
            RefreshLinkedTelemetry(force: true);
        }

        public override void OnHidden()
        {
            if (m_typewriter != null && m_typewriter.IsPlaying)
            {
                m_typewriter.Pause();
            }
            base.OnHidden();
        }

        public override void RefreshLocalization()
        {
            if (m_headerTitle != null) m_headerTitle.Text = ShowcaseLocalization.T("page.narrative.title");
            if (m_headerLead != null) m_headerLead.Text = ShowcaseLocalization.T("page.narrative.lead");
            if (m_typewriterCardTitle != null) m_typewriterCardTitle.Text = ShowcaseLocalization.T("card.narrative.typewriter");
            if (m_playButtonLabel != null) m_playButtonLabel.Text = ShowcaseLocalization.T("btn.narrative.play");
            if (m_skipButtonLabel != null) m_skipButtonLabel.Text = ShowcaseLocalization.T("btn.narrative.skip");
            if (m_flowCardTitle != null) m_flowCardTitle.Text = ShowcaseLocalization.T("card.narrative.flow");
            if (m_bookModeLabel != null) m_bookModeLabel.Text = ShowcaseLocalization.T("tab.narrative.book");
            if (m_linkedModeLabel != null) m_linkedModeLabel.Text = ShowcaseLocalization.T("tab.narrative.linked");
            if (m_prevPageButtonLabel != null) m_prevPageButtonLabel.Text = ShowcaseLocalization.T("btn.narrative.prev");
            if (m_nextPageButtonLabel != null) m_nextPageButtonLabel.Text = ShowcaseLocalization.T("btn.narrative.next");
            if (m_col1HeaderLabel != null) m_col1HeaderLabel.Text = ShowcaseLocalization.T("label.narrative.col1");
            if (m_col2HeaderLabel != null) m_col2HeaderLabel.Text = ShowcaseLocalization.T("label.narrative.col2");

            if (m_inspTypewriterSectionTitle != null) m_inspTypewriterSectionTitle.Text = ShowcaseLocalization.T("insp.narrative.typewriter");
            if (m_inspCpsLabel != null) m_inspCpsLabel.Text = ShowcaseLocalization.T("insp.narrative.cps");
            if (m_inspFadeGraphemesLabel != null) m_inspFadeGraphemesLabel.Text = ShowcaseLocalization.T("insp.narrative.fadeGraphemes");
            if (m_inspFadeOffsetYLabel != null) m_inspFadeOffsetYLabel.Text = ShowcaseLocalization.T("insp.narrative.fadeOffsetY");
            if (m_inspPunctPausesLabel != null) m_inspPunctPausesLabel.Text = ShowcaseLocalization.T("insp.narrative.punctPauses");
            if (m_inspPaginationSectionTitle != null) m_inspPaginationSectionTitle.Text = ShowcaseLocalization.T("insp.typo");
            if (m_inspFlowFontSizeLabel != null) m_inspFlowFontSizeLabel.Text = ShowcaseLocalization.T("insp.fontSize");

            var locale = ShowcaseLocalization.CurrentLocale;
            if (m_dialogueProducer != null) m_dialogueProducer.textStyle.locale = locale;
            if (m_paginatedProducer != null) m_paginatedProducer.textStyle.locale = locale;
            if (m_linkedCol1Producer != null) m_linkedCol1Producer.textStyle.locale = locale;
            if (m_linkedCol2Producer != null) m_linkedCol2Producer.textStyle.locale = locale;

            RefreshTypewriterControlsAndStatus();
            RefreshPaginationTelemetry(force: true);
            RefreshLinkedTelemetry(force: true);
        }

        private void PlayDialogue()
        {
            if (m_typewriter == null)
            {
                return;
            }

            m_lastFiredEventText = "—";
            m_firedEventCount = 0;
            m_typewriter.charactersPerSecond = m_cps;
            m_typewriter.fadeGraphemes = m_fadeGraphemes;
            m_typewriter.fadeOffsetY = m_fadeOffsetY;
            m_typewriter.enablePunctuationPauses = m_punctuationPauses;
            m_typewriter.Play();
            RefreshTypewriterControlsAndStatus();
        }

        private void TogglePauseResume()
        {
            if (m_typewriter == null)
            {
                return;
            }

            if (m_typewriter.IsCompleted)
            {
                PlayDialogue();
                return;
            }

            if (m_typewriter.IsPlaying)
            {
                m_typewriter.Pause();
            }
            else
            {
                m_typewriter.Resume();
            }

            RefreshTypewriterControlsAndStatus();
        }

        private void SkipDialogue()
        {
            if (m_typewriter == null)
            {
                return;
            }

            m_typewriter.SkipToEnd(fireRemainingEvents: true);
            RefreshTypewriterControlsAndStatus();
        }

        private void HandleTimelineEvent(string id, string arg)
        {
            m_firedEventCount++;
            m_lastFiredEventText = string.IsNullOrEmpty(arg)
                ? $"{id}"
                : $"{id}=\"{arg}\"";
            RefreshTypewriterControlsAndStatus();
        }

        private void HandleDialogueCompleted()
        {
            RefreshTypewriterControlsAndStatus();
        }

        private void HandleBookPageChanged(PageChangedEventArgs args)
        {
            m_observedPageIndex = args.CurrentPage;
            m_observedPageCount = args.PageCount;
            UpdatePageNavigationVisuals(args.CurrentPage, args.PageCount);
        }

        private void SetFlowMode(FlowDemoMode mode)
        {
            m_flowMode = mode;

            if (m_ui != null)
            {
                if (m_bookModeButton != null)
                {
                    m_ui.SetButtonActiveStyle(m_bookModeButton, mode == FlowDemoMode.PaginatedBook);
                }
                if (m_linkedModeButton != null)
                {
                    m_ui.SetButtonActiveStyle(m_linkedModeButton, mode == FlowDemoMode.LinkedTwoColumn);
                }
            }

            if (m_bookViewRoot != null)
            {
                m_bookViewRoot.gameObject.SetActive(mode == FlowDemoMode.PaginatedBook);
            }

            if (m_linkedViewRoot != null)
            {
                m_linkedViewRoot.gameObject.SetActive(mode == FlowDemoMode.LinkedTwoColumn);
            }

            if (mode == FlowDemoMode.PaginatedBook)
            {
                RefreshPaginationTelemetry(force: true);
            }
            else
            {
                if (m_linkedCol1Block != null)
                {
                    m_linkedCol1Block.SynchronizeLinkedFlow();
                }
                RefreshLinkedTelemetry(force: true);
            }
        }

        private void ApplyFlowFontSize(float size)
        {
            if (m_dialogueProducer != null)
            {
                m_dialogueProducer.textStyle.size = size;
            }

            if (m_paginatedProducer != null)
            {
                m_paginatedProducer.textStyle.size = size;
            }

            if (m_linkedCol1Producer != null)
            {
                m_linkedCol1Producer.textStyle.size = size;
            }

            if (m_linkedCol2Producer != null)
            {
                m_linkedCol2Producer.textStyle.size = size;
            }

            if (m_linkedCol1Block != null && m_linkedCol1Block.isActiveAndEnabled)
            {
                m_linkedCol1Block.SynchronizeLinkedFlow();
            }

            RefreshPaginationTelemetry(force: true);
            RefreshLinkedTelemetry(force: true);
        }

        private void TickLiveTelemetry()
        {
            if (m_typewriter != null && m_typewriter.IsPlaying)
            {
                RefreshTypewriterControlsAndStatus();
            }

            if (m_flowMode == FlowDemoMode.PaginatedBook)
            {
                RefreshPaginationTelemetry(force: false);
            }
            else
            {
                RefreshLinkedTelemetry(force: false);
            }
        }

        private void RefreshTypewriterControlsAndStatus()
        {
            if (m_typewriter == null || m_dialogueBlock == null)
            {
                return;
            }

            if (m_pauseResumeButtonLabel != null)
            {
                var showResume = !m_typewriter.IsPlaying && !m_typewriter.IsCompleted;
                m_pauseResumeButtonLabel.Text = ShowcaseLocalization.T(
                    showResume ? "btn.narrative.resume" : "btn.narrative.pause");
            }

            if (m_ui != null && m_pauseResumeButton != null)
            {
                m_ui.SetButtonActiveStyle(m_pauseResumeButton, !m_typewriter.IsPlaying && !m_typewriter.IsCompleted);
            }

            if (m_timelineStatusBlock != null)
            {
                var total = Mathf.Max(0, m_dialogueBlock.TotalGraphemeCount);
                var revealed = Mathf.Clamp(Mathf.FloorToInt(m_typewriter.RevealedGraphemes + 0.001f), 0, total);
                string stateTag;
                if (m_typewriter.IsCompleted)
                {
                    stateTag = "Done";
                }
                else if (!m_typewriter.IsPlaying)
                {
                    stateTag = "Paused";
                }
                else if (m_typewriter.RemainingWaitSeconds > 0.02f)
                {
                    stateTag = $"Wait {m_typewriter.RemainingWaitSeconds:0.00}s";
                }
                else
                {
                    stateTag = $"{m_typewriter.CurrentSpeedMultiplier:0.##}x";
                }

                m_timelineStatusBlock.Text =
                    $"Graphemes {revealed}/{total} · {stateTag} · onEvent({m_firedEventCount}): {m_lastFiredEventText}";
            }
        }

        private void RefreshPaginationTelemetry(bool force)
        {
            if (m_paginatedBlock == null || !m_paginatedBlock.isActiveAndEnabled)
            {
                return;
            }

            var count = m_paginatedBlock.pageCount;
            var cur = m_paginatedBlock.currentPage;
            if (!force && cur == m_observedPageIndex && count == m_observedPageCount)
            {
                return;
            }

            m_observedPageIndex = cur;
            m_observedPageCount = count;
            UpdatePageNavigationVisuals(cur, count);
        }

        private void UpdatePageNavigationVisuals(int currentPage, int pageCount)
        {
            var safeCount = Mathf.Max(1, pageCount);
            var safeIndex = Mathf.Clamp(currentPage, 0, safeCount - 1);

            if (m_pageIndicatorLabel != null)
            {
                m_pageIndicatorLabel.Text = ShowcaseLocalization.T(
                    "label.narrative.pageIndicator",
                    ("cur", safeIndex + 1),
                    ("max", safeCount));
            }

            if (m_prevPageButton != null)
            {
                m_prevPageButton.interactable = safeIndex > 0;
            }

            if (m_nextPageButton != null)
            {
                m_nextPageButton.interactable = safeIndex + 1 < safeCount;
            }

            if (m_pageSliceTelemetryLabel != null && m_paginatedBlock != null)
            {
                var pages = m_paginatedBlock.pages;
                if (safeIndex < pages.Count)
                {
                    var info = pages[safeIndex];
                    m_pageSliceTelemetryLabel.Text =
                        $"UTF-16 [{info.StartUtf16}..{info.EndUtf16}] · {m_flowFontSize:0}px";
                }
            }
        }

        private void RefreshLinkedTelemetry(bool force)
        {
            if (m_linkedCol1Block == null || m_linkedCol2Block == null ||
                !m_linkedCol1Block.isActiveAndEnabled)
            {
                return;
            }

            var col1Len = m_linkedCol1Block.GetActivePagePlainText().Length;
            var col2Len = m_linkedCol2Block.GetActivePagePlainText().Length;
            if (!force && col1Len == m_observedCol1Chars && col2Len == m_observedCol2Chars)
            {
                return;
            }

            m_observedCol1Chars = col1Len;
            m_observedCol2Chars = col2Len;

            if (m_linkedTelemetryLabel != null)
            {
                m_linkedTelemetryLabel.Text =
                    $"Column 1: {col1Len} chars  →  Column 2: {col2Len} chars  ({m_flowFontSize:0}px live reflow)";
            }
        }

        private static TextBlock CreateFixedViewportTextBlock(
            RectTransform viewportParent,
            string name,
            string xmlContent,
            float fontSize,
            Color textColor,
            TextOverflow overflowMode,
            out TextBlockRenderTextureProducer producer)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = viewportParent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(viewportParent, false);
            ShowcaseUIFactory.SetInsets(rect, new Vector2(18f, 14f), new Vector2(-18f, -14f));
            go.SetActive(false);

            producer = go.AddComponent<TextBlockRenderTextureProducer>();
            producer.content = xmlContent;
            producer.richTextParserId = XmlRichTextParser.Id;
            producer.enableAutoFontSize = false;
            producer.wrapMode = TextBlockWrapMode.Wrap;
            producer.textOverflow = overflowMode;
            producer.textStyle.size = fontSize;
            producer.textStyle.textColor = textColor;
            producer.textStyle.lineHeight = 1.62f;
            producer.textStyle.locale = ShowcaseLocalization.CurrentLocale;
            producer.paragraphStyle.paragraphSpacing = 10f;
            producer.paragraphStyle.textAutospace = TextAutospace.Normal;

            var block = go.AddComponent<TextBlock>();
            block.raycastTarget = true;

            go.SetActive(true);
            return block;
        }

        private static RectTransform CreateLinkedColumnFrame(
            Transform parent,
            ShowcaseUIFactory ui,
            string name,
            string headerText,
            Color borderColor,
            out RectTransform viewport,
            out TextLabel headerLabel)
        {
            var colGo = new GameObject(name, typeof(RectTransform));
            colGo.layer = parent.gameObject.layer;
            var colRect = (RectTransform)colGo.transform;
            colRect.SetParent(parent, false);

            var colLe = colGo.AddComponent<LayoutElement>();
            colLe.flexibleWidth = 1f;

            var vlg = colGo.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            headerLabel = ui.CreateTextLabel(
                colRect,
                "ColumnHeader",
                headerText,
                13f,
                ui.Palette.Accent,
                TextLabelHorizontalAlign.Left,
                FontWeight.SemiBold);

            viewport = ui.CreatePanel(
                colRect,
                "ColumnViewport",
                ui.Palette.Card,
                ShowcaseTheme.RoundedRectSprite(10, false));
            ui.CreateBorderOverlay(viewport, 10, borderColor);

            var vpLe = viewport.gameObject.AddComponent<LayoutElement>();
            vpLe.minHeight = LinkedColumnHeight;
            vpLe.preferredHeight = LinkedColumnHeight;
            vpLe.flexibleWidth = 1f;

            return colRect;
        }

        private static string BuildTypewriterDialogueXml(ShowcaseThemePalette palette)
        {
            var accentHex = "#" + ColorUtility.ToHtmlStringRGB(palette.AccentVivid);
            var mutedHex = "#" + ColorUtility.ToHtmlStringRGB(palette.TextSecondary);
            return
                $"<p><font color=\"{accentHex}\" weight=\"700\">[序章 · 雨的声音]</font> " +
                "<event id=\"sfx\" arg=\"raindrop\"/>" +
                "滴答。" +
                "<wait time=\"0.35\"/>" +
                "滴答、滴答、滴答……这座城市被滴答声淹没了。雨下个不停。" +
                "<wait time=\"0.35\"/> " +
                "<speed rate=\"1.5\"/>" +
                "预排版只执行一次，<code>TextBlockTypewriter</code> 按字素推进显示，混排 English 与 <ruby>日本語<rt>にほんご</rt></ruby> 时不会引发换行跳动。" +
                "<wait time=\"0.35\"/>" +
                "<speed rate=\"0.8\"/>" +
                "<event id=\"mood\" arg=\"calm\"/>" +
                $"<font color=\"{mutedHex}\">我只是静静地听着雨的话语，淅淅沥沥，哗哗啦啦。</font> " +
                $"按 <font color=\"{accentHex}\" weight=\"700\"><action name=\"Confirm\" fallback=\"[Space]\"/></font> 继续。</p>";
        }

        private static string BuildPaginatedBookXml(ShowcaseThemePalette palette)
        {
            var accentHex = "#" + ColorUtility.ToHtmlStringRGB(palette.AccentVivid);
            return
                $"<p><font color=\"{accentHex}\" weight=\"700\">§ I · Explicit &lt;page/&gt; &amp; Height Breaks</font></p>" +
                "<p>Milestro's <code>TextOverflow.Page</code> combines author-placed <code>&lt;page/&gt;</code> milestones with automatic whole-line height pagination. " +
                "Drag <b>Flow Font Size</b> in the Inspector (16–30px) to watch <code>pageCount</code> expand and contract dynamically without clipping mid-line glyphs.</p>" +
                "<page/>" +
                $"<p><font color=\"{accentHex}\" weight=\"700\">§ II · 跨頁標註與東亞混排（Page Slice Remapping）</font></p>" +
                "<p>每一頁切片皆保留段落縮排、字重與 <ruby>組版<rt>くみはん</rt></ruby> 的注音幾何座標。" +
                "無論是視覺小說章節、電子書閱讀器，還是遊戲內圖鑑手冊，都能透過 <code>PreviousPage()</code>、<code>NextPage()</code> 與 <code>onPageChanged</code> 精確同步頁碼。</p>" +
                "<page/>" +
                $"<p><font color=\"{accentHex}\" weight=\"700\">§ III · Lossless UTF-16 Page Ranges</font></p>" +
                "<p>Inspect <code>textBlock.pages[currentPage]</code> to query exact <code>StartUtf16..EndUtf16</code> offsets or call <code>GetActivePagePlainText()</code> for voice-over cues, bookmarks, and reading progress persistence.</p>";
        }

        private static string BuildMagazineLinkedXml(ShowcaseThemePalette palette)
        {
            var accentHex = "#" + ColorUtility.ToHtmlStringRGB(palette.AccentVivid);
            return
                $"<p><font color=\"{accentHex}\" weight=\"700\">MAGAZINE TWO-COLUMN LINKED FLOW</font></p>" +
                "<p>When <b>Column 1</b> sets <code>textOverflow = TextOverflow.Linked</code> and assigns <code>column1.linkedTextBlock = column2</code>, any lines exceeding Column 1's fixed frame seamlessly continue at the top of <b>Column 2</b>.</p>" +
                "<p>在雙欄雜誌、RPG 書信雙頁與報紙排版中，<ruby>活版印刷<rt>かっぱんいんさつ</rt></ruby>般的多欄連排不再需要手動拆分字串。所有富文本樣式、<b>粗體強調</b>、<i>斜體引述</i>與內聯標記在跨欄邊界處自動無損切片。</p>" +
                "<p>Try dragging <b>Flow Font Size</b> in the right Inspector: as font size increases, overflow lines move from Column 1 into Column 2; reduce it and Column 1 reclaims them immediately via <code>SynchronizeLinkedFlow()</code>.</p>";
        }

        private static RectTransform CreateHorizontalRow(Transform parent, string name, float spacing)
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
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            return rect;
        }

        private static RectTransform CreateSpacer(Transform parent)
        {
            var go = new GameObject("Spacer", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            var le = go.AddComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            return rect;
        }

        private static TextBlock? FindSectionTitle(RectTransform sectionBody)
        {
            var section = sectionBody.parent;
            if (section == null) return null;
            var t = section.Find("SectionTitle");
            return t != null ? t.GetComponent<TextBlock>() : null;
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

        private sealed class NarrativeTelemetryDriver : MonoBehaviour
        {
            public Action? OnTick;

            private void LateUpdate()
            {
                OnTick?.Invoke();
            }
        }
    }
}
