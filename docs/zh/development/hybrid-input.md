# HybridInput 提供者契约

[English](../../en/development/hybrid-input.md) | [简体中文](hybrid-input.md)

进程级分发器统一处理按键、已提交文字、IME 组合和所有权。
TextInput 注册私有帧接收端，只有焦点所有者接收文本。提供者、设备、应用焦点或组件生命周期重置时清除挂起状态。

## 提供者选择

自动选择依据唯一活动 EventSystem 的当前模块：

| 模块 | Provider ID | 可用条件 |
| --- | --- | --- |
| StandaloneInputModule | legacy | ENABLE_LEGACY_INPUT_MANAGER |
| InputSystemUIInputModule | input-system | Input System 版本不低于 `1.16.0` |
| InputSystemUIInputModule | legacy DeltaOnly 回退 | Both 且包不在支持范围 |

无匹配、多个活动 EventSystem 或同等级冲突时拒绝选择。
检查 HybridInputRuntime.Diagnostics：SelectionStatus 区分 selected/no-match/conflict/missing-override/rejected-override；
ProviderId、ProviderKind、Capabilities、ScrollCapability、ActiveModuleType、EventSystemCount 描述环境。
ImeCancellationResult 与 ImeCancellationFailureCount 记录取消结果及非 Succeeded 次数。
`InputSystemPackageStatus` 只描述可选包状态（NotApplicable、Missing、BelowMinimum、Supported、Unsupported），
与选择状态分开读取。LastDiagnostic、DiagnosticCount 记录会话隔离、环溢出、耗尽和监听器异常。

SetProviderOverride("legacy") / SetProviderOverride("input-system") 请求指定提供者，传 null 恢复自动。
覆盖只在环境匹配通过后生效。自定义 IHybridInputProvider 通过 RegisterProvider 注册，Dispose 返回的注册对象可移除。

## 严格焦点会话

发布聚焦按键、文字或组合的提供者必须实现 IHybridInputFocusSessionProvider。
每次 BeginFocusSession 获得新的不可变 IHybridInputEventSink；绑定源回调时捕获该 sink，
回调只使用绑定时捕获的那一个。此契约要求主线程回调。

旧 sink 在冲刷已接受的尾部事件前先封闭；之后调用在修改序号、环和按键状态前丢弃。
提供者切换、分发器重置、sink 释放和设备会话替换同样作废旧 sink。
Input System 适配器每个会话重新绑定文字、组合、按键边沿闭包；边沿在源 after-update 捕获后即固定归属，
`Collect()` 只快照 held state。

legacy 提供者与 Both 回退可参与选择或自定义用途；Unity 的 `Input.inputString` 轮询拿不到采集时所有权，
因此这条路线上的文字不带焦点会话，`TextInput` 聚焦请求会被拒绝并报告 `HybridInputDiagnosticCode.SessionIsolationUnsupported`。

## 有界分发

焦点意图、输入和生命周期通知在非递归事务泵执行：输入环 128 条、通知环 64 条、外层事务最多 256 步。
第 129 个输入导致整批未交付事件丢弃、封闭释放会话并报告 InputEventBufferOverflow。
监听循环、通知溢出或异常会停止当前外层事务剩余回调；下一次正常更新恢复保护状态。

## 能力与滚动

内置提供者描述 held keys、edges、已提交文本、组合与 IME 控制能力；严格会话支持以 `IHybridInputFocusSessionProvider` 契约为准。
Input System 额外报告 `ScrollDelta` 与 `DeltaOnly`，仅提供滚动增量；具体滚动行为按 `HybridInputCapabilities` 与 `HybridScrollCapability` 判断。

滚动仍使用同一份 uGUI `PointerEventData`。可选 `IHybridScrollInputProvider` 只为该事件补充元数据，
delta 始终只有一个来源；与事件不符的 delta 或无效 phase 会被整条拒绝。
DeltaOnly Elastic 用对象本地非缩放时间释放延迟；phased 提供者等待真实 gesture 和 momentum 全结束。
`Unsupported` 会关闭并收敛视觉 Elastic，普通受限滚动照常工作。见[限制](../reference/limitations.md#hybridinput-scroll-deltaonly)。

## 可选 Input System 程序集

核心 Milestro 与 `Unity.InputSystem` 解耦；`Milestro.InputSystem` 用版本 define 按最低版本启用。
项目未安装该包时，核心仍可编译，并在旧输入系统可用时选择 legacy 提供者；严格 `TextInput` 焦点需要 Input System 提供者。

Both 模式下包缺失、版本低于 `1.16.0`（含其预发布版本）或无法解析时，
精确匹配的 InputSystemUIInputModule 只得到 legacy DeltaOnly 滚动路线，Editor 给警告。
New-only 的相同情况为 Editor 错误并阻止 Player 构建。
解决方式是升级兼容包、改 Both 或改旧输入系统；后两者提供 delta-only 滚动，严格编辑会话需要兼容的 Input System 包。
Legacy-only 项目继续使用 `StandaloneInputModule`，这条检查只针对 Both 与 New-only。
版本范围按 Unity 规则判定，超过下限的合法 prerelease 可编译并选用。

## 文本与组合顺序

commit 和 composition 是独立有序事件：commit 结束此前的 preedit，同帧后来的 composition
建立剩余或下一段 preedit，部分提交因此无需多等一帧。处理时按事件本身判断 preedit 的起止，空 composition 回调只是可选信号。

## 原生取消

失焦先使旧托管所有权失效，再请求必要的原生取消；所有权作废后，旧会话的回调即被过滤。
严格取消失败时诊断可见，边界保持关闭直到真正空组合确认。
Windows 支持原生取消；其他平台见 [IME 限制](../reference/limitations.md#hybridinput-ime-composition-and-session-control)。
