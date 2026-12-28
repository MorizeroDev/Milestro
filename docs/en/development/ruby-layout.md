# Ruby layout internals and low-level API

[English](ruby-layout.md) | [简体中文](../../zh/development/ruby-layout.md)

This page is for engine contributors and callers using the low-level C++ / C#
`ParagraphBuilder` API directly. If you only want to add `<ruby>` annotations
in Unity, start with [Ruby annotations](../guides/ruby.md)
and [Milestro Markup reference: Ruby](../reference/markup.md#ruby).

Ruby uses the normal `ParagraphBuilder::Build()`, `Paragraph::layout()` and
`Paragraph::paint()` pipeline. It also participates in line metrics, visitors,
paths, original-text range queries and hit testing. Paragraphs without Ruby retain
the upstream layout path.

## Input

Add original base text, then register a half-open range of **UTF-8 byte offsets**:

```cpp
constexpr char base[] = "漢字後";
constexpr char annotation[] = "かんじ";
builder.addText(base, sizeof(base) - 1);
builder.addRuby(0, 6, annotation, sizeof(annotation) - 1);
auto paragraph = builder.Build();
paragraph->layout(200);
paragraph->paint(canvas, 0, 0);
```

Milestro's C++ wrapper exposes `addRuby(startUtf8, endUtf8, text, length)` and a
`RubyStyle` overload; the C ABI exposes both the original entrypoint and
`MilestroSkiaTextlayoutParagraphBuilderAddRubyWithStyle`. Unity exposes explicit
`AddRubyUtf8` and `AddRubyUtf16` range methods. `AddRubyText(baseText, annotation,
style)` is the preferred managed API when adding new text because callers do not
need to calculate either form of offset.
For example, `AddText("漢字後"); AddRubyUtf8(0, 6, "かんじ");` annotates the first two characters
in the managed API.
Ruby does not insert characters into the base text. Native APIs that accept UTF-16
offsets continue to refer to the original base text; byte and UTF-16 offsets are
different for non-ASCII input.

```csharp
var rubyStyle = new RubyStyle
{
    Position = RubyPosition.Above,
    Alignment = RubyAlignment.SpaceAround,
    FontSizeMultiplier = 0.5f,
    Gap = 2,
};
builder.AddRubyText("漢字", "かんじ", rubyStyle);
builder.AddText("後");
```

Annotations can be registered out of order as long as ranges do not overlap.
`AddRuby` only registers the range; range validity is checked at `Build()`, and
Unicode, shaped-cluster, and bidi validity are checked at `layout()`, with C ABI
calls returning `MILESTRO_API_RET_FAILED` on validation failure. To discard
annotations and start over, create a new builder.

## Width and breaks

- Each registered range forms one atomic Ruby group. Its base and annotation stay
  on the same line. Separate adjacent groups can wrap independently.
- By default, the allocated width is the larger of the base and annotation
  advance/ink extents. `RubyOverhang::Allow` instead allocates the base width
  and permits annotation ink outside that cell; neighboring annotations are laid
  out independently, so keep spacing between them yourself.
- `RubyAlignment` supports visual `Start`, `Center`, `End`, `SpaceAround` and
  `SpaceBetween`. Start/end follow the resolved bidi direction. Distributed modes
  add spacing to whichever side is shorter.
- An annotation occupies one line above or below the base. It inherits the first
  base style unless `RubyStyle::textStyle` is supplied, then applies
  `fontSizeMultiplier`. The default multiplier is one half and the default gap is
  two units. Actual font metrics contribute to line height.
- As in Chromium, base `line-height` changes the line box without changing the
  annotation size or its distance from the base. Annotation layout ignores both
  inherited and explicit height overrides. Placement uses natural base font/ink
  metrics, including baseline shift, for both above and below annotations; existing
  leading absorbs annotation space before the line expands further.
- ICU soft and hard breaks remain authoritative. Emergency wrapping preserves raw
  graphemes and shaped clusters, opening/closing punctuation restrictions, NBSP,
  word joiners and combining sequences. An unbreakable group or sequence wider than
  the available width overflows at its original font size.
- `RubyOverflow::PreserveBase` is the default. For an oversized group it moves base
  and annotation together toward the available width while keeping preceding visual
  cells clear. The allocated/intrinsic width stays unchanged. A zero-width container,
  a base wider than the container, or surrounding unbreakable punctuation may still
  prevent the base from fitting. `RubyOverflow::Inline` retains inline centering.
- Ellipsis removes complete Ruby groups and shows only the ellipsis in their
  place. Justification distributes space around groups and keeps the base spacing
  inside each group.
- Hard breaks preserve empty lines, including the final empty line. Maximum line
  count, trailing spaces, text-height behavior and surrounding placeholders use
  the normal paragraph line representation.

## Bidirectional text

Base glyph order comes from the normal ICU bidi analysis and HarfBuzz shaping.
LTR/RTL paragraphs, mixed scripts, numbers, explicit isolates/overrides and wrapped
RTL lines retain native visual order. Annotations are independently shaped in their
annotation paragraph, with the parent's paragraph direction.

A base range must share one resolved bidi level, coincide with raw grapheme and
shaped-cluster boundaries, and avoid directional controls, placeholders, and
hard breaks; controls may surround a valid range. Annotation text must be
nonempty, single-line, and tab-free.

## Queries and cache

`visit()` and `extendedVisit()` include annotation glyphs on their base line, marked
with `Paragraph::kRubyAnnotation_VisitorFlag`. Each annotation glyph maps to its base
range; annotation text does not gain independent positions in the source text.
`getPath()` includes base and annotation outlines.

Normal range/glyph/caret queries return base-text layout cells, including Ruby
width padding; annotations are selected and drawn together with their base cell.
Partial-range cells can differ from visible base ink when an oversized group is moved.

Only unchanged base shaping is shared through `ParagraphCache`. Ruby detaches glyph
storage before adding padding, and restores placement offsets on width changes.
Different annotations and independent measurement/render paragraphs cannot modify
one another's cached base shaping.

## Vertical writing mode

In vertical writing (`vertical-rl` and `vertical-lr`), `ruby-position: over`
places annotations on the physical right of the base column and
`ruby-position: under` places them on the physical left. Providing two `<rt>`
elements on one `<ruby>` renders dual-side annotations simultaneously (one on
each side). The atomic group, sizing, break, and query rules above remain
unchanged.

## Rich-text specification and engine limits

The complete Milestro Markup `<ruby>` / `<rt>` / `<rp>` syntax and CSS property
specification lives in [Milestro Markup reference: Ruby](../reference/markup.md#ruby).
Engine and low-level API boundaries:

- `<ruby>` is single-layer (no nesting or same-side stacking), and annotation
  ink and hit-testing follow the base cell.
- `EditableText` editing stays plain-text-only.
- A Ruby base range must stay disjoint from any tate-chu-yoko group
  (overlapping ranges are rejected during validation). Under `text-orientation`
  overrides, the annotation always follows `mixed` classification while the
  base text follows the effective orientation of its range.
