using System;
using Milestro.Components.Internal;
using Milestro.Events;
using Milestro.Model;
using UnityEngine;

namespace Milestro.Components
{
    public partial class TextInput
    {
        [SerializeField] private bool m_shouldHideMobileInput = true;
        [SerializeField] private bool m_shouldHideSoftKeyboard;
        private bool? softKeyboardOverride;
        private bool touchKeyboardPolling;
        private int explicitFocusDepth;
        private int pendingSoftKeyboardCloseToken;
        [SerializeField]
        private TouchScreenKeyboardEvent m_OnTouchScreenKeyboardStatusChanged = new TouchScreenKeyboardEvent();

        public bool shouldHideMobileInput
        {
            get => m_shouldHideMobileInput;
            set
            {
                if (m_shouldHideMobileInput == value)
                {
                    return;
                }
                m_shouldHideMobileInput = value;
                SyncTouchKeyboardConfiguration();
            }
        }

        /// <summary>
        /// Keeps focus and hardware keyboard or IME input but never shows the on-screen keyboard.
        /// Turning it on while the keyboard is open closes it without losing focus.
        /// </summary>
        public bool shouldHideSoftKeyboard
        {
            get => m_shouldHideSoftKeyboard;
            set
            {
                if (m_shouldHideSoftKeyboard == value)
                {
                    return;
                }

                m_shouldHideSoftKeyboard = value;
                RecordInspectorSyncedState();
                ApplySoftKeyboardPreference();
            }
        }

        private void ApplySoftKeyboardPreference()
        {
            if (m_shouldHideSoftKeyboard)
            {
                CloseSoftKeyboardKeepingFocus();
                return;
            }

            CancelPendingSoftKeyboardClose();
            if (IsDispatcherFocused && !m_readOnly && !touchKeyboardController.IsActive)
            {
                OpenTouchKeyboardSession();
            }
        }

        private void CancelPendingSoftKeyboardClose()
        {
            pendingSoftKeyboardCloseToken = 0;
        }

        public TouchScreenKeyboard? touchScreenKeyboard => touchKeyboardController.Keyboard;

        public TouchScreenKeyboardEvent onTouchScreenKeyboardStatusChanged =>
            m_OnTouchScreenKeyboardStatusChanged ??= new TouchScreenKeyboardEvent();

        private void OpenTouchKeyboardSession()
        {
            var allowed = softKeyboardOverride ?? !m_shouldHideSoftKeyboard;
            softKeyboardOverride = null;
            if (!allowed)
            {
                return;
            }

            CancelPendingSoftKeyboardClose();
            touchKeyboardController.Open(GetTouchKeyboardSettings(), m_text, CurrentTouchKeyboardSelection());
        }

        private void ApplySoftKeyboardOverride()
        {
            if (softKeyboardOverride is not bool open || !IsDispatcherFocused)
            {
                return;
            }

            if (open && !m_readOnly && !touchKeyboardController.IsActive)
            {
                OpenTouchKeyboardSession();
                return;
            }

            softKeyboardOverride = null;
            if (!open)
            {
                CloseSoftKeyboardKeepingFocus();
            }
        }

        /// <summary>
        /// Closes the current soft keyboard session once pending keyboard text has been taken.
        /// A later request to show the keyboard (from a callback during that poll) cancels the
        /// close, and a session opened in the meantime is never closed by it.
        /// </summary>
        private void CloseSoftKeyboardKeepingFocus()
        {
            pendingSoftKeyboardCloseToken = touchKeyboardController.SessionToken;
            PollTouchKeyboardSession();
        }

        private void CloseTouchKeyboardSession()
        {
            touchKeyboardController.Close();
        }

        private void SyncTouchKeyboardConfiguration()
        {
            if (!touchKeyboardController.IsActive)
            {
                return;
            }

            touchKeyboardController.UpdateConfiguration(GetTouchKeyboardSettings(),
                m_text,
                CurrentTouchKeyboardSelection());
        }

        private void PollTouchKeyboardSession()
        {
            if (touchKeyboardPolling)
            {
                return;
            }

            touchKeyboardPolling = true;
            var pollFailed = false;
            try
            {
                PollTouchKeyboardSessionCore();
            }
            catch
            {
                pollFailed = true;
                throw;
            }
            finally
            {
                touchKeyboardPolling = false;
                // Also when a callback throws: finish the requested close and never carry it over.
                var closeToken = pendingSoftKeyboardCloseToken;
                pendingSoftKeyboardCloseToken = 0;
                if (touchKeyboardController.IsCurrent(closeToken))
                {
                    CloseAfterPoll(pollFailed);
                }
            }
        }

        private void CloseAfterPoll(bool pollFailed)
        {
            if (!pollFailed)
            {
                CloseTouchKeyboardSession();
                return;
            }

            // Keep the original poll exception for the caller; a failing close is only logged.
            try
            {
                CloseTouchKeyboardSession();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private void PollTouchKeyboardSessionCore()
        {
            if (!touchKeyboardController.IsActive)
            {
                return;
            }
            if (!IsDispatcherFocused || m_readOnly)
            {
                CloseTouchKeyboardSession();
                return;
            }

            var selectionRevisionBeforePoll = selectionRevision;
            var poll = touchKeyboardController.Poll();
            if (poll.StatusChanged)
            {
                onTouchScreenKeyboardStatusChanged.Invoke(poll.Status);
                if (!IsTouchKeyboardSessionCurrent(poll.SessionToken)) return;
            }
            if (poll.HasSnapshot)
            {
                ApplyTouchKeyboardSnapshot(poll.Text, poll.Selection, poll.SessionToken, selectionRevisionBeforePoll);
                if (!IsTouchKeyboardSessionCurrent(poll.SessionToken)) return;
            }

            switch (poll.Action)
            {
                case TextInputTouchKeyboardAction.Submit:
                    Submit();
                    if (!IsTouchKeyboardSessionCurrent(poll.SessionToken)) return;
                    CloseTouchKeyboardSession();
                    ReleaseInputFocus();
                    break;
                case TextInputTouchKeyboardAction.Cancel:
                case TextInputTouchKeyboardAction.Close:
                    CloseTouchKeyboardSession();
                    ReleaseInputFocus();
                    break;
            }
        }

        private bool IsTouchKeyboardSessionCurrent(int sessionToken)
        {
            return touchKeyboardController.IsCurrent(sessionToken) && IsDispatcherFocused && !m_readOnly;
        }

        private TextInputTouchKeyboardSettings GetTouchKeyboardSettings()
        {
            return new TextInputTouchKeyboardSettings(GetKeyboardOptions(),
                m_characterLimit,
                m_shouldHideMobileInput);
        }

        private RangeInt CurrentTouchKeyboardSelection()
        {
            var editor = editableText;
            if (editor == null)
            {
                return new RangeInt(m_text.Length, 0);
            }

            GetSelectionStateUtf16(out var start, out var end, out _);
            return new RangeInt(start, end - start);
        }

        private void SyncTouchKeyboardState()
        {
            if (!touchKeyboardController.UsesHiddenInput)
            {
                return;
            }

            touchKeyboardController.SyncHidden(m_text, CurrentTouchKeyboardSelection());
        }

        private void SyncTouchKeyboardSelection()
        {
            if (!touchKeyboardController.IsActive)
            {
                return;
            }

            touchKeyboardController.SyncSelection(m_text, CurrentTouchKeyboardSelection());
        }

        private void ApplyTouchKeyboardSnapshot(string rawText,
            RangeInt? rawSelection,
            int sessionToken,
            int selectionRevisionBeforePoll)
        {
            var editor = editableText;
            if (editor == null || m_readOnly)
            {
                return;
            }

            var currentText = editor.Text;
            var candidateText = NormalizeFormText(rawText ?? string.Empty);
            if (!IsTouchKeyboardSessionCurrent(sessionToken)) return;
            editor = editableText;
            if (editor == null || m_readOnly) return;
            currentText = editor.Text;
            var accepted = TryValidateEdit(currentText,
                0,
                currentText.Length,
                candidateText,
                candidateText,
                TextInputEditSource.Typing,
                out var nextText);
            if (!IsTouchKeyboardSessionCurrent(sessionToken)) return;
            editor = editableText;
            if (editor == null || m_readOnly) return;
            if (!accepted)
            {
                nextText = currentText;
            }

            var appliedText = nextText;
            if (!string.Equals(currentText, nextText, StringComparison.Ordinal))
            {
                editor.BreakUndoGroup();
                editor.SelectAll();
                if (nextText.Length == 0)
                {
                    editor.DeleteForward();
                }
                else
                {
                    editor.InsertText(nextText);
                }
                editor.BreakUndoGroup();
                ApplyInputChange(changed: true, sessionBound: true);
            }
            if (!IsTouchKeyboardSessionCurrent(sessionToken)) return;
            editor = editableText;
            if (editor == null) return;

            var listenerMutatedState = selectionRevision != selectionRevisionBeforePoll ||
                !string.Equals(editor.Text, appliedText, StringComparison.Ordinal);
            if (!listenerMutatedState)
            {
                ApplyTouchKeyboardSelection(rawSelection, editor.Text);
            }
            touchKeyboardController.WriteVisible(editor.Text, CurrentTouchKeyboardSelection());
        }

        private void ApplyTouchKeyboardSelection(RangeInt? rawSelection, string text)
        {
            var editor = editableText;
            if (editor == null || !rawSelection.HasValue)
            {
                return;
            }

            var selection = rawSelection.Value;
            var start = Mathf.Clamp(selection.start, 0, text.Length);
            var end = Mathf.Clamp(selection.end, 0, text.Length);
            var anchorUtf8 = editor.Utf16ToUtf8((ulong)start);
            var focusUtf8 = editor.Utf16ToUtf8((ulong)end);
            if (!m_selectionEnabled || start == end)
            {
                editor.SetCursorUtf8(focusUtf8);
                return;
            }
            editor.SetSelectionUtf8(anchorUtf8, focusUtf8);
        }

        private static int ClampUtf16Offset(ulong offset, string text)
        {
            return offset > (ulong)text.Length ? text.Length : (int)offset;
        }
    }
}
