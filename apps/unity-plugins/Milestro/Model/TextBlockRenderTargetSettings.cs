using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Milestro.RichTextParser;
using UnityEngine;

namespace Milestro.Model
{
    internal readonly struct TextBlockRenderTargetSettings
    {
        public TextBlockRenderTargetSettings(string content,
            Margin margin,
            ParagraphStyleSettings paragraphStyle,
            TextStyleSettings textStyle,
            string? parserName,
            TextBlockWrapMode wrapMode,
            TextOverflow textOverflow,
            bool autoFontSize = false,
            float minSize = 0f,
            float maxSize = 0f,
            TextSizingResult? sizing = null, Vector2 marginReferenceSize = default,
            TextHeightMode? verticalHeightMode = null,
            MarginResolveContext? verticalMarginContext = null,
            bool sizingUsesVerticalLayout = false,
            Milestro.ResourceManagement.InlineImageSession? images = null,
            MilestroStyleSheet? styleSheet = null,
            ParagraphPayload? overridePayload = null,
            long overridePayloadVersion = 0)
        {
            Content = content ?? "";
            ParserId = parserName;
            Margin = margin ?? Margin.FixedZero();
            Margin.Normalize();
            ParagraphStyle = paragraphStyle ?? new ParagraphStyleSettings();
            TextStyle = textStyle ?? new TextStyleSettings();
            WrapMode = wrapMode;
            TextOverflow = textOverflow;
            AutoFontSize = autoFontSize;
            MinSize = minSize;
            MaxSize = maxSize;
            Sizing = sizing;
            MarginReferenceSize = marginReferenceSize;
            VerticalHeightMode = verticalHeightMode;
            VerticalMarginContext = verticalMarginContext;
            SizingUsesVerticalLayout = sizingUsesVerticalLayout;
            Images = images;
            StyleSheet = styleSheet;
            StyleSheetVersion = ComputeStyleSheetVersion(styleSheet);
            OverridePayload = overridePayload;
            OverridePayloadVersion = overridePayloadVersion;
        }

        public TextSizingResult? Sizing { get; }
        public Vector2 MarginReferenceSize { get; }
        public TextHeightMode? VerticalHeightMode { get; }
        public MarginResolveContext? VerticalMarginContext { get; }
        public bool SizingUsesVerticalLayout { get; }
        internal Milestro.ResourceManagement.InlineImageSession? Images { get; }
        public MilestroStyleSheet? StyleSheet { get; }
        internal int StyleSheetVersion { get; }
        internal ParagraphPayload? OverridePayload { get; }
        internal long OverridePayloadVersion { get; }

        public TextBlockRenderTargetSettings WithSizing(TextSizingResult sizing,
            Vector2 referenceSize,
            TextHeightMode? verticalHeightMode = null,
            MarginResolveContext? verticalMarginContext = null,
            bool sizingUsesVerticalLayout = false)
        {
            return new TextBlockRenderTargetSettings(Content, Margin, ParagraphStyle, TextStyle,
                ParserId, WrapMode, TextOverflow, AutoFontSize, MinSize, MaxSize, sizing, referenceSize,
                verticalHeightMode, verticalMarginContext, sizingUsesVerticalLayout, Images,
                StyleSheet, OverridePayload, OverridePayloadVersion);
        }

        public TextBlockRenderTargetSettings WithVerticalLayout(MarginResolveContext marginContext,
            TextHeightMode heightMode)
        {
            return new TextBlockRenderTargetSettings(Content, Margin, ParagraphStyle, TextStyle,
                ParserId, WrapMode, TextOverflow, AutoFontSize, MinSize, MaxSize, Sizing,
                MarginReferenceSize, heightMode, marginContext, SizingUsesVerticalLayout, Images,
                StyleSheet, OverridePayload, OverridePayloadVersion);
        }

        public string Content { get; }
        public string? ParserId { get; }
        public Margin Margin { get; }
        public ParagraphStyleSettings ParagraphStyle { get; }
        public TextStyleSettings TextStyle { get; }
        public TextBlockWrapMode WrapMode { get; }
        public TextOverflow TextOverflow { get; }
        public bool AutoFontSize { get; }
        public float MinSize { get; }
        public float MaxSize { get; }

        internal ParagraphPayload ParseContent(bool allowViewportBlockMargins = false,
            ICollection<string>? issues = null)
        {
            if (OverridePayload != null)
            {
                var cloned = OverridePayload.SliceUtf16(0);
                Images?.Bind(cloned, $"__linked_override_{OverridePayloadVersion}", ParserId);
                return cloned;
            }

            if (ParserId == null || ParserId.Length == 0)
            {
                return ParagraphPayload.MakeText(Content);
            }

            if (!RichTextParserService.TryCreate(ParserId, out var parser) || parser == null)
            {
                issues?.Add($"unknown rich text parser id '{ParserId}'; content rendered as plain text");
                return ParagraphPayload.MakeText(Content);
            }

            var context = new RichTextParseContext(allowViewportBlockMargins, issues, TextStyle.locale)
            {
                StyleSheet = StyleSheet,
            };
            var payload = parser.Parse(Content, context);
            Images?.Bind(payload, Content, ParserId);
            return payload;
        }

        private static int ComputeStyleSheetVersion(MilestroStyleSheet? sheet)
        {
            if (sheet == null)
            {
                return -1;
            }

            unchecked
            {
                var hash = 17;
                HashSet<MilestroStyleSheet>? visited = null;
                var current = sheet;
                while (current != null)
                {
                    if (current.ParentStyleSheet != null)
                    {
                        visited ??= new HashSet<MilestroStyleSheet>(ReferenceEqualityComparerInstance.Instance);
                        if (!visited.Add(current))
                        {
                            break;
                        }
                    }

                    hash = hash * 31 + RuntimeHelpers.GetHashCode(current);
                    hash = hash * 31 + current.Version;
                    current = current.ParentStyleSheet;
                }

                return hash;
            }
        }

        private sealed class ReferenceEqualityComparerInstance : IEqualityComparer<MilestroStyleSheet>
        {
            internal static readonly ReferenceEqualityComparerInstance Instance = new ReferenceEqualityComparerInstance();
            public bool Equals(MilestroStyleSheet? x, MilestroStyleSheet? y) => ReferenceEquals(x, y);
            public int GetHashCode(MilestroStyleSheet obj) => RuntimeHelpers.GetHashCode(obj);
        }
    }
}
