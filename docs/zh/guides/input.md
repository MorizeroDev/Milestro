# 输入与 IME

[English](../../en/guides/input.md) | [简体中文](input.md)

`TextInput` 是可编辑文字组件，负责文字输入、光标、选区和 IME。
最小场景见[第一个输入框](../getting-started/first-input.md)。
需要唯一活动 EventSystem、`InputSystemUIInputModule`、Input System `1.16.0` 或更高版本，
以及 New/Both 的 Active Input Handling。`StandaloneInputModule` 可以用于普通 uGUI 导航，
但不能让 Milestro 输入框进入编辑状态。

## 外观与表单参数

| 属性 | 用途 |
| --- | --- |
| `size`、`fontFamilies`、`textColor`、`locale` | 字号、字体列表（默认 system-ui）、颜色与语言 |
| `caretColor`、`caretWidth`、`blinkInterval`、`hideCaret` | 光标外观与独立隐藏开关 |
| `selectionColor`、`selectionEnabled` | 选区外观及范围选择 |
| `textAlignment` | Left、Center、Right |
| `lineMode`、`wrapMode` | SingleLine / MultiLine；单行强制 NoWrap |
| `textOverflow`、`ellipsisString`、`srgb` | 溢出、末尾字符与表面色彩空间 |
| `Text`、`SetTextWithoutNotify(string)` | 已提交规范值及静默设置 |
| `isFocused`、`isComposing` | 焦点与 IME 正在组字状态 |
| `hasSelection`、`selectionStart`、`selectionEnd`、`caretPosition` | 规范化 UTF-16 选区范围与光标位置 |
| `SelectAll()`、`MoveCaretToEnd()` | 全选或将光标移至文档末尾（不触发 `onValueChanged`、`onEndEdit` 或 `inputFormatter`） |
| `Focus()`、`Focus(bool openSoftKeyboard)`、`Blur()` | 主动获取或释放编辑焦点；带 `bool` 的重载仅对本次调用决定是否打开软键盘 |
| `placeholder` | 值为空时显示的独立 Graphic |
| `characterLimit` | Unicode 标量数限制，0 不限，不按字素簇计数 |
| `contentType`、`characterValidation` | 预设及内置过滤 |
| `keyboardType` | 软键盘类型，不负责验证 |
| `readOnly`、`maskInput`、`maskChar`、`isPassword`、`allowCopy` | 编辑、遮罩、复制 |
| `interactable` | 为 `false` 时文字照常显示，但不可点击、聚焦、选择和编辑 |
| `editKeyFilter` | `TextInputEditKeyFilter`，聚焦且非组字时对编辑按键调用；返回 `false` 则该按键交给调用方处理 |
| `submitOnEnter` | 多行 Enter 提交，Shift+Enter 换行 |
| `smoothScroll`、`scrollTweenDurationSeconds` | 光标跟随及滚轮动画 |
| `shouldHideMobileInput` | 隐藏平台额外输入框 |
| `shouldHideSoftKeyboard` | 保持焦点与硬件键盘 / IME 输入，但不弹出屏幕软键盘 |

`Submit()` 发出提交并保留焦点；监听器可转移焦点或关闭表单，随后发生正常结束编辑事件。

## 焦点、选区与只读

`readOnly` 仍允许聚焦、移动光标、选择和按规则复制，但拒绝编辑与提交，不打开软键盘。
`selectionEnabled = false` 只禁用范围选择，仍可聚焦、编辑和打开键盘；此时 `SelectAll()` 不生效，但 `MoveCaretToEnd()` 仍可将光标移至文档末尾。
`hideCaret = true` 仅抑制光标绘制（跨闪烁、输入与重新聚焦不闪回），不影响焦点、输入和选区高亮。
正在组字（`isComposing == true`）时，`SelectAll()` 与 `MoveCaretToEnd()` 不生效，不会改动或提前提交预编辑文本。
`interactable = false` 时文字照常显示，但不可点击、聚焦、选择和编辑（含 `Focus()`、`SelectAll()`、`MoveCaretToEnd()`）；对已聚焦的输入框设置会失焦并收起软键盘，改回 `true` 即恢复。与 `enabled = false` 不同，文字仍会绘制。
禁用组件或对象会拒绝新焦点并结束已有会话一次，重新启用后需按正常 EventSystem 路径再次选择。

普通指针与程序选择会直接进入编辑，没有中间的“选中但未编辑”状态。

### 按键透传

`editKeyFilter` 让外部代码在 `TextInput` 聚焦时仍能使用方向键等按键做自己的导航。它会在 `TextInputEditKey` 所列按键（方向键、`Home`、`End`、`PageUp`、`PageDown`、`Enter`、`Backspace`、`Delete`，以及全选、复制、剪切、粘贴、撤销、重做快捷键）触发时被调用，IME 组字期间不调用。返回 `false` 表示放行：文本与光标不动，按键由你的代码处理。

```csharp
input.editKeyFilter = key => key is not (TextInputEditKey.UpArrow
    or TextInputEditKey.DownArrow
    or TextInputEditKey.PageUp
    or TextInputEditKey.PageDown);
```

## 事件与顺序

| 事件 | 参数 | 时机 |
| --- | --- | --- |
| `onValueChanged` | string | 已提交规范值实际变化之后 |
| `onEndEdit` | string | 焦点会话结束时的最终值 |
| `onSubmit` | string | 单行 Enter、多行配置提交、移动 Done、Submit() |
| `onFocusGained` / `onFocusLost` | 无 | 获得/失去分发器焦点 |
| `onTouchScreenKeyboardStatusChanged` | TouchScreenKeyboard.Status | 软键盘状态变更 |

事件为只读 UnityEvent，通过 `AddListener` / `RemoveListener` 注册；运行时监听器在 domain reload 后重建。
回调读取到的 `Text` 已完成提交。同值赋值不发事件，不同值赋值即使禁用时也发一次。
`SetTextWithoutNotify`、反序列化、加载场景和 Inspector 验证静默。

IME preedit 不进入 `Text`，不发值变更。真实会话结束先发一次 `onEndEdit`，再发 `onFocusLost`。
提交回调可关闭、禁用、销毁、切换或重开输入框，旧会话清理不会误关新会话。

## 验证

插入文本时按以下顺序校验：

1. 先按当前 `lineMode` 做行规范化。
2. 逐个标量过滤：先检查剩余容量是否已达 `characterLimit`（大于 0 时生效），
   再依次执行内置 `characterValidation`（及 PIN 纯数字规则）和自定义的 `onValidateInput`；
   被过滤掉的字符（以及单行模式下的 `\n`）不计入长度，只有通过过滤的标量才计数。
3. 若本次插入没有任何字符被接受，直接结束，不触发 `onValidateEdit`。
4. 若接受了内容且配置了 `onValidateEdit`，再对完整候选文本做整段编辑校验。

```csharp
input.onValidateInput = (proposedText, charIndex, codePoint) =>
    codePoint == ' ' ? codePoint : 0;
```

`onValidateInput` 返回接受/替换的 Unicode 码点，或 0 拒绝。ZWJ emoji 会产生多个标量回调，不是原子的。
整段粘贴或字素序列需用：

```csharp
using Milestro.Model;

input.onValidateEdit = edit =>
    edit.InsertedText == "👨‍👩‍👧‍👦"
        ? TextInputEditResult.Reject()
        : TextInputEditResult.Accept();
```

`TextInputEditContext` 包含 `CurrentText`、`ProposedText`、`InsertedText`、
`SelectionStart`、`SelectionEnd`、`HasSelection`、`Source`；来源为 Typing、Paste、ImeCommit、Programmatic。
`Accept()` 接受；`Reject()` 保持原值与选区；`Replace(text)` 替换完整候选，再经过规范化、长度与内置验证，
不递归调用 onValidateEdit。改变长度、内容规则或 onValidateInput 会重新验证现值并清空撤销历史。
preedit 在提交前不受限制。

## 内容预设

预设包含 Standard、Autocorrected、Custom、IntegerNumber、DecimalNumber、Alphanumeric、Name、
EmailAddress、Password、Pin。数字使用 ASCII 数字、可选前导负号和小数点 `.`，PIN 仅数字。
姓名支持 Unicode 字母与组合标记，并将词首大写。邮箱过滤字符、重复 @ 和相邻点，提交时仍需按完整邮箱格式校验。

内置过滤只约束编辑时的输入形态；空串、整数/小数输入的 `-`，以及 Decimal 小数输入的 `.` 和 `-.` 等中间态都会通过编辑过滤，最终值请由调用方在提交时用 `TryParse` 或等价校验确认。小数规则固定使用 ASCII 点，
通常配合 invariant culture 格式化和解析。密码/PIN 默认遮罩并禁止复制。
除 Standard、Autocorrected、Custom 外的预设使用单行；修改 characterValidation 或 keyboardType 会切到 Custom。

## 移动软键盘

支持 `TouchScreenKeyboard` 时，聚焦使用当前类型、自动纠错、多行与遮罩等设置打开键盘。
`characterLimit` 按 Unicode 标量计数：补充平面 emoji 是一个标量，ZWJ emoji 可包含多个标量。
限制由托管层严格执行；`TouchScreenKeyboard` 的平台计数规则各异，以托管层结果为准。

`shouldHideMobileInput` 默认 true，隐藏平台原生输入框并同步 Unity 值与选区作为上下文；
false 显示平台输入框，其快照仍经过同一验证管线。Android 硬件键盘按 TMP 类似方式抑制软键盘。
失焦关闭；Done 提交并关闭；Cancel/LostFocus 关闭但不提交。

`shouldHideSoftKeyboard = true` 保持焦点与硬件键盘、IME 输入，但不弹出屏幕软键盘（例如外接键盘驱动的搜索框）；软键盘已打开时设置会立即收起且不丢焦点，关闭该属性则在仍聚焦时重新打开。`Focus(true)` / `Focus(false)` 仅对本次调用覆盖该属性。

`touchScreenKeyboard` 返回当前键盘或 null，状态事件对 Visible、Done、Canceled、LostFocus 各次变更只发一次。

## 多行行为

MultiLine + NoWrap 可水平滚动，Wrap 按视口宽度软换行。默认 Enter 换行；submitOnEnter 开启后
Enter 提交、Shift+Enter 换行。用于确认 IME 组合的 Enter 不提交。

## 手柄支持

`TextInput` 响应 EventSystem 的选中与取消选中；专用手柄导航与编辑尚未提供。

## 底层 EditableText

`Milestro.Skia.TextLayout.EditableText` 用于自定义渲染器，拥有值、光标、选区、命中测试、撤销/重做、
组合、换行、溢出、遮罩、视口和度量。组件为你管理其生命周期与 UI 事件。
底层接口见 [组件参考](../reference/components.md)，自建封装对象需 Dispose。
光标与行范围的规则见 [EditableText 几何](../reference/layout-engine.md#editable-text-geometry)。
