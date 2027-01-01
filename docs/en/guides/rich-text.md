# Rich text and parsers

[English](rich-text.md) | [简体中文](../../zh/guides/rich-text.md)

`TextBlock` renders plain text by default (`<` and `&` appear literally). To
enable rich text, select a parser in the **Rich Text Parser** field on
`TextBlockRenderTextureProducer` in the Inspector, or set
`producer.richTextParserId` in code.

## Choose a parser

| **Rich Text Parser** (Inspector) | `richTextParserId` in C# | Best for |
| --- | --- | --- |
| **None (Plain Text)** (default) | `null` or `""` | Plain text without markup parsing |
| **Milestro Rich Text** | `Milestro.RichTextParser.XmlRichTextParser.Id` (`milestro_rich_text`) | Built-in XML-style markup with full Ruby, vertical styles, placeholders, inline images, links, and element IDs |
| **Markdown** | `"markdown"` | Optional `Milestro.RichText.Markdown` module for announcements, notes, and CommonMark content |
| **TMPro** | `Milestro.RichText.TMPro.TMProRichTextParser.Id` (`tmpro`) | Optional `Milestro.RichText.TMPro` module for reusing existing TextMesh Pro rich-text tags |

An unknown non-empty parser ID produces an error rather than falling back to
plain text. To register a custom format, see
[Custom rich-text parsers](../development/rich-text-parsers.md).

## Milestro Rich Text (Milestro Markup)

Enable **Milestro Rich Text** on the producer and write XML-style tags:

```csharp
producer.richTextParserId = Milestro.RichTextParser.XmlRichTextParser.Id;
textBlock.Text =
    "<p><b>Bold</b>, <font color=\"#3366ff\">blue</font>, " +
    "<mark>highlight</mark>, <ruby>漢字<rt>かんじ</rt></ruby>, " +
    "and <a href=\"help\">a link</a>.</p>";
```

Common capabilities include inline styles (`<b>`, `<i>`, `<u>`, `<s>`, `<code>`,
`<font>`, `<span>`, `<mark>`), paragraph blocks (`<p>`), single- or dual-side
Ruby (`<ruby>` / `<rt>`), inline placeholders (`<placeholder/>`), inline images
and sprites (`<img>`, `<sprite>`), clickable links (`<a>`), and element/text
geometry queries. Unknown tags and malformed XML are errors (detailed error text
in Editor, `Render Error` in Player); escape literal `&` as `&amp;`.

For the complete tag table, CSS subset, Ruby specification, placeholders, inline
images, and geometry query APIs, see the
[Milestro Markup reference](../reference/markup.md) and the
[rich-text comparison](coming-from-tmpro.md#rich-text-comparison).

## Markdown

The `Milestro.RichText.Markdown` module registers **Markdown** (`markdown`)
automatically in the Editor and before scene load in Player builds. The prebuilt
package includes the module and `Markdig.dll`; the module is enabled under
**.NET Standard 2.1** (**API Compatibility Level**) only and skipped
automatically under other profiles. Remove `Milestro.RichText.Markdown/` and its
sibling `.meta` file when Markdown is unused. When working from source, first
[build Markdig](../development/build.md#quick-local-build).

```csharp
producer.richTextParserId = "markdown";
textBlock.Text = "# Welcome\n\n**Bold**, *italic*, ~~deleted~~, `code`, and [help](help).";
```

The parser uses CommonMark with Markdig's emphasis extras and task-list
extension. It maps bold, italic, strikethrough, headings (weight 700, scale
`1.6`–`1.05` for levels 1–6), paragraphs, lists, task lists, quotes, thematic
breaks, code spans/blocks, links, autolinks, and images into Milestro
paragraphs; soft and hard line breaks both become `\n`.

- **Code spans and code blocks** select the `monospace` font family keyword by
  default (configurable via `MarkdownStyleOptions`; no syntax highlighting).
- **Thematic breaks** (`---`) render as horizontal rule blocks (customizable
  through `MarkdownStyleOptions`).
- **Task lists** (`- [x]` / `- [ ]`) render check/uncheck markers (`☑ ` / `☐ `
  by default, customizable through `MarkdownStyleOptions`).
- **Images** (`![description](icons/coin)`) load through the shared image
  providers with a default height of `1em` and width derived from the aspect
  ratio; alt text is shown only when the URL is empty.
- **Links** use the same [link events](links-and-accessibility.md) as XML
  anchors.
- **Tables and raw HTML** are not rendered as tables or HTML: table syntax and
  raw HTML (including `<img>`) remain literal text.

<a id="tmpro"></a>
## TMPro compatibility parser

The optional `Milestro.RichText.TMPro` module registers **TMPro** (`tmpro`)
automatically in the Editor and before scene load. It has no dependency on
TextMesh Pro or a third-party managed library.

```csharp
producer.richTextParserId = Milestro.RichText.TMPro.TMProRichTextParser.Id;
textBlock.Text = "<color=#3366ff><b>Hello</b></color> <link=help>Help</link>";
```

Supported tags are `<b>`, `<i>`, `<u>`, `<s>`, `<strikethrough>`, `<sup>`,
`<sub>`, `<color>`, hex color shorthand, `<font>`, `<font-weight>`, `<size>`,
`<cspace>`, `<voffset>`, `<mark>`, `<uppercase>`, `<allcaps>`, `<lowercase>`,
`<smallcaps>`, `<nobr>`, `<align>`, `<br>`, `<link>`, `<noparse>`, `<alpha>`,
`<line-height>`, `<indent>`, `<line-indent>`, `<margin>`, `<margin-left>`,
`<margin-right>`, and `<width>`. `<font>` selects a family name, not a TMP font
asset or material. `<align>` creates paragraph blocks. `<link=help>` reports
`help` as both the `Href` and the `Id` of the link event and lets
`TextBlock.TryGetElementGeometryById("help", ...)` find the link; it does not
navigate automatically.

`<alpha=#80>` multiplies foreground opacity by `128/255` while preserving RGB; it
also multiplies any alpha already present in the text color.
`<line-height=85%>` or `<line-height=0.85em>` sets a run-level line-height
multiplier using Milestro's font-size-based height model.

Paragraph layout tags accept `px`, `em`, and `%` and create paragraph blocks:
`<indent>` sets the left margin, `<line-indent>` sets first-line indentation,
`<margin>` sets both horizontal margins, and `<width>` limits the available
inline extent after margins (including column inline height in vertical
layouts). These block boundaries can differ from TMP's tag scope:

```csharp
textBlock.Text = "<margin=1em><width=75%><line-indent=2em>" +
    "<line-height=120%><alpha=#80>Paragraph</alpha></line-height>" +
    "</line-indent></width></margin>";
```

Tag names are case-insensitive, and unclosed opening tags close at the end of
the input. Unsupported, invalid, or mismatched tags log a Unity warning and
remain visible as literal text; supported tags inside them still parse.
`<noparse>` preserves its contents literally without warnings, including entity
text such as `&amp;`. See the
[module README](../../../apps/unity-plugins/Milestro.RichText.TMPro/README.md)
for supported units and limits, and the [migration guide](coming-from-tmpro.md)
for the full migration path.

Continue with: [Milestro Markup reference](../reference/markup.md) · [Ruby annotations](ruby.md) · [Vertical writing](vertical-writing.md) · [Rich text showcases](../examples/README.md).
