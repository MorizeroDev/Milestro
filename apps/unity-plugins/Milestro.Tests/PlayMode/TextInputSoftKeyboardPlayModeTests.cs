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
    public class TextInputSoftKeyboardPlayModeTests : TextInputPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator SoftKeyboardRuntimeTogglePreservesInputAndSelectionAcrossNextFramePoll()
        {
            var input = CreateTextInput("SoftKeyboardRuntimeToggle", "a");
            var kbSource = AttachFakeKeyboard(input, shouldHideMobileInput: false);
            yield return WaitForRenderedTexture(input);

            Assert.That(input.Focus(), Is.True);
            Assert.That(kbSource.OpenCount, Is.EqualTo(1));
            Assert.That(IsTouchKeyboardActive(input), Is.True);

            // Focused + open -> shouldHideSoftKeyboard = true closes keyboard, keeps focus, preserves unpolled text.
            kbSource.Keyboard.Text = "ab";
            kbSource.Keyboard.Selection = new RangeInt(2, 0);
            input.shouldHideSoftKeyboard = true;
            Assert.That(IsTouchKeyboardActive(input), Is.False);
            Assert.That(input.isFocused, Is.True);
            Assert.That(input.Text, Is.EqualTo("ab"));

            // Focused + hidden -> shouldHideSoftKeyboard = false reopens keyboard.
            input.shouldHideSoftKeyboard = false;
            Assert.That(IsTouchKeyboardActive(input), Is.True);
            Assert.That(kbSource.OpenCount, Is.EqualTo(2));

            // Already open -> repeated Focus(true) preserves unpolled input without resetting text.
            kbSource.Keyboard.Text = "abc";
            kbSource.Keyboard.Selection = new RangeInt(3, 0);
            Assert.That(input.Focus(true), Is.True);
            Assert.That(kbSource.OpenCount, Is.EqualTo(2));
            Assert.That(kbSource.Keyboard.Text, Is.EqualTo("abc"));

            // Focus(false) closes keyboard while keeping focus, unpolled input, and persistent property value.
            Assert.That(input.Focus(false), Is.True);
            Assert.That(IsTouchKeyboardActive(input), Is.False);
            Assert.That(input.isFocused, Is.True);
            Assert.That(input.Text, Is.EqualTo("abc"));
            Assert.That(input.shouldHideSoftKeyboard, Is.False);

            // Focus(true) while focused & hidden reopens keyboard.
            Assert.That(input.Focus(true), Is.True);
            Assert.That(IsTouchKeyboardActive(input), Is.True);
            Assert.That(kbSource.OpenCount, Is.EqualTo(3));

            // SelectAll inside first Visible status callback survives both current and next-frame Poll.
            input.onTouchScreenKeyboardStatusChanged.AddListener(status =>
            {
                if (status == TouchScreenKeyboard.Status.Visible)
                {
                    input.SelectAll();
                }
            });
            kbSource.Keyboard.Text = "abc";
            kbSource.Keyboard.Selection = new RangeInt(3, 0);
            kbSource.Keyboard.Status = TouchScreenKeyboard.Status.Visible;
            yield return null;
            Assert.That(input.hasSelection, Is.True);
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(3));
            Assert.That(kbSource.Keyboard.Selection, Is.EqualTo(new RangeInt(0, 3)));

            yield return null;
            Assert.That(input.hasSelection, Is.True, "Selection must survive next-frame touch keyboard poll.");
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(3));

            // SelectAll inside onValueChanged survives both current and next-frame Poll.
            input.onValueChanged.AddListener(_ => input.SelectAll());
            kbSource.Keyboard.Text = "abcd";
            kbSource.Keyboard.Selection = new RangeInt(4, 0);
            yield return null;
            Assert.That(input.Text, Is.EqualTo("abcd"));
            Assert.That(input.hasSelection, Is.True);
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(4));
            Assert.That(kbSource.Keyboard.Selection, Is.EqualTo(new RangeInt(0, 4)));

            yield return null;
            Assert.That(input.hasSelection, Is.True,
                "Selection set inside onValueChanged must survive next-frame touch keyboard poll.");
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(4));
        }

        // Regression test: deferring soft keyboard close inside PollTouchKeyboardSession and then
        // flipping shouldHideSoftKeyboard back to false in the same poll must cancel the deferred close.
        [UnityTest]
        public IEnumerator SoftKeyboardDeferredCloseCancelledWhenReopenedDuringSamePoll()
        {
            var input = CreateTextInput("DeferredCloseCancelled", "a");
            var kbSource = AttachFakeKeyboard(input, shouldHideMobileInput: false);
            yield return WaitForRenderedTexture(input);
            Assert.That(input.Focus(), Is.True);
            Assert.That(IsTouchKeyboardActive(input), Is.True);

            input.onValueChanged.AddListener(_ =>
            {
                input.shouldHideSoftKeyboard = true;
                input.shouldHideSoftKeyboard = false;
            });

            kbSource.Keyboard.Text = "ab";
            kbSource.Keyboard.Selection = new RangeInt(2, 0);
            yield return null;

            Assert.That(input.shouldHideSoftKeyboard, Is.False);
            Assert.That(IsTouchKeyboardActive(input), Is.True,
                "Re-enabling the soft keyboard before Poll finishes must cancel the deferred close.");
        }

        // Regression test: if CloseSoftKeyboardKeepingFocus's pre-close Poll invokes a listener that
        // flips shouldHideSoftKeyboard back to false, the keyboard must remain open.
        [UnityTest]
        public IEnumerator SoftKeyboardCloseCancelledWhenListenerReopensDuringPreClosePoll()
        {
            var input = CreateTextInput("PreClosePollReopen", "a");
            var kbSource = AttachFakeKeyboard(input, shouldHideMobileInput: false);
            yield return WaitForRenderedTexture(input);
            Assert.That(input.Focus(), Is.True);
            Assert.That(IsTouchKeyboardActive(input), Is.True);

            input.onValueChanged.AddListener(_ =>
            {
                input.shouldHideSoftKeyboard = false;
            });

            kbSource.Keyboard.Text = "ab";
            kbSource.Keyboard.Selection = new RangeInt(2, 0);
            input.shouldHideSoftKeyboard = true;

            Assert.That(input.shouldHideSoftKeyboard, Is.False);
            Assert.That(IsTouchKeyboardActive(input), Is.True,
                "Closing the soft keyboard must abort if a pre-close poll listener restores shouldHideSoftKeyboard to false.");
        }

        // Regression test: calling target.Focus(false) from another TextInput's onSubmit runs while
        // HybridInputDispatcher is draining; the queued focus transfer must preserve the override.
        [UnityTest]
        public IEnumerator ReentrantFocusWithoutSoftKeyboardFromAnotherInputsOnSubmitSkipsSoftKeyboard()
        {
            var inputA = CreateTextInput("ReentrantFocusFalseA", "hello");
            var inputB = CreateTextInput("ReentrantFocusFalseB", "world");
            AttachFakeKeyboard(inputA, shouldHideMobileInput: false);
            var kbB = AttachFakeKeyboard(inputB, shouldHideMobileInput: false);
            yield return WaitForRenderedTexture(inputA);
            yield return WaitForRenderedTexture(inputB);

            inputA.submitOnEnter = true;
            inputB.shouldHideSoftKeyboard = false;
            inputA.onSubmit.AddListener(_ => inputB.Focus(false));

            Assert.That(inputA.Focus(), Is.True);
            yield return null;
            yield return SendKey(KeyCode.Return);
            yield return null;

            Assert.That(inputB.isFocused, Is.True);
            Assert.That(kbB.OpenCount, Is.Zero,
                "Focus(false) called from another input's onSubmit must not open the target soft keyboard.");
        }

        // Regression test: symmetric case for calling target.Focus(true) from another TextInput's
        // onSubmit when target.shouldHideSoftKeyboard is true.
        [UnityTest]
        public IEnumerator ReentrantFocusWithSoftKeyboardFromAnotherInputsOnSubmitOpensSoftKeyboard()
        {
            var inputA = CreateTextInput("ReentrantFocusTrueA", "hello");
            var inputB = CreateTextInput("ReentrantFocusTrueB", "world");
            AttachFakeKeyboard(inputA, shouldHideMobileInput: false);
            var kbB = AttachFakeKeyboard(inputB, shouldHideMobileInput: false);
            yield return WaitForRenderedTexture(inputA);
            yield return WaitForRenderedTexture(inputB);

            inputA.submitOnEnter = true;
            inputB.shouldHideSoftKeyboard = true;
            inputA.onSubmit.AddListener(_ => inputB.Focus(true));

            Assert.That(inputA.Focus(), Is.True);
            yield return null;
            yield return SendKey(KeyCode.Return);
            yield return null;

            Assert.That(inputB.isFocused, Is.True);
            Assert.That(kbB.OpenCount, Is.EqualTo(1),
                "Focus(true) called from another input's onSubmit must open the target soft keyboard.");
        }

        // Regression test: Focus(false) then Focus(true) inside a poll callback keeps the session and text.
        [UnityTest]
        public IEnumerator FocusFalseThenFocusTrueInsidePollCallbackKeepsTextAndTheSameSession()
        {
            var input = CreateTextInput("FocusFalseTrueInPoll", "a");
            var kbSource = AttachFakeKeyboard(input, shouldHideMobileInput: false);
            yield return WaitForRenderedTexture(input);
            Assert.That(input.Focus(), Is.True);
            input.onValueChanged.AddListener(_ =>
            {
                input.Focus(false);
                input.Focus(true);
            });

            kbSource.Keyboard.Text = "ab";
            kbSource.Keyboard.Selection = new RangeInt(2, 0);
            yield return null;

            Assert.That(input.Text, Is.EqualTo("ab"));
            Assert.That(IsTouchKeyboardActive(input), Is.True);
            Assert.That(kbSource.OpenCount, Is.EqualTo(1));
        }

        // Regression test: Focus(true) called by a listener during the poll that Focus(false) runs first
        // cancels the requested close and keeps pending keyboard text.
        [UnityTest]
        public IEnumerator FocusTrueInsidePreClosePollCancelsTheRequestedFocusFalseClose()
        {
            var input = CreateTextInput("PreClosePollFocusTrue", "a");
            var kbSource = AttachFakeKeyboard(input, shouldHideMobileInput: false);
            yield return WaitForRenderedTexture(input);
            Assert.That(input.Focus(), Is.True);
            input.onValueChanged.AddListener(_ => input.Focus(true));

            kbSource.Keyboard.Text = "ab";
            kbSource.Keyboard.Selection = new RangeInt(2, 0);
            Assert.That(input.Focus(false), Is.True);

            Assert.That(input.Text, Is.EqualTo("ab"));
            Assert.That(IsTouchKeyboardActive(input), Is.True);
            Assert.That(kbSource.OpenCount, Is.EqualTo(1));
        }

        // Regression test: an exception thrown by a poll callback must not skip the requested close
        // or leave a pending close behind for a session opened later.
        [UnityTest]
        public IEnumerator ThrowingPollCallbackStillClosesTheRequestedSessionAndLeaksNoPendingClose()
        {
            var input = CreateTextInput("ThrowingPollCallback", "a");
            var kbSource = AttachFakeKeyboard(input, shouldHideMobileInput: false);
            yield return WaitForRenderedTexture(input);
            Assert.That(input.Focus(), Is.True);
            input.onValidateEdit = _ => throw new InvalidOperationException("validator failed");

            kbSource.Keyboard.Text = "ab";
            kbSource.Keyboard.Selection = new RangeInt(2, 0);
            Assert.Throws<InvalidOperationException>(() => input.shouldHideSoftKeyboard = true);
            Assert.That(IsTouchKeyboardActive(input), Is.False);

            input.onValidateEdit = null;
            input.shouldHideSoftKeyboard = false;
            yield return null;
            yield return null;

            Assert.That(IsTouchKeyboardActive(input), Is.True,
                "A session opened after a failed poll must not be closed by a leftover request.");
            Assert.That(kbSource.OpenCount, Is.EqualTo(2));
        }

        // Regression test: a choice made with Focus(bool) while the request is queued behind another
        // input's onSubmit must not outlive the request when it is cancelled or superseded.
        [UnityTest]
        public IEnumerator QueuedFocusCancelledOrSupersededDoesNotLeakItsSoftKeyboardChoice()
        {
            var inputA = CreateTextInput("QueuedLeakA", "a");
            var cancelled = CreateTextInput("QueuedLeakCancelled", "b");
            var superseded = CreateTextInput("QueuedLeakSuperseded", "c");
            var winner = CreateTextInput("QueuedLeakWinner", "d");
            AttachFakeKeyboard(inputA, shouldHideMobileInput: false);
            var kbCancelled = AttachFakeKeyboard(cancelled, shouldHideMobileInput: false);
            var kbSuperseded = AttachFakeKeyboard(superseded, shouldHideMobileInput: false);
            AttachFakeKeyboard(winner, shouldHideMobileInput: false);
            yield return WaitForRenderedTexture(inputA);
            yield return WaitForRenderedTexture(cancelled);
            yield return WaitForRenderedTexture(superseded);
            yield return WaitForRenderedTexture(winner);

            inputA.submitOnEnter = true;
            inputA.onSubmit.AddListener(_ =>
            {
                cancelled.Focus(false);
                cancelled.Blur();
                superseded.Focus(false);
                winner.Focus();
            });

            Assert.That(inputA.Focus(), Is.True);
            yield return null;
            yield return SendKey(KeyCode.Return);
            yield return null;
            yield return null;

            Assert.That(winner.isFocused, Is.True);
            Assert.That(cancelled.isFocused, Is.False);
            Assert.That(superseded.isFocused, Is.False);
            Assert.That(HasPendingFocus(cancelled), Is.False);
            Assert.That(HasPendingFocus(superseded), Is.False);
            Assert.That(GetSoftKeyboardOverride(cancelled), Is.Null);
            Assert.That(GetSoftKeyboardOverride(superseded), Is.Null);
            Assert.That(kbCancelled.OpenCount, Is.Zero);
            Assert.That(kbSuperseded.OpenCount, Is.Zero);
        }

        // Regression test: self-refocusing with Focus(bool) after Blur() inside onSubmit must apply
        // the override to the new session instead of consuming it on the closing session.
        [UnityTest]
        public IEnumerator SelfRefocusAfterBlurInOnSubmitAppliesSoftKeyboardChoiceToNewSession()
        {
            var hideTarget = CreateTextInput("SelfRefocusHide", "hello");
            var showTarget = CreateTextInput("SelfRefocusShow", "world");
            var kbHide = AttachFakeKeyboard(hideTarget, shouldHideMobileInput: false);
            var kbShow = AttachFakeKeyboard(showTarget, shouldHideMobileInput: false);
            yield return WaitForRenderedTexture(hideTarget);
            yield return WaitForRenderedTexture(showTarget);

            hideTarget.submitOnEnter = true;
            hideTarget.shouldHideSoftKeyboard = false;
            hideTarget.onSubmit.AddListener(_ =>
            {
                hideTarget.Blur();
                hideTarget.Focus(false);
            });

            Assert.That(hideTarget.Focus(), Is.True);
            Assert.That(kbHide.OpenCount, Is.EqualTo(1));
            yield return null;
            yield return SendKey(KeyCode.Return);
            yield return null;

            Assert.That(hideTarget.isFocused, Is.True);
            Assert.That(kbHide.OpenCount, Is.EqualTo(1),
                "Focus(false) after Blur() inside onSubmit must not reopen the soft keyboard.");
            Assert.That(IsTouchKeyboardActive(hideTarget), Is.False);

            showTarget.submitOnEnter = true;
            showTarget.shouldHideSoftKeyboard = true;
            showTarget.onSubmit.AddListener(_ =>
            {
                showTarget.Blur();
                showTarget.Focus(true);
            });

            Assert.That(showTarget.Focus(), Is.True);
            Assert.That(kbShow.OpenCount, Is.Zero);
            yield return null;
            yield return SendKey(KeyCode.Return);
            yield return null;

            Assert.That(showTarget.isFocused, Is.True);
            Assert.That(kbShow.OpenCount, Is.EqualTo(1),
                "Focus(true) after Blur() inside onSubmit must open the soft keyboard once on the new session.");
            Assert.That(IsTouchKeyboardActive(showTarget), Is.True);
        }

#if UNITY_EDITOR
        // Regression test: unticking/ticking m_shouldHideSoftKeyboard in the Inspector during Play Mode
        // must close the soft keyboard without losing pending keyboard text, and reopen it again.
        [UnityTest]
        public IEnumerator OnValidateTogglingShouldHideSoftKeyboardSyncsKeyboardAndKeepsPendingText()
        {
            var input = CreateTextInput("OnValidateSoftKeyboard", "a");
            var kbSource = AttachFakeKeyboard(input, shouldHideMobileInput: false);
            yield return WaitForRenderedTexture(input);
            Assert.That(input.Focus(), Is.True);
            Assert.That(IsTouchKeyboardActive(input), Is.True);
            var onValidate = typeof(TextInput).GetMethod("OnValidate", PrivateInstance);

            kbSource.Keyboard.Text = "ab";
            kbSource.Keyboard.Selection = new RangeInt(2, 0);
            SetField(input, "m_shouldHideSoftKeyboard", true);
            onValidate?.Invoke(input, null);
            yield return null;

            Assert.That(IsTouchKeyboardActive(input), Is.False);
            Assert.That(input.isFocused, Is.True);
            Assert.That(input.Text, Is.EqualTo("ab"),
                "Pending soft keyboard text must be taken before OnValidate writes the model back.");

            SetField(input, "m_shouldHideSoftKeyboard", false);
            onValidate?.Invoke(input, null);
            yield return null;

            Assert.That(IsTouchKeyboardActive(input), Is.True);
            Assert.That(kbSource.OpenCount, Is.EqualTo(2));

            // Focus(false) closes the keyboard; an unrelated Inspector edit must not reopen it.
            Assert.That(input.Focus(false), Is.True);
            Assert.That(IsTouchKeyboardActive(input), Is.False);
            onValidate?.Invoke(input, null);
            yield return null;
            Assert.That(IsTouchKeyboardActive(input), Is.False);
            Assert.That(kbSource.OpenCount, Is.EqualTo(2));
        }
#endif
    }
}
