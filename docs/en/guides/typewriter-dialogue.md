# Build a visual-novel dialogue box (typewriter)

[English](typewriter-dialogue.md) | [简体中文](../../zh/guides/typewriter-dialogue.md)

This guide shows how to build a visual-novel dialogue box with `TextBlock` and
`TextBlockTypewriter`: grapheme-by-grapheme reveal without mid-word line jumps,
punctuation pauses and inline `<wait>` / `<speed>` / `<event>` markers,
click-to-skip and click-to-advance, combined with rich text and `<ruby>`.

## 1. Scene setup (no extra packages required)

1. Follow [Render your first text](../getting-started/first-text.md) to create a
   `TextBlock` under a Canvas (for example `DialogueText`) with a non-zero
   `RectTransform` size such as `900 × 220`.
2. On the same GameObject, choose **Add Component → Milestro → Text Block
   Typewriter**.
3. On the same object's **`TextBlockRenderTextureProducer`**, set **Rich Text
   Parser** to **Milestro Rich Text** (otherwise `<ruby>`, `<wait>`, and other
   tags display literally).
4. Optional: add a continue `UnityEngine.UI.Button` wired to
   `OnAdvanceClicked()` on the script below, and a small "line finished"
   indicator GameObject assigned to `continueIndicator`.

## 2. Runnable dialogue controller script

Attach `VisualNovelDialogueBox.cs` below to `DialogueText` and press **Play**:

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

    // Combine colors, Ruby annotations, and narrative timeline markers inline
    private static readonly string[] Lines =
    {
        "<font color=\"#38bdf8\"><b>[Prologue]</b></font> " +
        "<event id=\"sfx\" arg=\"raindrop\"/>" +
        "Drip.<wait time=\"0.35\"/> Rain settles over the windowpanes of <ruby>東京<rt>とうきょう</rt></ruby>.",

        "<speed rate=\"1.4\"/>Layout runs once before reveal begins, so words and " +
        "<ruby>漢字<rt>かんじ</rt></ruby> never jump onto the next line mid-reveal." +
        "<wait time=\"0.3\"/><speed rate=\"0.85\"/> Soft fade-in smooths each grapheme.",

        "<event id=\"mood\" arg=\"calm\"/>Click once to skip to the end of the line, then click again to advance."
    };

    private void Awake()
    {
        textBlock = GetComponent<TextBlock>();
        producer = textBlock.GetComponent<TextBlockRenderTextureProducer>();
        typewriter = GetComponent<TextBlockTypewriter>();

        // Enable Milestro Rich Text so <ruby>, <wait>, <speed>, and <event> parse
        producer.richTextParserId = XmlRichTextParser.Id;

        // Typewriter parameters (also editable in the Inspector)
        typewriter.playOnEnable = false;
        typewriter.useUnscaledTime = true;
        typewriter.charactersPerSecond = 32f;
        typewriter.fadeGraphemes = 3f;         // Smoothly fade the leading 3 graphemes (0 = hard cut)
        typewriter.fadeOffsetY = 4f;           // Subtle vertical drift in px during fade-in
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
    /// Wire to a dialogue tap area or Continue button: first click skips the
    /// active reveal; clicking after completion advances to the next line.
    /// </summary>
    public void OnAdvanceClicked()
    {
        if (!typewriter.IsCompleted)
        {
            // fireRemainingEvents: true ensures portrait/state <event> markers still fire on skip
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
        // Hook your audio, character expression, or camera cue here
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

## 3. Playback controls and tuning

- **Controls:** `Play()` starts from grapheme `0`, `Pause()` pauses, `Resume()`
  continues, `ResetToStart()` resets to `0`, and
  `SkipToEnd(bool fireRemainingEvents = true)` reveals the full line
  immediately.
- **State properties:** `IsPlaying`, `IsCompleted`, `RevealedGraphemes`,
  `CurrentSpeedMultiplier`, and `RemainingWaitSeconds`.
- **Punctuation pauses:** When `enablePunctuationPauses` is enabled,
  sentence-ending marks (`.! ? 。！？`), clause punctuation (`,;:，、；：`),
  and dashes/ellipses (`—…`) pause by `sentenceEndPauseMultiplier`,
  `clausePauseMultiplier`, or `dashEllipsisPauseMultiplier`. Override a single
  character with `SetPunctuationPauseMultiplier(char, float)`.
- **Inline narrative tags** (requires **Milestro Rich Text**):
  - `<wait time="0.35"/>` pauses for the given seconds;
  - `<speed rate="1.5"/>` multiplies playback speed until changed (reset to `1`
    on the next `Play()`);
  - `<event id="sfx" arg="raindrop"/>` invokes `onEvent(id, arg)` when reveal
    reaches that grapheme.

## 4. Assets and setup your project provides

- **Fonts:** Without custom font registration, Milestro uses OS system
  fallback. Register your own fonts in [Fonts and fallback](fonts.md) when you
  need consistent cross-platform CJK glyphs or accented Pinyin.
- **Input prompts:** For inline gamepad/keyboard prompts such as
  `<action name="Confirm" fallback="[Space]"/>`, enable `Milestro.InputSystem`
  and configure prompts through `InputPromptService`; when neither an icon nor
  prompt text is resolved, the `fallback` text is shown.
- **Live Demo:** Open the **Typewriter & Pagination** page in the
  [standalone Demo](../getting-started/install.md#try-demo) to test speed, fade
  window, punctuation pauses, pause/resume, and skip live.

Continue with: [Ruby annotations](ruby.md) · [Fonts and fallback](fonts.md) · [Unity components: TextBlockTypewriter](../reference/components.md#textblocktypewriter).
