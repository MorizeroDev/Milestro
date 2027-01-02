# Unity 组件与事件索引

[English](../../en/reference/components.md) | [简体中文](components.md)

本页提供紧凑的组件与 API 索引，具体使用步骤与参数说明见对应指南。

## 组件选择

下表列出可直接通过 **Add Component → Milestro** 添加的组件，均位于 `Milestro.Components` 命名空间。
`TextBlock` 和 `TextLabel` 所需的 producer 配置组件会自动添加到同一对象上，详见下方对应小节。

| 我要做什么 | 添加哪个组件 |
| --- | --- |
| 显示对话、段落、富文本、链接、Ruby 注音或竖排文字 | `TextBlock`（自动附加 `TextBlockRenderTextureProducer` 用于在 Inspector 配置内容、字体、样式与解析器） |
| 显示单行纯文本 UI 标签 | `TextLabel` |
| 让用户输入或编辑文字 | `TextInput` |
| 提供带滚动弹出列表的单选下拉控件 | `MilestroDropdown` |
| 在 3D 世界空间显示段落、富文本或竖排文字 | `WorldSpaceTextBlock` |
| 让世界空间 `WorldSpaceTextBlock` 的链接响应 3D 射线点击 | `WorldSpaceTextBlockLinkRaycaster` |
| 在 3D 世界空间显示单行纯文本标签 | `WorldSpaceTextLabel` |
| 合并共享材质与图集页的子级世界空间文本 | `WorldSpaceTextBatch` |
| 告诉 Unity 布局系统，这段 `TextBlock` 文字需要多大空间 | `TextBlockLayoutElement` |
| 逐字显示段落文字（无需重新排版），并响应 `<wait>`/`<speed>`/`<event>` | `TextBlockTypewriter` |
| 在 `TextBlock` 的 `<placeholder>` 位置自动池化摆放交互式 UI Prefab | `TextBlockPrefabHost` |
| 将 `TextBlock` 或 `TextInput` 连接到 Unity 滚动条 | `TextScrollbar` |
| 使用带 Milestro 滚轮动画和 Elastic 回弹的 `ScrollRect` | `MilestroScrollRect` |
| 为 `TextBlock` 添加键盘/手柄链接导航与屏幕阅读器节点 | `TextBlockAccessibility` |
| 为 `TextInput` 添加屏幕阅读器值与编辑公告 | `TextInputAccessibility` |

## `TextBlock`

`TextBlock` 是 uGUI `Graphic`，会自动在同一 GameObject 上创建或查找
**`TextBlockRenderTextureProducer`**（同样位于 `Milestro.Components` 命名空间）。
内容、字体、样式与富文本解析器都保存在 producer 上，`TextBlock` 负责显示其输出。

公开成员：

| 成员 | 类型 | 用途 |
| --- | --- | --- |
| `Text` | `string` | 读写 `producer.content` 的快捷属性 |
| `onLinkClicked` | `LinkClickedEvent` | `<a>` 链接点击激活事件 |
| `onLinkHoverChanged` | `LinkHoverEvent` | 链接指针进入/离开事件 |
| `linkHoverColor`、`linkHoverUnderlineColor`、`linkHoverUnderlineThickness` | 设置 | 悬停视觉反馈 |
| `linkHoverCursorEnabled`、`linkHoverCursor`、`linkHoverCursorHotspot`、`linkHoverCursorMode` | 设置 | 悬停光标反馈 |
| `scrollElastic` | `ScrollElasticSettings` | 仅视觉层的越界回弹设置 |
| `GetScrollPercent()`、`GetScrollPercentX/Y()` | 方法 | 当前归一化滚动位置 |
| `ScrollToPercent(Vector2, bool)`、`ScrollToPercentX/Y(float, bool)` | 方法 | 代码控制滚动 |
| `TryGetScrollState(out TextScrollState)` | 方法 | 逻辑偏移、视口与内容尺寸 |
| `TryGetPlaceholderGeometrySnapshot(out ...)` | 方法 | 内联占位符几何快照 |
| `TryGetElementGeometryById(string, out ...)` | 方法 | 按元素 `id` 查询内容与 Canvas 几何 |

通过自动创建的 producer 配置样式与解析器：

```csharp
using Milestro.Components;

var producer = textBlock.GetComponent<TextBlockRenderTextureProducer>();
producer.content = "Text";
```

详见[文本与基础样式](../guides/text.md)和[排版引擎参数](layout-engine.md)。

## `TextInput`

`TextInput` 继承 `RenderTextureGraphic`，是可编辑文本组件。它内部拥有原生 `EditableText`，
无需添加子级 `TMP_InputField` 或手动创建 `EditableText` 组件。

### 事件

| 成员 | 类型 | 参数 |
| --- | --- | --- |
| `onValueChanged` | `UnityEvent<string>` | 已提交的规范化文本 |
| `onEndEdit` | `UnityEvent<string>` | 编辑会话结束时的最终文本 |
| `onSubmit` | `UnityEvent<string>` | 提交的文本 |
| `onFocusGained` | `UnityEvent` | 获得焦点 |
| `onFocusLost` | `UnityEvent` | 失去焦点 |
| `onTouchScreenKeyboardStatusChanged` | `TouchScreenKeyboardEvent` | `TouchScreenKeyboard.Status` |

### 属性

- 文本与编辑：`Text`、`SetTextWithoutNotify(string)`、`Focus()`、`Blur()`、
  `isFocused`、`isComposing`、`hasSelection`、`selectionStart`、`selectionEnd`、
  `caretPosition`、`SelectAll()`、`MoveCaretToEnd()`、`Submit()`、`Focus(bool)`
- 外观：`size`、`fontFamilies`、`textColor`、`caretColor`、`caretWidth`、
  `hideCaret`、`selectionColor`、`textAlignment`、`lineMode`、`wrapMode`、
  `textOverflow`、`ellipsisString`、`locale`、`srgb`
- 表单：`placeholder`、`characterLimit`、`contentType`、`characterValidation`、
  `keyboardType`、`readOnly`、`maskInput`、`maskChar`、`isPassword`、
  `allowCopy`、`selectionEnabled`、`submitOnEnter`、`interactable`、`editKeyFilter`
- 滚动：`smoothScroll`、`scrollTweenDurationSeconds`、`scrollElastic`、
  `GetScrollPercent*`、`ScrollToPercent*`、`TryGetScrollState`
- 移动键盘：`shouldHideMobileInput`、`shouldHideSoftKeyboard`、`touchScreenKeyboard`
- 验证：`onValidateInput`、`onValidateEdit`

详见[输入与 IME](../guides/input.md)。

## `MilestroDropdown`

`MilestroDropdown` 继承 `Selectable`，提供纯文本选项和按索引提交的选中值。
公开成员包括 `options`、`optionCount`、`GetOptionText`、`SetOptions`、
`ClearOptions`、`SetOptionText`、`value`、`SetValueWithoutNotify`、`onValueChanged`、
`Show`、`Hide` 与 `isExpanded`；呈现引用包括 `captionText`、`placeholderText`、
`placeholder`、`template` 和 `maxVisibleItems`。

替换选项列表静默执行；实际值变化时通知一次，候选高亮与取消不会修改已提交值。
初始化、翻译刷新、输入与弹出布局见[下拉框](../guides/dropdown.md)。

## `TextLabel` 组件

### `TextLabel`

自动配合同一对象上的 `RectTransform`、`RawImage` 和
**`TextLabelRenderTextureProducer`**（同样位于 `Milestro.Components` 命名空间，
保存单行内容、样式与 `ILayoutElement` 配置）。

| 成员 | 用途 |
| --- | --- |
| `Text`、`TextColor` | 快捷属性访问器 |
| `SetContent(string, Color)` | 同时更新内容与颜色 |
| `Configure(string, float, TextLabelHorizontalAlign, Color)` | 一次设置内容、字号、对齐与颜色 |

其余全部参数直接访问 `TextLabelRenderTextureProducer`。详见 [TextLabel](../guides/text-label.md)。

### `WorldSpaceTextLabel`

公开 `text`、`fontFamily`、`fontSize`、`fontWeight`、`color`、`textureSizePixels`、
`pixelsPerUnit`、`rectOffset`、对齐、宽高模式、自动字号、材质与渲染器设置，并提供零分配 UTF-8 更新：

- `PrepareTextUtf8NoAlloc(int capacity)`
- `SetTextUtf8NoAlloc(byte[] buffer, int offset, int length)`

## 世界空间组件

### `WorldSpaceTextBlock`

公开设置：

- `textureSizePixels`
- `pixelsPerUnit`
- `material`
- `texturePropertyName`
- `disableRendererWhenNoOutput`

自动创建并使用与 UI 一致的 `TextBlockRenderTextureProducer`（`Milestro.Components`）。
详见[世界空间文本](../guides/world-space.md)。

### `WorldSpaceTextBlockLinkRaycaster`

当世界空间 `WorldSpaceTextBlock` 包含可点击 `<a>` 链接时手动添加到同一对象
（`WorldSpaceTextBlock` 不会自动添加该组件）。通过 3D 射线与文本平面或附带 `Collider` 相交来触发链接，
公开 `onLinkClicked`、`onLinkActivated`、`TryRaycastLink` 与 `TryClickLink`。

### `WorldSpaceTextBatch`

- `BatchedRendererCount`
- `BatchedTextCount`
- `Rebuild()`

合并共享材质与同一图集页的子级世界空间渲染器。创建文本前启用渲染表面图集可获得最大收益。
详见[渲染、合批与后端](rendering.md#draw-call-batching)。

## 布局、动画与滚动辅助

### `TextBlockLayoutElement`

- `widthMode`：`Fixed`、`MaxContent`、`FitContent`
- `heightMode`：`Fixed`、`Auto`
- `forwardPointerScrollToParent`
- `layoutPriority`

### `TextBlockTypewriter`

需要逐字显示对话或配合 `<wait>`、`<speed>`、`<event>` 叙事标签触发回调时，
将它挂在与 `TextBlock` 或 `WorldSpaceTextBlock` 相同的对象上。逐字显示时无需重新排版。
完整可运行脚本见[制作视觉小说对话框（逐字打字机）](../guides/typewriter-dialogue.md)。

### `TextBlockPrefabHost`

需要在 `TextBlock` 的 `<placeholder width="24" height="24" key="coin-icon"/>` 位置直接放置并复用需要交互的 UI Prefab（如按钮或图标）时，
将它挂在同一 `TextBlock` 对象上并按 `key` 绑定 Prefab。

### `TextScrollbar`

仅绑定一个目标（`TextBlock` 或 `TextInput`）及可选的水平/垂直 Unity `Scrollbar`。
无溢出时自动隐藏滚动条，并保持数值同步。

### `MilestroScrollRect`

继承 `ScrollRect`，新增：

- `scrollElastic`
- `scrollWheelStepPixels`
- `smoothScroll`
- `scrollTweenDurationSeconds`
- `GetLogicalNormalizedPosition`、`SetLogicalNormalizedPosition`
- 逻辑水平/垂直位置读写辅助方法
- 返回逻辑内容 `RectTransform` 的 `new content`

## 事件载荷

事件载荷位于 `Milestro.Events`：

| 类型 | 字段 |
| --- | --- |
| `LinkClickedEventArgs` | `Href`、`Id` |
| `LinkHoverEventArgs` | `Href`、`Id`、`Hovered` |

`TouchScreenKeyboardEvent` 是 `UnityEvent<TouchScreenKeyboard.Status>`。

事件属性为只读 getter，运行时通过 `AddListener` 和 `RemoveListener` 订阅与取消。

## 底层托管封装

以下类型不是场景组件；由调用方直接创建时，请用 `using` 或显式 `Dispose()` 释放原生资源。

### `Milestro.Skia.TextLayout`

| 类型 | 用途 |
| --- | --- |
| `TextStyle` | 原生文本片段样式 |
| `ParagraphStyle` | 原生段落样式 |
| `ParagraphBuilder` | 构建原生段落 |
| `Paragraph` | 段落布局、测量、绘制、命中测试与轮廓 |
| `EditableText` | 原生支持的可编辑文本模型 |
| `RubyStyle` | Ruby 位置、对齐、字号、间距、外伸与溢出 |
| `StrutStyle` | 原生 strut 行框度量 |
| `FontCollection` | 字体回退与缓存控制 |

### `Milestro.Skia`

| 类型 | 用途 |
| --- | --- |
| `FontRegistry` | 注册与检查字体 |
| `Canvas` | 原生 Skia 绘制目标 |
| `UnityAutoRenderTextureSurface` | 渲染目标后端自动选择 |

### `Paragraph` 查询接口

主要底层操作：`Height`、`LongestLine`、`MinIntrinsicWidth`、`MaxIntrinsicWidth`、
`Layout`、`Paint`、`SplitGlyph`、`ToPath` 与 `ToSDF`。

### `EditableText` 查询与编辑接口

`Text`、`Cursor`、`Selection`、`SetViewport`、`SetSoftWrap`、`MaskInput`、`Focused`、
`SetTextOverflow`、`InsertText`、组合与提交、撤销/重做、选区移动、`HitTest`、
`EnsureCaretVisible`、`GetCaretRect`、`GetCompositionRect`、`GetMetrics`、
`GetLineCount` 与 `GetLineMetrics`。

构建示例见[底层段落 API](layout-engine.md#low-level-paragraph-api)。
