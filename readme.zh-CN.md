<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/hero-typewriter-zh-dark.webp">
  <source media="(prefers-color-scheme: light)" srcset="docs/assets/hero-typewriter-zh-light.webp">
  <img alt="「Milestro」，更好看的 Unity 文字组件。" src="docs/assets/hero-typewriter-zh-light.webp" width="610">
</picture>

[English](readme.md) | [简体中文](readme.zh-CN.md) · [快速开始](docs/zh/getting-started/install.md) · [文档](docs/zh/README.md) · [示例](docs/zh/examples/README.md) · [与 TMP 共存 / 迁移](docs/zh/guides/coming-from-tmpro.md)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/preview-chat-scene-zh-dark.png">
  <source media="(prefers-color-scheme: light)" srcset="docs/assets/preview-chat-scene-zh-light.png">
  <img alt="Milestro 多语种聊天界面预览：展示单片段发光、中文标点挤压与拼音注音、日文假名注音与波浪下划线、希伯来语 RTL/BiDi、韩文输入与彩色 Emoji" src="docs/assets/preview-chat-scene-zh-light.png">
</picture>

面向 Unity 6（uGUI）的多语言文本组件，基于原生 Skia 与 ICU，可与 TextMesh Pro 同场景共存。

## 亮点

- **多语种排版**：[Ruby 注音](docs/zh/guides/ruby.md)、[竖排与纵中横](docs/zh/guides/vertical-writing.md)、全角标点挤压、BiDi / RTL、彩色 Emoji 与 [OpenType 特性](docs/zh/guides/text.md#opentype-comparison)
- **字体与效果**：[运行时字体加载](docs/zh/guides/fonts.md)与可变字重、[XML / Markdown 富文本](docs/zh/guides/rich-text.md)、单片段描边、发光与波浪下划线
- **支持平台**：预编译覆盖 Windows、Linux、macOS、Android、iOS（[支持平台](docs/zh/getting-started/install.md#platforms) · [已知限制](docs/zh/reference/limitations.md)）

## 快速试用

- **试玩 Demo**：从 [GitHub Releases](https://github.com/MorizeroDev/Milestro/releases) 或 [Formal Build](https://github.com/MorizeroDev/Milestro/actions/workflows/workflow-formal.yml) 下载 `milestro-unity-demo.zip`（[打开步骤](docs/zh/getting-started/install.md#try-demo)，首次打开需 Git 与网络拉取两个 ParaParty 依赖）。
- **接入项目**：下载 `milestro-unity-plugins.tar.gz`，按[安装指南](docs/zh/getting-started/install.md#install-existing)与[显示第一段文本](docs/zh/getting-started/first-text.md)接入（或[从源码构建](docs/zh/development/build.md)）。

## 许可证

Milestro 自有源码采用 [MIT 许可](LICENSE)；预编译包内的第三方组件（Skia、ICU、Markdig 等）各自适用其许可，详见[许可与第三方声明](docs/zh/reference/licensing.md)。
