# Layout and sizing

[English](layout.md) | [简体中文](../../zh/guides/layout.md)

Milestro's paragraph layout is closer to CSS/Skia line layout than to a
TextMesh Pro component with one shared "auto size" switch. The useful mental
model is:

```text
margins -> available content box -> wrap -> alignment -> overflow/scroll
                                      \-> optional auto font size
```

The `RectTransform` supplies the outer size. The producer measures the text and
decides how large the rendered content is. An optional `TextBlockLayoutElement`
tells Unity's layout system how large the box should be.

## Choose a sizing recipe

### Fixed box

Use this for dialogue boxes, HUD panels, and anything with a designed size.

1. Set the `RectTransform` size.
2. Leave `TextBlockLayoutElement` off.
3. Set `wrapMode` to `Wrap` for paragraph text.
4. Choose `textOverflow`:
   - `Clip`: clip at the box.
   - `Ellipsis`: add the configured ellipsis string.
   - `Overflow`: draw outside the box; use this when the producer should remain
     scrollable.

```csharp
using Milestro.Components;
using Milestro.Model;

var producer = textBlock.GetComponent<TextBlockRenderTextureProducer>();
producer.wrapMode = TextBlockWrapMode.Wrap;
producer.textOverflow = TextOverflow.Clip;
producer.paragraphStyle.textAlign = TextAlign.Start;
```

### Box that grows with its content

Add `TextBlockLayoutElement`, choose content-sized axes, and let Unity's
`ContentSizeFitter` or a parent `LayoutGroup` apply the preferred size.

```csharp
using Milestro.Components;
using Milestro.Model;
using UnityEngine.UI;

var layout = textBlock.gameObject.AddComponent<TextBlockLayoutElement>();
layout.widthMode = TextWidthMode.FitContent;
layout.heightMode = TextHeightMode.Auto;

var fitter = textBlock.gameObject.AddComponent<ContentSizeFitter>();
fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
```

The width modes are:

| Mode | Result |
| --- | --- |
| `Fixed` | Keep the assigned outer width; do not resize to text content. |
| `MaxContent` | Grow wide enough to hold the complete unwrapped text on one line. |
| `FitContent` | Tries to fit the parent layout's available width; if the longest unbreakable content plus margins still does not fit, the preferred width can exceed the parent container. |

The height modes are:

| Mode | Result |
| --- | --- |
| `Fixed` | Keep the assigned outer height; do not resize to text content. |
| `Auto` | Grow to the full wrapped height at the final width, including margins and paragraph spacing. |

Use `Fixed` for a designed box width; use `MaxContent` or `FitContent` when the
box should grow with its text (such as chat bubbles or pill labels; see
[Layout engine parameters](../reference/layout-engine.md) for the exact width
formula). With `NoWrap`, `FitContent` and `MaxContent` produce the same
single-line width. With `Wrap`, `FitContent` wraps earlier when the parent is
narrower than the full unwrapped line.

For a content-sized box, leave `ContentSizeFitter.verticalFit` and
`horizontalFit` as `Unconstrained` for axes that should stay fixed. A parent
`LayoutGroup` can consume the `ILayoutElement` values without a fitter.

<a id="vertical-writing-vertical-rl"></a>
### Vertical writing (`vertical-rl` and `vertical-lr`)

Set `producer.paragraphStyle.writingMode` to `WritingMode.VerticalRl` (columns
right to left) or `WritingMode.VerticalLr` (columns left to right) on a Canvas
`TextBlock` or `WorldSpaceTextBlock`. Columns run top to bottom: the box height
constrains wrapping, and extra columns consume physical width. The feature set
and current limits are in [Vertical writing and tate-chu-yoko](vertical-writing.md).

For content sizing on a Canvas `TextBlock`, use `TextBlockLayoutElement`: with
a fixed height (`heightMode = Fixed`, vertical fitter `Unconstrained`),
`widthMode = MaxContent` or `FitContent` sizes the box width to the laid-out
columns; `heightMode = Auto` can also report preferred height for vertical
content. A long unbreakable word stays in one column and overflows along the
column instead of being split at arbitrary character boundaries.

#### First-line indent and alignment

`text-indent` works in `px`, `em`, `%`, zero, and negative values. Only the
paragraph's first column is offset along physical Y: positive values move it
down, and negative values hang it above the start. Soft-wrapped columns and
columns after a hard break start at zero indent.

In finite `Wrap`, a percentage resolves against the content height after
subtracting vertical margins. `NoWrap` and `singleLine` use an infinite
inline extent, so their percentage resolves to zero.

`Start`, `End`, and `Center` align the first column within the space
remaining after the indent; later columns use the full height.
`TextAlign.Justify` distributes free space inside soft-wrapped columns at
whitespace and CJK/Latin break opportunities; hard-break columns, the final
column, `NoWrap`, `singleLine`, and overflowing content keep normal
alignment.

#### Decorations, effects, and baseline shift

Underline and line-through follow the vertical runs, and link hover feedback
works as in horizontal text. Rich-text `<mark>` / `background-color` and
`text-shadow`, as well as `shadows` and `glowColor`/`glowRadius` on
`producer.textStyle`, paint with the final vertical glyph geometry (affecting
painted ink only, while leaving sizing, scrolling, and link hit areas
unchanged).

`<sup>`, `<sub>`, `voffset`, and `voffset-em` keep their usual numeric and
nesting rules. Superscript and positive offsets move toward physical right
(line-over); subscript and negative offsets move toward physical left
(line-under). A shift does not change inline advances but can grow the column
box, the content width, and the scroll range.

## Wrapping, single-line, and overflow

`TextBlock` has two independent controls that are easy to confuse:

- `producer.wrapMode` chooses whether line breaking is allowed.
- `producer.paragraphStyle.singleLine` forces a single-line paragraph.

If `singleLine` is true, it overrides wrapping. `textOverflow` then decides how
the resulting content is presented:

- `Clip` hides pixels outside the viewport.
- `Ellipsis` asks the paragraph to ellipsize. It uses
  `paragraphStyle.ellipsisString` and does not enable auto font size.
- `Overflow` lets content paint outside the viewport and gives `TextBlock` a
  scrollable content range.

`TextBlock` can scroll a fixed viewport with the mouse wheel. Use
`TextScrollbar` to bind a Unity `Scrollbar` to the normalized position, or
read `GetScrollPercentX/Y()` yourself. See [Scrolling](scrolling.md).

## Margins

`producer.margin` is an inset around the paragraph. Each side is a `MarginValue`
with a numeric value and a unit:

- `Px`
- `ContainerPercent`
- `Vw`
- `Vh`
- `Em`

```csharp
using Milestro.Model;

var margin = producer.margin;
margin.Left.Value = 24f;
margin.Left.Unit = MarginUnit.Px;
margin.Right.Value = 24f;
margin.Right.Unit = MarginUnit.Px;
margin.Top.Value = 1.5f;
margin.Top.Unit = MarginUnit.Em;
margin.Bottom.Value = 12f;
margin.Bottom.Unit = MarginUnit.Px;
```

`em` resolves against the effective font size. Percentage and viewport units
resolve against the current container/available size. `Auto` contributes zero
while the content viewport is resolved. A fixed-size horizontal or `vertical-rl`
Canvas `TextBlock` can then place the paragraph in the remaining space. Vertical
X placement uses the complete column-box width, while Y placement uses the
laid-out content bounds, so short text can be centered in a finite-height box.
Auto placement does not change the clip or scroll range.

Rich-text `<p>` blocks also support four physical margins and the `margin`
shorthand. Horizontal left/right margins inset every line; vertical-rl
top/bottom margins inset each column. Block-start/end margins on rich-text `<p>`
add spacing between blocks; use `producer.margin` for the inset around the whole
`TextBlock`.

## Auto font size

Auto font size changes the glyph size to fit the box. It is not the same as
content sizing:

- Content sizing changes the box.
- Auto font size changes the glyphs inside the box.

```csharp
producer.enableAutoFontSize = true;
producer.fontSizeMin = 12f;
producer.fontSizeMax = 48f;
```

The configured `textStyle.size` is the design size. With a fully fixed width
and height, fitting may grow or shrink within the configured min/max range. If
either axis is content-sized, fitting is capped at the design size, so content
sizing can only shrink the glyphs. A wrapped fixed-width box reflows first and
shrinks only when the fixed height cannot contain the result. The detailed
rules are in
[Layout engine parameters](../reference/layout-engine.md#auto-font-size).

Common recipe for a fixed panel title:

```csharp
producer.textStyle.size = 48f;
producer.enableAutoFontSize = true;
producer.fontSizeMin = 24f;
producer.fontSizeMax = 48f;
producer.wrapMode = TextBlockWrapMode.Wrap;
producer.textOverflow = TextOverflow.Clip;
```

Do not use `Ellipsis` and auto font size together when you expect fitting; the
ellipsis path keeps its existing behavior instead of enabling fitting.

## Color gradients

`TextBlock` and `TextInput` can tint the rendered texture with a `TextGradient`.
The gradient is baked into the display mesh, so changing it does not rerun
paragraph layout or rerasterize the text.

```csharp
using Milestro.Model;
using UnityEngine;

var stops = new Gradient();
stops.SetKeys(
    new[]
    {
        new GradientColorKey(Color.cyan, 0f),
        new GradientColorKey(Color.magenta, 1f),
    },
    new[]
    {
        new GradientAlphaKey(1f, 0f),
        new GradientAlphaKey(1f, 1f),
    });

textBlock.enableColorGradient = true;
textBlock.colorGradient = TextGradient.Linear(stops, 90f);
```

Modes are `FourCorners`, `Linear`, and `Radial`. `Linear` and `Radial` use
`MeshResolution` (default 16, clamped to 2..64). Gradients map to the display
quad, not to the ink bounds of the glyphs. The gradient multiplies with
`Graphic.color`.

In the editor, create reusable presets from the context menu under
**Create** → **Milestro** → **Text Gradient**, then assign the preset.

## What to change when text looks wrong

| Symptom | First settings to inspect |
| --- | --- |
| Text too small | `textStyle.size`, `enableAutoFontSize`, layout modes |
| Text clipped | `textOverflow`, box size, margins |
| Text does not wrap | `wrapMode`, `paragraphStyle.singleLine`, available width |
| Text overflows the design | `textOverflow`, `enableAutoFontSize`, parent layout |
| Layout group collapses the box | `TextBlockLayoutElement` modes and fitter settings |

For the parameter-by-parameter rules, including multi-line measurement and
auto-size edge cases, see
[Layout engine parameters](../reference/layout-engine.md).
