# Milestro Markup reference

[English](markup.md) | [简体中文](../../zh/reference/markup.md)

This page is the complete syntax specification for the built-in
**Milestro Rich Text** parser (`milestro_rich_text`,
`Milestro.RichTextParser.XmlRichTextParser.Id`). For enabling a parser and
choosing between **Milestro Rich Text**, **Markdown**, and **TMPro**, see
[Rich text and parsers](../guides/rich-text.md); for fonts and vertical
writing, see [Fonts and fallback](../guides/fonts.md) and
[Vertical writing and tate-chu-yoko](../guides/vertical-writing.md).

## Quick lookup

- **Bold, colors, font sizes, spacing, or text effects:** [Inline style](#inline-style)
- **Paragraph alignment, indentation, or block margins:** [Paragraph blocks](#paragraph-blocks)
- **Ruby annotations and `<rt>` style limits:** [Ruby](#ruby)
- **Inline images, sprites, or reserved prefab boxes:** [Inline placeholders](#inline-placeholders) · [Inline images and sprites](#inline-images)
- **Clickable links and element/character coordinates:** [Element IDs and geometry queries](#element-geometry)
- **Tags showing literally or `Render Error`:** [XML parser rules](#xml-parser-rules)

## Supported tags

| Tag | Effect |
| --- | --- |
| `<b>`, `<strong>` | Weight 700 |
| `<i>`, `<em>` | Italic slant |
| `<u>` | Underline |
| `<mark>` | Yellow text background by default |
| `<s>`, `<del>` | Strikethrough |
| `<sup>`, `<sub>` | Superscript or subscript run |
| `<code>` | Monospace code span |
| `<font>` | Inline color, size, weight, family, and CSS style |
| `<span>` | Lower-level inline overrides |
| `<p>` | Paragraph block, alignment, direction, and CSS block styles |
| `<br>` | Explicit line break |
| `<placeholder width=".." height=".." key=".."/>` | Inline placeholder box |
| `<img src=".." width=".." height=".."/>` | Inline image loaded through a resource provider |
| `<sprite ...>...</sprite>` | Borrowed Sprite; attributes and inner XML go to its provider |
| `<a href="target" id="optional-id">` | Clickable range |
| `<ruby>base<rt>annotation</rt></ruby>` | Ruby annotation (one or two `<rt>` elements) |
| `<rp>` | HTML fallback text inside Ruby; not rendered |
| `<style name="..">...</style>` | Applies a named `MilestroStyleSheet` rule (accepts `name`, `class`, `style`, `id`) |
| `<page/>`, `<pagebreak/>` | Explicit page break for `TextOverflow.Page` / `Linked` |
| `<wait time=".."/>` | Typewriter pause marker (`time`, `seconds`, or `ms`; used with `TextBlockTypewriter`) |
| `<speed rate=".."/>` | Typewriter speed multiplier (`rate` or `value`; may also wrap child nodes) |
| `<event id=".."/>` | Typewriter timeline event (`id`/`name` and optional `arg`/`value`; may also wrap child nodes) |
| `<action name=".." fallback=".."/>` | Inline input prompt resolved through `InputPromptService` |

Unknown tags are rejected. In the Unity Editor the parser shows the error text;
in a Player build the fallback is `Render Error`.

<a id="inline-style"></a>
## Inline style

`<font>` accepts inline values:

```xml
<font color="#3366ff" size="48" weight="700" face="Inter">
  Blue and bold
</font>
```

`<span>` accepts lower-level overrides:

| Attribute | Meaning |
| --- | --- |
| `cspace` | Extra letter spacing in points |
| `voffset` | Absolute baseline shift |
| `voffset-em` | Baseline shift in em units |
| `fscale` | Absolute font-size multiplier; must be positive |
| `lheight` | Positive line-height multiplier |
| `lang` | Locale |
| `face` | Font-family list |
| `weight`, `width`, `slant` | Font style axes |

`<font>`, `<span>`, and other inline elements also accept a `style` attribute
with a small CSS subset:

- `font-kerning: auto | normal | none`
- `font-feature-settings: normal` or comma-separated four-character OpenType
  feature settings (such as `'frac' 1`, `'tnum' 1`, `'liga' 0`): toggles
  font-provided OpenType features per span, while `normal` clears inherited
  feature settings; from C#, use `TextStyle.SetFontFeature(string feature, int value)`
  and `TextStyle.ResetFontFeature()` (see
  [Text and basic styling: OpenType effects](../guides/text.md#opentype-comparison))
- `font-variation-settings: normal` or comma-separated `'wght' 650` style axis
  settings; any four-character OpenType axis tag (`wdth`, `opsz`, `slnt`,
  `GRAD`, custom axes) is accepted and axes a font lacks are ignored
- `text-decoration-line`, `text-decoration-style` (`solid`, `double`,
  `dotted`, `dashed`, `wavy`), `text-decoration-color`,
  `text-decoration-thickness` (a multiplier of the font's own thickness), and
  the `text-decoration` shorthand
- `text-shadow: <x> <y> [<blur>] [<color>]` lists, or `none`; the blur radius
  maps to a Gaussian sigma of half its value
- `-webkit-text-stroke: <width> [<color>]` (also `--milestro-text-stroke`): a
  round-joined outline drawn behind the glyph fill; the width is the visible
  outward extent
- `white-space: normal | nowrap`
- `text-transform: none | lowercase | uppercase | smallcaps`
- `background-color: <color>` with basic CSS color names, `transparent`,
  `#RGB[A]`, `#RRGGBB[AA]`, `oklab()`, or `oklch()` colors

`<mark>` uses a yellow background unless its inline `background-color`
overrides it. The property also works on other inline elements and paints the
background of the affected text runs without changing their foreground color:

```xml
<mark>Yellow highlight</mark>
<mark style="background-color: #3366ff80">Custom translucent highlight</mark>
```

`lowercase` and `uppercase` use ICU case mappings with the component locale; an
inline `lang` attribute overrides that locale. `smallcaps` follows TextMesh
Pro: original lowercase letters become uppercase at 80% of the effective font
size, while original uppercase letters and other characters keep their full
size. This is simulated small caps, rather than an OpenType small-caps feature.
Case conversion can change text length, for example `ß` becomes `SS`. The
property inherits through nested markup; use `none` to restore untransformed
text.

`normal` keeps the default automatic wrapping. `nowrap` suppresses soft line
breaks inside the inline range, matching the purpose of TMPro's `<nobr>` tag;
explicit `<br>` elements and newline characters still force breaks. Content
that exceeds the available inline size overflows instead of shrinking.

Block elements (`<p>`) also accept `text-autospace: normal | ideograph-alpha |
ideograph-numeric | no-autospace` and `hyphens: manual | auto | none`. Soft
hyphens (U+00AD) draw a hyphen only where a line actually breaks.

Vertical-only properties (`text-combine-upright`, `text-orientation`, and
`--milestro-text-combine-upright-sizing`) are documented in
[Vertical writing and tate-chu-yoko](../guides/vertical-writing.md).

Use `&quot;` if a double-quoted feature tag appears inside a double-quoted XML
attribute.

<a id="paragraph-blocks"></a>
## Paragraph blocks

`<p>` starts a new block. It accepts `align`, `dir`, and `style`:

```xml
<p align="center" dir="ltr" style="text-indent: 2em; margin-bottom: 12px">
  A centered paragraph with a first-line indent.
</p>
```

Supported paragraph CSS includes `text-indent` in `px`, `em`, or `%`, plus
`margin`, `margin-top`, `margin-right`, `margin-bottom`, and `margin-left`.
Margins accept `px`, `em`, or `%`; the shorthand accepts one through four
values using the usual CSS expansion order. All block margins must be
non-negative; vertical layouts also accept `vw` and `vh`. In horizontal layout,
left and right margins inset every line while top and bottom margins add block
spacing. In vertical layouts (`vertical-rl` and `vertical-lr`), top and bottom
margins inset the column while right and left margins add spacing before and
after the block. These margins are separate from the `TextBlock` margin around
the whole viewport.

The `em` unit resolves against the paragraph's inherited font size. A negative
text indent can paint into the horizontal margin, but layout still uses the
width inside the margins. The CSS `hanging` and `each-line` modifiers are not
supported.

<a id="ruby"></a>
## Ruby

For copy-and-paste examples and setup steps, see
[Ruby annotations](../guides/ruby.md). This
section is the complete Milestro Markup specification for Ruby syntax,
properties, and limits.

### Basic structure and `<rp>` fallback text

- Base text must be non-empty, and each `<ruby>` accepts **one or two `<rt>`
  elements**. Each `<rt>` must be non-empty, single-line, and contain no tab
  characters.
- After the first `<rt>`, only `<rt>` or `<rp>` elements are allowed (no extra
  text or other tags).
- Optional `<rp>` fallback parentheses (for example
  `<ruby>漢字<rp>(</rp><rt>かんじ</rt><rp>)</rp></ruby>`) must be non-empty
  plain text with no attributes; the parser accepts and omits them from rendered
  output.

### Placement and dual-side annotations (`ruby-position`)

- `ruby-position: over` (default): above the base in horizontal layout, and on
  the physical right of the column in vertical layouts (`vertical-rl` /
  `vertical-lr`).
- `ruby-position: under`: below the base in horizontal layout, and on the
  physical left of the column in vertical layouts.
- **Dual-side annotations:** Providing two `<rt>` elements places one on each
  side (above + below in horizontal; right + left in vertical). Placing two
  `<rt>` elements on the same side is rejected.

```xml
<ruby style="ruby-position: over">東京<rt>とうきょう</rt></ruby>
<ruby>東京<rt>とうきょう</rt><rt>Tokyo</rt></ruby>
```

### Alignment, overhang, and overflow

**`ruby-align`** (alignment):

| Value | Behavior |
| --- | --- |
| `start` | Align to the start edge |
| `center` | Center the shorter side over/under the longer side |
| `space-around` (default) | Distribute extra spacing around characters on the shorter side |
| `space-between` | Distribute extra spacing between characters on the shorter side |

- `end` is not supported; any value outside these four throws a parse error.

**`ruby-overhang`** (overhang):

| Value | Behavior |
| --- | --- |
| `auto` (default) | Allocates base width and allows annotation ink over neighboring cells (no neighbor Ruby collision avoidance) |
| `none` | Allocates the larger of base and annotation width with no overhang |

**`--milestro-ruby-overflow`** (oversized group handling):

| Value | Behavior |
| --- | --- |
| `preserve-base` (default) | Shifts oversized Ruby groups toward the available container width to keep the base legible |
| `inline` | Retains inline centering within the group |

### Size and gap

- `--milestro-ruby-size`: finite positive (`> 0`) annotation size multiplier
  relative to base font size (default `0.5`).
- `--milestro-ruby-gap`: finite non-negative (`>= 0`) distance between base and
  annotation in layout units (default `2`). Base `line-height` does not scale
  the annotation or change this gap.

```xml
<ruby style="ruby-position: over; ruby-align: center; ruby-overhang: none; --milestro-ruby-overflow: inline; --milestro-ruby-size: 0.6; --milestro-ruby-gap: 4">排版<rt>typography</rt></ruby>
```

### Allowed inline tags inside `<rt>` and rendered styles

`RubyTextRun` currently carries only **text (including `lowercase`/`uppercase`
transforms), color, font weight, and slant/italic**. The table below separates
parser acceptance from rendered visual output on Ruby annotations:

| Tag or attribute | Parser behavior | Rendered effect on Ruby |
| --- | --- | --- |
| `<b>`, `<strong>` | Supported | Changes font weight |
| `<i>`, `<em>` | Supported | Applies italic slant |
| `<font>`, `<span>`, `style`, `class`, `<style>` | Supported | Applies color, font weight, italic slant, and case transforms only (font family, background, decorations, and other properties are not drawn on Ruby) |
| `<u>`, `<s>`, `<del>` | Supported (no error) | Decoration lines are not drawn |
| `<mark>` | Supported (no error) | Background highlight is not drawn |
| `<code>` | Supported (no error) | Keeps the current font (no monospace switch) and resets inherited case transforms on entry; color, weight, slant, and case transforms remain settable via stylesheet or inline `style`/`class` |

### Limits

- Nested `<ruby>` and multi-layer stacked annotations on the same side are
  rejected.
- `<placeholder/>` is ignored inside `<ruby>`. A Ruby base range cannot overlap
  a tate-chu-yoko (`text-combine-upright`) group, span a hard break, or cross a
  bidirectional level boundary.
- Under vertical `text-orientation` overrides, the annotation always follows
  `mixed` orientation while the base follows the active override.
- Editable `TextInput` / `EditableText` stays plain-text-only and does not
  render Ruby.
- For C++ UTF-8 byte offsets, line-breaking internals, managed
  `ParagraphBuilder` APIs, and `ParagraphCache` details, see
  [Developer documentation: Ruby layout internals](../development/ruby-layout.md).

<a id="inline-placeholders"></a>
## Inline placeholders

`<placeholder/>` reserves an inline box without painting anything, so the
application can position its own visuals there:

```xml
Score: <placeholder width="24" height="24" key="coin-icon"/> 1200
```

`width` and `height` are required positive numbers and `key` is an optional
application string. The box is atomic for wrapping and occupies one character
(U+FFFC) in the source text. It must be an empty element, and it is ignored
inside `<ruby>`.

Milestro only reports geometry; placing and animating the visual is up to the
application. Query the laid-out boxes from the `TextBlock`:

```csharp
if (textBlock.TryGetPlaceholderGeometrySnapshot(out var snapshot))
{
    foreach (var item in snapshot.Geometry)
    {
        // item.Key, item.StartUtf16, item.Visible
        // item.Rect is in paragraph layout units; convert to render-texture
        // pixels with PaintPosition and the auto font size FitScale:
        Vector2 centerPixels = snapshot.PaintPosition + item.Rect.center * snapshot.FitScale;
    }
}
```

Re-read the snapshot when `ContentVersion` or `Generation` changes.

<a id="inline-images"></a>
## Inline images and sprites

```xml
<img src="icons/coin" width="24" height="24"/>
<img src="addressable://icons/coin" style="height: 1em; object-fit: contain"/>
```

`<img>` requires a non-empty `src` and draws through a child uGUI overlay on the
`TextBlock`. The overlay follows scrolling, scaling, horizontal or vertical
layout, and parent masks, and does not intercept raycasts by default. Migrate
legacy placeholder-only `<img>` tags without `src` to `<placeholder>`.

Plain sources go to `ImageResources.Providers.DefaultProvider`; `scheme://`
selects a registered provider. `file://` and `data:image/...` are built in. For
Addressables and other sources, implement `IImageResourceProvider` and register
it with `ImageResources.Providers.Register`. Providers own cross-`TextBlock`
caching and their underlying resources; each `TextBlock` holds leases and
releases them when content changes or the producer is disabled or destroyed.
Call `textBlock.RefreshInlineImages()` to retry existing content after changing
providers.

Image dimensions accept positive `px`/`em`, and margins accept one to four
non-negative values. CSS dimensions override tag attributes. If only one
dimension is specified, the other follows the intrinsic aspect ratio; two
`auto` dimensions use provider suggestions, or `1em` height without
suggestions, with a temporary 1:1 ratio before loading.
`vertical-align: middle | top | bottom | baseline`, `object-fit`,
`object-position`, `opacity`, and inheritable, overridable `visibility` are
also supported. A loaded resource triggers remeasurement and layout. See
[Inline images and placeholders](../development/inline-images-design.md) for
provider contracts, Data URI/SVG rules, and lifecycle details.

XML also supports `<sprite name="coin"/>` and
`<sprite pack="items"><item id="coin"/></sprite>`. Set
`SpriteResources.Provider` to your `ISpriteResourceProvider`. It receives all
attributes and structured inner XML and returns `InlineResourceBorrow` whose
`Resource` is an `ImageResource`. Milestro borrows the Unity Sprite and invokes its owner's return callback on
release, leaving ownership with the owner; only the provider consumes the inner
content. Sprites share `img` dimensions, CSS, and refresh
behavior. Both providers may supply default dimensions using
`suggestedHeight: InlineResourceLength.Em(1.2f)` or
`InlineResourceLength.Pixels(24)`; explicit tag/CSS dimensions take precedence.

<a id="element-geometry"></a>
## Element IDs and geometry queries

Rendered elements accept a non-empty, case-sensitive `id`. Use it for a
`<placeholder/>`, paragraph, text range, or empty anchor:

```xml
<p id="chapter"></p>
<p id="paragraph">A <span id="label">text range</span> and
<placeholder id="icon" width="24" height="24" key="coin-icon"/>.</p>
```

After layout, query an element with `TextBlock.TryGetElementGeometryById`:

```csharp
if (textBlock.TryGetElementGeometryById("icon", out var element))
{
    Debug.Log(element.ContentRect);
    Debug.Log(element.CanvasRect);
}
```

`ContentRect` uses unscrolled content coordinates with a top-left origin and y
pointing down, in the same units as `TextScrollState`. Read its y position for
horizontal text or x position in vertical layouts. `CanvasRect` uses `TextBlock`
`RectTransform` local coordinates with y pointing up; it includes the current
scroll offset and is not clipped to the viewport. Empty elements return
zero-size rects at their text position. Repeated IDs resolve to the first
element in document order. The query returns `false` if the ID is missing or
layout geometry is unavailable.

An `id` identifies geometry, while a `<placeholder>`'s `key` identifies
placeholder content for the application; both can be used together. IDs do not
trigger navigation automatically. See
[Jump to an element id](../guides/scrolling.md#jump-to-an-element-id) for
scrolling code.

## Text geometry queries

`Paragraph` and `TextBlock` expose read-only geometry for reader features such
as dictionary lookup, highlighters, and speech highlighting. All offsets are
UTF-16 indices into the plain text (markup stripped;
`TextBlock.TryGetPlainText`). `TextBlock` results are in the same local space
as `TryGetElementGeometryById`'s `CanvasRect` and return `false` while no
layout exists.

```csharp
// Mixed LTR/RTL ranges and line breaks yield several, possibly non-adjacent boxes.
var boxes = new List<TextBlockTextBox>();
textBlock.TryGetTextBoxes(start, end, boxes);   // each box carries its text direction

// Two-stage hit test: nearest grapheme cluster, whether the point is inside it, caret offset.
if (textBlock.TryHitTestPoint(localPoint, out var hit))
{
    Debug.Log($"{hit.Cluster.StartUtf16}-{hit.Cluster.EndUtf16} exact={hit.IsExactHit} caret={hit.CaretOffsetUtf16}");
}

textBlock.TryGetWordRange(hit.CaretOffsetUtf16, out var wordStart, out var wordEnd);
var lines = new List<TextBlockLineInfo>();
textBlock.TryGetLines(lines);
```

`Paragraph` offers the same queries in paragraph-local coordinates:
`GetTextBoxesForRange`, `TryGetGraphemeClusterAt`, `GetGraphemeClusters`,
`TryHitTestPoint`, `TryGetWordBoundary`, `GetLineMetrics` (horizontal lines or
vertical columns), and `GetLineNumberAtUtf16`. Grapheme clusters keep surrogate
pairs, combining marks, and emoji sequences together.

<a id="xml-parser-rules"></a>
## XML parser rules

- Tags are case-sensitive XML element names.
- With rich text enabled, plain text containing `&` is parsed as markup; escape
  it as `&amp;`.
- Anchor targets are application data. Milestro reports them through link
  events but never opens or interprets the target.
- A malformed document does not silently degrade to plain text.
