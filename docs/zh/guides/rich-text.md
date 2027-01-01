# 富文本与解析器

[English](../../en/guides/rich-text.md) | [简体中文](rich-text.md)

`TextBlock` 默认按纯文本渲染（`<` 和 `&` 原样显示）。启用富文本时，在 `TextBlockRenderTextureProducer` 的 Inspector 中选择 **Rich Text Parser**，或在代码中设置 `producer.richTextParserId`。

## 选择解析器

| **Rich Text Parser**（Inspector） | 代码中的 `richTextParserId` | 适用场景 |
| --- | --- | --- |
| **None (Plain Text)**（默认） | `null` 或 `""` | 纯文本，不做标记解析 |
| **Milestro Rich Text** | `Milestro.RichTextParser.XmlRichTextParser.Id`（`milestro_rich_text`） | 内置 XML 风格标记（完整支持 Ruby、竖排样式、占位符、内联图片、链接与元素 ID） |
| **Markdown** | `"markdown"` | 可选 `Milestro.RichText.Markdown` 模块，用于公告、说明文档等常见 Markdown 内容 |
| **TMPro** | `Milestro.RichText.TMPro.TMProRichTextParser.Id`（`tmpro`） | 可选 `Milestro.RichText.TMPro` 模块，用于复用存量 TextMesh Pro 富文本标签 |

传入未知的非空解析器 id 会报错，不会静默回退为纯文本。接入自定义标记格式见[自定义富文本解析器](../development/rich-text-parsers.md)。

## Milestro Rich Text（Milestro Markup）

启用内置 **Milestro Rich Text** 后可使用 XML 风格标记：

```csharp
producer.richTextParserId = Milestro.RichTextParser.XmlRichTextParser.Id;
textBlock.Text =
    "<p><b>粗体</b>、<font color=\"#3366ff\">蓝色</font>、" +
    "<mark>高亮</mark>、<ruby>漢字<rt>かんじ</rt></ruby>与" +
    "<a href=\"help\">链接</a>。</p>";
```

常用能力包括行内样式（`<b>`、`<i>`、`<u>`、`<s>`、`<code>`、`<font>`、`<span>`、`<mark>`）、
段落块（`<p>`）、单/双侧 Ruby（`<ruby>` / `<rt>`）、内联占位符（`<placeholder/>`）、
内联图片与精灵（`<img>`、`<sprite>`）、可点击链接（`<a>`）及元素/文字几何查询。
未知标签和 XML 格式错误会报错（Unity Editor 显示错误详情，Player 显示 `Render Error`），字面 `&` 需转义为 `&amp;`。

完整标签表、CSS 子集、Ruby 规格、占位符、内联图片与几何查询 API 见[Milestro Markup 语法参考](../reference/markup.md)，
与 TMP 的差异见[从 TextMesh Pro 迁移](coming-from-tmpro.md#rich-text-comparison)。

## Markdown

`Milestro.RichText.Markdown` 模块在 Editor 和 Player 场景加载前自动注册 **Markdown**（`markdown`）。
预编译包已包含该模块与 `Markdig.dll`；该模块仅在 **.NET Standard 2.1**（**API Compatibility Level**）下启用，其他配置会自动跳过编译；不需要 Markdown 时可移除 `Milestro.RichText.Markdown/` 及同级 `.meta`。
源码使用者需先按[构建说明](../development/build.md#markdig)编译 Markdig。

```csharp
producer.richTextParserId = "markdown";
textBlock.Text = "# 欢迎\n\n**粗体**、*斜体*、~~删除线~~、`代码`与[帮助](help)。";
```

解析器基于 CommonMark 与 Markdig 的 emphasis extras、任务列表扩展，支持粗体、斜体、删除线、
标题（字重 700，一到六级字号倍率 `1.6`–`1.05`）、段落、列表、任务列表、引用、分隔线、代码片段/代码块、
链接、自动链接与图片；软换行与硬换行均转换为 `\n`。

- **行内代码与代码块**：默认使用 `monospace` 字体族关键字（可通过 `MarkdownStyleOptions` 定制；不含语法高亮）。
- **分隔线**（`---`）：渲染为水平分隔线段落块（可通过 `MarkdownStyleOptions` 定制）。
- **任务列表**（`- [x]` / `- [ ]`）：渲染勾选标记（默认 `☑ ` / `☐ `，可通过 `MarkdownStyleOptions` 定制）。
- **图片**（`![说明](icons/coin)`）：通过共享图片 Provider 加载，默认高度 `1em`、宽度按比例计算；仅当图片地址为空时显示说明文本。
- **链接**：复用 XML 锚点的[链接事件](links-and-accessibility.md)。
- **表格与原始 HTML**：未启用二维表格布局，表格语法与原始 HTML（含 `<img>`）均保留为字面文本。

<a id="tmpro"></a>
## TMPro 兼容解析器

可选的 `Milestro.RichText.TMPro` 模块在 Editor 和 Player 场景加载前自动注册 **TMPro**（`tmpro`），不依赖 TextMesh Pro 或第三方托管库。

```csharp
producer.richTextParserId = Milestro.RichText.TMPro.TMProRichTextParser.Id;
textBlock.Text = "<color=#3366ff><b>你好</b></color> <link=help>帮助</link>";
```

支持 `<b>`、`<i>`、`<u>`、`<s>`、`<strikethrough>`、`<sup>`、`<sub>`、`<color>`、十六进制颜色简写、
`<font>`、`<font-weight>`、`<size>`、`<cspace>`、`<voffset>`、`<mark>`、
`<uppercase>`、`<allcaps>`、`<lowercase>`、`<smallcaps>`、`<nobr>`、`<align>`、
`<br>`、`<link>`、`<noparse>`、`<alpha>`、`<line-height>`、`<indent>`、
`<line-indent>`、`<margin>`、`<margin-left>`、`<margin-right>`、`<width>`。
`<font>` 选择字体族名称，不选择 TMP 字体资产或材质；`<align>` 创建段落块；
`<link=help>` 会把 `help` 同时作为链接事件的 `Href` 与 `Id`，也可用 `TextBlock.TryGetElementGeometryById("help", ...)` 查询链接位置，不自动跳转。

`<alpha=#80>` 保留前景 RGB，将透明度乘以 `128/255`（颜色本身带有的 alpha 也参与相乘）。
`<line-height=85%>` 或 `<line-height=0.85em>` 设置片段行高倍率，使用 Milestro 基于字号的行高模型，不采用 TMP 字体资产的默认行高度量。

段落布局标签接受 `px`、`em`、`%`，并创建段落块：`<indent>` 设置左边距，`<line-indent>` 设置首行缩进，
`<margin>` 同时设置左右边距，`<width>` 限制扣除边距后的行内可用范围（竖排时控制列内可用高度）。
这些块边界可能与 TMP 标签的作用范围不同：

```csharp
textBlock.Text = "<margin=1em><width=75%><line-indent=2em>" +
    "<line-height=120%><alpha=#80>段落</alpha></line-height>" +
    "</line-indent></width></margin>";
```

标签名不区分大小写，未闭合的开始标签在输入末尾自动关闭。
未支持、无效或不匹配的标签会输出 Unity 警告并作为字面文本显示，其内部的受支持标签仍会继续解析。
`<noparse>` 内全部内容按字面显示且不警告（包括 `&amp;` 等实体文本）。
单位与限制见[模块 README](../../../apps/unity-plugins/Milestro.RichText.TMPro/README.md)，完整迁移路径见[从 TextMesh Pro 迁移](coming-from-tmpro.md)。

继续阅读：[Milestro Markup 语法参考](../reference/markup.md) · [Ruby 注音](ruby.md) · [竖排与纵中横](vertical-writing.md) · [富文本展示示例](../examples/README.md)。
