# Ruby annotations

[English](ruby.md) | [简体中文](../../zh/guides/ruby.md)

Select **Milestro Rich Text** in the **Rich Text Parser** field on
`TextBlockRenderTextureProducer` in the Inspector (or set
`producer.richTextParserId = Milestro.RichTextParser.XmlRichTextParser.Id` in
C#), then wrap base text in `<ruby>` and put readings inside `<rt>`.

![Milestro rendering basic, dual-side, and styled Ruby annotations](../../assets/preview-ruby.png)

## Basic reading

```xml
<ruby>漢字<rt>かんじ</rt></ruby>
```

## Dual-side annotations

Add a second `<rt>` inside the same `<ruby>` to show readings on both sides
(above and below in horizontal text; right and left in vertical text):

```xml
<ruby>東京<rt>とうきょう</rt><rt>Tokyo</rt></ruby>
```

## Styled readings

Inside `<rt>`, you can apply color, font weight, italic slant, or case
transforms:

```xml
<ruby>漢字<rt><b>かんじ</b></rt></ruby>
<ruby>漢字<rt><font color="#38bdf8"><b>かんじ</b></font></rt></ruby>
```

## Placement, alignment, and size

Use inline `style` properties to control position (`over` / `under`), alignment
(`start` / `center` / `space-around` / `space-between`), overhang (`auto` /
`none`), relative size, and gap:

```xml
<ruby style="ruby-position: over; ruby-align: center; ruby-overhang: none; --milestro-ruby-size: 0.6; --milestro-ruby-gap: 4">排版<rt>typography</rt></ruby>
```

In vertical writing (`VerticalRl` / `VerticalLr`), `ruby-position: over` places
annotations on the right side of the column and `ruby-position: under` places
them on the left.

## Full specification and limits

For `<rp>` fallback text, parser acceptance vs. rendered visual effects inside
`<rt>`, and nesting/line-break limits, see
[Milestro Markup reference: Ruby](../reference/markup.md#ruby).

Continue with: [Vertical writing](vertical-writing.md) · [Rich text and parsers](rich-text.md) · [Rich text showcases](../examples/README.md).
