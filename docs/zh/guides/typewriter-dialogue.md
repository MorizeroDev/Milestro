# 制作视觉小说对话框（逐字打字机）

[English](../../en/guides/typewriter-dialogue.md) | [简体中文](typewriter-dialogue.md)

本页演示如何用 `TextBlock` 与 `TextBlockTypewriter` 制作常见的视觉小说对话框：按字素逐字显现且不引发换行跳动、支持标点自动停顿与行内 `<wait>` / `<speed>` / `<event>` 标签、点击一次跳过当前句、再点一次切到下一句，并与富文本及 `<ruby>` 注音组合使用。

## 1. 场景准备（无需额外插件）

1. 按[显示第一段文本](../getting-started/first-text.md)在 Canvas 下创建带有 `TextBlock` 的对象（例如命名为 `DialogueText`），给 `RectTransform` 设置非零宽高（如 `900 × 220`）。
2. 在同一对象上点击 **Add Component → Milestro → Text Block Typewriter**。
3. 在同一对象的 **`TextBlockRenderTextureProducer`** 上将 **Rich Text Parser** 设为 **Milestro Rich Text**（否则 `<ruby>`、`<wait>` 等标签会原样显示）。
4. 可选：放一个点击继续按钮（`UnityEngine.UI.Button`），把它的 `OnClick` 连接到下方脚本的 `OnAdvanceClicked()`；再放一个「本句播完」小图标对象，拖给脚本的 `continueIndicator`。

## 2. 可运行的对白控制器脚本

将下面的 `VisualNovelDialogueBox.cs` 挂到 `DialogueText` 对象上，点击 **Play** 即可运行：

```csharp
using Milestro.Components;
using Milestro.RichTextParser;
using UnityEngine;

[RequireComponent(typeof(TextBlock))]
[RequireComponent(typeof(TextBlockTypewriter))]
public sealed class VisualNovelDialogueBox : MonoBehaviour
{
    [SerializeField] private GameObject continueIndicator;

    private TextBlock textBlock;
    private TextBlockRenderTextureProducer producer;
    private TextBlockTypewriter typewriter;
    private int currentIndex;

    // 同一段对白可直接混合颜色、Ruby 注音与时间轴标签
    private static readonly string[] Lines =
    {
        "<font color=\"#38bdf8\"><b>[序章]</b></font> " +
        "<event id=\"sfx\" arg=\"raindrop\"/>" +
        "滴答。<wait time=\"0.35\"/>雨落在了<ruby>上<rt>shàng</rt></ruby><ruby>海<rt>hǎi</rt></ruby>的窗沿上。",

        "<speed rate=\"1.4\"/>预排版只执行一次，逐字显现时不会出现半个词先留在上一行、后半个词突然跳到下一行的问题。" +
        "<wait time=\"0.3\"/><speed rate=\"0.85\"/> 即使混排 <ruby>東京<rt>とうきょう</rt></ruby> 与 English 也同样稳定。",

        "<event id=\"mood\" arg=\"calm\"/>点击一次可立即显示整句，本句播完后再点一次切到下一句。"
    };

    private void Awake()
    {
        textBlock = GetComponent<TextBlock>();
        producer = textBlock.GetComponent<TextBlockRenderTextureProducer>();
        typewriter = GetComponent<TextBlockTypewriter>();

        // 启用 Milestro Rich Text，解析 <ruby>、<wait>、<speed>、<event>
        producer.richTextParserId = XmlRichTextParser.Id;

        // 打字机基础参数（也可直接在 Inspector 调节）
        typewriter.playOnEnable = false;
        typewriter.useUnscaledTime = true;
        typewriter.charactersPerSecond = 32f;
        typewriter.fadeGraphemes = 3f;         // 末尾 3 个字素平滑淡入（设为 0 则硬切）
        typewriter.fadeOffsetY = 4f;           // 淡入时轻微上浮位移（px）
        typewriter.enablePunctuationPauses = true;

        typewriter.onEvent.AddListener(HandleTimelineEvent);
        typewriter.onCompleted.AddListener(HandleLineCompleted);
    }

    private void OnDestroy()
    {
        if (typewriter != null)
        {
            typewriter.onEvent.RemoveListener(HandleTimelineEvent);
            typewriter.onCompleted.RemoveListener(HandleLineCompleted);
        }
    }

    private void Start()
    {
        ShowLine(0);
    }

    /// <summary>
    /// 绑定到对话框点击或「继续」按钮：播放中点一次跳过，播完后再点一次切下一句。
    /// </summary>
    public void OnAdvanceClicked()
    {
        if (!typewriter.IsCompleted)
        {
            // fireRemainingEvents: true 确保跳过时仍补发后续 <event>（如切立绘/改状态）
            typewriter.SkipToEnd(fireRemainingEvents: true);
            return;
        }

        var nextIndex = (currentIndex + 1) % Lines.Length;
        ShowLine(nextIndex);
    }

    private void ShowLine(int index)
    {
        currentIndex = index;
        if (continueIndicator != null)
        {
            continueIndicator.SetActive(false);
        }

        textBlock.Text = Lines[index];
        typewriter.Play();
    }

    private void HandleTimelineEvent(string id, string arg)
    {
        Debug.Log($"[Dialogue Event] id={id}, arg={arg}");
        // 在此处接入你的音效、立绘表情或镜头事件
    }

    private void HandleLineCompleted()
    {
        if (continueIndicator != null)
        {
            continueIndicator.SetActive(true);
        }
    }
}
```

## 3. 常用控制与微调

- **播放控制**：`Play()` 从头开始、`Pause()` 暂停、`Resume()` 继续、`ResetToStart()` 重置到第 0 字、`SkipToEnd(bool fireRemainingEvents = true)` 立即显示整句。
- **状态查询**：`IsPlaying`、`IsCompleted`、`RevealedGraphemes`、`CurrentSpeedMultiplier`、`RemainingWaitSeconds`。
- **标点停顿**：开启 `enablePunctuationPauses` 后，句末标点（`。.!?！？`）、分句标点（`，,、;；:：`）与破折号/省略号（`—…`）会自动乘以对应倍率（`sentenceEndPauseMultiplier` / `clausePauseMultiplier` / `dashEllipsisPauseMultiplier`）；也可用 `SetPunctuationPauseMultiplier(char, float)` 为单个字符覆写停顿倍率。
- **行内叙事标签**（需启用 **Milestro Rich Text**）：
  - `<wait time="0.35"/>`：在当前位置停顿指定秒数；
  - `<speed rate="1.5"/>`：临时调整后续播放速度倍率（下一句调用 `Play()` 时自动重置为 `1`）；
  - `<event id="sfx" arg="raindrop"/>`：播放到该字素位置时触发 `onEvent(id, arg)`。

## 4. 需要自行准备的额外素材与配置

- **字体一致与完整覆盖**：未注册自定义字体时走系统字体回退；需要跨平台一致的中日文字形与带声调拼音，请按[字体注册与回退](fonts.md)在启动时注册项目字体。
- **句末按键提示**：如需在句末显示手柄或键盘按键提示（如 `<action name="Confirm" fallback="[Space]"/>`），启用 `Milestro.InputSystem` 并通过 `InputPromptService` 配置提示，未解析到图标或提示文字时显示 `fallback`。
- **现成交互示例**：打开[独立 Demo](../getting-started/install.md#try-demo) 的**逐字打印与分页联排**页，可直接拖动速度、淡入字数与停顿开关试玩。

继续阅读：[Ruby 注音](ruby.md) · [字体注册与回退](fonts.md) · [Unity 组件索引：TextBlockTypewriter](../reference/components.md#textblocktypewriter)。
