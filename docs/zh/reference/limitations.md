# 已知限制与能力边界

[English](../../en/reference/limitations.md) | [简体中文](limitations.md)

本页先用矩阵和常见现象表列出你在选型或使用时会遇到的功能与平台边界，技术原因放在页尾折叠说明中。
预编译包包含的平台与架构清单见[安装指南中的平台清单](../getting-started/install.md#platforms)。

## 组件能力矩阵

下表基于当前源码能力，具体依赖与限制见下方说明。

| 能力 | `TextBlock` | `TextLabel` | `TextInput` | `WorldSpaceTextBlock` | `WorldSpaceTextLabel` | `MilestroDropdown` |
| --- | --- | --- | --- | --- | --- | --- |
| 横排 | 支持 | 支持 | 支持 | 支持 | 支持 | 支持（依赖内部文本组件） |
| 竖排（`VerticalRl` / `VerticalLr`） | 支持（不含强 RTL） | 不支持 | 不支持 | 支持（不含强 RTL） | 不支持 | 不支持 |
| 富文本与 Ruby 注音 | 支持 | 不支持 | 不支持（纯文本） | 支持 | 不支持 | — |
| IME 文本编辑 | — | — | 支持（需 Input System `1.16.0+`） | — | — | — |
| World Space Canvas | 支持 | 支持 | 支持（待设备实测） | 3D 网格（无需 Canvas） | 3D 网格（无需 Canvas） | 不支持 |
| 专用手柄编辑 / 导航 | 可选 `TextBlockAccessibility` 链接导航 | — | 暂未实现 | — | — | 暂未实现 |

- **额外 Unity 包依赖**：编辑输入需要 `com.unity.inputsystem` `1.16.0+` 与 `InputSystemUIInputModule`；屏幕阅读器需要 Unity `6000.3+` 与内置 `com.unity.modules.accessibility`。
- **渲染与打包硬约束**：托管代码与原生插件必须来自同一构建修订；不支持 MSAA 渲染目标；OpenGL ES 不接受 `BGRA32`；桌面 OpenGL 与 Windows 包之外的桌面 Vulkan 属于实验性构建选项（见[渲染、合批与后端](rendering.md)）。
- **Markdown 表格**：可选 Markdown 模块不提供二维表格排版，表格语法保持纯文本显示（见[富文本与解析器](../guides/rich-text.md)）。
- **屏幕阅读器编辑能力**：结构化光标、选区和辅助技术直接修改文字受 Unity 无障碍模块限制（见[无障碍设计](../development/accessibility-design.md)）。

## 你可能遇到的现象

| 场景 | 可能的表现 | 当前建议 |
| --- | --- | --- |
| 触控板 / 滚轮回弹 | 松手后画面可能短暂停在拉伸位置（默认等待 80 ms 空闲）再回弹 | 调整 Elastic 释放延迟、最大偏移与时长，或关闭该对象的 Elastic |
| 快速切换滚动方向 | 上一次滚动的惯性可能干扰新方向的滚动，直到停顿后才重置 | 等惯性滚动停止，稍停再换方向 |
| macOS 切换输入框 | 切出输入框后，系统输入法候选窗口可能暂时留在屏幕上 | 托管层过滤旧会话回调；候选窗与组合提交行为以目标设备实测为准 |
| iOS / Android 切出活动组合 | 无法保证在焦点切换瞬间主动取消系统正在进行的输入法组合 | 同上 |

## 为什么会这样（技术原因与平台契约）

以下说明解释上述现象的底层原因，供需要扩展输入桥接或评估平台契约的开发者参考。

<a id="hybridinput-scroll-deltaonly"></a>
<details>
<summary>展开：仅增量滚动（DeltaOnly）为什么会出现回弹延迟与惯性干扰</summary>

当输入提供者只上报滚动增量（`DeltaOnly`），而缺少能判断手势开始和结束的输入信息（手势阶段、惯性阶段、设备类型或手势 ID）时，会出现上述两种现象。Milestro 沿用 uGUI 的事件目标、冒泡与轴锁，不会额外读取第二个输入系统提供的滚动增量。

- **回弹延迟**：连续的零增量回调可能夹在非零回调之间，不能当作手势结束信号，因此组件在最后一个非零增量后等待本地空闲延迟（默认 80 ms）再触发 Elastic 回弹。调整参数属于体验取舍，无法制造可靠的结束信号。
- **惯性干扰**：没有手势 ID 时，轴锁无法区分新手势与旧手势残余惯性，旧方向惯性会持续刷新超时；轴锁在判断 Elastic 之前执行，因此关闭 Elastic 或缩短释放延迟都不会提前解除轴锁。目前不靠单帧比例、时间接近或方向猜测强行切轴。
- **彻底解决条件**：需要输入源提供手势 ID，或提供能判断手势开始和结束并关联到 uGUI 事件的输入信息。

</details>

<a id="hybridinput-ime-composition-and-session-control"></a>
<details>
<summary>展开：macOS / iOS / Android 输入法组合取消的平台边界</summary>

以下限制只针对「焦点切换时强制取消正在进行的输入法组合」；普通输入法输入照常工作，平台表现请在目标设备确认。移动端 `TouchScreenKeyboard` 负责软键盘开闭与文本/选区同步，原生文本输入视图仍由 Unity 持有。

- **macOS 候选窗口残留**：Milestro 可以通过 `NSTextInputContext` 丢弃未提交文本，但不拥有 Unity 实际的 `NSTextInputClient` 客户端上下文。焦点切走前旧的托管所有权令牌会先作废，托管层会过滤旧会话回调；彻底关闭残留候选窗需要与 Unity 实际客户端上下文集成。
- **iOS 严格取消**：Unity 的原生 `UITextInput` 第一响应者尚未接入，Milestro 无法直接命令 UIKit 丢弃未提交文本；严格取消请求返回 `Unsupported`，直到 Unity 回报空组合确认。
- **Android 严格取消**：缺少与 Unity 实际接收输入的视图（served View）及活动 `InputConnection` 的原生桥接，当前路径不发原生取消请求（`IsRequired=false`），由托管侧的输入会话编号（session generation）过滤旧回调；其余组合完成或取消行为遵循 Unity 与 Android 默认流程。

</details>
