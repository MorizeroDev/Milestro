# 创建第一个输入框

[English](../../en/getting-started/first-input.md) | [简体中文](first-input.md)

> **前置检查清单（普通 `TextBlock` 不需要，仅可编辑 `TextInput` 必需）：**
> 1. 已安装 `com.unity.inputsystem` **`1.16.0` 或更高版本**；
> 2. 场景中有且仅有一个启用的 `EventSystem`，且使用 **`InputSystemUIInputModule`**；
> 3. **Player Settings → Active Input Handling** 设为 **Input System Package (New)** 或 **Both**。

`Milestro.Components.TextInput` 是可编辑 uGUI 输入框组件，自带光标、选区、输入法组合、剪贴板快捷键、滚动和移动软键盘。直接添加 `TextInput` 即可；`EditableText` 是它内部使用的编辑对象，不是场景组件。

## 1. 配置并检查 EventSystem

1. 如果场景里还没有 `EventSystem`，执行 **GameObject → UI → Event System** 创建一个。
2. 选中 `EventSystem`，在 Inspector 中确认挂载的是 **`InputSystemUIInputModule`**：
   - 如果仍是旧版 `StandaloneInputModule`，点击 Inspector 里的 **Replace with InputSystemUIInputModule** 按钮替换（使用旧模块时 `TextInput` 无法正常聚焦打字）。
3. 确认场景内没有多余的启用状态 `EventSystem`。

如果完成后面步骤后点击输入框仍无法打字，优先核对上述三项和页首检查清单；进阶焦点诊断见[排查问题：`TextInput` 无法聚焦或无法打字](troubleshoot.md#textinput-focus)，底层架构见 [HybridInput 开发文档](../development/hybrid-input.md)。

## 2. 创建组件

1. 在 Canvas 下创建 UI 对象，添加 **Milestro → Text Input**。
2. 设置非零 `RectTransform`，例如 `600 × 80`。
3. 在 Inspector 中设置 `Size`、`Text Color`、`Caret Color`。
4. 单行输入保持 `Line Mode = Single Line`。

无需另建子 `Text`、`TMP_InputField` 或 `EditableText`。组件自行绘制值、光标和选区。
可选 `Placeholder` 接受独立的 uGUI `Graphic`，如 `TextBlock` 或 Unity `Text`；
将它放进输入框范围并关闭其 Raycast Target，组件会控制显隐。

## 3. 监听事件

创建 `FirstInput.cs`，挂到输入对象并赋值：

```csharp
using Milestro.Components;
using UnityEngine;

public sealed class FirstInput : MonoBehaviour
{
    [SerializeField] private TextInput input;

    private void OnEnable()
    {
        input.onValueChanged.AddListener(HandleValueChanged);
        input.onSubmit.AddListener(HandleSubmitted);
        input.onFocusGained.AddListener(HandleFocusGained);
        input.onFocusLost.AddListener(HandleFocusLost);
    }

    private void OnDisable()
    {
        input.onValueChanged.RemoveListener(HandleValueChanged);
        input.onSubmit.RemoveListener(HandleSubmitted);
        input.onFocusGained.RemoveListener(HandleFocusGained);
        input.onFocusLost.RemoveListener(HandleFocusLost);
    }

    private void HandleValueChanged(string value) => Debug.Log($"Value changed: {value}");
    private void HandleSubmitted(string value) => Debug.Log($"Submitted: {value}");
    private void HandleFocusGained() => Debug.Log("Input focused");
    private void HandleFocusLost() => Debug.Log("Input lost focus");
}
```

进入 Play Mode，点击输入框、输入文字、按 Enter。单行 Enter 在本帧值变更之后触发提交。

## 4. 读写文本

```csharp
input.Text = "初始值";
var value = input.Text;
input.SetTextWithoutNotify("静默更新");
```

`Text` 是规范化后的已提交值。赋不同值触发一次 `onValueChanged`，相同值不触发；
`SetTextWithoutNotify` 不发事件。程序赋值同样经过换行、无效 UTF-16、长度和验证规则处理。

## 5. 常见设置

| 属性 | 含义 |
| --- | --- |
| `characterLimit` | Unicode 标量数上限，`0` 不限 |
| `contentType` | 数字、邮箱、姓名、密码、PIN 等预设 |
| `keyboardType` | 移动软键盘类型 |
| `readOnly` | 禁止编辑，仍可选择文本 |
| `maskInput`、`maskChar` | 密码式遮罩 |
| `submitOnEnter` | 多行模式也可配置 Enter 提交 |
| `selectionEnabled` | 指针和键盘范围选择 |
| `lineMode`、`wrapMode`、`textOverflow` | 单/多行、换行和溢出策略 |

逐码点过滤用 `onValidateInput`；整段替换、粘贴或字素簇需要原子接受/拒绝时用 `onValidateEdit`，
详见 [输入与 IME](../guides/input.md)。

## 6. 移动软键盘

当 `TouchScreenKeyboard.isSupported` 为真时，聚焦打开软键盘。
`shouldHideMobileInput` 默认 `true`，隐藏额外的原生输入框，直接编辑 Unity 内的文本；
设为 `false` 使用平台原生输入框。用 `onTouchScreenKeyboardStatusChanged` 观察会话。

不同移动平台在切换焦点时的输入法组合行为存在系统差异，详见
[已知限制：输入法组合与会话控制](../reference/limitations.md#hybridinput-ime-composition-and-session-control)。
