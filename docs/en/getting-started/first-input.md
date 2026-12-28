# Add your first input field

[English](first-input.md) | [简体中文](../../zh/getting-started/first-input.md)

> **Prerequisites checklist (not needed for `TextBlock`, required for editable `TextInput`):**
> 1. Install `com.unity.inputsystem` **`1.16.0` or later**;
> 2. Keep exactly one active `EventSystem` in the scene using **`InputSystemUIInputModule`**;
> 3. Set **Player Settings → Active Input Handling** to **Input System Package (New)** or **Both**.

`Milestro.Components.TextInput` is the editable uGUI input component. It owns
the caret, selection, IME composition, clipboard shortcuts, scrolling, and
mobile soft keyboard. Add `TextInput` directly; `EditableText` is its internal
editing object, not a scene component.

## 1. Configure and verify the EventSystem

1. If the scene does not have an `EventSystem` yet, create one with
   **GameObject → UI → Event System**.
2. Select the `EventSystem` and confirm it uses **`InputSystemUIInputModule`**:
   - If it still has the legacy `StandaloneInputModule`, click **Replace with
     InputSystemUIInputModule** in the Inspector (`TextInput` cannot focus and
     receive typing under `StandaloneInputModule`).
3. Confirm no duplicate active `EventSystem` exists in the scene.

If you cannot type after completing the steps below, check `InputSystemUIInputModule`
and the checklist above first. For advanced focus diagnostics, see
[Troubleshooting: `TextInput` cannot receive focus or typing](troubleshoot.md#textinput-focus);
for underlying architecture, see [Hybrid input](../development/hybrid-input.md).

## 2. Create the input field

1. Create a UI GameObject under a Canvas.
2. Add **Milestro** → **Text Input**.
3. Set its `RectTransform` size, for example `600 × 80`.
4. Set `Size`, `Text Color`, and `Caret Color` in the inspector.
5. Leave `Line Mode` as `Single Line` for a one-line field.

`TextInput` automatically creates and owns the internal editable text block. You
do not add a separate `EditableText` component, a child `Text`, or a child
`TMP_InputField`; the component renders its own value, caret, and selection.

The optional `Placeholder` field accepts a separate uGUI `Graphic`, such as a
`TextBlock` or a Unity `Text` component. Place it inside the input's bounds and
disable its raycast target; Milestro controls whether it is visible.

## 3. Subscribe to events

Create `FirstInput.cs` and attach it to the input GameObject:

```csharp
using Milestro.Components;
using UnityEngine;

public sealed class FirstInput : MonoBehaviour
{
    [SerializeField] private TextInput input = null;

    private void OnEnable()
    {
        input.onValueChanged.AddListener(HandleValueChanged);
        input.onSubmit.AddListener(HandleSubmitted);
        input.onFocusGained.AddListener(HandleFocusGained);
        input.onFocusLost.AddListener(HandleFocusLost);
    }

    private void OnDisable()
    {
        input.onValueChanged.RemoveListener(HandleValueChanged);
        input.onSubmit.RemoveListener(HandleSubmitted);
        input.onFocusGained.RemoveListener(HandleFocusGained);
        input.onFocusLost.RemoveListener(HandleFocusLost);
    }

    private void HandleValueChanged(string value)
    {
        Debug.Log($"Value changed: {value}");
    }

    private void HandleSubmitted(string value)
    {
        Debug.Log($"Submitted: {value}");
    }

    private void HandleFocusGained()
    {
        Debug.Log("Input focused");
    }

    private void HandleFocusLost()
    {
        Debug.Log("Input lost focus");
    }
}
```

Assign the field and enter Play Mode. Click the field, type, and press Enter.
For a single-line input, Enter submits after any value change from the same
input frame.

## 4. Set and read text from code

`TextInput.Text` is the canonical committed value:

```csharp
input.Text = "Initial value";
var value = input.Text;
```

Assigning a different canonical value invokes `onValueChanged` once. Assigning
the same value does not. Use `SetTextWithoutNotify` for updates that must not
fire the event:

```csharp
input.SetTextWithoutNotify("Initial value");
```

The canonicalization and validation pipeline also applies to programmatic
assignments, so line breaks, invalid UTF-16, character limits, and configured
validation rules still apply.

## 5. Common form settings

The frequently used properties are:

| Setting | Property | Notes |
| --- | --- | --- |
| Character limit | `characterLimit` | `0` means unlimited; counts Unicode scalar values. |
| Preset behavior | `contentType` | Numeric, email, name, password, PIN, and other presets. |
| Keyboard type | `keyboardType` | Passed to the mobile soft keyboard. |
| Read-only | `readOnly` | Prevents editing but keeps the text selectable. |
| Masking | `maskInput`, `maskChar` | Password-style display. |
| Submit on Enter | `submitOnEnter` | Single-line Enter submits automatically; multiline can opt in. |
| Selection | `selectionEnabled` | Enables pointer and keyboard selection. |
| Scrolling | `lineMode`, `wrapMode`, `textOverflow` | Single or multiline, wrapped or horizontal, clip/ellipsis/overflow. |

For custom validation, use `onValidateInput` for per-code-point filtering or
`onValidateEdit` when a complete replacement (including grapheme clusters and
pastes) must be accepted or rejected. See [Input and IME](../guides/input.md).

## 6. Mobile keyboard

On platforms where `TouchScreenKeyboard.isSupported` is true, focusing the
input opens the soft keyboard. `shouldHideMobileInput` defaults to `true`, so
the keyboard edits the Unity-rendered field directly while the extra native
input box stays hidden. Set it to `false` to use the platform-native input box.

Use `onTouchScreenKeyboardStatusChanged` to observe the keyboard session.
Platform behavior when switching focus during active IME composition varies by
OS; see
[Known limitations: IME composition and session control](../reference/limitations.md#hybridinput-ime-composition-and-session-control).
