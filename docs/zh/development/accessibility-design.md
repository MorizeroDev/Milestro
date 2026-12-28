# TextInput 无障碍设计

[English](../../en/development/accessibility-design.md) | [简体中文](accessibility-design.md)

`Milestro.Components.TextInputAccessibility` 为 `TextInput` 发布无障碍节点与语音公告，
暴露输入值与编辑状态，并通过公告传达光标和选区变化（与发布静态文本与链接的 `TextBlockAccessibility` 对应）。

## 平台模型与 Unity 能力

主流 UIA、Apple Accessibility、ATK、Android 和 Web 文本框均有角色/值/状态、结构化选区、
辅助技术编辑动作和值/选区/光标/组合事件流。Unity 6000.3 的内置 Accessibility 模块（`MILESTRO_UNITY_ACCESSIBILITY`）提供：

| Unity API | 能力 |
| --- | --- |
| TextField / SearchField role | 身份 |
| label / hint、string value | 名称、提示、唯一结构化文字值 |
| Disabled/Selected/Expanded state | 有限状态（`Disabled` / `Selected` / `Expanded`）；只读用 `hint` 表达，密码用遮罩后的 `value` 表达 |
| frame / frameGetter | 屏幕框 |
| isFocused、focusChanged | 屏幕阅读器焦点 |
| invoked / dismissed | 请求进入或离开编辑 |
| allowsDirectInteraction | 编辑时触摸直达光标 |
| SendAnnouncement(string) | 语音公告 |

Unity 6000.3 的 Accessibility 模块提供值、状态、屏幕框与公告；光标、选区和值的变化通过 `SendAnnouncement`
以语音提示，结构化 caret/selection、粒度移动通知、插入删除语义及辅助技术直接改写文字依赖下文的原生桥接。

## 节点发布

TextInputAccessibility 与 TextInput 同对象，在 Unity 6000.3+ 且存在 Accessibility 模块时编译。
缺模块时与 TextBlockAccessibility 一样保留导航并告警。label、公告模板与文本回声上限均可序列化，便于项目本地化。

- 每个输入框发布一个根级 `TextField` 节点；role 统一为 `TextField`。
- label 依次取序列化值、uGUI `Text` 占位文本、GameObject 名称。
- value 为已提交文字；maskInput 时每个字素簇用一个遮罩符，暴露长度但隐藏内容。
- 编辑中 state 为 `Selected`；只读通过 `hint` 表达；多行没有对应的 state 位。
- frameGetter 返回屏幕空间框；编辑中 allowsDirectInteraction 为 true。
- invoked 走同一指针编辑路径，dismissed 结束编辑并清除 EventSystem 选择。

公告时机由 `TextInput` 编辑会话快照驱动，独立于屏幕阅读器的 `focusChanged`。

## 快照差分与公告

每帧比较 Text、Cursor.Utf16Offset、选区 UTF-16 范围、组合状态与 dispatcher 聚焦状态：

- 开始/结束编辑：公告“editing”/“editing ended”。
- 值变化：按共同前后缀播报插入/删除文本；过长时播报数量，以字素簇计。
- 光标移动且无选区：按 UTF-16 偏移变化选单字符、行或词回声，键盘与指针移动共用同一路径。
- 选区变化：短范围播报内容，长范围播报字素簇数量；仅折叠选区而光标不动时不单独公告。
- IME preedit 静默，提交后走值差分。
- 密码值变化只公告一个本地化密码字符，遮罩选区仍报字素数；节点值与公告均使用遮罩信息。

每帧至多生成一次公告并立即发送，无速率限制或分类合并。

## 局限

结构化选区、辅助技术直接编辑文字与盲文设备光标/选区框依赖原生桥接（如 Android AccessibilityNodeInfo extras、
iOS UIAccessibility 文本输入协议），公告语义可在桥接就绪后替换为结构数据而无需改变组件模型。
当前版本发布 `TextField` 节点的值、状态、屏幕框与公告，`SearchField`、多行 hint 与禁用态暂未映射。
enabled 时每帧同步 value，某些阅读器可能在聚焦时重复朗读。
