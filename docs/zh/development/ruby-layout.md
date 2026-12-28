# Ruby 排版引擎实现与底层 API

[English](../../en/development/ruby-layout.md) | [简体中文](ruby-layout.md)

本页面向引擎开发者与直接调用底层 API 的使用者。如果你只需要在 Unity 文本中使用 `<ruby>` 注音，
请先看[Ruby 注音指南](../guides/ruby.md)和[Milestro Markup 语法参考：Ruby](../reference/markup.md#ruby)。

Ruby 使用普通 `ParagraphBuilder::Build()`、`Paragraph::layout()`、`paint()` 管线，
并参与行度量、visitor、路径、原文范围与命中测试。无 Ruby 的段落沿用上游布局路径。

## 输入与索引

C++ 范围是半开 UTF-8 字节偏移：

```cpp
constexpr char base[] = "漢字後";
constexpr char annotation[] = "かんじ";
builder.addText(base, sizeof(base) - 1);
builder.addRuby(0, 6, annotation, sizeof(annotation) - 1);
auto paragraph = builder.Build();
paragraph->layout(200);
paragraph->paint(canvas, 0, 0);
```

C++ API 为 `addRuby(startUtf8, endUtf8, text, length)`，也接受 RubyStyle 重载；C ABI 还导出
`MilestroSkiaTextlayoutParagraphBuilderAddRubyWithStyle`。Unity 提供 `AddRubyUtf8`、`AddRubyUtf16`，
新增代码优先用 `AddRubyText(baseText, annotation, style)`，无需自行算偏移。
上例 `AddRubyUtf8(0, 6, "かんじ")` 标注前两个基文字。

Ruby 不插入基文；后续 UTF-16 API 仍针对原始基文索引。
非 ASCII 输入的字节与 UTF-16 偏移不同。

```csharp
var rubyStyle = new RubyStyle
{
    Position = RubyPosition.Above,
    Alignment = RubyAlignment.SpaceAround,
    FontSizeMultiplier = 0.5f,
    Gap = 2,
};
builder.AddRubyText("漢字", "かんじ", rubyStyle);
builder.AddText("後");
```

注音可按任意顺序注册，范围互不重叠。`AddRuby` 只负责注册范围；范围合法性在 `Build()` 校验，
Unicode、塑形簇与双向合法性在 `layout()` 校验，校验失败时 C ABI 返回 `MILESTRO_API_RET_FAILED`。
清空注音时新建一个 builder 即可。

## 宽度与断行

- 每段注册范围是原子 Ruby 组，基文与注音同列；相邻独立组仍可分开换行。
- 默认宽度取基文与注音推进/墨迹范围的较大者；`Allow` 按基文宽度分配并允许注音溢出，相邻注音各自独立，间距由排版者控制。
- 支持 Start、Center、End、SpaceAround、SpaceBetween；Start/End 跟随双向解析，分散模式向较短一侧加间隔。
- 注音单行置于基文上方/下方，继承首个基文样式或 RubyStyle.textStyle，再乘字号倍率；默认 0.5、间隙 2，实际字体度量影响行高。
- 基文 line-height 可改变行框，但不会改变注音大小或其与基文距离；注音忽略继承与显式 height 覆盖。
- ICU 软/硬断点优先；紧急换行仍保护字素簇、塑形簇、标点、NBSP、word joiner 与组合序列。不可断组超宽时按原字号溢出。
- 默认 `PreserveBase` 将超宽组整体移向容器可用区域，保留前方可视单元间距，分配宽度与固有宽度保持原值。
  零宽容器、基文自身过宽或周边不可断标点仍可能放不下基文；Inline 保留组内居中。
- `Ellipsis` 删除完整 Ruby 组，被省略的位置只显示省略号；`Justify` 在组间分配，组内基文间距保持原值。
- 硬换行保留空行和结尾空行；最大行数、尾随空格、高度及占位符沿用正常段落表示。

## 双向文字

基文字形顺序来自 ICU bidi 与 HarfBuzz。LTR/RTL、多脚本、数字、隔离/覆盖控制及换行 RTL 行保留原生视觉顺序。
注音在独立段落塑形，方向继承父段落。

范围须处于同一解析 bidi level、对齐原始字素簇与塑形簇边界，并避开方向控制、占位符和硬换行；
控制字符可以包围范围。注音须非空、单行、无 tab。

## 查询与缓存

visit/extendedVisit 在基文行包含注音字形，标记 `Paragraph::kRubyAnnotation_VisitorFlag`。
注音 glyph 映射回基文范围，不在源文本中获得独立位置；getPath 包含基文和注音轮廓。
普通范围、glyph、光标查询返回基文布局单元（含 Ruby 留白）；注音随基文单元一起选中与绘制。
超宽组移动时，部分范围单元可能与当前可见墨迹不同。

ParagraphCache 只共享未变化的基文塑形；Ruby 添加留白前分离 glyph 存储，并在宽度变化时恢复放置偏移。
不同注音与独立测量/绘制段落不修改彼此的缓存基文塑形。

## 竖排模式

竖排（`vertical-rl` 与 `vertical-lr`）中，`ruby-position: over` 将注音放在列的物理右侧，
`ruby-position: under` 放在物理左侧；单个 `<ruby>` 提供两个 `<rt>` 时可同时渲染左右双侧注音。
原子性、尺寸、断行及查询规则不变。

## 富文本规格与底层限制

Milestro Markup 中的 `<ruby>` / `<rt>` / `<rp>` 标签与 CSS 属性规格统一维护在
[Milestro Markup 语法参考：Ruby 注音](../reference/markup.md#ruby)。引擎与底层 API 边界：

- `<ruby>` 为单层（不支持嵌套或同侧堆叠），注音墨迹与命中测试随基文单元进行。
- `EditableText` 编辑保持纯文本。
- Ruby 基文范围须避开纵中横区间（交叠会在校验阶段被拒绝）；即使基文有 `text-orientation` 覆盖，注音仍始终按 `mixed` 分类。
