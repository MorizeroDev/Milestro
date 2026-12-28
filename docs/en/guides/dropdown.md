# Dropdown

[English](dropdown.md) | [简体中文](../../zh/guides/dropdown.md)

`MilestroDropdown` is a single-select uGUI control for settings and other
index-backed choices. It uses `TextLabel` for the caption, placeholder,
arrow, and rows.

## Create and initialize

Choose **GameObject → UI → Milestro Dropdown**. The menu creates a control with
a background, caption, placeholder, arrow, scrollable list template, row text,
selection checkmark, and scrollbar. Keep the template inactive; the component
instantiates it only while the list is open. Add an EventSystem with
`InputSystemUIInputModule` if the scene does not already have one.

Set the complete list and its initial index together. Initialization and list
replacement are silent:

```csharp
using Milestro.Components;
using UnityEngine;

public sealed class QualitySetting : MonoBehaviour
{
    [SerializeField] private MilestroDropdown dropdown;

    private void Awake()
    {
        dropdown.SetOptions(new[] { "Low", "Medium", "High" }, initialIndex: 1);
        dropdown.onValueChanged.AddListener(SaveQuality);
    }

    private void SaveQuality(int index)
    {
        // Map the index to the application's setting and save it here.
    }
}
```

The control copies the supplied strings. `options` is a read-only view;
`optionCount` and `GetOptionText(index)` query it. Duplicate strings remain
distinct indices. A null list becomes empty, and null entries become empty
strings.

## Value and text contract

| Member | Behavior |
| --- | --- |
| `value` | Committed index; a normalized actual change invokes `onValueChanged` once |
| `SetValueWithoutNotify(index)` | Changes the committed index and caption without notification |
| `SetOptions(strings, initialIndex = 0)` | Atomically replaces content, closes the list, discards the candidate, and sends no event |
| `ClearOptions()` | Silently produces an empty list with `value == -1` |
| `SetOptionText(index, text)` | Updates the caption when needed and the matching open row without changing `value` or sending an event |
| `Show()`, `Hide()`, `isExpanded` | Programmatically opens, dismisses, or queries the popup; repeated calls are idempotent |
| `placeholder`, `placeholderText` | Sets the no-selection text and its `TextLabel` presenter |
| `captionText`, `template`, `maxVisibleItems` | Configures presentation and the maximum visible row count |
| `interactable`, `navigation`, `Select()` | Uses the inherited `Selectable` behavior; selecting does not open the list |

For a nonempty list, indices below zero normalize to `-1`, and indices past the
end normalize to the last row. An empty list always has `value == -1`. Explicit
`-1` is a valid no-selection state even when options exist.

Opening starts candidate highlight at the committed value, or at row zero when
no value is selected. Pointer hover and Up/Down navigation move only that
candidate. Confirming closes first and then commits; confirming the existing
value sends no event. Escape, an outside click, and `Hide()` discard the
candidate. Programmatic `value` changes while open also move the candidate so a
later confirmation cannot restore stale state.

On a language change, call `SetOptionText` with the stored row index to refresh
the caption and row text.

## Input and focus

The control responds to uGUI events from the active input module.

- Left click, touch click, or the module's Submit action opens the closed
  control. The same Submit action confirms while open.
- Navigate Up/Down moves the candidate without wrapping and scrolls it into
  view. Other navigation is consumed while open instead of moving the form
  underneath.
- Cancel dismisses without committing. With the default Input System actions,
  Enter submits and Escape cancels. Space submits when the project's Submit
  action includes it.
- `ScrollRect` handles wheel and drag input. Its drag threshold suppresses a
  row click after a scroll gesture.
- A full-canvas blocker consumes the outside click that closes the popup. A
  later click can operate the underlying control.
- Normal confirmation and cancellation restore the EventSystem selection to
  the dropdown only when no other object has acquired selection.

One popup is open per root canvas. Disabling interaction, blocking raycasts,
deactivating, destroying, replacing options, or opening another dropdown cleans
up the popup without sending a value event. Moving or resizing the control or
changing its display geometry safely closes the popup rather than leaving a
detached clickable list.

## Popup layout and styling

The popup is re-parented to the root screen-space canvas, outside the settings
row's masks, with an overriding sorting canvas. Its own viewport clips rows.
Placement uses root-canvas coordinates and the screen safe area, opens upward
when that has more useful space, clamps horizontal and vertical extents, and
shrinks the viewport so every row remains scrollable. Screen Space Overlay,
Screen Space Camera, nested canvases, and scaled canvases are supported. World
Space Canvas is not supported.

The default template reserves eight rows and uses fixed-size, single-line
`TextLabel`; long strings are clipped at the caption or row bounds. Configure
caption and row styles independently through their
`TextLabelRenderTextureProducer` components. Duplicate the generated hierarchy
when creating a prefab so its internal row prototype and `ScrollRect` references
are preserved.

The list builds one row per option on open and updates text only on explicit
changes. It is a non-virtualized list suited to typical short-to-medium option
lists; measure performance on your target platform for large lists.

## Platform status and controller support

Safe area, touch, and performance on physical mobile devices need testing on the
target device.

Controllers currently work through shared uGUI actions; dedicated controller
support, including device verification, is still to be built.
