#include <Milestro/game/milestro_game_interface.h>
#include <Milestro/game/milestro_game_model.h>

#include "Milestro/skia/textlayout/EditableText.h"
#include "milestro_game_retcode.h"

#include "include/core/SkColor.h"
#include "modules/skparagraph/include/DartTypes.h"

namespace {

skia::textlayout::Affinity ToAffinity(int32_t affinity) {
    return affinity == static_cast<int32_t>(skia::textlayout::Affinity::kUpstream)
                   ? skia::textlayout::Affinity::kUpstream
                   : skia::textlayout::Affinity::kDownstream;
}

milestro::skia::textlayout::TextBoundarySnapMode ToSnapMode(int32_t mode) {
    switch (mode) {
        case 0:
            return milestro::skia::textlayout::TextBoundarySnapMode::Previous;
        case 1:
            return milestro::skia::textlayout::TextBoundarySnapMode::Next;
        case 2:
            return milestro::skia::textlayout::TextBoundarySnapMode::Nearest;
        default:
            return milestro::skia::textlayout::TextBoundarySnapMode::Nearest;
    }
}

} // namespace

extern "C" {

int64_t MilestroSkiaTextlayoutEditableTextCreate(milestro::skia::textlayout::EditableText*& ret,
                                             milestro::skia::textlayout::ParagraphStyle* paragraphStyle,
                                             milestro::skia::textlayout::TextStyle* textStyle) try {
    ret = new milestro::skia::textlayout::EditableText(paragraphStyle, textStyle);
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextDestroy(milestro::skia::textlayout::EditableText*& ret) {
    return MilestroDestroyHandle(ret);
}

int64_t MilestroSkiaTextlayoutEditableTextCreateDrawSnapshot(milestro::skia::textlayout::EditableText* editableText,
                                                         milestro::skia::textlayout::EditableTextDrawSnapshot*& ret) try {
    if (editableText == nullptr) {
        ret = nullptr;
        return MILESTRO_API_RET_FAILED;
    }

    ret = editableText->createDrawSnapshot().release();
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextDrawSnapshotDestroy(
    milestro::skia::textlayout::EditableTextDrawSnapshot*& ret) {
    return MilestroDestroyHandle(ret);
}

int64_t
MilestroSkiaTextlayoutEditableTextSetText(milestro::skia::textlayout::EditableText* editableText, void* text, uint64_t size) try {
    editableText->setText(static_cast<const char*>(text), static_cast<size_t>(size));
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextGetText(milestro::skia::textlayout::EditableText* editableText,
                                              milestro::game::model::BytesWrapper*& value) try {
    value = new milestro::game::model::BytesWrapper(editableText->getText());
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSetViewport(milestro::skia::textlayout::EditableText* editableText,
                                                  float width,
                                                  float height) try {
    editableText->setViewport(width, height);
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSetSoftWrap(milestro::skia::textlayout::EditableText* editableText,
                                                  int32_t softWrap) try {
    editableText->setSoftWrap(softWrap != 0);
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextGetSoftWrap(milestro::skia::textlayout::EditableText* editableText,
                                                  int32_t& softWrap) try {
    softWrap = editableText->getSoftWrap() ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSetFocused(milestro::skia::textlayout::EditableText* editableText, int32_t focused) try {
    editableText->setFocused(focused != 0);
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextGetFocused(milestro::skia::textlayout::EditableText* editableText, int32_t& focused) try {
    focused = editableText->getFocused() ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSetTextOverflow(milestro::skia::textlayout::EditableText* editableText,
                                                      int32_t textOverflow) try {
    editableText->setTextOverflow(static_cast<milestro::skia::textlayout::TextOverflow>(textOverflow));
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextGetTextOverflow(milestro::skia::textlayout::EditableText* editableText,
                                                      int32_t& textOverflow) try {
    textOverflow = static_cast<int32_t>(editableText->getTextOverflow());
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSetEllipsis(milestro::skia::textlayout::EditableText* editableText,
                                                  void* text,
                                                  uint64_t size) try {
    editableText->setEllipsis(reinterpret_cast<const char*>(text), static_cast<size_t>(size));
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSetMaskInput(milestro::skia::textlayout::EditableText* editableText,
                                                   int32_t maskInput) try {
    editableText->setMaskInput(maskInput != 0);
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextGetMaskInput(milestro::skia::textlayout::EditableText* editableText,
                                                   int32_t& maskInput) try {
    maskInput = editableText->getMaskInput() ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSetMaskChar(milestro::skia::textlayout::EditableText* editableText,
                                                  void* text,
                                                  uint64_t size) try {
    editableText->setMaskChar(reinterpret_cast<const char*>(text), static_cast<size_t>(size));
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSetCaretColor(milestro::skia::textlayout::EditableText* editableText,
                                                    int32_t r,
                                                    int32_t g,
                                                    int32_t b,
                                                    int32_t a) try {
    editableText->setCaretColor(
            SkColorSetARGB(static_cast<U8CPU>(a), static_cast<U8CPU>(r), static_cast<U8CPU>(g), static_cast<U8CPU>(b)));
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSetSelectionColor(milestro::skia::textlayout::EditableText* editableText,
                                                        int32_t r,
                                                        int32_t g,
                                                        int32_t b,
                                                        int32_t a) try {
    editableText->setSelectionColor(
            SkColorSetARGB(static_cast<U8CPU>(a), static_cast<U8CPU>(r), static_cast<U8CPU>(g), static_cast<U8CPU>(b)));
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSetCaretWidth(milestro::skia::textlayout::EditableText* editableText, float width) try {
    editableText->setCaretWidth(width);
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSetCaretVisible(milestro::skia::textlayout::EditableText* editableText,
                                                      int32_t visible) try {
    editableText->setCaretVisible(visible != 0);
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSetAutoMargin(milestro::skia::textlayout::EditableText* editableText,
                                                    int32_t left,
                                                    int32_t top,
                                                    int32_t right,
                                                    int32_t bottom) try {
    editableText->setAutoMargin(left != 0, top != 0, right != 0, bottom != 0);
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextGetAutoMargin(milestro::skia::textlayout::EditableText* editableText,
                                                    int32_t& left,
                                                    int32_t& top,
                                                    int32_t& right,
                                                    int32_t& bottom) try {
    left = editableText->getAutoMarginLeft() ? 1 : 0;
    top = editableText->getAutoMarginTop() ? 1 : 0;
    right = editableText->getAutoMarginRight() ? 1 : 0;
    bottom = editableText->getAutoMarginBottom() ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextInsertText(milestro::skia::textlayout::EditableText* editableText,
                                                 void* text,
                                                 uint64_t size) try {
    editableText->insertText(static_cast<const char*>(text), static_cast<size_t>(size));
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSetComposition(milestro::skia::textlayout::EditableText* editableText,
                                                     void* text,
                                                     uint64_t size,
                                                     int32_t& changed) try {
    changed = editableText->setComposition(static_cast<const char*>(text), static_cast<size_t>(size)) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextCommitComposition(milestro::skia::textlayout::EditableText* editableText,
                                                        void* text,
                                                        uint64_t size,
                                                        int32_t& changed) try {
    changed = editableText->commitComposition(static_cast<const char*>(text), static_cast<size_t>(size)) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextClearComposition(milestro::skia::textlayout::EditableText* editableText,
                                                       int32_t& changed) try {
    changed = editableText->clearComposition() ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextDeleteBackward(milestro::skia::textlayout::EditableText* editableText,
                                                     int32_t& changed) try {
    changed = editableText->deleteBackward() ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextDeleteForward(milestro::skia::textlayout::EditableText* editableText,
                                                    int32_t& changed) try {
    changed = editableText->deleteForward() ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextUndo(milestro::skia::textlayout::EditableText* editableText, int32_t& changed) try {
    changed = editableText->undo() ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextRedo(milestro::skia::textlayout::EditableText* editableText, int32_t& changed) try {
    changed = editableText->redo() ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextBreakUndoGroup(milestro::skia::textlayout::EditableText* editableText) try {
    editableText->breakUndoGroup();
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextMovePrevious(milestro::skia::textlayout::EditableText* editableText,
                                                   int32_t& changed) try {
    changed = editableText->movePrevious() ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextMoveNext(milestro::skia::textlayout::EditableText* editableText, int32_t& changed) try {
    changed = editableText->moveNext() ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextMovePreviousExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                                     int32_t extendSelection,
                                                                     int32_t& changed) try {
    changed = editableText->movePrevious(extendSelection != 0) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextMoveNextExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                                 int32_t extendSelection,
                                                                 int32_t& changed) try {
    changed = editableText->moveNext(extendSelection != 0) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextMoveUpExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                               int32_t extendSelection,
                                                               int32_t& changed) try {
    changed = editableText->moveUp(extendSelection != 0) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextMoveDownExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                                 int32_t extendSelection,
                                                                 int32_t& changed) try {
    changed = editableText->moveDown(extendSelection != 0) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextMoveLineStartExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                                      int32_t extendSelection,
                                                                      int32_t& changed) try {
    changed = editableText->moveLineStart(extendSelection != 0) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextMoveLineEndExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                                    int32_t extendSelection,
                                                                    int32_t& changed) try {
    changed = editableText->moveLineEnd(extendSelection != 0) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t
MilestroSkiaTextlayoutEditableTextMoveDocumentStartExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                                  int32_t extendSelection,
                                                                  int32_t& changed) try {
    changed = editableText->moveDocumentStart(extendSelection != 0) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextMoveDocumentEndExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                                        int32_t extendSelection,
                                                                        int32_t& changed) try {
    changed = editableText->moveDocumentEnd(extendSelection != 0) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextHitTest(milestro::skia::textlayout::EditableText* editableText,
                                              float x,
                                              float y,
                                              int32_t& changed) try {
    changed = editableText->hitTest(x, y) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextHitTestExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                                float x,
                                                                float y,
                                                                int32_t extendSelection,
                                                                int32_t& changed) try {
    changed = editableText->hitTest(x, y, extendSelection != 0) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextEnsureCaretVisible(milestro::skia::textlayout::EditableText* editableText) try {
    editableText->ensureCaretVisible();
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextScrollByX(milestro::skia::textlayout::EditableText* editableText,
                                                float delta,
                                                int32_t& changed) try {
    changed = editableText->scrollByX(delta) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextScrollByY(milestro::skia::textlayout::EditableText* editableText,
                                                float delta,
                                                int32_t& changed) try {
    changed = editableText->scrollByY(delta) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextGetCursor(milestro::skia::textlayout::EditableText* editableText,
                                                uint64_t& utf8Offset,
                                                uint64_t& utf16Offset,
                                                int32_t& affinity) try {
    utf8Offset = editableText->getCursorUtf8();
    utf16Offset = editableText->getCursorUtf16();
    affinity = static_cast<int32_t>(editableText->getAffinity());
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSetCursorUtf8(milestro::skia::textlayout::EditableText* editableText,
                                                    uint64_t utf8Offset,
                                                    int32_t affinity) try {
    editableText->setCursorUtf8(static_cast<size_t>(utf8Offset), ToAffinity(affinity));
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextGetSelection(milestro::skia::textlayout::EditableText* editableText,
                                                   uint64_t& anchorUtf8,
                                                   uint64_t& focusUtf8,
                                                   uint64_t& startUtf8,
                                                   uint64_t& endUtf8,
                                                   int32_t& anchorAffinity,
                                                   int32_t& focusAffinity,
                                                   int32_t& hasSelection) try {
    const auto selection = editableText->getSelection();
    anchorUtf8 = selection.anchorUtf8;
    focusUtf8 = selection.focusUtf8;
    startUtf8 = selection.startUtf8;
    endUtf8 = selection.endUtf8;
    anchorAffinity = selection.anchorAffinity;
    focusAffinity = selection.focusAffinity;
    hasSelection = selection.hasSelection ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextGetSelectedText(milestro::skia::textlayout::EditableText* editableText,
                                                      milestro::game::model::BytesWrapper*& ret) try {
    ret = nullptr;
    if (editableText == nullptr) {
        return MILESTRO_API_RET_FAILED;
    }

    const auto selection = editableText->getSelection();
    if (!selection.hasSelection) {
        ret = new milestro::game::model::BytesWrapper(std::string());
        return MILESTRO_API_RET_OK;
    }

    const auto& text = editableText->getText();
    if (selection.startUtf8 > selection.endUtf8 || selection.endUtf8 > text.size()) {
        return MILESTRO_API_RET_FAILED;
    }

    ret = new milestro::game::model::BytesWrapper(
            text.substr(selection.startUtf8, selection.endUtf8 - selection.startUtf8));
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSetSelectionUtf8(milestro::skia::textlayout::EditableText* editableText,
                                                       uint64_t anchorUtf8,
                                                       uint64_t focusUtf8,
                                                       int32_t anchorAffinity,
                                                       int32_t focusAffinity,
                                                       int32_t& changed) try {
    changed = editableText->setSelectionUtf8(static_cast<size_t>(anchorUtf8),
                                         static_cast<size_t>(focusUtf8),
                                         ToAffinity(anchorAffinity),
                                         ToAffinity(focusAffinity))
                      ? 1
                      : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextClearSelection(milestro::skia::textlayout::EditableText* editableText,
                                                     int32_t& changed) try {
    changed = editableText->clearSelection() ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextDeleteWordBackward(milestro::skia::textlayout::EditableText* editableText,
                                                          int32_t& changed) try {
    changed = editableText->deleteWordBackward() ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextDeleteWordForward(milestro::skia::textlayout::EditableText* editableText,
                                                         int32_t& changed) try {
    changed = editableText->deleteWordForward() ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextMovePreviousWordExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                                          int32_t extendSelection,
                                                                          int32_t& changed) try {
    changed = editableText->movePreviousWord(extendSelection != 0) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextMoveNextWordExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                                      int32_t extendSelection,
                                                                      int32_t stopAtWordEnd,
                                                                      int32_t& changed) try {
    changed = editableText->moveNextWord(extendSelection != 0, stopAtWordEnd != 0) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextMovePageUpExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                                    int32_t extendSelection,
                                                                    int32_t& changed) try {
    changed = editableText->movePageUp(extendSelection != 0) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextMovePageDownExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                                      int32_t extendSelection,
                                                                      int32_t& changed) try {
    changed = editableText->movePageDown(extendSelection != 0) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSelectWordAt(milestro::skia::textlayout::EditableText* editableText,
                                                    float x,
                                                    float y,
                                                    int32_t& changed) try {
    changed = editableText->selectWordAt(x, y) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSelectParagraphAt(milestro::skia::textlayout::EditableText* editableText,
                                                         float x,
                                                         float y,
                                                         int32_t& changed) try {
    changed = editableText->selectParagraphAt(x, y) ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSetParagraphDirection(milestro::skia::textlayout::EditableText* editableText,
                                                             int32_t direction) try {
    editableText->setParagraphDirection(direction);
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSelectAll(milestro::skia::textlayout::EditableText* editableText, int32_t& changed) try {
    changed = editableText->selectAll() ? 1 : 0;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextUtf8ToUtf16(milestro::skia::textlayout::EditableText* editableText,
                                                  uint64_t utf8Offset,
                                                  uint64_t& utf16Offset) try {
    utf16Offset = editableText->utf8ToUtf16(static_cast<size_t>(utf8Offset));
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextUtf16ToUtf8(milestro::skia::textlayout::EditableText* editableText,
                                                  uint64_t utf16Offset,
                                                  uint64_t& utf8Offset) try {
    utf8Offset = editableText->utf16ToUtf8(static_cast<size_t>(utf16Offset));
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextSnapUtf8(milestro::skia::textlayout::EditableText* editableText,
                                               uint64_t utf8Offset,
                                               int32_t mode,
                                               uint64_t& snappedUtf8Offset) try {
    snappedUtf8Offset = editableText->snapUtf8(static_cast<size_t>(utf8Offset), ToSnapMode(mode));
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextGetCaretRect(milestro::skia::textlayout::EditableText* editableText,
                                                   float& left,
                                                   float& top,
                                                   float& right,
                                                   float& bottom) try {
    const auto rect = editableText->getCaretRect();
    left = rect.left;
    top = rect.top;
    right = rect.right;
    bottom = rect.bottom;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextGetCompositionRect(milestro::skia::textlayout::EditableText* editableText,
                                                         float& left,
                                                         float& top,
                                                         float& right,
                                                         float& bottom) try {
    const auto rect = editableText->getCompositionRect();
    left = rect.left;
    top = rect.top;
    right = rect.right;
    bottom = rect.bottom;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextGetMetrics(milestro::skia::textlayout::EditableText* editableText,
                                                 float& height,
                                                 float& longestLine,
                                                 float& minIntrinsicWidth,
                                                 float& maxIntrinsicWidth,
                                                 float& contentWidth,
                                                 float& scrollX,
                                                 float& scrollY,
                                                 float& viewportWidth,
                                                 float& viewportHeight) try {
    const auto metrics = editableText->getMetrics();
    height = metrics.height;
    longestLine = metrics.longestLine;
    minIntrinsicWidth = metrics.minIntrinsicWidth;
    maxIntrinsicWidth = metrics.maxIntrinsicWidth;
    contentWidth = metrics.contentWidth;
    scrollX = metrics.scrollX;
    scrollY = metrics.scrollY;
    viewportWidth = metrics.viewportWidth;
    viewportHeight = metrics.viewportHeight;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextGetLineCount(milestro::skia::textlayout::EditableText* editableText,
                                                   uint64_t& lineCount) try {
    lineCount = editableText->getLineCount();
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutEditableTextGetLineMetrics(milestro::skia::textlayout::EditableText* editableText,
                                                     uint64_t lineNumber,
                                                     uint64_t& startUtf8,
                                                     uint64_t& endUtf8,
                                                     float& ascent,
                                                     float& descent,
                                                     float& unscaledAscent,
                                                     float& height,
                                                     float& width,
                                                     float& left,
                                                     float& baseline) try {
    milestro::skia::textlayout::EditableTextLineMetrics metrics;
    if (!editableText->getLineMetrics(static_cast<size_t>(lineNumber), metrics)) {
        return MILESTRO_API_RET_FAILED;
    }

    startUtf8 = metrics.startUtf8;
    endUtf8 = metrics.endUtf8;
    ascent = metrics.ascent;
    descent = metrics.descent;
    unscaledAscent = metrics.unscaledAscent;
    height = metrics.height;
    width = metrics.width;
    left = metrics.left;
    baseline = metrics.baseline;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}
}
