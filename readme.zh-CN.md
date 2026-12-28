<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/hero-typewriter-zh-dark.webp">
  <source media="(prefers-color-scheme: light)" srcset="docs/assets/hero-typewriter-zh-light.webp">
  <img alt="「Milestro」，更好看的 Unity 文字组件。" src="docs/assets/hero-typewriter-zh-light.webp" width="610">
</picture>

[English](readme.md) | [简体中文](readme.zh-CN.md) · [快速开始](docs/zh/getting-started/install.md) · [文档](docs/zh/README.md) · [从 TMP 迁移](docs/zh/guides/coming-from-tmpro.md)

给日文对白标上假名、把横排书页切成竖排，或让中文引号与问号靠得更自然——Milestro 是面向多语言游戏与阅读界面的 Unity 6（uGUI）文本组件。

- **混排与标点更自然**：自动收紧相邻全角标点（如 `？」`），支持彩色 Emoji 与双向文本（BiDi / RTL）。
- **注音、竖排与逐片段控制**：读音直接跟着正文排（`<ruby>`），无需另摆小字号文本框；支持中日韩竖排与竖排里的横向短数字（纵中横），以及在富文本中对单个片段开启等宽数字或斜线分数。
- **直接注册字体与逐字显示**：运行时直接注册项目字体（省去维护 `TMP_FontAsset` 图集），自带描边、发光、波浪下划线与不跳行的逐字对白（[`TextBlockTypewriter` 教程](docs/zh/guides/typewriter-dialogue.md)）。

![Milestro 多语种聊天界面预览：展示英文发光、中文标点挤压与拼音注音、日文假名注音与波浪下划线、希伯来语 RTL/BiDi、韩文输入与彩色 Emoji](docs/assets/preview-chat-scene.png)

> 留意「罗密欧」上方的拼音、日文对白中「愛しい人」下的波浪线，以及希伯来语对白里从左向右读的 Romeo；注音见 [Ruby 注音](docs/zh/guides/ruby.md)，竖排见[竖排与纵中横](docs/zh/guides/vertical-writing.md)，逐字对白见[打字机教程](docs/zh/guides/typewriter-dialogue.md)。

## 与 TextMesh Pro 共存

Milestro 可与 TextMesh Pro 同场景共存，按需用于对白、阅读页、注音或竖排文本框即可；共存方式、组件边界、兼容解析器与迁移步骤见[从 TextMesh Pro 迁移](docs/zh/guides/coming-from-tmpro.md)。

## 选型要点

- **环境与依赖**：Unity 6 + uGUI，随包内置原生 Skia 与 ICU 插件；接入已有项目需通过 UPM 添加 `party.para.util.colors` 与 `party.para.util.unitynative`。
- **字体与渲染**：运行时将 `.ttf`/`.otf`/`.ttc`/`.woff2` 作为 `.bytes` `TextAsset` 注册（非拖拽 Unity `Font`），默认绘制到共享 `RenderTexture` 图集（预算与自测见[渲染与评估](docs/zh/reference/rendering.md#evaluation-checklist)）。
- **预编译平台**：Windows / Linux x64、macOS arm64、Android arm64、iOS arm64，详见[支持平台](docs/zh/getting-started/install.md#platforms)与[已知限制](docs/zh/reference/limitations.md)。

## 快速试用

- **先试 Demo**：从 [GitHub Releases](https://github.com/MorizeroDev/Milestro/releases) 或 [Formal Build](https://github.com/MorizeroDev/Milestro/actions/workflows/workflow-formal.yml) 下载 `milestro-unity-demo.zip`，按[体验 Demo](docs/zh/getting-started/install.md#try-demo) 解压后用 Unity 6 打开（首次打开需 Git 与网络拉取两个 ParaParty 依赖）。
- **接入项目**：下载 `milestro-unity-plugins.tar.gz`，按[安装指南](docs/zh/getting-started/install.md#install-existing)与[显示第一段文本](docs/zh/getting-started/first-text.md)接入。
- **完整文档**：[简体中文手册](docs/zh/README.md) · [从 TMP 迁移](docs/zh/guides/coming-from-tmpro.md) · [富文本示例](docs/zh/examples/README.md) · [源码构建](docs/zh/development/build.md)

## 许可证

Milestro 自有源码采用 [MIT 许可](LICENSE)；预编译包内的第三方组件（Skia、ICU、Markdig 等）各自适用其许可，详见[许可与第三方声明](docs/zh/reference/licensing.md)。
