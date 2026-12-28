# 文本与基础样式

[English](../../en/guides/text.md) | [简体中文](text.md)

本页介绍 `TextBlock` 与 `TextBlockRenderTextureProducer` 的文字更新流程、样式层次、基础排版属性与视觉修饰。

**按任务直接跳转：**

- **注册自定义字体与回退**：[字体注册与回退](fonts.md)
- **开启富文本（Milestro Rich Text / Markdown / TMPro）**：[富文本与解析器](rich-text.md)
- **添加单侧、双侧或带样式的注音**：[Ruby 注音](ruby.md)
- **开启竖排、纵中横与文字方向**：[竖排与纵中横](vertical-writing.md)
- **控制换行、尺寸与边距**：[布局与尺寸](layout.md)
- **完整标签与 CSS 速查**：[Milestro Markup 语法参考](../reference/markup.md)

`TextBlock` 负责在 uGUI 中呈现段落文本，通过 `textBlock.Text` 快捷读写内容，样式与解析器配置保存在自动创建的 `TextBlockRenderTextureProducer`（`Milestro.Components`）上。
分数、按钮文字、状态栏等不换行且无需富文本的内容优先用更轻量的 [TextLabel](text-label.md)；对话、说明文字、链接、Ruby 注音与竖排使用 `TextBlock`（完整组件对照见[手册首页](../README.md#choose-component)与[Unity 组件索引](../reference/components.md)）。

## 更新文字

直接修改内容和样式即可。Canvas 组件会收集同一帧内的连续修改，并在 UI 布局结束后统一处理，因此普通更新不需要手动刷新。

如果代码需要立即刷新布局，可以调用 `producer.RebuildOutput(forceText: false)`；不过纹理绘制可能稍后才完成，屏幕画面随之更新。

默认使用纹理渲染。部分 Canvas 文字还可以尝试实验性字形网格（Mesh Glyph）。使用阴影、彩色 emoji 或整体淡出等不支持的效果时，整个文本框会自动回到纹理渲染，但通常仍能共享纹理图集。完整条件和配置见[渲染参考](../reference/rendering.md#experimental-glyph-meshes)。

## 样式层次

段落渲染从 `TextBlockRenderTextureProducer` 读取三组配置：

| 层次 | 属性 | 控制内容 |
| --- | --- | --- |
| 文本片段 | `producer.textStyle` | 字体族、字号、字重、字宽、倾斜、颜色、间距、locale |
| 段落 | `producer.paragraphStyle` | 对齐、方向、书写模式、单行、省略字符、段间距 |
| 组件布局 | `wrapMode`、`textOverflow`、`margin`、`enableAutoFontSize` | 换行、溢出、内边距、字号拟合 |

`TextBlock.color` 修改源文字颜色（与 CSS `color`、TMPro 一致），推荐使用 `producer.textStyle.textColor`。如需对最终渲染结果叠加 uGUI 染色，请设置 `((Graphic)textBlock).color`。

## 设置文字与基本样式

```csharp
using Milestro.Components;
using Milestro.Model;
using UnityEngine;

var producer = textBlock.GetComponent<TextBlockRenderTextureProducer>();
textBlock.Text = "Milestro 使用 Skia 排版。";
producer.textStyle.size = 40f;
producer.textStyle.textColor = Color.black;
producer.textStyle.fontFamilies = new[] { "Inter", "sans-serif" };
producer.textStyle.weight = FontWeight.Medium;
producer.paragraphStyle.textAlign = TextAlign.Start;
producer.wrapMode = TextBlockWrapMode.Wrap;
producer.textOverflow = TextOverflow.Clip;
```

字重采用 Skia 数值，如 `Thin=100`、`Normal=400`、`Medium=500`、`SemiBold=600`、`Bold=700`、`Black=900`。
`width`、`slant` 分别选择字宽和倾斜，例如 `FontWidth.Condensed`、`FontSlant.Italic`。
`locale` 默认 `zh-Hans`，影响地区字形、断行和回退；已知内容语言时应显式设置，例如 `producer.textStyle.locale = "ja"`。

<a id="opentype-comparison"></a>
## 间距、OpenType 效果、描边与发光

字体自带的 OpenType 特性与 Milestro 默认排版规则是两层机制（见[术语速查：FreeType、OpenType 与 TMP 字体资产](coming-from-tmpro.md#key-terms)）。相邻全角标点挤压（`chws`）在 Milestro 中**默认开启**，无需手动配置特性标签；在片段上把 `'chws'` 设为 `0` 可关闭该片段的挤压，设回 `1` 恢复。需要局部斜线分数或等宽数字时，只要所用字体提供对应特性，即可在 **Milestro Rich Text** 中按片段开启：

![Milestro 横排 OpenType 前后对照：相邻标点挤压与局部斜线分数](../../assets/preview-opentype-diff-zh.png)

> 由 Milestro 原生 Skia + ICU 引擎使用仓内 OFL 测试字体实渲（图中黄/蓝细框与虚线仅为便于定位变化片段的辅助标注）。

- **斜线分数（`frac`）**：源文本保持普通 ASCII `1/2`、`3/4`、`5/8`，开启后在提供该特性的字体上替换为斜线分数：
  ```xml
  <p><span style="font-feature-settings: 'frac' 1">HP 1/2 · MP 3/4 · 5/8</span></p>
  ```
- **等宽数字（`tnum`）**：当计时器或计分板的数字为比例宽度（`11:11` 窄于 `08:08`）时，在提供该特性的字体上可对 `TextBlock` 中的数字片段加 `<span style="font-feature-settings: 'tnum' 1">11:11</span>` 让**数字**逐位对齐（只对齐数字）。
  - **组件与更新成本**：以上片段写法用于 `TextBlock`；高频单行计数器可改用更轻量的 `TextLabel`，它接收纯文本，每帧改字的开销与「预排整句再逐字显现」（`TextBlockTypewriter`）不同，选型时参考[Windows x64 桌面实测基线](../reference/rendering.md#desktop-baseline)。

完整的 `font-feature-settings` 语法与 C# 控制入口，见[Milestro Markup 语法参考：行内样式](../reference/markup.md#inline-style)。

```csharp
producer.textStyle.size = 36f;
producer.textStyle.letterSpacing = 0.5f;
producer.textStyle.wordSpacing = 2f;
producer.textStyle.lineHeight = 1.25f;
producer.paragraphStyle.paragraphSpacing = 12f;
```

`lineHeight` 是倍率而非绝对增量，小于等于零时保留字体自然度量。富文本继承这些值，局部 `cspace` 与 `lheight` 可覆盖字距和行高。相邻 `<p>` 块的前后边距会折叠并与 `paragraphSpacing` 叠加。

`producer.textStyle` 还提供 `outlineColor`/`outlineWidth`（绘制在字形填充下层的描边）、`glowColor`/`glowRadius`（零偏移模糊阴影）、`fontVariations` 和装饰线字段（`decoration`、`decorationStyle`、`decorationColor`、`decorationThickness`）。
`producer.paragraphStyle` 提供 `renderSoftHyphens`（默认开启）、`textAutospace`（默认 `NoAutospace`，仅横排生效，在相邻表意文字与拉丁字母/数字间加 1/8 em 间距且不修改源文本）以及 `strutStyle`。
描边、发光与阴影会画在字形框外，请保留足够边距或行高余量。

继续阅读：[字体注册与回退](fonts.md) · [富文本与解析器](rich-text.md) · [Ruby 注音](ruby.md) · [竖排与纵中横](vertical-writing.md) · [布局与尺寸](layout.md)。
