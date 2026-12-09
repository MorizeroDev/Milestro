#nullable enable
using System;
using System.Collections.Generic;
using Milestro.RichTextParser;

namespace Milestro.Configuration
{
    public class RichTextConfiguration
    {
        private MilestroStyleSheet? defaultStyleSheet;
        private readonly List<ITextRangeRule> defaultRangeRules = new List<ITextRangeRule>();

        public event Action<MilestroStyleSheet?>? DefaultStyleSheetChanged;

        public event Action? Changed;

        public int Version { get; private set; }

        public MilestroStyleSheet? DefaultStyleSheet
        {
            get => defaultStyleSheet;
            set
            {
                if (ReferenceEquals(defaultStyleSheet, value))
                {
                    return;
                }

                defaultStyleSheet = value;
                unchecked
                {
                    Version++;
                }

                DefaultStyleSheetChanged?.Invoke(value);
                Changed?.Invoke();
            }
        }

        public IReadOnlyList<ITextRangeRule> DefaultRangeRules
        {
            get => defaultRangeRules;
            set
            {
                defaultRangeRules.Clear();
                if (value != null)
                {
                    for (var index = 0; index < value.Count; ++index)
                    {
                        if (value[index] != null)
                        {
                            defaultRangeRules.Add(value[index]);
                        }
                    }
                }

                NotifyChanged();
            }
        }

        public void AddDefaultRangeRule(ITextRangeRule rule)
        {
            if (rule == null)
            {
                throw new ArgumentNullException(nameof(rule));
            }

            defaultRangeRules.Add(rule);
            NotifyChanged();
        }

        public bool RemoveDefaultRangeRule(ITextRangeRule rule)
        {
            if (rule == null || !defaultRangeRules.Remove(rule))
            {
                return false;
            }

            NotifyChanged();
            return true;
        }

        public void ClearDefaultRangeRules()
        {
            if (defaultRangeRules.Count == 0)
            {
                return;
            }

            defaultRangeRules.Clear();
            NotifyChanged();
        }

        private void NotifyChanged()
        {
            unchecked
            {
                Version++;
            }

            Changed?.Invoke();
        }
    }
}
