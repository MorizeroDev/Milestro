# Milestro Markup 语法参考

[English](../../en/reference/markup.md) | [简体中文](markup.md)

本页是内置 **Milestro Rich Text** 解析器（`milestro_rich_text`，
`Milestro.RichTextParser.XmlRichTextParser.Id`）的完整语法规格。
启用解析器、对比 Markdown / TMPro，见[富文本与解析器](../guides/rich-text.md)；
字体注册与竖排指南见[字体注册与回退](../guides/fonts.md)与[竖排与纵中横](../guides/vertical-writing.md)。

## 快速查找

- **想加粗、改色、设字号或字距**：[行内样式](#inline-style)
- **想控制段落对齐、缩进或边距**：[段落块](#paragraph-blocks)
- **想添加注音或查 `<rt>` 样式边界**：[Ruby 注音](#ruby)
- **想插入图片、Sprite 或按钮占位**：[内联占位符](#inline-placeholders) · [内联图片与 Sprite](#inline-images)
- **想查点击链接或元素/字符坐标**：[元素 ID 与几何查询](#element-geometry)
- **想排查标签原样显示或 `Render Error`**：[XML 解析规则](#xml-parser-rules)

## 支持的标签

| 标签 | 效果 |
| --- | --- |
| `<b>`、`<strong>` | 字重 700 |
| `<i>`、`<em>` | 斜体 |
| `<u>` | 下划线 |
| `<mark>` | 默认黄色的文字背景 |
| `<s>`、`<del>` | 删除线 |
| `<sup>`、`<sub>` | 上下标 |
| `<code>` | 等宽代码片段 |
| `<font>` | 行内颜色、字号、字重、字体族与 CSS |
| `<span>` | 底层片段覆盖 |
| `<p>` | 段落块、对齐、方向与块样式 |
| `<br>` | 强制换行 |
| `<placeholder width=".." height=".." key=".."/>` | 不自行绘图的内联占位框 |
| `<img src=".." width=".." height=".."/>` | 通过资源 Provider 加载的内联图片 |
| `<sprite ...>...</sprite>` | 从 Sprite Provider 借用精灵，属性和内部 XML 交给 Provider |
| `<a href="target" id="optional-id">` | 可点击范围 |
| `<ruby>基文<rt>注音</rt></ruby>` | Ruby 注音（支持一到两个 `<rt>`） |
| `<rp>` | Ruby 中供 HTML 回退使用的文本，不显示 |
| `<style name="..">...</style>` | 应用 `MilestroStyleSheet` 中的命名样式规则（接受 `name`、`class`、`style`、`id`） |
| `<page/>`、`<pagebreak/>` | 显式分页符（配合 `TextOverflow.Page` / `Linked`） |
| `<wait time=".."/>` | 打字机停顿标记（支持 `time`、`seconds` 或 `ms`，配合 `TextBlockTypewriter`） |
| `<speed rate=".."/>` | 打字机速度倍率标记（支持 `rate` 或 `value`，也可包裹子节点） |
| `<event id=".."/>` | 打字机时间线事件标记（支持 `id`/`name` 与可选 `arg`/`value`，也可包裹子节点） |
| `<action name=".." fallback=".."/>` | 绑定 `InputPromptService` 的内联输入提示 |

未知标签会被拒绝。Unity Editor 显示错误详情，Player 构建回退显示 `Render Error`。

<a id="inline-style"></a>
## 行内样式

`<font>` 接受常用行内属性：

```xml
<font color="#3366ff" size="48" weight="700" face="Inter">
  蓝色粗体
</font>
```

`<span>` 接受更底层的行内覆盖属性：

| 属性 | 含义 |
| --- | --- |
| `cspace` | 额外字距（点） |
| `voffset` | 绝对基线偏移 |
| `voffset-em` | 以 em 为单位的基线偏移 |
| `fscale` | 正数的绝对字号倍率 |
| `lheight` | 正数的行高倍率 |
| `lang` | 语言区域（locale） |
| `face` | 字体族列表 |
| `weight`、`width`、`slant` | 字重、字宽与倾斜轴 |

`<font>`、`<span>` 及其他行内元素也支持 `style` 属性中的轻量 CSS 子集：

- `font-kerning: auto | normal | none`
- `font-feature-settings: normal` 或逗号分隔的四字符 OpenType 特性设置（如 `'frac' 1`、`'tnum' 1`、`'liga' 0`）：按片段开关字体提供的 OpenType 特性，`normal` 会清空继承的特性设置；C# 侧可通过 `TextStyle.SetFontFeature(string feature, int value)` 与 `TextStyle.ResetFontFeature()` 控制（效果对照见[文本与基础样式：OpenType 效果](../guides/text.md#opentype-comparison)）
- `font-variation-settings: normal` 或逗号分隔的可变字体轴设置（如 `'wght' 650`）；
  支持任意四字符 OpenType 轴标签（`wdth`、`opsz`、`slnt`、`GRAD` 及自定义轴），字体不支持的轴会被忽略
- `text-decoration-line`、`text-decoration-style`（`solid`、`double`、`dotted`、`dashed`、`wavy`）、
  `text-decoration-color`、`text-decoration-thickness`（相对字体默认粗细的倍率）及 `text-decoration` 简写
- `text-shadow: <x> <y> [<blur>] [<color>]` 列表或 `none`（模糊半径映射为半值高斯 sigma）
- `-webkit-text-stroke: <width> [<color>]`（别名 `--milestro-text-stroke`）：在字形填充下层绘制圆角描边，
  宽度为向外可见扩展量
- `white-space: normal | nowrap`
- `text-transform: none | lowercase | uppercase | smallcaps`
- `background-color: <color>`，支持基本 CSS 颜色名、`transparent`、`#RGB[A]`、`#RRGGBB[AA]`、
  `oklab()` 与 `oklch()`

`<mark>` 默认使用黄色背景，可通过行内 `background-color` 覆盖。`background-color`
也可用于其他行内元素，只绘制背景而不改变前景色：

```xml
<mark>默认黄色高亮</mark>
<mark style="background-color: #3366ff80">自定义半透明高亮</mark>
```

`lowercase` 与 `uppercase` 使用 ICU 和组件 locale 执行大小写转换，行内 `lang` 可覆盖。
`smallcaps` 沿用 TextMesh Pro 语义：将原小写字母转为大写并以有效字号的 80% 显示，
原大写与其他字符保持完整字号（属模拟小型大写，而非 OpenType 小型大写特性）。
转换可能改变文本长度（如 `ß` 变为 `SS`）。该属性可继承，使用 `none` 恢复原文。

`normal` 保持默认自动换行；`nowrap` 禁止范围内的软换行（对应 TMPro 的 `<nobr>`），
也适用于竖排换列，显式 `<br/>` 和换行符仍强制断行。超出可用行内范围的内容会溢出，不会自动缩小。

块元素（`<p>`）还支持 `text-autospace: normal | ideograph-alpha | ideograph-numeric | no-autospace`
和 `hyphens: manual | auto | none`。软连字符（U+00AD）仅在实际断行处绘制连字符。

竖排专用属性（`text-combine-upright`、`text-orientation`、`--milestro-text-combine-upright-sizing`）
见[竖排与纵中横](../guides/vertical-writing.md)。

XML 双引号属性内如需写双引号特性标签，请转义为 `&quot;`。

<a id="paragraph-blocks"></a>
## 段落块

`<p>` 开始一个新的段落块，支持 `align`、`dir` 和 `style`：

```xml
<p align="center" dir="ltr" style="text-indent: 2em; margin-bottom: 12px">
  居中并带首行缩进的段落。
</p>
```

支持的段落 CSS 包括 `text-indent`（`px`、`em`、`%`）以及 `margin`、`margin-top`、`margin-right`、
`margin-bottom`、`margin-left`。边距接受非负 `px`、`em`、`%`，竖排还支持 `vw`、`vh`；
`margin` 简写接受一到四个值，按 CSS 上、右、下、左顺序展开。横排左右边距缩进每行、上下边距控制块间距；
竖排（`vertical-rl` 与 `vertical-lr`）上下边距缩进列内范围、右左边距控制块前/块后间距。
块边距与组件外围的 `TextBlock` 边距相互独立。

`em` 依段落继承字号计算。负 `text-indent` 可画入水平边距，但可用宽度仍按边距内计算。
不支持 CSS `hanging` 与 `each-line`。

<a id="ruby"></a>
## Ruby 注音

快速上手示例见[Ruby 注音指南](../guides/ruby.md)。本节是 Milestro Markup 中 Ruby 语法、属性与限制的完整规格说明。

### 基本结构与 `<rp>` 回退文本

- 基文必须非空，每个 `<ruby>` 可包含 **1 或 2 个 `<rt>`**；每个 `<rt>` 内容必须非空、单行且不含制表符（Tab）。
- 首个 `<rt>` 之后只允许出现 `<rt>` 或 `<rp>`，不能再穿插普通文字或其他标签。
- 允许使用可选 `<rp>`（例如 `<ruby>漢字<rp>(</rp><rt>かんじ</rt><rp>)</rp></ruby>`）：`<rp>` 必须为无属性的非空纯文本，解析器会接受并隐藏其内容，方便与 HTML 回退写法兼容。

### 读音位置与双侧注音（`ruby-position`）

- `ruby-position: over`（默认）：横排在基文上方，竖排（`vertical-rl` / `vertical-lr`）在列的物理右侧。
- `ruby-position: under`：横排在基文下方，竖排在列的物理左侧。
- **双侧注音**：在一个 `<ruby>` 中写两个 `<rt>` 时，两侧必须各占一侧（横排上下各一，竖排左右各一）；若在同侧放两个 `<rt>` 会被拒绝。

```xml
<ruby style="ruby-position: over">東京<rt>とうきょう</rt></ruby>
<ruby>東京<rt>とうきょう</rt><rt>Tokyo</rt></ruby>
```

### 对齐、外伸与超宽处理

**`ruby-align`**（对齐方式）：

| 值 | 行为 |
| --- | --- |
| `start` | 起始端对齐 |
| `center` | 居中对齐 |
| `space-around`（默认） | 分散对齐，将额外间距平均分配到较短一侧字符的两侧 |
| `space-between` | 两端对齐，将额外间距分配到较短一侧字符之间 |

- 不支持 `end`；传入上述 4 个值之外的值会触发解析错误。

**`ruby-overhang`**（注音外伸）：

| 值 | 行为 |
| --- | --- |
| `auto`（默认） | 按基文宽度分配排版空间，允许注音墨迹适度伸出到相邻单元格上方/下方（不做相邻注音避让） |
| `none` | 按基文与注音的较大宽度分配空间，不向外伸出 |

**`--milestro-ruby-overflow`**（超宽组处理）：

| 值 | 行为 |
| --- | --- |
| `preserve-base`（默认） | 超宽 Ruby 组靠向容器可用区域，优先保留基文可读 |
| `inline` | 保持组内居中 |

### 字号与间距

- `--milestro-ruby-size`：注音相对基文字号的倍率，须为有限正数（`> 0`），默认 `0.5`。
- `--milestro-ruby-gap`：注音与基文之间的间距，须为有限非负数（`>= 0`），默认 `2` 单位。基文的 `line-height` 不会缩放注音或改变此间距。

```xml
<ruby style="ruby-position: over; ruby-align: center; ruby-overhang: none; --milestro-ruby-overflow: inline; --milestro-ruby-size: 0.6; --milestro-ruby-gap: 4">排版<rt>typography</rt></ruby>
```

### `<rt>` 内允许的标签与实际生效样式

注音片段（`RubyTextRun`）当前仅传递**文本（含 `lowercase`/`uppercase` 大小写转换）、颜色、字重与斜体**。下表将“解析器是否接受”与“注音上的实际绘制效果”分列说明：

| 标签或属性 | 解析器行为 | 注音上的视觉效果 |
| --- | --- | --- |
| `<b>`、`<strong>` | 支持 | 影响字重 |
| `<i>`、`<em>` | 支持 | 影响斜体 |
| `<font>`、`<span>`、`style`、`class`、`<style>` | 支持 | 仅颜色、字重、斜体与大小写转换生效；字体族、背景、装饰线等其他属性不在注音上绘制 |
| `<u>`、`<s>`、`<del>` | 支持（不报错） | 不绘制装饰线 |
| `<mark>` | 支持（不报错） | 不绘制背景 |
| `<code>` | 支持（不报错） | 沿用当前字体（不切换等宽），进入时重置继承的大小写转换；颜色、字重、斜体与大小写转换仍可由样式表或行内 `style`/`class` 设置 |

### 限制

- 不支持嵌套 `<ruby>` 或同侧多层堆叠注音。
- `<ruby>` 内部会忽略 `<placeholder/>`；Ruby 基文范围不能与纵中横（`text-combine-upright`）交叠，也不能跨硬换行或双向控制字符边界。
- 竖排中即使基文覆盖了 `text-orientation`，注音文字仍按 `mixed` 方向处理。
- 可编辑 `TextInput` / `EditableText` 保持纯文本，不渲染 Ruby。
- 引擎级 C++ UTF-8 偏移、断行算法、`ParagraphBuilder` API 与缓存细节见[开发文档：Ruby 排版实现](../development/ruby-layout.md)。

<a id="inline-placeholders"></a>
## 内联占位符

`<placeholder/>` 只预留内联空间、不自行绘图，方便应用把自定义视觉对象摆到对应位置：

```xml
得分：<placeholder width="24" height="24" key="coin-icon"/> 1200
```

`width` 和 `height` 须为正数，`key` 为可选应用字符串。占位框在换行时作为原子单元，
在源文本中占一个 U+FFFC 字符；必须为空元素，且在 `<ruby>` 内会被忽略。

Milestro 只提供几何快照，视觉摆放与动画由应用负责：

```csharp
if (textBlock.TryGetPlaceholderGeometrySnapshot(out var snapshot))
{
    foreach (var item in snapshot.Geometry)
    {
        // item.Key、item.StartUtf16、item.Visible
        // item.Rect 处于段落布局单位，结合 PaintPosition 和自适应字号 FitScale 转为纹理像素：
        Vector2 centerPixels = snapshot.PaintPosition + item.Rect.center * snapshot.FitScale;
    }
}
```

当 `ContentVersion` 或 `Generation` 变化时重新读取快照。

<a id="inline-images"></a>
## 内联图片与 Sprite

```xml
<img src="icons/coin" width="24" height="24"/>
<img src="addressable://icons/coin" style="height: 1em; object-fit: contain"/>
```

`<img>` 必须提供非空 `src`，由 `TextBlock` 的子级 uGUI Overlay 绘制。Overlay 跟随滚动、缩放、
横竖排和父级遮罩，默认不拦截射线。旧版不带 `src` 的占位 `<img>` 应迁移为 `<placeholder>`。

普通 `src` 交给 `ImageResources.Providers.DefaultProvider`，`scheme://` 选择已注册 Provider。
内置支持 `file://` 和 `data:image/...`；Addressables 等来源由应用实现 `IImageResourceProvider`
并调用 `ImageResources.Providers.Register` 注册。Provider 负责跨 `TextBlock` 缓存及底层资源所有权，
`TextBlock` 只持有租约并在内容变化、producer 禁用或销毁时释放。更换 Provider 后调用
`textBlock.RefreshInlineImages()` 重试已有内容。

图片尺寸支持正数 `px`/`em`，边距支持一到四个非负 `px`/`em` 值；CSS 尺寸覆盖标签属性。
只指定一边时按固有比例推导另一边；两边均为 `auto` 时使用 Provider 建议尺寸，没有建议时高度为 `1em`，
加载前暂用 1:1。另支持 `vertical-align: middle | top | bottom | baseline`、`object-fit`、
`object-position`、`opacity` 与可继承覆盖的 `visibility`。资源加载完成后自动触发重新测量与布局。
完整 Provider 契约、Data URI/SVG 规则与生命周期见[内联图片设计](../development/inline-images-design.md)。

XML 也支持 `<sprite name="coin"/>` 和 `<sprite pack="items"><item id="coin"/></sprite>`。
设置 `SpriteResources.Provider` 为应用的 `ISpriteResourceProvider`；它接收全部属性与保留结构的内部 XML，
返回 `InlineResourceBorrow`（其 `Resource` 为 `ImageResource`）。Milestro 仅借用 Unity Sprite，
归还时调用 owner 的回调，资源仍归 owner 所有；内部片段只交给 Provider 使用。尺寸、CSS 与刷新方法与 `img` 共用。
两类 Provider 均可通过 `suggestedHeight: InlineResourceLength.Em(1.2f)` 或
`InlineResourceLength.Pixels(24)` 提供默认排版尺寸，标签或 CSS 显式尺寸优先。

<a id="element-geometry"></a>
## 元素 ID 与几何查询

可渲染元素接受非空、区分大小写的 `id`，可用于 `<placeholder/>`、段落、文字范围或空锚点：

```xml
<p id="chapter"></p>
<p id="paragraph">这里有<span id="label">一段文字</span>和
<placeholder id="icon" width="24" height="24" key="coin-icon"/>。</p>
```

布局完成后调用 `TextBlock.TryGetElementGeometryById` 查询：

```csharp
if (textBlock.TryGetElementGeometryById("icon", out var element))
{
    Debug.Log(element.ContentRect);
    Debug.Log(element.CanvasRect);
}
```

`ContentRect` 使用未滚动的内容坐标，原点在左上角、Y 向下，单位与 `TextScrollState` 一致
（横排读 y、竖排读 x）。`CanvasRect` 使用 `TextBlock` `RectTransform` 本地坐标、Y 向上，
包含当前滚动偏移且不按视口裁剪。空元素返回文本位置处的零尺寸矩形；重复 ID 返回文档顺序中的第一个。
ID 缺失或尚无布局几何时返回 `false`。

`id` 用于几何查询，`<placeholder>` 的 `key` 用于应用识别占位内容，两者可同时使用。
ID 不会自动滚动；定位代码见[按元素 ID 定位](../guides/scrolling.md#jump-to-an-element-id)。

## 文字几何查询

`Paragraph` 与 `TextBlock` 提供只读几何查询，用于划词词典、高亮批注、语音同步等。
所有偏移均为去标记纯文本（见 `TextBlock.TryGetPlainText`）的 UTF-16 下标；`TextBlock`
结果与 `TryGetElementGeometryById` 的 `CanvasRect` 处于同一局部坐标系，无布局时返回 `false`。

```csharp
// 混合 LTR/RTL 区间或跨行区间会得到多个可能不相邻的矩形。
var boxes = new List<TextBlockTextBox>();
textBlock.TryGetTextBoxes(start, end, boxes);   // 每个矩形带有文字方向

// 两阶段命中测试：最近的字素簇、点是否落在其内部、最近的插入点偏移。
if (textBlock.TryHitTestPoint(localPoint, out var hit))
{
    Debug.Log($"{hit.Cluster.StartUtf16}-{hit.Cluster.EndUtf16} exact={hit.IsExactHit} caret={hit.CaretOffsetUtf16}");
}

textBlock.TryGetWordRange(hit.CaretOffsetUtf16, out var wordStart, out var wordEnd);
var lines = new List<TextBlockLineInfo>();
textBlock.TryGetLines(lines);
```

`Paragraph` 以段落局部坐标提供同类查询：`GetTextBoxesForRange`、`TryGetGraphemeClusterAt`、
`GetGraphemeClusters`、`TryHitTestPoint`、`TryGetWordBoundary`、`GetLineMetrics`（横排行或竖排列）
与 `GetLineNumberAtUtf16`。字素簇会把代理对、组合记号与 emoji 序列视为整体。

<a id="xml-parser-rules"></a>
## XML 解析规则

- 标签名区分大小写。
- 启用富文本后，纯文本中的 `&` 会按标记解析，需转义为 `&amp;`。
- 链接目标仅作为应用数据通过事件返回，不会自动打开或解释。
- 格式错误的文档不会静默降级为纯文本。
