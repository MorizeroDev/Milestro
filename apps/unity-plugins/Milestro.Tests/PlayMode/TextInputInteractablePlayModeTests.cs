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
    public class TextInputInteractablePlayModeTests : TextInputPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator NonInteractableInsideOnValueChangedDuringTouchKeyboardPollDropsFocusCleanly()
        {
            var input = CreateTextInput("NonInteractableDuringPoll", "a");
            var kbSource = AttachFakeKeyboard(input, shouldHideMobileInput: false);
            yield return WaitForRenderedTexture(input);
            Assert.That(input.Focus(), Is.True);

            input.onValueChanged.AddListener(_ => input.interactable = false);
            kbSource.Keyboard.Text = "ab";
            kbSource.Keyboard.Selection = new RangeInt(2, 0);
            yield return null;

            Assert.That(input.Text, Is.EqualTo("ab"));
            Assert.That(input.isFocused, Is.False);
            Assert.That(IsTouchKeyboardActive(input), Is.False);
        }

        [UnityTest]
        public IEnumerator NonInteractableKeepsRenderedTextVisibleWhileRejectingInteractionUntilRestored()
        {
            var input = CreateTextInput("NonInteractablePixels", "HelloWorld", width: 360f, height: 64f, fontSize: 32f);
            input.textColor = Color.white;
            var kbSource = AttachFakeKeyboard(input, shouldHideMobileInput: true);
            yield return WaitForRenderedTexture(input);

            Assert.That(input.interactable, Is.True);
            Assert.That(input.Focus(), Is.True);
            Assert.That(input.isFocused, Is.True);
            Assert.That(IsTouchKeyboardActive(input), Is.True);
            input.SelectAll();
            Assert.That(input.hasSelection, Is.True);

            // Setting interactable = false while focused drops focus, closes keyboard, and keeps text rendered.
            input.interactable = false;
            Assert.That(input.isFocused, Is.False);
            Assert.That(IsTouchKeyboardActive(input), Is.False);
            Assert.That(eventSystem.currentSelectedGameObject, Is.Not.SameAs(input.gameObject));
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.Text, Is.EqualTo("HelloWorld"));

            yield return WaitForRenderedTexture(input, forceRepaint: true);
            Assert.That(input.Texture, Is.Not.Null);
            Assert.That(ReadPixelStats(input).WhitePixels, Is.GreaterThan(0),
                "Existing text must remain visibly rendered when interactable is false.");

            var opensBefore = kbSource.OpenCount;
            var previousClipboard = GUIUtility.systemCopyBuffer;
            try
            {
                GUIUtility.systemCopyBuffer = "PASTE";

                var corners = new Vector3[4];
                input.rectTransform.GetWorldCorners(corners);
                var midY = (corners[0].y + corners[1].y) * 0.5f;
                var leftPos = new Vector2(corners[0].x + 2f, midY);
                var rightPos = new Vector2(corners[2].x - 2f, midY);

                // Pointer clicks, double-click, drag, OnSelect, Focus, SelectAll, MoveCaretToEnd, typing, paste.
                var click = new PointerEventData(eventSystem) { position = leftPos, clickCount = 1 };
                input.OnPointerDown(click);
                input.OnPointerClick(click);
                var doubleClick = new PointerEventData(eventSystem) { position = leftPos, clickCount = 2 };
                input.OnPointerDown(doubleClick);
                DragPointer(input, leftPos, rightPos);
                input.OnSelect(new BaseEventData(eventSystem));

                Assert.That(input.Focus(), Is.False);
                Assert.That(input.Focus(true), Is.False);
                Assert.That(input.Focus(false), Is.False);
                input.SelectAll();
                input.MoveCaretToEnd();

                yield return SendEvents(HybridInputEvent.CommittedText("XYZ", Time.unscaledTimeAsDouble));
                yield return SendKey(KeyCode.V, KeyCode.LeftControl);

                Assert.That(input.isFocused, Is.False);
                Assert.That(input.hasSelection, Is.False);
                Assert.That(input.Text, Is.EqualTo("HelloWorld"));
                Assert.That(kbSource.OpenCount, Is.EqualTo(opensBefore));

                // Contrast with disabling the component, which clears the rendered texture.
                input.enabled = false;
                Assert.That(input.Texture, Is.Null);
                input.enabled = true;
                yield return WaitForRenderedTexture(input, forceRepaint: true);

                // Restoring interactable = true re-enables pointer drag, focus, keyboard, and editing.
                input.interactable = true;
                DragPointer(input, leftPos, rightPos);
                Assert.That(input.isFocused, Is.True);
                Assert.That(input.hasSelection, Is.True);
                Assert.That(kbSource.OpenCount, Is.GreaterThan(opensBefore));

                input.SelectAll();
                yield return SendKey(KeyCode.V, KeyCode.LeftControl);
                Assert.That(input.Text, Is.EqualTo("PASTE"));
            }
            finally
            {
                GUIUtility.systemCopyBuffer = previousClipboard;
            }
        }

#if UNITY_EDITOR
        // Regression test: unchecking m_interactable in the Inspector during Play Mode invokes
        // OnValidate rather than the property setter and should still drop active focus.
        [UnityTest]
        public IEnumerator OnValidateTurningOffInteractableWhileFocusedDropsFocus()
        {
            var input = CreateTextInput("OnValidateInteractable", "abc");
            AttachFakeKeyboard(input, shouldHideMobileInput: false);
            yield return WaitForRenderedTexture(input);
            Assert.That(input.Focus(), Is.True);
            Assert.That(input.isFocused, Is.True);
            Assert.That(IsTouchKeyboardActive(input), Is.True);

            SetField(input, "m_interactable", false);
            typeof(TextInput).GetMethod("OnValidate", PrivateInstance)?.Invoke(input, null);
            yield return null;

            Assert.That(input.isFocused, Is.False,
                "Toggling m_interactable to false via Inspector OnValidate while focused should drop focus.");
            Assert.That(IsTouchKeyboardActive(input), Is.False);
        }
#endif
    }
}
