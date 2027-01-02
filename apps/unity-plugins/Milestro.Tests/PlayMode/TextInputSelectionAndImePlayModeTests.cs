#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Input;
using Milestro.Model;
using Milestro.Skia;
using Milestro.Skia.TextLayout;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using Canvas = UnityEngine.Canvas;
using Object = UnityEngine.Object;

namespace Milestro.Tests
{
    public class TextInputSelectionAndImePlayModeTests : TextInputPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator SelectionAndCaretTrackUtf16OffsetsAcrossPointerDragAndShiftArrows()
        {
            Assert.That(MixedUtf16Text.Length, Is.EqualTo(7));
            var input = CreateTextInput("SelectionUtf16", MixedUtf16Text, width: 420f, height: 64f, fontSize: 32f);
            yield return WaitForRenderedTexture(input);

            Assert.That(input.Focus(), Is.True);
            yield return null;

            input.MoveCaretToEnd();
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.selectionStart, Is.EqualTo(7));
            Assert.That(input.selectionEnd, Is.EqualTo(7));
            Assert.That(input.caretPosition, Is.EqualTo(7));

            // Step through ASCII, CJK, surrogate-pair emoji, combining mark, and trailing ASCII.
            yield return SendKey(KeyCode.Home);
            var expectedOffsets = new[] { 0, 1, 2, 4, 6, 7 };
            for (var i = 0; i < expectedOffsets.Length; ++i)
            {
                Assert.That(input.hasSelection, Is.False, $"Step {i} should have no selection");
                Assert.That(input.caretPosition, Is.EqualTo(expectedOffsets[i]), $"Step {i} caretPosition");
                Assert.That(input.selectionStart, Is.EqualTo(expectedOffsets[i]), $"Step {i} selectionStart");
                Assert.That(input.selectionEnd, Is.EqualTo(expectedOffsets[i]), $"Step {i} selectionEnd");
                if (i + 1 < expectedOffsets.Length)
                {
                    yield return SendKey(KeyCode.RightArrow);
                }
            }

            // Shift + LeftArrow (reverse selection from document end): selectionStart < selectionEnd.
            yield return SendKey(KeyCode.LeftArrow, KeyCode.LeftShift);
            yield return SendKey(KeyCode.LeftArrow, KeyCode.LeftShift);
            Assert.That(input.hasSelection, Is.True);
            Assert.That(input.selectionStart, Is.EqualTo(4));
            Assert.That(input.selectionEnd, Is.EqualTo(7));
            Assert.That(input.caretPosition, Is.EqualTo(4));

            // Shift + RightArrow (forward selection from document start): selectionStart < selectionEnd.
            yield return SendKey(KeyCode.Home);
            yield return SendKey(KeyCode.RightArrow, KeyCode.LeftShift);
            yield return SendKey(KeyCode.RightArrow, KeyCode.LeftShift);
            yield return SendKey(KeyCode.RightArrow, KeyCode.LeftShift);
            Assert.That(input.hasSelection, Is.True);
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(4));
            Assert.That(input.caretPosition, Is.EqualTo(4));

            var corners = new Vector3[4];
            input.rectTransform.GetWorldCorners(corners);
            var midY = (corners[0].y + corners[1].y) * 0.5f;
            var leftPos = new Vector2(corners[0].x + 2f, midY);
            var rightPos = new Vector2(corners[2].x - 2f, midY);

            // Forward pointer drag (left -> right).
            DragPointer(input, leftPos, rightPos);
            Assert.That(input.hasSelection, Is.True);
            Assert.That(input.selectionStart, Is.LessThan(input.selectionEnd));
            Assert.That(input.caretPosition, Is.EqualTo(input.selectionEnd));

            // Full reverse pointer drag (right -> left): selection range stays normalized.
            DragPointer(input, rightPos, leftPos);
            Assert.That(input.hasSelection, Is.True);
            Assert.That(input.selectionStart, Is.LessThan(input.selectionEnd));
            Assert.That(input.caretPosition, Is.EqualTo(input.selectionStart));

            // Partial reverse pointer drag (right -> mid-text).
            var midTextPos = new Vector2(corners[0].x + 36f, midY);
            DragPointer(input, rightPos, midTextPos);
            Assert.That(input.hasSelection, Is.True);
            Assert.That(input.selectionStart, Is.GreaterThan(0));
            Assert.That(input.selectionStart, Is.LessThan(input.selectionEnd));
            Assert.That(input.caretPosition, Is.EqualTo(input.selectionStart));
        }

        [UnityTest]
        public IEnumerator SelectAllAndMoveCaretToEndRespectSelectionEnabledEventsAndDisabledState()
        {
            var input = CreateTextInput("SelectAllCommands", MixedUtf16Text);
            yield return WaitForRenderedTexture(input);

            var formatter = new SpyMutatingFormatter();
            input.inputFormatter = formatter;
            formatter.ResetCounts();
            formatter.MutateOnFormat = true;

            var valueChangedCount = 0;
            var endEditCount = 0;
            input.onValueChanged.AddListener(_ => ++valueChangedCount);
            input.onEndEdit.AddListener(_ => ++endEditCount);

            input.SelectAll();
            Assert.That(input.hasSelection, Is.True);
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(7));
            Assert.That(input.caretPosition, Is.EqualTo(7));

            input.MoveCaretToEnd();
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.selectionStart, Is.EqualTo(7));
            Assert.That(input.selectionEnd, Is.EqualTo(7));
            Assert.That(input.caretPosition, Is.EqualTo(7));

            Assert.That(formatter.FormatCalls, Is.Zero);
            Assert.That(valueChangedCount, Is.Zero);
            Assert.That(endEditCount, Is.Zero);
            Assert.That(input.Text, Is.EqualTo(MixedUtf16Text));

            // selectionEnabled = false: SelectAll no-ops, MoveCaretToEnd still jumps to end.
            input.selectionEnabled = false;
            var editor = GetEditor(input)!;
            editor.MoveDocumentStart();
            Assert.That(input.caretPosition, Is.EqualTo(0));

            input.SelectAll();
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.caretPosition, Is.EqualTo(0));

            input.MoveCaretToEnd();
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.selectionStart, Is.EqualTo(7));
            Assert.That(input.selectionEnd, Is.EqualTo(7));
            Assert.That(input.caretPosition, Is.EqualTo(7));
            Assert.That(formatter.FormatCalls, Is.Zero);
            Assert.That(valueChangedCount, Is.Zero);
            Assert.That(endEditCount, Is.Zero);

            // Disabled component: queries return defaults and commands no-op safely.
            input.selectionEnabled = true;
            input.enabled = false;
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.selectionStart, Is.Zero);
            Assert.That(input.selectionEnd, Is.Zero);
            Assert.That(input.caretPosition, Is.Zero);
            Assert.DoesNotThrow(() => input.SelectAll());
            Assert.DoesNotThrow(() => input.MoveCaretToEnd());

            // Uninitialized GameObject (inactive since creation): safe and side-effect free.
            var uninitializedObject = new GameObject("UninitializedInput", typeof(RectTransform));
            uninitializedObject.SetActive(false);
            uninitializedObject.transform.SetParent(canvasObject.transform, false);
            var uninitialized = uninitializedObject.AddComponent<TextInput>();
            uninitialized.SetTextWithoutNotify("hello");
            Assert.That(uninitialized.hasSelection, Is.False);
            Assert.That(uninitialized.selectionStart, Is.Zero);
            Assert.That(uninitialized.selectionEnd, Is.Zero);
            Assert.That(uninitialized.caretPosition, Is.Zero);
            Assert.DoesNotThrow(() => uninitialized.SelectAll());
            Assert.DoesNotThrow(() => uninitialized.MoveCaretToEnd());
            Assert.That(uninitialized.isFocused, Is.False);
        }

        [UnityTest]
        public IEnumerator CompositionStateTracksPreeditCommitCancelAndGuardsSelectionCommands()
        {
            var input = CreateTextInput("ImeComposition", "hi");
            yield return WaitForRenderedTexture(input);
            Assert.That(input.Focus(), Is.True);
            input.MoveCaretToEnd();
            yield return null;

            var valueChangedCount = 0;
            var endEditCount = 0;
            input.onValueChanged.AddListener(_ => ++valueChangedCount);
            input.onEndEdit.AddListener(_ => ++endEditCount);

            Assert.That(input.isComposing, Is.False);

            // Start pinyin preedit.
            yield return SendEvents(HybridInputEvent.Composition("nihao", Time.unscaledTimeAsDouble));
            Assert.That(input.isComposing, Is.True);
            Assert.That(input.Text, Is.EqualTo("hi"));
            Assert.That(valueChangedCount, Is.Zero);

            // External SelectAll / MoveCaretToEnd must not commit early or corrupt preedit.
            input.SelectAll();
            input.MoveCaretToEnd();
            Assert.That(input.isComposing, Is.True);
            Assert.That(input.Text, Is.EqualTo("hi"));
            Assert.That(input.hasSelection, Is.False);
            Assert.That(valueChangedCount, Is.Zero);
            Assert.That(endEditCount, Is.Zero);
            Assert.That(GetEditor(input)!.SetComposition("nihao"), Is.False);

            // Commit candidate.
            yield return SendEvents(
                HybridInputEvent.CommittedText("你好", Time.unscaledTimeAsDouble),
                HybridInputEvent.Composition(string.Empty, Time.unscaledTimeAsDouble));
            Assert.That(input.isComposing, Is.False);
            Assert.That(input.Text, Is.EqualTo("hi你好"));
            Assert.That(valueChangedCount, Is.EqualTo(1));

            // Start Japanese preedit and cancel via Escape.
            yield return SendEvents(HybridInputEvent.Composition("にほん", Time.unscaledTimeAsDouble));
            Assert.That(input.isComposing, Is.True);
            yield return SendEvents(
                HybridInputEvent.KeyState(KeyCode.Escape, true, Time.unscaledTimeAsDouble),
                HybridInputEvent.Composition(string.Empty, Time.unscaledTimeAsDouble));
            Assert.That(input.isComposing, Is.False);
            Assert.That(input.Text, Is.EqualTo("hi你好"));
            Assert.That(valueChangedCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator HideCaretSuppressesRenderedCaretPixelsAcrossBlinkTypingSelectionAndRefocus()
        {
            var input = CreateTextInput("HideCaretPixels", "Hello", width: 320f, height: 64f, fontSize: 32f);
            input.textColor = Color.white;
            input.caretColor = Color.red;
            input.caretWidth = 6f;
            input.selectionColor = new Color(0f, 0f, 1f, 0.9f);
            input.blinkInterval = 0.06f;

            Assert.That(input.Focus(), Is.True);
            input.MoveCaretToEnd();
            yield return WaitForRenderedTexture(input, forceRepaint: true);

            var baseline = ReadPixelStats(input);
            Assert.That(baseline.WhitePixels, Is.GreaterThan(0), "Text pixels should render.");
            Assert.That(baseline.RedPixels, Is.GreaterThan(0), "Visible caret should draw red pixels.");

            // Hide caret: only the caret disappears; text and focus remain.
            input.hideCaret = true;
            yield return WaitForRenderedTexture(input, forceRepaint: true);
            var hidden = ReadPixelStats(input);
            Assert.That(input.isFocused, Is.True);
            Assert.That(hidden.WhitePixels, Is.GreaterThan(0));
            Assert.That(hidden.RedPixels, Is.Zero, "Caret pixels must disappear when hideCaret is true.");

            // Selection highlight still renders while caret stays hidden.
            input.SelectAll();
            yield return WaitForRenderedTexture(input, forceRepaint: true);
            var selectedHidden = ReadPixelStats(input);
            Assert.That(input.hasSelection, Is.True);
            Assert.That(selectedHidden.BluePixels, Is.GreaterThan(0), "Selection highlight must remain visible.");
            Assert.That(selectedHidden.RedPixels, Is.Zero);

            // Wait across multiple blink intervals, type, move caret, blur, and refocus.
            input.MoveCaretToEnd();
            var start = Time.unscaledTime;
            while (Time.unscaledTime - start < 0.25f)
            {
                yield return null;
            }
            yield return WaitForRenderedTexture(input, forceRepaint: true);
            Assert.That(ReadPixelStats(input).RedPixels, Is.Zero, "Caret must not flash back across blink cycles.");

            yield return SendEvents(HybridInputEvent.CommittedText("!", Time.unscaledTimeAsDouble));
            Assert.That(input.Text, Is.EqualTo("Hello!"));
            yield return SendKey(KeyCode.LeftArrow);
            Assert.That(input.caretPosition, Is.EqualTo(5));
            yield return WaitForRenderedTexture(input, forceRepaint: true);
            Assert.That(ReadPixelStats(input).RedPixels, Is.Zero, "Caret must stay hidden after typing and moving.");

            input.Blur();
            yield return null;
            Assert.That(input.isFocused, Is.False);
            Assert.That(input.Focus(), Is.True);
            yield return WaitForRenderedTexture(input, forceRepaint: true);
            Assert.That(input.isFocused, Is.True);
            Assert.That(ReadPixelStats(input).RedPixels, Is.Zero, "Caret must stay hidden after refocusing.");

            // Unhiding caret restores visible caret pixels immediately.
            input.hideCaret = false;
            yield return WaitForRenderedTexture(input, forceRepaint: true);
            Assert.That(ReadPixelStats(input).RedPixels, Is.GreaterThan(0),
                "Caret pixels must reappear when hideCaret is set back to false.");
        }
    }
}
