using System;
using System.Collections.Generic;
using System.Reflection;
using Milestro.Components;
using Milestro.Components.Internal;
using Milestro.Input;
using Milestro.Model;
using Milestro.Skia.TextLayout;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Milestro.Tests
{
    public class TextInputEditingApiTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        // 'A' (1) + U+1F600 surrogate pair (2) + 'e' (1) + U+0301 combining acute (1) + '\n' (1) + '中' (1) = 7 UTF-16 code units.
        private const string SampleMultilineText = "A\U0001F600e\u0301\n中";

        private readonly List<GameObject> extraOwners = new List<GameObject>();
        private GameObject owner = null!;
        private TextInput input = null!;
        private EditableText? editor;

        [SetUp]
        public void SetUp()
        {
            owner = new GameObject("Editing API input", typeof(RectTransform));
            owner.SetActive(false);
            input = owner.AddComponent<TextInput>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var extra in extraOwners)
            {
                if (extra != null)
                {
                    Object.DestroyImmediate(extra);
                }
            }

            extraOwners.Clear();
            SetField("inputRegistration", null);
            editor?.Dispose();
            SetField("editableText", null);
            Object.DestroyImmediate(owner);
            editor = null;
        }

        [Test]
        public void SelectAllAndMoveCaretToEndUseUtf16OffsetsAcrossSurrogatesCombiningMarksAndLines()
        {
            Assert.That(SampleMultilineText.Length, Is.EqualTo(7));

            input.lineMode = TextInputLineMode.MultiLine;
            input.SetTextWithoutNotify(SampleMultilineText);
            CreateNativeEditor();

            Assert.That(input.Text, Is.EqualTo(SampleMultilineText));
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(0));
            Assert.That(input.caretPosition, Is.EqualTo(0));

            SetField("paintDirty", false);
            input.SelectAll();

            Assert.That(input.hasSelection, Is.True);
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(7));
            Assert.That(input.caretPosition, Is.EqualTo(7));
            Assert.That(GetField<bool>("paintDirty"), Is.True);

            // Repeated SelectAll stays [0, 7) without re-dirtying paint.
            SetField("paintDirty", false);
            input.SelectAll();
            Assert.That(input.hasSelection, Is.True);
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(7));
            Assert.That(GetField<bool>("paintDirty"), Is.False);

            // MoveCaretToEnd collapses selection to document end [7, 7).
            SetField("paintDirty", false);
            input.MoveCaretToEnd();
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.selectionStart, Is.EqualTo(7));
            Assert.That(input.selectionEnd, Is.EqualTo(7));
            Assert.That(input.caretPosition, Is.EqualTo(7));
            Assert.That(GetField<bool>("paintDirty"), Is.True);

            // Repeated MoveCaretToEnd stays [7, 7) without re-dirtying paint.
            SetField("paintDirty", false);
            input.MoveCaretToEnd();
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.selectionStart, Is.EqualTo(7));
            Assert.That(input.selectionEnd, Is.EqualTo(7));
            Assert.That(input.caretPosition, Is.EqualTo(7));
            Assert.That(GetField<bool>("paintDirty"), Is.False);

            // Starting on line 0 still jumps to document end (offset 7), not end of line 0 (offset 5).
            editor!.MoveDocumentStart();
            Assert.That(input.caretPosition, Is.EqualTo(0));
            input.MoveCaretToEnd();
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.selectionStart, Is.EqualTo(7));
            Assert.That(input.selectionEnd, Is.EqualTo(7));
            Assert.That(input.caretPosition, Is.EqualTo(7));
        }

        [Test]
        public void SelectionQueriesAndCommandsHandleReverseSelectionAndEmptyText()
        {
            input.lineMode = TextInputLineMode.MultiLine;
            input.SetTextWithoutNotify(SampleMultilineText);
            CreateNativeEditor();

            var endUtf8 = editor!.Utf16ToUtf8(7);
            var afterAUtf8 = editor.Utf16ToUtf8(1);

            // Partial reverse selection: anchor at document end (7), focus after 'A' (1).
            Assert.That(editor.SetSelectionUtf8(endUtf8, afterAUtf8), Is.True);
            Assert.That(input.hasSelection, Is.True);
            Assert.That(input.selectionStart, Is.EqualTo(1));
            Assert.That(input.selectionEnd, Is.EqualTo(7));
            Assert.That(input.caretPosition, Is.EqualTo(1));

            input.SelectAll();
            Assert.That(input.hasSelection, Is.True);
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(7));
            Assert.That(input.caretPosition, Is.EqualTo(7));

            // Full reverse selection: anchor at end (7), focus at start (0).
            Assert.That(editor.SetSelectionUtf8(endUtf8, 0), Is.True);
            Assert.That(input.hasSelection, Is.True);
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(7));
            Assert.That(input.caretPosition, Is.EqualTo(0));

            input.MoveCaretToEnd();
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.selectionStart, Is.EqualTo(7));
            Assert.That(input.selectionEnd, Is.EqualTo(7));
            Assert.That(input.caretPosition, Is.EqualTo(7));

            // Empty text: SelectAll and MoveCaretToEnd both yield [0, 0) with no selection.
            input.SetTextWithoutNotify(string.Empty);
            input.SelectAll();
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(0));
            Assert.That(input.caretPosition, Is.EqualTo(0));

            input.MoveCaretToEnd();
            input.MoveCaretToEnd();
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(0));
            Assert.That(input.caretPosition, Is.EqualTo(0));
        }

        [Test]
        public void SelectionDisabledPreventsSelectAllButAllowsMoveCaretToEnd()
        {
            input.lineMode = TextInputLineMode.MultiLine;
            input.SetTextWithoutNotify(SampleMultilineText);
            input.selectionEnabled = false;
            CreateNativeEditor();

            SetField("paintDirty", false);
            input.SelectAll();
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(0));
            Assert.That(input.caretPosition, Is.EqualTo(0));
            Assert.That(editor!.Selection.HasSelection, Is.False);
            Assert.That(GetField<bool>("paintDirty"), Is.False);

            input.MoveCaretToEnd();
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.selectionStart, Is.EqualTo(7));
            Assert.That(input.selectionEnd, Is.EqualTo(7));
            Assert.That(input.caretPosition, Is.EqualTo(7));

            // Re-enabling selection allows SelectAll; disabling again clears selection.
            input.selectionEnabled = true;
            input.SelectAll();
            Assert.That(input.hasSelection, Is.True);
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(7));

            input.selectionEnabled = false;
            Assert.That(input.hasSelection, Is.False);
            Assert.That(editor.Selection.HasSelection, Is.False);
        }

        [Test]
        public void CompositionStateTracksPreeditAndGuardsSelectionCommands()
        {
            input.SetTextWithoutNotify("abc");
            CreateNativeEditor();
            editor!.MoveDocumentEnd();

            var valueChangedCount = 0;
            var endEditCount = 0;
            input.onValueChanged.AddListener(_ => ++valueChangedCount);
            input.onEndEdit.AddListener(_ => ++endEditCount);

            Assert.That(input.isComposing, Is.False);

            ReadFrame(HybridInputEvent.Composition("preedit", 1d));
            Assert.That(input.isComposing, Is.True);
            Assert.That(input.Text, Is.EqualTo("abc"));
            Assert.That(valueChangedCount, Is.Zero);

            // SelectAll and MoveCaretToEnd must preserve active preedit and never commit early.
            input.SelectAll();
            input.MoveCaretToEnd();
            Assert.That(input.isComposing, Is.True);
            Assert.That(input.Text, Is.EqualTo("abc"));
            Assert.That(input.hasSelection, Is.False);
            Assert.That(valueChangedCount, Is.Zero);
            Assert.That(endEditCount, Is.Zero);
            // SetComposition returns false when native compositionText_ is still identical.
            Assert.That(editor.SetComposition("preedit"), Is.False);

            // Commit resets isComposing and applies committed text.
            ReadFrame(HybridInputEvent.CommittedText("中文", 2d));
            Assert.That(input.isComposing, Is.False);
            Assert.That(input.Text, Is.EqualTo("abc中文"));
            Assert.That(editor.ClearComposition(), Is.False);

            // Cancel resets isComposing without changing committed text.
            ReadFrame(HybridInputEvent.Composition("cancel", 3d));
            Assert.That(input.isComposing, Is.True);
            ReadFrame(HybridInputEvent.Composition(string.Empty, 4d));
            Assert.That(input.isComposing, Is.False);
            Assert.That(input.Text, Is.EqualTo("abc中文"));
            Assert.That(editor.ClearComposition(), Is.False);

            // Blur / focus loss resets isComposing and clears native preedit.
            ReadFrame(HybridInputEvent.Composition("blur", 5d));
            Assert.That(input.isComposing, Is.True);
            input.Blur();
            Assert.That(input.isComposing, Is.False);
            Assert.That(input.Text, Is.EqualTo("abc中文"));
            Assert.That(editor.ClearComposition(), Is.False);
        }

        [Test]
        public void UninitializedAndDisabledQueriesAndCommandsAreSafeAndSideEffectFree()
        {
            var keyboardSource = new FakeKeyboardSource();
            SetField("touchKeyboardController", new TextInputTouchKeyboardController(keyboardSource));
            input.SetTextWithoutNotify(SampleMultilineText);

            var valueChangedCount = 0;
            var endEditCount = 0;
            input.onValueChanged.AddListener(_ => ++valueChangedCount);
            input.onEndEdit.AddListener(_ => ++endEditCount);

            // Uninitialized (editableText == null): no throw, no focus, no soft keyboard.
            Assert.That(input.isComposing, Is.False);
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(0));
            Assert.That(input.caretPosition, Is.EqualTo(0));
            Assert.DoesNotThrow(() => input.SelectAll());
            Assert.DoesNotThrow(() => input.MoveCaretToEnd());
            Assert.That(input.isFocused, Is.False);
            Assert.That(keyboardSource.OpenCount, Is.Zero);
            Assert.That(valueChangedCount, Is.Zero);
            Assert.That(endEditCount, Is.Zero);

            // Disabled while editor exists: queries return empty defaults and commands no-op.
            input.lineMode = TextInputLineMode.MultiLine;
            input.SetTextWithoutNotify(SampleMultilineText);
            CreateNativeEditor();
            input.enabled = false;

            Assert.That(input.isComposing, Is.False);
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(0));
            Assert.That(input.caretPosition, Is.EqualTo(0));
            Assert.DoesNotThrow(() => input.SelectAll());
            Assert.DoesNotThrow(() => input.MoveCaretToEnd());
            Assert.That(editor!.Selection.HasSelection, Is.False);
            Assert.That(editor.Cursor.Utf16Offset, Is.EqualTo(0UL));
            Assert.That(input.isFocused, Is.False);
            Assert.That(keyboardSource.OpenCount, Is.Zero);
            Assert.That(valueChangedCount, Is.Zero);
            Assert.That(endEditCount, Is.Zero);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void PureSelectionCommandsDoNotInvokeFormatterOrEventsAndSyncActiveKeyboard(bool hideMobileInput)
        {
            var formatter = new SpyMutatingFormatter();
            input.lineMode = TextInputLineMode.MultiLine;
            input.inputFormatter = formatter;
            input.SetTextWithoutNotify(SampleMultilineText);
            CreateNativeEditor();

            formatter.ResetCounts();
            formatter.MutateOnFormat = true;

            var keyboardSource = new FakeKeyboardSource();
            var keyboardController = new TextInputTouchKeyboardController(keyboardSource);
            input.shouldHideMobileInput = hideMobileInput;
            SetField("touchKeyboardController", keyboardController);
            Assert.That(keyboardController.Open(
                    new TextInputTouchKeyboardSettings(
                        new HybridInputKeyboardOptions(TouchScreenKeyboardType.Default, false, true, false, false),
                        0,
                        hideMobileInput),
                    SampleMultilineText,
                    new RangeInt(0, 0)),
                Is.True);
            Assert.That(keyboardSource.OpenCount, Is.EqualTo(1));

            var valueChangedCount = 0;
            var endEditCount = 0;
            input.onValueChanged.AddListener(_ => ++valueChangedCount);
            input.onEndEdit.AddListener(_ => ++endEditCount);

            SetField("paintDirty", false);
            input.SelectAll();

            Assert.That(formatter.FormatCalls, Is.Zero);
            Assert.That(input.Text, Is.EqualTo(SampleMultilineText));
            Assert.That(editor!.Text, Is.EqualTo(SampleMultilineText));
            Assert.That(valueChangedCount, Is.Zero);
            Assert.That(endEditCount, Is.Zero);
            Assert.That(keyboardSource.OpenCount, Is.EqualTo(1));
            Assert.That(keyboardSource.Keyboard.Selection, Is.EqualTo(new RangeInt(0, 7)));
            Assert.That(GetField<bool>("paintDirty"), Is.True);

            SetField("paintDirty", false);
            input.MoveCaretToEnd();

            Assert.That(formatter.FormatCalls, Is.Zero);
            Assert.That(input.Text, Is.EqualTo(SampleMultilineText));
            Assert.That(editor.Text, Is.EqualTo(SampleMultilineText));
            Assert.That(valueChangedCount, Is.Zero);
            Assert.That(endEditCount, Is.Zero);
            Assert.That(keyboardSource.OpenCount, Is.EqualTo(1));
            Assert.That(keyboardSource.Keyboard.Selection, Is.EqualTo(new RangeInt(7, 0)));
            Assert.That(GetField<bool>("paintDirty"), Is.True);
        }

        [Test]
        public void MoveCaretToEndScrollsViewportWithoutInvokingFormatterOrValueChanged()
        {
            var formatter = new SpyMutatingFormatter();
            input.lineMode = TextInputLineMode.SingleLine;
            input.inputFormatter = formatter;
            var longLine = new string('W', 120);
            input.SetTextWithoutNotify(longLine);
            CreateNativeEditor();
            editor!.SetViewport(new Vector2(80f, 40f));
            editor.MoveDocumentStart();
            Assert.That(editor.GetMetrics().ScrollX, Is.EqualTo(0f));

            formatter.ResetCounts();
            formatter.MutateOnFormat = true;
            var valueChangedCount = 0;
            var endEditCount = 0;
            input.onValueChanged.AddListener(_ => ++valueChangedCount);
            input.onEndEdit.AddListener(_ => ++endEditCount);

            SetField("paintDirty", false);
            input.MoveCaretToEnd();

            Assert.That(input.caretPosition, Is.EqualTo(longLine.Length));
            Assert.That(editor.GetMetrics().ScrollX, Is.GreaterThan(0f));
            Assert.That(formatter.FormatCalls, Is.Zero);
            Assert.That(input.Text, Is.EqualTo(longLine));
            Assert.That(valueChangedCount, Is.Zero);
            Assert.That(endEditCount, Is.Zero);
            Assert.That(GetField<bool>("paintDirty"), Is.True);
        }

        [Test]
        public void VisibleKeyboardSelectionSyncPreservesUnpolledInputAcrossCommandsAndSelectionToggle()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();

            // Same text: SelectAll, MoveCaretToEnd, and disabling selection sync selection to visible keyboard.
            input.SelectAll();
            Assert.That(runtime.Keyboard.Text, Is.EqualTo("a"));
            Assert.That(runtime.Keyboard.Selection, Is.EqualTo(new RangeInt(0, 1)));

            input.MoveCaretToEnd();
            Assert.That(runtime.Keyboard.Text, Is.EqualTo("a"));
            Assert.That(runtime.Keyboard.Selection, Is.EqualTo(new RangeInt(1, 0)));

            input.SelectAll();
            Assert.That(runtime.Keyboard.Selection, Is.EqualTo(new RangeInt(0, 1)));
            input.selectionEnabled = false;
            Assert.That(runtime.Keyboard.Selection, Is.EqualTo(new RangeInt(1, 0)));
            input.selectionEnabled = true;

            // Unpolled user input on visible keyboard must not be overwritten before Poll().
            runtime.Keyboard.Text = "ab";
            runtime.Keyboard.Selection = new RangeInt(2, 0);
            runtime.Keyboard.Status = TouchScreenKeyboard.Status.Visible;

            input.SelectAll();
            Assert.That(runtime.Keyboard.Text, Is.EqualTo("ab"));
            Assert.That(runtime.Keyboard.Selection, Is.EqualTo(new RangeInt(2, 0)));

            input.MoveCaretToEnd();
            Assert.That(runtime.Keyboard.Text, Is.EqualTo("ab"));
            Assert.That(runtime.Keyboard.Selection, Is.EqualTo(new RangeInt(2, 0)));

            input.selectionEnabled = false;
            Assert.That(runtime.Keyboard.Text, Is.EqualTo("ab"));
            Assert.That(runtime.Keyboard.Selection, Is.EqualTo(new RangeInt(2, 0)));
            input.selectionEnabled = true;

            Invoke("PollTouchKeyboardSession");
            Assert.That(input.Text, Is.EqualTo("ab"));
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.selectionStart, Is.EqualTo(2));
            Assert.That(input.selectionEnd, Is.EqualTo(2));
            Assert.That(input.caretPosition, Is.EqualTo(2));
            Assert.That(runtime.Keyboard.Text, Is.EqualTo("ab"));
            Assert.That(runtime.Keyboard.Selection, Is.EqualTo(new RangeInt(2, 0)));
        }

        [Test]
        public void VisibleKeyboardPollPreservesSelectionAppliedInOnValueChanged()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();

            var observed = new List<string>();
            var selectAllOnChange = true;
            input.onValueChanged.AddListener(value =>
            {
                observed.Add(value);
                if (selectAllOnChange)
                {
                    input.SelectAll();
                }
                else
                {
                    input.MoveCaretToEnd();
                }
            });

            // Listener calls SelectAll() during Poll: both editor and keyboard keep [0, 2).
            runtime.Keyboard.Text = "ab";
            runtime.Keyboard.Selection = new RangeInt(2, 0);
            runtime.Keyboard.Status = TouchScreenKeyboard.Status.Visible;
            Invoke("PollTouchKeyboardSession");

            Assert.That(observed, Is.EqualTo(new[] { "ab" }));
            Assert.That(input.Text, Is.EqualTo("ab"));
            Assert.That(input.hasSelection, Is.True);
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(2));
            Assert.That(input.caretPosition, Is.EqualTo(2));
            Assert.That(runtime.Keyboard.Text, Is.EqualTo("ab"));
            Assert.That(runtime.Keyboard.Selection, Is.EqualTo(new RangeInt(0, 2)));

            // Listener calls MoveCaretToEnd() when keyboard reported mid-string caret (1, 0): both stay at [3, 3).
            selectAllOnChange = false;
            runtime.Keyboard.Text = "axb";
            runtime.Keyboard.Selection = new RangeInt(1, 0);
            runtime.Keyboard.Status = TouchScreenKeyboard.Status.Visible;
            Invoke("PollTouchKeyboardSession");

            Assert.That(observed, Is.EqualTo(new[] { "ab", "axb" }));
            Assert.That(input.Text, Is.EqualTo("axb"));
            Assert.That(input.hasSelection, Is.False);
            Assert.That(input.selectionStart, Is.EqualTo(3));
            Assert.That(input.selectionEnd, Is.EqualTo(3));
            Assert.That(input.caretPosition, Is.EqualTo(3));
            Assert.That(runtime.Keyboard.Text, Is.EqualTo("axb"));
            Assert.That(runtime.Keyboard.Selection, Is.EqualTo(new RangeInt(3, 0)));
        }

        [Test]
        public void VisibleKeyboardFirstVisibleStatusCallbackPreservesSelectAllAndUnpolledNewText()
        {
            // Case 1: Same text "ab", caret at 2, first Visible status callback calls SelectAll().
            using (var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "ab"))
            {
                runtime.FocusAndAssertKeyboardOpened();
                var statuses = new List<TouchScreenKeyboard.Status>();
                input.onTouchScreenKeyboardStatusChanged.AddListener(status =>
                {
                    statuses.Add(status);
                    if (status == TouchScreenKeyboard.Status.Visible)
                    {
                        input.SelectAll();
                    }
                });

                runtime.Keyboard.Text = "ab";
                runtime.Keyboard.Selection = new RangeInt(2, 0);
                runtime.Keyboard.Status = TouchScreenKeyboard.Status.Visible;
                Invoke("PollTouchKeyboardSession");

                Assert.That(statuses, Is.EqualTo(new[] { TouchScreenKeyboard.Status.Visible }));
                Assert.That(input.Text, Is.EqualTo("ab"));
                Assert.That(input.hasSelection, Is.True);
                Assert.That(input.selectionStart, Is.EqualTo(0));
                Assert.That(input.selectionEnd, Is.EqualTo(2));
                Assert.That(input.caretPosition, Is.EqualTo(2));
                Assert.That(runtime.Keyboard.Text, Is.EqualTo("ab"));
                Assert.That(runtime.Keyboard.Selection, Is.EqualTo(new RangeInt(0, 2)));
            }

            // Case 2: Unpolled new text "abc" on first Visible status callback calling SelectAll() is still received.
            var secondOwner = new GameObject("Second Visible Input", typeof(RectTransform));
            secondOwner.SetActive(false);
            try
            {
                var secondInput = secondOwner.AddComponent<TextInput>();
                using var runtime = new RuntimeFocusFixture(secondOwner,
                    secondInput,
                    shouldHideMobileInput: false,
                    initialText: "ab");
                runtime.FocusAndAssertKeyboardOpened();

                var observedTextsInCallback = new List<string>();
                secondInput.onTouchScreenKeyboardStatusChanged.AddListener(status =>
                {
                    if (status == TouchScreenKeyboard.Status.Visible)
                    {
                        secondInput.SelectAll();
                        observedTextsInCallback.Add(runtime.Keyboard.Text);
                    }
                });

                runtime.Keyboard.Text = "abc";
                runtime.Keyboard.Selection = new RangeInt(3, 0);
                runtime.Keyboard.Status = TouchScreenKeyboard.Status.Visible;
                typeof(TextInput).GetMethod("PollTouchKeyboardSession", PrivateInstance)!.Invoke(secondInput, null);

                // P1 guard kept unpolled "abc" intact during the callback, and Poll committed it.
                Assert.That(observedTextsInCallback, Is.EqualTo(new[] { "abc" }));
                Assert.That(secondInput.Text, Is.EqualTo("abc"));
                Assert.That(runtime.Keyboard.Text, Is.EqualTo("abc"));
            }
            finally
            {
                Object.DestroyImmediate(secondOwner);
            }
        }

        [Test]
        public void HideCaretSuppressesOnlyCaretAcrossBlinkTypingAndRefocusAndRestoresBlink()
        {
            using var focus = new FocusTestScope(input);

            input.SetTextWithoutNotify("hello");
            CreateNativeEditor();
            focus.AttachAndFocus();

            Assert.That(input.isFocused, Is.True);
            Assert.That(input.hideCaret, Is.False);
            Assert.That(input.IsCaretDrawn, Is.True);

            // Hiding caret turns off caret drawing while preserving selection, typing, and focus.
            SetField("paintDirty", false);
            input.hideCaret = true;
            Assert.That(input.hideCaret, Is.True);
            Assert.That(input.IsCaretDrawn, Is.False);
            Assert.That(GetField<bool>("paintDirty"), Is.True);

            // Selection works while caret is hidden.
            input.SelectAll();
            Assert.That(input.hasSelection, Is.True);
            Assert.That(input.selectionStart, Is.EqualTo(0));
            Assert.That(input.selectionEnd, Is.EqualTo(5));
            Assert.That(input.IsCaretDrawn, Is.False);

            // Blink tick must not flash caret back on or dirty paint while hidden.
            SetField("paintDirty", false);
            SetField("nextBlinkTime", -10f);
            Invoke("UpdateCaretBlink");
            Assert.That(input.IsCaretDrawn, Is.False);
            Assert.That(GetField<bool>("paintDirty"), Is.False);

            // Typing still works and calls ResetBlink(), but caret stays hidden.
            ReadFrame(HybridInputEvent.CommittedText("!", 1d));
            Assert.That(input.Text, Is.EqualTo("!"));
            Assert.That(input.IsCaretDrawn, Is.False);

            // Blur and re-focus must not flash caret back on.
            focus.Blur();
            Assert.That(input.isFocused, Is.False);
            Assert.That(input.IsCaretDrawn, Is.False);

            focus.Refocus();
            Assert.That(input.isFocused, Is.True);
            Assert.That(input.IsCaretDrawn, Is.False);

            // Unhiding restores caret visibility immediately and resumes normal blinking.
            SetField("paintDirty", false);
            input.hideCaret = false;
            Assert.That(input.hideCaret, Is.False);
            Assert.That(input.IsCaretDrawn, Is.True);
            Assert.That(GetField<bool>("paintDirty"), Is.True);

            SetField("paintDirty", false);
            SetField("nextBlinkTime", -10f);
            Invoke("UpdateCaretBlink");
            Assert.That(input.IsCaretDrawn, Is.False);
            Assert.That(GetField<bool>("paintDirty"), Is.True);

            SetField("paintDirty", false);
            SetField("nextBlinkTime", -10f);
            Invoke("UpdateCaretBlink");
            Assert.That(input.IsCaretDrawn, Is.True);
            Assert.That(GetField<bool>("paintDirty"), Is.True);
        }

        [Test]
        public void HideCaretConfiguredBeforeInitializationStaysHiddenThroughFirstFocus()
        {
            using var focus = new FocusTestScope(input);

            Assert.DoesNotThrow(() => input.hideCaret = true);
            Assert.That(input.hideCaret, Is.True);
            Assert.That(input.IsCaretDrawn, Is.False);

            input.SetTextWithoutNotify("hello");
            CreateNativeEditor();
            focus.AttachAndFocus();

            Assert.That(input.isFocused, Is.True);
            Assert.That(input.IsCaretDrawn, Is.False);
        }

        [Test]
        public void ShouldHideSoftKeyboardKeepsFocusAndHonorsPerCallOverrideAndRuntimeToggle()
        {
            Assert.That(input.shouldHideSoftKeyboard, Is.False);
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a",
                configure: target => target.shouldHideSoftKeyboard = true);

            Assert.That(input.Focus(), Is.True);
            Assert.That(input.isFocused, Is.True);
            Assert.That(runtime.OpenCount, Is.Zero);
            Assert.That(runtime.KeyboardActive, Is.False);

            // Hardware keyboard and IME text still reach the focused input without an on-screen keyboard.
            input.MoveCaretToEnd();
            ReadFrame(HybridInputEvent.CommittedText("b", 1d));
            Assert.That(input.Text, Is.EqualTo("ab"));
            Assert.That(runtime.OpenCount, Is.Zero);

            // A single explicit request opens the keyboard without changing the property.
            Assert.That(input.Focus(true), Is.True);
            Assert.That(input.shouldHideSoftKeyboard, Is.True);
            Assert.That(runtime.OpenCount, Is.EqualTo(1));
            Assert.That(runtime.KeyboardActive, Is.True);

            // Turning the property on closes the open keyboard but keeps focus.
            input.shouldHideSoftKeyboard = false;
            Assert.That(runtime.OpenCount, Is.EqualTo(1));
            input.shouldHideSoftKeyboard = true;
            Assert.That(runtime.KeyboardActive, Is.False);
            Assert.That(input.isFocused, Is.True);

            // Turning it off while focused brings the keyboard back.
            input.shouldHideSoftKeyboard = false;
            Assert.That(runtime.KeyboardActive, Is.True);
            Assert.That(runtime.OpenCount, Is.EqualTo(2));

            // Focus(false) on an already focused input closes the keyboard and stays focused.
            Assert.That(input.Focus(false), Is.True);
            Assert.That(runtime.KeyboardActive, Is.False);
            Assert.That(input.isFocused, Is.True);
            Assert.That(input.shouldHideSoftKeyboard, Is.False);
        }

        [Test]
        public void FocusWithoutSoftKeyboardDoesNotLeakIntoNextFocus()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a",
                configure: target => target.interactable = false);
            input.interactable = true;

            Assert.That(input.Focus(false), Is.True);
            Assert.That(input.isFocused, Is.True);
            Assert.That(runtime.OpenCount, Is.Zero);

            input.Blur();
            Assert.That(input.isFocused, Is.False);

            Assert.That(input.Focus(), Is.True);
            Assert.That(runtime.OpenCount, Is.EqualTo(1));
        }

        [Test]
        public void EditKeyFilterCanPassNavigationKeysThroughWithoutMovingCaret()
        {
            input.lineMode = TextInputLineMode.MultiLine;
            input.SetTextWithoutNotify("ab\ncd");
            CreateNativeEditor();
            input.MoveCaretToEnd();
            Assert.That(input.caretPosition, Is.EqualTo(5));

            var seen = new List<TextInputEditKey>();
            var allow = false;
            input.editKeyFilter = key =>
            {
                seen.Add(key);
                return allow;
            };

            foreach (var key in new[] { KeyCode.LeftArrow, KeyCode.UpArrow, KeyCode.Home, KeyCode.PageUp })
            {
                ReadFrame(HybridInputEvent.KeyState(key, true, 1d));
            }

            Assert.That(seen, Is.EqualTo(new[]
            {
                TextInputEditKey.LeftArrow, TextInputEditKey.UpArrow, TextInputEditKey.Home, TextInputEditKey.PageUp
            }));
            Assert.That(input.caretPosition, Is.EqualTo(5));
            Assert.That(input.hasSelection, Is.False);

            allow = true;
            ReadFrame(HybridInputEvent.KeyState(KeyCode.LeftArrow, true, 2d));
            Assert.That(input.caretPosition, Is.EqualTo(4));
            ReadFrame(HybridInputEvent.KeyState(KeyCode.Home, true, 3d));
            Assert.That(input.caretPosition, Is.EqualTo(3));

            input.editKeyFilter = null;
            ReadFrame(HybridInputEvent.KeyState(KeyCode.RightArrow, true, 4d));
            Assert.That(input.caretPosition, Is.EqualTo(4));
        }

        [Test]
        public void EditKeyFilterCanSkipDeletionEnterAndShortcuts()
        {
            input.SetTextWithoutNotify("abc");
            CreateNativeEditor();
            input.MoveCaretToEnd();

            var seen = new List<TextInputEditKey>();
            input.editKeyFilter = key =>
            {
                seen.Add(key);
                return false;
            };

            var previousClipboard = GUIUtility.systemCopyBuffer;
            try
            {
                GUIUtility.systemCopyBuffer = "clip";
                ReadFrame(HybridInputEvent.KeyState(KeyCode.Backspace, true, 1d));
                ReadFrame(HybridInputEvent.KeyState(KeyCode.Delete, true, 1d));
                ReadControlFrame(KeyCode.A);
                ReadControlFrame(KeyCode.V);
                ReadControlFrame(KeyCode.Z);

                Assert.That(seen, Is.EqualTo(new[]
                {
                    TextInputEditKey.Backspace, TextInputEditKey.Delete,
                    TextInputEditKey.SelectAll, TextInputEditKey.Paste, TextInputEditKey.Undo
                }));
                Assert.That(input.Text, Is.EqualTo("abc"));
                Assert.That(input.hasSelection, Is.False);
                Assert.That(GUIUtility.systemCopyBuffer, Is.EqualTo("clip"));

                input.editKeyFilter = null;
                ReadFrame(HybridInputEvent.KeyState(KeyCode.Backspace, true, 2d));
                Assert.That(input.Text, Is.EqualTo("ab"));
            }
            finally
            {
                GUIUtility.systemCopyBuffer = previousClipboard;
            }
        }

        [Test]
        public void EditKeyFilterCanSkipSubmitOnEnter()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "abc");
            Assert.That(input.Focus(), Is.True);
            CreateNativeEditor();

            var submitted = new List<string>();
            input.onSubmit.AddListener(submitted.Add);
            var allow = false;
            input.editKeyFilter = key => key != TextInputEditKey.Enter || allow;

            ReadFrame(HybridInputEvent.KeyState(KeyCode.Return, true, 1d));
            Assert.That(submitted, Is.Empty);

            allow = true;
            ReadFrame(HybridInputEvent.KeyState(KeyCode.Return, true, 2d));
            Assert.That(submitted, Is.EqualTo(new[] { "abc" }));
        }

        [TestCase("\n")]
        [TestCase("\r")]
        public void EditKeyFilterRejectingEnterAlsoDropsCommittedLineBreakInSameFrame(string lineBreak)
        {
            input.lineMode = TextInputLineMode.MultiLine;
            input.SetTextWithoutNotify("ab");
            CreateNativeEditor();
            input.MoveCaretToEnd();
            var allowEnter = false;
            input.editKeyFilter = key => key != TextInputEditKey.Enter || allowEnter;

            ReadFrame(HybridInputEvent.CommittedText(lineBreak, 1d),
                HybridInputEvent.KeyState(KeyCode.Return, true, 1d));
            Assert.That(input.Text, Is.EqualTo("ab"));

            allowEnter = true;
            ReadFrame(HybridInputEvent.CommittedText(lineBreak, 2d),
                HybridInputEvent.KeyState(KeyCode.Return, true, 2d));
            Assert.That(input.Text, Is.EqualTo("ab\n"));
        }

        [Test]
        public void EditKeyFilterRejectedCutShortcutDoesNotFallThroughToDelete()
        {
            input.SetTextWithoutNotify("abc");
            CreateNativeEditor();
            input.SelectAll();
            var seen = new List<TextInputEditKey>();
            input.editKeyFilter = key =>
            {
                seen.Add(key);
                return key != TextInputEditKey.Cut;
            };

            var previousClipboard = GUIUtility.systemCopyBuffer;
            try
            {
                GUIUtility.systemCopyBuffer = "clip";
                Invoke("ReadKeyboardInput", new HybridInputFrame(1, 1d, "test", 1, 1,
                    new[] { HybridInputEvent.KeyState(KeyCode.Delete, true, 1d) }, new[] { KeyCode.LeftShift }));

                Assert.That(seen, Is.EqualTo(new[] { TextInputEditKey.Cut }));
                Assert.That(input.Text, Is.EqualTo("abc"));
                Assert.That(input.hasSelection, Is.True);
                Assert.That(GUIUtility.systemCopyBuffer, Is.EqualTo("clip"));
            }
            finally
            {
                GUIUtility.systemCopyBuffer = previousClipboard;
            }
        }

        [Test]
        public void EditKeyFilterTurningOffInteractableStopsTheKeyFromEditing()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "abc");
            Assert.That(input.Focus(), Is.True);
            CreateNativeEditor();
            input.MoveCaretToEnd();
            input.editKeyFilter = _ =>
            {
                input.interactable = false;
                return true;
            };

            ReadFrame(HybridInputEvent.KeyState(KeyCode.Backspace, true, 1d));

            Assert.That(input.Text, Is.EqualTo("abc"));
            Assert.That(input.isFocused, Is.False);
            Assert.That(runtime.KeyboardActive, Is.False);
        }

        [Test]
        public void FocusWithSoftKeyboardWhileVisibleKeyboardIsOpenKeepsUnpolledInput()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();
            runtime.Keyboard.Text = "ab";
            runtime.Keyboard.Selection = new RangeInt(2, 0);

            Assert.That(input.Focus(true), Is.True);
            Assert.That(runtime.OpenCount, Is.EqualTo(1));
            Assert.That(runtime.Keyboard.Text, Is.EqualTo("ab"));

            Invoke("PollTouchKeyboardSession");
            Assert.That(input.Text, Is.EqualTo("ab"));
        }

        [Test]
        public void ClosingSoftKeyboardKeepsTextTypedSinceLastPoll()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();

            runtime.Keyboard.Text = "ab";
            runtime.Keyboard.Selection = new RangeInt(2, 0);
            input.shouldHideSoftKeyboard = true;
            Assert.That(input.Text, Is.EqualTo("ab"));
            Assert.That(runtime.KeyboardActive, Is.False);
            Assert.That(input.isFocused, Is.True);

            input.shouldHideSoftKeyboard = false;
            Assert.That(runtime.KeyboardActive, Is.True);
            runtime.Keyboard.Text = "abc";
            runtime.Keyboard.Selection = new RangeInt(3, 0);
            Assert.That(input.Focus(false), Is.True);
            Assert.That(input.Text, Is.EqualTo("abc"));
            Assert.That(runtime.KeyboardActive, Is.False);
            Assert.That(input.isFocused, Is.True);
        }

        [Test]
        public void EditKeyFilterExceptionIsLoggedAndSkipsOnlyThatKey()
        {
            input.SetTextWithoutNotify("abc");
            CreateNativeEditor();
            input.MoveCaretToEnd();
            input.editKeyFilter = key =>
                key == TextInputEditKey.Backspace ? throw new InvalidOperationException("filter failed") : true;

            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("filter failed"));
            Assert.DoesNotThrow(() => ReadFrame(HybridInputEvent.KeyState(KeyCode.Backspace, true, 1d)));
            Assert.That(input.Text, Is.EqualTo("abc"));

            ReadFrame(HybridInputEvent.KeyState(KeyCode.LeftArrow, true, 2d));
            Assert.That(input.caretPosition, Is.EqualTo(2));
        }

        [Test]
        public void HeldDeleteDoesNotRepeatIntoSelectionAfterRejectedCut()
        {
            input.SetTextWithoutNotify("abc");
            CreateNativeEditor();
            input.SelectAll();
            input.editKeyFilter = key => key != TextInputEditKey.Cut;

            Invoke("ReadKeyboardInput", new HybridInputFrame(1, 1d, "test", 1, 1,
                new[] { HybridInputEvent.KeyState(KeyCode.Delete, true, 1d) }, new[] { KeyCode.LeftShift }));
            SetField("nextDeleteRepeatTime", 0.0001f);
            Invoke("ReadKeyboardInput", new HybridInputFrame(2, 2d, "test", 1, 1,
                Array.Empty<HybridInputEvent>(), new[] { KeyCode.LeftShift, KeyCode.Delete }));

            Assert.That(input.Text, Is.EqualTo("abc"));
            Assert.That(input.hasSelection, Is.True);
        }

        [Test]
        public void EditKeyFilterTurningOffInteractableOnEnterDropsSameFrameCommittedText()
        {
            input.SetTextWithoutNotify("abc");
            CreateNativeEditor();
            input.MoveCaretToEnd();
            input.editKeyFilter = key =>
            {
                if (key == TextInputEditKey.Enter)
                {
                    input.interactable = false;
                }

                return true;
            };

            ReadFrame(HybridInputEvent.CommittedText("x\r", 1d),
                HybridInputEvent.KeyState(KeyCode.Return, true, 1d));

            Assert.That(input.Text, Is.EqualTo("abc"));
        }

        [Test]
        public void RejectedCutSuppressesDeleteRepeatOnlyWhileShiftDeleteStaysHeld()
        {
            input.SetTextWithoutNotify("abc");
            CreateNativeEditor();
            input.editKeyFilter = key => key != TextInputEditKey.Cut;
            var deleteEvent = new[] { HybridInputEvent.KeyState(KeyCode.Delete, true, 1d) };
            var none = Array.Empty<HybridInputEvent>();

            // Ctrl+X rejected must not swallow a later, separate Delete press.
            input.SelectAll();
            Invoke("ReadKeyboardInput", new HybridInputFrame(1, 1d, "test", 1, 1,
                new[] { HybridInputEvent.KeyState(KeyCode.X, true, 1d) }, new[] { KeyCode.LeftControl }));
            Assert.That(input.Text, Is.EqualTo("abc"));
            Invoke("ReadKeyboardInput", new HybridInputFrame(2, 2d, "test", 1, 1, deleteEvent, Array.Empty<KeyCode>()));
            Assert.That(input.Text, Is.Empty);

            // Shift+Delete rejected, released, then a fresh Delete press edits normally.
            input.SetTextWithoutNotify("abc");
            input.SelectAll();
            Invoke("ReadKeyboardInput", new HybridInputFrame(3, 3d, "test", 1, 1, deleteEvent, new[] { KeyCode.LeftShift }));
            Assert.That(input.Text, Is.EqualTo("abc"));
            Invoke("ReadKeyboardInput", new HybridInputFrame(4, 4d, "test", 1, 1, none, Array.Empty<KeyCode>()));
            Invoke("ReadKeyboardInput", new HybridInputFrame(5, 5d, "test", 1, 1, deleteEvent, Array.Empty<KeyCode>()));
            Assert.That(input.Text, Is.Empty);
        }

        [Test]
        public void ClosingSoftKeyboardFromValidatorDoesNotRepollOrRecurse()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();
            var validatorCalls = 0;
            input.onValidateEdit = context =>
            {
                ++validatorCalls;
                input.Focus(false);
                return TextInputEditResult.Accept();
            };

            runtime.Keyboard.Text = "ab";
            runtime.Keyboard.Selection = new RangeInt(2, 0);
            runtime.Keyboard.Status = TouchScreenKeyboard.Status.Visible;
            Invoke("PollTouchKeyboardSession");

            Assert.That(validatorCalls, Is.EqualTo(1));
            Assert.That(input.Text, Is.EqualTo("ab"));
            Assert.That(runtime.KeyboardActive, Is.False);
            Assert.That(input.isFocused, Is.True);
        }

        [Test]
        public void ClosingSoftKeyboardKeepsSessionRecreatedByValidator()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();
            input.onValidateEdit = context =>
            {
                input.shouldHideMobileInput = true;
                return TextInputEditResult.Accept();
            };

            runtime.Keyboard.Text = "ab";
            runtime.Keyboard.Selection = new RangeInt(2, 0);
            runtime.Keyboard.Status = TouchScreenKeyboard.Status.Visible;
            var openedBefore = runtime.OpenCount;
            Assert.That(input.Focus(false), Is.True);

            Assert.That(runtime.OpenCount, Is.GreaterThan(openedBefore));
            Assert.That(runtime.KeyboardActive, Is.True);
        }

        [TestCase(KeyCode.Return)]
        [TestCase(KeyCode.KeypadEnter)]
        public void EditKeyFilterRejectingEnterAlsoBlocksHeldKeyRepeatLineBreaks(KeyCode enter)
        {
            input.lineMode = TextInputLineMode.MultiLine;
            input.SetTextWithoutNotify("ab");
            CreateNativeEditor();
            input.MoveCaretToEnd();
            var calls = 0;
            var allowEnter = false;
            input.editKeyFilter = key =>
            {
                if (key == TextInputEditKey.Enter)
                {
                    ++calls;
                    return allowEnter;
                }

                return true;
            };

            // Initial press, then OS key repeat: only committed line breaks while the key stays held.
            Invoke("ReadKeyboardInput", new HybridInputFrame(1, 1d, "test", 1, 1,
                new[] { HybridInputEvent.CommittedText("\r", 1d), HybridInputEvent.KeyState(enter, true, 1d) },
                new[] { enter }));
            for (var frame = 2; frame <= 4; ++frame)
            {
                Invoke("ReadKeyboardInput", new HybridInputFrame(frame, frame, "test", 1, 1,
                    new[] { HybridInputEvent.CommittedText("\r", frame) }, new[] { enter }));
            }

            Assert.That(input.Text, Is.EqualTo("ab"));
            Assert.That(calls, Is.EqualTo(4));

            // Release, then a fresh press is decided again.
            Invoke("ReadKeyboardInput", new HybridInputFrame(5, 5d, "test", 1, 1,
                Array.Empty<HybridInputEvent>(), Array.Empty<KeyCode>()));
            allowEnter = true;
            Invoke("ReadKeyboardInput", new HybridInputFrame(6, 6d, "test", 1, 1,
                new[] { HybridInputEvent.CommittedText("\r", 6d), HybridInputEvent.KeyState(enter, true, 6d) },
                new[] { enter }));
            Assert.That(input.Text, Is.EqualTo("ab\n"));
        }

        [Test]
        public void HeldEnterWithoutLineBreakDoesNotConsultFilterOrTouchUnrelatedText()
        {
            input.lineMode = TextInputLineMode.MultiLine;
            input.SetTextWithoutNotify("ab");
            CreateNativeEditor();
            input.MoveCaretToEnd();
            var calls = 0;
            input.editKeyFilter = _ =>
            {
                ++calls;
                return false;
            };

            Invoke("ReadKeyboardInput", new HybridInputFrame(1, 1d, "test", 1, 1,
                new[] { HybridInputEvent.CommittedText("c", 1d) }, new[] { KeyCode.Return }));

            Assert.That(input.Text, Is.EqualTo("abc"));
            Assert.That(calls, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CallbackReopeningSoftKeyboardDuringPollCancelsThePendingClose(bool useFocus)
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();
            input.onValueChanged.AddListener(_ =>
            {
                if (useFocus)
                {
                    input.Focus(false);
                    input.Focus(true);
                }
                else
                {
                    input.shouldHideSoftKeyboard = true;
                    input.shouldHideSoftKeyboard = false;
                }
            });

            runtime.Keyboard.Text = "ab";
            runtime.Keyboard.Selection = new RangeInt(2, 0);
            runtime.Keyboard.Status = TouchScreenKeyboard.Status.Visible;
            Invoke("PollTouchKeyboardSession");

            Assert.That(input.Text, Is.EqualTo("ab"));
            Assert.That(runtime.KeyboardActive, Is.True);
            Assert.That(input.isFocused, Is.True);
        }

        [Test]
        public void CallbackReopeningSoftKeyboardDuringClosePollKeepsItOpen()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();
            input.onValueChanged.AddListener(_ => input.shouldHideSoftKeyboard = false);

            runtime.Keyboard.Text = "ab";
            runtime.Keyboard.Selection = new RangeInt(2, 0);
            runtime.Keyboard.Status = TouchScreenKeyboard.Status.Visible;
            input.shouldHideSoftKeyboard = true;

            Assert.That(input.Text, Is.EqualTo("ab"));
            Assert.That(input.shouldHideSoftKeyboard, Is.False);
            Assert.That(runtime.KeyboardActive, Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FocusFromAnotherInputsOnSubmitKeepsTheSoftKeyboardChoice(bool openSoftKeyboard)
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();

            var otherOwner = new GameObject("Other input", typeof(RectTransform));
            otherOwner.SetActive(false);
            try
            {
                var other = otherOwner.AddComponent<TextInput>();
                var otherSource = new FakeKeyboardSource();
                typeof(TextInput).GetField("touchKeyboardController", PrivateInstance)!
                    .SetValue(other, new TextInputTouchKeyboardController(otherSource));
                other.shouldHideMobileInput = false;
                other.shouldHideSoftKeyboard = openSoftKeyboard;
                otherOwner.SetActive(true);

                input.onSubmit.AddListener(_ => other.Focus(openSoftKeyboard));
                input.Submit();

                Assert.That(other.isFocused, Is.True);
                Assert.That(otherSource.OpenCount, Is.EqualTo(openSoftKeyboard ? 1 : 0));
            }
            finally
            {
                Object.DestroyImmediate(otherOwner);
            }
        }

        [Test]
        public void InspectorEditsApplyToALiveInputOnlyWhilePlaying()
        {
            // Edit Mode (not playing): OnValidate must leave focus and keyboard alone.
            // Play Mode behavior is covered by the PlayMode tests.
            var playing = Application.isPlaying;
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();
            var onValidate = typeof(TextInput).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(onValidate, Is.Not.Null, "OnValidate only exists in the Editor build");

            SetField("m_shouldHideSoftKeyboard", true);
            runtime.Keyboard.Text = "ab";
            runtime.Keyboard.Selection = new RangeInt(2, 0);
            onValidate!.Invoke(input, null);
            Assert.That(runtime.KeyboardActive, Is.EqualTo(!playing));
            Assert.That(input.isFocused, Is.True);
            if (playing)
            {
                // Pending keyboard text is taken before the keyboard is closed.
                Assert.That(input.Text, Is.EqualTo("ab"));
            }

            SetField("m_shouldHideSoftKeyboard", false);
            onValidate.Invoke(input, null);
            Assert.That(runtime.KeyboardActive, Is.True);

            // Focus(false) closes the keyboard; an unrelated Inspector edit must not reopen it.
            Assert.That(input.Focus(false), Is.True);
            Assert.That(runtime.KeyboardActive, Is.False);
            onValidate.Invoke(input, null);
            Assert.That(runtime.KeyboardActive, Is.False);

            SetField("m_interactable", false);
            onValidate.Invoke(input, null);
            Assert.That(input.isFocused, Is.EqualTo(!playing));
            Assert.That(runtime.KeyboardActive, Is.False);
        }

        private static bool? SoftKeyboardOverrideOf(TextInput target)
        {
            return (bool?)typeof(TextInput).GetField("softKeyboardOverride", PrivateInstance)!.GetValue(target);
        }

        private static bool HasPendingFocus(TextInput target)
        {
            var registration = typeof(TextInput).GetField("inputRegistration", PrivateInstance)!.GetValue(target);
            return registration != null &&
                   (bool)registration.GetType().GetProperty("IsFocusPending",
                       BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(registration)!;
        }

        private TextInput CreateSecondInput(string name, bool shouldHideSoftKeyboard, out FakeKeyboardSource source)
        {
            var extra = new GameObject(name, typeof(RectTransform));
            extra.SetActive(false);
            extraOwners.Add(extra);
            var created = extra.AddComponent<TextInput>();
            source = new FakeKeyboardSource();
            typeof(TextInput).GetField("touchKeyboardController", PrivateInstance)!
                .SetValue(created, new TextInputTouchKeyboardController(source));
            created.shouldHideMobileInput = false;
            created.shouldHideSoftKeyboard = shouldHideSoftKeyboard;
            extra.SetActive(true);
            return created;
        }

        [Test]
        public void QueuedFocusCancelledByBlurDoesNotLeakItsSoftKeyboardChoice()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();
            var other = CreateSecondInput("Queued then blurred", false, out var otherSource);
            input.onSubmit.AddListener(_ =>
            {
                other.Focus(false);
                other.Blur();
            });

            input.Submit();

            // The queued request is withdrawn, so the input never gains focus later, and the
            // one-shot keyboard choice is gone.
            Assert.That(HasPendingFocus(other), Is.False);
            Assert.That(other.isFocused, Is.False);
            Assert.That(SoftKeyboardOverrideOf(other), Is.Null);
            Assert.That(otherSource.OpenCount, Is.Zero);
        }

        [Test]
        public void QueuedFocusCancelledByInteractableOffDoesNotLeakItsSoftKeyboardChoice()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();
            var other = CreateSecondInput("Queued then not interactable", true, out var otherSource);
            input.onSubmit.AddListener(_ =>
            {
                other.Focus(true);
                other.interactable = false;
            });

            input.Submit();

            Assert.That(HasPendingFocus(other), Is.False);
            Assert.That(other.isFocused, Is.False);
            Assert.That(SoftKeyboardOverrideOf(other), Is.Null);
            Assert.That(otherSource.OpenCount, Is.Zero);
        }

        [Test]
        public void QueuedFocusSupersededByAnotherInputDoesNotLeakItsSoftKeyboardChoice()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();
            var other = CreateSecondInput("Superseded", false, out var otherSource);
            var third = CreateSecondInput("Superseding", false, out _);
            input.onSubmit.AddListener(_ =>
            {
                other.Focus(false);
                third.Focus();
            });

            input.Submit();
            Assert.That(other.isFocused, Is.False);
            Assert.That(otherSource.OpenCount, Is.Zero);

            // Once its request is gone the choice is dropped, so a later click is not affected.
            typeof(TextInput).GetMethod("Update", PrivateInstance)!.Invoke(other, null);
            Assert.That(HasPendingFocus(other), Is.False);
            Assert.That(SoftKeyboardOverrideOf(other), Is.Null);
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void SelfRefocusInOnSubmitAppliesSoftKeyboardChoiceToTheNewSession(bool openSoftKeyboard,
            bool viaOtherFocus)
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a",
                configure: target => target.shouldHideSoftKeyboard = openSoftKeyboard);
            Assert.That(input.Focus(), Is.True);
            var initialOpens = openSoftKeyboard ? 0 : 1;
            Assert.That(runtime.OpenCount, Is.EqualTo(initialOpens));
            var other = viaOtherFocus ? CreateSecondInput("Other submit target", false, out _) : null;

            var pendingInsideSubmit = false;
            var openCountInsideSubmit = -1;
            var submitted = false;
            input.onSubmit.AddListener(_ =>
            {
                if (submitted)
                {
                    return;
                }
                submitted = true;
                if (other != null)
                {
                    other.Focus();
                }
                else
                {
                    input.Blur();
                }

                Assert.That(input.Focus(openSoftKeyboard), Is.True);
                pendingInsideSubmit = HasPendingFocus(input);
                openCountInsideSubmit = runtime.OpenCount;
            });

            input.Submit();

            Assert.That(pendingInsideSubmit, Is.True);
            Assert.That(openCountInsideSubmit, Is.EqualTo(initialOpens),
                "The override must wait for the new session instead of flashing or acting on the closing one.");
            Assert.That(input.isFocused, Is.True);
            Assert.That(runtime.KeyboardActive, Is.EqualTo(openSoftKeyboard));
            Assert.That(runtime.OpenCount, Is.EqualTo(1));
            Assert.That(SoftKeyboardOverrideOf(input), Is.Null);
        }

        [Test]
        public void SelfRefocusSupersededInOnSubmitDropsOverrideOnFocusLost()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();
            var other = CreateSecondInput("Winning target", false, out _);

            input.onSubmit.AddListener(_ =>
            {
                input.Blur();
                input.Focus(false);
                other.Focus();
            });

            input.Submit();

            Assert.That(other.isFocused, Is.True);
            Assert.That(input.isFocused, Is.False);
            Assert.That(HasPendingFocus(input), Is.False);
            Assert.That(SoftKeyboardOverrideOf(input), Is.Null);
        }

        [Test]
        public void RefocusWithSoftKeyboardChoiceInsideOnEndEditSurvivesFocusLost()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();
            var submitted = false;
            input.onSubmit.AddListener(_ =>
            {
                if (submitted)
                {
                    return;
                }
                submitted = true;
                input.Blur();
            });
            var refocused = false;
            input.onEndEdit.AddListener(_ =>
            {
                if (refocused)
                {
                    return;
                }
                refocused = true;
                input.Focus(false);
            });

            input.Submit();

            Assert.That(input.isFocused, Is.True);
            Assert.That(runtime.KeyboardActive, Is.False);
            Assert.That(runtime.OpenCount, Is.EqualTo(1));
            Assert.That(SoftKeyboardOverrideOf(input), Is.Null);
        }

        [Test]
        public void RefusedFocusDoesNotLeakItsSoftKeyboardChoice()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            var other = CreateSecondInput("Refused", false, out var otherSource);
            other.interactable = false;

            Assert.That(other.Focus(false), Is.False);
            other.interactable = true;

            Assert.That(other.Focus(), Is.True);
            Assert.That(otherSource.OpenCount, Is.EqualTo(1));
        }

        [TestCase(KeyCode.Return)]
        [TestCase(KeyCode.KeypadEnter)]
        public void EditKeyFilterRejectingEnterAlsoBlocksTheReleaseFrameRepeatAndRedecidesOnNextPress(KeyCode enter)
        {
            input.lineMode = TextInputLineMode.MultiLine;
            input.SetTextWithoutNotify("ab");
            CreateNativeEditor();
            input.MoveCaretToEnd();
            var allowEnter = false;
            var calls = 0;
            input.editKeyFilter = key =>
            {
                if (key == TextInputEditKey.Enter)
                {
                    ++calls;
                    return allowEnter;
                }

                return true;
            };

            Invoke("ReadKeyboardInput", new HybridInputFrame(1, 1d, "test", 1, 1,
                new[] { HybridInputEvent.CommittedText("\r", 1d), HybridInputEvent.KeyState(enter, true, 1d) },
                new[] { enter }));
            // The frame that releases the key can still carry the last repeated line break.
            Invoke("ReadKeyboardInput", new HybridInputFrame(2, 2d, "test", 1, 1,
                new[] { HybridInputEvent.CommittedText("\r", 2d), HybridInputEvent.KeyState(enter, false, 2d) },
                Array.Empty<KeyCode>()));
            Assert.That(input.Text, Is.EqualTo("ab"));
            Assert.That(calls, Is.EqualTo(2));

            allowEnter = true;
            Invoke("ReadKeyboardInput", new HybridInputFrame(3, 3d, "test", 1, 1,
                new[] { HybridInputEvent.CommittedText("\r", 3d), HybridInputEvent.KeyState(enter, true, 3d) },
                new[] { enter }));
            Assert.That(input.Text, Is.EqualTo("ab\n"));
        }

        [Test]
        public void FocusFalseThenFocusTrueInsidePollCallbackKeepsTextAndTheSameSession()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();
            input.onValueChanged.AddListener(_ =>
            {
                input.Focus(false);
                input.Focus(true);
            });

            runtime.Keyboard.Text = "ab";
            runtime.Keyboard.Selection = new RangeInt(2, 0);
            runtime.Keyboard.Status = TouchScreenKeyboard.Status.Visible;
            Invoke("PollTouchKeyboardSession");

            Assert.That(input.Text, Is.EqualTo("ab"));
            Assert.That(runtime.KeyboardActive, Is.True);
            Assert.That(runtime.OpenCount, Is.EqualTo(1));
        }

        [Test]
        public void FocusTrueInsidePreClosePollCancelsTheRequestedFocusFalseClose()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();
            input.onValueChanged.AddListener(_ => input.Focus(true));

            runtime.Keyboard.Text = "ab";
            runtime.Keyboard.Selection = new RangeInt(2, 0);
            runtime.Keyboard.Status = TouchScreenKeyboard.Status.Visible;
            Assert.That(input.Focus(false), Is.True);

            Assert.That(input.Text, Is.EqualTo("ab"));
            Assert.That(runtime.KeyboardActive, Is.True);
            Assert.That(runtime.OpenCount, Is.EqualTo(1));
        }

        [Test]
        public void ThrowingPollCallbackStillClosesTheRequestedSessionAndLeaksNoPendingClose()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();
            input.onValidateEdit = _ => throw new InvalidOperationException("validator failed");

            runtime.Keyboard.Text = "ab";
            runtime.Keyboard.Selection = new RangeInt(2, 0);
            runtime.Keyboard.Status = TouchScreenKeyboard.Status.Visible;
            Assert.Throws<InvalidOperationException>(() => input.shouldHideSoftKeyboard = true);
            Assert.That(runtime.KeyboardActive, Is.False);

            // A new session opened afterwards must not be closed by a leftover request.
            input.onValidateEdit = null;
            input.shouldHideSoftKeyboard = false;
            Assert.That(runtime.KeyboardActive, Is.True);
            Invoke("PollTouchKeyboardSession");
            Assert.That(runtime.KeyboardActive, Is.True);
            Assert.That(runtime.OpenCount, Is.EqualTo(2));
        }

        [Test]
        public void PollFailureKeepsItsOriginalExceptionWhenTheRequestedCloseAlsoFails()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a");
            runtime.FocusAndAssertKeyboardOpened();
            input.onValidateEdit = _ => throw new InvalidOperationException("validator failed");
            runtime.Keyboard.ThrowOnDeactivate = true;

            runtime.Keyboard.Text = "ab";
            runtime.Keyboard.Selection = new RangeInt(2, 0);
            runtime.Keyboard.Status = TouchScreenKeyboard.Status.Visible;
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("close failed"));
            var failure = Assert.Throws<InvalidOperationException>(() => input.shouldHideSoftKeyboard = true);

            Assert.That(failure!.Message, Is.EqualTo("validator failed"));
            Assert.That(runtime.KeyboardActive, Is.False);

            // Nothing is left pending: the next session opens and stays open.
            input.onValidateEdit = null;
            input.shouldHideSoftKeyboard = false;
            Invoke("PollTouchKeyboardSession");
            Assert.That(runtime.KeyboardActive, Is.True);
        }

        [Test]
        public void EditKeyFilterIsNotConsultedWhileComposing()
        {
            input.SetTextWithoutNotify("ab");
            CreateNativeEditor();
            input.MoveCaretToEnd();
            var calls = 0;
            input.editKeyFilter = _ =>
            {
                ++calls;
                return false;
            };

            ReadFrame(HybridInputEvent.Composition("\u304b", 1d),
                HybridInputEvent.KeyState(KeyCode.LeftArrow, true, 1d));

            Assert.That(input.isComposing, Is.True);
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public void NonInteractableKeepsTextButBlocksFocusSelectionAndPointerEditing()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "hello");
            runtime.FocusAndAssertKeyboardOpened();
            Assert.That(input.interactable, Is.True);
            Assert.That(input.isFocused, Is.True);

            input.interactable = false;

            Assert.That(input.enabled, Is.True);
            Assert.That(input.Text, Is.EqualTo("hello"));
            Assert.That(input.isFocused, Is.False);
            Assert.That(runtime.KeyboardActive, Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.Not.SameAs(owner));

            Assert.That(input.Focus(), Is.False);
            Assert.That(input.Focus(true), Is.False);
            Assert.That(input.isFocused, Is.False);
            input.SelectAll();
            Assert.That(input.hasSelection, Is.False);

            var pointer = new PointerEventData(EventSystem.current) { clickCount = 2 };
            input.OnPointerDown(pointer);
            input.OnPointerClick(pointer);
            input.OnBeginDrag(pointer);
            input.OnDrag(pointer);
            input.OnSelect(new BaseEventData(EventSystem.current));
            Assert.That(input.isFocused, Is.False);
            Assert.That(runtime.OpenCount, Is.EqualTo(1));

            input.interactable = true;
            Assert.That(input.Focus(), Is.True);
            Assert.That(input.isFocused, Is.True);
            Assert.That(runtime.OpenCount, Is.EqualTo(2));
        }

        [Test]
        public void NonInteractableConfiguredBeforeFocusKeepsInputUnfocusable()
        {
            using var runtime = new RuntimeFocusFixture(owner, input, shouldHideMobileInput: false, initialText: "a",
                configure: target => target.interactable = false);

            Assert.That(input.interactable, Is.False);
            Assert.That(input.Focus(), Is.False);
            Assert.That(input.isFocused, Is.False);
            Assert.That(runtime.OpenCount, Is.Zero);
            Assert.That(input.Text, Is.EqualTo("a"));
        }

        private void CreateNativeEditor()
        {
            SetField("rectTransformCache", owner.GetComponent<RectTransform>());
            Invoke("RecreateEditableText");
            editor = (EditableText)typeof(TextInput).GetField("editableText", PrivateInstance)!.GetValue(input)!;
        }

        private void ReadFrame(params HybridInputEvent[] events)
        {
            Invoke("ReadKeyboardInput", new HybridInputFrame(1, 1d, "test", 1, 1, events, Array.Empty<KeyCode>()));
        }

        private void ReadControlFrame(KeyCode key)
        {
            Invoke("ReadKeyboardInput", new HybridInputFrame(1, 1d, "test", 1, 1,
                new[] { HybridInputEvent.KeyState(key, true, 1d) }, new[] { KeyCode.LeftControl }));
        }

        private void SetField(string name, object? value)
        {
            typeof(TextInput).GetField(name, PrivateInstance)!.SetValue(input, value);
        }

        private T GetField<T>(string name)
        {
            return (T)typeof(TextInput).GetField(name, PrivateInstance)!.GetValue(input)!;
        }

        private void Invoke(string name, params object[] arguments)
        {
            typeof(TextInput).GetMethod(name, PrivateInstance)!.Invoke(input, arguments);
        }

        private sealed class SpyMutatingFormatter : TextInputFormatter
        {
            public int FormatCalls { get; private set; }
            public bool MutateOnFormat { get; set; }

            public void ResetCounts()
            {
                FormatCalls = 0;
            }

            public override string Format(string text, int caret, out int newCaret)
            {
                ++FormatCalls;
                if (!MutateOnFormat)
                {
                    newCaret = caret;
                    return text;
                }

                newCaret = text.Length + 1;
                return text + "!";
            }
        }

        private sealed class FakeKeyboardSource : ITextInputTouchKeyboardSource
        {
            public bool IsSupported => true;
            public bool IsInPlaceEditingAllowed => false;
            public bool TouchSupported => true;
            public RuntimePlatform Platform => RuntimePlatform.IPhonePlayer;
            public bool HideInput { get; set; }
            public int OpenCount { get; private set; }
            public FakeKeyboardHandle Keyboard { get; private set; } = null!;

            public ITextInputTouchKeyboardHandle Open(string text,
                TouchScreenKeyboardType keyboardType,
                bool autocorrection,
                bool multiline,
                bool secure,
                bool alert,
                string textPlaceholder,
                int characterLimit)
            {
                ++OpenCount;
                Keyboard = new FakeKeyboardHandle(text, characterLimit);
                return Keyboard;
            }
        }

        private sealed class FakeKeyboardHandle : ITextInputTouchKeyboardHandle
        {
            internal FakeKeyboardHandle(string text, int characterLimit)
            {
                Text = text;
                CharacterLimit = characterLimit;
            }

            public TouchScreenKeyboard? Keyboard => null;
            public string Text { get; set; }
            public bool ThrowOnDeactivate { get; set; }
            private bool active = true;

            public bool Active
            {
                get => active;
                set
                {
                    if (!value && ThrowOnDeactivate)
                    {
                        throw new InvalidOperationException("close failed");
                    }

                    active = value;
                }
            }

            public TouchScreenKeyboard.Status Status { get; set; } = TouchScreenKeyboard.Status.Visible;
            public int CharacterLimit { get; set; }
            public bool CanGetSelection => true;
            public bool CanSetSelection => true;
            public RangeInt Selection { get; set; }
        }

        private sealed class FocusTestScope : IDisposable
        {
            private readonly TextInput target;
            private readonly GameObject selectedOwner;
            private readonly EventSystemScope eventSystem;
            private readonly HybridInputDispatcher.HybridInputSinkRegistration registration;

            internal FocusTestScope(TextInput target)
            {
                this.target = target;
                selectedOwner = new GameObject("Selected Focus Owner");
                eventSystem = new EventSystemScope(selectedOwner);
                var dispatcher = new HybridInputDispatcher();
                dispatcher.RegisterProvider(new FakeInputProvider());
                dispatcher.RefreshEnvironment(new HybridInputEnvironment(null, 1, applicationFocused: true));
                registration = dispatcher.RegisterSink(new StubFocusSink(selectedOwner));
            }

            internal void AttachAndFocus()
            {
                Assert.That(registration.AcquireFocus(), Is.True);
                typeof(TextInput).GetField("inputRegistration", PrivateInstance)!.SetValue(target, registration);
                typeof(TextInput).GetMethod("OnDispatcherFocusGained", PrivateInstance)!.Invoke(target, null);
            }

            internal void Blur()
            {
                registration.ReleaseFocus();
                typeof(TextInput).GetMethod("ResetLocalInputState", PrivateInstance)!
                    .Invoke(target, new object[] { true });
            }

            internal void Refocus()
            {
                Assert.That(registration.AcquireFocus(), Is.True);
                typeof(TextInput).GetMethod("OnDispatcherFocusGained", PrivateInstance)!.Invoke(target, null);
            }

            public void Dispose()
            {
                typeof(TextInput).GetField("inputRegistration", PrivateInstance)!.SetValue(target, null);
                registration.Dispose();
                eventSystem.Dispose();
                Object.DestroyImmediate(selectedOwner);
            }
        }

        private sealed class RuntimeFocusFixture : IDisposable
        {
            private readonly GameObject owner;
            private readonly TextInput input;
            private readonly EventSystemScope eventSystem;
            private readonly IDisposable providerRegistration;
            private readonly FakeKeyboardSource keyboardSource;
            private bool disposed;

            internal RuntimeFocusFixture(GameObject owner,
                TextInput input,
                bool shouldHideMobileInput,
                string initialText,
                Action<TextInput>? configure = null)
            {
                this.owner = owner;
                this.input = input;
                HybridInputRuntime.ResetState();
                HybridInputRuntime.SetApplicationFocusOverrideForTests(true);
                eventSystem = new EventSystemScope(owner);
                providerRegistration = HybridInputRuntime.RegisterProvider(new FakeInputProvider());
                var dispatcher = (HybridInputDispatcher)typeof(HybridInputRuntime)
                    .GetField("Dispatcher", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
                dispatcher.RefreshEnvironment(new HybridInputEnvironment(null, 1, applicationFocused: true));

                keyboardSource = new FakeKeyboardSource();
                input.shouldHideMobileInput = shouldHideMobileInput;
                typeof(TextInput).GetField("touchKeyboardController", PrivateInstance)!
                    .SetValue(input, new TextInputTouchKeyboardController(keyboardSource));
                input.SetTextWithoutNotify(initialText);
                configure?.Invoke(input);
                owner.SetActive(true);
            }

            internal FakeKeyboardHandle Keyboard => keyboardSource.Keyboard;

            internal int OpenCount => keyboardSource.OpenCount;

            internal bool KeyboardActive => ((TextInputTouchKeyboardController)typeof(TextInput)
                .GetField("touchKeyboardController", PrivateInstance)!.GetValue(input)!).IsActive;

            internal void FocusAndAssertKeyboardOpened()
            {
                Assert.That(input.Focus(), Is.True);
                Assert.That(keyboardSource.OpenCount, Is.EqualTo(1));
            }

            public void Dispose()
            {
                if (disposed)
                {
                    return;
                }

                disposed = true;
                input.Blur();
                owner.SetActive(false);
                providerRegistration.Dispose();
                eventSystem.Dispose();
                HybridInputRuntime.ResetState();
            }
        }

        private sealed class FakeInputProvider : IHybridInputProvider, IHybridInputFocusSessionProvider,
            IHybridInputKeyboardProvider
        {
            public string Id => "editing-api-test";
            public int Priority => 10;
            public HybridInputProviderKind Kind => HybridInputProviderKind.Custom;
            public HybridInputCapabilities Capabilities =>
                HybridInputCapabilities.KeyState |
                HybridInputCapabilities.CommittedText |
                HybridInputCapabilities.Composition |
                HybridInputCapabilities.ImeControl;
            public HybridScrollCapability ScrollCapability => HybridScrollCapability.Unsupported;

            public HybridInputProviderMatch Match(HybridInputEnvironment environment) =>
                HybridInputProviderMatch.Exact;
            public void Start(IHybridInputEventSink sink) { }
            public void Stop() { }
            public void Collect(HybridInputCollectContext context) { }
            public void BeginFocusSession(IHybridInputEventSink sessionSink) { }
            public void EndFocusSession() { }
            public void SetImeEnabled(bool enabled) { }
            public void SetImeCursorPosition(Vector2 screenPosition) { }
            public void SetKeyboardOptions(HybridInputKeyboardOptions options) { }
        }

        private sealed class StubFocusSink : IHybridInputLifecycleSink
        {
            private readonly GameObject owner;

            internal StubFocusSink(GameObject owner)
            {
                this.owner = owner;
            }

            public GameObject Owner => owner;
            public bool IsActiveAndEnabled => true;
            public bool CanConsumeInputNow => true;
            public string CommittedText => string.Empty;
            public void OnInputFrame(HybridInputFrame frame) { }
            public void OnInputReset(HybridInputResetReason reason) { }
            public void OnFocusGained() { }
            public void OnEndEdit(string finalText) { }
            public void OnFocusLost() { }
            public void OnValueChanged(string value) { }
        }

        private sealed class EventSystemScope : IDisposable
        {
            private readonly GameObject eventSystemObject;
            private readonly EventSystem eventSystem;
            private readonly GameObject? previousSelected;
            private readonly bool ownsEventSystem;
            private readonly bool manuallyEnabled;
            private readonly bool previousActive;
            private readonly bool previousEnabled;

            internal EventSystemScope(GameObject selectedOwner)
            {
                var current = EventSystem.current;
                if (current != null)
                {
                    eventSystem = current;
                    eventSystemObject = current.gameObject;
                    previousSelected = current.currentSelectedGameObject;
                    previousActive = eventSystemObject.activeSelf;
                    previousEnabled = current.enabled;
                    if (!eventSystemObject.activeSelf)
                    {
                        eventSystemObject.SetActive(true);
                    }
                    if (!current.enabled)
                    {
                        current.enabled = true;
                    }
                }
                else
                {
                    ownsEventSystem = true;
                    eventSystemObject = new GameObject("EditingApi EventSystem");
                    eventSystem = eventSystemObject.AddComponent<EventSystem>();
                    if (EventSystem.current == null)
                    {
                        InvokeLifecycle(eventSystem, "OnEnable");
                        manuallyEnabled = true;
                    }
                    previousActive = true;
                    previousEnabled = true;
                }

                EventSystem.current!.SetSelectedGameObject(selectedOwner);
            }

            public void Dispose()
            {
                if (ownsEventSystem)
                {
                    if (manuallyEnabled)
                    {
                        InvokeLifecycle(eventSystem, "OnDisable");
                    }
                    Object.DestroyImmediate(eventSystemObject);
                    return;
                }

                if (eventSystem.isActiveAndEnabled)
                {
                    eventSystem.SetSelectedGameObject(previousSelected);
                }
                if (eventSystem.enabled != previousEnabled)
                {
                    eventSystem.enabled = previousEnabled;
                }
                if (eventSystemObject.activeSelf != previousActive)
                {
                    eventSystemObject.SetActive(previousActive);
                }
            }

            private static void InvokeLifecycle(EventSystem target, string name)
            {
                typeof(EventSystem).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(target, null);
            }
        }
    }
}
