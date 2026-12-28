# 许可与第三方声明

[English](../../en/reference/licensing.md) | [简体中文](licensing.md)

## Milestro 自有代码

本仓库中的 Milestro 自有源码采用 **MIT License** 许可，全文见仓库根目录
[LICENSE](../../../LICENSE)。

## 主要第三方组件

Milestro 使用或链接了以下主要第三方组件；原生库实际静态链入的组件集合取决于目标平台与构建配置。

| 组件 | 许可证 | 使用位置 |
| --- | --- | --- |
| Skia 及其启用的 `third_party/externals`（如 FreeType、libpng、libjpeg-turbo、libwebp、zlib、expat、skcms） | BSD-3-Clause 及各组件宽松许可 | 静态链入原生 `libMilestro` 库 |
| HarfBuzz | MIT | 原生 `libMilestro` 文本塑形 |
| ICU（`icudtl.dat` 与原生 ICU 库） | Unicode License | 双向文本、断行与大小写映射 |
| `libavif` / `dav1d` | BSD-2-Clause | 原生 `libMilestro` 的 AVIF 解码 |
| `libyuv` | BSD-3-Clause | 图像解码中的 YUV 转换 |
| `ext/skmodules` | 见 [`ext/skmodules/LICENSE`](../../../ext/skmodules/LICENSE) | Skia 文本排版模块支持 |
| Unity PluginAPI 头文件 | Unity Companion License（[`ext/PluginAPI/LICENSE.md`](../../../ext/PluginAPI/LICENSE.md)） | 原生 Unity 插件接口与 iOS 绑定 |
| Markdig（`Markdig.dll`） | BSD-2-Clause | 可选 `Milestro.RichText.Markdown` 模块（模块内含 `license.txt`） |
| `spdlog`、`nlohmann/json` | MIT | 原生日志与 JSON 工具（源码构建与工具） |
| `CLI11`、`googletest` | BSD-3-Clause | CLI 与 C++ 测试目标（仅源码构建） |
| 仓库测试字体（`tests/data/font/`） | SIL Open Font License 1.1（含 [`LiberationSans-Bold.LICENSE.txt`](../../../tests/data/font/LiberationSans-Bold.LICENSE.txt)） | 仅用于仓库测试，不随 Unity 插件包分发 |

## 分发提示

随应用分发 Milestro 时，请保留 Milestro 与实际分发组件对应的版权声明及许可全文。
目前 `Milestro.RichText.Markdown` 模块内附有 Markdig 的 `license.txt`，原生库则会静态链入
Skia 及其启用的第三方依赖；对外发布前请核实实际归档已附齐所分发组件的第三方许可文本。
