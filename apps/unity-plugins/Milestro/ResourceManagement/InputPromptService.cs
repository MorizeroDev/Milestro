#nullable enable
using System;
using System.Collections.Generic;

namespace Milestro.ResourceManagement
{
    public readonly struct InputPromptDescriptor
    {
        public InputPromptDescriptor(string? spriteKey, string? source, string? fallbackText, bool tintWithTextColor = false)
        {
            SpriteKey = spriteKey;
            Source = source;
            FallbackText = fallbackText;
            TintWithTextColor = tintWithTextColor;
        }

        public string? SpriteKey { get; }
        public string? Source { get; }
        public string? FallbackText { get; }
        public bool TintWithTextColor { get; }
    }

    public interface IInputPromptResolver
    {
        bool TryResolvePrompt(string actionName, string? controlScheme, out InputPromptDescriptor prompt);
    }

    /// <summary>
    /// Registry and active-device notifier for <c>&lt;action name="..."/&gt;</c> rich-text input prompts.
    /// </summary>
    public static class InputPromptService
    {
        private static IInputPromptResolver? resolver;
        private static string? activeControlScheme;
        private static readonly Dictionary<string, Dictionary<string, InputPromptDescriptor>> staticTable =
            new Dictionary<string, Dictionary<string, InputPromptDescriptor>>(StringComparer.OrdinalIgnoreCase);

        public static event Action? PromptChanged;

        public static int Version { get; private set; }

        public static IInputPromptResolver? Resolver
        {
            get => resolver;
            set
            {
                if (ReferenceEquals(resolver, value))
                {
                    return;
                }

                resolver = value;
                NotifyPromptsChanged();
            }
        }

        public static string? ActiveControlScheme
        {
            get => activeControlScheme;
            set
            {
                var next = string.IsNullOrWhiteSpace(value) ? null : value!.Trim();
                if (string.Equals(activeControlScheme, next, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                activeControlScheme = next;
                NotifyPromptsChanged();
            }
        }

        public static void RegisterPrompt(string actionName, string? controlScheme, InputPromptDescriptor descriptor)
        {
            if (string.IsNullOrWhiteSpace(actionName))
            {
                throw new ArgumentException("Action name must not be empty.", nameof(actionName));
            }

            var schemeKey = string.IsNullOrWhiteSpace(controlScheme) ? "*" : controlScheme!.Trim();
            if (!staticTable.TryGetValue(actionName.Trim(), out var byScheme))
            {
                byScheme = new Dictionary<string, InputPromptDescriptor>(StringComparer.OrdinalIgnoreCase);
                staticTable[actionName.Trim()] = byScheme;
            }

            byScheme[schemeKey] = descriptor;
            NotifyPromptsChanged();
        }

        public static void ClearRegisteredPrompts()
        {
            if (staticTable.Count == 0)
            {
                return;
            }

            staticTable.Clear();
            NotifyPromptsChanged();
        }

        public static bool TryResolvePrompt(string actionName, string? controlSchemeOverride, out InputPromptDescriptor descriptor)
        {
            descriptor = default;
            if (string.IsNullOrWhiteSpace(actionName))
            {
                return false;
            }

            var scheme = string.IsNullOrWhiteSpace(controlSchemeOverride) ? activeControlScheme : controlSchemeOverride!.Trim();
            var currentResolver = resolver;
            if (currentResolver != null && currentResolver.TryResolvePrompt(actionName, scheme, out descriptor))
            {
                return true;
            }

            if (staticTable.TryGetValue(actionName.Trim(), out var byScheme))
            {
                if (!string.IsNullOrEmpty(scheme) && byScheme.TryGetValue(scheme!, out descriptor))
                {
                    return true;
                }

                if (byScheme.TryGetValue("*", out descriptor))
                {
                    return true;
                }
            }

            return false;
        }

        public static void NotifyPromptsChanged()
        {
            unchecked
            {
                Version++;
            }

            PromptChanged?.Invoke();
        }
    }
}
