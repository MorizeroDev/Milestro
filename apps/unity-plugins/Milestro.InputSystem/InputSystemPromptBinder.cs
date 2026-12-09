#if MILESTRO_INPUT_SYSTEM_SUPPORTED
using System;
using System.Collections.Generic;
using Milestro.ResourceManagement;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Milestro.InputSystem
{
    /// <summary>
    /// Bridges Unity Input System actions, active devices, and control schemes to <see cref="InputPromptService"/>.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("Milestro/Input System Prompt Binder")]
    public sealed class InputSystemPromptBinder : MonoBehaviour, IInputPromptResolver
    {
        public const string ControlSchemeKeyboardMouse = "Keyboard&Mouse";
        public const string ControlSchemeGamepad = "Gamepad";
        public const string ControlSchemeXbox = "Xbox";
        public const string ControlSchemeDualShock = "DualShock";
        public const string ControlSchemeSwitch = "Switch";
        public const string ControlSchemeTouch = "Touch";

        [Serializable]
        public sealed class PromptMappingEntry
        {
            public string actionName = "";
            public string controlScheme = "";
            public string spriteKey = "";
            public string source = "";
            public string fallbackTextOverride = "";
            public bool tintWithTextColor;

            public PromptMappingEntry()
            {
            }

            public PromptMappingEntry(string actionName,
                string? controlScheme,
                string? spriteKey,
                string? source = null,
                string? fallbackTextOverride = null,
                bool tintWithTextColor = false)
            {
                this.actionName = actionName ?? "";
                this.controlScheme = controlScheme ?? "";
                this.spriteKey = spriteKey ?? "";
                this.source = source ?? "";
                this.fallbackTextOverride = fallbackTextOverride ?? "";
                this.tintWithTextColor = tintWithTextColor;
            }
        }

        [SerializeField] private InputActionAsset? m_actions;
        [SerializeField] private PlayerInput? m_playerInput;
        [SerializeField] private bool m_registerAsGlobalResolver = true;
        [SerializeField] private bool m_autoDetectActiveDevice = true;
        [SerializeField] private List<PromptMappingEntry> m_mappings = new List<PromptMappingEntry>();

        [NonSerialized]
        private readonly Dictionary<string, Dictionary<string, InputPromptDescriptor>> runtimeMappings =
            new Dictionary<string, Dictionary<string, InputPromptDescriptor>>(StringComparer.OrdinalIgnoreCase);

        [NonSerialized] private PlayerInput? subscribedPlayerInput;
        [NonSerialized] private bool isSubscribedToInputSystem;

        public InputActionAsset? actions
        {
            get => m_actions;
            set
            {
                if (ReferenceEquals(m_actions, value))
                {
                    return;
                }

                m_actions = value;
                if (isActiveAndEnabled)
                {
                    InputPromptService.NotifyPromptsChanged();
                }
            }
        }

        public PlayerInput? playerInput
        {
            get => m_playerInput;
            set
            {
                if (ReferenceEquals(m_playerInput, value))
                {
                    return;
                }

                UnsubscribePlayerInput();
                m_playerInput = value;
                if (isActiveAndEnabled)
                {
                    SubscribePlayerInput();
                    SyncFromPlayerInput(m_playerInput);
                    InputPromptService.NotifyPromptsChanged();
                }
            }
        }

        public bool registerAsGlobalResolver
        {
            get => m_registerAsGlobalResolver;
            set
            {
                if (m_registerAsGlobalResolver == value)
                {
                    return;
                }

                m_registerAsGlobalResolver = value;
                if (!isActiveAndEnabled)
                {
                    return;
                }

                if (m_registerAsGlobalResolver)
                {
                    InputPromptService.Resolver = this;
                }
                else if (ReferenceEquals(InputPromptService.Resolver, this))
                {
                    InputPromptService.Resolver = null;
                }
            }
        }

        public bool autoDetectActiveDevice
        {
            get => m_autoDetectActiveDevice;
            set => m_autoDetectActiveDevice = value;
        }

        public List<PromptMappingEntry> mappings => m_mappings ??= new List<PromptMappingEntry>();

        public void SetMapping(string actionName,
            string? controlScheme,
            string? spriteKey,
            string? source = null,
            string? fallbackTextOverride = null,
            bool tintWithTextColor = false)
        {
            SetMapping(actionName,
                controlScheme,
                new InputPromptDescriptor(
                    NullIfWhiteSpace(spriteKey),
                    NullIfWhiteSpace(source),
                    NullIfWhiteSpace(fallbackTextOverride),
                    tintWithTextColor));
        }

        public void SetMapping(string actionName, string? controlScheme, InputPromptDescriptor descriptor)
        {
            if (string.IsNullOrWhiteSpace(actionName))
            {
                throw new ArgumentException("Action name must not be empty.", nameof(actionName));
            }

            var normalizedAction = actionName.Trim();
            var normalizedScheme = NormalizeSchemeKey(controlScheme);
            if (!runtimeMappings.TryGetValue(normalizedAction, out var byScheme))
            {
                byScheme = new Dictionary<string, InputPromptDescriptor>(StringComparer.OrdinalIgnoreCase);
                runtimeMappings[normalizedAction] = byScheme;
            }

            byScheme[normalizedScheme] = descriptor;
            if (isActiveAndEnabled)
            {
                InputPromptService.NotifyPromptsChanged();
            }
        }

        public bool RemoveMapping(string actionName, string? controlScheme = null)
        {
            if (string.IsNullOrWhiteSpace(actionName))
            {
                return false;
            }

            var normalizedAction = actionName.Trim();
            var removed = false;
            if (runtimeMappings.TryGetValue(normalizedAction, out var byScheme))
            {
                if (controlScheme == null)
                {
                    removed = runtimeMappings.Remove(normalizedAction);
                }
                else
                {
                    removed = byScheme.Remove(NormalizeSchemeKey(controlScheme));
                    if (byScheme.Count == 0)
                    {
                        runtimeMappings.Remove(normalizedAction);
                    }
                }
            }

            if (removed && isActiveAndEnabled)
            {
                InputPromptService.NotifyPromptsChanged();
            }

            return removed;
        }

        public void ClearMappings()
        {
            var hadAny = runtimeMappings.Count > 0 || (m_mappings != null && m_mappings.Count > 0);
            runtimeMappings.Clear();
            m_mappings?.Clear();
            if (hadAny && isActiveAndEnabled)
            {
                InputPromptService.NotifyPromptsChanged();
            }
        }

        public bool TryResolvePrompt(string actionName, string? controlScheme, out InputPromptDescriptor prompt)
        {
            prompt = default;
            if (string.IsNullOrWhiteSpace(actionName))
            {
                return false;
            }

            var trimmedAction = actionName.Trim();
            var effectiveScheme = ResolveEffectiveControlScheme(controlScheme);
            var hasMapped = TryLookupMappedDescriptor(trimmedAction, effectiveScheme, out var mapped);

            var action = ResolveInputAction(trimmedAction);
            string? bindingDisplay = null;
            if (action != null)
            {
                bindingDisplay = NullIfWhiteSpace(ResolveBindingDisplayString(action, effectiveScheme));
            }

            if (hasMapped)
            {
                var fallback = !string.IsNullOrWhiteSpace(mapped.FallbackText)
                    ? mapped.FallbackText
                    : bindingDisplay;
                prompt = new InputPromptDescriptor(
                    NullIfWhiteSpace(mapped.SpriteKey),
                    NullIfWhiteSpace(mapped.Source),
                    NullIfWhiteSpace(fallback),
                    mapped.TintWithTextColor);
                return true;
            }

            if (bindingDisplay != null)
            {
                prompt = new InputPromptDescriptor(
                    spriteKey: null,
                    source: null,
                    fallbackText: bindingDisplay,
                    tintWithTextColor: false);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Updates <see cref="InputPromptService.ActiveControlScheme"/> from the specified device's layout hierarchy.
        /// </summary>
        public bool UpdateActiveDevice(InputDevice? device)
        {
            var detected = ClassifyDevice(device);
            if (string.IsNullOrEmpty(detected))
            {
                return false;
            }

            InputPromptService.ActiveControlScheme = detected;
            return true;
        }

        /// <summary>
        /// Classifies an <see cref="InputDevice"/> into a canonical prompt control scheme
        /// (<c>"Xbox"</c>, <c>"DualShock"</c>, <c>"Switch"</c>, <c>"Gamepad"</c>, <c>"Keyboard&amp;Mouse"</c>, or <c>"Touch"</c>).
        /// </summary>
        public static string? ClassifyDevice(InputDevice? device)
        {
            if (device == null)
            {
                return null;
            }

            var byLayout = ClassifyDeviceLayout(device.layout);
            if (byLayout != null && !string.Equals(byLayout, ControlSchemeGamepad, StringComparison.OrdinalIgnoreCase))
            {
                return byLayout;
            }

            var description = device.description;
            var productHint = $"{description.manufacturer} {description.product} {device.name}";
            var byProduct = ClassifyHintString(productHint);
            if (byProduct != null)
            {
                return byProduct;
            }

            return byLayout;
        }

        /// <summary>
        /// Classifies an Input System device layout name using the registered layout hierarchy and family naming conventions.
        /// </summary>
        public static string? ClassifyDeviceLayout(string? layoutName)
        {
            if (string.IsNullOrWhiteSpace(layoutName))
            {
                return null;
            }

            var trimmed = layoutName!.Trim();

            if (IsLayoutBasedOn(trimmed, "DualShockGamepad") ||
                IsLayoutBasedOn(trimmed, "DualSenseGamepadHID") ||
                IsLayoutBasedOn(trimmed, "DualShock4GamepadHID") ||
                IsLayoutBasedOn(trimmed, "DualShock3GamepadHID"))
            {
                return ControlSchemeDualShock;
            }

            if (IsLayoutBasedOn(trimmed, "SwitchProControllerHID") ||
                IsLayoutBasedOn(trimmed, "NPad"))
            {
                return ControlSchemeSwitch;
            }

            if (IsLayoutBasedOn(trimmed, "XInputController") ||
                IsLayoutBasedOn(trimmed, "XboxOneGamepadAndroid") ||
                IsLayoutBasedOn(trimmed, "XboxOneGampadMacOSWireless"))
            {
                return ControlSchemeXbox;
            }

            var byName = ClassifyHintString(trimmed);
            if (byName != null)
            {
                return byName;
            }

            if (IsLayoutBasedOn(trimmed, "Gamepad") || IsLayoutBasedOn(trimmed, "Joystick"))
            {
                return ControlSchemeGamepad;
            }

            if (IsLayoutBasedOn(trimmed, "Keyboard") || IsLayoutBasedOn(trimmed, "Mouse"))
            {
                return ControlSchemeKeyboardMouse;
            }

            if (IsLayoutBasedOn(trimmed, "Touchscreen"))
            {
                return ControlSchemeTouch;
            }

            return null;
        }

        private void OnEnable()
        {
            SubscribeInputSystem();
            SubscribePlayerInput();
            if (m_playerInput != null)
            {
                SyncFromPlayerInput(m_playerInput);
            }

            if (m_registerAsGlobalResolver)
            {
                InputPromptService.Resolver = this;
            }
        }

        private void OnDisable()
        {
            UnsubscribePlayerInput();
            UnsubscribeInputSystem();
            if (ReferenceEquals(InputPromptService.Resolver, this))
            {
                InputPromptService.Resolver = null;
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (isActiveAndEnabled)
            {
                InputPromptService.NotifyPromptsChanged();
            }
        }
#endif

        // Invoked via SendMessage when PlayerInput uses PlayerNotifications.SendMessages / BroadcastMessages.
        private void OnControlsChanged(PlayerInput input)
        {
            if (input != null && (m_playerInput == null || ReferenceEquals(input, m_playerInput)))
            {
                SyncFromPlayerInput(input);
            }
        }

        private void SubscribeInputSystem()
        {
            if (isSubscribedToInputSystem)
            {
                return;
            }

            UnityEngine.InputSystem.InputSystem.onActionChange += HandleActionChange;
            UnityEngine.InputSystem.InputSystem.onDeviceChange += HandleDeviceChange;
            isSubscribedToInputSystem = true;
        }

        private void UnsubscribeInputSystem()
        {
            if (!isSubscribedToInputSystem)
            {
                return;
            }

            UnityEngine.InputSystem.InputSystem.onActionChange -= HandleActionChange;
            UnityEngine.InputSystem.InputSystem.onDeviceChange -= HandleDeviceChange;
            isSubscribedToInputSystem = false;
        }

        private void SubscribePlayerInput()
        {
            if (m_playerInput == null || ReferenceEquals(subscribedPlayerInput, m_playerInput))
            {
                return;
            }

            UnsubscribePlayerInput();
            subscribedPlayerInput = m_playerInput;
            subscribedPlayerInput.onControlsChanged += HandlePlayerInputControlsChanged;
        }

        private void UnsubscribePlayerInput()
        {
            if (subscribedPlayerInput == null)
            {
                return;
            }

            subscribedPlayerInput.onControlsChanged -= HandlePlayerInputControlsChanged;
            subscribedPlayerInput = null;
        }

        private void HandlePlayerInputControlsChanged(PlayerInput input)
        {
            SyncFromPlayerInput(input);
        }

        private void SyncFromPlayerInput(PlayerInput? input)
        {
            if (input == null)
            {
                return;
            }

            // Prefer fine-grained gamepad sub-family (Xbox vs DualShock vs Switch) when PlayerInput reports generic "Gamepad".
            var scheme = input.currentControlScheme;
            if (m_autoDetectActiveDevice &&
                (string.IsNullOrWhiteSpace(scheme) ||
                 string.Equals(scheme, ControlSchemeGamepad, StringComparison.OrdinalIgnoreCase)))
            {
                var devices = input.devices;
                for (var index = 0; index < devices.Count; ++index)
                {
                    var classified = ClassifyDevice(devices[index]);
                    if (!string.IsNullOrEmpty(classified))
                    {
                        scheme = classified;
                        break;
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(scheme))
            {
                InputPromptService.ActiveControlScheme = scheme;
            }
        }

        private void HandleActionChange(object target, InputActionChange change)
        {
            if (change == InputActionChange.BoundControlsChanged)
            {
                InputPromptService.NotifyPromptsChanged();
                return;
            }

            if (!m_autoDetectActiveDevice)
            {
                return;
            }

            if (change == InputActionChange.ActionStarted || change == InputActionChange.ActionPerformed)
            {
                InputDevice? activeDevice = null;
                if (target is InputAction action && action.activeControl != null)
                {
                    activeDevice = action.activeControl.device;
                }
                else if (target is InputControl control)
                {
                    activeDevice = control.device;
                }

                if (activeDevice != null)
                {
                    UpdateActiveDevice(activeDevice);
                }
                else if (m_playerInput != null)
                {
                    SyncFromPlayerInput(m_playerInput);
                }
            }
        }

        private void HandleDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.ConfigurationChanged)
            {
                InputPromptService.NotifyPromptsChanged();
                return;
            }

            if (!m_autoDetectActiveDevice)
            {
                return;
            }

            if (change == InputDeviceChange.Added ||
                change == InputDeviceChange.Reconnected ||
                change == InputDeviceChange.UsageChanged)
            {
                if (m_playerInput != null)
                {
                    SyncFromPlayerInput(m_playerInput);
                }
                else if (string.IsNullOrEmpty(InputPromptService.ActiveControlScheme))
                {
                    UpdateActiveDevice(device);
                }
            }
        }

        private string? ResolveEffectiveControlScheme(string? controlSchemeOverride)
        {
            if (!string.IsNullOrWhiteSpace(controlSchemeOverride))
            {
                return controlSchemeOverride!.Trim();
            }

            if (!string.IsNullOrWhiteSpace(InputPromptService.ActiveControlScheme))
            {
                return InputPromptService.ActiveControlScheme;
            }

            if (m_playerInput != null && !string.IsNullOrWhiteSpace(m_playerInput.currentControlScheme))
            {
                return m_playerInput.currentControlScheme.Trim();
            }

            return null;
        }

        private InputAction? ResolveInputAction(string actionName)
        {
            var asset = m_actions != null
                ? m_actions
                : m_playerInput != null
                    ? m_playerInput.actions
                    : null;
            return asset != null ? asset.FindAction(actionName, throwIfNotFound: false) : null;
        }

        private bool TryLookupMappedDescriptor(string actionName,
            string? scheme,
            out InputPromptDescriptor descriptor)
        {
            var normalizedScheme = string.IsNullOrWhiteSpace(scheme) ? null : scheme!.Trim();

            if (normalizedScheme != null && TryLookupExact(actionName, normalizedScheme, out descriptor))
            {
                return true;
            }

            if (normalizedScheme != null &&
                IsSpecificGamepadScheme(normalizedScheme) &&
                TryLookupExact(actionName, ControlSchemeGamepad, out descriptor))
            {
                return true;
            }

            if (TryLookupExact(actionName, "*", out descriptor))
            {
                return true;
            }

            descriptor = default;
            return false;
        }

        private bool TryLookupExact(string actionName, string schemeKey, out InputPromptDescriptor descriptor)
        {
            if (runtimeMappings.TryGetValue(actionName, out var byScheme) &&
                byScheme.TryGetValue(schemeKey, out descriptor))
            {
                return true;
            }

            if (m_mappings != null)
            {
                for (var index = m_mappings.Count - 1; index >= 0; --index)
                {
                    var entry = m_mappings[index];
                    if (entry == null || string.IsNullOrWhiteSpace(entry.actionName))
                    {
                        continue;
                    }

                    if (!string.Equals(entry.actionName.Trim(), actionName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var entryScheme = NormalizeSchemeKey(entry.controlScheme);
                    if (!string.Equals(entryScheme, schemeKey, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    descriptor = new InputPromptDescriptor(
                        NullIfWhiteSpace(entry.spriteKey),
                        NullIfWhiteSpace(entry.source),
                        NullIfWhiteSpace(entry.fallbackTextOverride),
                        entry.tintWithTextColor);
                    return true;
                }
            }

            descriptor = default;
            return false;
        }

        public static string ResolveBindingDisplayString(InputAction action, string? controlScheme)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            if (!string.IsNullOrWhiteSpace(controlScheme))
            {
                var scheme = controlScheme!.Trim();
                var byExactGroup = action.GetBindingDisplayString(group: scheme);
                if (!string.IsNullOrWhiteSpace(byExactGroup))
                {
                    return byExactGroup;
                }

                if (IsSpecificGamepadScheme(scheme))
                {
                    var byGamepadGroup = action.GetBindingDisplayString(group: ControlSchemeGamepad);
                    if (!string.IsNullOrWhiteSpace(byGamepadGroup))
                    {
                        return byGamepadGroup;
                    }
                }

                var matchedIndex = FindMatchingBindingIndex(action, scheme, allowGenericGamepadFallback: false);
                if (matchedIndex < 0 && IsSpecificGamepadScheme(scheme))
                {
                    matchedIndex = FindMatchingBindingIndex(action, ControlSchemeGamepad, allowGenericGamepadFallback: true);
                }

                if (matchedIndex >= 0)
                {
                    var displayByIndex = action.GetBindingDisplayString(matchedIndex);
                    if (!string.IsNullOrWhiteSpace(displayByIndex))
                    {
                        return displayByIndex;
                    }
                }
            }

            return action.GetBindingDisplayString();
        }

        private static int FindMatchingBindingIndex(InputAction action,
            string targetScheme,
            bool allowGenericGamepadFallback)
        {
            var bindings = action.bindings;
            for (var index = 0; index < bindings.Count; ++index)
            {
                var binding = bindings[index];
                if (binding.isComposite)
                {
                    continue;
                }

                var layout = ExtractLayoutFromBindingPath(binding.effectivePath);
                if (layout == null)
                {
                    continue;
                }

                var classified = ClassifyDeviceLayout(layout);
                if (classified == null)
                {
                    continue;
                }

                var matches = string.Equals(classified, targetScheme, StringComparison.OrdinalIgnoreCase) ||
                              (string.Equals(targetScheme, ControlSchemeGamepad, StringComparison.OrdinalIgnoreCase) &&
                               (allowGenericGamepadFallback || IsGamepadOrSubfamily(classified)));
                if (!matches)
                {
                    continue;
                }

                if (binding.isPartOfComposite)
                {
                    for (var compositeIndex = index - 1; compositeIndex >= 0; --compositeIndex)
                    {
                        if (bindings[compositeIndex].isComposite)
                        {
                            return compositeIndex;
                        }
                    }
                }

                return index;
            }

            return -1;
        }

        private static string? ExtractLayoutFromBindingPath(string? bindingPath)
        {
            if (string.IsNullOrWhiteSpace(bindingPath))
            {
                return null;
            }

            var path = bindingPath!;
            var openAngle = path.IndexOf('<');
            if (openAngle >= 0)
            {
                var closeAngle = path.IndexOf('>', openAngle + 1);
                if (closeAngle > openAngle + 1)
                {
                    return path.Substring(openAngle + 1, closeAngle - openAngle - 1);
                }
            }

            var slash = path.IndexOf('/');
            if (slash > 0)
            {
                var prefix = path.Substring(0, slash).TrimStart('/');
                return prefix.Length > 0 ? prefix : null;
            }

            return null;
        }

        private static bool IsLayoutBasedOn(string layoutName, string baseLayoutName)
        {
            if (string.Equals(layoutName, baseLayoutName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            try
            {
                return UnityEngine.InputSystem.InputSystem.IsFirstLayoutBasedOnSecond(layoutName, baseLayoutName);
            }
            catch
            {
                return false;
            }
        }

        private static string? ClassifyHintString(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            var hint = text!;
            if (ContainsIgnoreCase(hint, "DualSense") ||
                ContainsIgnoreCase(hint, "DualShock") ||
                ContainsIgnoreCase(hint, "PlayStation") ||
                ContainsIgnoreCase(hint, "PS5") ||
                ContainsIgnoreCase(hint, "PS4"))
            {
                return ControlSchemeDualShock;
            }

            if (ContainsIgnoreCase(hint, "Switch") ||
                ContainsIgnoreCase(hint, "JoyCon") ||
                ContainsIgnoreCase(hint, "Joy-Con") ||
                ContainsIgnoreCase(hint, "NPad") ||
                ContainsIgnoreCase(hint, "Nintendo"))
            {
                return ControlSchemeSwitch;
            }

            if (ContainsIgnoreCase(hint, "XInput") ||
                ContainsIgnoreCase(hint, "Xbox"))
            {
                return ControlSchemeXbox;
            }

            if (ContainsIgnoreCase(hint, "Keyboard") ||
                ContainsIgnoreCase(hint, "Mouse"))
            {
                return ControlSchemeKeyboardMouse;
            }

            if (ContainsIgnoreCase(hint, "Touchscreen") ||
                ContainsIgnoreCase(hint, "Touch"))
            {
                return ControlSchemeTouch;
            }

            if (ContainsIgnoreCase(hint, "Gamepad") ||
                ContainsIgnoreCase(hint, "Joystick") ||
                ContainsIgnoreCase(hint, "Controller"))
            {
                return ControlSchemeGamepad;
            }

            return null;
        }

        private static bool ContainsIgnoreCase(string source, string value)
        {
            return source.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsSpecificGamepadScheme(string scheme)
        {
            return string.Equals(scheme, ControlSchemeXbox, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(scheme, ControlSchemeDualShock, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(scheme, ControlSchemeSwitch, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsGamepadOrSubfamily(string scheme)
        {
            return string.Equals(scheme, ControlSchemeGamepad, StringComparison.OrdinalIgnoreCase) ||
                   IsSpecificGamepadScheme(scheme);
        }

        private static string NormalizeSchemeKey(string? controlScheme)
        {
            return string.IsNullOrWhiteSpace(controlScheme) ? "*" : controlScheme!.Trim();
        }

        private static string? NullIfWhiteSpace(string? value)
        {
            return string.IsNullOrWhiteSpace(value) ? null : value!.Trim();
        }
    }
}
#endif
