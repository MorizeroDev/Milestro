# Input and IME

[English](input.md) | [简体中文](../../zh/guides/input.md)

`Milestro.Components.TextInput` is the editable text component. It handles
text entry, selection, and IME input for you.

Read [Add your first input field](../getting-started/first-input.md) for the
minimal scene setup. This page covers the parameters and behavior.

## Required setup

- Exactly one active `EventSystem` in the scene.
- `InputSystemUIInputModule` for editable focus.
- `com.unity.inputsystem` `1.16.0` or later.
- Active Input Handling set to **Input System Package (New)** or **Both**.

Use `InputSystemUIInputModule` for editing. `StandaloneInputModule` can provide
ordinary uGUI navigation, but it cannot focus a Milestro input field for editing.

## Component parameters

### Appearance

| Property | Purpose |
| --- | --- |
| `size` | Font size |
| `fontFamilies` | Ordered font-family list; defaults to `system-ui` |
| `textColor` | Text color |
| `caretColor`, `caretWidth`, `blinkInterval` | Caret appearance |
| `selectionColor`, `selectionEnabled` | Selection behavior |
| `textAlignment` | `Left`, `Center`, or `Right` |
| `lineMode` | `SingleLine` or `MultiLine` |
| `wrapMode` | `Wrap` or `NoWrap`; single-line forces `NoWrap` |
| `textOverflow`, `ellipsisString` | Overflow behavior |
| `locale` | Locale for shaping and fallback |
| `srgb` | Selects linear or gamma color space for the input surface |

### Form behavior

| Property | Purpose |
| --- | --- |
| `Text` | Canonical committed value |
| `SetTextWithoutNotify(string)` | Change the value without firing `onValueChanged` |
| `placeholder` | Separate uGUI `Graphic` shown while empty |
| `characterLimit` | Maximum Unicode scalar count, not a grapheme-cluster count; `0` is unlimited |
| `contentType` | Standard, autocorrected, numeric, alphanumeric, name, email, password, PIN, or custom |
| `characterValidation` | Built-in character filter; setting it changes `contentType` to `Custom` |
| `keyboardType` | `TouchScreenKeyboardType` passed to mobile/keyboard providers |
| `readOnly` | Prevents editing while retaining focus, caret navigation, and selection |
| `maskInput`, `maskChar`, `isPassword` | Password-style display |
| `allowCopy` | Allows copying the selected value |
| `submitOnEnter` | In multiline mode, Enter submits instead of inserting a newline; Shift+Enter inserts a newline |
| `smoothScroll`, `scrollTweenDurationSeconds` | Caret-following and wheel scroll animation |
| `shouldHideMobileInput` | Hides the platform-native input box and edits the Unity field directly |

`TextInput` also exposes `Submit()`. Submission retains focus; your listener may
move focus or close the form, which then produces the normal `onEndEdit` and
`onFocusLost` sequence.

### Focus, selection, and read-only state

These settings control different behavior; there is no separate TMP-style
`interactable` state to reproduce:

- `readOnly = true` still allows focus, caret navigation, range selection, and
  copying when `selectionEnabled` and `allowCopy` allow them. It rejects edits
  and submission and does not open the mobile soft keyboard.
- `selectionEnabled = false` disables range selection, not focus or editing.
  The caret and mobile keyboard remain available, and copying still requires a
  selection permitted by `allowCopy`.
- `enabled = false`, or an inactive GameObject, rejects dispatcher focus and
  closes the soft keyboard. Disabling an already focused input ends that
  session once. Re-enable it and select it through the normal `EventSystem`
  path to focus it again.

Pointer selection and programmatic uGUI selection enter editing directly. There
is no intermediate selected-but-not-editing state for ordinary mouse, touch, or
programmatic selection.

## Events

| Event | Payload | When it fires |
| --- | --- | --- |
| `onValueChanged` | `string` | After the committed canonical value changes |
| `onEndEdit` | `string` | A focus session ends with the final value |
| `onSubmit` | `string` | Single-line Enter, submitted multiline Enter, mobile Done, or `Submit()` |
| `onFocusGained` | none | The input acquires dispatcher focus |
| `onFocusLost` | none | The input loses dispatcher focus |
| `onTouchScreenKeyboardStatusChanged` | `TouchScreenKeyboard.Status` | Soft keyboard status transition |

The event fields are getter-only `UnityEvent` instances. Use `AddListener` and
`RemoveListener` at runtime. Inspector listeners are serialized with the scene
or prefab; runtime listeners must be registered again after a domain reload.

Callbacks observe committed state. `onValueChanged` runs after `Text` already
contains the canonical value. Assigning the same value does not invoke it.
Assigning a different value invokes it once, even while the component is
disabled or inactive. `SetTextWithoutNotify`, deserialization, scene loading,
and inspector validation are silent.

IME preedit is not committed into `Text` and does not raise `onValueChanged`.
An actual session end sends its final snapshot through `onEndEdit` once, then
raises `onFocusLost`. A submit listener may close, disable, destroy, switch, or
reopen inputs without allowing the old session's cleanup to close the new one.

## Validation

When text is inserted, validation runs in this order:

1. Line canonicalization for the current `lineMode`.
2. Per-scalar insertion filtering: Milestro checks remaining capacity against
   `characterLimit` (if `> 0`) before each scalar, runs built-in
   `characterValidation` (and PIN digit rules), then invokes `onValidateInput`
   when assigned. Invalid or disallowed scalars (and `\n` in `SingleLine`) are
   dropped; only accepted scalars count toward `characterLimit`.
3. If no scalars are accepted, insertion stops without invoking
   `onValidateEdit`.
4. Otherwise, `onValidateEdit` (when assigned) validates the complete proposed
   edit.

### `onValidateInput`

```csharp
input.onValidateInput = (proposedText, charIndex, codePoint) =>
{
    // Return the accepted code point, a replacement code point, or 0.
    return codePoint == ' ' ? codePoint : 0;
};
```

This callback is scalar-based. A ZWJ emoji produces several callbacks,
including its joiner code points, so it is not delivered atomically.

### `onValidateEdit`

Use `onValidateEdit` when a complete sequence or paste must be accepted or
rejected as one edit:

```csharp
using Milestro.Model;

input.onValidateEdit = edit =>
    edit.InsertedText == "👨‍👩‍👧‍👦"
        ? TextInputEditResult.Reject()
        : TextInputEditResult.Accept();
```

`TextInputEditContext` exposes:

- `CurrentText`
- `ProposedText`
- `InsertedText`
- `SelectionStart`, `SelectionEnd`, `HasSelection`
- `Source` (`Typing`, `Paste`, `ImeCommit`, or `Programmatic`)

`TextInputEditResult.Accept()` accepts, `Reject()` leaves the value and
selection unchanged, and `Replace(text)` substitutes the complete candidate.
The replacement still passes through canonicalization, limits, and built-in
validation, but `onValidateEdit` is not called recursively.

Changing limits, content rules, or `onValidateInput` revalidates the current
value and clears undo history so old edits cannot restore disallowed text. IME
preedit remains unrestricted until commit.

## Presets and custom rules

`contentType` selects a preset:

- `Standard`, `Autocorrected`, `Custom`
- `IntegerNumber`, `DecimalNumber`, `Alphanumeric`
- `Name`, `EmailAddress`
- `Password`, `Pin`

Numeric validation uses ASCII digits, an optional leading minus, and `.` for
decimals. PIN accepts digits only. Name validation accepts Unicode letters and
combining marks and capitalizes word starts. Email validation filters characters
and duplicate `@`/adjacent dots; validate the complete address on submission.

Built-in filtering only constrains editing form. Empty text, a leading `-` in
Integer/Decimal input, and intermediate Decimal states such as `.` and `-.` pass
editing-time filtering, so confirm the final value on submit with `TryParse` or
equivalent validation. Formatting and parsing must use a consistent culture; because the decimal
filter always accepts the ASCII period, invariant-culture formatting and
parsing are usually the simplest match.

Password and PIN presets enable masking and disable copying. Presets other than
Standard, Autocorrected, and Custom select single-line input. Overriding
`characterValidation` or `keyboardType` switches `contentType` to `Custom`;
setting a keyboard type does not validate the text.

## Mobile keyboard

On platforms where `TouchScreenKeyboard.isSupported` is true, focusing the
component opens a keyboard session with the current keyboard type,
autocorrection, multiline, masking, and read-only settings.

`characterLimit` counts Unicode scalar values: a supplementary-plane emoji is one
scalar, while a multi-scalar ZWJ emoji consumes multiple units. The managed
layer enforces the limit; `TouchScreenKeyboard` counts by its own platform
rules, so the managed result is authoritative when native snapshots are applied.

`shouldHideMobileInput` defaults to `true`, matching TextMesh Pro's default:

- `true`: hide the platform-native input field; edit the Unity-rendered field
  directly, with text and selection mirrored into the keyboard for context.
- `false`: show the platform-native input field and poll its text back through
  the same canonicalization and validation pipeline.

Android hardware keyboards suppress the soft keyboard in the same way as TMP.
Blurring closes the session; Done submits and closes; Cancel or LostFocus closes
without submitting.

`touchScreenKeyboard` exposes the active `TouchScreenKeyboard` or `null`.
`onTouchScreenKeyboardStatusChanged` fires once for `Visible`, `Done`,
`Canceled`, or `LostFocus`.

## Multi-line behavior

For `TextInputLineMode.MultiLine`:

- `wrapMode = NoWrap` allows horizontal scrolling.
- `wrapMode = Wrap` soft-wraps at the viewport width.
- Enter inserts a newline by default.
- `submitOnEnter = true` makes Enter submit; Shift+Enter inserts a newline.
- Enter used to confirm an IME composition does not submit.

## Gamepad support

`TextInput` responds to EventSystem selection and deselection; dedicated gamepad
navigation and editing are not available yet.

## `TextInput` versus low-level `EditableText`

`Milestro.Skia.TextLayout.EditableText` is the low-level native-backed editing
model. It is useful when building a custom renderer, not as a scene component.
It owns:

- the committed text and caret;
- selection and hit testing;
- undo/redo and composition;
- soft wrap, overflow, masking, viewport, and caret visibility;
- metrics and line metrics for custom drawing.

The component manages the `EditableText` lifecycle, viewport, styling, input focus,
pointer handling, validation, and the Unity events for you. Start with
`TextInput` unless you are implementing a custom text field.

For the API and caret geometry rules, see the [component reference](../reference/components.md)
and [EditableText geometry](../reference/layout-engine.md#editable-text-geometry).
