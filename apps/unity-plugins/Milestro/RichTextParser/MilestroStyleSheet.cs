#nullable enable
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;

namespace Milestro.RichTextParser
{
    [Serializable]
    public sealed class MilestroStyleRule
    {
        [SerializeField] private string selector = string.Empty;
        [SerializeField][TextArea(1, 4)] private string cssDeclarations = string.Empty;
        [SerializeField] private string linkHrefTemplate = string.Empty;

        public MilestroStyleRule()
        {
        }

        public MilestroStyleRule(string selector, string cssDeclarations, string? linkHrefTemplate = null)
        {
            this.selector = selector?.Trim() ?? string.Empty;
            this.cssDeclarations = cssDeclarations ?? string.Empty;
            this.linkHrefTemplate = linkHrefTemplate ?? string.Empty;
        }

        public string Selector
        {
            get => selector;
            set => selector = value?.Trim() ?? string.Empty;
        }

        public string CssDeclarations
        {
            get => cssDeclarations;
            set => cssDeclarations = value ?? string.Empty;
        }

        public string? LinkHrefTemplate
        {
            get => string.IsNullOrEmpty(linkHrefTemplate) ? null : linkHrefTemplate;
            set => linkHrefTemplate = value ?? string.Empty;
        }
    }

    [CreateAssetMenu(menuName = "Milestro/Style Sheet", fileName = "MilestroStyleSheet")]
    public class MilestroStyleSheet : ScriptableObject
    {
        [SerializeField] private MilestroStyleSheet? parentStyleSheet;
        [SerializeField] private List<MilestroStyleRule> rules = new List<MilestroStyleRule>();

        public static event Action<MilestroStyleSheet>? StyleSheetChanged;

        public int Version { get; private set; }

        public MilestroStyleSheet? ParentStyleSheet
        {
            get => parentStyleSheet;
            set
            {
                if (ReferenceEquals(parentStyleSheet, value))
                {
                    return;
                }

                parentStyleSheet = value;
                NotifyChanged();
            }
        }

        public IReadOnlyList<MilestroStyleRule> Rules => rules;

        public void SetRule(string selector, string cssDeclarations, string? linkHrefTemplate = null)
        {
            if (string.IsNullOrWhiteSpace(selector))
            {
                throw new ArgumentException("Selector must not be empty.", nameof(selector));
            }

            var normalized = selector.Trim();
            var declarations = cssDeclarations ?? string.Empty;
            var updated = false;

            for (var index = rules.Count - 1; index >= 0; --index)
            {
                var rule = rules[index];
                if (rule != null && string.Equals(rule.Selector?.Trim(), normalized, StringComparison.OrdinalIgnoreCase))
                {
                    if (!updated)
                    {
                        rule.Selector = normalized;
                        rule.CssDeclarations = declarations;
                        if (linkHrefTemplate != null)
                        {
                            rule.LinkHrefTemplate = linkHrefTemplate;
                        }

                        updated = true;
                    }
                    else
                    {
                        rules.RemoveAt(index);
                    }
                }
            }

            if (!updated)
            {
                rules.Add(new MilestroStyleRule(normalized, declarations, linkHrefTemplate));
            }

            NotifyChanged();
        }

        public bool RemoveRule(string selector)
        {
            if (string.IsNullOrWhiteSpace(selector))
            {
                return false;
            }

            var normalized = selector.Trim();
            var removed = false;
            for (var index = rules.Count - 1; index >= 0; --index)
            {
                var rule = rules[index];
                if (rule != null && string.Equals(rule.Selector?.Trim(), normalized, StringComparison.OrdinalIgnoreCase))
                {
                    rules.RemoveAt(index);
                    removed = true;
                }
            }

            if (removed)
            {
                NotifyChanged();
            }

            return removed;
        }

        public void ClearRules()
        {
            if (rules.Count == 0)
            {
                return;
            }

            rules.Clear();
            NotifyChanged();
        }

        public bool TryGetCssDeclarations(string selector, out string css)
        {
            css = string.Empty;
            if (string.IsNullOrWhiteSpace(selector))
            {
                return false;
            }

            var normalized = selector.Trim();
            if (TryCollectExact(normalized, out css))
            {
                return true;
            }

            if (normalized.Length > 1 && normalized[0] == '.')
            {
                return TryCollectExact(normalized.Substring(1), out css);
            }

            return false;
        }

        public bool TryGetTagCssDeclarations(string tagName, out string css)
        {
            css = string.Empty;
            if (string.IsNullOrWhiteSpace(tagName))
            {
                return false;
            }

            var normalized = tagName.Trim();
            if (normalized.Length == 0 || normalized[0] == '.')
            {
                return false;
            }

            return TryCollectExact(normalized, out css);
        }

        public bool TryGetClassCssDeclarations(string className, out string css)
        {
            css = string.Empty;
            if (string.IsNullOrWhiteSpace(className))
            {
                return false;
            }

            var trimmed = className.Trim();
            var bare = trimmed[0] == '.' ? trimmed.Substring(1) : trimmed;
            if (bare.Length == 0)
            {
                return false;
            }

            var dotted = "." + bare;
            var chain = BuildInheritanceChain();
            string? singleMatch = null;
            StringBuilder? combined = null;
            var matchCount = 0;

            for (var chainIndex = 0; chainIndex < chain.Count; ++chainIndex)
            {
                var sheet = chain[chainIndex];
                sheet.AppendLocalSelectorMatches(bare, ref singleMatch, ref combined, ref matchCount);
                sheet.AppendLocalSelectorMatches(dotted, ref singleMatch, ref combined, ref matchCount);
            }

            if (matchCount == 0)
            {
                return false;
            }

            css = combined != null ? combined.ToString() : singleMatch ?? string.Empty;
            return true;
        }

        public void NotifyChanged()
        {
            unchecked
            {
                Version++;
            }

            StyleSheetChanged?.Invoke(this);
        }

        protected virtual void OnValidate()
        {
            NotifyChanged();
        }

        private bool TryCollectExact(string normalizedSelector, out string css)
        {
            css = string.Empty;
            var chain = BuildInheritanceChain();
            string? singleMatch = null;
            StringBuilder? combined = null;
            var matchCount = 0;

            for (var chainIndex = 0; chainIndex < chain.Count; ++chainIndex)
            {
                chain[chainIndex].AppendLocalSelectorMatches(normalizedSelector, ref singleMatch, ref combined, ref matchCount);
            }

            if (matchCount == 0)
            {
                return false;
            }

            css = combined != null ? combined.ToString() : singleMatch ?? string.Empty;
            return true;
        }

        private void AppendLocalSelectorMatches(
            string normalizedSelector,
            ref string? singleMatch,
            ref StringBuilder? combined,
            ref int matchCount)
        {
            for (var index = 0; index < rules.Count; ++index)
            {
                var rule = rules[index];
                if (rule == null)
                {
                    continue;
                }

                var ruleSelector = rule.Selector?.Trim();
                if (string.IsNullOrEmpty(ruleSelector) ||
                    !string.Equals(ruleSelector, normalizedSelector, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var declarations = rule.CssDeclarations ?? string.Empty;
                matchCount++;
                if (matchCount == 1)
                {
                    singleMatch = declarations;
                }
                else
                {
                    if (combined == null)
                    {
                        combined = new StringBuilder();
                        AppendCssFragment(combined, singleMatch ?? string.Empty);
                    }

                    AppendCssFragment(combined, declarations);
                }
            }
        }

        private static void AppendCssFragment(StringBuilder builder, string fragment)
        {
            var trimmed = fragment.Trim();
            if (trimmed.Length == 0)
            {
                return;
            }

            if (builder.Length > 0)
            {
                while (builder.Length > 0 && (char.IsWhiteSpace(builder[builder.Length - 1]) || builder[builder.Length - 1] == ';'))
                {
                    builder.Length--;
                }

                if (builder.Length > 0)
                {
                    builder.Append("; ");
                }
            }

            builder.Append(trimmed);
        }

        private sealed class ReferenceComparer : IEqualityComparer<MilestroStyleSheet>
        {
            internal static readonly ReferenceComparer Instance = new ReferenceComparer();

            public bool Equals(MilestroStyleSheet? x, MilestroStyleSheet? y) => ReferenceEquals(x, y);

            public int GetHashCode(MilestroStyleSheet obj) => RuntimeHelpers.GetHashCode(obj);
        }

        private List<MilestroStyleSheet> BuildInheritanceChain()
        {
            var chain = new List<MilestroStyleSheet>(4);
            var visited = new HashSet<MilestroStyleSheet>(ReferenceComparer.Instance);
            MilestroStyleSheet? current = this;
            while (current != null && visited.Add(current))
            {
                chain.Add(current);
                current = current.parentStyleSheet;
            }

            chain.Reverse();
            return chain;
        }
    }
}
