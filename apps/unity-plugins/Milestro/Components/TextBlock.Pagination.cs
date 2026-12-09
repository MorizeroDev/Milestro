using System;
using System.Collections.Generic;
using Milestro.Events;
using Milestro.RichTextParser;
using UnityEngine;

namespace Milestro.Components
{
    public readonly struct TextBlockPageInfo
    {
        public TextBlockPageInfo(int pageIndex,
            int startUtf16,
            int endUtf16,
            int startBlockIndex,
            int endBlockIndex,
            float contentStart,
            float contentExtent)
        {
            PageIndex = pageIndex;
            StartUtf16 = startUtf16;
            EndUtf16 = endUtf16;
            StartBlockIndex = startBlockIndex;
            EndBlockIndex = endBlockIndex;
            ContentStart = contentStart;
            ContentExtent = contentExtent;
        }

        public int PageIndex { get; }
        public int StartUtf16 { get; }
        public int EndUtf16 { get; }
        public int StartBlockIndex { get; }
        public int EndBlockIndex { get; }
        public float ContentStart { get; }
        public float ContentExtent { get; }
    }

    public partial class TextBlock
    {
        public MilestroStyleSheet? styleSheet
        {
            get => ProducerComponent().styleSheet;
            set => ProducerComponent().styleSheet = value;
        }

        public float revealGraphemes
        {
            get => ProducerComponent().revealGraphemes;
            set => ProducerComponent().revealGraphemes = value;
        }

        public float revealFadeGraphemes
        {
            get => ProducerComponent().revealFadeGraphemes;
            set => ProducerComponent().revealFadeGraphemes = value;
        }

        public float revealFadeOffsetY
        {
            get => ProducerComponent().revealFadeOffsetY;
            set => ProducerComponent().revealFadeOffsetY = value;
        }

        public int TotalGraphemeCount => ProducerComponent().TotalGraphemeCount;

        public IReadOnlyList<NarrativeTimelineEvent> TimelineEvents => ProducerComponent().TimelineEvents;

        public int GetGraphemeIndexAtUtf16(int globalUtf16Offset)
        {
            return ProducerComponent().GetGraphemeIndexAtUtf16(globalUtf16Offset);
        }

        public int pageCount => ProducerComponent().pageCount;

        public int currentPage
        {
            get => ProducerComponent().currentPage;
            set => ProducerComponent().currentPage = value;
        }

        [SerializeField]
        private PageChangedEvent? m_OnPageChanged = new PageChangedEvent();

        public PageChangedEvent onPageChanged => m_OnPageChanged ??= new PageChangedEvent();

        public IReadOnlyList<TextBlockPageInfo> pages => ProducerComponent().pages;

        public bool NextPage()
        {
            return ProducerComponent().NextPage();
        }

        public bool PreviousPage()
        {
            return ProducerComponent().PreviousPage();
        }

        public string GetPagePlainText(int pageIndex)
        {
            return ProducerComponent().GetPagePlainText(pageIndex);
        }

        public string GetActivePagePlainText()
        {
            return ProducerComponent().GetActivePagePlainText();
        }

        public TextBlock? linkedTextBlock
        {
            get
            {
                var target = ProducerComponent().linkedOverflowTarget;
                return target != null ? target.GetComponent<TextBlock>() : null;
            }
            set => ProducerComponent().linkedOverflowTarget = value != null
                ? value.ProducerComponent()
                : null;
        }

        public void SynchronizeLinkedFlow()
        {
            ProducerComponent().SynchronizeLinkedFlow();
        }
    }
}
