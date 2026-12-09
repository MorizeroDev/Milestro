#include "Milestro/skia/textlayout/Paragraph.h"
#include "Milestro/skia/Font.h"
#include "Milestro/skia/Path.h"
#include "Milestro/skia/textlayout/NoWrapLayout.h"
#include "modules/skparagraph/src/ParagraphImpl.h"
#include <include/core/SkPathBuilder.h>
#include <src/core/SkDistanceFieldGen.h>
#include <src/gpu/ganesh/GrDistanceFieldGenFromVector.h>

#include <algorithm>
#include <cmath>
#include <limits>
#include <stdexcept>

using namespace milestro::skia::textlayout;
using namespace milestro::skia;

SkScalar Paragraph::resolveNoWrapContentWidth(size_t utf16Length) const {
    if (paragraph != nullptr && paragraph->isVertical()) {
        throw std::logic_error("vertical-rl does not support no-wrap width probing; use getLayoutMetrics()");
    }
    return ResolveNoWrapContentWidth(paragraph.get(), utf16Length);
}

bool Paragraph::hitTestRange(size_t startUtf16, size_t endUtf16, SkScalar x, SkScalar y) const {
    if (paragraph == nullptr || endUtf16 <= startUtf16 || endUtf16 > std::numeric_limits<unsigned>::max() ||
        !std::isfinite(x) || !std::isfinite(y)) {
        return false;
    }

    const auto boxes = paragraph->getRectsForRange(static_cast<unsigned>(startUtf16),
                                                   static_cast<unsigned>(endUtf16),
                                                   ::skia::textlayout::RectHeightStyle::kTight,
                                                   ::skia::textlayout::RectWidthStyle::kTight);
    for (const auto& box: boxes) {
        if (box.rect.width() > 0 && box.rect.height() > 0 && box.rect.contains(x, y)) {
            return true;
        }
    }

    return false;
}

bool Paragraph::getPositionAtUtf16(size_t utf16, SkPoint& position) const {
    if (paragraph == nullptr || utf16 > std::numeric_limits<unsigned>::max()) {
        return false;
    }

    const auto offset = static_cast<unsigned>(utf16);
    if (offset < std::numeric_limits<unsigned>::max()) {
        const auto following = paragraph->getRectsForRange(offset,
                                                           offset + 1,
                                                           ::skia::textlayout::RectHeightStyle::kTight,
                                                           ::skia::textlayout::RectWidthStyle::kTight);
        for (const auto& box: following) {
            if (box.rect.height() <= 0) {
                continue;
            }
            const bool rtl = box.direction == ::skia::textlayout::TextDirection::kRtl;
            const bool verticalLr = paragraph->getWritingMode() == ::skia::textlayout::WritingMode::kVerticalLr;
            const auto x = paragraph->isVertical() ? (verticalLr ? box.rect.left() : box.rect.right())
                                                   : (rtl ? box.rect.right() : box.rect.left());
            position = SkPoint::Make(x, box.rect.top());
            return true;
        }
    }

    if (offset > 0) {
        const auto previous = paragraph->getRectsForRange(offset - 1,
                                                          offset,
                                                          ::skia::textlayout::RectHeightStyle::kTight,
                                                          ::skia::textlayout::RectWidthStyle::kTight);
        for (const auto& box: previous) {
            if (box.rect.height() <= 0) {
                continue;
            }
            const bool rtl = box.direction == ::skia::textlayout::TextDirection::kRtl;
            const bool verticalLr = paragraph->getWritingMode() == ::skia::textlayout::WritingMode::kVerticalLr;
            const auto x = paragraph->isVertical() ? (verticalLr ? box.rect.right() : box.rect.left())
                                                   : (rtl ? box.rect.left() : box.rect.right());
            position = SkPoint::Make(x, box.rect.top());
            return true;
        }
    }

    if (paragraph->isVertical()) {
        const auto& metrics = paragraph->getLayoutMetrics();
        const bool verticalLr = paragraph->getWritingMode() == ::skia::textlayout::WritingMode::kVerticalLr;
        for (const auto& column: metrics.columns) {
            if (utf16 < column.utf16Start || utf16 > column.utf16EndIncludingNewline) {
                continue;
            }
            const auto& bounds = column.physicalBounds;
            if (!std::isfinite(bounds.left()) || !std::isfinite(bounds.top()) || !std::isfinite(bounds.right())) {
                continue;
            }
            const auto startEdge = verticalLr ? bounds.left() : bounds.right();
            const auto endEdge = verticalLr ? bounds.right() : bounds.left();
            const auto x = utf16 == column.utf16Start ? startEdge : endEdge;
            position = SkPoint::Make(x, bounds.top());
            return true;
        }
        return false;
    }

    ::skia::textlayout::LineMetrics lineMetrics;
    if (utf16 == 0 && paragraph->getLineMetricsAt(0, &lineMetrics) && std::isfinite(lineMetrics.fLeft) &&
        std::isfinite(lineMetrics.fWidth) && std::isfinite(lineMetrics.fBaseline) &&
        std::isfinite(lineMetrics.fAscent)) {
        position = SkPoint::Make(static_cast<SkScalar>(lineMetrics.fLeft),
                                 static_cast<SkScalar>(lineMetrics.fBaseline - lineMetrics.fAscent));
        return true;
    }

    return false;
}

uint64_t Paragraph::forEachRectInRange(size_t startUtf16,
                                       size_t endUtf16,
                                       void* context,
                                       MilestroSkiaTextlayoutParagraphRectCallback callback) const {
    if (callback == nullptr) {
        return -1;
    }
    if (paragraph == nullptr || endUtf16 <= startUtf16 || endUtf16 > std::numeric_limits<unsigned>::max()) {
        return 0;
    }

    const auto boxes = paragraph->getRectsForRange(static_cast<unsigned>(startUtf16),
                                                   static_cast<unsigned>(endUtf16),
                                                   ::skia::textlayout::RectHeightStyle::kTight,
                                                   ::skia::textlayout::RectWidthStyle::kTight);
    for (const auto& box: boxes) {
        if (box.rect.width() > 0 && box.rect.height() > 0) {
            callback(context, box.rect.left(), box.rect.top(), box.rect.right(), box.rect.bottom());
        }
    }

    return 0;
}

uint64_t Paragraph::forEachInlineRectInRange(size_t startUtf16,
                                             size_t endUtf16,
                                             void* context,
                                             MilestroSkiaTextlayoutParagraphRectCallback callback) const {
    if (callback == nullptr) {
        return -1;
    }
    if (paragraph == nullptr || endUtf16 <= startUtf16 || endUtf16 > std::numeric_limits<unsigned>::max()) {
        return 0;
    }

    const auto boxes = paragraph->isVertical()
                               ? static_cast<::skia::textlayout::ParagraphImpl*>(paragraph.get())
                                         ->getVerticalRectsForRange(static_cast<unsigned>(startUtf16),
                                                                    static_cast<unsigned>(endUtf16),
                                                                    true)
                               : paragraph->getRectsForRange(static_cast<unsigned>(startUtf16),
                                                             static_cast<unsigned>(endUtf16),
                                                             ::skia::textlayout::RectHeightStyle::kTight,
                                                             ::skia::textlayout::RectWidthStyle::kTight);
    for (const auto& box: boxes) {
        if (box.rect.width() > 0 && box.rect.height() > 0) {
            callback(context, box.rect.left(), box.rect.top(), box.rect.right(), box.rect.bottom());
        }
    }

    return 0;
}

uint64_t Paragraph::forEachTextBoxInRange(size_t startUtf16,
                                          size_t endUtf16,
                                          int32_t heightStyle,
                                          int32_t widthStyle,
                                          void* context,
                                          MilestroSkiaTextlayoutParagraphTextBoxCallback callback) const {
    if (callback == nullptr) {
        return -1;
    }
    if (paragraph == nullptr || endUtf16 <= startUtf16 || endUtf16 > std::numeric_limits<unsigned>::max()) {
        return 0;
    }
    if (heightStyle < static_cast<int32_t>(::skia::textlayout::RectHeightStyle::kTight) ||
        heightStyle > static_cast<int32_t>(::skia::textlayout::RectHeightStyle::kStrut) ||
        widthStyle < static_cast<int32_t>(::skia::textlayout::RectWidthStyle::kTight) ||
        widthStyle > static_cast<int32_t>(::skia::textlayout::RectWidthStyle::kMax)) {
        return -1;
    }

    const auto boxes = paragraph->getRectsForRange(static_cast<unsigned>(startUtf16),
                                                   static_cast<unsigned>(endUtf16),
                                                   static_cast<::skia::textlayout::RectHeightStyle>(heightStyle),
                                                   static_cast<::skia::textlayout::RectWidthStyle>(widthStyle));
    for (const auto& box: boxes) {
        if (box.rect.width() > 0 && box.rect.height() > 0) {
            callback(context,
                     box.rect.left(),
                     box.rect.top(),
                     box.rect.right(),
                     box.rect.bottom(),
                     static_cast<int32_t>(box.direction));
        }
    }
    return 0;
}

namespace {
void FillGlyphInfo(const ::skia::textlayout::Paragraph::GlyphInfo& info, Paragraph::GlyphInfoResult& result) {
    result.bounds = info.fGraphemeLayoutBounds;
    result.startUtf16 = info.fGraphemeClusterTextRange.start;
    result.endUtf16 = info.fGraphemeClusterTextRange.end;
    result.direction = static_cast<int32_t>(info.fDirection);
    result.isEllipsis = info.fIsEllipsis;
}
} // namespace

bool Paragraph::getGlyphInfoAtUtf16(size_t utf16, GlyphInfoResult& result) const {
    if (paragraph == nullptr) {
        return false;
    }
    ::skia::textlayout::Paragraph::GlyphInfo info;
    if (!paragraph->getGlyphInfoAtUTF16Offset(utf16, &info)) {
        return false;
    }
    FillGlyphInfo(info, result);
    return true;
}

bool Paragraph::getClosestGlyphInfoAt(SkScalar x, SkScalar y, GlyphInfoResult& result, bool& exact) const {
    exact = false;
    if (paragraph == nullptr || !std::isfinite(x) || !std::isfinite(y)) {
        return false;
    }
    ::skia::textlayout::Paragraph::GlyphInfo info;
    if (!paragraph->getClosestUTF16GlyphInfoAt(x, y, &info)) {
        return false;
    }
    FillGlyphInfo(info, result);
    exact = result.bounds.contains(x, y);
    return true;
}

bool Paragraph::getGlyphPositionAtCoordinate(SkScalar x, SkScalar y, int32_t& position, int32_t& affinity) const {
    if (paragraph == nullptr || !std::isfinite(x) || !std::isfinite(y)) {
        return false;
    }
    const auto result = paragraph->getGlyphPositionAtCoordinate(x, y);
    position = result.position;
    affinity = static_cast<int32_t>(result.affinity);
    return true;
}

bool Paragraph::getWordBoundaryUtf16(size_t utf16, size_t& start, size_t& end) const {
    if (paragraph == nullptr || utf16 > std::numeric_limits<unsigned>::max()) {
        return false;
    }
    // This SkParagraph fork resolves word boundaries in UTF-16 code units.
    const auto range = paragraph->getWordBoundary(static_cast<unsigned>(utf16));
    start = range.start;
    end = range.end;
    return true;
}

size_t Paragraph::getLineCount() const {
    if (paragraph == nullptr || paragraph->isVertical()) {
        return 0;
    }
    return paragraph->lineNumber();
}

bool Paragraph::getLineMetricsAt(size_t lineIndex, LineMetricsResult& result) const {
    if (paragraph == nullptr || paragraph->isVertical() ||
        lineIndex > static_cast<size_t>(std::numeric_limits<int>::max())) {
        return false;
    }
    ::skia::textlayout::LineMetrics metrics;
    if (!paragraph->getLineMetricsAt(static_cast<int>(lineIndex), &metrics)) {
        return false;
    }
    // This SkParagraph fork reports line ranges in UTF-16 code units already.
    result.startUtf16 = metrics.fStartIndex;
    result.endUtf16 = metrics.fEndIndex;
    result.endExcludingWhitespaceUtf16 = metrics.fEndExcludingWhitespaces;
    result.endIncludingNewlineUtf16 = metrics.fEndIncludingNewline;
    result.hardBreak = metrics.fHardBreak;
    result.left = static_cast<SkScalar>(metrics.fLeft);
    result.baseline = static_cast<SkScalar>(metrics.fBaseline);
    result.ascent = static_cast<SkScalar>(metrics.fAscent);
    result.descent = static_cast<SkScalar>(metrics.fDescent);
    result.width = static_cast<SkScalar>(metrics.fWidth);
    result.height = static_cast<SkScalar>(metrics.fHeight);
    return true;
}

int32_t Paragraph::getLineNumberAtUtf16(size_t utf16) const {
    if (paragraph == nullptr || paragraph->isVertical()) {
        return -1;
    }
    return paragraph->getLineNumberAtUTF16Offset(utf16);
}

uint64_t Paragraph::getRectsForPlaceholders(void* context, MilestroSkiaTextlayoutParagraphRectCallback callback) const {
    if (callback == nullptr || paragraph == nullptr) {
        return -1;
    }
    for (const auto& box: paragraph->getRectsForPlaceholders()) {
        if (box.rect.width() > 0 && box.rect.height() > 0) {
            callback(context, box.rect.left(), box.rect.top(), box.rect.right(), box.rect.bottom());
        }
    }
    return 0;
}

uint64_t Paragraph::splitGlyph(SkScalar x,
                               SkScalar y,
                               void* context,
                               MilestroSkiaTextlayoutParagraphSplitGlyphCallback callback) {
    if (callback == nullptr) {
        return -1;
    }

    if (paragraph != nullptr && paragraph->isVertical()) {
        // The callback protocol can only describe upright horizontal glyphs. Reject
        // before emitting any partial callback rather than fabricating horizontal data.
        return -1;
    }

    SkPoint textRenderLeftTop = SkPoint::Make(x, y);
    paragraph->extendedVisit([&](int lineNumber, const ::skia::textlayout::Paragraph::ExtendedVisitorInfo* info) {
        if (info == nullptr) {
            return;
        }
        SkPoint origin = info->origin;
        milestro::skia::Font font(info->font);
        auto advance = info->advance;

        for (int i = 0; i < info->count; ++i) {
            SkGlyphID glyphId = info->glyphs[i];
            SkPoint position = info->positions[i];
            auto glyphPosition = position + origin + textRenderLeftTop;
            SkRect bound = info->bounds[i];
            bound = bound.makeOffset(glyphPosition);

            callback(context,
                     glyphId,
                     &font,
                     bound.left(),
                     bound.top(),
                     bound.right(),
                     bound.bottom(),
                     advance.width(),
                     advance.height());
        }
    });

    return 0;
}

int64_t
Paragraph::toSDF(int sdfWidth, int sdfHeight, SkScalar sdfScale, SkScalar x, SkScalar y, uint8_t* distanceField) {
    auto fullPath = generateToSkPath(x, y);
    SkPaint paint;

    SkMatrix dfMatrix = SkMatrix::Scale(sdfScale, sdfScale);
    SkPath xformPath = fullPath.makeTransform(dfMatrix);

    Canvas canvas(sdfWidth, sdfHeight, nullptr, true);
    SkCanvas* skCanvas = canvas.unwrap();
    skCanvas->drawPath(xformPath, paint);
    SkPixmap pixmap;
    if (!skCanvas->peekPixels(&pixmap)) {
        return false;
    }
    //#ifdef MILESTRO_USE_CLI
    //    canvas.SaveToPng("toSDF.png");
    //#endif

    return SkGenerateDistanceFieldFromA8Image(distanceField, pixmap.addr8(), sdfWidth, sdfHeight, sdfWidth) ? 0 : -1;
}

Path* Paragraph::toPath(SkScalar x, SkScalar y) {
    auto fullPath = generateToSkPath(x, y);
    return new Path(std::move(fullPath));
}

SkPath Paragraph::generateToSkPath(SkScalar x, SkScalar y) {
    SkPathBuilder fullPath;
    SkPoint textRenderLeftTop = SkPoint::Make(x, y);
    paragraph->extendedVisit([&](int lineNumber, const ::skia::textlayout::Paragraph::ExtendedVisitorInfo* info) {
        if (info == nullptr) {
            return;
        }
        SkPoint origin = info->origin;
        auto font = info->font;

        for (int i = 0; i < info->count; ++i) {
            SkGlyphID glyphId = info->glyphs[i];
            SkPoint position = info->positions[i];
            auto glyphPosition = position + origin + textRenderLeftTop;

            auto glyphPath = font.getPath(glyphId);
            if (glyphPath) {
                SkMatrix transform = info->glyphTransform;
                transform.postTranslate(glyphPosition.x(), glyphPosition.y());
                fullPath.addPath(*glyphPath, transform);
            }
        }
    });
    return fullPath.detach();
}
