using System;
using System.Text;
using Milestro.Binding;
using Milestro.Model;
using Milestro.Util;
using Paraparty.UnityNative.Base;
using UnityEngine;

namespace Milestro.Skia.TextLayout
{
    public sealed class EditableText : DisposableNativeObject
    {
        public EditableText(ParagraphStyle paragraphStyle, TextStyle textStyle)
        {
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextCreate(out ptr, paragraphStyle.NativePtr, textStyle.NativePtr));
        }

        public string Text
        {
            get
            {
                ThrowIfDisposed();
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextGetText(NativePtr, out var value));
                using var ret = new BytesWrapper(value);
                return ret.GetString();
            }
            set => SetText(value);
        }

        public EditableTextCaret Cursor
        {
            get
            {
                ThrowIfDisposed();
                ExitCodeUtil.ThrowIfFailed(
                    BindingC.SkiaTextlayoutEditableTextGetCursor(NativePtr, out var utf8, out var utf16, out var affinity));
                return new EditableTextCaret(utf8, utf16, affinity);
            }
        }

        public bool SoftWrap
        {
            get
            {
                ThrowIfDisposed();
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextGetSoftWrap(NativePtr, out var ret));
                return ret != 0;
            }
            set => SetSoftWrap(value);
        }

        public bool MaskInput
        {
            get
            {
                ThrowIfDisposed();
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextGetMaskInput(NativePtr, out var ret));
                return ret != 0;
            }
            set => SetMaskInput(value);
        }

        public bool Focused
        {
            get
            {
                ThrowIfDisposed();
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextGetFocused(NativePtr, out var ret));
                return ret != 0;
            }
            set => SetFocused(value);
        }

        public TextOverflow TextOverflow
        {
            get
            {
                ThrowIfDisposed();
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextGetTextOverflow(NativePtr, out var ret));
                return (TextOverflow)ret;
            }
            set => SetTextOverflow(value);
        }

        public void SetText(string text)
        {
            ThrowIfDisposed();
            var bytes = GetUtf8Bytes(text);
            unsafe
            {
                fixed (byte* ptr = bytes)
                {
                    ExitCodeUtil.ThrowIfFailed(
                        BindingC.SkiaTextlayoutEditableTextSetText(NativePtr, ptr, (ulong)bytes.Length));
                }
            }
        }

        internal EditableTextDrawSnapshot CreateDrawSnapshot()
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextCreateDrawSnapshot(NativePtr, out var ptr));
            return new EditableTextDrawSnapshot(ptr);
        }

        public void SetViewport(Vector2 size)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextSetViewport(NativePtr, size.x, size.y));
        }

        public void SetSoftWrap(bool softWrap)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextSetSoftWrap(NativePtr, softWrap ? 1 : 0));
        }

        public void SetMaskInput(bool maskInput)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextSetMaskInput(NativePtr, maskInput ? 1 : 0));
        }

        public void SetFocused(bool focused)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextSetFocused(NativePtr, focused ? 1 : 0));
        }

        public void SetTextOverflow(TextOverflow textOverflow)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextSetTextOverflow(NativePtr, (int)textOverflow));
        }

        public void SetEllipsis(string text)
        {
            ThrowIfDisposed();
            var bytes = GetUtf8Bytes(text);
            unsafe
            {
                fixed (byte* ptr = bytes)
                {
                    ExitCodeUtil.ThrowIfFailed(
                        BindingC.SkiaTextlayoutEditableTextSetEllipsis(NativePtr, ptr, (ulong)bytes.Length));
                }
            }
        }

        public void SetMaskChar(char maskChar)
        {
            SetMaskChar(maskChar.ToString());
        }

        public void SetMaskChar(string text)
        {
            ThrowIfDisposed();
            var bytes = GetUtf8Bytes(text);
            unsafe
            {
                fixed (byte* ptr = bytes)
                {
                    ExitCodeUtil.ThrowIfFailed(
                        BindingC.SkiaTextlayoutEditableTextSetMaskChar(NativePtr, ptr, (ulong)bytes.Length));
                }
            }
        }

        public void SetCaretColor(Color32 color)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextSetCaretColor(NativePtr, color.r, color.g, color.b, color.a));
        }

        public void SetSelectionColor(Color32 color)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextSetSelectionColor(NativePtr, color.r, color.g, color.b, color.a));
        }

        public void SetCaretWidth(float width)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextSetCaretWidth(NativePtr, width));
        }

        public void SetCaretVisible(bool visible)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextSetCaretVisible(NativePtr, visible ? 1 : 0));
        }

        public void SetAutoMargin(bool left, bool top, bool right, bool bottom)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextSetAutoMargin(NativePtr,
                left ? 1 : 0,
                top ? 1 : 0,
                right ? 1 : 0,
                bottom ? 1 : 0));
        }

        public void InsertText(string text)
        {
            ThrowIfDisposed();
            var bytes = GetUtf8Bytes(text);
            unsafe
            {
                fixed (byte* ptr = bytes)
                {
                    ExitCodeUtil.ThrowIfFailed(
                        BindingC.SkiaTextlayoutEditableTextInsertText(NativePtr, ptr, (ulong)bytes.Length));
                }
            }
        }

        public bool SetComposition(string text)
        {
            ThrowIfDisposed();
            var bytes = GetUtf8Bytes(text);
            unsafe
            {
                fixed (byte* ptr = bytes)
                {
                    ExitCodeUtil.ThrowIfFailed(
                        BindingC.SkiaTextlayoutEditableTextSetComposition(NativePtr, ptr, (ulong)bytes.Length, out var changed));
                    return changed != 0;
                }
            }
        }

        public bool CommitComposition(string text)
        {
            ThrowIfDisposed();
            var bytes = GetUtf8Bytes(text);
            unsafe
            {
                fixed (byte* ptr = bytes)
                {
                    ExitCodeUtil.ThrowIfFailed(
                        BindingC.SkiaTextlayoutEditableTextCommitComposition(NativePtr, ptr, (ulong)bytes.Length, out var changed));
                    return changed != 0;
                }
            }
        }

        public bool ClearComposition()
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextClearComposition(NativePtr, out var changed));
            return changed != 0;
        }

        public bool DeleteBackward()
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextDeleteBackward(NativePtr, out var changed));
            return changed != 0;
        }

        public bool DeleteForward()
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextDeleteForward(NativePtr, out var changed));
            return changed != 0;
        }

        public bool Undo()
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextUndo(NativePtr, out var changed));
            return changed != 0;
        }

        public bool Redo()
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextRedo(NativePtr, out var changed));
            return changed != 0;
        }

        public void BreakUndoGroup()
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextBreakUndoGroup(NativePtr));
        }

        public bool MovePrevious(bool extendSelection = false)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextMovePreviousExtendingSelection(NativePtr,
                    extendSelection ? 1 : 0,
                    out var changed));
            return changed != 0;
        }

        public bool MoveNext(bool extendSelection = false)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextMoveNextExtendingSelection(NativePtr,
                    extendSelection ? 1 : 0,
                    out var changed));
            return changed != 0;
        }

        public bool MoveUp(bool extendSelection = false)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextMoveUpExtendingSelection(NativePtr,
                    extendSelection ? 1 : 0,
                    out var changed));
            return changed != 0;
        }

        public bool MoveDown(bool extendSelection = false)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextMoveDownExtendingSelection(NativePtr,
                    extendSelection ? 1 : 0,
                    out var changed));
            return changed != 0;
        }

        public bool MoveLineStart(bool extendSelection = false)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextMoveLineStartExtendingSelection(NativePtr,
                    extendSelection ? 1 : 0,
                    out var changed));
            return changed != 0;
        }

        public bool MoveLineEnd(bool extendSelection = false)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextMoveLineEndExtendingSelection(NativePtr,
                    extendSelection ? 1 : 0,
                    out var changed));
            return changed != 0;
        }

        public bool MoveDocumentStart(bool extendSelection = false)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextMoveDocumentStartExtendingSelection(NativePtr,
                    extendSelection ? 1 : 0,
                    out var changed));
            return changed != 0;
        }

        public bool MoveDocumentEnd(bool extendSelection = false)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextMoveDocumentEndExtendingSelection(NativePtr,
                    extendSelection ? 1 : 0,
                    out var changed));
            return changed != 0;
        }

        public bool DeleteWordBackward()
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextDeleteWordBackward(NativePtr, out var changed));
            return changed != 0;
        }

        public bool DeleteWordForward()
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextDeleteWordForward(NativePtr, out var changed));
            return changed != 0;
        }

        public bool MovePreviousWord(bool extendSelection = false)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextMovePreviousWordExtendingSelection(NativePtr,
                    extendSelection ? 1 : 0,
                    out var changed));
            return changed != 0;
        }

        /// <param name="stopAtWordEnd">macOS style: stop at the end of the word instead of the next word start.</param>
        public bool MoveNextWord(bool extendSelection = false, bool stopAtWordEnd = false)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextMoveNextWordExtendingSelection(NativePtr,
                    extendSelection ? 1 : 0,
                    stopAtWordEnd ? 1 : 0,
                    out var changed));
            return changed != 0;
        }

        public bool MovePageUp(bool extendSelection = false)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextMovePageUpExtendingSelection(NativePtr,
                    extendSelection ? 1 : 0,
                    out var changed));
            return changed != 0;
        }

        public bool MovePageDown(bool extendSelection = false)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextMovePageDownExtendingSelection(NativePtr,
                    extendSelection ? 1 : 0,
                    out var changed));
            return changed != 0;
        }

        public bool SelectWordAt(Vector2 localPosition)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextSelectWordAt(NativePtr,
                    localPosition.x,
                    localPosition.y,
                    out var changed));
            return changed != 0;
        }

        public bool SelectParagraphAt(Vector2 localPosition)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextSelectParagraphAt(NativePtr,
                    localPosition.x,
                    localPosition.y,
                    out var changed));
            return changed != 0;
        }

        public void SetParagraphDirection(int direction)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextSetParagraphDirection(NativePtr, direction));
        }

        public bool HitTest(Vector2 localPosition, bool extendSelection = false)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextHitTestExtendingSelection(NativePtr,
                    localPosition.x,
                    localPosition.y,
                    extendSelection ? 1 : 0,
                    out var changed));
            return changed != 0;
        }

        public void EnsureCaretVisible()
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextEnsureCaretVisible(NativePtr));
        }

        public bool ScrollByX(float delta)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextScrollByX(NativePtr, delta, out var changed));
            return changed != 0;
        }

        public bool ScrollByY(float delta)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextScrollByY(NativePtr, delta, out var changed));
            return changed != 0;
        }

        public void SetCursorUtf8(ulong utf8Offset, int affinity = 1)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextSetCursorUtf8(NativePtr, utf8Offset, affinity));
        }

        public EditableTextSelection Selection
        {
            get
            {
                ThrowIfDisposed();
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextGetSelection(NativePtr,
                    out var anchorUtf8,
                    out var focusUtf8,
                    out var startUtf8,
                    out var endUtf8,
                    out var anchorAffinity,
                    out var focusAffinity,
                    out var hasSelection));
                return new EditableTextSelection(anchorUtf8,
                    focusUtf8,
                    startUtf8,
                    endUtf8,
                    anchorAffinity,
                    focusAffinity,
                    hasSelection != 0);
            }
        }

        public string SelectedText
        {
            get
            {
                ThrowIfDisposed();
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextGetSelectedText(NativePtr,
                    out var value));
                using var ret = new BytesWrapper(value);
                return ret.GetString();
            }
        }

        public bool SetSelectionUtf8(ulong anchorUtf8,
            ulong focusUtf8,
            int anchorAffinity = 1,
            int focusAffinity = 1)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextSetSelectionUtf8(NativePtr,
                anchorUtf8,
                focusUtf8,
                anchorAffinity,
                focusAffinity,
                out var changed));
            return changed != 0;
        }

        public bool ClearSelection()
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextClearSelection(NativePtr, out var changed));
            return changed != 0;
        }

        public bool SelectAll()
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextSelectAll(NativePtr, out var changed));
            return changed != 0;
        }

        public ulong Utf8ToUtf16(ulong utf8Offset)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextUtf8ToUtf16(NativePtr, utf8Offset, out var utf16Offset));
            return utf16Offset;
        }

        public ulong Utf16ToUtf8(ulong utf16Offset)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextUtf16ToUtf8(NativePtr, utf16Offset, out var utf8Offset));
            return utf8Offset;
        }

        public ulong SnapUtf8(ulong utf8Offset, TextBoundarySnapMode mode)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextSnapUtf8(NativePtr, utf8Offset, (int)mode, out var snappedUtf8Offset));
            return snappedUtf8Offset;
        }

        public Rect GetCaretRect()
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextGetCaretRect(NativePtr, out var left, out var top, out var right, out var bottom));
            return Rect.MinMaxRect(left, top, right, bottom);
        }

        public Rect GetCompositionRect()
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(
                BindingC.SkiaTextlayoutEditableTextGetCompositionRect(NativePtr,
                    out var left,
                    out var top,
                    out var right,
                    out var bottom));
            return Rect.MinMaxRect(left, top, right, bottom);
        }

        public EditableTextMetrics GetMetrics()
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextGetMetrics(NativePtr,
                out var height,
                out var longestLine,
                out var minIntrinsicWidth,
                out var maxIntrinsicWidth,
                out var contentWidth,
                out var scrollX,
                out var scrollY,
                out var viewportWidth,
                out var viewportHeight));
            return new EditableTextMetrics(height,
                longestLine,
                minIntrinsicWidth,
                maxIntrinsicWidth,
                contentWidth,
                scrollX,
                scrollY,
                viewportWidth,
                viewportHeight);
        }

        public ulong GetLineCount()
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextGetLineCount(NativePtr, out var lineCount));
            return lineCount;
        }

        public EditableTextLineMetrics GetLineMetrics(ulong lineNumber)
        {
            ThrowIfDisposed();
            ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextGetLineMetrics(NativePtr,
                lineNumber,
                out var startUtf8,
                out var endUtf8,
                out var ascent,
                out var descent,
                out var unscaledAscent,
                out var height,
                out var width,
                out var left,
                out var baseline));
            return new EditableTextLineMetrics(startUtf8,
                endUtf8,
                ascent,
                descent,
                unscaledAscent,
                height,
                width,
                left,
                baseline);
        }

        protected override void DisposeUnmanaged()
        {
            if (ptr != IntPtr.Zero)
            {
                ExitCodeUtil.ThrowIfFailed(BindingC.SkiaTextlayoutEditableTextDestroy(ref ptr));
            }

            base.DisposeUnmanaged();
        }

        private static byte[] GetUtf8Bytes(string text)
        {
            return Encoding.UTF8.GetBytes(Utf16Util.RemoveUnpairedSurrogates(text ?? string.Empty));
        }
    }
}
