# Unity components and events

[English](components.md) | [简体中文](../../zh/reference/components.md)

This page is the compact component/API index. Task guides contain the usage
recipes and parameter explanations.

## Choose a component

| Component | Namespace | Use it for |
| --- | --- | --- |
| `TextBlock` | `Milestro.Components` | UI paragraph rendering, rich text, links, Ruby, scrolling |
| `TextBlockRenderTextureProducer` | `Milestro.Components.Internal` | Content and style configuration for `TextBlock` |
| `TextLabel` | `Milestro.Components` | Single-line UI label |
| `WorldSpaceTextBlock` | `Milestro.Components` | Paragraph or rich text in world space |
| `WorldSpaceTextLabel` | `Milestro.Components` | Single-line label in world space |
| `WorldSpaceTextBatch` | `Milestro.Components` | Batch compatible world-space text renderers |
| `TextInput` | `Milestro.Components` | Editable UI text field |
| `MilestroDropdown` | `Milestro.Components` | Single-select UI option with a scrollable popup |
| `TextBlockLayoutElement` | `Milestro.Components` | Content-based sizing for `TextBlock` |
| `TextScrollbar` | `Milestro.Components` | Connect `TextBlock`/`TextInput` to uGUI scrollbars |
| `MilestroScrollRect` | `Milestro.Components` | `ScrollRect` with Milestro wheel/Elastic behavior |
| `TextBlockAccessibility` | `Milestro.Components` | Keyboard/controller link navigation and screen-reader nodes |
| `TextInputAccessibility` | `Milestro.Components` | Screen-reader value and editing announcements |

## `TextBlock`

`TextBlock` is a uGUI `Graphic`. It creates or discovers a
`TextBlockRenderTextureProducer` on the same GameObject. The producer is the
source of content and style; `TextBlock` presents its output.

Public surface:

| Member | Type | Purpose |
| --- | --- | --- |
| `onLinkClicked` | `LinkClickedEvent` | Click activation for an `<a>` range |
| `onLinkHoverChanged` | `LinkHoverEvent` | Pointer enter/leave for a link |
| `linkHoverColor`, `linkHoverUnderlineColor`, `linkHoverUnderlineThickness` | settings | Hover feedback |
| `linkHoverCursorEnabled`, `linkHoverCursor`, `linkHoverCursorHotspot`, `linkHoverCursorMode` | settings | Cursor feedback |
| `scrollElastic` | `ScrollElasticSettings` | Presentation-only overscroll |
| `GetScrollPercent()`, `GetScrollPercentX/Y()` | methods | Current normalized position |
| `ScrollToPercent(Vector2, bool)`, `ScrollToPercentX/Y(float, bool)` | methods | Programmatic scrolling |
| `TryGetScrollState(out TextScrollState)` | method | Logical offset, viewport, and content size |

Configure the producer with:

```csharp
var producer = textBlock.GetComponent<TextBlockRenderTextureProducer>();
producer.content = "Text";
```

See [Text, fonts, and rich text](../guides/text.md) and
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

- Text: `Text`, `SetTextWithoutNotify(string)`, `Submit()`
- Appearance: `size`, `fontFamilies`, `textColor`, `caretColor`, `caretWidth`,
  `selectionColor`, `textAlignment`, `lineMode`, `wrapMode`, `textOverflow`,
  `ellipsisString`, `locale`, `srgb`
- Form: `placeholder`, `characterLimit`, `contentType`, `characterValidation`,
  `keyboardType`, `readOnly`, `maskInput`, `maskChar`, `isPassword`,
  `allowCopy`, `selectionEnabled`, `submitOnEnter`
- Scroll: `smoothScroll`, `scrollTweenDurationSeconds`, `scrollElastic`,
  `GetScrollPercent*`, `ScrollToPercent*`, `TryGetScrollState`
- Mobile: `shouldHideMobileInput`, `touchScreenKeyboard`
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

Requires a `RectTransform`, `RawImage`, and `TextLabelRenderTextureProducer`.

| Member | Purpose |
| --- | --- |
| `Text`, `TextColor` | Convenience property accessors |
| `SetContent(string, Color)` | Update both values together |
| `Configure(string, float, TextLabelHorizontalAlign, Color)` | Set content, size, alignment, and color |

For all parameters, access the `TextLabelRenderTextureProducer` directly. See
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

The producer is created automatically and uses the same
`TextBlockRenderTextureProducer` API. See [World-space text](../guides/world-space.md).

### `WorldSpaceTextBatch`

- `BatchedRendererCount`
- `BatchedTextCount`
- `Rebuild()`

The batch combines compatible child renderers. Enable the render-surface atlas
before creating text for the largest benefit. See
[Rendering, batching, and backends](rendering.md#draw-call-batching).

## Layout and scrolling helpers

### `TextBlockLayoutElement`

- `widthMode`: `Fixed`, `MaxContent`, `FitContent`
- `heightMode`: `Fixed`, `Auto`
- `forwardPointerScrollToParent`
- `layoutPriority`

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

| Type | Namespace | Purpose |
| --- | --- | --- |
| `TextStyle` | `Milestro.Skia.TextLayout` | Native text run style |
| `ParagraphStyle` | `Milestro.Skia.TextLayout` | Native paragraph style |
| `ParagraphBuilder` | `Milestro.Skia.TextLayout` | Build a native paragraph |
| `Paragraph` | `Milestro.Skia.TextLayout` | Layout, measure, paint, hit-test, and outline a paragraph |
| `EditableText` | `Milestro.Skia.TextLayout` | Native-backed editable text model |
| `RubyStyle` | `Milestro.Skia.TextLayout` | Ruby position, alignment, size, gap, overhang, overflow |
| `StrutStyle` | `Milestro.Skia.TextLayout` | Native strut metrics |
| `FontRegistry` | `Milestro.Skia` | Register and inspect fonts |
| `FontCollection` | `Milestro.Skia.TextLayout` | Font fallback/cache controls |
| `Canvas` | `Milestro.Skia` | Native Skia drawing target |
| `UnityAutoRenderTextureSurface` | `Milestro.Skia` | Render-target backend selection |

### `Paragraph` query surface

`Height`, `LongestLine`, `MinIntrinsicWidth`, `MaxIntrinsicWidth`, `Layout`,
`Paint`, `SplitGlypl`, `ToPath`, and `ToSDF` are the main low-level operations.

### `EditableText` query and edit surface

`Text`, `Cursor`, `Selection`, `SetViewport`, `SetSoftWrap`, `MaskInput`,
`Focused`, `SetTextOverflow`, `InsertText`, composition/commit, undo/redo,
selection movement, `HitTest`, `EnsureCaretVisible`, `GetCaretRect`,
`GetCompositionRect`, `GetMetrics`, `GetLineCount`, and `GetLineMetrics`.

See [Layout engine parameters](layout-engine.md#low-level-paragraph-api) for a
build example.
