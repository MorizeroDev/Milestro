# TextInput accessibility design

[English](accessibility-design.md) | [简体中文](../../zh/development/accessibility-design.md)

`Milestro.Components.TextInputAccessibility`
(`apps/unity-plugins/Milestro/Components/TextInputAccessibility.cs`) publishes
the accessibility node and spoken announcements for `TextInput`, exposing its
value and editing state and announcing caret and selection changes alongside
`TextBlockAccessibility`'s static text and link nodes.

## Platform model and Unity capabilities

UIA, Apple Accessibility, ATK, Android, and Web text controls expose role/value/state,
structured selection, assistive-technology editing actions, and value/selection/caret/IME
event streams. Unity 6000.3's built-in `UnityEngine.Accessibility` module (gated by
`MILESTRO_UNITY_ACCESSIBILITY`) provides:

| Unity API | Capability |
| --- | --- |
| `TextField` / `SearchField` role | Identity |
| `label` / `hint`, `string value` | Name, guidance, and the only structured text value |
| `Disabled` / `Selected` / `Expanded` state | Limited state flags (`Disabled` / `Selected` / `Expanded`); read-only is conveyed through `hint`, and passwords through a masked `value` |
| `frame` / `frameGetter` | Screen-space rect |
| `isFocused`, `focusChanged` | Screen-reader focus tracking |
| `invoked` / `dismissed` | Requests to enter or leave editing |
| `allowsDirectInteraction` | Touch pass-through to the caret while editing |
| `SendAnnouncement(string)` | Spoken announcements |

Unity 6000.3's Accessibility module exposes value, state, screen rect, and
announcements. Caret, selection, and value changes are spoken through
`SendAnnouncement`; structured caret/selection, granular movement notifications,
insert/delete semantics, and assistive-technology text mutation depend on the
native bridges described below.

## Node publication

`TextInputAccessibility` lives on the same GameObject as `TextInput` and compiles
on Unity 6000.3+ when the Accessibility module is present. Without the module, it
keeps navigation and logs a warning like `TextBlockAccessibility`. Its label,
announcement templates, and text echo limit are serialized so projects can
localize them.

- One root-level `TextField` node per `TextInput`; every input uses the
  `TextField` role.
- `label` falls back in order: serialized label, uGUI `Text` placeholder,
  GameObject name.
- `value` is the committed text; when `maskInput` is set, one mask character is
  published per grapheme cluster so length is exposed while contents stay hidden.
- `state` is `Selected` while editing; read-only is expressed through `hint`;
  multiline has no matching state flag.
- `frameGetter` returns the screen-space rect; `allowsDirectInteraction` is `true` while editing.
- `invoked` enters the same editing path as pointer focus; `dismissed` ends editing
  and clears EventSystem selection.

Announcements follow the `TextInput` editing snapshot independently of
screen-reader `focusChanged` events.

## Snapshot diffing and announcements

Each frame compares `Text`, `Cursor.Utf16Offset`, selection UTF-16 range,
composition state, and dispatcher focus state:

- Editing begin / end: announces "editing" / "editing ended".
- Value changed: announces inserted or removed text from a common-prefix/suffix
  diff, or a grapheme-cluster count when longer than the echo limit.
- Caret moved without selection: chooses a single-character, line, or word echo
  from the UTF-16 offset delta; keyboard and pointer movement share the same path.
- Selection changed: announces selected text when short, otherwise a
  grapheme-cluster count; collapsing a selection without moving the caret emits no
  separate announcement.
- IME preedit is silent; committed text goes through the value-diff path.
- Password value changes announce one localized password character; masked
  selection still reports a grapheme count, and both the node value and
  announcements use masked information.

At most one announcement is generated per frame and sent immediately, with no
rate limiter or per-category coalescing.

## Limitations

Structured selection, assistive-technology text editing, and Braille
caret/selection frames require native bridges such as Android
`AccessibilityNodeInfo` extras and the iOS `UIAccessibility` text-input protocol;
these spoken announcements can be replaced with structured data once a bridge is
available without changing the component model. The current release publishes
`TextField` nodes with value, state, screen rect, and announcements;
`SearchField`, multiline hints, and disabled-state mapping are not mapped yet.
While enabled, `value` synchronizes every
frame, which may cause some screen readers to re-read it on focus.
