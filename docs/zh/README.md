# Milestro 简体中文手册

[English](../en/README.md) | [简体中文](README.md)

直接使用预编译包即可体验 Demo 或接入 Unity 6 项目，无需从源码构建。按你的当前目标选择入口：

## 按目标直接开始

只需要显示文本的项目，完成**接入项目**并跑通[显示第一段文本](getting-started/first-text.md)即完成基础安装，无需继续配置 Input System。

| 你的目标 | 从这里开始 | 说明 |
| --- | --- | --- |
| **体验 Demo** | [打开独立 Demo](getting-started/install.md#try-demo) | 下载解压即打开 `Assets/Scenes/Demo.unity`，无需手改依赖 |
| **接入项目** | [安装到已有项目](getting-started/install.md#install-existing) → [显示第一段文本](getting-started/first-text.md) | 添加 ParaParty 依赖、解压插件并在场景里显示第一段文字与 Ruby |
| **迁移 TMP** | [从 TextMesh Pro 迁移](guides/coming-from-tmpro.md) | 组件对照、TMPro 兼容解析器与共存方式 |
| **制作输入框** | [创建第一个输入框](getting-started/first-input.md) | 仅可编辑输入需要：配置 Input System 并监听输入事件 |
| **渲染机制与评估方法** | [渲染、合批与评估清单](reference/rendering.md#evaluation-checklist) | 图集合批、渲染后端、显存预算与目标设备自测清单 |
| **遇到问题** | [排查问题](getting-started/troubleshoot.md) | 按空白、缺字、原生库、解析器与焦点症状快速排查 |

> 底层由原生 Skia 与 ICU 管线驱动；源码构建与渲染管线见独立的[开发文档](development/README.md)。

<a id="choose-component"></a>
## 选择组件

| 我要做什么 | 找哪个组件 | 说明 |
| --- | --- | --- |
| 显示对话、段落、富文本、链接、Ruby 或竖排 | `TextBlock` | [文本与基础样式](guides/text.md) |
| 在 Inspector 设置内容、字体、样式与解析器 | `TextBlockRenderTextureProducer`（随 `TextBlock` 自动附加） | [文本与基础样式](guides/text.md) |
| 向 Unity 布局系统报告 `TextBlock` 所需尺寸 | `TextBlockLayoutElement` | [布局与尺寸](guides/layout.md) |
| 逐字显示对白（支持停顿、跳过与富文本） | `TextBlockTypewriter` | [制作视觉小说对话框](guides/typewriter-dialogue.md) |
| 显示高频更新的单行纯文本 UI 标签 | `TextLabel` | [TextLabel](guides/text-label.md) |
| 在 3D 世界空间显示段落或单行标签 | `WorldSpaceTextBlock` / `WorldSpaceTextLabel` | [世界空间文本](guides/world-space.md) |
| 可编辑输入框与 IME | `TextInput` | [输入与 IME](guides/input.md) |
| 单选下拉设置项 | `MilestroDropdown` | [下拉框](guides/dropdown.md) |
| 自定义底层排版或编辑行为 | `ParagraphBuilder` / `EditableText` | [排版引擎](reference/layout-engine.md) |

简单区分：分数、按钮文字、状态栏等不换行且无需富文本的内容优先用 `TextLabel`；对话、说明文字、链接、Ruby 注音与竖排用 `TextBlock`。
`TextBlock` 自动创建 `TextBlockRenderTextureProducer`（二者均位于 `Milestro.Components`
命名空间）。设置 `textBlock.Text` 改文字，样式与解析器设置在 producer 上。
`EditableText` 是 `TextInput` 内部使用的编辑对象，不是可直接添加到场景的组件。

富文本解析默认关闭，使用标记前需在 producer 上启用（Inspector 的 **Rich Text Parser** 选 **Milestro Rich Text**）：

```csharp
producer.richTextParserId = Milestro.RichTextParser.XmlRichTextParser.Id;
```

## 按问题直达

- **玩家昵称、生僻字或带声调拼音显示方块怎么办？** → [字体注册与回退：常见字体问题](guides/fonts.md#common-font-mistakes)
- **假名或拼音怎么跟着正文一起排？** → [Ruby 注音](guides/ruby.md)
- **怎样做不跳行的逐字对白与点击跳过？** → [制作视觉小说对话框（逐字打字机）](guides/typewriter-dialogue.md)
- **怎样让倒计时数字不跳动，或局部开启斜线分数？** → [文本与基础样式：OpenType 效果](guides/text.md#opentype-comparison)
- **旧的 TMP 富文本标签能否直接粘贴？** → [从 TextMesh Pro 迁移：富文本兼容与改写](guides/coming-from-tmpro.md#rich-text-comparison)
- **为什么 Editor 和手机上的字体看起来不一样？** → [字体注册与回退](guides/fonts.md)
- **放大 UI 会不会模糊，Canvas Scaler 或缩放动画怎么触发重绘？** → [渲染、合批与后端：缩放与 SDF 对比](reference/rendering.md#scaling-and-sdf)
- **有没有和 TMP 对照的桌面端实测性能参考？** → [渲染、合批与后端：Windows 桌面实测基线](reference/rendering.md#desktop-baseline)
- **画面空白或富文本标签原样显示怎么排查？** → [排查问题](getting-started/troubleshoot.md)

## 功能指南

- [文本与基础样式](guides/text.md)：文字更新、样式层次、字号字重、间距与描边发光。
- [字体注册与回退](guides/fonts.md)：注册自定义字体、生命周期、查找字体族名与回退链。
- [富文本与解析器](guides/rich-text.md)：选择 **Milestro Rich Text**、**Markdown** 或 **TMPro** 解析器。
- [Ruby 注音](guides/ruby.md)：基本、双侧与带样式注音的快速写法。
- [制作视觉小说对话框（逐字打字机）](guides/typewriter-dialogue.md)：`TextBlockTypewriter` 速度、停顿、点击跳过、切句与富文本/注音组合。
- [竖排与纵中横](guides/vertical-writing.md)：`VerticalRl` / `VerticalLr`、纵中横与文字方向。
- [TextLabel](guides/text-label.md)：单行轻量文本及 UTF-8 更新。
- [布局与尺寸](guides/layout.md)：换行、溢出、边距、内容尺寸、自适应字号、渐变。
- [输入与 IME](guides/input.md)：验证、事件、焦点、移动软键盘。
- [下拉框](guides/dropdown.md)：初始化、候选与提交、翻译刷新、弹出列表布局。
- [滚动与滚动条](guides/scrolling.md)：视口滚动、滚动条连接、Elastic。
- [链接与无障碍](guides/links-and-accessibility.md)：点击、导航、屏幕阅读器。
- [世界空间文本](guides/world-space.md)：3D 标签、纹理分辨率与合批。
- [从 TextMesh Pro 迁移](guides/coming-from-tmpro.md)：概念与 API 对照。
- [富文本展示示例](examples/README.md)：横排、日文竖排、繁体中文竖排 XML 与复现设置。

## 参考资料

- [Unity 组件与事件](reference/components.md)
- [Milestro Markup 语法参考](reference/markup.md)
- [运行时配置](reference/configuration.md)
- [排版引擎参数](reference/layout-engine.md)
- [渲染、合批与后端](reference/rendering.md)
- [已知限制](reference/limitations.md)
- [许可与第三方声明](reference/licensing.md)

## 开发文档

源码构建、自定义解析器、输入提供者集成和性能分析，见[开发文档](development/README.md)。

## 基本要求

- **Unity 与基础依赖**：Unity 6（推荐 `6000.3.27f2`）及 `Packages/manifest.json` 中的 `party.para.util.colors` 与 `party.para.util.unitynative`。
- **可选能力依赖**：可编辑 `TextInput` 需要 `com.unity.inputsystem >= 1.16.0` 与 `InputSystemUIInputModule`；屏幕阅读器需要 Unity `6000.3+` 与内置 `com.unity.modules.accessibility`。
- **原生插件匹配**：运行平台与架构需在[预编译平台清单](getting-started/install.md#platforms)内，且托管源码与原生库必须来自同一修订。

其他入口：[项目 README](../../readme.zh-CN.md) · [开发文档](development/README.md)。
