# 富文本展示示例

[English](../../en/examples/README.md) | [简体中文](README.md)

`docs/examples/` 下的 3 份 XML 是 **Milestro Rich Text** 的完整功能清单（`milestro_rich_text` 语法），每项能力一条编号；下方预览图由 Milestro 原生 Skia + ICU 引擎实渲，展示同一套能力的精选片段。

> **想先用 1 行代码/文案判断 Unity 接入是否成功？** 建议先做[显示第一段文本：纯 Inspector 1 行小实验](../getting-started/first-text.md#mini-experiments)，或在独立 Demo（`Assets/Scenes/Demo.unity`）进入 Play Mode 打开**多语言排版与文本渲染概览**页，拨动**全角标点挤压**开关即可直接观察 `chws` 实时变化。

## 复现设置

- **字体**：XML 按族名请求 `Google Sans`、`Source Han Sans VF` 与 `Noto Color Emoji`；插件包不带字体文件，未注册时按回退链落到系统字体，可变字重与彩色 Emoji 的外观会随之变化——按[字体注册与回退](../guides/fonts.md)注册项目字体即可。
- **组件**：`RectTransform` 建议 `1000 × 800`（配深色背景）、**Rich Text Parser** = **Milestro Rich Text**、**Text Style → Size** = `32`（关闭 **Auto Font Size**）、**Paragraph Style → Paragraph Spacing** = `12`、**Text Overflow** = `Overflow`。
- **书写模式**：按各节标注设置 **Paragraph Style → Writing Mode**（`HorizontalTb` / `VerticalRl` / `VerticalLr`）；XML 本身不切换书写模式。
- **显示范围**：预览图只展示部分效果，完整 XML 超过一屏，可滚动或改用 `TextOverflow.Page` 分页查看；未绑定图片时 `<placeholder>` 括号间留白，点击链接触发 `TextBlock.onLinkClicked`。

## 1. 横排富文本展示

![Milestro 横排富文本真实渲染效果](../../assets/preview-horizontal-zh.png)

- **XML 源文件**：[`docs/examples/horizontal-example.xml`](../../examples/horizontal-example.xml)（英文原文，对应相同排版能力）
- **书写模式**：`WritingMode.HorizontalTb`
- **重点观察**：中日英与 Emoji 混排回退、带样式的 Ruby 注音、描边/发光/装饰线、可变字重、段落边距、链接与内联占位符。

## 2. 日文竖排展示

![Milestro 日文竖排真实渲染效果](../../assets/preview-vertical-rl-ja.png)

- **XML 源文件**：[`docs/examples/vertical-rl-ja-example.xml`](../../examples/vertical-rl-ja-example.xml)
- **书写模式**：`WritingMode.VerticalRl`（从右向左进列）或 `WritingMode.VerticalLr`（从左向右进列）
- **重点观察**：汉字直立、西文侧转、日期纵中横、竖排单双侧 Ruby、标点挤压与悬挂、竖排折列。

## 3. 繁体中文竖排展示

![Milestro 繁体中文竖排真实渲染效果](../../assets/preview-vertical-rl-zh-hant.png)

- **XML 源文件**：[`docs/examples/vertical-rl-zh-Hant-example.xml`](../../examples/vertical-rl-zh-Hant-example.xml)
- **书写模式**：`WritingMode.VerticalRl` 或 `WritingMode.VerticalLr`
- **重点观察**：繁体中文（`lang="zh-Hant"`）竖排字形与标点、以 Ruby 呈现的注音符号与英文双侧读音、纵中横日期与竖排边距。

## 在 Unity 中复现

1. 按[显示第一段文本](../getting-started/first-text.md)在 Canvas 下创建 `TextBlock`，按上方「复现设置」设置 `RectTransform` 与 `TextBlockRenderTextureProducer` 参数。
2. 加载 XML 内容（二选一）：
   - **直接粘贴**：将目标 XML 全文粘贴到 `TextBlockRenderTextureProducer` 的 **Content** 中。
   - **脚本加载**：将 XML 放入 `Assets/` 导入为 `TextAsset`，把下面的 `LoadShowcaseXml.cs` 挂到同一 `TextBlock` 对象上，在 Inspector 中拖入 **Showcase Asset**，保持设好的 **Writing Mode**，进入 Play Mode：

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

- 浏览超出视口的内容：横排向下滚动，`VerticalRl` 向左滚动，`VerticalLr` 向右滚动（配合 `EventSystem` 与 `TextScrollbar`，见[滚动与滚动条](../guides/scrolling.md)）；体验 `<page/>` 显式分页可将 `textOverflow` 改为 `TextOverflow.Page`。

## 补充注意事项

- **竖排显示成横排**：检查 `TextBlockRenderTextureProducer` 的 **Paragraph Style → Writing Mode** 是否已切换为 `VerticalRl` 或 `VerticalLr`。
- **`<placeholder>` 与交互标签**：自动挂载 UI Prefab 可用 `TextBlockPrefabHost`（见[组件索引](../reference/components.md)），自定义绘制见[内联占位符](../reference/markup.md#inline-placeholders)；点击链接回调见[链接与无障碍](../guides/links-and-accessibility.md)；`<wait/>`/`<speed/>`/`<event/>` 需挂载 `TextBlockTypewriter`（完整脚本见[制作视觉小说对话框](../guides/typewriter-dialogue.md)）；`<action name="..." fallback="..."/>` 在未注册图标时显示 `fallback` 文本。
- **装饰边界**：描边、发光与阴影绘制在字形框外且不扩大渲染纹理，请留出足够边距避免贴边裁切；描边目前不作用于纵中横与 Ruby；`font-feature-settings: normal` 会清空包含默认 `chws` 在内的继承特性。

继续阅读：[Milestro Markup 语法参考](../reference/markup.md) · [Ruby 注音指南](../guides/ruby.md) · [竖排与纵中横](../guides/vertical-writing.md) · [字体注册与回退](../guides/fonts.md)。
