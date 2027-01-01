# 开发文档

[English](../../en/development/README.md) | [简体中文](README.md)

这里介绍如何扩展 Milestro 和修改源码。安装插件、使用组件和配置界面，
请从[用户手册](../README.md)开始。

- [源码构建与打包](build.md)：从拉依赖到打出 Unity 插件包（绑定生成与 CI）。
- [文字管线](text-pipeline.md)：一段文本从更新、排版、字形缓存到生成网格的流程。
- [自定义富文本解析器](rich-text-parsers.md)：用自己的标记语法扩展富文本（注册解析器、构造段落载荷）。
- [内联图片与占位符](inline-images-design.md)：让图片和占位符跟着文字一起排版（资源来源、生命周期与样式）。
- [Ruby 排版引擎实现与底层 API](ruby-layout.md)：注音如何对齐正文、跟随断行并被缓存（C++ 底层 API）。
- [HybridInput](hybrid-input.md)：按键、已提交文字与 IME 组合由哪个提供者接管，以及分发与所有权规则。
- [TextInput 无障碍设计](accessibility-design.md)：如何向屏幕阅读器暴露输入值、编辑状态与光标、选区变化。

托管代码和原生插件必须来自同一修订。修改 C API 后，通过 `./gradlew h2cs`
重新生成绑定，不要手动修改生成文件。
