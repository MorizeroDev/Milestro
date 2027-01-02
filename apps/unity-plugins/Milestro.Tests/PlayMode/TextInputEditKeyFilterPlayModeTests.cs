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
    public class TextInputEditKeyFilterPlayModeTests : TextInputPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator EditKeyFilterControlsAllEditKeysAndSupportsNavigationPassthrough()
        {
            var input = CreateTextInput("EditKeyFilterAll17", string.Empty);
            input.lineMode = TextInputLineMode.MultiLine;
            input.submitOnEnter = false;
            input.SetTextWithoutNotify("ab\ncd\nef");
            yield return WaitForRenderedTexture(input);

            Assert.That(input.Focus(), Is.True);
            input.MoveCaretToEnd();
            yield return null;

            var seen = new List<TextInputEditKey>();
            var allow = false;
            input.editKeyFilter = key =>
            {
                seen.Add(key);
                return allow;
            };

            var previousClipboard = GUIUtility.systemCopyBuffer;
            try
            {
                GUIUtility.systemCopyBuffer = "clip";
                var initialCaret = input.caretPosition;
                var initialText = input.Text;

                yield return SendKey(KeyCode.LeftArrow);
                yield return SendKey(KeyCode.RightArrow);
                yield return SendKey(KeyCode.UpArrow);
                yield return SendKey(KeyCode.DownArrow);
                yield return SendKey(KeyCode.Home);
                yield return SendKey(KeyCode.End);
                yield return SendKey(KeyCode.PageUp);
                yield return SendKey(KeyCode.PageDown);
                yield return SendKey(KeyCode.Return);
                yield return SendKey(KeyCode.Backspace);
                yield return SendKey(KeyCode.Delete);
                yield return SendKey(KeyCode.A, KeyCode.LeftControl);
                yield return SendKey(KeyCode.C, KeyCode.LeftControl);
                yield return SendKey(KeyCode.X, KeyCode.LeftControl);
                yield return SendKey(KeyCode.V, KeyCode.LeftControl);
                yield return SendKey(KeyCode.Z, KeyCode.LeftControl);
                yield return SendKey(KeyCode.Y, KeyCode.LeftControl);

                Assert.That(seen, Is.EqualTo(new[]
                {
                    TextInputEditKey.LeftArrow,
                    TextInputEditKey.RightArrow,
                    TextInputEditKey.UpArrow,
                    TextInputEditKey.DownArrow,
                    TextInputEditKey.Home,
                    TextInputEditKey.End,
                    TextInputEditKey.PageUp,
                    TextInputEditKey.PageDown,
                    TextInputEditKey.Enter,
                    TextInputEditKey.Backspace,
                    TextInputEditKey.Delete,
                    TextInputEditKey.SelectAll,
                    TextInputEditKey.Copy,
                    TextInputEditKey.Cut,
                    TextInputEditKey.Paste,
                    TextInputEditKey.Undo,
                    TextInputEditKey.Redo
                }));

                Assert.That(input.Text, Is.EqualTo(initialText));
                Assert.That(input.caretPosition, Is.EqualTo(initialCaret));
                Assert.That(input.hasSelection, Is.False);
                Assert.That(GUIUtility.systemCopyBuffer, Is.EqualTo("clip"));

                // Allowing keys restores navigation and clipboard/history shortcuts.
                allow = true;
                yield return SendKey(KeyCode.Home, KeyCode.LeftControl);
                Assert.That(input.caretPosition, Is.EqualTo(0));
                yield return SendKey(KeyCode.DownArrow);
                Assert.That(input.caretPosition, Is.EqualTo(3));
                yield return SendKey(KeyCode.End);
                Assert.That(input.caretPosition, Is.EqualTo(5));
                yield return SendKey(KeyCode.PageDown);
                Assert.That(input.caretPosition, Is.EqualTo(8));
                yield return SendKey(KeyCode.A, KeyCode.LeftControl);
                Assert.That(input.hasSelection, Is.True);
                yield return SendKey(KeyCode.C, KeyCode.LeftControl);
                Assert.That(GUIUtility.systemCopyBuffer, Is.EqualTo("ab\ncd\nef"));
                yield return SendKey(KeyCode.X, KeyCode.LeftControl);
                Assert.That(input.Text, Is.Empty);
                yield return SendKey(KeyCode.Z, KeyCode.LeftControl);
                Assert.That(input.Text, Is.EqualTo("ab\ncd\nef"));
                yield return SendKey(KeyCode.Y, KeyCode.LeftControl);
                Assert.That(input.Text, Is.Empty);
                yield return SendKey(KeyCode.V, KeyCode.LeftControl);
                Assert.That(input.Text, Is.EqualTo("ab\ncd\nef"));

                // Inline search box pattern: pass Up/Down/PageUp/PageDown to caller navigation.
                input.lineMode = TextInputLineMode.SingleLine;
                input.SetTextWithoutNotify("song");
                yield return WaitForRenderedTexture(input);
                input.MoveCaretToEnd();

                var externalListIndex = 0;
                input.editKeyFilter = key =>
                {
                    if (key == TextInputEditKey.DownArrow || key == TextInputEditKey.PageDown)
                    {
                        ++externalListIndex;
                        return false;
                    }
                    if (key == TextInputEditKey.UpArrow || key == TextInputEditKey.PageUp)
                    {
                        --externalListIndex;
                        return false;
                    }
                    return true;
                };

                yield return SendKey(KeyCode.DownArrow);
                yield return SendKey(KeyCode.PageDown);
                yield return SendKey(KeyCode.UpArrow);
                Assert.That(externalListIndex, Is.EqualTo(1));
                Assert.That(input.Text, Is.EqualTo("song"));
                Assert.That(input.caretPosition, Is.EqualTo(4));
            }
            finally
            {
                GUIUtility.systemCopyBuffer = previousClipboard;
            }
        }

        [UnityTest]
        public IEnumerator EditKeyFilterBlocksEnterNewlineAndShiftDeleteRepeatWithoutBreakingDelete()
        {
            var input = CreateTextInput("EditKeyFilterEnterAndCut", string.Empty);
            input.lineMode = TextInputLineMode.MultiLine;
            input.submitOnEnter = false;
            input.SetTextWithoutNotify("ab");
            yield return WaitForRenderedTexture(input);
            Assert.That(input.Focus(), Is.True);
            input.MoveCaretToEnd();
            yield return null;

            var allowEnter = false;
            input.editKeyFilter = key => key != TextInputEditKey.Enter || allowEnter;

            yield return SendEventsWithHeld(
                new[]
                {
                    HybridInputEvent.CommittedText("\r", Time.unscaledTimeAsDouble),
                    HybridInputEvent.KeyState(KeyCode.Return, true, Time.unscaledTimeAsDouble)
                },
                KeyCode.Return);
            yield return SendEventsWithHeld(
                new[]
                {
                    HybridInputEvent.CommittedText("\n", Time.unscaledTimeAsDouble),
                    HybridInputEvent.KeyState(KeyCode.KeypadEnter, true, Time.unscaledTimeAsDouble)
                },
                KeyCode.KeypadEnter);
            Assert.That(input.Text, Is.EqualTo("ab"));

            allowEnter = true;
            yield return SendEventsWithHeld(
                new[]
                {
                    HybridInputEvent.CommittedText("\r", Time.unscaledTimeAsDouble),
                    HybridInputEvent.KeyState(KeyCode.Return, true, Time.unscaledTimeAsDouble)
                },
                KeyCode.Return);
            Assert.That(input.Text, Is.EqualTo("ab\n"));

            // Cut rejected on Shift+Delete (including held repeat) must not delete selection.
            input.SetTextWithoutNotify("abc");
            input.SelectAll();
            input.editKeyFilter = key => key != TextInputEditKey.Cut;

            yield return SendEventsWithHeld(
                new[] { HybridInputEvent.KeyState(KeyCode.Delete, true, Time.unscaledTimeAsDouble) },
                KeyCode.LeftShift, KeyCode.Delete);
            Assert.That(input.Text, Is.EqualTo("abc"));
            Assert.That(input.hasSelection, Is.True);

            SetField(input, "nextDeleteRepeatTime", 0.0001f);
            yield return SendEventsWithHeld(Array.Empty<HybridInputEvent>(), KeyCode.LeftShift, KeyCode.Delete);
            yield return SendEventsWithHeld(Array.Empty<HybridInputEvent>(), KeyCode.LeftShift, KeyCode.Delete);
            Assert.That(input.Text, Is.EqualTo("abc"));
            Assert.That(input.hasSelection, Is.True);

            // Releasing Shift+Delete and pressing standalone Delete works normally.
            yield return SendEventsWithHeld(Array.Empty<HybridInputEvent>());
            yield return SendKey(KeyCode.Delete);
            Assert.That(input.Text, Is.Empty);

            // Rejecting Ctrl+X does not suppress an immediately following standalone Delete.
            input.SetTextWithoutNotify("xyz");
            input.SelectAll();
            yield return SendKey(KeyCode.X, KeyCode.LeftControl);
            Assert.That(input.Text, Is.EqualTo("xyz"));
            Assert.That(input.hasSelection, Is.True);
            yield return SendKey(KeyCode.Delete);
            Assert.That(input.Text, Is.Empty);
        }

        [UnityTest]
        public IEnumerator EditKeyFilterSkipsCompositionAndHandlesInteractableDisableOrException()
        {
            var input = CreateTextInput("EditKeyFilterBoundaries", "ab");
            AttachFakeKeyboard(input, shouldHideMobileInput: true);
            yield return WaitForRenderedTexture(input);
            Assert.That(input.Focus(), Is.True);
            input.MoveCaretToEnd();
            yield return null;

            // Composition active: arrows and Enter to commit must never consult editKeyFilter.
            var filterCalls = 0;
            input.editKeyFilter = _ =>
            {
                ++filterCalls;
                return false;
            };

            yield return SendEvents(HybridInputEvent.Composition("nihao", Time.unscaledTimeAsDouble));
            Assert.That(input.isComposing, Is.True);
            yield return SendEvents(HybridInputEvent.KeyState(KeyCode.DownArrow, true, Time.unscaledTimeAsDouble));
            yield return SendEvents(HybridInputEvent.KeyState(KeyCode.RightArrow, true, Time.unscaledTimeAsDouble));
            yield return SendEvents(
                HybridInputEvent.KeyState(KeyCode.Return, true, Time.unscaledTimeAsDouble),
                HybridInputEvent.CommittedText("你好", Time.unscaledTimeAsDouble),
                HybridInputEvent.Composition(string.Empty, Time.unscaledTimeAsDouble));

            Assert.That(filterCalls, Is.Zero);
            Assert.That(input.isComposing, Is.False);
            Assert.That(input.Text, Is.EqualTo("ab你好"));

            // Filter throwing an exception: key skipped, exception logged, subsequent typing unaffected.
            input.editKeyFilter = key =>
                key == TextInputEditKey.Backspace ? throw new InvalidOperationException("filter-exception") : true;
            LogAssert.Expect(LogType.Exception, new Regex("filter-exception"));
            yield return SendKey(KeyCode.Backspace);
            Assert.That(input.Text, Is.EqualTo("ab你好"));

            yield return SendEvents(HybridInputEvent.CommittedText("!", Time.unscaledTimeAsDouble));
            Assert.That(input.Text, Is.EqualTo("ab你好!"));

            // Filter setting interactable = false: key skipped, input blurs and closes keyboard.
            Assert.That(IsTouchKeyboardActive(input), Is.True);
            input.editKeyFilter = _ =>
            {
                input.interactable = false;
                return true;
            };
            yield return SendKey(KeyCode.Backspace);
            Assert.That(input.Text, Is.EqualTo("ab你好!"));
            Assert.That(input.isFocused, Is.False);
            Assert.That(IsTouchKeyboardActive(input), Is.False);

            // Recovery after re-enabling interactable and clearing filter.
            input.editKeyFilter = null;
            input.interactable = true;
            Assert.That(input.Focus(), Is.True);
            yield return null;
            yield return SendKey(KeyCode.Backspace);
            Assert.That(input.Text, Is.EqualTo("ab你好"));
        }

        // Regression test: holding Enter in MultiLine (submitOnEnter = false) emits repeated
        // CommittedText("\r") while Return stays held without WasKeyPressed; editKeyFilter(Enter)
        // must still block those repeated newlines.
        [UnityTest]
        public IEnumerator EditKeyFilterRejectingEnterBlocksHeldEnterKeyRepeatNewlines()
        {
            var input = CreateTextInput("HeldEnterRepeat", string.Empty);
            input.lineMode = TextInputLineMode.MultiLine;
            input.submitOnEnter = false;
            input.SetTextWithoutNotify("ab");
            yield return WaitForRenderedTexture(input);
            Assert.That(input.Focus(), Is.True);
            input.MoveCaretToEnd();
            yield return null;

            input.editKeyFilter = key => key != TextInputEditKey.Enter;

            // Initial Enter press + committed carriage return.
            yield return SendEventsWithHeld(
                new[]
                {
                    HybridInputEvent.CommittedText("\r", Time.unscaledTimeAsDouble),
                    HybridInputEvent.KeyState(KeyCode.Return, true, Time.unscaledTimeAsDouble)
                },
                KeyCode.Return);
            Assert.That(input.Text, Is.EqualTo("ab"));

            // Held Enter OS key repeat: Return stays pressed without WasKeyPressed edge.
            yield return SendEventsWithHeld(
                new[] { HybridInputEvent.CommittedText("\r", Time.unscaledTimeAsDouble) },
                KeyCode.Return);

            Assert.That(input.Text, Is.EqualTo("ab"),
                "Held Enter key repeat must not bypass editKeyFilter(Enter) and insert a newline.");
        }

        [UnityTest]
        public IEnumerator EditKeyFilterRejectingReturnBlocksReleaseFrameRepeatAndRedecidesOnNextPress()
        {
            return HeldEnterReleaseAndPressAgain(KeyCode.Return);
        }

        [UnityTest]
        public IEnumerator EditKeyFilterRejectingKeypadEnterBlocksReleaseFrameRepeatAndRedecidesOnNextPress()
        {
            return HeldEnterReleaseAndPressAgain(KeyCode.KeypadEnter);
        }

        // The frame that releases Enter can still carry the last repeated line break, and pressing
        // Enter again after the release must ask editKeyFilter again.
        private IEnumerator HeldEnterReleaseAndPressAgain(KeyCode enter)
        {
            var input = CreateTextInput("HeldEnterRelease" + enter, string.Empty);
            input.lineMode = TextInputLineMode.MultiLine;
            input.submitOnEnter = false;
            input.SetTextWithoutNotify("ab");
            yield return WaitForRenderedTexture(input);
            Assert.That(input.Focus(), Is.True);
            input.MoveCaretToEnd();
            yield return null;

            var allowEnter = false;
            input.editKeyFilter = key => key != TextInputEditKey.Enter || allowEnter;

            yield return SendEventsWithHeld(
                new[]
                {
                    HybridInputEvent.CommittedText("\r", Time.unscaledTimeAsDouble),
                    HybridInputEvent.KeyState(enter, true, Time.unscaledTimeAsDouble)
                },
                enter);
            yield return SendEventsWithHeld(
                new[] { HybridInputEvent.CommittedText("\r", Time.unscaledTimeAsDouble) },
                enter);
            yield return SendEventsWithHeld(
                new[]
                {
                    HybridInputEvent.CommittedText("\r", Time.unscaledTimeAsDouble),
                    HybridInputEvent.KeyState(enter, false, Time.unscaledTimeAsDouble)
                });
            Assert.That(input.Text, Is.EqualTo("ab"),
                "The release frame of a held Enter must not bypass editKeyFilter(Enter).");

            allowEnter = true;
            yield return SendEventsWithHeld(
                new[]
                {
                    HybridInputEvent.CommittedText("\r", Time.unscaledTimeAsDouble),
                    HybridInputEvent.KeyState(enter, true, Time.unscaledTimeAsDouble)
                },
                enter);
            Assert.That(input.Text, Is.EqualTo("ab\n"),
                "Pressing Enter again after release must be decided freshly.");
        }
    }
}
