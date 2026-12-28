# Render your first text

[English](first-text.md) | [简体中文](../../zh/getting-started/first-text.md)

This page has three steps: display your first text in the scene, try a one-line
horizontal or Ruby/vertical experiment without writing code, then optionally
attach a script to update the text at runtime. To explore a ready-made scene
first, open the standalone [Demo project](install.md#try-demo) (`Assets/Scenes/Demo.unity`).

## 1. Show your first text in the Inspector

No script is required:

1. In the Hierarchy, choose **GameObject → UI → Canvas** (or reuse an existing Canvas).
2. Under that Canvas, create an empty child object (**GameObject → Create Empty**) and name it `Hello Text`.
3. In the Inspector, click **Add Component → Milestro → Text Block**.
   - `TextBlock` automatically adds a **`TextBlockRenderTextureProducer`** on the same GameObject; do not add it manually (update text via `TextBlock`, configure size/fonts/parser on the producer; see [Choose the right text component](../README.md#choose-component) for helper components like `TextBlockLayoutElement`, `TextBlockTypewriter`, and `TextLabel`).
4. Set `RectTransform` **Width** and **Height** to non-zero values, such as `800 × 200`.
5. On **`TextBlockRenderTextureProducer`**, type `Hello, Milestro!` into **Content**.
6. Check that the text is visible:
   - Default font size is `36` and default text color is **white** (**Text Style → Text Color**). Change **Text Color** to a dark color if your background is light.
   - `TextBlock` renders a live preview in Edit Mode using system font fallback, so you can see text before pressing Play (note: startup scripts that register project fonts run in Play Mode and built Players only, so Edit Mode previews do not reflect runtime-registered fonts; see [Fonts and fallback](../guides/fonts.md)).

**System font fallback and where to troubleshoot:**

Until you register custom fonts, Milestro falls back to **system fonts**.
Installed CJK and emoji fonts vary by OS; register your own font files when you
need consistent appearance across platforms.

- **Nothing renders at all (even ASCII is blank):** Jump to [Troubleshooting: Nothing renders](troubleshoot.md#nothing-renders).
- **English renders, but CJK or certain characters show as boxes:** The plugin is working, and system fallback simply lacks those glyphs. Register a font covering those scripts in [Fonts and fallback](../guides/fonts.md).

<a id="mini-experiments"></a>
## 2. Inspector-only mini-experiments (no script yet)

Once `Hello, Milestro!` renders cleanly in Step 1, try these two short
experiments without attaching a script:

1. On `TextBlockRenderTextureProducer`, set **Rich Text Parser** to **Milestro Rich Text**.
2. Try the two short experiments below in order:

### Experiment A: Ruby annotations and vertical writing

Paste this line into **Content**:

```xml
<ruby>東京<rt>とうきょう</rt></ruby>
```

1. **Verify Ruby layout:** `<ruby>` and `<rt>` tags disappear and `とうきょう` sits centered directly above `東京`. (If kanji or kana show as boxes, the plugin and parser are already working and OS system fallback simply lacks Japanese glyphs — register a covering font in [Fonts and fallback](../guides/fonts.md).)
2. **Flip to vertical writing:** Expand **Paragraph Style** and change **Writing Mode** from `HorizontalTb` to `VerticalRl` — the characters stack top-to-bottom in a vertical column and the reading shifts automatically to the right side.
3. **Return to horizontal:** Set **Writing Mode** back to `HorizontalTb` before continuing to the horizontal styling check.

### Experiment B: Horizontal styling and optional punctuation compression

Before pasting, note what to watch: **Line 1** (highlight, wavy underline, blue
stroke) works with any font; on **Line 2**, focus on the gap between the
adjacent full-width marks `？` and `」` in `「真的？」`.

Paste these two lines into **Content**:

```xml
<p><font color="#38bdf8"><b>Highlight</b></font> · <span style="text-decoration: underline wavy #f43f5e">Wavy underline</span> · <span style="-webkit-text-stroke: 2px #0284c7">Blue stroke</span></p>
<p><span style="font-feature-settings: 'chws' 0">「真的？」他说。</span> / <span style="font-feature-settings: 'chws' 1">「真的？」他说。</span></p>
```

![Expected Experiment B output in Unity Game view: highlight, wavy underline, blue stroke, and chws on/off comparison](../../assets/preview-unity-game-first-text.png)

Check the screen:

- **If `<font>` or `<span>` tags show literally:** Confirm **Rich Text Parser** is set to **Milestro Rich Text** (see [Troubleshooting: Rich-text tags show literally](troubleshoot.md#rich-text-tags)).
- **Line 1 (works with any font):** All tags disappear, `Highlight` turns bold sky-blue, `Wavy underline` gets a red wavy underline, and `Blue stroke` renders with a blue outline. Seeing Line 1 confirms Milestro and its rich-text pipeline are installed and working.
- **Line 2 (punctuation compression demo):** The left half sets `'chws'` to `0` and the right half keeps it on, so compare the gap between `？` and `」` on both sides. For how the toggle works, see [Text and basic styling: OpenType effects](../guides/text.md#opentype-comparison).

## 3. Change text from a script at runtime (optional)

> Do this step only when you are ready to drive `TextBlock.Text` from C#.

Attach `FirstText.cs` to `Hello Text`:

```csharp
using Milestro.Components;
using UnityEngine;

[RequireComponent(typeof(TextBlock))]
public sealed class FirstText : MonoBehaviour
{
    private void Start()
    {
        var textBlock = GetComponent<TextBlock>();
        textBlock.Text = "Text updated!";
    }
}
```

Press Play and the displayed text updates to `Text updated!`.

> **Avoid overwriting your Inspector content:** `FirstText.Start()` runs every
> time you enter Play Mode and replaces **Content** with `Text updated!`. If
> you go back to test markup in the Inspector — or control this object's text
> from another script — exit Play Mode and disable or remove `FirstText` first.

## Where to go next

If your project only displays text, basic setup is complete here. Jump directly
to the guide for your next task:

- **Build typewriter dialogue:** [Build a visual-novel dialogue box (typewriter)](../guides/typewriter-dialogue.md)
- **Change size, color, weight, spacing, OpenType features, or outlines:** [Text and basic styling](../guides/text.md)
- **Register custom fonts and fallback lists:** [Fonts and fallback](../guides/fonts.md)
- **Enable rich text (Milestro Rich Text / Markdown / TMPro):** [Rich text and parsers](../guides/rich-text.md)
- **Dive deeper into Ruby and vertical writing:** [Ruby annotations](../guides/ruby.md) · [Vertical writing and tate-chu-yoko](../guides/vertical-writing.md)
- **Control wrapping, overflow, margins, and sizing:** [Layout and sizing](../guides/layout.md)
- **Add an editable input field:** [Add your first input field](first-input.md)
- **Migrate from TextMesh Pro:** [Coming from TextMesh Pro](../guides/coming-from-tmpro.md)
