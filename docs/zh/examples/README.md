# 富文本展示示例

[English](../../en/examples/README.md) | [简体中文](README.md)

以下 XML 文件可直接作为 TextBlockRenderTextureProducer.content，两种手册共用同一份素材。
请选择 **Milestro Rich Text**（`milestro_rich_text`）解析器。

| 文件 | 书写模式 | 内容 |
| --- | --- | --- |
| [横排展示](../../examples/horizontal-example.xml) | `HorizontalTb` | 行内样式、双向段落、对齐、边距、OpenType、可变字体轴、描边/阴影、装饰线、软连字符、自动微间距、BudouX 语义断行、`balance`/`pretty` 断行、标点悬挂、`text-box-trim`、`<code>`、链接、富文本与双侧 Ruby、染色内联图片、占位符、`<action>` 按键提示、打字机标签与 `<page/>` 分页 |
| [日文竖排](../../examples/vertical-rl-ja-example.xml) | `VerticalRl` / `VerticalLr` | 方向、手动与 `digits` 自动纵中横、列对齐、缩进、描边/阴影、完整竖排装饰线（含 `overline` 傍线与 `double`/`dotted`/`dashed`/`wavy`）、可变字体轴、右/左侧及双侧 Ruby、BudouX 语义断行、`balance`/`pretty` 断行、标点悬挂、染色内联图片、占位符、`<action>` 按键提示与叙事/分页标签 |
| [繁体中文竖排](../../examples/vertical-rl-zh-Hant-example.xml) | `VerticalRl` / `VerticalLr` | 同类竖排排版能力与读音注释 |

## 显示素材

按 [入门](../getting-started/first-text.md) 创建 Canvas TextBlock，固定非零尺寸，例如 1000 × 800，使用深色背景。
将 XML 全文复制到 Content，或将 XML 放入 Assets，导入为 TextAsset 后赋给脚本的 showcaseAsset。
XML 不设置书写模式，组件必须手动选择：

```csharp
using Milestro.Components.Internal;
using Milestro.Model;
using UnityEngine;

var producer = textBlock.GetComponent<TextBlockRenderTextureProducer>();
producer.richTextParserId = Milestro.RichTextParser.XmlRichTextParser.Id;
producer.enableAutoFontSize = false;
producer.textStyle.size = 32f;
producer.textStyle.textColor = Color.white;
producer.paragraphStyle.singleLine = false;
producer.paragraphStyle.textDirection = TextDirection.Ltr;
producer.paragraphStyle.textAlign = TextAlign.Start;
producer.paragraphStyle.paragraphSpacing = 12f;
producer.paragraphStyle.writingMode = WritingMode.HorizontalTb;
producer.wrapMode = TextBlockWrapMode.Wrap;
producer.textOverflow = TextOverflow.Overflow;
producer.content = showcaseAsset.text;
```

显示任一竖排示例时，将 `writingMode` 改为 `WritingMode.VerticalRl`（从右向左进列）或 `WritingMode.VerticalLr`（从左向右进列）；Canvas `TextBlock`（含 `TextHeightMode.Auto`）与 `WorldSpaceTextBlock` 均支持竖排。若将 `textOverflow` 切换为 `TextOverflow.Page`，可直接体验 `<page/>` 显式分页与视口自动分页。
内容超过一屏：横排向下滚，竖排向左看后续列。指针交互需 EventSystem，可用 TextScrollbar，见
[滚动](../guides/scrolling.md)。比较字号和偏移时保持 auto font size 关闭。
外层 font size=32 与组件字号一致，使块边距 em 采用相同参考。
横排改宽度观察换行，竖排改高度观察换列。

## 预期结果与限制

- 请求的 Google Sans、Source Han Sans VF、Noto Color Emoji 等不随包附带；字形、字重、地区替换取决于实际字体。
- 链接只返回应用数据，不自动打开浏览器。
- `placeholder` 仅保留几何占位，可挂载 `TextBlockPrefabHost` 按 `key` 自动池化绑定交互式 UI Prefab，或通过 `TryGetPlaceholderGeometrySnapshot` 自行放置视觉对象；未接入时留白正常。`<action name="..." fallback="..."/>` 通过 `InputPromptService`（及 `InputSystemPromptBinder`）动态解析当前控制方案图标或文本，未注册时回退显示 `fallback`。
- `<wait/>`、`<speed/>`、`<event/>` 为零宽叙事时间轴标签，静态渲染不产生额外空隙，配合 `TextBlockTypewriter` 可驱动零重排逐字揭示与事件回调；`<page/>` 在 `Overflow` 模式下作为普通新段落连续显示，在 `Page` / `Linked` 模式下触发显式分页。
- 横排相邻段落上下边距折叠。竖排上下边距是物理垂直 inset，右左边距折叠后与 `paragraphSpacing` 一起控制段间水平距离。
- 竖排示例标题的 `margin-right`/`left` 分别设置块前、块后间距。
- 竖排正基线偏移向右、负偏移向左；首列缩进沿 Y。竖排 Ruby `over` 位于列右侧，`under` 位于列左侧，单个 `<ruby>` 内提供两个 `<rt>` 时同时渲染左右双侧注音；竖排装饰线完整支持 `underline`、`overline`（傍线）与 `line-through` 及 `solid`/`double`/`dotted`/`dashed`/`wavy` 线型。
- 竖排示例排除尚不支持的负字距、RTL 与 `text-autospace`；描边目前不作用于纵中横与 Ruby；中文注释使用 Ruby，不意味着另有独立注音符号排版引擎。
- 描边、发光与阴影不扩展纹理边界，可能被布局矩形裁切，请保留足够边距。
- font-feature-settings: normal 清空包含默认 chws 的全部继承特性，不恢复预设列表。
- 如需在运行时查询展示文本的字素簇、词、行与命中测试，可使用 `TextBlock` 几何查询 API（`TryGetTextBoxes`、`TryGetGraphemeClusterAt`、`TryHitTestPoint`、`TryGetWordRange`、`TryGetLines`）。

继续阅读 [富文本](../guides/text.md#rich-text)、[竖排](../guides/text.md#vertical-writing)、
[Ruby](../reference/ruby-layout.md)。
