#ifndef MILESTRO_SKIA_TEXTLAYOUT_EDITABLETEXT_H
#define MILESTRO_SKIA_TEXTLAYOUT_EDITABLETEXT_H

#include "../unicode/Unicode.h"
#include "FontCollection.h"
#include "Milestro/common/milestro_export_macros.h"
#include "ParagraphStyle.h"
#include "TextStyle.h"

#include "include/core/SkColor.h"
#include "include/core/SkRect.h"
#include "modules/skparagraph/include/Paragraph.h"
#include "modules/skunicode/include/SkUnicode.h"

#include <chrono>
#include <cstddef>
#include <cstdint>
#include <limits>
#include <memory>
#include <string>
#include <vector>

namespace milestro::skia::textlayout {

enum class TextBoundarySnapMode : int32_t {
    Previous = 0,
    Next = 1,
    Nearest = 2,
};

enum class TextOverflow : int32_t {
    Clip = 0,
    Ellipsis = 1,
    Overflow = 2,
};

struct EditableTextCaretRect {
    float left = 0.0f;
    float top = 0.0f;
    float right = 0.0f;
    float bottom = 0.0f;
};

struct EditableTextMetrics {
    float height = 0.0f;
    float longestLine = 0.0f;
    float minIntrinsicWidth = 0.0f;
    float maxIntrinsicWidth = 0.0f;
    float contentWidth = 0.0f;
    float scrollX = 0.0f;
    float scrollY = 0.0f;
    float viewportWidth = 0.0f;
    float viewportHeight = 0.0f;
};

struct EditableTextLineMetrics {
    uint64_t startUtf8 = 0;
    uint64_t endUtf8 = 0;
    float ascent = 0.0f;
    float descent = 0.0f;
    float unscaledAscent = 0.0f;
    float height = 0.0f;
    float width = 0.0f;
    float left = 0.0f;
    float baseline = 0.0f;
    uint64_t lineNumber = 0;
};

struct EditableTextSelection {
    uint64_t anchorUtf8 = 0;
    uint64_t focusUtf8 = 0;
    uint64_t startUtf8 = 0;
    uint64_t endUtf8 = 0;
    int32_t anchorAffinity = 0;
    int32_t focusAffinity = 0;
    bool hasSelection = false;
};

class EditableTextDrawSnapshot;

class MILESTRO_API TextBoundaryMap {
public:
    TextBoundaryMap();
    explicit TextBoundaryMap(std::string text);

    void rebuild(std::string text);

    const std::string& text() const {
        return text_;
    }
    size_t utf8Length() const {
        return text_.size();
    }
    size_t utf16Length() const {
        return utf8ForUtf16_.empty() ? 0 : utf8ForUtf16_.size() - 1;
    }

    size_t utf8ToUtf16(size_t utf8Offset) const;
    size_t utf16ToUtf8(size_t utf16Offset) const;

    bool isBoundary(size_t utf8Offset) const;
    size_t previousBoundary(size_t utf8Offset) const;
    size_t nextBoundary(size_t utf8Offset) const;
    size_t nearestBoundary(size_t utf8Offset) const;
    size_t snapUtf8(size_t utf8Offset, TextBoundarySnapMode mode) const;
    size_t boundaryCount() const {
        return boundariesUtf8_.size();
    }
    size_t boundaryAt(size_t index) const;

    // Word navigation. Offsets are UTF-8 byte offsets on grapheme boundaries.
    // Whitespace runs (other than line breaks) are skipped by word navigation.
    size_t previousWordStart(size_t utf8Offset) const;
    size_t nextWordStart(size_t utf8Offset) const;
    size_t nextWordEnd(size_t utf8Offset) const;
    // Range of the word (or whitespace/punctuation run) containing the offset.
    bool wordRangeAt(size_t utf8Offset, size_t& start, size_t& end) const;
    // Range of the hard-line-break delimited paragraph containing the offset (line break excluded).
    void paragraphRangeAt(size_t utf8Offset, size_t& start, size_t& end) const;

private:
    std::string text_;
    std::vector<size_t> utf16ForUtf8_;
    std::vector<size_t> utf8ForUtf16_;
    std::vector<size_t> boundariesUtf8_;
    std::vector<size_t> wordBoundariesUtf8_;

    bool isSkippableSegment(size_t start, size_t end) const;

    void rebuildUtfMapping();
    void rebuildBoundaries();
};

class MILESTRO_API EditableText {
public:
    EditableText();
    EditableText(ParagraphStyle* paragraphStyle, TextStyle* textStyle);
    ~EditableText();

    void setText(const char* text, size_t length);
    const std::string& getText() const {
        return boundaryMap_.text();
    }

    void setViewport(SkScalar width, SkScalar height);
    void setSoftWrap(bool softWrap);
    // 0 = LTR, 1 = RTL, 2 = auto (first strong character of the text decides, LTR when none).
    void setParagraphDirection(int direction);
    int getParagraphDirection() const {
        return paragraphDirectionMode_;
    }
    bool getSoftWrap() const {
        return softWrap_;
    }
    void setFocused(bool focused);
    bool getFocused() const {
        return focused_;
    }
    void setTextOverflow(TextOverflow textOverflow);
    TextOverflow getTextOverflow() const {
        return textOverflow_;
    }
    void setEllipsis(const char* text, size_t length);
    const std::string& getEllipsis() const {
        return ellipsisText_;
    }
    void setMaskInput(bool maskInput);
    bool getMaskInput() const {
        return maskInput_;
    }
    void setMaskChar(const char* text, size_t length);
    const std::string& getMaskChar() const {
        return maskText_;
    }
    void setCaretColor(SkColor color) {
        caretColor_ = color;
    }
    void setSelectionColor(SkColor color) {
        selectionColor_ = color;
    }
    void setCaretWidth(SkScalar width);
    void setCaretVisible(bool visible) {
        caretVisible_ = visible;
    }
    void setAutoMargin(bool left, bool top, bool right, bool bottom);
    bool getAutoMarginLeft() const {
        return autoMarginLeft_;
    }
    bool getAutoMarginTop() const {
        return autoMarginTop_;
    }
    bool getAutoMarginRight() const {
        return autoMarginRight_;
    }
    bool getAutoMarginBottom() const {
        return autoMarginBottom_;
    }

    size_t getCursorUtf8() const {
        return cursorUtf8_;
    }
    size_t getCursorUtf16() const {
        return boundaryMap_.utf8ToUtf16(cursorUtf8_);
    }
    ::skia::textlayout::Affinity getAffinity() const {
        return affinity_;
    }
    void setCursorUtf8(size_t utf8Offset, ::skia::textlayout::Affinity affinity);

    size_t utf8ToUtf16(size_t utf8Offset) const {
        return boundaryMap_.utf8ToUtf16(utf8Offset);
    }
    size_t utf16ToUtf8(size_t utf16Offset) const {
        return boundaryMap_.utf16ToUtf8(utf16Offset);
    }
    size_t snapUtf8(size_t utf8Offset, TextBoundarySnapMode mode) const {
        return boundaryMap_.snapUtf8(utf8Offset, mode);
    }

    void insertText(const char* text, size_t length);
    bool setComposition(const char* text, size_t length);
    bool commitComposition(const char* text, size_t length);
    bool clearComposition();
    bool hasComposition() const {
        return !compositionText_.empty();
    }
    EditableTextSelection getSelection() const;
    bool hasSelection() const;
    bool setSelectionUtf8(size_t anchorUtf8,
                          size_t focusUtf8,
                          ::skia::textlayout::Affinity anchorAffinity,
                          ::skia::textlayout::Affinity focusAffinity);
    bool clearSelection();
    bool selectAll();
    bool deleteBackward();
    bool deleteForward();
    bool deleteWordBackward();
    bool deleteWordForward();
    bool movePreviousWord(bool extendSelection = false);
    // stopAtWordEnd: macOS style (Alt+Right) moves to the end of the word instead of the next word start.
    bool moveNextWord(bool extendSelection = false, bool stopAtWordEnd = false);
    bool movePageUp(bool extendSelection = false);
    bool movePageDown(bool extendSelection = false);
    bool selectWordAt(SkScalar x, SkScalar y);
    bool selectParagraphAt(SkScalar x, SkScalar y);
    bool movePrevious(bool extendSelection = false);
    bool moveNext(bool extendSelection = false);
    bool moveUp(bool extendSelection = false);
    bool moveDown(bool extendSelection = false);
    bool moveLineStart(bool extendSelection = false);
    bool moveLineEnd(bool extendSelection = false);
    bool moveDocumentStart(bool extendSelection = false);
    bool moveDocumentEnd(bool extendSelection = false);
    bool hitTest(SkScalar x, SkScalar y, bool extendSelection = false);
    bool undo();
    bool redo();
    void breakUndoGroup();

    void ensureCaretVisible();
    bool scrollByX(SkScalar delta);
    bool scrollByY(SkScalar delta);
    EditableTextCaretRect getCaretRect();
    EditableTextCaretRect getCompositionRect();
    std::vector<EditableTextCaretRect> getSelectionRects();
    EditableTextMetrics getMetrics();
    size_t getLineCount();
    bool getLineMetrics(size_t lineNumber, EditableTextLineMetrics& metrics);

    void paint(SkCanvas* canvas, SkScalar x, SkScalar y, SkScalar width, SkScalar height);
    std::unique_ptr<EditableTextDrawSnapshot> createDrawSnapshot();

private:
    ::skia::textlayout::ParagraphStyle paragraphStyle_;
    ::skia::textlayout::TextStyle textStyle_;
    TextStyle textStyleDeclaration_;
    TextBoundaryMap boundaryMap_;
    std::shared_ptr<::skia::textlayout::Paragraph> paragraph_;
    SkScalar noWrapMeasuredWidth_ = 0.0f;
    size_t cursorUtf8_ = 0;
    ::skia::textlayout::Affinity affinity_ = ::skia::textlayout::Affinity::kDownstream;
    SkScalar viewportWidth_ = 1.0f;
    SkScalar viewportHeight_ = 1.0f;
    SkScalar scrollX_ = 0.0f;
    SkScalar scrollY_ = 0.0f;
    SkScalar caretWidth_ = 2.0f;
    SkColor caretColor_ = SK_ColorWHITE;
    SkColor selectionColor_ = SkColorSetARGB(0x66, 0x33, 0x7D, 0xFF);
    bool caretVisible_ = true;
    bool softWrap_ = true;
    int paragraphDirectionMode_ = 0;
    bool focused_ = true;
    bool singleLineInput_ = true;
    bool maskInput_ = false;
    bool autoMarginLeft_ = false;
    bool autoMarginTop_ = false;
    bool autoMarginRight_ = false;
    bool autoMarginBottom_ = false;
    bool paragraphDirty_ = true;
    bool paintParagraphDirty_ = true;
    bool selectionRectsDirty_ = true;
    bool lineCacheDirty_ = true;
    bool caretGeometryDirty_ = true;
    mutable bool displayCacheDirty_ = true;
    TextOverflow textOverflow_ = TextOverflow::Clip;
    std::string ellipsisText_ = "\xE2\x80\xA6";
    std::string maskText_ = "*";
    std::string compositionText_;
    size_t selectionAnchorUtf8_ = 0;
    size_t selectionFocusUtf8_ = 0;
    ::skia::textlayout::Affinity selectionAnchorAffinity_ = ::skia::textlayout::Affinity::kDownstream;
    ::skia::textlayout::Affinity selectionFocusAffinity_ = ::skia::textlayout::Affinity::kDownstream;
    std::shared_ptr<::skia::textlayout::Paragraph> paintParagraphCache_;
    std::shared_ptr<const std::vector<EditableTextCaretRect>> selectionRectsCache_;

    enum class EditKind {
        Typing,
        DeleteBackward,
        DeleteForward,
        DeleteSelection,
        ReplaceSelection,
        ImeCommit,
    };

    struct EditState {
        std::string text;
        size_t cursorUtf8 = 0;
        ::skia::textlayout::Affinity affinity = ::skia::textlayout::Affinity::kDownstream;
        size_t selectionAnchorUtf8 = 0;
        size_t selectionFocusUtf8 = 0;
        ::skia::textlayout::Affinity selectionAnchorAffinity = ::skia::textlayout::Affinity::kDownstream;
        ::skia::textlayout::Affinity selectionFocusAffinity = ::skia::textlayout::Affinity::kDownstream;
    };

    struct EditGroup {
        EditState before;
        EditState after;
        EditKind kind = EditKind::Typing;
        std::chrono::steady_clock::time_point updatedAt;
    };

    std::vector<EditGroup> undoStack_;
    std::vector<EditGroup> redoStack_;
    bool undoMergeBarrier_ = true;
    SkScalar preferredCaretX_ = std::numeric_limits<SkScalar>::quiet_NaN();

    static std::string sanitizePlainText(const char* text, size_t length);

    struct DisplayTextState {
        std::string text;
        std::vector<size_t> committedUtf8ForDisplayUtf8;
        std::vector<size_t> displayUtf8ForCommittedUtf8;
        size_t compositionStartUtf8 = 0;
        size_t compositionEndUtf8 = 0;

        size_t committedUtf8FromDisplay(size_t displayUtf8) const;
        size_t displayUtf8FromCommitted(size_t committedUtf8) const;
    };

    struct CachedLineInfo {
        size_t startUtf8 = 0;
        size_t endUtf8 = 0;
        size_t endIncludingNewlineUtf8 = 0;
        size_t monotonicEndIncUtf8 = 0;
        size_t startUtf16 = 0;
        size_t endUtf16 = 0;
        size_t endExcludingWhitespaceUtf16 = 0;
        size_t endIncludingNewlineUtf16 = 0;
        double ascent = 0.0;
        double descent = 0.0;
        double unscaledAscent = 0.0;
        double height = 0.0;
        double width = 0.0;
        double left = 0.0;
        double baseline = 0.0;
        double top = 0.0;
        double bottom = 0.0;
        double maxBottomSoFar = 0.0;
        double minTopFromHere = 0.0;
        size_t lineNumber = 0;
        bool hardBreak = false;
    };

    struct CaretCacheKey {
        size_t cursorUtf8 = 0;
        int32_t affinity = 0;
        SkScalar caretWidth = 0.0f;
        SkScalar viewportWidth = 0.0f;
        SkScalar viewportHeight = 0.0f;
        uint8_t autoMarginMask = 0;
        bool hasComposition = false;

        bool operator==(const CaretCacheKey& other) const {
            return cursorUtf8 == other.cursorUtf8 && affinity == other.affinity && caretWidth == other.caretWidth &&
                   viewportWidth == other.viewportWidth && viewportHeight == other.viewportHeight &&
                   autoMarginMask == other.autoMarginMask && hasComposition == other.hasComposition;
        }
    };

    mutable DisplayTextState cachedDisplayState_;
    mutable TextBoundaryMap cachedDisplayBoundaryMap_;
    std::vector<CachedLineInfo> lineCache_;
    CaretCacheKey caretCacheKey_;
    EditableTextCaretRect caretRectCache_;
    EditableTextCaretRect compositionRectCache_;

    void configureInputParagraphMetrics();
    void markParagraphDirty();
    void markLayoutDirty();
    void markEllipsisParagraphDirty();
    void markVisualGeometryDirty();
    void markCaretGeometryDirty();
    void markSelectionStateDirty();
    void markSelectionRectsDirty();
    bool hasIdentityDisplayMapping() const;
    void ensureDisplayCache() const;
    const std::string& activeDisplayText() const;
    const TextBoundaryMap& activeDisplayBoundaryMap() const;
    size_t displayUtf8FromCommitted(size_t committedUtf8) const;
    void ensureLineCache();
    void ensureCaretGeometryCache();
    CaretCacheKey currentCaretCacheKey() const;
    void rebuildParagraphIfNeeded();
    std::unique_ptr<::skia::textlayout::Paragraph> buildParagraph() const;
    std::unique_ptr<::skia::textlayout::Paragraph>
    buildParagraphForText(const std::string& text, size_t utf16Length, bool ellipsize) const;
    std::unique_ptr<::skia::textlayout::Paragraph> buildPaintParagraph() const;
    std::shared_ptr<::skia::textlayout::Paragraph> getPaintParagraphSnapshot();
    std::shared_ptr<const std::vector<EditableTextCaretRect>> getSelectionRectsSnapshot();
    std::vector<EditableTextCaretRect> buildSelectionRects();
    bool shouldUseEllipsisDisplay() const;
    bool shouldClipDisplayToViewport() const;
    EditableTextMetrics metricsForParagraph(::skia::textlayout::Paragraph* paragraph,
                                        SkScalar scrollX,
                                        SkScalar scrollY,
                                        SkScalar contentWidth) const;
    std::string displayText() const;
    DisplayTextState displayTextState() const;
    TextBoundaryMap displayBoundaryMap() const;
    size_t displayCaretUtf8() const;
    size_t displayCompositionStartUtf8() const;
    size_t displayCompositionEndUtf8() const;
    size_t compositionStartUtf8() const;
    size_t compositionReplacedEndUtf8() const;
    size_t committedUtf8FromDisplay(size_t displayUtf8) const;
    EditableTextCaretRect getCaretRectForDisplayOffset(size_t displayUtf8);
    std::vector<EditableTextCaretRect> getRectsForCommittedRange(size_t startUtf8, size_t endUtf8);
    bool resolveLineMetricsForDisplayUtf8(size_t displayUtf8,
                                          ::skia::textlayout::Affinity affinity,
                                          CachedLineInfo& lineMetrics,
                                          int& lineNumber);
    bool getLineMetricsAt(int lineNumber, CachedLineInfo& lineMetrics);
    size_t displayUtf8ForLineX(int lineNumber, SkScalar x, ::skia::textlayout::Affinity& affinity);
    SkScalar
    caretXForDisplayOffset(size_t displayUtf8, const CachedLineInfo& lineMetrics, const TextBoundaryMap& displayMap);
    bool moveToUtf8(size_t targetUtf8,
                    ::skia::textlayout::Affinity targetAffinity,
                    bool extendSelection,
                    bool resetPreferredCaretX);
    bool moveVertical(int lineDelta, bool extendSelection, bool clampToDocument = false);
    size_t committedUtf8AtPoint(SkScalar x, SkScalar y, ::skia::textlayout::Affinity& affinity);
    bool movePage(int direction, bool extendSelection);
    bool deleteRangeUtf8(size_t start, size_t end);
    size_t selectionStartUtf8() const;
    size_t selectionEndUtf8() const;
    SkScalar visualOffsetX();
    SkScalar visualOffsetXForParagraph(::skia::textlayout::Paragraph* paragraph) const;
    SkScalar visualContentWidthForParagraph(::skia::textlayout::Paragraph* paragraph) const;
    SkScalar visualOffsetY();
    SkScalar visualOffsetYForParagraph(::skia::textlayout::Paragraph* paragraph) const;
    SkScalar contentHeight();
    SkScalar maxScrollY();
    EditableTextCaretRect activeEnsureVisibleRect();
    void ensureRectVisible(const EditableTextCaretRect& rect);
    bool resetSelectionToCursor();
    void resetPreferredCaretX();
    bool replaceSelectionWith(std::string replacement);
    bool deleteSelection();
    SkScalar contentWidth();
    void replaceText(std::string text, size_t requestedCursor);
    EditState captureEditState() const;
    void restoreEditState(const EditState& state);
    void recordEdit(const EditState& before, EditKind kind);
    void clearEditHistory();
    bool canMergeEdit(const EditGroup& group,
                      EditKind kind,
                      const EditState& before,
                      std::chrono::steady_clock::time_point now) const;
    void pruneEditHistory(std::vector<EditGroup>& stack);
    static bool isMergeableEditKind(EditKind kind);
    static bool editStateEquals(const EditState& left, const EditState& right);
    static size_t editStateByteCost(const EditState& state);
    static size_t editGroupByteCost(const EditGroup& group);
    static size_t editHistoryByteCost(const std::vector<EditGroup>& stack);
    void markCompositionDirty();
};

class MILESTRO_API EditableTextDrawSnapshot {
public:
    EditableTextDrawSnapshot(std::shared_ptr<::skia::textlayout::Paragraph> paragraph,
                         EditableTextCaretRect caretRect,
                         EditableTextMetrics metrics,
                         EditableTextCaretRect compositionRect,
                         std::shared_ptr<const std::vector<EditableTextCaretRect>> selectionRects,
                         SkScalar caretWidth,
                         SkScalar visualOffsetX,
                         SkScalar visualOffsetY,
                         SkColor caretColor,
                         SkColor selectionColor,
                         bool caretVisible,
                         bool compositionVisible,
                         bool clipToViewport);

    void paint(SkCanvas* canvas, SkScalar x, SkScalar y, SkScalar width, SkScalar height) const;
    void paint(SkCanvas* canvas,
               SkScalar x,
               SkScalar y,
               SkScalar width,
               SkScalar height,
               SkScalar presentationOffsetX,
               SkScalar presentationOffsetY) const;

private:
    std::shared_ptr<::skia::textlayout::Paragraph> paragraph_;
    EditableTextCaretRect caretRect_;
    EditableTextMetrics metrics_;
    EditableTextCaretRect compositionRect_;
    std::shared_ptr<const std::vector<EditableTextCaretRect>> selectionRects_;
    SkScalar caretWidth_ = 1.0f;
    SkScalar visualOffsetX_ = 0.0f;
    SkScalar visualOffsetY_ = 0.0f;
    SkColor caretColor_ = SK_ColorWHITE;
    SkColor selectionColor_ = SkColorSetARGB(0x66, 0x33, 0x7D, 0xFF);
    bool caretVisible_ = false;
    bool compositionVisible_ = false;
    bool clipToViewport_ = true;
};

} // namespace milestro::skia::textlayout

#endif // MILESTRO_SKIA_TEXTLAYOUT_EDITABLETEXT_H
