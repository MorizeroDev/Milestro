# Milestro documentation

[English](README.md) | [简体中文](../zh/README.md)

Start with the prebuilt Unity 6 archives to explore the Demo or integrate
Milestro into an existing project — no source build required. Choose a path by
your goal:

## Start by goal

If your project only displays text, you are done with basic setup after
[Render your first text](getting-started/first-text.md) — you do not need to
configure Input System.

| Your goal | Start here | What you get |
| --- | --- | --- |
| **Try the Demo** | [Opening the standalone Demo](getting-started/install.md#try-demo) | Download, extract, and press Play in `Assets/Scenes/Demo.unity` without editing dependencies |
| **Integrate into a project** | [Install into an existing project](getting-started/install.md#install-existing) → [Render your first text](getting-started/first-text.md) | Add ParaParty dependencies, extract the plugin, and verify visible text and Ruby |
| **Migrate from TMP** | [Coming from TextMesh Pro](guides/coming-from-tmpro.md) | Component mapping, TMPro compatibility parser, and coexistence notes |
| **Add an input field** | [Add your first input field](getting-started/first-input.md) | Only needed for editable text: Input System setup and input events |
| **Rendering & performance evaluation** | [Rendering, batching, and evaluation checklist](reference/rendering.md#evaluation-checklist) | Render atlas batching, backends, memory budgets, and on-device profiling checklist |
| **Troubleshoot an issue** | [Troubleshooting](getting-started/troubleshoot.md) | Symptom-based checks for blank output, missing glyphs, native libraries, parsers, and focus |

> Under the hood, Milestro renders with native Skia and ICU pipelines; see the
> separate [developer documentation](development/README.md) for source builds
> and internals.

<a id="choose-component"></a>
## Choose the right text component

| What you want to do | Component | Guide |
| --- | --- | --- |
| Display dialogue, paragraphs, rich text, links, Ruby, or vertical text | `TextBlock` | [Text and basic styling](guides/text.md) |
| Configure content, fonts, styles, and parser in the Inspector | `TextBlockRenderTextureProducer` (attached automatically to `TextBlock`) | [Text and basic styling](guides/text.md) |
| Report preferred size to Unity's layout system | `TextBlockLayoutElement` | [Layout and sizing](guides/layout.md) |
| Reveal dialogue character by character with pauses and skip | `TextBlockTypewriter` | [Build a visual-novel dialogue box](guides/typewriter-dialogue.md) |
| Display a short, frequently updated single-line UI label | `TextLabel` | [TextLabel](guides/text-label.md) |
| Display paragraphs or single-line labels in 3D world space | `WorldSpaceTextBlock` / `WorldSpaceTextLabel` | [World-space text](guides/world-space.md) |
| Add an editable UI input field with IME | `TextInput` | [Input and IME](guides/input.md) |
| Add a single-select dropdown setting | `MilestroDropdown` | [Dropdown](guides/dropdown.md) |
| Build custom paragraph or editing behavior | `ParagraphBuilder` / `EditableText` | [Layout engine parameters](reference/layout-engine.md) |

Quick rule of thumb: prefer `TextLabel` for non-wrapping plain-text elements
such as scores, button labels, and status bars; use `TextBlock` for dialogue,
descriptions, links, Ruby annotations, and vertical text.

`TextBlock` creates its `TextBlockRenderTextureProducer` automatically (both
live in `Milestro.Components`). Set `textBlock.Text` to change the text; style
and parser settings live on the producer.

`EditableText` is not a Unity component. It is the internal editing object
owned by `TextInput`; add `TextInput` when you need an editable field.

Rich-text parsing is disabled by default. Enable it on the producer before
using markup (select **Milestro Rich Text** in **Rich Text Parser** in the
Inspector):

```csharp
producer.richTextParserId = Milestro.RichTextParser.XmlRichTextParser.Id;
```

## Find answers by question

- **Missing glyphs in player nicknames, rare CJK, or accented Pinyin?** → [Fonts and fallback: Common font mistakes](guides/fonts.md#common-font-mistakes)
- **How do I keep Furigana or Pinyin anchored to base text?** → [Ruby annotations](guides/ruby.md)
- **How do I build reflow-free typewriter dialogue with click-to-skip?** → [Build a visual-novel dialogue box (typewriter)](guides/typewriter-dialogue.md)
- **How do I keep countdown digits aligned or enable diagonal fractions?** → [Text and basic styling: OpenType effects](guides/text.md#opentype-comparison)
- **Can I paste existing TMP rich-text tags as-is?** → [Coming from TextMesh Pro: Rich-text compatibility vs. rewriting](guides/coming-from-tmpro.md#rich-text-comparison)
- **Why do fonts look different between the Editor and mobile devices?** → [Fonts and fallback](guides/fonts.md)
- **Does scaling up blur text, and when do `CanvasScaler` or zoom animations redraw?** → [Rendering, batching, and backends: scaling vs. TMP SDF](reference/rendering.md#scaling-and-sdf)
- **Are there desktop benchmarks comparing Milestro with TMP?** → [Rendering, batching, and backends: Windows desktop baseline](reference/rendering.md#desktop-baseline)
- **Nothing renders or rich-text tags show literally?** → [Troubleshooting](getting-started/troubleshoot.md)

## Guides

Use these when you already have a scene working:

- [Text and basic styling](guides/text.md): update text, style layers, size,
  weight, spacing, outlines, and glows.
- [Fonts and fallback](guides/fonts.md): register font files, registration
  lifecycle, inspect real family names, and configure fallback lists.
- [Rich text and parsers](guides/rich-text.md): choose between **Milestro Rich
  Text**, **Markdown**, and **TMPro** parsers.
- [Ruby annotations](guides/ruby.md): add basic, dual-side, and styled Ruby
  readings.
- [Build a visual-novel dialogue box (typewriter)](guides/typewriter-dialogue.md):
  `TextBlockTypewriter` speed, pauses, click-to-skip, line advance, and Ruby/rich-text setup.
- [Vertical writing and tate-chu-yoko](guides/vertical-writing.md): configure
  `VerticalRl` / `VerticalLr`, tate-chu-yoko, and text orientation.
- [TextLabel](guides/text-label.md): use the lightweight single-line path for UI
  and world-space labels.
- [Layout and sizing](guides/layout.md): wrapping, overflow, margins, content
  sizing, auto font size, and color gradients.
- [Input and IME](guides/input.md): configure `TextInput`, validate input,
  handle events, and use the mobile keyboard.
- [Dropdown](guides/dropdown.md): initialize options, commit or synchronize a
  value, refresh translations, and configure popup interaction and layout.
- [Scrolling and scrollbars](guides/scrolling.md): wheel scrolling, scrollbar
  binding, and Elastic overscroll.
- [Links and accessibility](guides/links-and-accessibility.md): clickable text,
  keyboard navigation, and screen-reader components.
- [World-space and lightweight text](guides/world-space.md): labels in 3D space,
  single-line UI labels, and batching.
- [Coming from TextMesh Pro](guides/coming-from-tmpro.md): map TMP concepts to
  Milestro components.

## Examples

- [Rich text showcases](examples/README.md): ready-to-paste English horizontal,
  Japanese vertical, and Traditional Chinese vertical XML with reproduction
  settings.

## Reference

Reference pages describe exact behavior and advanced configuration:

- [Unity components and events](reference/components.md)
- [Milestro Markup reference](reference/markup.md)
- [Runtime configuration](reference/configuration.md)
- [Layout engine parameters](reference/layout-engine.md)
- [Rendering, batching, and backends](reference/rendering.md)
- [Known limitations](reference/limitations.md)
- [License and third-party notices](reference/licensing.md)

## Development

For source builds, custom parsers, input-provider integration, and profiling,
see the [developer documentation](development/README.md).

## Requirements at a glance

- **Unity and core dependencies:** Unity 6 (recommended `6000.3.27f2`) plus
  `party.para.util.colors` and `party.para.util.unitynative` in
  `Packages/manifest.json`.
- **Optional feature dependencies:** Editable `TextInput` requires
  `com.unity.inputsystem >= 1.16.0` and `InputSystemUIInputModule`; screen
  readers require Unity `6000.3+` and `com.unity.modules.accessibility`.
- **Matching native binary:** Confirm your platform and architecture are
  included in [Supported platforms](getting-started/install.md#platforms), and
  keep managed sources and native binaries from the same revision.

## Other entry points

- [Project README](../../readme.md) for an overview of Milestro.
- [Developer documentation](development/README.md) for source builds, custom
  parsers, and validation tools.
