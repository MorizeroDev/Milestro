# Unity components and events

[English](components.md) | [简体中文](../../zh/reference/components.md)

This page is the compact component/API index. Task guides contain the usage
recipes and parameter explanations.

## Choose a component

All components in this table live in `Milestro.Components` and can be added via
**Add Component → Milestro**. `TextBlock` and `TextLabel` automatically attach
their producer configuration component on the same GameObject; see their
sections below.

| What you want to do | Component to add |
| --- | --- |
| Display dialogue, paragraphs, rich text, links, Ruby, or vertical text | `TextBlock` (automatically attaches `TextBlockRenderTextureProducer` for content, fonts, styles, and parser settings) |
| Display a single-line plain-text UI label | `TextLabel` |
| Let users type or edit text | `TextInput` |
| Present a single-select dropdown with a scrollable popup | `MilestroDropdown` |
| Display paragraphs, rich text, or vertical text in 3D world space | `WorldSpaceTextBlock` |
| Make links on a `WorldSpaceTextBlock` clickable via 3D raycasts | `WorldSpaceTextBlockLinkRaycaster` |
| Display a single-line plain-text label in 3D world space | `WorldSpaceTextLabel` |
| Batch child world-space text renderers sharing a material and atlas page | `WorldSpaceTextBatch` |
| Tell Unity's layout system how much space a `TextBlock` needs | `TextBlockLayoutElement` |
| Reveal paragraph text character by character without re-laying out, with `<wait>`, `<speed>`, and `<event>` tags | `TextBlockTypewriter` |
| Automatically spawn and pool interactive UI prefabs over `TextBlock` `<placeholder>` boxes | `TextBlockPrefabHost` |
| Connect `TextBlock` or `TextInput` to Unity uGUI scrollbars | `TextScrollbar` |
| Use a `ScrollRect` with Milestro wheel animation and Elastic overscroll | `MilestroScrollRect` |
| Add keyboard/controller link navigation and screen-reader nodes to `TextBlock` | `TextBlockAccessibility` |
| Add screen-reader value and editing announcements to `TextInput` | `TextInputAccessibility` |

## `TextBlock`

`TextBlock` is a uGUI `Graphic`. It automatically creates or discovers a
**`TextBlockRenderTextureProducer`** (also in `Milestro.Components`) on the same
GameObject. Content, fonts, styles, and the rich-text parser live on the
producer; `TextBlock` presents its output.

Public surface:

| Member | Type | Purpose |
| --- | --- | --- |
| `Text` | `string` | Shortcut property forwarding to `producer.content` |
| `onLinkClicked` | `LinkClickedEvent` | Click activation for an `<a>` range |
| `onLinkHoverChanged` | `LinkHoverEvent` | Pointer enter/leave for a link |
| `linkHoverColor`, `linkHoverUnderlineColor`, `linkHoverUnderlineThickness` | settings | Hover feedback |
| `linkHoverCursorEnabled`, `linkHoverCursor`, `linkHoverCursorHotspot`, `linkHoverCursorMode` | settings | Cursor feedback |
| `scrollElastic` | `ScrollElasticSettings` | Presentation-only overscroll |
| `GetScrollPercent()`, `GetScrollPercentX/Y()` | methods | Current normalized position |
| `ScrollToPercent(Vector2, bool)`, `ScrollToPercentX/Y(float, bool)` | methods | Programmatic scrolling |
| `TryGetScrollState(out TextScrollState)` | method | Logical offset, viewport, and content size |
| `TryGetPlaceholderGeometrySnapshot(out ...)` | method | Inline placeholder box geometry |
| `TryGetElementGeometryById(string, out ...)` | method | Content and Canvas geometry for an element `id` |

Configure styles and parsers on the automatically attached producer:

```csharp
using Milestro.Components;

var producer = textBlock.GetComponent<TextBlockRenderTextureProducer>();
producer.content = "Text";
```

See [Text and basic styling](../guides/text.md) and
[Layout engine parameters](layout-engine.md).

## `TextInput`

`TextInput` is a `RenderTextureGraphic` and an editable text component. It owns
an internal native `EditableText`; do not add a child `TMP_InputField` or a manual
`EditableText` MonoBehaviour.

### Events

| Member | Type | Payload |
| --- | --- | --- |
| `onValueChanged` | `UnityEvent<string>` | Canonical committed text |
| `onEndEdit` | `UnityEvent<string>` | Final text when editing ends |
| `onSubmit` | `UnityEvent<string>` | Submitted text |
| `onFocusGained` | `UnityEvent` | Focus acquired |
| `onFocusLost` | `UnityEvent` | Focus lost |
| `onTouchScreenKeyboardStatusChanged` | `TouchScreenKeyboardEvent` | `TouchScreenKeyboard.Status` |

### Properties

- Text and editing: `Text`, `SetTextWithoutNotify(string)`, `Focus()`, `Blur()`,
  `isFocused`, `isComposing`, `hasSelection`, `selectionStart`, `selectionEnd`,
  `caretPosition`, `SelectAll()`, `MoveCaretToEnd()`, `Submit()`, `Focus(bool)`
- Appearance: `size`, `fontFamilies`, `textColor`, `caretColor`, `caretWidth`,
  `hideCaret`, `selectionColor`, `textAlignment`, `lineMode`, `wrapMode`,
  `textOverflow`, `ellipsisString`, `locale`, `srgb`
- Form: `placeholder`, `characterLimit`, `contentType`, `characterValidation`,
  `keyboardType`, `readOnly`, `maskInput`, `maskChar`, `isPassword`,
  `allowCopy`, `selectionEnabled`, `submitOnEnter`, `interactable`, `editKeyFilter`
- Scroll: `smoothScroll`, `scrollTweenDurationSeconds`, `scrollElastic`,
  `GetScrollPercent*`, `ScrollToPercent*`, `TryGetScrollState`
- Mobile: `shouldHideMobileInput`, `shouldHideSoftKeyboard`, `touchScreenKeyboard`
- Validation: `onValidateInput`, `onValidateEdit`

See [Input and IME](../guides/input.md).

## `MilestroDropdown`

`MilestroDropdown` is a `Selectable` with text-only options and an index-based
committed value. Its public surface is `options`, `optionCount`,
`GetOptionText`, `SetOptions`, `ClearOptions`, `SetOptionText`, `value`,
`SetValueWithoutNotify`, `onValueChanged`, `Show`, `Hide`, and `isExpanded`.
Presentation references are `captionText`, `placeholderText`, `placeholder`,
`template`, and `maxVisibleItems`.

List replacement is silent. Actual value changes notify once; candidate
highlight and cancellation do not change the committed value. See
[Dropdown](../guides/dropdown.md) for initialization, translation refresh,
input, and popup layout.

## `TextLabel` components

### `TextLabel`

Works with `RectTransform`, `RawImage`, and an automatically used
**`TextLabelRenderTextureProducer`** (also in `Milestro.Components`, holding
single-line content, style, and `ILayoutElement` settings).

| Member | Purpose |
| --- | --- |
| `Text`, `TextColor` | Convenience property accessors |
| `SetContent(string, Color)` | Update both values together |
| `Configure(string, float, TextLabelHorizontalAlign, Color)` | Set content, size, alignment, and color |

For all parameters, access `TextLabelRenderTextureProducer` directly. See
[TextLabel](../guides/text-label.md).

### `WorldSpaceTextLabel`

Exposes `text`, `fontFamily`, `fontSize`, `fontWeight`, `color`,
`textureSizePixels`, `pixelsPerUnit`, `rectOffset`, alignment, width/height
modes, auto font size, material, and renderer settings. It also exposes:

- `PrepareTextUtf8NoAlloc(int capacity)`
- `SetTextUtf8NoAlloc(byte[] buffer, int offset, int length)`

## World-space components

### `WorldSpaceTextBlock`

Public settings:

- `textureSizePixels`
- `pixelsPerUnit`
- `material`
- `texturePropertyName`
- `disableRendererWhenNoOutput`

Automatically creates and uses `TextBlockRenderTextureProducer`
(`Milestro.Components`). See [World-space text](../guides/world-space.md).

### `WorldSpaceTextBlockLinkRaycaster`

Add this component manually to a `WorldSpaceTextBlock` when you want its `<a>`
links to be clickable in 3D space (`WorldSpaceTextBlock` does not add it
automatically). It raycasts against the text quad or an attached `Collider` and
exposes `onLinkClicked`, `onLinkActivated`, `TryRaycastLink`, and
`TryClickLink`.

### `WorldSpaceTextBatch`

- `BatchedRendererCount`
- `BatchedTextCount`
- `Rebuild()`

Combines child world-space renderers that share a material and atlas page.
Enable the render-surface atlas before creating text for the largest benefit.
See [Rendering, batching, and backends](rendering.md#draw-call-batching).

## Layout, playback, and scrolling helpers

### `TextBlockLayoutElement`

- `widthMode`: `Fixed`, `MaxContent`, `FitContent`
- `heightMode`: `Fixed`, `Auto`
- `forwardPointerScrollToParent`
- `layoutPriority`

### `TextBlockTypewriter`

Add alongside `TextBlock` or `WorldSpaceTextBlock` when you want character-by-character
dialogue reveal without re-laying out the text, including `<wait>`, `<speed>`,
and `<event>` narrative tags. For a runnable dialogue controller, see
[Build a visual-novel dialogue box (typewriter)](../guides/typewriter-dialogue.md).

### `TextBlockPrefabHost`

Add to a `TextBlock` when you want Milestro to spawn, position, clip, and pool
interactive UI prefabs over `<placeholder width="24" height="24" key="coin-icon"/>`
boxes by `key`.

### `TextScrollbar`

Assign exactly one target (`TextBlock` or `TextInput`) and optional horizontal and
vertical Unity `Scrollbar` references. It hides bars without overflow and keeps
their values synchronized.

### `MilestroScrollRect`

Derives from `ScrollRect`. Adds:

- `scrollElastic`
- `scrollWheelStepPixels`
- `smoothScroll`
- `scrollTweenDurationSeconds`
- `GetLogicalNormalizedPosition`, `SetLogicalNormalizedPosition`
- logical horizontal/vertical get/set helpers
- `new content` returning the logical content RectTransform

## Event payloads

All event payloads live in `Milestro.Events`:

| Type | Fields |
| --- | --- |
| `LinkClickedEventArgs` | `Href`, `Id` |
| `LinkHoverEventArgs` | `Href`, `Id`, `Hovered` |

`TouchScreenKeyboardEvent` is a `UnityEvent<TouchScreenKeyboard.Status>`.

Event properties are getter-only; subscribe with `AddListener` and remove with
`RemoveListener`.

## Low-level managed wrappers

These are not scene components. Dispose them with `using` or `Dispose()` when
you create them directly.

### `Milestro.Skia.TextLayout`

| Type | Purpose |
| --- | --- |
| `TextStyle` | Native text run style |
| `ParagraphStyle` | Native paragraph style |
| `ParagraphBuilder` | Build a native paragraph |
| `Paragraph` | Layout, measure, paint, hit-test, and outline a paragraph |
| `EditableText` | Native-backed editable text model |
| `RubyStyle` | Ruby position, alignment, size, gap, overhang, overflow |
| `StrutStyle` | Native strut metrics |
| `FontCollection` | Font fallback/cache controls |

### `Milestro.Skia`

| Type | Purpose |
| --- | --- |
| `FontRegistry` | Register and inspect fonts |
| `Canvas` | Native Skia drawing target |
| `UnityAutoRenderTextureSurface` | Render-target backend selection |

### `Paragraph` query surface

`Height`, `LongestLine`, `MinIntrinsicWidth`, `MaxIntrinsicWidth`, `Layout`,
`Paint`, `SplitGlyph`, `ToPath`, and `ToSDF` are the main low-level operations.

### `EditableText` query and edit surface

`Text`, `Cursor`, `Selection`, `SetViewport`, `SetSoftWrap`, `MaskInput`,
`Focused`, `SetTextOverflow`, `InsertText`, composition/commit, undo/redo,
selection movement, `HitTest`, `EnsureCaretVisible`, `GetCaretRect`,
`GetCompositionRect`, `GetMetrics`, `GetLineCount`, and `GetLineMetrics`.

See [Layout engine parameters](layout-engine.md#low-level-paragraph-api) for a
build example.
