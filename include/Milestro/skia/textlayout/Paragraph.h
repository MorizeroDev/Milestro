#ifndef MILESTRO_SKIA_TEXTLAYOUT_PARAGRAPH_H
#define MILESTRO_SKIA_TEXTLAYOUT_PARAGRAPH_H

#include "../unicode/Unicode.h"
#include "FontCollection.h"
#include "Milestro/game/milestro_game_types.h"
#include "Milestro/skia/Canvas.h"
#include "Milestro/skia/Path.h"
#include "Milestro/util/milestro_serializerable.h"
#include "ParagraphStyle.h"
#include "TextStyle.h"
#include "modules/skparagraph/include/ParagraphBuilder.h"

#include <atomic>

namespace milestro::skia::textlayout {

class MILESTRO_API Paragraph {
public:
    explicit Paragraph(std::unique_ptr<::skia::textlayout::Paragraph> paragraph) {
        this->paragraph = std::move(paragraph);
    }

    void retain() const {
        refCount.fetch_add(1, std::memory_order_relaxed);
    }

    void release() const {
        if (refCount.fetch_sub(1, std::memory_order_acq_rel) == 1) {
            delete const_cast<Paragraph*>(this);
        }
    }

    void layout(SkScalar width) {
        paragraph->layout(width);
    }

    void layoutWithInlineExtent(SkScalar inlineExtent) {
        paragraph->layoutWithInlineExtent(inlineExtent);
    }

    ::skia::textlayout::WritingMode getWritingMode() const {
        return paragraph->getWritingMode();
    }

    bool isVertical() const {
        return paragraph->isVertical();
    }

    const ::skia::textlayout::ParagraphLayoutMetrics& getLayoutMetrics() const {
        return paragraph->getLayoutMetrics();
    }

    SkScalar getHeight() const {
        return paragraph->getHeight();
    }

    SkScalar getLongestLine() const {
        return paragraph->getLongestLine();
    }

    SkScalar getMinIntrinsicWidth() const {
        return paragraph->getMinIntrinsicWidth();
    }

    SkScalar getMaxIntrinsicWidth() const {
        return paragraph->getMaxIntrinsicWidth();
    }

    SkScalar resolveNoWrapContentWidth(size_t utf16Length) const;

    bool hitTestRange(size_t startUtf16, size_t endUtf16, SkScalar x, SkScalar y) const;

    bool getPositionAtUtf16(size_t utf16, SkPoint& position) const;

    uint64_t getRectsForPlaceholders(void* context, MilestroSkiaTextlayoutParagraphRectCallback callback) const;

    uint64_t forEachRectInRange(size_t startUtf16,
                                size_t endUtf16,
                                void* context,
                                MilestroSkiaTextlayoutParagraphRectCallback callback) const;

    uint64_t forEachInlineRectInRange(size_t startUtf16,
                                      size_t endUtf16,
                                      bool excludePlaceholders,
                                      void* context,
                                      MilestroSkiaTextlayoutParagraphRectCallback callback) const;

    /** One grapheme cluster; offsets are UTF-16 code units. */
    struct GlyphInfoResult {
        SkRect bounds = SkRect::MakeEmpty();
        size_t startUtf16 = 0;
        size_t endUtf16 = 0;
        int32_t direction = 1;
        bool isEllipsis = false;
    };

    /** Physical boxes (with text direction) covering [startUtf16, endUtf16). */
    uint64_t forEachTextBoxInRange(size_t startUtf16,
                                   size_t endUtf16,
                                   int32_t heightStyle,
                                   int32_t widthStyle,
                                   void* context,
                                   MilestroSkiaTextlayoutParagraphTextBoxCallback callback) const;

    bool getGlyphInfoAtUtf16(size_t utf16, GlyphInfoResult& result) const;

    /** Nearest grapheme cluster to a point; `exact` reports whether the point is inside its box. */
    bool getClosestGlyphInfoAt(SkScalar x, SkScalar y, GlyphInfoResult& result, bool& exact) const;

    bool getGlyphPositionAtCoordinate(SkScalar x, SkScalar y, int32_t& position, int32_t& affinity) const;

    bool getWordBoundaryUtf16(size_t utf16, size_t& start, size_t& end) const;

    /** Horizontal layouts only. */
    size_t getLineCount() const;

    struct LineMetricsResult {
        size_t startUtf16 = 0;
        size_t endUtf16 = 0;
        size_t endExcludingWhitespaceUtf16 = 0;
        size_t endIncludingNewlineUtf16 = 0;
        bool hardBreak = false;
        SkScalar left = 0;
        SkScalar baseline = 0;
        SkScalar ascent = 0;
        SkScalar descent = 0;
        SkScalar width = 0;
        SkScalar height = 0;
    };

    bool getLineMetricsAt(size_t lineIndex, LineMetricsResult& result) const;

    int32_t getLineNumberAtUtf16(size_t utf16) const;

    uint64_t splitGlyph(SkScalar x,
                        SkScalar y,
                        void* context,
                        MilestroSkiaTextlayoutParagraphSplitGlyphCallback callback = nullptr);

    int64_t toSDF(int sdfWidth, int sdfHeight, SkScalar sdfScale, SkScalar x, SkScalar y, uint8_t* distanceField);

    milestro::skia::Path* toPath(SkScalar x, SkScalar y);

    void paint(milestro::skia::Canvas* canvas, SkScalar x, SkScalar y) {
        paint(canvas->unwrap(), x, y);
    }

    void paint(SkCanvas* canvas, SkScalar x, SkScalar y) {
        paragraph->paint(canvas, x, y);
    }

    void paintRevealed(milestro::skia::Canvas* canvas,
                       SkScalar x,
                       SkScalar y,
                       float revealedGraphemes,
                       float fadeGraphemes,
                       SkScalar fadeOffsetY) {
        paintRevealed(canvas->unwrap(), x, y, revealedGraphemes, fadeGraphemes, fadeOffsetY);
    }

    void paintRevealed(SkCanvas* canvas,
                       SkScalar x,
                       SkScalar y,
                       float revealedGraphemes,
                       float fadeGraphemes,
                       SkScalar fadeOffsetY) {
        paragraph->paintRevealed(canvas, x, y, revealedGraphemes, fadeGraphemes, fadeOffsetY);
    }

    void paintRevealed(SkCanvas* canvas,
                       SkScalar x,
                       SkScalar y,
                       const ::skia::textlayout::Paragraph::RevealParams& params) {
        paragraph->paintRevealed(canvas, x, y, params);
    }

    void paintRevealed(::skia::textlayout::ParagraphPainter* painter,
                       SkScalar x,
                       SkScalar y,
                       const ::skia::textlayout::Paragraph::RevealParams& params) {
        paragraph->paintRevealed(painter, x, y, params);
    }

    void paintRevealed(::skia::textlayout::ParagraphPainter* painter,
                       SkScalar x,
                       SkScalar y,
                       float revealedGraphemes,
                       float fadeGraphemes,
                       SkScalar fadeOffsetY) {
        paragraph->paintRevealed(painter, x, y, revealedGraphemes, fadeGraphemes, fadeOffsetY);
    }

    size_t getGraphemeCount() const {
        return paragraph->getGraphemeCount();
    }

    bool getGraphemeUtf16Range(size_t graphemeIndex, size_t& startUtf16, size_t& endUtf16) const {
        return paragraph->getGraphemeUtf16Range(graphemeIndex, startUtf16, endUtf16);
    }

    size_t getGraphemeIndexAtUtf16(size_t utf16Offset) const {
        return paragraph->getGraphemeIndexAtUtf16(utf16Offset);
    }

    ::skia::textlayout::Paragraph* unwrap() {
        return paragraph.get();
    }

    MILESTRO_DECLARE_NON_COPYABLE(Paragraph)

private:
    std::unique_ptr<::skia::textlayout::Paragraph> paragraph;
    mutable std::atomic<int32_t> refCount{1};

    SkPath generateToSkPath(SkScalar x, SkScalar y);
};
} // namespace milestro::skia::textlayout
#endif //MILESTRO_SKIA_TEXTLAYOUT_PARAGRAPH_H
