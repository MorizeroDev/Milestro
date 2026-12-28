# 竖排与纵中横

[English](../../en/guides/vertical-writing.md) | [简体中文](vertical-writing.md)

Canvas `TextBlock`（固定尺寸、自适应宽度及 `TextHeightMode.Auto`）与 `WorldSpaceTextBlock` 均支持从右向左进列（`VerticalRl`）和从左向右进列（`VerticalLr`）两种竖排模式。

## 开启竖排

在 `TextBlockRenderTextureProducer` 的 Inspector 中展开 **Paragraph Style**，将 **Writing Mode** 设为 `VerticalRl` 或 `VerticalLr`，或在代码中设置：

```csharp
producer.paragraphStyle.writingMode = WritingMode.VerticalRl;
// 如需从左向右进列，使用 WritingMode.VerticalLr。
```

列内文字从上到下排列，字体回退、富文本、链接、滚动、边距与自适应字号复用同一套排版管线。
竖排中 Ruby 的 `ruby-position: over` 位于列的右侧，`ruby-position: under` 位于列的左侧，两个 `<rt>` 会同时显示在左右两侧。
竖排的尺寸、缩进与对齐细节见[布局与尺寸：竖排尺寸与对齐](layout.md#vertical-writing-vertical-rl)。

## 纵中横（Tate-chu-yoko）

在竖排中，可以把日期、短数字或短词横向排入单个汉字宽度（启用 **Milestro Rich Text** 解析器）：

```xml
<span style="text-combine-upright: all">2025</span>年
<span style="text-combine-upright: digits 2">2026年12月25日</span>
<span style="text-combine-upright: all; --milestro-text-combine-upright-sizing: grow">netnewswire</span>
```

组合片段按横向排版、不旋转，在列内占一 em；换列、两端对齐和省略时作为整体，点击命中仍保留真实字符索引。
默认 `squeeze` 将过宽片段横向压到一 em；`grow` 保持自然宽度并扩大列宽。

- 支持 `text-combine-upright: none | all | digits [2..4]`，连续 `all` 文本组成一组。
- 显式设置 `text-combine-upright: digits` 后，连续 ASCII 数字长度在 2 到指定上限之间会自动组合（上限默认 `2`，可设 `2`–`4`），超长数字串整串跳过。例如 `digits`（或 `digits 2`）下，`2026年12月25日` 只组合 `12` 和 `25`，保留 `2026` 不组合；未标记的数字遵循正常文字方向规则。
- 组内必须采用一致样式，不能跨硬换行、`<placeholder/>` 占位符或 Ruby 基文。
- 横排模式下会忽略纵中横标记。

## 文字方向（`text-orientation`）

默认 `mixed` 遵循 Unicode `Vertical_Orientation`：中日韩文字直立、拉丁字母和数字侧转。可按段落或片段覆盖：

```xml
<span style="text-orientation: upright">ABC123</span>
<span style="text-orientation: sideways">漢字ABC</span>
```

- `upright`：逐字直立，不会合并数字（合并数字请使用上面的纵中横）。
- `sideways`：将整个片段顺时针旋转 90°，包括中日韩文字；`sideways` 范围内忽略纵中横标记。
- 横排模式下忽略所有方向标记。

## 当前边界

- `TextInput`、`TextLabel` 和 `WorldSpaceTextLabel` 仅支持横排。
- 竖排基础方向固定为 LTR，不支持强 RTL 内容。对齐支持 `Start`、`End`、`Center`、`Justify`，`Left`/`Right` 回退为 `Start`。
- 不支持的组合会输出 Editor 诊断信息。

继续阅读：[Ruby 注音](ruby.md) · [布局与尺寸](layout.md#vertical-writing-vertical-rl) · [富文本展示示例](../examples/README.md)。
