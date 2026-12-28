# Ruby 注音

[English](../../en/guides/ruby.md) | [简体中文](ruby.md)

在 `TextBlockRenderTextureProducer` 的 Inspector 中把 **Rich Text Parser** 设为 **Milestro Rich Text**（或在代码中设置 `producer.richTextParserId = Milestro.RichTextParser.XmlRichTextParser.Id`），即可用 `<ruby>` 和 `<rt>` 为文字添加读音注记。

![Milestro Ruby 基础、双侧与带样式注音效果](../../assets/preview-ruby-zh.png)

## 基本注音

把基文放在 `<ruby>` 里，用 `<rt>` 写读音：

```xml
<ruby>汉字<rt>hàn zì</rt></ruby>
```

## 双侧注音

在同一个 `<ruby>` 中添加第二个 `<rt>` 即可在两侧同时显示注释——横排时上下各一条，竖排时左右各一条：

```xml
<ruby>上海<rt>shàng hǎi</rt><rt>Shanghai</rt></ruby>
```

## 带样式的读音

`<rt>` 内可以单独设置颜色、字重、斜体或大小写，例如加粗或改色：

```xml
<ruby>汉字<rt><b>hàn zì</b></rt></ruby>
<ruby>汉字<rt><font color="#38bdf8"><b>hàn zì</b></font></rt></ruby>
```

## 控制位置、对齐与字号

通过 `style` 属性可以调整注音位置（`over` / `under`）、对齐（`start` / `center` / `space-around` / `space-between`）、外伸（`auto` / `none`）以及相对字号与间距：

```xml
<ruby style="ruby-position: over; ruby-align: center; ruby-overhang: none; --milestro-ruby-size: 0.6; --milestro-ruby-gap: 4">排版<rt>typography</rt></ruby>
```

在竖排模式（`VerticalRl` / `VerticalLr`）下，`ruby-position: over` 位于列的右侧，`ruby-position: under` 位于列的左侧。

## 完整规格与限制

关于 `<rp>` 回退文本、`<rt>` 内各标签的解析器行为与实际绘制限制，以及嵌套/跨行边界，请查阅 [Milestro Markup 语法参考：Ruby 注音](../reference/markup.md#ruby)。

继续阅读：[竖排与纵中横](vertical-writing.md) · [富文本与解析器](rich-text.md) · [富文本展示示例](../examples/README.md)。
