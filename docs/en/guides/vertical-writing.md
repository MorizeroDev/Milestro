# Vertical writing and tate-chu-yoko

[English](vertical-writing.md) | [简体中文](../../zh/guides/vertical-writing.md)

Canvas `TextBlock` (fixed-size, content-sized width, and `TextHeightMode.Auto`)
and `WorldSpaceTextBlock` support both vertical right-to-left (`VerticalRl`)
and vertical left-to-right (`VerticalLr`) writing.

## Enable vertical writing

On `TextBlockRenderTextureProducer`, expand **Paragraph Style** and set
**Writing Mode** to `VerticalRl` or `VerticalLr`, or set it from code:

```csharp
producer.paragraphStyle.writingMode = WritingMode.VerticalRl;
// Or WritingMode.VerticalLr for columns advancing left to right.
```

Columns run top to bottom and advance right to left (`VerticalRl`) or left to
right (`VerticalLr`). Fonts, rich-text markup, margins, scrolling, links, and
auto font size all use the same pipeline. In vertical layouts, Ruby
`ruby-position: over` sits on the right side of the column, `ruby-position:
under` sits on the left, and two `<rt>` elements render dual-side annotations
simultaneously. For vertical sizing, indent, and alignment rules, see
[Layout and sizing: Vertical writing](layout.md#vertical-writing-vertical-rl).

## Tate-chu-yoko

With **Milestro Rich Text** enabled, combine short runs horizontally inside a
vertical column (dates, short numbers, short Latin words):

```xml
<span style="text-combine-upright: all">2025</span>年
<span style="text-combine-upright: digits 2">2026年12月25日</span>
<span style="text-combine-upright: all; --milestro-text-combine-upright-sizing: grow">netnewswire</span>
```

A combine group is shaped horizontally (not rotated) and occupies a one-em slot
down the column. It stays atomic for wrapping, justification, and ellipsis
truncation, and its glyphs keep their real source indices for hit testing and
links. Default `squeeze` sizing compresses groups wider than one em to fit;
`--milestro-text-combine-upright-sizing: grow` keeps natural width and widens
the column instead.

- `text-combine-upright: none | all | digits [2..4]` works on any inline
  element; consecutive `all` text forms one group.
- When `text-combine-upright: digits` is set explicitly, consecutive ASCII
  digit runs of length 2 up to the configured limit combine automatically
  (default `2`, configurable `2`–`4`); longer digit runs are skipped as a whole.
  For example, under `digits` (or `digits 2`), `2026年12月25日` combines `12`
  and `25` while leaving `2026` uncombined. Unmarked digits follow normal
  orientation rules.
- A combine group needs one uniform text style and cannot contain a hard break,
  a `<placeholder/>`, or a Ruby base range.
- Horizontal paragraphs ignore combine marks entirely.

## Text orientation

The default `mixed` orientation stands CJK glyphs upright and rotates Latin runs
sideways, following the Unicode `Vertical_Orientation` property. Override it per
block or per span:

```xml
<span style="text-orientation: upright">ABC123</span>
<span style="text-orientation: sideways">漢字ABC</span>
```

- `upright` sets every glyph upright without rotation; Latin letters and digits
  stack one by one (use tate-chu-yoko above to merge digits horizontally).
- `sideways` rotates every glyph 90 degrees clockwise, including CJK; inside a
  `sideways` range, tate-chu-yoko marks have no effect.
- Horizontal paragraphs ignore orientation marks entirely.

## Current limits

- `TextInput`, `TextLabel`, and `WorldSpaceTextLabel` stay horizontal.
- Base direction stays LTR; strong RTL vertical content is not supported.
  `textAlign` supports `Start`, `End`, `Center`, and `Justify`; `Left` and
  `Right` fall back to `Start`.
- Unsupported combinations emit an Editor diagnostic instead of failing
  silently.

Continue with: [Ruby annotations](ruby.md) · [Layout and sizing](layout.md#vertical-writing-vertical-rl) · [Rich text showcases](../examples/README.md).
