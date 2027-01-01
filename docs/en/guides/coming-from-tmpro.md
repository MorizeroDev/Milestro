# Coming from TextMesh Pro

[English](coming-from-tmpro.md) | [简体中文](../../zh/guides/coming-from-tmpro.md)

## Overview

- **Coexists with TMP in the same scene:** Milestro and TextMesh Pro run side
  by side in the same project and scene; start by migrating a single dialogue
  box or vertical panel to `TextBlock` to evaluate appearance and budgets. The
  optional `Milestro.RichText.TMPro` compatibility parser references only
  `Milestro` and `party.para.util.colors` and has no dependency on
  `Unity.TextMeshPro`.
- **Not a drop-in `TMP_Text` replacement:** Milestro splits display, styling,
  and layout sizing across components — `TextBlock` presents output and exposes
  `Text`, the automatically attached `TextBlockRenderTextureProducer` stores
  fonts, styles, and rich-text settings, and an optional
  `TextBlockLayoutElement` reports preferred size to Unity layout.
- **Handling existing TMP strings:** Common legacy TMP strings run through the
  **TMPro** compatibility parser without rewriting, but **a component selects
  only one parser at a time** — you cannot mix TMP tags and `<ruby>` in the
  same string. See [Rich-text compatibility vs. rewriting](#rich-text-comparison)
  below.
- **What needs rewriting:** Scripts referencing `TMP_Text`, `TMP_FontAsset`,
  TMP material presets, or per-character vertex mesh manipulation must move to
  `TextBlock`, `TextBlockRenderTextureProducer`, and `FontRegistry` family
  lists.

<a id="what-milestro-adds"></a>
## What Milestro adds to your text stack

| What Milestro adds | Best suited for |
| --- | --- |
| Native Ruby / Furigana | Japanese readings, Chinese Pinyin, dual-side annotations, educational text |
| Native CJK vertical writing | Visual novels, e-readers, manga-style and book-like UI |
| Tate-chu-yoko and vertical punctuation layout | Dates, short numbers, and Latin snippets inside vertical CJK columns |
| Per-span OpenType feature control | When the active font provides a feature, toggle it on a single rich-text span (for example, tabular digits on a scoreboard or diagonal fractions on one phrase) |

<a id="key-terms"></a>
## Key terms: FreeType, OpenType, and TMP font assets

These five terms cover distinct layers — font loading, typographic rules, and
asset formats:

- **FreeType:** The underlying library that reads and rasterizes font files.
- **OpenType:** A font format specification whose files can carry feature tags
  (such as `chws`, `frac`, and `tnum`) declaring glyph substitutions and
  spacing adjustments.
- **`TMP_FontAsset`:** The Unity asset used by TMP, storing glyph information,
  atlas references, and material references for TMP rendering.
- **Font subset file:** A font file trimmed from an original font to retain
  only selected characters and glyphs; it can still be an OpenType font.
- **Milestro:** Reads raw font files directly and combines font-provided
  OpenType features with Milestro's own layout rules when rendering.

<a id="font-comparison"></a>
## Same task compared: Static TMP vs. Dynamic TMP vs. Milestro

If Dynamic TMP and fallback chains already solve missing glyphs in your
project, the value of migrating lies less in skipping font baking and more in
layouts that require extra manual work in TMP, such as Ruby annotations or
vertical text. For example, to add Pinyin above a place name in Chinese
dialogue, switch that dialogue box to `TextBlock` (with font registration and
the **Milestro Rich Text** parser) and write
`<ruby>上<rt>shàng</rt></ruby><ruby>海<rt>hǎi</rt></ruby>` directly inline;
the trade-off is that the box renders through a shared `RenderTexture`.

Suppose your project **already has a Latin font and now needs Chinese UI plus
arbitrary player nicknames (including rare characters or emoji)**. Dynamic
glyph caching decides when glyphs enter an atlas, font fallback decides where
missing glyphs come from, and layout rules decide how glyphs are arranged:

| Area | Static TMP (`TMP_FontAsset`) | Dynamic TMP (`TMP_FontAsset`) | Milestro (`FontRegistry` + `fontFamilies`) |
| --- | --- | --- | --- |
| **Assets to prepare** | Curate character sets and prebake `TMP_FontAsset` atlases per language/weight | Create base and fallback dynamic `TMP_FontAsset` assets and wire fallback chains while keeping source fonts (custom TMP material presets are optional) | Copy raw `.ttf`/`.otf`/`.ttc`/`.woff2` files with a `.bytes` suffix (imported as `TextAsset`), register via `FontRegistry.RegisterFont`, and list internal family names (**do not drag a Unity `Font` onto the component**) |
| **Missing glyphs & player nicknames** | Static atlases cannot populate glyphs on demand; misses can still fall back along the TMP fallback chain, and rebaking or adding a fallback asset is only needed when the entire chain lacks the glyph | Rasterizes glyphs on demand into dynamic atlas pages along the TMP fallback chain; consistent cross-platform output still requires shipping covering fonts | Walks `fontFamilies` in order, then falls back to OS system fonts; system fallback is fine for quick trials, while **consistent cross-platform appearance still requires shipping and registering covering fonts** |
| **Layout & rich-text scope** | TMP layout model and TMP tags | TMP layout model and TMP tags; well-suited for standard horizontal UI already working in TMP | Built-in single/dual-side `<ruby>`, native CJK vertical writing + tate-chu-yoko, variable font axes, and per-span OpenType rules (`chws`, `frac`, `tnum`, etc.) |
| **Runtime texture / atlas cost** | Fixed VRAM for prebaked SDF atlases | Dynamic atlases grow as new glyphs appear at runtime and can spill to multiple pages | **Atlases populated on demand:** renders paragraphs into shared `RenderTexture` atlases by default (a 2048 page uses ~16 MiB), and frequent text edits re-shape and re-upload pixels (see [Rendering](../reference/rendering.md) and the [Windows desktop baseline](../reference/rendering.md#desktop-baseline)) |

![Side-by-side comparison of TextMesh Pro Dynamic and Milestro TextBlock in Unity Game view](../../assets/compare-tmp-vs-milestro.png)

> **Comparison setup and what to look for:** Both columns use `LXGW WenKai`
> 1.530, `520 px` column width, font size `34`, color `#f1f5f9`, auto-sizing
> off, and no extra outline; the TMP column uses a Dynamic SDF multi-atlas
> (`1024×1024` per page).
> - **Rows 1–2:** Both columns receive identical plain text with rich-text
>   parsing off. Row 1 highlights subtle spacing differences on adjacent
>   full-width punctuation (`？」`, `：《`, `，「`), while Row 2 wraps
>   identically at `520 px`, showing layout fidelity on ordinary mixed CJK/Latin
>   text.
> - **Row 3:** The left column shows the plain-text baseline without markup;
>   the right column adds inline **Milestro Rich Text** (`<ruby>` readings and
>   per-span `'frac' 1` fractions) to illustrate authoring convenience. Full
>   parameters and capture script:
>   [`apps/docs-preview-unity/README.md`](../../../apps/docs-preview-unity/README.md).

## Migration steps

### 1. End-to-end walkthrough: migrating one TMP dialogue box

Start from a typical TMP dialogue controller:

```csharp
using TMPro;
using UnityEngine;

public sealed class DialogueView : MonoBehaviour
{
    [SerializeField] private TMP_Text dialogueText;

    public void ShowDialogue(string content)
    {
        dialogueText.text = content;
    }
}
```

Duplicate the dialogue GameObject in your scene, disable the original, and
leave `DialogueView.cs` untouched so you can roll back cleanly at any time:

1. **Keep the `RectTransform` and swap components:** On the duplicate, remove
   `TextMeshProUGUI` and the old `DialogueView` component, then choose **Add
   Component → Milestro → Text Block** (which attaches
   `TextBlockRenderTextureProducer` automatically).
2. **Register your original font and restore style:** Copy your `.ttf`/`.otf`
   file with a `.bytes` suffix (imported as `TextAsset`), register it once at
   startup via `FontRegistry.RegisterFont`, and put its internal family name in
   `producer.textStyle.fontFamilies` (see [Fonts and fallback](fonts.md)).
3. **Create a separate `MilestroDialogueView.cs` on the duplicate to run legacy
   TMP strings unchanged with the `TMPro` compatibility parser**, re-bind
   `dialogueText` on the duplicate, and point your caller to it (if the caller's
   serialized field was typed as `DialogueView`, update that field type to
   `MilestroDialogueView` before rebinding):

```csharp
using Milestro.Components;
using Milestro.Model;
using Milestro.RichText.TMPro;
using UnityEngine;

public sealed class MilestroDialogueView : MonoBehaviour
{
    [SerializeField] private TextBlock dialogueText;

    private TextBlockRenderTextureProducer producer;

    private void Awake()
    {
        producer = dialogueText.GetComponent<TextBlockRenderTextureProducer>();
        producer.textStyle.size = 42f;
        producer.textStyle.textColor = Color.white;
        producer.paragraphStyle.textAlign = TextAlign.Start;
        producer.wrapMode = TextBlockWrapMode.Wrap;
        producer.richTextParserId = TMProRichTextParser.Id;
    }

    public void ShowDialogue(string content)
    {
        // Existing TMP strings run as-is, for example:
        // "The <color=#ef4444>quick</color> brown fox jumps over the lazy dog."
        dialogueText.Text = content;
    }
}
```

4. **Switch to `Milestro Rich Text` when you add `<ruby>`, tate-chu-yoko, or
   per-span OpenType features:** Each component selects one parser at a time.
   Inserting `<ruby>` while `TMPro` is active logs a warning and shows `<ruby>`
   literally. Once you switch to `XmlRichTextParser.Id`, **the unit of migration
   is every string sent into that component's parser** (not just the single line
   with Ruby) — legacy `<color=…>` lines in the same dialogue box must also move
   to valid XML markup, and dynamic plain text (such as a player nickname
   containing `A&B`) should be XML-escaped without escaping the surrounding
   tags:

| Stage | Active parser | String passed to `ShowDialogue(string)` |
| --- | --- | --- |
| Legacy TMP color tag | `TMPro` compatibility parser | `The <color=#ef4444>quick</color> brown fox jumps over the lazy dog.` |
| Valid Milestro markup | `Milestro Rich Text` | `The <font color="#ef4444">quick</font> brown fox jumps over the lazy dog.` |
| With inline Ruby | `Milestro Rich Text` | `The <font color="#ef4444">quick</font> brown <ruby>fox<rt>fɒks</rt></ruby> jumps over the lazy dog.` |

Import `Milestro.RichTextParser` at the top of `MilestroDialogueView.cs`,
replace the parser assignment in `Awake()` with `XmlRichTextParser.Id`, and
keep `ShowDialogue(string)` intact for existing callers and `UnityEvent`
bindings:

```csharp
using Milestro.Components;
using Milestro.Model;
using Milestro.RichTextParser;
using UnityEngine;

public sealed class MilestroDialogueView : MonoBehaviour
{
    [SerializeField] private TextBlock dialogueText;

    private TextBlockRenderTextureProducer producer;

    private void Awake()
    {
        producer = dialogueText.GetComponent<TextBlockRenderTextureProducer>();
        producer.textStyle.size = 42f;
        producer.textStyle.textColor = Color.white;
        producer.paragraphStyle.textAlign = TextAlign.Start;
        producer.wrapMode = TextBlockWrapMode.Wrap;
        producer.richTextParserId = XmlRichTextParser.Id;
    }

    public void ShowDialogue(string content) => dialogueText.Text = content;

    public void ShowRubyDialogue()
    {
        ShowDialogue(
            "The <font color=\"#ef4444\">quick</font> brown " +
            "<ruby>fox<rt>fɒks</rt></ruby> jumps over the lazy dog.");
    }

    public void ShowGreeting(string playerName)
    {
        // Escape only dynamic plain text (e.g., "A&B" -> "A&amp;B"), not the surrounding markup
        var safeName = EscapeXml(playerName);
        ShowDialogue(
            $"<font color=\"#ef4444\">{safeName}</font>: The quick brown " +
            "<ruby>fox<rt>fɒks</rt></ruby>.");
    }

    private static string EscapeXml(string value) => string.IsNullOrEmpty(value)
        ? string.Empty
        : value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
```

- **Vertical writing is independent of the parser:** Set
  `producer.paragraphStyle.writingMode = WritingMode.VerticalRl` on plain text
  or **TMPro**-parsed text as well; Ruby annotations and tate-chu-yoko require
  **Milestro Rich Text**.
- **Simple single-line plain-text labels** (scores, buttons, status bars): use
  the lighter `TextLabel` (`textLabel.Text = "Score: 1200";`; see
  [TextLabel](text-label.md)).
- **Clean rollback:** Both the original TMP GameObject and `DialogueView.cs`
  remain untouched; to roll back, point the caller back to the original object,
  delete the duplicate, and re-enable it.

### 2. Verify layout, wrapping, and auto font size

In Milestro, **resizing the box to content** (`TextBlockLayoutElement`) and
**shrinking glyphs to fit a fixed box** (`producer.enableAutoFontSize`) are
separate controls configured independently. Review `wrapMode`,
`paragraphStyle.singleLine`, `textOverflow`, and `margin` in
[Layout and sizing](layout.md).

### 3. Migrate editable input fields

Replace `TMP_InputField` with `TextInput` (it owns caret, selection, and IME
composition internally without a child text component):

```csharp
// TextMesh Pro:
// inputField.text = "Name";
// inputField.characterLimit = 32;
// inputField.onValueChanged.AddListener(OnChanged);

// Milestro:
input.Text = "Name";
input.characterLimit = 32;
input.onValueChanged.AddListener(OnChanged);
```

`TextInput` requires `com.unity.inputsystem` `1.16.0+` and
`InputSystemUIInputModule`; see [Input and IME](input.md).

## Features that do not migrate one-to-one

- **TMP material presets and per-character vertex mesh scripts:** `TextBlock`
  has no direct TMP material preset or per-character vertex array equivalent;
  use `TextGradient` and uGUI `Graphic.color` for presentation gradients and
  tinting (see [Layout and sizing: Color gradients](layout.md)).
- **Inline `<pos>` / `<space>` positioning and arbitrary `<rotate>` angles:**
  Use `text-indent` / `cspace` for indentation and spacing, and vertical
  `text-orientation` / tate-chu-yoko for vertical text rotation (see
  [Vertical writing and tate-chu-yoko](vertical-writing.md)).
- **Lenient handling of unknown tags:** **Milestro Rich Text** parses strictly
  as XML (unknown tags error; literal `&` must be `&amp;`). Keep the **TMPro**
  compatibility parser for legacy content that expects unknown tags to stay
  literal with warnings.
- **Single auto-size switch:** Configure `TextBlockLayoutElement` (box sizing)
  and `enableAutoFontSize` (glyph fitting) separately.

## Concept mapping

| TextMesh Pro | Milestro |
| --- | --- |
| `TMP_Text.text` | `TextBlock.Text`, or `TextLabel.Text` for `TextLabel` |
| `fontSize` | `producer.textStyle.size` for paragraphs; `TextLabelRenderTextureProducer.fontSize` for `TextLabel` |
| `font` / `TMP_FontAsset` | `textStyle.fontFamilies` resolved through `FontRegistry` and system fallback |
| `color` | `textStyle.textColor` for paragraphs; `color` for `TextLabel` |
| `alignment` | `paragraphStyle.textAlign`; direction is `paragraphStyle.textDirection` |
| `enableWordWrapping` | `wrapMode` plus `paragraphStyle.singleLine` |
| Overflow mode | `textOverflow` (`Clip`, `Ellipsis`, `Overflow`, `Page`, `Linked`) |
| Margins | `producer.margin` (`px`, `%`, `vw`, `vh`, `em`) |
| Auto Size | `enableAutoFontSize`, `fontSizeMin`, `fontSizeMax` |
| Content Size Fitter | `TextBlockLayoutElement` for paragraphs; `TextLabelRenderTextureProducer` implements `ILayoutElement` |
| `<link>` | Milestro Markup uses `<a href="shop">Shop</a>` (optional `id`); the **TMPro** compatibility parser accepts `<link="shop">Shop</link>` directly and uses `shop` as both `href` and `id`; both fire `TextBlock.onLinkClicked` |
| `<sprite>` / sprite asset | Milestro Markup uses `<img .../>` / `<sprite .../>`; the **TMPro** compatibility parser supports common TMP `<sprite>` syntax; both resolve Unity assets through a provider |
| `TMP_InputField` | `TextInput` (built-in caret, selection, and IME handling) |
| `characterLimit` | `TextInput.characterLimit` |
| Content type and keyboard | `TextInput.contentType` and `keyboardType` |
| Rich-text tags | Select `richTextParserId`: **Milestro Rich Text**, **Markdown**, or optional **TMPro** parser; plain text by default |

<a id="rich-text-comparison"></a>
## Rich-text compatibility vs. rewriting

Evaluating existing localization tables involves two separate questions:
**(A) what works if you paste old TMP strings verbatim using the `TMPro`
parser**, and **(B) how to express the same effect if you rewrite the string in
Milestro Rich Text (Milestro Markup)**.

### A. Pasting existing TMP strings verbatim (`TMPro` compatibility parser)

Based directly on `Milestro.RichText.TMPro` (see the
[module README](../../../apps/unity-plugins/Milestro.RichText.TMPro/README.md)
for supported units):

| Behavior | TMP tags covered | Check before migrating |
| --- | --- | --- |
| **Works as-is** | `<b>`, `<i>`, `<u>`, `<s>`, `<strikethrough>`, `<sup>`, `<sub>`, `<color>`, `<#RGB>`/`<#RRGGBB>`, `<alpha>`, `<size>`, `<font-weight>`, `<cspace>`, `<voffset>`, `<mark>`, `<uppercase>`, `<allcaps>`, `<lowercase>`, `<smallcaps>`, `<nobr>`, `<br>`, `<link>`, `<noparse>` | Tag names are case-insensitive and unclosed tags close at end-of-input; `<link>` fires `TextBlock.onLinkClicked` without navigating |
| **Approximate / check layout** | `<font>`, `<line-height>`, `<align>`, `<indent>`, `<line-indent>`, `<margin>`, `<margin-left>`, `<margin-right>`, `<width>` | `<font>` matches a **font family name**, not a `TMP_FontAsset`; `<line-height>` uses Milestro's font-size multiplier; paragraph layout tags create paragraph blocks, so inspect wrapping and spacing |
| **Requires an app-side provider** | `<sprite=0>`, `<sprite index=0>`, `<sprite name="coin">`, `<sprite="items" index=0>` | Resolved through `SpriteResources.Provider` (no TMP Sprite Asset dependency); extra attributes such as `tint`, `color`, and `anim` warn and stay literal |
| **Shown literally with a warning (unsupported)** | `<pos>`, `<space>`, `<rotate>`, `<gradient>`, `<mspace>`, `<page>`, `<style>`, `<flush>` | The unsupported tag prints literally while supported inner tags still parse; switch to **Milestro Rich Text** for pagination or named styles |

### B. Rewriting in Milestro Rich Text (Milestro Markup)

This table compares the [TMP 4.0 rich-text documentation](https://docs.unity3d.com/Packages/com.unity.textmeshpro@4.0/manual/RichText.html)
and its [supported tag list](https://docs.unity3d.com/Packages/com.unity.textmeshpro@4.0/manual/RichTextSupportedTags.html)
against **rewriting the effect in Milestro Markup** (not verbatim pasting):

| Feature | Rewrite parity | TMP 4.0 syntax | Milestro Markup syntax |
| --- | --- | --- | --- |
| Markup syntax | Rewrite to strict XML | `<color=red>`; closing tags optional for most tags | XML attributes and explicit closing tags; unknown tags error and `&` must be `&amp;` |
| Bold, italic, underline, strikethrough | Equivalent | `<b>`, `<i>`, `<u>`, `<s>`, `<strikethrough>` | `<b>`, `<i>`, `<u>`, `<s>`, plus `<strong>`, `<em>`, `<del>` |
| Color, size, weight, font | Equivalent (family name) | `<color>`, `<size>`, `<font-weight>`, `<font>` (font asset) | `<font color="…" size="…" weight="…" face="…">` (ordered family fallback) |
| Superscript and subscript | Equivalent | `<sup>`, `<sub>` | `<sup>`, `<sub>` |
| Baseline offset | Equivalent | `<voffset>` | `<span voffset="…">` or `voffset-em` |
| Character spacing | Equivalent | `<cspace>` | `<span cspace="…">` |
| Horizontal positioning | No markup equivalent | `<pos>`, `<space>` | No equivalent tags; use `cspace` for spacing and `text-indent` for paragraph indent |
| Arbitrary per-character rotation | No markup equivalent | `<rotate>` | No equivalent tag; vertical `text-orientation` controls upright or sideways glyphs |
| Links | Equivalent | `<link>` | `<a href="…" id="…">`, with click, hover, and optional accessibility navigation |
| Inline images | Requires provider | `<sprite>` from sprite asset | `<img .../>` / `<sprite .../>` via provider + uGUI overlay; `<placeholder>` reserves space only |
| Alignment and indentation | Paragraph-block equivalent | `<align>`, `<indent>`, `<line-indent>` | `<p align="…" style="text-indent: …">` |
| Literal markup text | Rewrite via XML escapes | `<noparse>` | XML escaping: `&lt;b&gt;` displays `<b>`, `&amp;` displays `&` |
| Inline no-wrap | Equivalent | `<nobr>` | `<span style="white-space: nowrap">`; nested `normal` restores soft wrapping |
| Case conversion and simulated small caps | Equivalent | `<lowercase>`, `<uppercase>`, `<allcaps>`, `<smallcaps>` | `text-transform: lowercase / uppercase / smallcaps` (simulated small caps at 80% size) |
| Background highlighting | Equivalent | `<mark>` | `<mark>` defaults to yellow; `background-color` sets any background color |
| Paragraph margins and text area width | Paragraph-block equivalent | `<margin>`, `<width>` | `<p style="margin: …">` and side longhands (top/bottom limit vertical inline height) |
| Opacity | Combined with color | `<alpha>` sets opacity independently | `<font color="#RRGGBBAA">` sets color and opacity together; no separate opacity tag |
| Explicit line breaks | Equivalent | `<br>` | `<br/>` or newline characters |
| Line height | Multiplier model | `<line-height>` relative to font asset default | `producer.textStyle.lineHeight` or inline `lheight` multiplier |
| Local gradient presets | Component-level only | `<gradient>` | Component-level `TextGradient`; no inline gradient tag |
| Forced monospace advance | No inline tag | `<mspace>` | Select a monospace font, or use a font supporting `tnum` to align digits only |
| Pagination | Equivalent | `<page>` | `<page/>` / `<pagebreak/>` with `TextOverflow.Page` |
| Named styles | Equivalent | `<style>` | Inline `style="…"`, `class="…"`, `<style name="…">`, and `MilestroStyleSheet` |

## Additional Milestro capabilities

Capabilities provided by Milestro Markup and its layout APIs compared against
the TMP 4.0 rich-text reference:

| Capability | Typical TMP 4.0 boundary | Milestro |
| --- | --- | --- |
| Ruby annotations | No built-in Ruby tag | `<ruby>`, `<rt>` (styled `<rt>`, single- or dual-side annotations) with position, alignment, overhang, size, and gap controls; see [Ruby annotations](ruby.md) and [Ruby markup spec](../reference/markup.md#ruby) |
| Native vertical writing | No native vertical layout mode | `WritingMode.VerticalRl` and `WritingMode.VerticalLr` lay out columns top to bottom (right-to-left or left-to-right), including column breaks, links, and scrolling geometry; see [Vertical writing and tate-chu-yoko](vertical-writing.md) |
| Vertical orientation & tate-chu-yoko | No equivalent tags | `text-orientation` (`mixed`, `upright`, `sideways`) and `text-combine-upright` (`all`, `digits`) combine short dates or chapter numbers inside vertical columns |
| Per-span OpenType feature control | TMP 4.0 rich-text tags have no general inline switch for arbitrary four-letter OpenType tags (individual features like kerning depend on TMP version and font asset settings) | `font-feature-settings` toggles `'chws'` per span (enabled by default, with built-in fallback compression when a font lacks `chws` tables) as well as font-provided OpenType features such as `'frac'`, `'tnum'`, and `'liga'`; see [Text and basic styling: OpenType effects](text.md#opentype-comparison) |
| Element IDs and empty anchors | `<link>` marks links; no general element ID or empty paragraph anchor tag | `id` and `TryGetElementGeometryById` query text, paragraphs, placeholders, and empty anchors in content and Canvas coordinates; see [element geometry](../reference/markup.md#element-geometry) |
| Four-sided paragraph margins | `<margin>` controls horizontal margins | `<p style="margin: …">` supports four sides, shorthand, and collapsing block margins along the matching screen directions in vertical layout; see [Paragraph blocks](../reference/markup.md#paragraph-blocks) |

Continue with: [Text and basic styling](text.md) · [Fonts and fallback](fonts.md) · [Rich text and parsers](rich-text.md) · [Layout and sizing](layout.md).
