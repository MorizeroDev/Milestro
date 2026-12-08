#include "Milestro/skia/textlayout/EditableText.h"

#include "Milestro/skia/textlayout/NoWrapLayout.h"

#include "include/core/SkCanvas.h"
#include "include/core/SkFontMetrics.h"
#include "include/core/SkPaint.h"
#include "include/core/SkSpan.h"
#include "include/core/SkString.h"
#include "modules/skparagraph/include/ParagraphBuilder.h"
#include "modules/skparagraph/src/ParagraphImpl.h"
#include "modules/skparagraph/src/ParagraphPainterImpl.h"

#include <algorithm>
#include <cmath>
#include <limits>
#include <utility>

namespace milestro::skia::textlayout {

namespace {

constexpr SkScalar kCaretScrollPadding = 2.0f;
constexpr SkScalar kCompositionUnderlineHeight = 1.5f;
constexpr SkScalar kFallbackAscentRatio = 0.8f;
constexpr size_t kMaxEditHistoryGroups = 100;
constexpr size_t kMaxEditHistoryBytes = 1024 * 1024;
constexpr size_t kEditableTextMaxLines = 1 << 20;
constexpr auto kEditMergeTimeout = std::chrono::milliseconds(1000);

struct VerticalMetrics {
    SkScalar ascent = 0.0f;
    SkScalar descent = 0.0f;
    SkScalar height = 0.0f;
};

struct DisplayTextBuilder {
    std::string text;
    std::vector<size_t> committedUtf8ForDisplayUtf8 = {0};
};

bool IsUtf8Continuation(unsigned char value) {
    return (value & 0xC0U) == 0x80U;
}

bool IsUtf8CodepointStart(const std::string& text, size_t offset) {
    return offset == 0 || offset == text.size() ||
           (offset < text.size() && !IsUtf8Continuation(static_cast<unsigned char>(text[offset])));
}

float ToFloat(double value) {
    return static_cast<float>(value);
}

SkScalar LittleRoundScalar(SkScalar a) {
    return static_cast<SkScalar>(SkScalarRoundToScalar(a * 100.0) / 100.0);
}

SkScalar ClampScalar(SkScalar value, SkScalar minValue, SkScalar maxValue) {
    return std::min(std::max(value, minValue), maxValue);
}

bool IsFinitePositive(SkScalar value) {
    return std::isfinite(value) && value > 0.0f;
}

SkScalar DefaultBaselineY(SkScalar viewportHeight, const VerticalMetrics& metrics) {
    if (!IsFinitePositive(viewportHeight) || !IsFinitePositive(metrics.height)) {
        return metrics.ascent;
    }

    return std::max<SkScalar>(0.0f, (viewportHeight - metrics.height) * 0.5f) + metrics.ascent;
}

SkScalar BaselineOffsetY(SkScalar viewportHeight, SkScalar lineBaseline, const VerticalMetrics& metrics) {
    if (!std::isfinite(lineBaseline)) {
        return 0.0f;
    }
    return DefaultBaselineY(viewportHeight, metrics) - lineBaseline;
}

bool HasPositiveArea(const EditableTextCaretRect& rect) {
    return rect.right - rect.left > 0.001f && rect.bottom - rect.top > 0.001f;
}

bool IntersectRects(const EditableTextCaretRect& a, const EditableTextCaretRect& b, EditableTextCaretRect& intersection) {
    intersection.left = std::max(a.left, b.left);
    intersection.top = std::max(a.top, b.top);
    intersection.right = std::min(a.right, b.right);
    intersection.bottom = std::min(a.bottom, b.bottom);
    return HasPositiveArea(intersection);
}

void AppendSubtractedRect(const EditableTextCaretRect& rect,
                          const EditableTextCaretRect& cut,
                          std::vector<EditableTextCaretRect>& out) {
    EditableTextCaretRect intersection;
    if (!IntersectRects(rect, cut, intersection)) {
        out.push_back(rect);
        return;
    }

    const EditableTextCaretRect candidates[] = {
            {rect.left, rect.top, rect.right, intersection.top},
            {rect.left, intersection.bottom, rect.right, rect.bottom},
            {rect.left, intersection.top, intersection.left, intersection.bottom},
            {intersection.right, intersection.top, rect.right, intersection.bottom},
    };
    for (const auto& candidate: candidates) {
        if (HasPositiveArea(candidate)) {
            out.push_back(candidate);
        }
    }
}

std::vector<EditableTextCaretRect> RemoveSelectionRectOverlaps(const std::vector<EditableTextCaretRect>& rects) {
    std::vector<EditableTextCaretRect> result;
    result.reserve(rects.size());
    std::vector<float> prefixMaxBottom;
    prefixMaxBottom.reserve(rects.size());
    std::vector<EditableTextCaretRect> fragments;
    fragments.reserve(8);
    std::vector<EditableTextCaretRect> nextFragments;
    nextFragments.reserve(8);

    for (const auto& rect: rects) {
        if (!HasPositiveArea(rect)) {
            continue;
        }

        const float minIntersectingBottom = rect.top + 0.001f;
        size_t startIndex = prefixMaxBottom.size();
        if (startIndex > 0 && prefixMaxBottom.back() > minIntersectingBottom) {
            constexpr size_t kLinearProbeLimit = 8;
            size_t probed = 0;
            while (startIndex > 0 && probed < kLinearProbeLimit &&
                   prefixMaxBottom[startIndex - 1] > minIntersectingBottom) {
                --startIndex;
                ++probed;
            }
            if (startIndex > 0 && prefixMaxBottom[startIndex - 1] > minIntersectingBottom) {
                auto it = std::upper_bound(prefixMaxBottom.begin(),
                                           prefixMaxBottom.begin() + static_cast<std::ptrdiff_t>(startIndex),
                                           minIntersectingBottom);
                startIndex = static_cast<size_t>(it - prefixMaxBottom.begin());
            }
        }

        fragments.clear();
        fragments.push_back(rect);
        for (size_t i = startIndex; i < result.size(); ++i) {
            const auto& existing = result[i];
            if (existing.bottom <= rect.top + 0.001f || existing.top >= rect.bottom - 0.001f) {
                continue;
            }
            nextFragments.clear();
            for (const auto& fragment: fragments) {
                AppendSubtractedRect(fragment, existing, nextFragments);
            }
            fragments.swap(nextFragments);
            if (fragments.empty()) {
                break;
            }
        }

        for (const auto& fragment: fragments) {
            result.push_back(fragment);
            const float maxBottom =
                    prefixMaxBottom.empty() ? fragment.bottom : std::max(prefixMaxBottom.back(), fragment.bottom);
            prefixMaxBottom.push_back(maxBottom);
        }
    }
    return result;
}

void PaintInputParagraph(::skia::textlayout::Paragraph* paragraph, SkCanvas* canvas, SkScalar x, SkScalar y) {
    if (paragraph == nullptr || canvas == nullptr) {
        return;
    }

    auto* impl = static_cast<::skia::textlayout::ParagraphImpl*>(paragraph);
    if (impl->isVertical() || impl->hasRuby() || impl->lines().size() <= 16) {
        paragraph->paint(canvas, x, y);
        return;
    }

    for (const auto& block: impl->styles()) {
        if (block.fStyle.hasBackground() || !block.fStyle.getShadows().empty() ||
            block.fStyle.getDecorationType() != ::skia::textlayout::TextDecoration::kNoDecoration) {
            paragraph->paint(canvas, x, y);
            return;
        }
    }

    ::skia::textlayout::CanvasParagraphPainter painter(canvas);
    for (auto& line: impl->lines()) {
        line.ensureTextBlobCachePopulated();
        for (auto& record: line.fTextBlobCache) {
            if (record.fBlob == nullptr) {
                continue;
            }
            if (!record.fBounds.isEmpty()) {
                const SkRect blobBounds = record.fBounds.makeOffset(x + record.fOffset.x(), y + record.fOffset.y());
                if (canvas->quickReject(blobBounds)) {
                    continue;
                }
            }
            record.paint(&painter, x, y);
        }
    }
}

SkScalar EmptyCaretX(::skia::textlayout::TextAlign align, SkScalar viewportWidth, SkScalar caretWidth) {
    const auto maxLeft = std::max<SkScalar>(0.0f, viewportWidth - caretWidth);
    switch (align) {
        case ::skia::textlayout::TextAlign::kCenter:
            return maxLeft * 0.5f;
        case ::skia::textlayout::TextAlign::kRight:
        case ::skia::textlayout::TextAlign::kEnd:
            return maxLeft;
        case ::skia::textlayout::TextAlign::kLeft:
        case ::skia::textlayout::TextAlign::kJustify:
        case ::skia::textlayout::TextAlign::kStart:
        default:
            return 0.0f;
    }
}

bool HasGlyphClusterStart(SkUnicode::CodeUnitFlags flags) {
    return (flags & SkUnicode::CodeUnitFlags::kGlyphClusterStart) == SkUnicode::CodeUnitFlags::kGlyphClusterStart;
}

VerticalMetrics ResolveStyleVerticalMetrics(const ::skia::textlayout::TextStyle& textStyle) {
    const SkScalar fontSize = IsFinitePositive(textStyle.getFontSize()) ? textStyle.getFontSize() : 1.0f;

    SkFontMetrics fontMetrics;
    textStyle.getFontMetrics(&fontMetrics);

    auto ascent = std::isfinite(fontMetrics.fAscent) && fontMetrics.fAscent < 0.0f ? -fontMetrics.fAscent : 0.0f;
    auto descent = std::isfinite(fontMetrics.fDescent) && fontMetrics.fDescent > 0.0f ? fontMetrics.fDescent : 0.0f;
    const auto leading =
            std::isfinite(fontMetrics.fLeading) && fontMetrics.fLeading > 0.0f ? fontMetrics.fLeading : 0.0f;

    if (!IsFinitePositive(ascent) && !IsFinitePositive(descent)) {
        ascent = fontSize * kFallbackAscentRatio;
        descent = fontSize - ascent;
    } else if (!IsFinitePositive(ascent)) {
        ascent = std::max(fontSize - descent, fontSize * kFallbackAscentRatio);
    } else if (!IsFinitePositive(descent)) {
        descent = std::max(fontSize - ascent, fontSize * (1.0f - kFallbackAscentRatio));
    }

    return VerticalMetrics{
            ascent,
            descent,
            std::max(fontSize, ascent + descent + leading),
    };
}

void AppendDisplayByte(DisplayTextBuilder& builder, char ch, size_t committedUtf8BeforeByte) {
    builder.text.push_back(ch);
    builder.committedUtf8ForDisplayUtf8.push_back(committedUtf8BeforeByte);
}

void AppendRawDisplayRange(DisplayTextBuilder& builder,
                           const std::string& text,
                           size_t startUtf8,
                           size_t endUtf8,
                           size_t committedUtf8Start) {
    if (endUtf8 <= startUtf8) {
        builder.committedUtf8ForDisplayUtf8.back() = committedUtf8Start;
        return;
    }

    builder.committedUtf8ForDisplayUtf8.back() = committedUtf8Start;
    for (size_t offset = startUtf8; offset < endUtf8; ++offset) {
        AppendDisplayByte(builder, text[offset], committedUtf8Start + offset - startUtf8 + 1);
    }
    builder.committedUtf8ForDisplayUtf8.back() = committedUtf8Start + endUtf8 - startUtf8;
}

void AppendCompositionDisplayRange(DisplayTextBuilder& builder,
                                   const std::string& text,
                                   size_t startUtf8,
                                   size_t endUtf8,
                                   size_t compositionStartUtf8,
                                   size_t compositionReplacedEndUtf8) {
    if (endUtf8 <= startUtf8) {
        builder.committedUtf8ForDisplayUtf8.back() = compositionReplacedEndUtf8;
        return;
    }

    builder.committedUtf8ForDisplayUtf8.back() = compositionStartUtf8;
    for (size_t offset = startUtf8; offset < endUtf8; ++offset) {
        AppendDisplayByte(builder, text[offset], compositionStartUtf8);
    }
    builder.committedUtf8ForDisplayUtf8.back() = compositionReplacedEndUtf8;
}

bool IsSingleNewlineCluster(const std::string& text, size_t startUtf8, size_t endUtf8) {
    return endUtf8 == startUtf8 + 1 && startUtf8 < text.size() && text[startUtf8] == '\n';
}

void AppendMaskedCluster(DisplayTextBuilder& builder,
                         const std::string& maskText,
                         size_t committedUtf8Start,
                         size_t committedUtf8End) {
    builder.committedUtf8ForDisplayUtf8.back() = committedUtf8Start;
    for (size_t offset = 0; offset < maskText.size(); ++offset) {
        AppendDisplayByte(builder, maskText[offset], committedUtf8Start);
    }
    builder.committedUtf8ForDisplayUtf8.back() = committedUtf8End;
}

std::vector<size_t> BuildDisplayUtf8ForCommittedUtf8(const std::vector<size_t>& committedUtf8ForDisplayUtf8,
                                                     size_t committedUtf8Length) {
    constexpr size_t kUnset = std::numeric_limits<size_t>::max();
    std::vector<size_t> displayUtf8ForCommittedUtf8(committedUtf8Length + 1, kUnset);

    for (size_t displayUtf8 = 0; displayUtf8 < committedUtf8ForDisplayUtf8.size(); ++displayUtf8) {
        const auto committedUtf8 = committedUtf8ForDisplayUtf8[displayUtf8];
        if (committedUtf8 <= committedUtf8Length && displayUtf8ForCommittedUtf8[committedUtf8] == kUnset) {
            displayUtf8ForCommittedUtf8[committedUtf8] = displayUtf8;
        }
    }

    size_t previousDisplayUtf8 = 0;
    for (size_t committedUtf8 = 0; committedUtf8 < displayUtf8ForCommittedUtf8.size(); ++committedUtf8) {
        if (displayUtf8ForCommittedUtf8[committedUtf8] == kUnset) {
            displayUtf8ForCommittedUtf8[committedUtf8] = previousDisplayUtf8;
        } else {
            previousDisplayUtf8 = displayUtf8ForCommittedUtf8[committedUtf8];
        }
    }

    return displayUtf8ForCommittedUtf8;
}

std::string FirstDisplayClusterOrDefault(std::string text, const std::string& fallback) {
    if (text.empty()) {
        return fallback;
    }

    TextBoundaryMap map(std::move(text));
    if (map.utf8Length() == 0 || map.boundaryCount() < 2) {
        return fallback;
    }

    const auto start = map.boundaryAt(0);
    const auto end = map.boundaryAt(1);
    const auto& value = map.text();
    if (end <= start || IsSingleNewlineCluster(value, start, end)) {
        return fallback;
    }

    return value.substr(start, end - start);
}

uint32_t DecodeCodepointAt(const std::string& text, size_t i) {
    if (i >= text.size()) {
        return 0;
    }
    const auto c0 = static_cast<unsigned char>(text[i]);
    auto cont = [&](size_t k) -> uint32_t {
        return i + k < text.size() ? static_cast<uint32_t>(static_cast<unsigned char>(text[i + k]) & 0x3F) : 0u;
    };
    if (c0 < 0x80) {
        return c0;
    }
    if ((c0 & 0xE0) == 0xC0) {
        return ((c0 & 0x1Fu) << 6) | cont(1);
    }
    if ((c0 & 0xF0) == 0xE0) {
        return ((c0 & 0x0Fu) << 12) | (cont(1) << 6) | cont(2);
    }
    return ((c0 & 0x07u) << 18) | (cont(1) << 12) | (cont(2) << 6) | cont(3);
}

bool IsLineBreakCodepoint(uint32_t cp) {
    return cp == '\n' || cp == '\r' || cp == 0x2028 || cp == 0x2029;
}

bool IsHorizontalSpaceCodepoint(uint32_t cp) {
    return cp == ' ' || cp == '\t' || cp == 0xA0 || cp == 0x3000 || (cp >= 0x2000 && cp <= 0x200A) || cp == 0x202F;
}

// 0 = word, 1 = horizontal whitespace, 2 = line break, 3 = punctuation (fallback segmentation only)
int FallbackWordClass(uint32_t cp) {
    if (IsLineBreakCodepoint(cp)) {
        return 2;
    }
    if (IsHorizontalSpaceCodepoint(cp)) {
        return 1;
    }
    if (cp < 0x80 && !((cp >= '0' && cp <= '9') || (cp >= 'A' && cp <= 'Z') || (cp >= 'a' && cp <= 'z') || cp == '_')) {
        return 3;
    }
    return 0;
}

bool IsStrongRtlCodepoint(uint32_t cp) {
    return (cp >= 0x0590 && cp <= 0x08FF) || (cp >= 0xFB1D && cp <= 0xFDFF) || (cp >= 0xFE70 && cp <= 0xFEFF) ||
           (cp >= 0x10800 && cp <= 0x10FFF) || (cp >= 0x1E800 && cp <= 0x1EFFF);
}

bool IsStrongLtrCodepoint(uint32_t cp) {
    if (cp < 0x80) {
        return (cp >= 'A' && cp <= 'Z') || (cp >= 'a' && cp <= 'z');
    }
    return cp >= 0xC0 && !IsStrongRtlCodepoint(cp) && !(cp >= 0x2000 && cp <= 0x2BFF) &&
           !(cp >= 0x3000 && cp <= 0x303F) && !(cp >= 0xFF00 && cp <= 0xFF0F);
}

::skia::textlayout::TextDirection ResolveAutoTextDirection(const std::string& text) {
    for (size_t i = 0; i < text.size(); ++i) {
        if (!IsUtf8CodepointStart(text, i)) {
            continue;
        }
        const auto cp = DecodeCodepointAt(text, i);
        if (IsStrongRtlCodepoint(cp)) {
            return ::skia::textlayout::TextDirection::kRtl;
        }
        if (IsStrongLtrCodepoint(cp)) {
            return ::skia::textlayout::TextDirection::kLtr;
        }
    }
    return ::skia::textlayout::TextDirection::kLtr;
}

} // namespace

TextBoundaryMap::TextBoundaryMap() {
    rebuild(std::string());
}

TextBoundaryMap::TextBoundaryMap(std::string text) {
    rebuild(std::move(text));
}

void TextBoundaryMap::rebuild(std::string text) {
    text_ = std::move(text);
    rebuildUtfMapping();
    rebuildBoundaries();
}

size_t TextBoundaryMap::utf8ToUtf16(size_t utf8Offset) const {
    if (utf16ForUtf8_.empty()) {
        return 0;
    }

    const auto index = std::min(utf8Offset, utf16ForUtf8_.size() - 1);
    return utf16ForUtf8_[index];
}

size_t TextBoundaryMap::utf16ToUtf8(size_t utf16Offset) const {
    if (utf8ForUtf16_.empty()) {
        return 0;
    }

    const auto index = std::min(utf16Offset, utf8ForUtf16_.size() - 1);
    return utf8ForUtf16_[index];
}

bool TextBoundaryMap::isBoundary(size_t utf8Offset) const {
    return std::binary_search(boundariesUtf8_.begin(), boundariesUtf8_.end(), utf8Offset);
}

size_t TextBoundaryMap::previousBoundary(size_t utf8Offset) const {
    if (boundariesUtf8_.empty()) {
        return 0;
    }

    const auto clamped = std::min(utf8Offset, text_.size());
    auto it = std::lower_bound(boundariesUtf8_.begin(), boundariesUtf8_.end(), clamped);
    if (it == boundariesUtf8_.begin()) {
        return *it;
    }
    if (it == boundariesUtf8_.end() || *it >= clamped) {
        --it;
    }
    return *it;
}

size_t TextBoundaryMap::nextBoundary(size_t utf8Offset) const {
    if (boundariesUtf8_.empty()) {
        return 0;
    }

    const auto clamped = std::min(utf8Offset, text_.size());
    auto it = std::upper_bound(boundariesUtf8_.begin(), boundariesUtf8_.end(), clamped);
    if (it == boundariesUtf8_.end()) {
        return boundariesUtf8_.back();
    }
    return *it;
}

size_t TextBoundaryMap::nearestBoundary(size_t utf8Offset) const {
    if (boundariesUtf8_.empty()) {
        return 0;
    }

    const auto clamped = std::min(utf8Offset, text_.size());
    auto next = std::lower_bound(boundariesUtf8_.begin(), boundariesUtf8_.end(), clamped);
    if (next == boundariesUtf8_.begin()) {
        return *next;
    }
    if (next == boundariesUtf8_.end()) {
        return boundariesUtf8_.back();
    }

    auto prev = next;
    --prev;
    return clamped - *prev <= *next - clamped ? *prev : *next;
}

size_t TextBoundaryMap::snapUtf8(size_t utf8Offset, TextBoundarySnapMode mode) const {
    switch (mode) {
        case TextBoundarySnapMode::Previous:
            return previousBoundary(utf8Offset);
        case TextBoundarySnapMode::Next:
            return nextBoundary(utf8Offset);
        case TextBoundarySnapMode::Nearest:
            return nearestBoundary(utf8Offset);
        default:
            return nearestBoundary(utf8Offset);
    }
}

size_t TextBoundaryMap::boundaryAt(size_t index) const {
    if (boundariesUtf8_.empty()) {
        return 0;
    }

    return boundariesUtf8_[std::min(index, boundariesUtf8_.size() - 1)];
}

size_t EditableText::DisplayTextState::committedUtf8FromDisplay(size_t displayUtf8) const {
    if (committedUtf8ForDisplayUtf8.empty()) {
        return 0;
    }

    return committedUtf8ForDisplayUtf8[std::min(displayUtf8, committedUtf8ForDisplayUtf8.size() - 1)];
}

size_t EditableText::DisplayTextState::displayUtf8FromCommitted(size_t committedUtf8) const {
    if (displayUtf8ForCommittedUtf8.empty()) {
        return 0;
    }

    return displayUtf8ForCommittedUtf8[std::min(committedUtf8, displayUtf8ForCommittedUtf8.size() - 1)];
}

void TextBoundaryMap::rebuildUtfMapping() {
    utf16ForUtf8_.clear();
    utf8ForUtf16_.clear();

    const SkSpan<const char> textSpan(text_.data(), text_.size());
    const bool mapped = SkUnicode::extractUtfConversionMapping(
            textSpan,
            [this](size_t utf8Offset) {
                utf8ForUtf16_.push_back(utf8Offset);
            },
            [this](size_t utf16Offset) {
                utf16ForUtf8_.push_back(utf16Offset);
            });

    if (mapped && !utf16ForUtf8_.empty() && !utf8ForUtf16_.empty()) {
        return;
    }

    utf16ForUtf8_.assign(text_.size() + 1, 0);
    utf8ForUtf16_.assign(text_.size() + 1, 0);
    for (size_t i = 0; i <= text_.size(); ++i) {
        utf16ForUtf8_[i] = i;
        utf8ForUtf16_[i] = i;
    }
}

bool TextBoundaryMap::isSkippableSegment(size_t start, size_t end) const {
    if (start >= end) {
        return false;
    }
    return IsHorizontalSpaceCodepoint(DecodeCodepointAt(text_, start));
}

size_t TextBoundaryMap::previousWordStart(size_t utf8Offset) const {
    const auto& wb = wordBoundariesUtf8_;
    const auto pos = std::min(utf8Offset, text_.size());
    if (pos == 0 || wb.size() < 2) {
        return 0;
    }
    auto idx = static_cast<size_t>(std::lower_bound(wb.begin(), wb.end(), pos) - wb.begin());
    size_t i = idx == 0 ? 0 : idx - 1;
    while (i > 0 && isSkippableSegment(wb[i], wb[i + 1])) {
        --i;
    }
    return wb[i];
}

size_t TextBoundaryMap::nextWordStart(size_t utf8Offset) const {
    const auto& wb = wordBoundariesUtf8_;
    const auto pos = std::min(utf8Offset, text_.size());
    if (wb.size() < 2 || pos >= text_.size()) {
        return text_.size();
    }
    size_t j = static_cast<size_t>(std::upper_bound(wb.begin(), wb.end(), pos) - wb.begin());
    while (j + 1 < wb.size() && isSkippableSegment(wb[j], wb[j + 1])) {
        ++j;
    }
    return j >= wb.size() ? text_.size() : wb[j];
}

size_t TextBoundaryMap::nextWordEnd(size_t utf8Offset) const {
    const auto& wb = wordBoundariesUtf8_;
    const auto pos = std::min(utf8Offset, text_.size());
    if (wb.size() < 2 || pos >= text_.size()) {
        return text_.size();
    }
    size_t k = static_cast<size_t>(std::upper_bound(wb.begin(), wb.end(), pos) - wb.begin()) - 1;
    while (k + 1 < wb.size() && isSkippableSegment(wb[k], wb[k + 1])) {
        ++k;
    }
    return k + 1 < wb.size() ? wb[k + 1] : text_.size();
}

bool TextBoundaryMap::wordRangeAt(size_t utf8Offset, size_t& start, size_t& end) const {
    const auto& wb = wordBoundariesUtf8_;
    if (text_.empty() || wb.size() < 2) {
        start = end = 0;
        return false;
    }
    auto pos = std::min(utf8Offset, text_.size());
    if (pos >= text_.size()) {
        pos = previousBoundary(text_.size());
    }
    const auto k = static_cast<size_t>(std::upper_bound(wb.begin(), wb.end(), pos) - wb.begin()) - 1;
    start = wb[k];
    end = k + 1 < wb.size() ? wb[k + 1] : text_.size();
    return end > start;
}

void TextBoundaryMap::paragraphRangeAt(size_t utf8Offset, size_t& start, size_t& end) const {
    const auto pos = std::min(utf8Offset, text_.size());
    start = 0;
    if (pos > 0) {
        const auto prev = text_.rfind('\n', pos - 1);
        start = prev == std::string::npos ? 0 : prev + 1;
    }
    const auto next = text_.find('\n', pos);
    end = next == std::string::npos ? text_.size() : next;
    if (end > start && text_[end - 1] == '\r') {
        --end;
    }
}

void TextBoundaryMap::rebuildBoundaries() {
    boundariesUtf8_.clear();
    boundariesUtf8_.push_back(0);
    wordBoundariesUtf8_.clear();
    wordBoundariesUtf8_.push_back(0);

    if (text_.empty()) {
        return;
    }

    auto unicode = milestro::skia::GetUnicodeProvider()->unwrap();
    skia_private::TArray<SkUnicode::CodeUnitFlags, true> flags;
    const bool hasFlags = unicode != nullptr &&
                          unicode->computeCodeUnitFlags(text_.data(), static_cast<int>(text_.size()), false, &flags);

    bool sawGlyphClusterFlag = false;
    if (hasFlags) {
        const auto flagsSize = static_cast<size_t>(flags.size());
        for (size_t i = 0; i < std::min(text_.size(), flagsSize); ++i) {
            if (HasGlyphClusterStart(flags[static_cast<int>(i)])) {
                sawGlyphClusterFlag = true;
                break;
            }
        }
    }

    if (hasFlags) {
        const auto flagsSize = static_cast<size_t>(flags.size());
        for (size_t i = 1; i < text_.size() && i < flagsSize; ++i) {
            if (!IsUtf8CodepointStart(text_, i)) {
                continue;
            }

            if ((flags[static_cast<int>(i)] & SkUnicode::CodeUnitFlags::kWordBreak) != 0) {
                wordBoundariesUtf8_.push_back(i);
            }
            const bool graphemeStart = SkUnicode::hasGraphemeStartFlag(flags[static_cast<int>(i)]);
            const bool glyphClusterStart = HasGlyphClusterStart(flags[static_cast<int>(i)]);
            const bool validStart = sawGlyphClusterFlag ? graphemeStart && glyphClusterStart : graphemeStart;
            if (validStart) {
                boundariesUtf8_.push_back(i);
            }
        }
    } else {
        for (size_t i = 1; i < text_.size(); ++i) {
            if (IsUtf8CodepointStart(text_, i)) {
                boundariesUtf8_.push_back(i);
            }
        }
    }

    boundariesUtf8_.push_back(text_.size());
    std::sort(boundariesUtf8_.begin(), boundariesUtf8_.end());
    boundariesUtf8_.erase(std::unique(boundariesUtf8_.begin(), boundariesUtf8_.end()), boundariesUtf8_.end());

    // Whitespace/line-break/punctuation runs are always word separators regardless of the
    // unicode provider, so word navigation behaves consistently even when kWordBreak is missing.
    if (wordBoundariesUtf8_.size() < 2) {
        int previousClass = -1;
        for (size_t i = 0; i < text_.size(); ++i) {
            if (!IsUtf8CodepointStart(text_, i)) {
                continue;
            }
            const auto cls = FallbackWordClass(DecodeCodepointAt(text_, i));
            if (i != 0 && (cls != previousClass || cls == 2 || cls == 3)) {
                wordBoundariesUtf8_.push_back(i);
            }
            previousClass = cls;
        }
    }
    wordBoundariesUtf8_.push_back(text_.size());
    std::sort(wordBoundariesUtf8_.begin(), wordBoundariesUtf8_.end());
    wordBoundariesUtf8_.erase(std::unique(wordBoundariesUtf8_.begin(), wordBoundariesUtf8_.end()),
                              wordBoundariesUtf8_.end());
}

EditableText::EditableText() {
    configureInputParagraphMetrics();
}

EditableText::EditableText(ParagraphStyle* paragraphStyle, TextStyle* textStyle) : EditableText() {
    if (paragraphStyle != nullptr) {
        // Do not copy the wrapped Skia ParagraphStyle wholesale across the dylib boundary.
        // In Skia debug builds, a default empty SkString from another image's gEmptyRec can
        // trip SkString::validate() during the copy. EditableText only needs paragraph-level
        // primitive settings; text style is provided separately and re-applied below.
        paragraphStyle_ = ::skia::textlayout::ParagraphStyle();
        paragraphStyle_.setTextDirection(paragraphStyle->getTextDirection());
        paragraphStyle_.setTextAlign(paragraphStyle->getTextAlign());
        paragraphStyle_.setHeight(paragraphStyle->getHeight());
        paragraphStyle_.setTextHeightBehavior(paragraphStyle->getTextHeightBehavior());
        paragraphStyle_.setReplaceTabCharacters(paragraphStyle->getReplaceTabCharacters());
        paragraphStyle_.setApplyRoundingHack(paragraphStyle->getApplyRoundingHack());
        singleLineInput_ = !paragraphStyle->unlimited_lines() && paragraphStyle->getMaxLines() == 1;
        if (!paragraphStyle->hintingIsOn()) {
            paragraphStyle_.turnHintingOff();
        }
    }
    if (textStyle != nullptr) {
        textStyleDeclaration_ = *textStyle;
        textStyle_ = textStyle->spawn();
        paragraphStyle_.setTextStyle(textStyle_);
    }
    configureInputParagraphMetrics();
}

EditableText::~EditableText() = default;

void EditableText::setText(const char* text, size_t length) {
    compositionText_.clear();
    resetPreferredCaretX();
    replaceText(sanitizePlainText(text, length), cursorUtf8_);
    clearEditHistory();
}

void EditableText::setViewport(SkScalar width, SkScalar height) {
    const auto nextWidth = std::max<SkScalar>(1.0f, width);
    const auto nextHeight = std::max<SkScalar>(1.0f, height);
    const bool widthChanged = nextWidth != viewportWidth_;
    const bool heightChanged = nextHeight != viewportHeight_;
    viewportWidth_ = nextWidth;
    viewportHeight_ = nextHeight;
    if (widthChanged) {
        markLayoutDirty();
    } else if (heightChanged) {
        markVisualGeometryDirty();
    }
    ensureCaretVisible();
}

void EditableText::setSoftWrap(bool softWrap) {
    if (softWrap_ == softWrap) {
        return;
    }

    softWrap_ = softWrap;
    markLayoutDirty();
    if (softWrap_) {
        scrollX_ = 0.0f;
    }
    ensureCaretVisible();
}

void EditableText::setParagraphDirection(int direction) {
    const int mode = direction == 1 ? 1 : (direction == 2 ? 2 : 0);
    if (paragraphDirectionMode_ == mode) {
        return;
    }

    paragraphDirectionMode_ = mode;
    paragraphStyle_.setTextDirection(mode == 1 ? ::skia::textlayout::TextDirection::kRtl
                                               : ::skia::textlayout::TextDirection::kLtr);
    markLayoutDirty();
    ensureCaretVisible();
}

void EditableText::setFocused(bool focused) {
    if (focused_ == focused) {
        return;
    }

    focused_ = focused;
    if (singleLineInput_ && textOverflow_ == TextOverflow::Ellipsis && compositionText_.empty()) {
        markEllipsisParagraphDirty();
    }
    if (focused_) {
        ensureCaretVisible();
    }
}

void EditableText::setTextOverflow(TextOverflow textOverflow) {
    if (textOverflow_ == textOverflow) {
        return;
    }

    textOverflow_ = textOverflow;
    markEllipsisParagraphDirty();
}

void EditableText::setEllipsis(const char* text, size_t length) {
    auto next = sanitizePlainText(text, length);
    if (next.empty()) {
        next = "\xE2\x80\xA6";
    }

    if (ellipsisText_ == next) {
        return;
    }

    ellipsisText_ = std::move(next);
    markEllipsisParagraphDirty();
}

void EditableText::setMaskInput(bool maskInput) {
    if (maskInput_ == maskInput) {
        return;
    }

    maskInput_ = maskInput;
    markParagraphDirty();
    ensureCaretVisible();
}

void EditableText::setMaskChar(const char* text, size_t length) {
    const auto next = FirstDisplayClusterOrDefault(sanitizePlainText(text, length), "*");
    if (maskText_ == next) {
        return;
    }

    maskText_ = next;
    if (maskInput_) {
        markParagraphDirty();
        ensureCaretVisible();
    }
}

void EditableText::setCaretWidth(SkScalar width) {
    const auto nextWidth = std::max<SkScalar>(0.0f, width);
    if (caretWidth_ == nextWidth) {
        return;
    }

    caretWidth_ = nextWidth;
    markVisualGeometryDirty();
}

void EditableText::setAutoMargin(bool left, bool top, bool right, bool bottom) {
    if (autoMarginLeft_ == left && autoMarginTop_ == top && autoMarginRight_ == right && autoMarginBottom_ == bottom) {
        return;
    }

    autoMarginLeft_ = left;
    autoMarginTop_ = top;
    autoMarginRight_ = right;
    autoMarginBottom_ = bottom;
    markVisualGeometryDirty();
    ensureCaretVisible();
}

void EditableText::setCursorUtf8(size_t utf8Offset, ::skia::textlayout::Affinity affinity) {
    const auto oldCursor = cursorUtf8_;
    const auto oldAffinity = affinity_;
    const auto oldAnchor = selectionAnchorUtf8_;
    const auto oldFocus = selectionFocusUtf8_;
    const auto oldAnchorAffinity = selectionAnchorAffinity_;
    const auto oldFocusAffinity = selectionFocusAffinity_;

    cursorUtf8_ = boundaryMap_.snapUtf8(utf8Offset, TextBoundarySnapMode::Nearest);
    affinity_ = affinity;
    markCaretGeometryDirty();
    resetSelectionToCursor();
    resetPreferredCaretX();
    if (cursorUtf8_ != oldCursor || affinity_ != oldAffinity || selectionAnchorUtf8_ != oldAnchor ||
        selectionFocusUtf8_ != oldFocus || selectionAnchorAffinity_ != oldAnchorAffinity ||
        selectionFocusAffinity_ != oldFocusAffinity) {
        breakUndoGroup();
    }
    ensureCaretVisible();
}

void EditableText::insertText(const char* text, size_t length) {
    auto insert = sanitizePlainText(text, length);
    if (insert.empty()) {
        return;
    }

    const auto before = captureEditState();
    compositionText_.clear();
    if (hasSelection()) {
        replaceSelectionWith(std::move(insert));
        recordEdit(before, EditKind::ReplaceSelection);
        return;
    }

    auto next = boundaryMap_.text();
    const auto cursor = boundaryMap_.snapUtf8(cursorUtf8_, TextBoundarySnapMode::Nearest);
    next.insert(cursor, insert);
    replaceText(std::move(next), cursor + insert.size());
    recordEdit(before, EditKind::Typing);
}

bool EditableText::setComposition(const char* text, size_t length) {
    auto composition = sanitizePlainText(text, length);
    if (composition == compositionText_) {
        return false;
    }

    compositionText_ = std::move(composition);
    markCompositionDirty();
    ensureCaretVisible();
    return true;
}

bool EditableText::commitComposition(const char* text, size_t length) {
    auto commitText = sanitizePlainText(text, length);
    if (commitText.empty()) {
        commitText = compositionText_;
    }

    const auto before = captureEditState();
    const bool hadComposition = !compositionText_.empty();
    compositionText_.clear();
    if (commitText.empty()) {
        if (hadComposition) {
            markCompositionDirty();
        }
        return hadComposition;
    }

    if (hasSelection()) {
        replaceSelectionWith(std::move(commitText));
        recordEdit(before, EditKind::ImeCommit);
        return true;
    }

    auto next = boundaryMap_.text();
    const auto cursor = boundaryMap_.snapUtf8(cursorUtf8_, TextBoundarySnapMode::Nearest);
    next.insert(cursor, commitText);
    replaceText(std::move(next), cursor + commitText.size());
    recordEdit(before, EditKind::ImeCommit);
    return true;
}

bool EditableText::clearComposition() {
    if (compositionText_.empty()) {
        return false;
    }

    compositionText_.clear();
    markCompositionDirty();
    ensureCaretVisible();
    return true;
}

EditableTextSelection EditableText::getSelection() const {
    EditableTextSelection selection;
    selection.anchorUtf8 = selectionAnchorUtf8_;
    selection.focusUtf8 = selectionFocusUtf8_;
    selection.startUtf8 = selectionStartUtf8();
    selection.endUtf8 = selectionEndUtf8();
    selection.anchorAffinity = static_cast<int32_t>(selectionAnchorAffinity_);
    selection.focusAffinity = static_cast<int32_t>(selectionFocusAffinity_);
    selection.hasSelection = selection.endUtf8 > selection.startUtf8;
    return selection;
}

bool EditableText::hasSelection() const {
    return selectionEndUtf8() > selectionStartUtf8();
}

bool EditableText::setSelectionUtf8(size_t anchorUtf8,
                                size_t focusUtf8,
                                ::skia::textlayout::Affinity anchorAffinity,
                                ::skia::textlayout::Affinity focusAffinity) {
    const auto oldAnchor = selectionAnchorUtf8_;
    const auto oldFocus = selectionFocusUtf8_;
    const auto oldAnchorAffinity = selectionAnchorAffinity_;
    const auto oldFocusAffinity = selectionFocusAffinity_;
    const auto oldCursor = cursorUtf8_;
    const auto oldAffinity = affinity_;

    selectionAnchorUtf8_ = boundaryMap_.snapUtf8(anchorUtf8, TextBoundarySnapMode::Nearest);
    selectionFocusUtf8_ = boundaryMap_.snapUtf8(focusUtf8, TextBoundarySnapMode::Nearest);
    selectionAnchorAffinity_ = anchorAffinity;
    selectionFocusAffinity_ = focusAffinity;
    cursorUtf8_ = selectionFocusUtf8_;
    affinity_ = focusAffinity;

    const bool changed = selectionAnchorUtf8_ != oldAnchor || selectionFocusUtf8_ != oldFocus ||
                         selectionAnchorAffinity_ != oldAnchorAffinity || selectionFocusAffinity_ != oldFocusAffinity ||
                         cursorUtf8_ != oldCursor || affinity_ != oldAffinity;
    if (changed) {
        markSelectionStateDirty();
        breakUndoGroup();
    }
    resetPreferredCaretX();
    ensureCaretVisible();
    return changed;
}

bool EditableText::clearSelection() {
    const bool changed = hasSelection();
    resetSelectionToCursor();
    if (changed) {
        breakUndoGroup();
    }
    return changed;
}

bool EditableText::selectAll() {
    return setSelectionUtf8(0,
                            boundaryMap_.utf8Length(),
                            ::skia::textlayout::Affinity::kDownstream,
                            ::skia::textlayout::Affinity::kDownstream);
}

bool EditableText::deleteBackward() {
    const auto before = captureEditState();
    const bool clearedComposition = clearComposition();
    if (deleteSelection()) {
        recordEdit(before, EditKind::DeleteSelection);
        return true;
    }

    const auto cursor = boundaryMap_.snapUtf8(cursorUtf8_, TextBoundarySnapMode::Nearest);
    if (cursor == 0) {
        return clearedComposition;
    }

    const auto previous = boundaryMap_.previousBoundary(cursor);
    auto next = boundaryMap_.text();
    next.erase(previous, cursor - previous);
    replaceText(std::move(next), previous);
    recordEdit(before, EditKind::DeleteBackward);
    return true;
}

bool EditableText::deleteForward() {
    const auto before = captureEditState();
    const bool clearedComposition = clearComposition();
    if (deleteSelection()) {
        recordEdit(before, EditKind::DeleteSelection);
        return true;
    }

    const auto cursor = boundaryMap_.snapUtf8(cursorUtf8_, TextBoundarySnapMode::Nearest);
    if (cursor >= boundaryMap_.utf8Length()) {
        return clearedComposition;
    }

    const auto nextBoundary = boundaryMap_.nextBoundary(cursor);
    auto next = boundaryMap_.text();
    next.erase(cursor, nextBoundary - cursor);
    replaceText(std::move(next), cursor);
    recordEdit(before, EditKind::DeleteForward);
    return true;
}

bool EditableText::deleteRangeUtf8(size_t start, size_t end) {
    auto next = boundaryMap_.text();
    next.erase(start, end - start);
    replaceText(std::move(next), start);
    return true;
}

bool EditableText::deleteWordBackward() {
    const auto before = captureEditState();
    const bool clearedComposition = clearComposition();
    if (deleteSelection()) {
        recordEdit(before, EditKind::DeleteSelection);
        return true;
    }

    const auto cursor = boundaryMap_.snapUtf8(cursorUtf8_, TextBoundarySnapMode::Nearest);
    const auto start = boundaryMap_.previousWordStart(cursor);
    if (start >= cursor) {
        return clearedComposition;
    }
    deleteRangeUtf8(start, cursor);
    recordEdit(before, EditKind::DeleteSelection);
    return true;
}

bool EditableText::deleteWordForward() {
    const auto before = captureEditState();
    const bool clearedComposition = clearComposition();
    if (deleteSelection()) {
        recordEdit(before, EditKind::DeleteSelection);
        return true;
    }

    const auto cursor = boundaryMap_.snapUtf8(cursorUtf8_, TextBoundarySnapMode::Nearest);
    const auto end = boundaryMap_.nextWordStart(cursor);
    if (end <= cursor) {
        return clearedComposition;
    }
    deleteRangeUtf8(cursor, end);
    recordEdit(before, EditKind::DeleteSelection);
    return true;
}

bool EditableText::movePreviousWord(bool extendSelection) {
    resetPreferredCaretX();
    const bool clearedComposition = clearComposition();
    const auto cursor = boundaryMap_.snapUtf8(cursorUtf8_, TextBoundarySnapMode::Nearest);
    const bool moved = moveToUtf8(boundaryMap_.previousWordStart(cursor),
                                  ::skia::textlayout::Affinity::kDownstream,
                                  extendSelection,
                                  true);
    if (clearedComposition && !moved) {
        breakUndoGroup();
    }
    return clearedComposition || moved;
}

bool EditableText::moveNextWord(bool extendSelection, bool stopAtWordEnd) {
    resetPreferredCaretX();
    const bool clearedComposition = clearComposition();
    const auto cursor = boundaryMap_.snapUtf8(cursorUtf8_, TextBoundarySnapMode::Nearest);
    const auto target = stopAtWordEnd ? boundaryMap_.nextWordEnd(cursor) : boundaryMap_.nextWordStart(cursor);
    const bool moved = moveToUtf8(target, ::skia::textlayout::Affinity::kDownstream, extendSelection, true);
    if (clearedComposition && !moved) {
        breakUndoGroup();
    }
    return clearedComposition || moved;
}

bool EditableText::movePage(int direction, bool extendSelection) {
    ensureLineCache();
    if (paragraph_ == nullptr || lineCache_.empty()) {
        return false;
    }
    const auto lineCount = static_cast<int>(lineCache_.size());
    const auto paragraphHeight = paragraph_->getHeight();
    const auto lineHeight = paragraphHeight > 0.0f ? paragraphHeight / static_cast<SkScalar>(lineCount) : 0.0f;
    int linesPerPage = 1;
    if (lineHeight > 0.0f && std::isfinite(viewportHeight_) && viewportHeight_ > 0.0f) {
        linesPerPage = std::max(1, static_cast<int>(std::floor(viewportHeight_ / lineHeight)) - 1);
    }
    if (moveVertical(direction * linesPerPage, extendSelection, true)) {
        return true;
    }
    // Already on the first/last line: jump to the document boundary like desktop editors do.
    return direction < 0 ? moveDocumentStart(extendSelection) : moveDocumentEnd(extendSelection);
}

bool EditableText::movePageUp(bool extendSelection) {
    return movePage(-1, extendSelection);
}

bool EditableText::movePageDown(bool extendSelection) {
    return movePage(1, extendSelection);
}

size_t EditableText::committedUtf8AtPoint(SkScalar x, SkScalar y, ::skia::textlayout::Affinity& affinity) {
    rebuildParagraphIfNeeded();
    affinity = ::skia::textlayout::Affinity::kDownstream;
    if (paragraph_ == nullptr) {
        return 0;
    }
    const auto hit =
            paragraph_->getGlyphPositionAtCoordinate(x + scrollX_ - visualOffsetX(), y + scrollY_ - visualOffsetY());
    affinity = hit.affinity;
    const auto& displayMap = activeDisplayBoundaryMap();
    const auto displayUtf8 = displayMap.utf16ToUtf8(hit.position < 0 ? 0 : static_cast<size_t>(hit.position));
    return boundaryMap_.snapUtf8(committedUtf8FromDisplay(displayUtf8), TextBoundarySnapMode::Nearest);
}

bool EditableText::selectWordAt(SkScalar x, SkScalar y) {
    resetPreferredCaretX();
    ::skia::textlayout::Affinity hitAffinity = ::skia::textlayout::Affinity::kDownstream;
    const auto utf8 = committedUtf8AtPoint(x, y, hitAffinity);
    const bool clearedComposition = clearComposition();
    size_t start = 0;
    size_t end = 0;
    if (!boundaryMap_.wordRangeAt(utf8, start, end)) {
        return clearedComposition;
    }
    const bool changed = setSelectionUtf8(start,
                                          end,
                                          ::skia::textlayout::Affinity::kDownstream,
                                          ::skia::textlayout::Affinity::kUpstream);
    return clearedComposition || changed;
}

bool EditableText::selectParagraphAt(SkScalar x, SkScalar y) {
    resetPreferredCaretX();
    ::skia::textlayout::Affinity hitAffinity = ::skia::textlayout::Affinity::kDownstream;
    const auto utf8 = committedUtf8AtPoint(x, y, hitAffinity);
    const bool clearedComposition = clearComposition();
    size_t start = 0;
    size_t end = 0;
    boundaryMap_.paragraphRangeAt(utf8, start, end);
    const bool changed = setSelectionUtf8(start,
                                          end,
                                          ::skia::textlayout::Affinity::kDownstream,
                                          ::skia::textlayout::Affinity::kUpstream);
    return clearedComposition || changed;
}

bool EditableText::movePrevious(bool extendSelection) {
    resetPreferredCaretX();
    const auto oldCursor = cursorUtf8_;
    const auto oldAffinity = affinity_;
    const bool clearedComposition = clearComposition();
    if (!extendSelection && hasSelection()) {
        cursorUtf8_ = selectionStartUtf8();
        affinity_ = ::skia::textlayout::Affinity::kDownstream;
        markCaretGeometryDirty();
        resetSelectionToCursor();
        ensureCaretVisible();
        breakUndoGroup();
        return true;
    }

    const auto previous = boundaryMap_.previousBoundary(cursorUtf8_);
    if (previous == cursorUtf8_) {
        if (clearedComposition) {
            breakUndoGroup();
        }
        return clearedComposition;
    }

    if (extendSelection) {
        const auto anchor = hasSelection() ? selectionAnchorUtf8_ : cursorUtf8_;
        const auto anchorAffinity = hasSelection() ? selectionAnchorAffinity_ : affinity_;
        setSelectionUtf8(anchor, previous, anchorAffinity, ::skia::textlayout::Affinity::kDownstream);
    } else {
        cursorUtf8_ = previous;
        affinity_ = ::skia::textlayout::Affinity::kDownstream;
        markCaretGeometryDirty();
        resetSelectionToCursor();
        ensureCaretVisible();
    }
    if (clearedComposition || cursorUtf8_ != oldCursor || affinity_ != oldAffinity) {
        breakUndoGroup();
    }
    return true;
}

bool EditableText::moveNext(bool extendSelection) {
    resetPreferredCaretX();
    const auto oldCursor = cursorUtf8_;
    const auto oldAffinity = affinity_;
    const bool clearedComposition = clearComposition();
    if (!extendSelection && hasSelection()) {
        cursorUtf8_ = selectionEndUtf8();
        affinity_ = ::skia::textlayout::Affinity::kDownstream;
        markCaretGeometryDirty();
        resetSelectionToCursor();
        ensureCaretVisible();
        breakUndoGroup();
        return true;
    }

    const auto next = boundaryMap_.nextBoundary(cursorUtf8_);
    if (next == cursorUtf8_) {
        if (clearedComposition) {
            breakUndoGroup();
        }
        return clearedComposition;
    }

    if (extendSelection) {
        const auto anchor = hasSelection() ? selectionAnchorUtf8_ : cursorUtf8_;
        const auto anchorAffinity = hasSelection() ? selectionAnchorAffinity_ : affinity_;
        setSelectionUtf8(anchor, next, anchorAffinity, ::skia::textlayout::Affinity::kDownstream);
    } else {
        cursorUtf8_ = next;
        affinity_ = ::skia::textlayout::Affinity::kDownstream;
        markCaretGeometryDirty();
        resetSelectionToCursor();
        ensureCaretVisible();
    }
    if (clearedComposition || cursorUtf8_ != oldCursor || affinity_ != oldAffinity) {
        breakUndoGroup();
    }
    return true;
}

bool EditableText::moveUp(bool extendSelection) {
    return moveVertical(-1, extendSelection);
}

bool EditableText::moveDown(bool extendSelection) {
    return moveVertical(1, extendSelection);
}

bool EditableText::moveLineStart(bool extendSelection) {
    resetPreferredCaretX();
    const bool clearedComposition = clearComposition();
    CachedLineInfo lineMetrics;
    int lineNumber = 0;
    const auto displayCursor =
            displayUtf8FromCommitted(boundaryMap_.snapUtf8(cursorUtf8_, TextBoundarySnapMode::Nearest));
    if (!resolveLineMetricsForDisplayUtf8(displayCursor, affinity_, lineMetrics, lineNumber)) {
        if (clearedComposition) {
            breakUndoGroup();
        }
        return clearedComposition;
    }

    const bool moved = moveToUtf8(committedUtf8FromDisplay(lineMetrics.startUtf8),
                                  ::skia::textlayout::Affinity::kDownstream,
                                  extendSelection,
                                  true);
    if (clearedComposition && !moved) {
        breakUndoGroup();
    }
    return clearedComposition || moved;
}

bool EditableText::moveLineEnd(bool extendSelection) {
    resetPreferredCaretX();
    const bool clearedComposition = clearComposition();
    CachedLineInfo lineMetrics;
    int lineNumber = 0;
    const auto displayCursor =
            displayUtf8FromCommitted(boundaryMap_.snapUtf8(cursorUtf8_, TextBoundarySnapMode::Nearest));
    if (!resolveLineMetricsForDisplayUtf8(displayCursor, affinity_, lineMetrics, lineNumber)) {
        if (clearedComposition) {
            breakUndoGroup();
        }
        return clearedComposition;
    }

    const bool moved = moveToUtf8(committedUtf8FromDisplay(lineMetrics.endUtf8),
                                  ::skia::textlayout::Affinity::kUpstream,
                                  extendSelection,
                                  true);
    if (clearedComposition && !moved) {
        breakUndoGroup();
    }
    return clearedComposition || moved;
}

bool EditableText::moveDocumentStart(bool extendSelection) {
    resetPreferredCaretX();
    const bool clearedComposition = clearComposition();
    const bool moved = moveToUtf8(0, ::skia::textlayout::Affinity::kDownstream, extendSelection, true);
    if (clearedComposition && !moved) {
        breakUndoGroup();
    }
    return clearedComposition || moved;
}

bool EditableText::moveDocumentEnd(bool extendSelection) {
    resetPreferredCaretX();
    const bool clearedComposition = clearComposition();
    const bool moved =
            moveToUtf8(boundaryMap_.utf8Length(), ::skia::textlayout::Affinity::kUpstream, extendSelection, true);
    if (clearedComposition && !moved) {
        breakUndoGroup();
    }
    return clearedComposition || moved;
}

bool EditableText::hitTest(SkScalar x, SkScalar y, bool extendSelection) {
    resetPreferredCaretX();
    rebuildParagraphIfNeeded();
    if (paragraph_ == nullptr) {
        return false;
    }

    const auto oldCursor = cursorUtf8_;
    const auto oldAffinity = affinity_;
    const auto hit =
            paragraph_->getGlyphPositionAtCoordinate(x + scrollX_ - visualOffsetX(), y + scrollY_ - visualOffsetY());
    const auto& displayMap = activeDisplayBoundaryMap();
    const auto displayUtf8 = displayMap.utf16ToUtf8(hit.position < 0 ? 0 : static_cast<size_t>(hit.position));
    const auto utf8 = committedUtf8FromDisplay(displayUtf8);
    const bool clearedComposition = clearComposition();
    const auto snappedUtf8 = boundaryMap_.snapUtf8(utf8, TextBoundarySnapMode::Nearest);
    bool selectionChanged = false;
    if (extendSelection) {
        const auto anchor = hasSelection() ? selectionAnchorUtf8_ : oldCursor;
        const auto anchorAffinity = hasSelection() ? selectionAnchorAffinity_ : oldAffinity;
        selectionChanged = setSelectionUtf8(anchor, snappedUtf8, anchorAffinity, hit.affinity);
    } else {
        cursorUtf8_ = snappedUtf8;
        affinity_ = hit.affinity;
        markCaretGeometryDirty();
        selectionChanged = clearSelection();
        resetSelectionToCursor();
        ensureCaretVisible();
    }
    const bool changed = clearedComposition || selectionChanged || cursorUtf8_ != oldCursor || affinity_ != oldAffinity;
    if (changed) {
        breakUndoGroup();
    }
    return changed;
}

bool EditableText::undo() {
    if (undoStack_.empty()) {
        return false;
    }

    auto group = std::move(undoStack_.back());
    undoStack_.pop_back();
    restoreEditState(group.before);
    redoStack_.push_back(std::move(group));
    breakUndoGroup();
    return true;
}

bool EditableText::redo() {
    if (redoStack_.empty()) {
        return false;
    }

    auto group = std::move(redoStack_.back());
    redoStack_.pop_back();
    restoreEditState(group.after);
    undoStack_.push_back(std::move(group));
    pruneEditHistory(undoStack_);
    breakUndoGroup();
    return true;
}

void EditableText::breakUndoGroup() {
    undoMergeBarrier_ = true;
}

void EditableText::ensureCaretVisible() {
    rebuildParagraphIfNeeded();
    ensureRectVisible(activeEnsureVisibleRect());
}

bool EditableText::scrollByX(SkScalar delta) {
    if (!std::isfinite(delta)) {
        return false;
    }

    rebuildParagraphIfNeeded();
    const auto previous = scrollX_;
    if (softWrap_) {
        scrollX_ = 0.0f;
        return scrollX_ != previous;
    }

    const auto maxScrollX = std::max<SkScalar>(0.0f, contentWidth() - viewportWidth_);
    scrollX_ = ClampScalar(scrollX_ + delta, 0.0f, maxScrollX);
    return scrollX_ != previous;
}

bool EditableText::scrollByY(SkScalar delta) {
    if (!std::isfinite(delta)) {
        return false;
    }

    rebuildParagraphIfNeeded();
    const auto previous = scrollY_;
    scrollY_ = ClampScalar(scrollY_ + delta, 0.0f, maxScrollY());
    return scrollY_ != previous;
}

EditableTextCaretRect EditableText::getCaretRect() {
    ensureCaretGeometryCache();
    return caretRectCache_;
}

EditableTextCaretRect EditableText::getCaretRectForDisplayOffset(size_t displayUtf8) {
    rebuildParagraphIfNeeded();
    EditableTextCaretRect rect;
    if (paragraph_ == nullptr) {
        rect.right = caretWidth_;
        rect.bottom = ToFloat(ResolveStyleVerticalMetrics(textStyle_).height);
        return rect;
    }

    CachedLineInfo lineMetrics;
    const auto& displayMap = activeDisplayBoundaryMap();
    const auto utf16Length = displayMap.utf16Length();
    int lineNumber = 0;
    const bool hasLineMetrics = resolveLineMetricsForDisplayUtf8(displayUtf8, affinity_, lineMetrics, lineNumber);
    const auto fallbackMetrics = ResolveStyleVerticalMetrics(textStyle_);
    auto top = 0.0f;
    auto bottom = ToFloat(fallbackMetrics.height);
    if (hasLineMetrics) {
        top = ToFloat(lineMetrics.top);
        bottom = ToFloat(lineMetrics.bottom);
        if (!(bottom > top)) {
            top = 0.0f;
            bottom = ToFloat(fallbackMetrics.height);
        }
    }

    SkScalar x = EmptyCaretX(paragraphStyle_.effective_align(), viewportWidth_, caretWidth_);
    if (hasLineMetrics) {
        x = caretXForDisplayOffset(displayUtf8, lineMetrics, displayMap);
    } else if (utf16Length > 0) {
        x = contentWidth();
    }

    const auto offsetX = visualOffsetX();
    rect.left = x + offsetX;
    rect.right = x + caretWidth_ + offsetX;
    const auto offsetY = visualOffsetY();
    rect.top = top + offsetY;
    rect.bottom = bottom + offsetY;
    return rect;
}

EditableTextCaretRect EditableText::getCompositionRect() {
    ensureCaretGeometryCache();
    return compositionRectCache_;
}

EditableText::CaretCacheKey EditableText::currentCaretCacheKey() const {
    uint8_t autoMarginMask = 0;
    if (autoMarginLeft_) {
        autoMarginMask |= 1U << 0;
    }
    if (autoMarginTop_) {
        autoMarginMask |= 1U << 1;
    }
    if (autoMarginRight_) {
        autoMarginMask |= 1U << 2;
    }
    if (autoMarginBottom_) {
        autoMarginMask |= 1U << 3;
    }
    return CaretCacheKey{
            cursorUtf8_,
            static_cast<int32_t>(affinity_),
            caretWidth_,
            viewportWidth_,
            viewportHeight_,
            autoMarginMask,
            !compositionText_.empty(),
    };
}

void EditableText::ensureCaretGeometryCache() {
    rebuildParagraphIfNeeded();
    const auto key = currentCaretCacheKey();
    if (!caretGeometryDirty_ && caretCacheKey_ == key) {
        return;
    }

    caretRectCache_ = getCaretRectForDisplayOffset(displayCaretUtf8());
    compositionRectCache_ = caretRectCache_;
    if (paragraph_ != nullptr && !compositionText_.empty()) {
        const auto& displayMap = activeDisplayBoundaryMap();
        const auto startUtf16 = displayMap.utf8ToUtf16(displayCompositionStartUtf8());
        const auto endUtf16 = displayMap.utf8ToUtf16(displayCompositionEndUtf8());
        if (endUtf16 > startUtf16) {
            auto boxes = paragraph_->getRectsForRange(static_cast<unsigned>(startUtf16),
                                                      static_cast<unsigned>(endUtf16),
                                                      ::skia::textlayout::RectHeightStyle::kTight,
                                                      ::skia::textlayout::RectWidthStyle::kTight);
            if (!boxes.empty()) {
                const auto rect = boxes.back().rect;
                const auto offsetX = visualOffsetX();
                const auto offsetY = visualOffsetY();
                compositionRectCache_ = EditableTextCaretRect{
                        ToFloat(rect.left() + offsetX),
                        ToFloat(rect.top() + offsetY),
                        ToFloat(rect.right() + offsetX),
                        ToFloat(rect.bottom() + offsetY),
                };
            }
        }
    }

    caretCacheKey_ = key;
    caretGeometryDirty_ = false;
}

std::vector<EditableTextCaretRect> EditableText::getSelectionRects() {
    const auto selectionRects = getSelectionRectsSnapshot();
    if (selectionRects == nullptr) {
        return {};
    }

    return *selectionRects;
}

EditableTextMetrics EditableText::getMetrics() {
    rebuildParagraphIfNeeded();
    return metricsForParagraph(paragraph_.get(), scrollX_, scrollY_, contentWidth());
}

size_t EditableText::getLineCount() {
    rebuildParagraphIfNeeded();
    return paragraph_ == nullptr ? 0 : paragraph_->lineNumber();
}

bool EditableText::getLineMetrics(size_t lineNumber, EditableTextLineMetrics& metrics) {
    ensureLineCache();
    if (paragraph_ == nullptr || lineNumber >= lineCache_.size()) {
        return false;
    }

    const auto& cached = lineCache_[lineNumber];
    metrics.startUtf8 = committedUtf8FromDisplay(cached.startUtf8);
    metrics.endUtf8 = committedUtf8FromDisplay(cached.endUtf8);
    metrics.ascent = ToFloat(cached.ascent);
    metrics.descent = ToFloat(cached.descent);
    metrics.unscaledAscent = ToFloat(cached.unscaledAscent);
    metrics.height = ToFloat(cached.height);
    metrics.width = ToFloat(cached.width);
    metrics.left = ToFloat(cached.left);
    metrics.baseline = ToFloat(cached.baseline);
    metrics.lineNumber = cached.lineNumber;
    return true;
}

void EditableText::paint(SkCanvas* canvas, SkScalar x, SkScalar y, SkScalar width, SkScalar height) {
    if (canvas == nullptr) {
        return;
    }

    rebuildParagraphIfNeeded();
    const auto ellipsisDisplay = shouldUseEllipsisDisplay();
    auto paintParagraph = ellipsisDisplay ? getPaintParagraphSnapshot() : nullptr;
    auto* paragraph = ellipsisDisplay ? paintParagraph.get() : paragraph_.get();
    const auto paintScrollX = ellipsisDisplay ? 0.0f : scrollX_;
    const auto paintScrollY = ellipsisDisplay ? 0.0f : scrollY_;
    const auto offsetX = ellipsisDisplay ? visualOffsetXForParagraph(paragraph) : visualOffsetX();
    const auto offsetY = ellipsisDisplay ? visualOffsetYForParagraph(paragraph) : visualOffsetY();
    const auto clipToViewport = shouldClipDisplayToViewport();
    canvas->save();
    if (clipToViewport) {
        const auto clipWidth = width > 0.0f ? width : viewportWidth_;
        const auto clipHeight = height > 0.0f ? height : viewportHeight_;
        canvas->clipRect(SkRect::MakeXYWH(x, y, clipWidth, clipHeight));
    }

    const auto selectionRects = ellipsisDisplay ? nullptr : getSelectionRectsSnapshot();
    if (selectionRects != nullptr && !selectionRects->empty()) {
        SkPaint paint;
        paint.setColor(selectionColor_);
        paint.setStyle(SkPaint::kFill_Style);
        for (const auto& rect: *selectionRects) {
            const SkRect drawRect = SkRect::MakeLTRB(x + rect.left - paintScrollX,
                                                     y + rect.top - paintScrollY,
                                                     x + rect.right - paintScrollX,
                                                     y + rect.bottom - paintScrollY);
            if (canvas->quickReject(drawRect)) {
                continue;
            }
            canvas->drawRect(drawRect, paint);
        }
    }

    if (paragraph != nullptr) {
        PaintInputParagraph(paragraph, canvas, x + offsetX - paintScrollX, y + offsetY - paintScrollY);
    }

    if (!ellipsisDisplay && !compositionText_.empty()) {
        const auto composition = getCompositionRect();
        SkPaint paint;
        paint.setColor(caretColor_);
        paint.setStyle(SkPaint::kFill_Style);
        const auto underlineTop = std::max(composition.top, composition.bottom - kCompositionUnderlineHeight);
        canvas->drawRect(SkRect::MakeLTRB(x + composition.left - paintScrollX,
                                          y + underlineTop - paintScrollY,
                                          x + composition.right - paintScrollX,
                                          y + composition.bottom - paintScrollY),
                         paint);
    }

    if (!ellipsisDisplay && caretVisible_ && caretWidth_ > 0.0f) {
        const auto caret = getCaretRect();
        SkPaint paint;
        paint.setColor(caretColor_);
        paint.setStyle(SkPaint::kFill_Style);
        canvas->drawRect(SkRect::MakeLTRB(x + caret.left - paintScrollX,
                                          y + caret.top - paintScrollY,
                                          x + caret.right - paintScrollX,
                                          y + caret.bottom - paintScrollY),
                         paint);
    }

    canvas->restore();
}

std::unique_ptr<EditableTextDrawSnapshot> EditableText::createDrawSnapshot() {
    rebuildParagraphIfNeeded();
    const auto ellipsisDisplay = shouldUseEllipsisDisplay();
    auto paragraph = getPaintParagraphSnapshot();
    auto caretRect = getCaretRect();
    auto compositionRect = getCompositionRect();
    auto selectionRects = ellipsisDisplay ? nullptr : getSelectionRectsSnapshot();
    const auto snapshotScrollX = ellipsisDisplay ? 0.0f : scrollX_;
    const auto snapshotScrollY = ellipsisDisplay ? 0.0f : scrollY_;
    const auto snapshotContentWidth = ellipsisDisplay ? viewportWidth_ : contentWidth();
    auto metrics = metricsForParagraph(paragraph.get(), snapshotScrollX, snapshotScrollY, snapshotContentWidth);
    const auto snapshotOffsetX = ellipsisDisplay ? visualOffsetXForParagraph(paragraph.get()) : visualOffsetX();
    const auto snapshotOffsetY = ellipsisDisplay ? visualOffsetYForParagraph(paragraph.get()) : visualOffsetY();
    return std::make_unique<EditableTextDrawSnapshot>(std::move(paragraph),
                                                  caretRect,
                                                  metrics,
                                                  compositionRect,
                                                  std::move(selectionRects),
                                                  caretWidth_,
                                                  snapshotOffsetX,
                                                  snapshotOffsetY,
                                                  caretColor_,
                                                  selectionColor_,
                                                  !ellipsisDisplay && caretVisible_,
                                                  !ellipsisDisplay && !compositionText_.empty(),
                                                  shouldClipDisplayToViewport());
}

std::string EditableText::sanitizePlainText(const char* text, size_t length) {
    std::string result;
    if (text == nullptr || length == 0) {
        return result;
    }

    result.reserve(length);
    for (size_t i = 0; i < length; ++i) {
        if (text[i] == '\r') {
            result.push_back('\n');
            if (i + 1 < length && text[i + 1] == '\n') {
                ++i;
            }
            continue;
        }
        result.push_back(text[i]);
    }
    return result;
}

void EditableText::configureInputParagraphMetrics() {
    paragraphStyle_.setMaxLines(kEditableTextMaxLines);
    paragraphStyle_.setTextStyle(textStyle_);

    auto strutStyle = paragraphStyle_.getStrutStyle();
    strutStyle.setStrutEnabled(true);
    strutStyle.setForceStrutHeight(true);
    strutStyle.setFontFamilies(textStyle_.getFontFamilies());
    strutStyle.setFontStyle(textStyle_.getFontStyle());
    if (IsFinitePositive(textStyle_.getFontSize())) {
        strutStyle.setFontSize(textStyle_.getFontSize());
    }
    if (IsFinitePositive(textStyle_.getHeight())) {
        strutStyle.setHeight(textStyle_.getHeight());
    }
    strutStyle.setHeightOverride(textStyle_.getHeightOverride());
    strutStyle.setHalfLeading(textStyle_.getHalfLeading());
    paragraphStyle_.setStrutStyle(strutStyle);
}

void EditableText::markParagraphDirty() {
    displayCacheDirty_ = true;
    markLayoutDirty();
}

void EditableText::markLayoutDirty() {
    paragraphDirty_ = true;
    lineCacheDirty_ = true;
    markEllipsisParagraphDirty();
    markVisualGeometryDirty();
}

void EditableText::markEllipsisParagraphDirty() {
    paintParagraphDirty_ = true;
    paintParagraphCache_.reset();
}

void EditableText::markVisualGeometryDirty() {
    markCaretGeometryDirty();
    markSelectionRectsDirty();
}

void EditableText::markCaretGeometryDirty() {
    caretGeometryDirty_ = true;
}

void EditableText::markSelectionStateDirty() {
    if (!compositionText_.empty()) {
        markParagraphDirty();
        return;
    }

    markVisualGeometryDirty();
}

void EditableText::markSelectionRectsDirty() {
    selectionRectsDirty_ = true;
    selectionRectsCache_.reset();
}

bool EditableText::hasIdentityDisplayMapping() const {
    return !maskInput_ && compositionText_.empty();
}

void EditableText::ensureDisplayCache() const {
    if (hasIdentityDisplayMapping() || !displayCacheDirty_) {
        return;
    }

    cachedDisplayState_ = displayTextState();
    cachedDisplayBoundaryMap_.rebuild(cachedDisplayState_.text);
    displayCacheDirty_ = false;
}

const std::string& EditableText::activeDisplayText() const {
    if (hasIdentityDisplayMapping()) {
        return boundaryMap_.text();
    }
    ensureDisplayCache();
    return cachedDisplayState_.text;
}

const TextBoundaryMap& EditableText::activeDisplayBoundaryMap() const {
    if (hasIdentityDisplayMapping()) {
        return boundaryMap_;
    }
    ensureDisplayCache();
    return cachedDisplayBoundaryMap_;
}

size_t EditableText::displayUtf8FromCommitted(size_t committedUtf8) const {
    if (hasIdentityDisplayMapping()) {
        return std::min(committedUtf8, boundaryMap_.utf8Length());
    }
    ensureDisplayCache();
    return cachedDisplayState_.displayUtf8FromCommitted(committedUtf8);
}

void EditableText::ensureLineCache() {
    rebuildParagraphIfNeeded();
    if (!lineCacheDirty_) {
        return;
    }

    lineCache_.clear();
    if (paragraph_ != nullptr) {
        auto* impl = static_cast<::skia::textlayout::ParagraphImpl*>(paragraph_.get());
        impl->ensureUTF16Mapping();
        const auto& dispMap = activeDisplayBoundaryMap();
        const auto& dispText = dispMap.text();
        const bool round = impl->getApplyRoundingHack();
        const auto lines = impl->lines();
        lineCache_.resize(lines.size());
        for (size_t i = 0; i < lines.size(); ++i) {
            const auto& line = lines[i];
            auto& dst = lineCache_[i];
            dst.startUtf16 = impl->getUTF16Index(line.trimmedText().start);
            dst.endExcludingWhitespaceUtf16 = impl->getUTF16Index(line.trimmedText().end);
            dst.endUtf16 = impl->getUTF16Index(line.text().end);
            dst.endIncludingNewlineUtf16 = impl->getUTF16Index(line.textWithNewlines().end);
            dst.hardBreak = line.endsWithHardLineBreak();
            dst.startUtf8 = dispMap.utf16ToUtf8(dst.startUtf16);
            const auto rawEndUtf8 = dispMap.utf16ToUtf8(dst.endUtf16);
            dst.endUtf8 = (dst.hardBreak && rawEndUtf8 > 0 && rawEndUtf8 <= dispText.size() &&
                           dispText[rawEndUtf8 - 1] == '\n')
                                  ? (rawEndUtf8 - 1)
                                  : rawEndUtf8;
            dst.endIncludingNewlineUtf8 = dispMap.utf16ToUtf8(dst.endIncludingNewlineUtf16);
            const auto effectiveEndInc = std::max(dst.endIncludingNewlineUtf8, dst.endUtf8);
            dst.monotonicEndIncUtf8 =
                    i == 0 ? effectiveEndInc : std::max(lineCache_[i - 1].monotonicEndIncUtf8, effectiveEndInc);
            const auto maxRun = line.getMaxRunMetrics();
            dst.ascent = -maxRun.ascent();
            dst.descent = maxRun.descent();
            dst.unscaledAscent = -maxRun.ascent();
            SkScalar h = line.height();
            SkScalar w = line.widthWithoutEllipsis();
            if (round) {
                h = LittleRoundScalar(h);
                w = LittleRoundScalar(w);
            }
            dst.height = h;
            dst.width = w;
            dst.left = line.offset().fX;
            dst.baseline = line.offset().fY + line.height() - line.sizes().descent();
            dst.top = dst.baseline - dst.ascent;
            dst.bottom = dst.baseline + dst.descent;
            dst.maxBottomSoFar = i == 0 ? dst.bottom : std::max(lineCache_[i - 1].maxBottomSoFar, dst.bottom);
            dst.lineNumber = i;
        }
        for (size_t i = lines.size(); i > 0; --i) {
            const size_t idx = i - 1;
            lineCache_[idx].minTopFromHere =
                    (idx + 1 == lines.size()) ? lineCache_[idx].top
                                              : std::min(lineCache_[idx].top, lineCache_[idx + 1].minTopFromHere);
        }
    }

    lineCacheDirty_ = false;
}

void EditableText::rebuildParagraphIfNeeded() {
    if (!paragraphDirty_ && paragraph_ != nullptr) {
        return;
    }

    paragraph_ = std::shared_ptr<::skia::textlayout::Paragraph>(buildParagraph());
    noWrapMeasuredWidth_ =
            softWrap_ || paragraph_ == nullptr
                    ? 0.0f
                    : ResolveNoWrapContentWidth(paragraph_.get(), activeDisplayBoundaryMap().utf16Length());
    paragraphDirty_ = false;
    lineCacheDirty_ = true;
    caretGeometryDirty_ = true;
    const auto maxScrollX = softWrap_ ? 0.0f : std::max<SkScalar>(0.0f, contentWidth() - viewportWidth_);
    scrollX_ = ClampScalar(scrollX_, 0.0f, maxScrollX);
    scrollY_ = ClampScalar(scrollY_, 0.0f, maxScrollY());
}

std::unique_ptr<::skia::textlayout::Paragraph> EditableText::buildParagraph() const {
    const auto& dispMap = activeDisplayBoundaryMap();
    return buildParagraphForText(dispMap.text(), dispMap.utf16Length(), false);
}

std::unique_ptr<::skia::textlayout::Paragraph>
EditableText::buildParagraphForText(const std::string& text, size_t utf16Length, bool ellipsize) const {
    auto fontCollection = GetFontCollection();
    auto unicodeProvider = GetUnicodeProvider();
    auto paragraphStyle = paragraphStyle_;
    if (paragraphDirectionMode_ == 2) {
        paragraphStyle.setTextDirection(ResolveAutoTextDirection(text));
    }
    if (ellipsize) {
        paragraphStyle.setMaxLines(1);
        paragraphStyle.setEllipsis(SkString(ellipsisText_.c_str()));
    }

    auto builder =
            fontCollection->MakeInputParagraphBuilder(paragraphStyle, textStyleDeclaration_, unicodeProvider->unwrap());
    builder->addText(text.c_str(), text.size());
    auto paragraph = builder->Build();
    if (softWrap_ || ellipsize) {
        paragraph->layout(viewportWidth_);
    } else {
        paragraph->layout(ResolveNoWrapProbeLayoutWidth(text.size(), textStyle_.getFontSize(), viewportWidth_));
        const auto measuredWidth = ResolveNoWrapContentWidth(paragraph.get(), utf16Length);
        paragraph->layout(ResolveNoWrapLayoutWidth(viewportWidth_, measuredWidth));
    }

    // Pre-populate lazy SkParagraph UTF-16 and text-blob caches before sharing across threads.
    auto* impl = static_cast<::skia::textlayout::ParagraphImpl*>(paragraph.get());
    impl->ensureUTF16Mapping();
    for (auto& line: impl->lines()) {
        line.ensureTextBlobCachePopulated();
    }
    return paragraph;
}

std::unique_ptr<::skia::textlayout::Paragraph> EditableText::buildPaintParagraph() const {
    const auto& dispMap = activeDisplayBoundaryMap();
    return buildParagraphForText(dispMap.text(), dispMap.utf16Length(), shouldUseEllipsisDisplay());
}

std::shared_ptr<::skia::textlayout::Paragraph> EditableText::getPaintParagraphSnapshot() {
    rebuildParagraphIfNeeded();
    if (!shouldUseEllipsisDisplay()) {
        return paragraph_;
    }
    if (paintParagraphDirty_ || paintParagraphCache_ == nullptr) {
        auto paragraph = buildPaintParagraph();
        paintParagraphCache_ = std::shared_ptr<::skia::textlayout::Paragraph>(std::move(paragraph));
        paintParagraphDirty_ = false;
    }

    return paintParagraphCache_;
}

std::shared_ptr<const std::vector<EditableTextCaretRect>> EditableText::getSelectionRectsSnapshot() {
    rebuildParagraphIfNeeded();
    if (selectionRectsDirty_ || selectionRectsCache_ == nullptr) {
        selectionRectsCache_ = std::make_shared<std::vector<EditableTextCaretRect>>(buildSelectionRects());
        selectionRectsDirty_ = false;
    }

    return selectionRectsCache_;
}

bool EditableText::shouldUseEllipsisDisplay() const {
    return !focused_ && singleLineInput_ && textOverflow_ == TextOverflow::Ellipsis && compositionText_.empty();
}

bool EditableText::shouldClipDisplayToViewport() const {
    return focused_ || !singleLineInput_ || textOverflow_ != TextOverflow::Overflow;
}

EditableTextMetrics EditableText::metricsForParagraph(::skia::textlayout::Paragraph* paragraph,
                                              SkScalar scrollX,
                                              SkScalar scrollY,
                                              SkScalar contentWidthValue) const {
    EditableTextMetrics metrics;
    metrics.viewportWidth = viewportWidth_;
    metrics.viewportHeight = viewportHeight_;
    metrics.scrollX = scrollX;
    metrics.scrollY = scrollY;
    if (paragraph == nullptr) {
        return metrics;
    }

    metrics.height = paragraph->getHeight();
    metrics.longestLine = paragraph->getLongestLine();
    metrics.minIntrinsicWidth = paragraph->getMinIntrinsicWidth();
    metrics.maxIntrinsicWidth = paragraph->getMaxIntrinsicWidth();
    metrics.contentWidth = contentWidthValue;
    return metrics;
}

std::string EditableText::displayText() const {
    return activeDisplayText();
}

EditableText::DisplayTextState EditableText::displayTextState() const {
    DisplayTextBuilder builder;
    const auto& committedText = boundaryMap_.text();
    const auto compositionStart = compositionStartUtf8();
    const auto replacedEnd = compositionReplacedEndUtf8();

    auto appendCommittedRange = [&](size_t startUtf8, size_t endUtf8) {
        if (!maskInput_) {
            AppendRawDisplayRange(builder, committedText, startUtf8, endUtf8, startUtf8);
            return;
        }

        for (size_t boundaryIndex = 0; boundaryIndex + 1 < boundaryMap_.boundaryCount(); ++boundaryIndex) {
            const auto clusterStart = boundaryMap_.boundaryAt(boundaryIndex);
            const auto clusterEnd = boundaryMap_.boundaryAt(boundaryIndex + 1);
            if (clusterEnd <= startUtf8) {
                continue;
            }
            if (clusterStart >= endUtf8) {
                break;
            }
            if (clusterStart < startUtf8 || clusterEnd > endUtf8) {
                continue;
            }

            if (IsSingleNewlineCluster(committedText, clusterStart, clusterEnd)) {
                AppendRawDisplayRange(builder, committedText, clusterStart, clusterEnd, clusterStart);
            } else {
                AppendMaskedCluster(builder, maskText_, clusterStart, clusterEnd);
            }
        }
        builder.committedUtf8ForDisplayUtf8.back() = endUtf8;
    };

    size_t compositionDisplayStart = 0;
    size_t compositionDisplayEnd = 0;
    auto appendComposition = [&]() {
        if (compositionText_.empty()) {
            return;
        }

        const auto displayStart = builder.text.size();
        if (!maskInput_) {
            AppendCompositionDisplayRange(builder,
                                          compositionText_,
                                          0,
                                          compositionText_.size(),
                                          compositionStart,
                                          replacedEnd);
        } else {
            TextBoundaryMap compositionMap(compositionText_);
            builder.committedUtf8ForDisplayUtf8.back() = compositionStart;
            for (size_t boundaryIndex = 0; boundaryIndex + 1 < compositionMap.boundaryCount(); ++boundaryIndex) {
                const auto clusterStart = compositionMap.boundaryAt(boundaryIndex);
                const auto clusterEnd = compositionMap.boundaryAt(boundaryIndex + 1);
                const auto& text = compositionMap.text();
                if (IsSingleNewlineCluster(text, clusterStart, clusterEnd)) {
                    AppendCompositionDisplayRange(builder,
                                                  text,
                                                  clusterStart,
                                                  clusterEnd,
                                                  compositionStart,
                                                  compositionStart);
                } else {
                    AppendMaskedCluster(builder, maskText_, compositionStart, compositionStart);
                }
            }
            builder.committedUtf8ForDisplayUtf8.back() = replacedEnd;
        }
        const auto displayEnd = builder.text.size();
        compositionDisplayStart = displayStart;
        compositionDisplayEnd = displayEnd;
    };

    if (compositionText_.empty()) {
        appendCommittedRange(0, committedText.size());
    } else {
        appendCommittedRange(0, compositionStart);
        appendComposition();
        appendCommittedRange(replacedEnd, committedText.size());
    }

    DisplayTextState state;
    state.text = std::move(builder.text);
    state.committedUtf8ForDisplayUtf8 = std::move(builder.committedUtf8ForDisplayUtf8);
    state.displayUtf8ForCommittedUtf8 =
            BuildDisplayUtf8ForCommittedUtf8(state.committedUtf8ForDisplayUtf8, boundaryMap_.utf8Length());
    if (!compositionText_.empty()) {
        state.compositionStartUtf8 = compositionDisplayStart;
        state.compositionEndUtf8 = std::max(compositionDisplayStart, compositionDisplayEnd);
    } else {
        state.compositionStartUtf8 =
                state.displayUtf8FromCommitted(boundaryMap_.snapUtf8(cursorUtf8_, TextBoundarySnapMode::Nearest));
        state.compositionEndUtf8 = state.compositionStartUtf8;
    }
    return state;
}

TextBoundaryMap EditableText::displayBoundaryMap() const {
    return activeDisplayBoundaryMap();
}

size_t EditableText::displayCaretUtf8() const {
    if (compositionText_.empty()) {
        return displayUtf8FromCommitted(boundaryMap_.snapUtf8(cursorUtf8_, TextBoundarySnapMode::Nearest));
    }

    ensureDisplayCache();
    return cachedDisplayState_.compositionEndUtf8;
}

size_t EditableText::displayCompositionStartUtf8() const {
    if (compositionText_.empty()) {
        return displayCaretUtf8();
    }

    ensureDisplayCache();
    return cachedDisplayState_.compositionStartUtf8;
}

size_t EditableText::displayCompositionEndUtf8() const {
    if (compositionText_.empty()) {
        return displayCaretUtf8();
    }

    ensureDisplayCache();
    return cachedDisplayState_.compositionEndUtf8;
}

size_t EditableText::compositionStartUtf8() const {
    if (hasSelection()) {
        return selectionStartUtf8();
    }

    return boundaryMap_.snapUtf8(cursorUtf8_, TextBoundarySnapMode::Nearest);
}

size_t EditableText::compositionReplacedEndUtf8() const {
    if (hasSelection()) {
        return selectionEndUtf8();
    }

    return compositionStartUtf8();
}

size_t EditableText::committedUtf8FromDisplay(size_t displayUtf8) const {
    if (hasIdentityDisplayMapping()) {
        return std::min(displayUtf8, boundaryMap_.utf8Length());
    }
    ensureDisplayCache();
    return cachedDisplayState_.committedUtf8FromDisplay(displayUtf8);
}

std::vector<EditableTextCaretRect> EditableText::buildSelectionRects() {
    if (!hasSelection() || !compositionText_.empty()) {
        return {};
    }

    return getRectsForCommittedRange(selectionStartUtf8(), selectionEndUtf8());
}

std::vector<EditableTextCaretRect> EditableText::getRectsForCommittedRange(size_t startUtf8, size_t endUtf8) {
    ensureLineCache();
    if (paragraph_ == nullptr || endUtf8 <= startUtf8) {
        return {};
    }

    const auto& displayMap = activeDisplayBoundaryMap();
    startUtf8 = displayUtf8FromCommitted(startUtf8);
    endUtf8 = displayUtf8FromCommitted(endUtf8);
    if (endUtf8 <= startUtf8) {
        return {};
    }

    const auto startUtf16 = displayMap.utf8ToUtf16(startUtf8);
    const auto endUtf16 = displayMap.utf8ToUtf16(endUtf8);
    if (endUtf16 <= startUtf16) {
        return {};
    }

    auto boxes = paragraph_->getRectsForRange(static_cast<unsigned>(startUtf16),
                                              static_cast<unsigned>(endUtf16),
                                              ::skia::textlayout::RectHeightStyle::kTight,
                                              ::skia::textlayout::RectWidthStyle::kTight);

    // Keep SkParagraph's visual x slices, but normalize highlight height per line across font fallback runs.
    const auto offsetX = visualOffsetX();
    const auto offsetY = visualOffsetY();
    const auto fallbackMetrics = ResolveStyleVerticalMetrics(textStyle_);
    const size_t lineCount = lineCache_.size();
    size_t hintLine = 0;
    std::vector<EditableTextCaretRect> rects;
    rects.reserve(boxes.size());
    for (const auto& box: boxes) {
        if (!(box.rect.right() > box.rect.left()) || !(box.rect.bottom() > box.rect.top())) {
            continue;
        }

        auto selectionTop = ToFloat(box.rect.top() + offsetY);
        auto selectionBottom = ToFloat(box.rect.bottom() + offsetY);
        const auto lineProbeY = (box.rect.top() + box.rect.bottom()) * 0.5;
        if (lineCount > 0) {
            size_t searchStart = 0;
            if (hintLine < lineCount &&
                (hintLine == 0 || lineCache_[hintLine - 1].maxBottomSoFar < lineProbeY - 0.001)) {
                searchStart = hintLine;
            } else {
                auto it = std::lower_bound(lineCache_.begin(),
                                           lineCache_.end(),
                                           lineProbeY - 0.001,
                                           [](const CachedLineInfo& info, double target) {
                                               return info.maxBottomSoFar < target;
                                           });
                searchStart = static_cast<size_t>(it - lineCache_.begin());
            }

            for (size_t line = searchStart; line < lineCount; ++line) {
                const auto& lineInfo = lineCache_[line];
                if (lineInfo.minTopFromHere > lineProbeY + 0.001) {
                    break;
                }
                if (lineProbeY + 0.001 < lineInfo.top || lineProbeY - 0.001 > lineInfo.bottom) {
                    continue;
                }

                selectionTop = ToFloat(lineInfo.top + offsetY);
                selectionBottom = ToFloat(lineInfo.bottom + offsetY);
                hintLine = line;
                break;
            }
        }

        if (!(selectionBottom > selectionTop)) {
            selectionTop = ToFloat(offsetY);
            selectionBottom = ToFloat(offsetY + fallbackMetrics.height);
        }

        rects.push_back(EditableTextCaretRect{
                ToFloat(box.rect.left() + offsetX),
                selectionTop,
                ToFloat(box.rect.right() + offsetX),
                selectionBottom,
        });
    }
    return RemoveSelectionRectOverlaps(rects);
}

bool EditableText::getLineMetricsAt(int lineNumber, CachedLineInfo& lineMetrics) {
    ensureLineCache();
    if (lineNumber < 0 || static_cast<size_t>(lineNumber) >= lineCache_.size()) {
        return false;
    }

    lineMetrics = lineCache_[static_cast<size_t>(lineNumber)];
    return true;
}

bool EditableText::resolveLineMetricsForDisplayUtf8(size_t displayUtf8,
                                                ::skia::textlayout::Affinity affinity,
                                                CachedLineInfo& lineMetrics,
                                                int& lineNumber) {
    ensureLineCache();
    if (paragraph_ == nullptr || lineCache_.empty()) {
        return false;
    }

    const auto lineCount = static_cast<int>(lineCache_.size());
    const auto& displayMap = activeDisplayBoundaryMap();
    const auto displayLength = displayMap.utf8Length();
    const auto clamped = std::min(displayUtf8, displayLength);

    auto it = std::lower_bound(lineCache_.begin(),
                               lineCache_.end(),
                               clamped,
                               [](const CachedLineInfo& info, size_t target) {
                                   return info.monotonicEndIncUtf8 < target;
                               });
    int startLine = it == lineCache_.end() ? (lineCount - 1) : static_cast<int>(it - lineCache_.begin());

    for (int line = startLine; line < lineCount; ++line) {
        const auto& current = lineCache_[static_cast<size_t>(line)];
        const auto start = current.startUtf8;
        const auto end = current.endUtf8;
        const auto endIncludingNewline = std::max(current.endIncludingNewlineUtf8, end);
        if (clamped < start) {
            continue;
        }
        if (clamped == start) {
            lineMetrics = current;
            lineNumber = line;
            return true;
        }
        if (clamped < end) {
            lineMetrics = current;
            lineNumber = line;
            return true;
        }
        if (clamped == end) {
            if (!current.hardBreak && affinity == ::skia::textlayout::Affinity::kDownstream && line + 1 < lineCount) {
                const auto& next = lineCache_[static_cast<size_t>(line + 1)];
                if (next.startUtf8 == clamped) {
                    lineMetrics = next;
                    lineNumber = line + 1;
                    return true;
                }
            }

            lineMetrics = current;
            lineNumber = line;
            return true;
        }
        if (clamped < endIncludingNewline) {
            lineMetrics = current;
            lineNumber = line;
            return true;
        }
        if (clamped == endIncludingNewline) {
            if (line + 1 < lineCount) {
                const auto& next = lineCache_[static_cast<size_t>(line + 1)];
                if (next.startUtf8 == clamped) {
                    lineMetrics = next;
                    lineNumber = line + 1;
                    return true;
                }
            }

            const auto& displayTextValue = displayMap.text();
            if (clamped == displayLength && current.hardBreak && !displayTextValue.empty() &&
                displayTextValue.back() == '\n') {
                const auto utf16 = displayMap.utf8ToUtf16(clamped);
                lineMetrics = current;
                lineMetrics.startUtf8 = clamped;
                lineMetrics.endUtf8 = clamped;
                lineMetrics.endIncludingNewlineUtf8 = clamped;
                lineMetrics.monotonicEndIncUtf8 = clamped;
                lineMetrics.startUtf16 = utf16;
                lineMetrics.endUtf16 = utf16;
                lineMetrics.endExcludingWhitespaceUtf16 = utf16;
                lineMetrics.endIncludingNewlineUtf16 = utf16;
                lineMetrics.hardBreak = false;
                lineMetrics.width = 0.0;
                lineMetrics.left = EmptyCaretX(paragraphStyle_.effective_align(), viewportWidth_, caretWidth_);
                const auto lineAdvance = std::isfinite(current.height) && current.height > 0.0
                                                 ? current.height
                                                 : current.ascent + current.descent;
                if (std::isfinite(lineAdvance) && lineAdvance > 0.0) {
                    lineMetrics.baseline = current.baseline + lineAdvance;
                }
                lineMetrics.top = lineMetrics.baseline - lineMetrics.ascent;
                lineMetrics.bottom = lineMetrics.baseline + lineMetrics.descent;
                lineMetrics.lineNumber = current.lineNumber + 1;
                lineNumber = line + 1;
                return true;
            }

            lineMetrics = current;
            lineNumber = line;
            return true;
        }
    }

    lineMetrics = lineCache_.back();
    lineNumber = lineCount - 1;
    return true;
}

SkScalar EditableText::caretXForDisplayOffset(size_t displayUtf8,
                                          const CachedLineInfo& lineMetrics,
                                          const TextBoundaryMap& displayMap) {
    if (displayMap.utf8Length() == 0) {
        return EmptyCaretX(paragraphStyle_.effective_align(), viewportWidth_, caretWidth_);
    }

    const auto lineStartUtf8 = lineMetrics.startUtf8;
    const auto lineEndUtf8 = lineMetrics.hardBreak ? lineMetrics.endUtf8 : lineMetrics.endIncludingNewlineUtf8;
    if (displayUtf8 <= lineStartUtf8) {
        return ToFloat(lineMetrics.left);
    }

    const auto caretUtf16 = displayMap.utf8ToUtf16(displayUtf8);
    const auto utf16Length = displayMap.utf16Length();
    if (utf16Length == 0) {
        return ToFloat(lineMetrics.left);
    }

    ::skia::textlayout::Paragraph::GlyphInfo glyphInfo;
    auto glyphProbeUtf16 = caretUtf16;
    if (displayUtf8 >= lineEndUtf8 && lineEndUtf8 > lineStartUtf8) {
        glyphProbeUtf16 = displayMap.utf8ToUtf16(displayMap.previousBoundary(lineEndUtf8));
    } else if (glyphProbeUtf16 >= utf16Length) {
        glyphProbeUtf16 = utf16Length - 1;
    }

    if (!paragraph_->getGlyphInfoAtUTF16Offset(glyphProbeUtf16, &glyphInfo)) {
        return ToFloat(lineMetrics.left + lineMetrics.width);
    }

    const bool atClusterEnd = caretUtf16 >= glyphInfo.fGraphemeClusterTextRange.end;
    const bool rtl = glyphInfo.fDirection == ::skia::textlayout::TextDirection::kRtl;
    if (atClusterEnd) {
        return rtl ? glyphInfo.fGraphemeLayoutBounds.left() : glyphInfo.fGraphemeLayoutBounds.right();
    }
    return rtl ? glyphInfo.fGraphemeLayoutBounds.right() : glyphInfo.fGraphemeLayoutBounds.left();
}

size_t EditableText::displayUtf8ForLineX(int lineNumber, SkScalar x, ::skia::textlayout::Affinity& affinity) {
    x -= visualOffsetX();
    CachedLineInfo lineMetrics;
    if (!getLineMetricsAt(lineNumber, lineMetrics)) {
        affinity = ::skia::textlayout::Affinity::kDownstream;
        return displayUtf8FromCommitted(boundaryMap_.snapUtf8(cursorUtf8_, TextBoundarySnapMode::Nearest));
    }

    const auto lineLeft = ToFloat(lineMetrics.left);
    const auto lineRight = ToFloat(lineMetrics.left + lineMetrics.width);
    const auto& displayMap = activeDisplayBoundaryMap();
    const auto lineStartUtf8 = lineMetrics.startUtf8;
    const auto lineEndUtf8 = lineMetrics.endUtf8;
    if (x <= lineLeft || lineEndUtf8 <= lineStartUtf8) {
        affinity = ::skia::textlayout::Affinity::kDownstream;
        return lineStartUtf8;
    }
    if (x >= lineRight) {
        affinity = ::skia::textlayout::Affinity::kUpstream;
        return lineEndUtf8;
    }

    const auto lineTop = ToFloat(lineMetrics.top);
    const auto lineBottom = ToFloat(lineMetrics.bottom);
    const auto y = (lineTop + lineBottom) * 0.5f;
    const auto hit = paragraph_->getGlyphPositionAtCoordinate(x, y);
    auto displayUtf8 = displayMap.utf16ToUtf8(hit.position < 0 ? 0 : static_cast<size_t>(hit.position));
    displayUtf8 = std::max<size_t>(lineStartUtf8, std::min<size_t>(displayUtf8, lineEndUtf8));
    affinity = hit.affinity;
    return displayUtf8;
}

bool EditableText::moveToUtf8(size_t targetUtf8,
                          ::skia::textlayout::Affinity targetAffinity,
                          bool extendSelection,
                          bool shouldResetPreferredCaretX) {
    const auto oldCursor = cursorUtf8_;
    const auto oldAffinity = affinity_;
    const auto target =
            boundaryMap_.snapUtf8(std::min(targetUtf8, boundaryMap_.utf8Length()), TextBoundarySnapMode::Nearest);

    bool changed = false;
    if (extendSelection) {
        const auto anchor = hasSelection() ? selectionAnchorUtf8_ : cursorUtf8_;
        const auto anchorAffinity = hasSelection() ? selectionAnchorAffinity_ : affinity_;
        changed = setSelectionUtf8(anchor, target, anchorAffinity, targetAffinity);
    } else {
        cursorUtf8_ = target;
        affinity_ = targetAffinity;
        markCaretGeometryDirty();
        const bool hadSelection = hasSelection();
        resetSelectionToCursor();
        ensureCaretVisible();
        changed = hadSelection || cursorUtf8_ != oldCursor || affinity_ != oldAffinity;
        if (changed) {
            breakUndoGroup();
        }
    }

    if (shouldResetPreferredCaretX) {
        resetPreferredCaretX();
    }
    return changed;
}

bool EditableText::moveVertical(int lineDelta, bool extendSelection, bool clampToDocument) {
    const bool clearedComposition = clearComposition();
    ensureLineCache();
    if (paragraph_ == nullptr || lineCache_.empty() || lineDelta == 0) {
        if (clearedComposition) {
            breakUndoGroup();
        }
        return clearedComposition;
    }

    CachedLineInfo currentLineMetrics;
    int currentLine = 0;
    const auto displayCursor =
            displayUtf8FromCommitted(boundaryMap_.snapUtf8(cursorUtf8_, TextBoundarySnapMode::Nearest));
    if (!resolveLineMetricsForDisplayUtf8(displayCursor, affinity_, currentLineMetrics, currentLine)) {
        if (clearedComposition) {
            breakUndoGroup();
        }
        return clearedComposition;
    }

    const auto lineCount = static_cast<int>(lineCache_.size());
    const auto targetLine = clampToDocument ? std::clamp(currentLine + lineDelta, 0, lineCount - 1)
                                            : currentLine + lineDelta;
    if (targetLine < 0 || targetLine >= lineCount || (clampToDocument && targetLine == currentLine)) {
        if (clearedComposition) {
            breakUndoGroup();
        }
        return clearedComposition;
    }

    if (!std::isfinite(preferredCaretX_)) {
        preferredCaretX_ = getCaretRect().left;
    }
    const auto targetX = preferredCaretX_;
    ::skia::textlayout::Affinity targetAffinity = ::skia::textlayout::Affinity::kDownstream;
    const auto displayTarget = displayUtf8ForLineX(targetLine, targetX, targetAffinity);
    const auto target = committedUtf8FromDisplay(displayTarget);
    const bool moved = moveToUtf8(target, targetAffinity, extendSelection, false);
    preferredCaretX_ = targetX;
    if (clearedComposition && !moved) {
        breakUndoGroup();
    }
    return clearedComposition || moved;
}

size_t EditableText::selectionStartUtf8() const {
    const auto anchor = boundaryMap_.snapUtf8(selectionAnchorUtf8_, TextBoundarySnapMode::Nearest);
    const auto focus = boundaryMap_.snapUtf8(selectionFocusUtf8_, TextBoundarySnapMode::Nearest);
    return std::min(anchor, focus);
}

size_t EditableText::selectionEndUtf8() const {
    const auto anchor = boundaryMap_.snapUtf8(selectionAnchorUtf8_, TextBoundarySnapMode::Nearest);
    const auto focus = boundaryMap_.snapUtf8(selectionFocusUtf8_, TextBoundarySnapMode::Nearest);
    return std::max(anchor, focus);
}

SkScalar EditableText::visualOffsetX() {
    rebuildParagraphIfNeeded();
    return visualOffsetXForParagraph(paragraph_.get());
}

SkScalar EditableText::visualOffsetXForParagraph(::skia::textlayout::Paragraph* paragraph) const {
    if ((!autoMarginLeft_ && !autoMarginRight_) || paragraph == nullptr) {
        return 0.0f;
    }

    const auto contentWidthValue = visualContentWidthForParagraph(paragraph);
    if (!IsFinitePositive(viewportWidth_) || !IsFinitePositive(contentWidthValue) ||
        contentWidthValue >= viewportWidth_) {
        return 0.0f;
    }

    const auto spare = viewportWidth_ - contentWidthValue;
    if (autoMarginLeft_ && autoMarginRight_) {
        return spare * 0.5f;
    }
    return autoMarginLeft_ ? spare : 0.0f;
}

SkScalar EditableText::visualContentWidthForParagraph(::skia::textlayout::Paragraph* paragraph) const {
    if (paragraph == nullptr) {
        return caretWidth_;
    }

    auto width = std::max<SkScalar>(0.0f, paragraph->getLongestLine());
    width = std::max(width, paragraph->getMaxIntrinsicWidth());
    if (!softWrap_) {
        if (paragraph == paragraph_.get()) {
            width = std::max(width, noWrapMeasuredWidth_);
        } else {
            width = std::max(width, ResolveNoWrapContentWidth(paragraph, activeDisplayBoundaryMap().utf16Length()));
        }
    }

    return std::max<SkScalar>(caretWidth_, std::ceil(width + caretWidth_));
}

SkScalar EditableText::visualOffsetY() {
    rebuildParagraphIfNeeded();
    return visualOffsetYForParagraph(paragraph_.get());
}

SkScalar EditableText::visualOffsetYForParagraph(::skia::textlayout::Paragraph* paragraph) const {
    const auto verticalMetrics = ResolveStyleVerticalMetrics(textStyle_);
    if (paragraph == nullptr) {
        if (!autoMarginTop_ && !autoMarginBottom_) {
            return 0.0f;
        }
        const auto spare = viewportHeight_ - verticalMetrics.height;
        if (!(spare > 0.0f)) {
            return 0.0f;
        }
        if (autoMarginTop_ && autoMarginBottom_) {
            return spare * 0.5f;
        }
        return autoMarginTop_ ? spare : 0.0f;
    }

    if (!autoMarginTop_ && !autoMarginBottom_) {
        return 0.0f;
    }

    auto* impl = static_cast<::skia::textlayout::ParagraphImpl*>(paragraph);
    const auto lines = impl->lines();
    if (lines.empty()) {
        return BaselineOffsetY(viewportHeight_, verticalMetrics.ascent, verticalMetrics);
    }

    if (lines.size() <= 1) {
        const auto& line0 = lines[0];
        const SkScalar line0Baseline = line0.offset().fY + line0.height() - line0.sizes().descent();
        if (autoMarginTop_ && autoMarginBottom_) {
            return BaselineOffsetY(viewportHeight_, line0Baseline, verticalMetrics);
        }

        if (autoMarginTop_) {
            const auto lineBottom = line0Baseline + line0.getMaxRunMetrics().descent();
            if (!std::isfinite(lineBottom) || lineBottom >= viewportHeight_) {
                return 0.0f;
            }
            return viewportHeight_ - lineBottom;
        }

        return 0.0f;
    }

    const auto height = paragraph->getHeight();
    if (!IsFinitePositive(viewportHeight_) || !IsFinitePositive(height) || height >= viewportHeight_) {
        return 0.0f;
    }

    const auto spare = viewportHeight_ - height;
    if (autoMarginTop_ && autoMarginBottom_) {
        return spare * 0.5f;
    }
    return autoMarginTop_ ? spare : 0.0f;
}

SkScalar EditableText::contentHeight() {
    rebuildParagraphIfNeeded();
    if (paragraph_ == nullptr) {
        return viewportHeight_;
    }

    return std::max(viewportHeight_, std::ceil(paragraph_->getHeight() + visualOffsetY()));
}

SkScalar EditableText::maxScrollY() {
    if (paragraph_ == nullptr) {
        return 0.0f;
    }

    return std::max<SkScalar>(0.0f, std::ceil(paragraph_->getHeight() + visualOffsetY() - viewportHeight_));
}

EditableTextCaretRect EditableText::activeEnsureVisibleRect() {
    if (!compositionText_.empty()) {
        return getCompositionRect();
    }

    return getCaretRect();
}

void EditableText::ensureRectVisible(const EditableTextCaretRect& rect) {
    const auto maxScrollX = std::max<SkScalar>(0.0f, contentWidth() - viewportWidth_);
    const auto maxScrollYValue = maxScrollY();
    const auto left = static_cast<SkScalar>(std::min(rect.left, rect.right));
    const auto right = static_cast<SkScalar>(std::max(rect.left, rect.right));
    const auto top = static_cast<SkScalar>(std::min(rect.top, rect.bottom));
    const auto bottom = static_cast<SkScalar>(std::max(rect.top, rect.bottom));
    if (!std::isfinite(left) || !std::isfinite(right) || !std::isfinite(top) || !std::isfinite(bottom)) {
        scrollX_ = ClampScalar(scrollX_, 0.0f, maxScrollX);
        scrollY_ = ClampScalar(scrollY_, 0.0f, maxScrollYValue);
        return;
    }

    const auto visibleLeft = kCaretScrollPadding;
    const auto visibleRight = std::max<SkScalar>(visibleLeft, viewportWidth_ - kCaretScrollPadding);
    const auto visibleWidth = std::max<SkScalar>(0.0f, visibleRight - visibleLeft);
    const auto rectWidth = std::max<SkScalar>(0.0f, right - left);

    if (rectWidth <= visibleWidth) {
        if (left - scrollX_ < visibleLeft) {
            scrollX_ = left - visibleLeft;
        } else if (right - scrollX_ > visibleRight) {
            scrollX_ = right - visibleRight;
        }
    } else if (right - scrollX_ > visibleRight) {
        scrollX_ = right - visibleRight;
    } else if (left - scrollX_ < visibleLeft) {
        scrollX_ = left - visibleLeft;
    }

    scrollX_ = ClampScalar(scrollX_, 0.0f, maxScrollX);

    const auto visibleTop = kCaretScrollPadding;
    const auto visibleBottom = std::max<SkScalar>(visibleTop, viewportHeight_ - kCaretScrollPadding);
    const auto visibleHeight = std::max<SkScalar>(0.0f, visibleBottom - visibleTop);
    const auto rectHeight = std::max<SkScalar>(0.0f, bottom - top);

    if (rectHeight <= visibleHeight) {
        if (top - scrollY_ < visibleTop) {
            scrollY_ = top - visibleTop;
        } else if (bottom - scrollY_ > visibleBottom) {
            scrollY_ = bottom - visibleBottom;
        }
    } else if (bottom - scrollY_ > visibleBottom) {
        scrollY_ = bottom - visibleBottom;
    } else if (top - scrollY_ < visibleTop) {
        scrollY_ = top - visibleTop;
    }

    scrollY_ = ClampScalar(scrollY_, 0.0f, maxScrollYValue);
}

bool EditableText::resetSelectionToCursor() {
    const auto oldAnchor = selectionAnchorUtf8_;
    const auto oldFocus = selectionFocusUtf8_;
    const auto oldAnchorAffinity = selectionAnchorAffinity_;
    const auto oldFocusAffinity = selectionFocusAffinity_;

    selectionAnchorUtf8_ = boundaryMap_.snapUtf8(cursorUtf8_, TextBoundarySnapMode::Nearest);
    selectionFocusUtf8_ = selectionAnchorUtf8_;
    selectionAnchorAffinity_ = affinity_;
    selectionFocusAffinity_ = affinity_;
    const bool changed = selectionAnchorUtf8_ != oldAnchor || selectionFocusUtf8_ != oldFocus ||
                         selectionAnchorAffinity_ != oldAnchorAffinity || selectionFocusAffinity_ != oldFocusAffinity;
    if (changed) {
        markSelectionStateDirty();
    }
    return changed;
}

void EditableText::resetPreferredCaretX() {
    preferredCaretX_ = std::numeric_limits<SkScalar>::quiet_NaN();
}

bool EditableText::replaceSelectionWith(std::string replacement) {
    if (!hasSelection()) {
        return false;
    }

    const auto start = selectionStartUtf8();
    const auto end = selectionEndUtf8();
    auto next = boundaryMap_.text();
    next.replace(start, end - start, replacement);
    const auto cursor = start + replacement.size();
    replaceText(std::move(next), cursor);
    return true;
}

bool EditableText::deleteSelection() {
    if (!hasSelection()) {
        return false;
    }

    return replaceSelectionWith(std::string());
}

SkScalar EditableText::contentWidth() {
    rebuildParagraphIfNeeded();
    if (softWrap_) {
        return viewportWidth_;
    }
    if (paragraph_ == nullptr) {
        return viewportWidth_;
    }

    const auto measuredWidth = noWrapMeasuredWidth_;
    if (!(measuredWidth > 0.0f)) {
        return viewportWidth_;
    }

    return std::max(viewportWidth_, std::ceil(measuredWidth + caretWidth_));
}

void EditableText::replaceText(std::string text, size_t requestedCursor) {
    boundaryMap_.rebuild(std::move(text));
    compositionText_.clear();
    cursorUtf8_ =
            boundaryMap_.snapUtf8(std::min(requestedCursor, boundaryMap_.utf8Length()), TextBoundarySnapMode::Nearest);
    affinity_ = ::skia::textlayout::Affinity::kDownstream;
    resetSelectionToCursor();
    resetPreferredCaretX();
    markParagraphDirty();
    ensureCaretVisible();
}

EditableText::EditState EditableText::captureEditState() const {
    return EditState{
            boundaryMap_.text(),
            cursorUtf8_,
            affinity_,
            selectionAnchorUtf8_,
            selectionFocusUtf8_,
            selectionAnchorAffinity_,
            selectionFocusAffinity_,
    };
}

void EditableText::restoreEditState(const EditState& state) {
    boundaryMap_.rebuild(state.text);
    compositionText_.clear();
    cursorUtf8_ =
            boundaryMap_.snapUtf8(std::min(state.cursorUtf8, boundaryMap_.utf8Length()), TextBoundarySnapMode::Nearest);
    affinity_ = state.affinity;
    selectionAnchorUtf8_ = boundaryMap_.snapUtf8(std::min(state.selectionAnchorUtf8, boundaryMap_.utf8Length()),
                                                 TextBoundarySnapMode::Nearest);
    selectionFocusUtf8_ = boundaryMap_.snapUtf8(std::min(state.selectionFocusUtf8, boundaryMap_.utf8Length()),
                                                TextBoundarySnapMode::Nearest);
    selectionAnchorAffinity_ = state.selectionAnchorAffinity;
    selectionFocusAffinity_ = state.selectionFocusAffinity;
    resetPreferredCaretX();
    markParagraphDirty();
    ensureCaretVisible();
}

void EditableText::recordEdit(const EditState& before, EditKind kind) {
    const auto after = captureEditState();
    if (editStateEquals(before, after)) {
        return;
    }

    redoStack_.clear();
    const auto now = std::chrono::steady_clock::now();
    if (!undoStack_.empty() && canMergeEdit(undoStack_.back(), kind, before, now)) {
        undoStack_.back().after = after;
        undoStack_.back().updatedAt = now;
    } else {
        undoStack_.push_back(EditGroup{before, after, kind, now});
    }
    pruneEditHistory(undoStack_);
    undoMergeBarrier_ = false;
}

void EditableText::clearEditHistory() {
    undoStack_.clear();
    redoStack_.clear();
    breakUndoGroup();
}

bool EditableText::canMergeEdit(const EditGroup& group,
                            EditKind kind,
                            const EditState& before,
                            std::chrono::steady_clock::time_point now) const {
    if (undoMergeBarrier_ || group.kind != kind || !isMergeableEditKind(kind)) {
        return false;
    }
    if (!editStateEquals(group.after, before)) {
        return false;
    }
    return now - group.updatedAt <= kEditMergeTimeout;
}

void EditableText::pruneEditHistory(std::vector<EditGroup>& stack) {
    while (stack.size() > kMaxEditHistoryGroups) {
        stack.erase(stack.begin());
    }
    while (stack.size() > 1 && editHistoryByteCost(stack) > kMaxEditHistoryBytes) {
        stack.erase(stack.begin());
    }
}

bool EditableText::isMergeableEditKind(EditKind kind) {
    return kind == EditKind::Typing || kind == EditKind::DeleteBackward || kind == EditKind::DeleteForward;
}

bool EditableText::editStateEquals(const EditState& left, const EditState& right) {
    return left.text == right.text && left.cursorUtf8 == right.cursorUtf8 && left.affinity == right.affinity &&
           left.selectionAnchorUtf8 == right.selectionAnchorUtf8 &&
           left.selectionFocusUtf8 == right.selectionFocusUtf8 &&
           left.selectionAnchorAffinity == right.selectionAnchorAffinity &&
           left.selectionFocusAffinity == right.selectionFocusAffinity;
}

size_t EditableText::editStateByteCost(const EditState& state) {
    return state.text.size() + 6 * sizeof(size_t) + 3 * sizeof(int32_t);
}

size_t EditableText::editGroupByteCost(const EditGroup& group) {
    return editStateByteCost(group.before) + editStateByteCost(group.after);
}

size_t EditableText::editHistoryByteCost(const std::vector<EditGroup>& stack) {
    size_t total = 0;
    for (const auto& group: stack) {
        total += editGroupByteCost(group);
    }
    return total;
}

void EditableText::markCompositionDirty() {
    markParagraphDirty();
}

EditableTextDrawSnapshot::EditableTextDrawSnapshot(std::shared_ptr<::skia::textlayout::Paragraph> paragraph,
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
                                           bool clipToViewport)
    : paragraph_(std::move(paragraph)), caretRect_(caretRect), metrics_(metrics), compositionRect_(compositionRect),
      selectionRects_(std::move(selectionRects)), caretWidth_(caretWidth), visualOffsetX_(visualOffsetX),
      visualOffsetY_(visualOffsetY), caretColor_(caretColor), selectionColor_(selectionColor),
      caretVisible_(caretVisible), compositionVisible_(compositionVisible), clipToViewport_(clipToViewport) {
}

void EditableTextDrawSnapshot::paint(SkCanvas* canvas, SkScalar x, SkScalar y, SkScalar width, SkScalar height) const {
    paint(canvas, x, y, width, height, 0.0f, 0.0f);
}

void EditableTextDrawSnapshot::paint(SkCanvas* canvas,
                                 SkScalar x,
                                 SkScalar y,
                                 SkScalar width,
                                 SkScalar height,
                                 SkScalar presentationOffsetX,
                                 SkScalar presentationOffsetY) const {
    if (canvas == nullptr) {
        return;
    }

    canvas->save();
    if (clipToViewport_) {
        const auto clipWidth = width > 0.0f ? width : metrics_.viewportWidth;
        const auto clipHeight = height > 0.0f ? height : metrics_.viewportHeight;
        canvas->clipRect(SkRect::MakeXYWH(x, y, clipWidth, clipHeight));
    }

    if (selectionRects_ != nullptr && !selectionRects_->empty()) {
        SkPaint paint;
        paint.setColor(selectionColor_);
        paint.setStyle(SkPaint::kFill_Style);
        for (const auto& rect: *selectionRects_) {
            const SkRect drawRect = SkRect::MakeLTRB(x + presentationOffsetX + rect.left - metrics_.scrollX,
                                                     y + presentationOffsetY + rect.top - metrics_.scrollY,
                                                     x + presentationOffsetX + rect.right - metrics_.scrollX,
                                                     y + presentationOffsetY + rect.bottom - metrics_.scrollY);
            if (canvas->quickReject(drawRect)) {
                continue;
            }
            canvas->drawRect(drawRect, paint);
        }
    }

    if (paragraph_ != nullptr) {
        PaintInputParagraph(paragraph_.get(),
                            canvas,
                            x + presentationOffsetX + visualOffsetX_ - metrics_.scrollX,
                            y + presentationOffsetY + visualOffsetY_ - metrics_.scrollY);
    }

    if (compositionVisible_) {
        SkPaint paint;
        paint.setColor(caretColor_);
        paint.setStyle(SkPaint::kFill_Style);
        const auto underlineTop = std::max(compositionRect_.top, compositionRect_.bottom - kCompositionUnderlineHeight);
        canvas->drawRect(SkRect::MakeLTRB(x + presentationOffsetX + compositionRect_.left - metrics_.scrollX,
                                          y + presentationOffsetY + underlineTop - metrics_.scrollY,
                                          x + presentationOffsetX + compositionRect_.right - metrics_.scrollX,
                                          y + presentationOffsetY + compositionRect_.bottom - metrics_.scrollY),
                         paint);
    }

    if (caretVisible_ && caretWidth_ > 0.0f) {
        SkPaint paint;
        paint.setColor(caretColor_);
        paint.setStyle(SkPaint::kFill_Style);
        const auto caretRight = std::max(caretRect_.right, caretRect_.left + caretWidth_);
        canvas->drawRect(SkRect::MakeLTRB(x + presentationOffsetX + caretRect_.left - metrics_.scrollX,
                                          y + presentationOffsetY + caretRect_.top - metrics_.scrollY,
                                          x + presentationOffsetX + caretRight - metrics_.scrollX,
                                          y + presentationOffsetY + caretRect_.bottom - metrics_.scrollY),
                         paint);
    }

    canvas->restore();
}

} // namespace milestro::skia::textlayout
