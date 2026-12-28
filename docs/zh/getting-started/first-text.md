# 显示第一段文本

[English](../../en/getting-started/first-text.md) | [简体中文](first-text.md)

本页分三步：在场景里显示第一段文字，不写代码做 1 行横排或注音/竖排小实验，最后按需挂载脚本用代码更新文字。
只想先浏览现成场景时，可直接打开[独立 Demo 工程](install.md#try-demo)（`Assets/Scenes/Demo.unity`）。

## 1. 用 Inspector 显示第一段文字

不需要写任何代码：

1. 在 Hierarchy 中选择 **GameObject → UI → Canvas**（或使用场景里已有的 Canvas）。
2. 在该 Canvas 下创建空对象（**GameObject → Create Empty**），命名为 `Hello Text`。
3. 在 Inspector 中点击 **Add Component → Milestro → Text Block**。
   - `TextBlock` 会在同一对象上自动添加 **`TextBlockRenderTextureProducer`**，不需要手动添加（显示与代码改字找 `TextBlock`，字号/字体/解析器配置找 producer；更多组件分工见[手册首页：选择组件](../README.md#choose-component)）。
4. 在 `RectTransform` 中把 **Width** 和 **Height** 设为非零值，例如 `800 × 200`。
5. 在同一对象的 **`TextBlockRenderTextureProducer`** 里，找到 **Content** 文本框，输入 `Hello, Milestro!`。
6. 确认文字可见：
   - 默认字号为 `36`，默认文字颜色为**白色**（位于 **Text Style → Text Color**）。浅色背景请改为深色以便看清。
   - `TextBlock` 在 Edit Mode 下就会用系统字体回退渲染预览，无需进入 Play Mode 即可看到文字（注意：后续若通过启动脚本注册项目字体，脚本只在 Play Mode 与构建包中执行，Edit Mode 预览不会自动反映运行时注册的字体；配置步骤见[字体注册与回退](../guides/fonts.md)）。

**关于系统字体回退与排查分流：**

未注册自定义字体前，Milestro 默认走**系统字体回退**。不同操作系统内置的中日韩字体不尽相同，跨平台需要一致外观时应随项目注册字体。

- **画面完全空白（连英文都不显示）**：跳到[排查问题：画面完全没有文字](troubleshoot.md#nothing-renders)。
- **英文正常，仅中文/日文或部分字符显示为方块**：插件本身已正常工作，只是当前系统回退缺少对应字形；前往[字体注册与回退](../guides/fonts.md)注册包含目标字符的字体即可。

<a id="mini-experiments"></a>
## 2. 纯 Inspector 1 行小实验（不写代码）

确认第 1 步已经正常出字后，先在不挂脚本的情况下试这两个小实验：

1. 在 `TextBlockRenderTextureProducer` 上将 **Rich Text Parser** 设为 **Milestro Rich Text**。
2. 按下面顺序做两个小实验：

### 实验 A：注音与竖排切换（最快看清差异）

将下面一行粘贴到 **Content**：

```xml
<ruby>上<rt>shàng</rt></ruby><ruby>海<rt>hǎi</rt></ruby>自来水来自海上
```

1. **确认注音生效**：`<ruby>` 与 `<rt>` 标签消失，`shàng`、`hǎi` 分别居中显示在「上」「海」上方。（若汉字或带声调拼音显示为方块，说明插件与解析器已正常工作，只是当前系统回退缺少对应字形，按[字体注册与回退](../guides/fonts.md)注册中文字体即可。）
2. **一键切到竖排**：展开 **Paragraph Style**，将 **Writing Mode** 从 `HorizontalTb` 改为 `VerticalRl`——文字立刻变为由上向下的竖列，拼音随之自动移到汉字右侧。
3. **恢复横排**：继续下面的横排实验前，把 **Writing Mode** 改回 `HorizontalTb`。

### 实验 B：横排样式与标点挤压

粘贴前先明确观察重点：**第 1 行**（高亮、波浪线、蓝色描边）在任何字体下都会生效；**第 2 行**看 `「真的？」` 里 `？` 与 `」` 两个相邻全角标点的间距。

把下面两行粘贴到 **Content**：

```xml
<p><font color="#38bdf8"><b>高亮</b></font> · <span style="text-decoration: underline wavy #f43f5e">波浪下划线</span> · <span style="-webkit-text-stroke: 2px #0284c7">蓝色描边</span></p>
<p><span style="font-feature-settings: 'chws' 0">「真的？」他说。</span> / <span style="font-feature-settings: 'chws' 1">「真的？」他说。</span></p>
```

![Unity Game 视图下的实验 B 预期效果：高亮、波浪下划线、蓝色描边与 chws 标点挤压开关对比](../../assets/preview-unity-game-first-text-zh.png)

对照屏幕结果：

- **如果 `<font>` / `<span>` 标签原样显示**：解析器未生效，确认 **Rich Text Parser** 选的是 **Milestro Rich Text**（详见[排查问题：富文本标签原样显示](troubleshoot.md#rich-text-tags)）。
- **第 1 行（任何字体下都生效）**：标签消失，「高亮」变青色粗体，「波浪下划线」下方出现红色波浪线，「蓝色描边」外缘带蓝色描边。看到这一行生效，即说明 Milestro 与富文本管线已正常接入。
- **第 2 行（标点挤压演示）**：左半边把 `'chws'` 设为 `0`，右半边保持开启，对比两侧 `「真的？」` 里 `？` 与 `」` 的间距。开关说明见[文本与基础样式：OpenType 效果](../guides/text.md#opentype-comparison)。

## 3. 用脚本在运行时修改文字（可选）

> 需要运行时通过代码修改文字时再做这一步。

在 `Hello Text` 上新建并挂载 `FirstText.cs`，直接通过 `TextBlock.Text` 更新文字：

```csharp
using Milestro.Components;
using UnityEngine;

[RequireComponent(typeof(TextBlock))]
public sealed class FirstText : MonoBehaviour
{
    private void Start()
    {
        var textBlock = GetComponent<TextBlock>();
        textBlock.Text = "文字已更新！";
    }
}
```

进入 Play Mode 后，文字会更新为「文字已更新！」。

> **避免互相覆盖**：`FirstText.Start()` 每次进入 Play Mode 都会用「文字已更新！」覆盖 Inspector 里的 **Content**。如果你之后想回到 Inspector 继续测试富文本或换用其他脚本控制正文，请先退出 Play Mode 并禁用或移除 `FirstText`。

## 接下来做什么

基础出字已完成；如果你只需要显示文本，接入工作到这里就结束了。按需求直接进入对应指南：

- **制作逐字对白（打字机）**：[制作视觉小说对话框（逐字打字机）](../guides/typewriter-dialogue.md)
- **修改字号、颜色、字重、间距、OpenType 与描边**：[文本与基础样式](../guides/text.md)
- **注册自定义字体与回退链**：[字体注册与回退](../guides/fonts.md)
- **开启富文本（Milestro Rich Text / Markdown / TMPro）**：[富文本与解析器](../guides/rich-text.md)
- **深入了解 Ruby 与竖排**：[Ruby 注音](../guides/ruby.md) · [竖排与纵中横](../guides/vertical-writing.md)
- **控制换行、溢出、边距与自动尺寸**：[布局与尺寸](../guides/layout.md)
- **创建可编辑输入框**：[创建第一个输入框](first-input.md)
- **从 TextMesh Pro 迁移**：[从 TextMesh Pro 迁移](../guides/coming-from-tmpro.md)
