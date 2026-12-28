# Rich text showcases

[English](README.md) | [简体中文](../../zh/examples/README.md)

The three XML files under `docs/examples/` are **full feature checklists** for
**Milestro Rich Text** (`milestro_rich_text`), one numbered item per
capability. The previews below were rendered by Milestro's native Skia + ICU
engine and show curated excerpts of the same capabilities.

> **Looking for a one-line check to confirm Unity integration works?** Start
> with the [Inspector-only mini-experiments](../getting-started/first-text.md#mini-experiments),
> or open the standalone Demo (`Assets/Scenes/Demo.unity`), enter Play Mode on
> **Multilingual Typography & Text Rendering**, and toggle **Punctuation
> Compression** to observe live `chws` changes.

## Reproduction settings

- **Fonts:** The XML requests `Google Sans`, `Source Han Sans VF`, and
  `Noto Color Emoji` by family name; the plugin archive ships without font
  files, so unregistered families fall back through the chain to system fonts
  and variable weights or color emoji look different — register your fonts via
  [Fonts and fallback](../guides/fonts.md).
- **Component:** Use a `RectTransform` around `1000 × 800` over a dark
  background, **Rich Text Parser** = **Milestro Rich Text**, **Text Style →
  Size** = `32` (**Auto Font Size** off), **Paragraph Style → Paragraph
  Spacing** = `12`, and **Text Overflow** = `Overflow`.
- **Writing mode:** Set **Paragraph Style → Writing Mode** as noted in each
  section (`HorizontalTb` / `VerticalRl` / `VerticalLr`); the XML itself leaves
  writing mode unchanged.
- **Scope:** Each preview shows a subset of the features; the full XML exceeds
  one viewport and scrolls or paginates with `TextOverflow.Page`. Unbound
  `<placeholder>` tags leave a gap between their brackets, and links raise
  `TextBlock.onLinkClicked`.

## 1. Horizontal rich-text showcase

![Milestro horizontal rich-text showcase](../../assets/preview-horizontal.png)

- **XML file:** [`docs/examples/horizontal-example.xml`](../../examples/horizontal-example.xml)
- **Writing mode:** `WritingMode.HorizontalTb`
- **What to look for:** Multilingual and emoji font fallback, styled Ruby,
  strokes/glows/decorations, variable font weights, paragraph margins, links,
  and inline placeholders.

## 2. Japanese vertical showcase

![Milestro rendering Japanese vertical writing, Ruby, and tate-chu-yoko](../../assets/preview-vertical-rl-ja.png)

- **XML file:** [`docs/examples/vertical-rl-ja-example.xml`](../../examples/vertical-rl-ja-example.xml)
- **Writing mode:** `WritingMode.VerticalRl` (columns advance right to left) or
  `WritingMode.VerticalLr` (left to right)
- **What to look for:** Upright CJK, sideways Latin, tate-chu-yoko dates,
  single- and dual-side vertical Ruby, punctuation compression/hanging, and
  vertical line breaking.

## 3. Traditional Chinese vertical showcase

![Milestro rendering Traditional Chinese vertical writing, Ruby, and tate-chu-yoko](../../assets/preview-vertical-rl-zh-hant.png)

- **XML file:** [`docs/examples/vertical-rl-zh-Hant-example.xml`](../../examples/vertical-rl-zh-Hant-example.xml)
- **Writing mode:** `WritingMode.VerticalRl` or `WritingMode.VerticalLr`
- **What to look for:** Traditional Chinese (`lang="zh-Hant"`) vertical glyphs
  and punctuation, Bopomofo and English dual-side readings rendered via the
  Ruby engine, tate-chu-yoko dates, and vertical margins.

## Run a showcase in Unity

1. Create a Canvas `TextBlock` as shown in [Render your first text](../getting-started/first-text.md) and apply the `RectTransform` and `TextBlockRenderTextureProducer` settings listed under **Reproduction settings** above.
2. Load the XML content (choose either option):
   - **Paste directly:** Paste the XML file into **Content** on `TextBlockRenderTextureProducer`.
   - **Load via script:** Import the XML file into `Assets/` as a `TextAsset`, attach `LoadShowcaseXml.cs` below to the same `TextBlock` GameObject, assign the XML asset to **Showcase Asset** in the Inspector (keeping your **Writing Mode** setting), and press **Play**:

```csharp
using Milestro.Components;
using Milestro.Model;
using UnityEngine;

[RequireComponent(typeof(TextBlock))]
public sealed class LoadShowcaseXml : MonoBehaviour
{
    [SerializeField] private TextAsset showcaseAsset;

    private void Start()
    {
        if (showcaseAsset == null)
        {
            Debug.LogError("Assign a showcase XML TextAsset to LoadShowcaseXml.", this);
            return;
        }

        var textBlock = GetComponent<TextBlock>();
        var producer = textBlock.GetComponent<TextBlockRenderTextureProducer>();
        producer.richTextParserId = Milestro.RichTextParser.XmlRichTextParser.Id;
        producer.enableAutoFontSize = false;
        producer.textStyle.size = 32f;
        producer.textStyle.textColor = Color.white;
        producer.paragraphStyle.singleLine = false;
        producer.paragraphStyle.textDirection = TextDirection.Ltr;
        producer.paragraphStyle.textAlign = TextAlign.Start;
        producer.paragraphStyle.paragraphSpacing = 12f;
        producer.wrapMode = TextBlockWrapMode.Wrap;
        producer.textOverflow = TextOverflow.Overflow;
        textBlock.Text = showcaseAsset.text;
    }
}
```

- Scroll to view content beyond one viewport: down in horizontal mode, left in
  `VerticalRl`, or right in `VerticalLr` (add an `EventSystem` and optional
  `TextScrollbar`; see [Scrolling and scrollbars](../guides/scrolling.md)).
  Switch `textOverflow` to `TextOverflow.Page` to step through `<page/>` breaks.

## Additional notes

- **Vertical showcase renders horizontally:** Confirm `Paragraph Style → Writing Mode` on `TextBlockRenderTextureProducer` is set to `VerticalRl` or `VerticalLr`.
- **`<placeholder>` and interactive tags:** Attach `TextBlockPrefabHost` to pool and bind UI prefabs automatically (see [Components](../reference/components.md)), or position custom visuals via [Inline placeholders](../reference/markup.md#inline-placeholders). Handle links via `TextBlock.onLinkClicked` ([Links and accessibility](../guides/links-and-accessibility.md)); attach `TextBlockTypewriter` for `<wait/>`, `<speed/>`, and `<event/>` (see [Build a visual-novel dialogue box](../guides/typewriter-dialogue.md)); `<action name="..." fallback="..."/>` displays `fallback` until prompts are registered in `InputPromptService`.
- **Decoration bounds:** Strokes, glows, and shadows paint outside glyph boxes without expanding the render texture, so leave margin around styled text. Text strokes currently do not apply to tate-chu-yoko or Ruby runs, and `font-feature-settings: normal` clears inherited features including default `chws`.

Continue with: [Milestro Markup reference](../reference/markup.md) · [Ruby annotations](../guides/ruby.md) · [Vertical writing](../guides/vertical-writing.md) · [Fonts and fallback](../guides/fonts.md).
