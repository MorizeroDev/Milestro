# Rich text showcases

[English](README.md) | [简体中文](../../zh/examples/README.md)

These XML files are ready-to-paste `TextBlockRenderTextureProducer.content`
for **Milestro Markup** (`milestro_rich_text`).

| File | Writing mode | Focus |
| --- | --- | --- |
| [Horizontal showcase](../../examples/horizontal-example.xml) | `WritingMode.HorizontalTb` | Inline styles, bidirectional paragraphs, alignment, margins, OpenType features, variable font axes, stroke/shadow, decorations, soft hyphens, autospace, BudouX phrase breaking, `balance`/`pretty` wrapping, hanging punctuation, `text-box-trim`, `<code>`, links, styled & dual-side Ruby, tinted inline images, placeholders, `<action>` prompts, typewriter hooks, and `<page/>` breaks |
| [Japanese vertical showcase](../../examples/vertical-rl-ja-example.xml) | `WritingMode.VerticalRl` / `WritingMode.VerticalLr` | Japanese content, vertical orientation, manual & `digits` tate-chu-yoko, column alignment, indent, stroke/shadow, full vertical decorations (`overline`, `double`, `dotted`, `dashed`, `wavy`), variable font axes, right/left & dual-side Ruby, BudouX phrase breaking, `balance`/`pretty` wrapping, hanging punctuation, tinted inline images, placeholders, `<action>` prompts, and narrative/page tags |
| [Traditional Chinese vertical showcase](../../examples/vertical-rl-zh-Hant-example.xml) | `WritingMode.VerticalRl` / `WritingMode.VerticalLr` | Traditional Chinese content with the same vertical feature coverage and reading annotations |

## Display a showcase

1. Create a Canvas `TextBlock` as described in [First text](../getting-started/first-text.md).
2. Give its `RectTransform` a fixed, nonzero size, for example `1000 × 800`.
   Use a dark background for the showcase colors.
3. Copy the entire XML file into the producer's Content field, or copy the file
   into the Unity project's `Assets/` directory and assign it as a `TextAsset`
   to a script that sets `producer.content = showcaseAsset.text`.
4. Apply the settings below. The XML does not set the writing mode.

With `textBlock` referencing the Canvas `TextBlock` and `showcaseAsset` referencing
the imported XML asset:

```csharp
using Milestro.Components.Internal;
using Milestro.Model;
using UnityEngine;

var producer = textBlock.GetComponent<TextBlockRenderTextureProducer>();
producer.richTextParserId = Milestro.RichTextParser.XmlRichTextParser.Id;
producer.enableAutoFontSize = false;
producer.textStyle.size = 32f;
producer.textStyle.textColor = Color.white;
producer.paragraphStyle.singleLine = false;
producer.paragraphStyle.textDirection = TextDirection.Ltr;
producer.paragraphStyle.textAlign = TextAlign.Start;
producer.paragraphStyle.paragraphSpacing = 12f;
producer.paragraphStyle.writingMode = WritingMode.HorizontalTb;
// For either vertical showcase, use WritingMode.VerticalRl (or WritingMode.VerticalLr).
producer.wrapMode = TextBlockWrapMode.Wrap;
producer.textOverflow = TextOverflow.Overflow;
// Switch to TextOverflow.Page to step through explicit <page/> and viewport breaks.
producer.content = showcaseAsset.text;
```

The examples are longer than one viewport. Scroll down in the horizontal
showcase and toward later columns on the left in either vertical showcase. Add an
EventSystem for pointer interaction and a `TextScrollbar` for visible scroll
controls; see [Scrolling](../guides/scrolling.md).

Keep auto font size disabled when comparing the labeled sizes and offsets.
The outer `<font size="32">` sets the run size; setting the component size to
32 as well makes the block-margin `em` examples use the same reference size.
Resize the width for horizontal wrapping and the height for vertical wrapping.
The vertical XML files set the inherited locale to `ja` or `zh-Hant`; individual
multilingual samples override it locally. Reading annotations use the same Ruby
layout in both files; the Chinese sample does not imply a separate Bopomofo
layout engine.

Horizontal section headings declare `margin-top: 64px` and
`margin-bottom: 6px`. Vertical section headings declare `margin-right: 64px`
and `margin-left: 6px`, placing the larger margin on the side of the preceding
paragraph. Adjacent right/left margins collapse in vertical layout and combine
with `paragraphSpacing`; top/bottom margins inset the column's inline extent.

## What to expect

- Font families such as Google Sans, Source Han Sans VF, and Noto Color Emoji
  are requests, not bundled fonts. Register fonts as needed; fallback, weight,
  width, slant, locale-sensitive glyphs, and OpenType substitutions depend on
  the available faces. See [Fonts](../guides/text.md#fonts).
- Links supply application data through `TextBlock` events. They do not open a
  browser automatically. See [Links](../guides/links-and-accessibility.md).
- `<placeholder/>` leaves an empty inline box. Attach `TextBlockPrefabHost` to
  bind and pool interactive UI prefabs by `key`, or draw custom visuals using
  `TryGetPlaceholderGeometrySnapshot`; an empty gap is the expected result
  without either integration. `<action name="..." fallback="..."/>` resolves
  live control-scheme icons or text through `InputPromptService` (and
  `InputSystemPromptBinder`), falling back to `fallback` when no prompt is
  registered. See [Inline placeholders](../guides/text.md#inline-placeholders).
- Zero-width narrative tags (`<wait/>`, `<speed/>`, `<event/>`) add no visible
  spacing in static rendering and drive progressive reveal timing and callbacks
  when `TextBlockTypewriter` is attached. `<page/>` starts a new block in
  continuous `Overflow` mode and forces an explicit page boundary when
  `textOverflow` is set to `TextOverflow.Page` or `TextOverflow.Linked`.
- Horizontal paragraph margins collapse between adjacent blocks. In
  `vertical-rl` and `vertical-lr`, top/bottom margins are physical vertical
  insets for each paragraph; collapsed right/left margins combine with
  `paragraphSpacing` to supply the horizontal gap between blocks. Both Canvas
  `TextBlock` (including `TextHeightMode.Auto`) and `WorldSpaceTextBlock`
  support vertical modes.
- Vertical positive baseline shifts move right; negative shifts move left.
  `text-indent` moves the first column down or up. Ruby `over` is placed on the
  right side of the column and `under` is placed on the left side; two `<rt>`
  elements on one `<ruby>` render dual-side annotations simultaneously. Vertical
  decorations support `underline`, `overline` (sideline), and `line-through`
  across `solid`, `double`, `dotted`, `dashed`, and `wavy` styles. Negative
  letter spacing, RTL paragraphs, and `text-autospace` are excluded from the
  vertical showcases because they are unsupported in vertical layout; text
  strokes do not apply to tate-chu-yoko or Ruby runs.
- Text stroke, glow, and shadow are clipped to the layout bounds rather than
  expanding the render texture; leave margin or headroom around styled text.
- `font-feature-settings: normal` clears all inherited feature settings,
  including the default `chws`. It does not restore a preset feature list.
- For runtime grapheme, word, line, and hit-test queries on rendered showcases,
  use the `TextBlock` geometry query APIs (`TryGetTextBoxes`,
  `TryGetGraphemeClusterAt`, `TryHitTestPoint`, `TryGetWordRange`,
  `TryGetLines`).

For supported syntax and limits, see [Rich text](../guides/text.md#rich-text),
[Vertical writing](../guides/text.md#vertical-writing), and
[Ruby layout](../reference/ruby-layout.md).
