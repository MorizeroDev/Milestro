using Milestro.InputSystem;
using Milestro.ResourceManagement;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Milestro.InputSystem.Tests
{
    public sealed class InputSystemPromptBinderTests
    {
        [Test]
        public void ClassifyDeviceLayoutDetectsGamepadSubfamiliesAndKeyboardMouse()
        {
            Assert.That(InputSystemPromptBinder.ClassifyDeviceLayout("XInputController"),
                Is.EqualTo(InputSystemPromptBinder.ControlSchemeXbox));
            Assert.That(InputSystemPromptBinder.ClassifyDeviceLayout("DualSenseGamepadHID"),
                Is.EqualTo(InputSystemPromptBinder.ControlSchemeDualShock));
            Assert.That(InputSystemPromptBinder.ClassifyDeviceLayout("DualShock4GamepadHID"),
                Is.EqualTo(InputSystemPromptBinder.ControlSchemeDualShock));
            Assert.That(InputSystemPromptBinder.ClassifyDeviceLayout("SwitchProControllerHID"),
                Is.EqualTo(InputSystemPromptBinder.ControlSchemeSwitch));
            Assert.That(InputSystemPromptBinder.ClassifyDeviceLayout("Gamepad"),
                Is.EqualTo(InputSystemPromptBinder.ControlSchemeGamepad));
            Assert.That(InputSystemPromptBinder.ClassifyDeviceLayout("Keyboard"),
                Is.EqualTo(InputSystemPromptBinder.ControlSchemeKeyboardMouse));
            Assert.That(InputSystemPromptBinder.ClassifyDeviceLayout("Mouse"),
                Is.EqualTo(InputSystemPromptBinder.ControlSchemeKeyboardMouse));
        }

        [Test]
        public void BinderResolvesMappedIconsAndLiveInputActionBindingDisplayStrings()
        {
            var previousResolver = InputPromptService.Resolver;
            var previousScheme = InputPromptService.ActiveControlScheme;
            var asset = ScriptableObject.CreateInstance<InputActionAsset>();
            var hostObject = new GameObject("PromptBinderTest");
            var addedGamepad = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>();
            var addedKeyboard = UnityEngine.InputSystem.InputSystem.AddDevice<Keyboard>();

            try
            {
                var map = asset.AddActionMap("Gameplay");
                var jump = map.AddAction("Jump", InputActionType.Button);
                jump.AddBinding("<Keyboard>/space").WithGroups("Keyboard&Mouse");
                jump.AddBinding("<Gamepad>/buttonSouth").WithGroups("Gamepad");

                var fire = map.AddAction("Fire", InputActionType.Button);
                fire.AddBinding("<Keyboard>/f");

                var binder = hostObject.AddComponent<InputSystemPromptBinder>();
                binder.actions = asset;
                binder.SetMapping("Jump", "Keyboard&Mouse", spriteKey: "kb_space");
                binder.SetMapping("Jump", "Xbox", spriteKey: "xbox_a");
                binder.SetMapping("Jump", "Gamepad", spriteKey: "pad_south");

                Assert.That(InputPromptService.Resolver, Is.SameAs(binder));

                // Keyboard device activation updates ActiveControlScheme to Keyboard&Mouse.
                Assert.That(binder.UpdateActiveDevice(addedKeyboard), Is.True);
                Assert.That(InputPromptService.ActiveControlScheme,
                    Is.EqualTo(InputSystemPromptBinder.ControlSchemeKeyboardMouse));

                Assert.That(InputPromptService.TryResolvePrompt("Jump", null, out var kbJump), Is.True);
                Assert.That(kbJump.SpriteKey, Is.EqualTo("kb_space"));
                Assert.That(kbJump.FallbackText, Is.Not.Null.And.Not.Empty);

                // Unmapped action with valid InputAction still resolves human-readable binding display string.
                Assert.That(InputPromptService.TryResolvePrompt("Fire", null, out var kbFire), Is.True);
                Assert.That(kbFire.SpriteKey, Is.Null);
                Assert.That(kbFire.FallbackText, Is.Not.Null.And.Not.Empty);

                // Specific Xbox scheme resolves xbox_a; DualShock falls back to generic Gamepad mapping pad_south.
                InputPromptService.ActiveControlScheme = InputSystemPromptBinder.ControlSchemeXbox;
                Assert.That(InputPromptService.TryResolvePrompt("Jump", null, out var xboxJump), Is.True);
                Assert.That(xboxJump.SpriteKey, Is.EqualTo("xbox_a"));

                InputPromptService.ActiveControlScheme = InputSystemPromptBinder.ControlSchemeDualShock;
                Assert.That(InputPromptService.TryResolvePrompt("Jump", null, out var psJump), Is.True);
                Assert.That(psJump.SpriteKey, Is.EqualTo("pad_south"));

                // Disabling binder unregisters it as global resolver.
                binder.enabled = false;
                Assert.That(InputPromptService.Resolver, Is.Null);
            }
            finally
            {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(addedKeyboard);
                UnityEngine.InputSystem.InputSystem.RemoveDevice(addedGamepad);
                Object.DestroyImmediate(hostObject);
                Object.DestroyImmediate(asset);
                InputPromptService.Resolver = previousResolver;
                InputPromptService.ActiveControlScheme = previousScheme;
            }
        }
    }
}
