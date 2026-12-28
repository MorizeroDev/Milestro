# Text and basic styling

[English](text.md) | [简体中文](../../zh/guides/text.md)

This page covers how `TextBlock` and `TextBlockRenderTextureProducer` update
text, organize style settings, and apply basic typography and visual effects.

**Jump directly by task:**

- **Register custom fonts and fallback chains:** [Fonts and fallback](fonts.md)
- **Enable Milestro Rich Text, Markdown, or TMPro tags:** [Rich text and parsers](rich-text.md)
- **Add single-side, dual-side, or styled Ruby:** [Ruby annotations](ruby.md)
- **Enable vertical writing and tate-chu-yoko:** [Vertical writing and tate-chu-yoko](vertical-writing.md)
- **Control wrapping, sizing, and margins:** [Layout and sizing](layout.md)
- **Look up every tag and CSS property:** [Milestro Markup reference](../reference/markup.md)

`TextBlock` displays paragraph text in uGUI and exposes `textBlock.Text` as a
shortcut for content; styles and parser settings live on the automatically
attached `TextBlockRenderTextureProducer` (`Milestro.Components`). Prefer the
lighter [TextLabel](text-label.md) for non-wrapping plain-text elements such as
scores, button labels, and status bars; use `TextBlock` for dialogue,
descriptions, links, Ruby annotations, and vertical text (see the
[manual overview](../README.md#choose-component) and
[Unity components index](../reference/components.md) for all components).

## Updating text

Set content and styles as needed. Canvas components collect consecutive changes
within a frame and prepare them after UI layout, so ordinary updates need no
manual refresh.

If your code needs to refresh layout immediately, call
`producer.RebuildOutput(forceText: false)`. Texture presentation may complete
later, and the on-screen image updates then.

Texture rendering is the default. Some Canvas text can use experimental glyph
meshes. Unsupported effects such as shadows, color emoji, or fading the whole
Graphic switch the entire text block to textures, usually still sharing a texture
atlas. See the [rendering reference](../reference/rendering.md#experimental-glyph-meshes)
for the full conditions and configuration.

## The three text style layers

Paragraph rendering reads three groups of settings from
`TextBlockRenderTextureProducer`:

| Layer | Property | Controls |
| --- | --- | --- |
| Text run | `producer.textStyle` | Font families, size, weight, width, slant, color, spacing, locale |
| Paragraph | `producer.paragraphStyle` | Alignment, text direction, writing mode, single-line mode, ellipsis string, extra block spacing |
| Component layout | `producer.wrapMode`, `producer.textOverflow`, `producer.margin`, `producer.enableAutoFontSize` | Line breaking, overflow, insets, automatic glyph fitting |

This separation is intentional. For example, changing `wrapMode` changes line
breaking, while changing `paragraphStyle.textAlign` changes how the resulting
lines are aligned inside the paragraph.

`TextBlock.color` sets the source text color, matching CSS `color` and TMPro.
The preferred producer property is `producer.textStyle.textColor`. To multiply
the rendered output by a uGUI tint, set `((Graphic)textBlock).color` instead;
vertex gradients multiply that tint independently of the source text color.

## Set text and basic style

```csharp
using Milestro.Components;
using Milestro.Model;
using UnityEngine;

var producer = textBlock.GetComponent<TextBlockRenderTextureProducer>();

textBlock.Text = "Milestro renders paragraphs with Skia.";
producer.textStyle.size = 40f;
producer.textStyle.textColor = Color.black;
producer.textStyle.fontFamilies = new[] { "Inter", "sans-serif" };
producer.textStyle.weight = FontWeight.Medium;
producer.paragraphStyle.textAlign = TextAlign.Start;
producer.wrapMode = TextBlockWrapMode.Wrap;
producer.textOverflow = TextOverflow.Clip;
```

`textStyle.weight` uses numeric Skia values. The constants in
`Milestro.Model.FontWeight` are `Thin` (100), `Normal` (400), `Medium` (500),
`SemiBold` (600), `Bold` (700), `Black` (900), and so on.

`textStyle.width` and `textStyle.slant` select the width and slant axes of a
variable or multi-face family:

```csharp
producer.textStyle.width = FontWidth.Condensed;
producer.textStyle.slant = FontSlant.Italic;
```

`textStyle.locale` defaults to `zh-Hans` and affects locale-sensitive shaping,
line breaking, and font fallback. Set it explicitly when the content language
is known:

```csharp
producer.textStyle.locale = "en-US";
```

<a id="opentype-comparison"></a>
## Spacing, OpenType effects, outline, and glow

Font-provided OpenType features and Milestro's default layout rules are two
separate layers (see [Key terms: FreeType, OpenType, and TMP font assets](coming-from-tmpro.md#key-terms)).
Adjacent full-width CJK punctuation compression (`chws`) is **enabled by
default** without configuring low-level feature tags; set `'chws'` to `0` on a
span to switch compression off there and back to `1` to restore it. When you
want diagonal fractions or tabular figures on a specific span, enable them in
**Milestro Rich Text** when the active font provides the feature:

![Milestro horizontal OpenType before/after: adjacent CJK punctuation compression and diagonal fractions](../../assets/preview-opentype-diff.png)

> Rendered by Milestro's native Skia + ICU engine using the repository's OFL test fonts (the thin amber/blue boxes and dashed guides are visual callouts highlighting the changed spans).

- **Diagonal fractions (`frac`):** Keeps plain ASCII (`1/2`, `3/4`, `5/8`) in
  source text and swaps in diagonal fraction glyphs when the active font
  provides the feature:
  ```xml
  <p><span style="font-feature-settings: 'frac' 1">HP 1/2 · MP 3/4 · 5/8</span></p>
  ```
- **Tabular figures (`tnum`):** When timers or scoreboards show proportional
  digits (`11:11` narrower than `08:08`), wrap the numbers in
  `<span style="font-feature-settings: 'tnum' 1">11:11</span>` inside a
  `TextBlock` whose font provides the feature so **digits** align
  column-by-column (`tnum` aligns digits only).
  - **Component and update cost:** The per-span markup above applies to
    `TextBlock`. For a per-frame counter, the lighter `TextLabel` takes plain
    text; changing text every frame also costs differently from revealing a
    pre-laid-out line (`TextBlockTypewriter`) — see the
    [Windows x64 desktop baseline](../reference/rendering.md#desktop-baseline)
    when choosing.

For the full `font-feature-settings` syntax and C# entry points, see
[Milestro Markup reference: Inline style](../reference/markup.md#inline-style).

Component-level spacing lives on `producer.textStyle` and
`producer.paragraphStyle`:

```csharp
producer.textStyle.size = 36f;
producer.textStyle.letterSpacing = 0.5f; // extra points between glyphs
producer.textStyle.wordSpacing = 2f;     // extra points at word boundaries
producer.textStyle.lineHeight = 1.25f;   // line-height multiplier
producer.paragraphStyle.paragraphSpacing = 12f;
```

`lineHeight` is a multiplier, not an absolute offset; values `<= 0` keep the
font's natural metrics. Rich-text runs inherit these values, and local `cspace`
and `lheight` styles override letter spacing and line height. Adjacent `<p>`
block-start/end margins collapse and combine with `paragraphSpacing`.

`producer.textStyle` also exposes `outlineColor`/`outlineWidth` (a stroke drawn
behind the fill), `glowColor`/`glowRadius` (a zero-offset blurred shadow),
`fontVariations`, and decoration fields (`decoration`, `decorationStyle`,
`decorationColor`, `decorationThickness`). `producer.paragraphStyle` exposes
`renderSoftHyphens` (default on), `textAutospace` (default `NoAutospace`,
horizontal layout only — adds 1/8 em between adjacent ideographs and Latin
letters or digits without modifying the text buffer), and `strutStyle` for a
minimum line-box grid. Outlines, glows, and shadows paint outside glyph boxes,
so keep margin or line-height headroom around styled text.

Continue with: [Fonts and fallback](fonts.md) · [Rich text and parsers](rich-text.md) · [Ruby annotations](ruby.md) · [Vertical writing and tate-chu-yoko](vertical-writing.md) · [Layout and sizing](layout.md).
