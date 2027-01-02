// Copyright 2019 Google LLC
#include "include/core/SkCanvas.h"
#include "include/core/SkFontMetrics.h"
#include "include/core/SkMatrix.h"
#include "include/core/SkPath.h"
#include "include/core/SkPathBuilder.h"
#include "include/core/SkPictureRecorder.h"
#include "include/core/SkSpan.h"
#include "include/core/SkTypeface.h"
#include "include/private/SkTFitsIn.h"
#include "include/private/SkTo.h"
#include "modules/skparagraph/include/Metrics.h"
#include "modules/skparagraph/include/Paragraph.h"
#include "modules/skparagraph/include/ParagraphPainter.h"
#include "modules/skparagraph/include/ParagraphStyle.h"
#include "modules/skparagraph/include/TextStyle.h"
#include "modules/skparagraph/src/BudouXSegmenter.h"
#include "modules/skparagraph/src/OneLineShaper.h"
#include "modules/skparagraph/src/ParagraphImpl.h"
#include "modules/skparagraph/src/ParagraphPainterImpl.h"
#include "modules/skparagraph/src/Run.h"
#include "modules/skparagraph/src/TextLine.h"
#include "modules/skparagraph/src/TextWrapper.h"
#include "modules/skunicode/include/SkUnicode.h"
#include "src/core/SkTextBlobPriv.h"
#include "src/core/SkUTF.h"

#include <unicode/uchar.h>

#include <algorithm>
#include <cfloat>
#include <cmath>
#include <limits>
#include <string>
#include <string_view>
#include <utility>
#include <vector>

using namespace skia_private;

namespace skia {
namespace textlayout {

namespace {

SkScalar littleRound(SkScalar a) {
    // This rounding is done to match Flutter tests. Must be removed..
    auto val = std::fabs(a);
    if (val < 10000) {
        return SkScalarRoundToScalar(a * 100.0)/100.0;
    } else if (val < 100000) {
        return SkScalarRoundToScalar(a * 10.0)/10.0;
    } else {
        return SkScalarFloorToScalar(a);
    }
}

}  // namespace

TextRange operator*(const TextRange& a, const TextRange& b) {
    if (a.start == b.start && a.end == b.end) return a;
    auto begin = std::max(a.start, b.start);
    auto end = std::min(a.end, b.end);
    return end > begin ? TextRange(begin, end) : EMPTY_TEXT;
}

Paragraph::Paragraph(ParagraphStyle style, sk_sp<FontCollection> fonts)
            : fFontCollection(std::move(fonts))
            , fParagraphStyle(std::move(style))
            , fAlphabeticBaseline(0)
            , fIdeographicBaseline(0)
            , fHeight(0)
            , fWidth(0)
            , fMaxIntrinsicWidth(0)
            , fMinIntrinsicWidth(0)
            , fLongestLine(0)
            , fExceededMaxLines(0)
{
    SkASSERT(fFontCollection);
}

ParagraphImpl::ParagraphImpl(const SkString& text,
                             ParagraphStyle style,
                             TArray<Block> blocks,
                             TArray<Placeholder> placeholders,
                             sk_sp<FontCollection> fonts,
                             sk_sp<SkUnicode> unicode)
    : Paragraph(std::move(style), std::move(fonts)), fTextStyles(std::move(blocks)),
      fPlaceholders(std::move(placeholders)), fText(text), fState(kUnknown), fUnresolvedGlyphs(0), fPicture(nullptr),
      fStrutMetrics(false), fOldWidth(0), fOldHeight(0), fOldInlineExtent(0), fTextIndent(0),
      fUnicode(std::move(unicode)), fHasLineBreaks(false), fHasWhitespacesInside(false),
      fHasDefaultIgnorables(false), fEmptyLaidOut(false), fTrailingSpaces(0) {
    SkASSERT(fUnicode);
}

ParagraphImpl::ParagraphImpl(const std::u16string& utf16text,
                             ParagraphStyle style,
                             TArray<Block> blocks,
                             TArray<Placeholder> placeholders,
                             sk_sp<FontCollection> fonts,
                             sk_sp<SkUnicode> unicode)
        : ParagraphImpl(SkString(),
                        std::move(style),
                        std::move(blocks),
                        std::move(placeholders),
                        std::move(fonts),
                        std::move(unicode))
{
    SkASSERT(fUnicode);
    fText =  SkUnicode::convertUtf16ToUtf8(utf16text);
}

ParagraphImpl::~ParagraphImpl() = default;

int32_t ParagraphImpl::unresolvedGlyphs() {
    if (fState < kShaped) {
        return -1;
    }

    return fUnresolvedGlyphs;
}

std::unordered_set<SkUnichar> ParagraphImpl::unresolvedCodepoints() {
    return fUnresolvedCodepoints ? *fUnresolvedCodepoints : std::unordered_set<SkUnichar>();
}

void ParagraphImpl::addUnresolvedCodepoints(TextRange textRange) {
    if (fUnresolvedCodepoints == nullptr) {
        fUnresolvedCodepoints = std::make_shared<std::unordered_set<SkUnichar>>();
    }
    // No cache entry may see the set change
    SkASSERT(fUnresolvedCodepoints.use_count() == 1);
    fUnicode->forEachCodepoint(
        &fText[textRange.start], textRange.width(),
        [&](SkUnichar unichar, int32_t start, int32_t end, int32_t count) {
            fUnresolvedCodepoints->emplace(unichar);
        }
    );
}

void ParagraphImpl::layout(SkScalar rawWidth) {
    if (this->isVertical()) {
        this->layoutWithInlineExtent(rawWidth);
        return;
    }
    // TODO: This rounding is done to match Flutter tests. Must be removed...
    auto floorWidth = rawWidth;
    if (getApplyRoundingHack()) {
        floorWidth = SkScalarFloorToScalar(floorWidth);
    }

    bool sameWidth = floorWidth == fOldWidth || (SkIsNaN(floorWidth) && SkIsNaN(fOldWidth));
    if ((fState == kFormatted || fEmptyLaidOut) && sameWidth) {
        // Same width, NaN included: return before any state change. The single-line branch below
        // would drop to kShaped and rebuild fLines while other threads read or paint them
        return;
    }

    auto textIndent = fParagraphStyle.getTextIndent();
    if (fParagraphStyle.getTextIndentIsPercentage()) {
        textIndent = SkIsFinite(floorWidth) ? floorWidth * textIndent / 100 : 0;
    }
    fTextIndent = SkIsFinite(textIndent) ? textIndent : 0;

    if ((!SkIsFinite(rawWidth) || fLongestLine <= floorWidth) &&
        fState >= kLineBroken &&
         fLines.size() == 1 && fLines.front().ellipsis() == nullptr) {
        // Most common case: one line of text (and one line is never justified, so no cluster shifts)
        // We cannot mark it as kLineBroken because the new width can be bigger than the old width
        fWidth = floorWidth;
        fState = kShaped;
    } else if (fState >= kLineBroken && fOldWidth != floorWidth) {
        // We can use the results from SkShaper but have to do EVERYTHING ELSE again
        fState = kShaped;
    } else {
        // Nothing changed case: we can reuse the data from the last layout
    }

    if (fState < kShaped) {
        // Set again only if shaping below yields no runs
        fEmptyLaidOut = false;
        this->fShapedEllipses.clear();
        // Check if we have the text in the cache and don't need to shape it again
        fRubyPrepared = false;
        if (!fFontCollection->getParagraphCache()->findParagraph(this)) {
            if (fState < kIndexed) {
                // This only happens once at the first layout; the text is immutable
                // and there is no reason to repeat it
                if (this->computeCodeUnitProperties()) {
                    fState = kIndexed;
                }
            }
            this->fRuns.clear();
            this->fClusters.clear();
            this->fClustersIndexFromCodeUnit.clear();
            this->fClustersIndexFromCodeUnit.push_back_n(fText.size() + 1, EMPTY_INDEX);
            if (!this->shapeTextIntoEndlessLine()) {
                this->resetContext();
                // TODO: merge the two next calls - they always come together
                this->resolveStrut();
                this->computeEmptyMetrics();
                this->fLines.clear();
                // Lines from an earlier non-empty layout are gone; drop their ready flag too
                fTextBlobsReady.store(false, std::memory_order_relaxed);

                // Set the important values that are not zero
                fWidth = floorWidth;
                fHeight = fEmptyMetrics.height();
                if (fParagraphStyle.getStrutStyle().getStrutEnabled() &&
                    fParagraphStyle.getStrutStyle().getForceStrutHeight()) {
                    fHeight = fStrutMetrics.height();
                }
                fAlphabeticBaseline = fEmptyMetrics.alphabeticBaseline();
                fIdeographicBaseline = fEmptyMetrics.ideographicBaseline();
                fLongestLine = FLT_MIN - FLT_MAX;  // That is what flutter has
                fMinIntrinsicWidth = 0;
                fMaxIntrinsicWidth = 0;
                this->fOldWidth = floorWidth;
                this->fOldHeight = this->fHeight;
                // fState stays below kShaped here; this flag lets the next layout() at the same
                // width return early
                fEmptyLaidOut = true;

                return;
            } else {
                // Add the paragraph to the cache
                fFontCollection->getParagraphCache()->updateParagraph(this);
            }
        }
        fState = kShaped;
    }

    if (hasRuby() && !fRubyPrepared) {
        this->prepareRuby();
    }

    if (fState == kShaped) {
        this->resetContext();
        this->resolveStrut();
        this->computeEmptyMetrics();
        this->fLines.clear();
        if (hasRuby()) {
            for (auto& run : fRuns) {
                std::copy(fRubyOffsets[run.index()].begin(), fRubyOffsets[run.index()].end(), run.fGlyphData->offsets());
            }
        }
        this->breakShapedTextIntoLines(floorWidth);
        fState = kLineBroken;
    }

    if (fState == kLineBroken) {
        // Build the picture lazily not until we actually have to paint (or never)
        this->resetShifts();
        this->formatLines(fWidth);
        if (hasRuby()) {
            this->positionRuby();
        }
        fState = kFormatted;
    }

    this->fOldWidth = floorWidth;
    this->fOldHeight = this->fHeight;

    if (getApplyRoundingHack()) {
        // TODO: This rounding is done to match Flutter tests. Must be removed...
        fMinIntrinsicWidth = littleRound(fMinIntrinsicWidth);
        fMaxIntrinsicWidth = littleRound(fMaxIntrinsicWidth);
    }

    // TODO: This is strictly Flutter thing. Must be factored out into some flutter code
    if (fParagraphStyle.getMaxLines() == 1 ||
        (fParagraphStyle.unlimited_lines() && fParagraphStyle.ellipsized())) {
        fMinIntrinsicWidth = fMaxIntrinsicWidth;
    }

    // TODO: Since min and max are calculated differently it's possible to get a rounding error
    //  that would make min > max. Sort it out later, make it the same for now
    if (fMaxIntrinsicWidth < fMinIntrinsicWidth) {
        fMaxIntrinsicWidth = fMinIntrinsicWidth;
    }

    //SkDebugf("layout('%s', %f): %f %f\n", fText.c_str(), rawWidth, fMinIntrinsicWidth, fMaxIntrinsicWidth);
}

void ParagraphImpl::paint(SkCanvas* canvas, SkScalar x, SkScalar y) {
    CanvasParagraphPainter painter(canvas);
    paint(&painter, x, y);
}

void ParagraphImpl::paint(ParagraphPainter* painter, SkScalar x, SkScalar y) {
    if (this->isVertical()) {
        this->paintVertical(painter, x, y);
        return;
    }
    this->ensureTextBlobs();
    for (auto& line : fLines) {
        line.paint(painter, x, y);
    }
}

void ParagraphImpl::ensureTextBlobs() {
    if (fTextBlobsReady.load(std::memory_order_acquire)) {
        return;
    }
    SkAutoMutexExclusive lock(fLazyCacheMutex);
    // Another thread may have built the blobs while this one waited for the lock
    if (fTextBlobsReady.load(std::memory_order_relaxed)) {
        return;
    }
    for (auto& line : fLines) {
        line.ensureTextBlobCachePopulated();
    }
    fTextBlobsReady.store(true, std::memory_order_release);
}

void ParagraphImpl::paintRevealed(SkCanvas* canvas,
                                  SkScalar x,
                                  SkScalar y,
                                  float revealedGraphemes,
                                  float fadeGraphemes,
                                  SkScalar fadeOffsetY) {
    RevealParams params;
    params.revealedGraphemes = revealedGraphemes;
    params.fadeGraphemes = fadeGraphemes;
    params.fadeOffsetY = fadeOffsetY;
    paintRevealed(canvas, x, y, params);
}

void ParagraphImpl::paintRevealed(ParagraphPainter* painter,
                                  SkScalar x,
                                  SkScalar y,
                                  float revealedGraphemes,
                                  float fadeGraphemes,
                                  SkScalar fadeOffsetY) {
    RevealParams params;
    params.revealedGraphemes = revealedGraphemes;
    params.fadeGraphemes = fadeGraphemes;
    params.fadeOffsetY = fadeOffsetY;
    paintRevealed(painter, x, y, params);
}

void ParagraphImpl::paintRevealed(SkCanvas* canvas,
                                  SkScalar x,
                                  SkScalar y,
                                  const RevealParams& params) {
    CanvasParagraphPainter painter(canvas);
    paintRevealed(&painter, x, y, params);
}

void ParagraphImpl::paintRevealed(ParagraphPainter* painter,
                                  SkScalar x,
                                  SkScalar y,
                                  const RevealParams& params) {
    const size_t graphemeCount = this->getGraphemeCount();
    const float effectiveFade =
            (std::isfinite(params.fadeGraphemes) && params.fadeGraphemes > 0.0f)
                    ? params.fadeGraphemes
                    : 0.0f;
    const float settledCap =
            std::isfinite(params.settledGraphemes) ? params.settledGraphemes : 0.0f;
    if (!std::isfinite(params.revealedGraphemes) || params.revealedGraphemes < 0.0f ||
        params.revealedGraphemes >= static_cast<float>(graphemeCount) + effectiveFade ||
        (settledCap >= static_cast<float>(graphemeCount) &&
         params.revealedGraphemes >= static_cast<float>(graphemeCount))) {
        this->paint(painter, x, y);
        return;
    }
    if (graphemeCount == 0) {
        return;
    }
    RevealParams effective = params;
    effective.fadeGraphemes = effectiveFade;
    effective.settledGraphemes = settledCap;
    if (this->isVertical()) {
        this->paintVerticalRevealed(painter, x, y, effective);
        return;
    }
    for (auto& line : fLines) {
        line.paintRevealed(painter, x, y, effective);
    }
}

float ParagraphImpl::graphemeRevealWeight(size_t graphemeIndex,
                                          const RevealParams& params) const {
    const float g = static_cast<float>(graphemeIndex);
    if (!std::isfinite(params.fadeGraphemes) || params.fadeGraphemes <= 0.0f) {
        return (g + 1.0f <= params.revealedGraphemes) ? 1.0f : 0.0f;
    }
    if (g >= params.revealedGraphemes) {
        return 0.0f;
    }
    if (std::isfinite(params.settledGraphemes) && g < params.settledGraphemes) {
        return 1.0f;
    }
    float effectiveCursor = params.revealedGraphemes;
    if (params.pauses != nullptr && params.pauseCount > 0) {
        for (size_t i = 0; i < params.pauseCount; ++i) {
            const auto& seg = params.pauses[i];
            if (g < seg.boundary && std::isfinite(seg.extraFade) && seg.extraFade > 0.0f) {
                effectiveCursor += seg.extraFade;
            }
        }
    }
    return std::clamp((effectiveCursor - g) / params.fadeGraphemes, 0.0f, 1.0f);
}

void ParagraphImpl::ensureGraphemeMapping() const {
    fFillGraphemesOnce([&] {
        this->ensureUTF16Mapping();
        if (fText.isEmpty()) {
            return;
        }
        skia_private::TArray<SkUnicode::CodeUnitFlags, true> rawFlags;
        std::string rawText(fText.c_str(), fText.size());
        bool ok = fUnicode != nullptr &&
                  fUnicode->computeCodeUnitFlags(rawText.data(), rawText.size(), false, &rawFlags) &&
                  SkToSizeT(rawFlags.size()) == fText.size() + 1;
        if (ok) {
            bool anyStart = false;
            for (size_t i = 0; i < fText.size(); ++i) {
                if (SkUnicode::hasGraphemeStartFlag(rawFlags[SkToInt(i)])) {
                    anyStart = true;
                    break;
                }
            }
            ok = anyStart;
        }
        if (!ok) {
            rawFlags.reset(SkToInt(fText.size() + 1));
            for (int i = 0; i <= SkToInt(fText.size()); ++i) {
                rawFlags[i] = SkUnicode::CodeUnitFlags::kNoCodeUnitFlag;
            }
            const char* ptr = fText.c_str();
            const char* end = ptr + fText.size();
            while (ptr < end) {
                rawFlags[SkToInt(ptr - fText.c_str())] |= SkUnicode::CodeUnitFlags::kGraphemeStart;
                SkUTF::NextUTF8WithReplacement(&ptr, end);
            }
        }
        rawFlags[0] |= SkUnicode::CodeUnitFlags::kGraphemeStart;
        rawFlags[SkToInt(fText.size())] |= SkUnicode::CodeUnitFlags::kGraphemeStart;

        for (const auto& ph : fPlaceholders) {
            if (ph.fRange.width() > 0 && ph.fRange.end <= fText.size()) {
                rawFlags[SkToInt(ph.fRange.start)] |= SkUnicode::CodeUnitFlags::kGraphemeStart;
                rawFlags[SkToInt(ph.fRange.end)] |= SkUnicode::CodeUnitFlags::kGraphemeStart;
            }
        }
        const char* ptr = fText.c_str();
        const char* end = ptr + fText.size();
        while (ptr < end) {
            const size_t startOffset = SkToSizeT(ptr - fText.c_str());
            const SkUnichar cp = SkUTF::NextUTF8WithReplacement(&ptr, end);
            const size_t endOffset = SkToSizeT(ptr - fText.c_str());
            if (cp == 0xFFFC) {
                rawFlags[SkToInt(startOffset)] |= SkUnicode::CodeUnitFlags::kGraphemeStart;
                rawFlags[SkToInt(endOffset)] |= SkUnicode::CodeUnitFlags::kGraphemeStart;
            }
        }

        for (size_t i = 0; i <= fText.size(); ++i) {
            if (SkUnicode::hasGraphemeStartFlag(rawFlags[SkToInt(i)])) {
                const size_t u16 = fUTF16IndexForUTF8Index[SkToInt(i)];
                if (fGraphemes16.empty() || u16 > fGraphemes16.back()) {
                    fGraphemeUtf8Bounds.push_back(i);
                    fGraphemes16.push_back(u16);
                }
            }
        }
        if (!fGraphemes16.empty() && fGraphemeUtf8Bounds.back() < fText.size()) {
            fGraphemeUtf8Bounds.push_back(fText.size());
            fGraphemes16.push_back(fUTF16IndexForUTF8Index[SkToInt(fText.size())]);
        }
    });
}

size_t ParagraphImpl::getGraphemeCount() const {
    this->ensureGraphemeMapping();
    return fGraphemes16.size() <= 1 ? 0 : SkToSizeT(fGraphemes16.size() - 1);
}

bool ParagraphImpl::getGraphemeUtf16Range(size_t graphemeIndex,
                                          size_t& startUtf16,
                                          size_t& endUtf16) const {
    const size_t count = this->getGraphemeCount();
    if (graphemeIndex >= count) {
        return false;
    }
    startUtf16 = fGraphemes16[SkToInt(graphemeIndex)];
    endUtf16 = fGraphemes16[SkToInt(graphemeIndex + 1)];
    return true;
}

size_t ParagraphImpl::getGraphemeIndexAtUtf16(size_t utf16Offset) const {
    const size_t count = this->getGraphemeCount();
    if (count == 0 || utf16Offset >= fGraphemes16.back()) {
        return count;
    }
    const auto* it = std::upper_bound(fGraphemes16.begin(), fGraphemes16.end(), utf16Offset);
    return it == fGraphemes16.begin() ? 0 : SkToSizeT((it - fGraphemes16.begin()) - 1);
}

size_t ParagraphImpl::getGraphemeIndexAtUtf8(TextIndex utf8Offset) const {
    const size_t count = this->getGraphemeCount();
    if (count == 0) {
        return 0;
    }
    if (utf8Offset >= fText.size()) {
        return count - 1;
    }
    const auto* it = std::upper_bound(
            fGraphemeUtf8Bounds.begin(), fGraphemeUtf8Bounds.end(), utf8Offset);
    return it == fGraphemeUtf8Bounds.begin() ? 0 : SkToSizeT((it - fGraphemeUtf8Bounds.begin()) - 1);
}

TextRange ParagraphImpl::getGraphemeUtf8Range(size_t graphemeIndex) const {
    const size_t count = this->getGraphemeCount();
    if (graphemeIndex >= count) {
        return EMPTY_TEXT;
    }
    return TextRange(fGraphemeUtf8Bounds[SkToInt(graphemeIndex)],
                     fGraphemeUtf8Bounds[SkToInt(graphemeIndex + 1)]);
}

void ParagraphImpl::resetContext() {
    fAlphabeticBaseline = 0;
    fHeight = 0;
    fWidth = 0;
    fIdeographicBaseline = 0;
    fMaxIntrinsicWidth = 0;
    fMinIntrinsicWidth = 0;
    fLongestLine = 0;
    fMaxWidthWithTrailingSpaces = 0;
    fExceededMaxLines = false;
}

// shapeTextIntoEndlessLine is the thing that calls this method
bool ParagraphImpl::computeCodeUnitProperties() {

    if (nullptr == fUnicode) {
        return false;
    }

    // Get bidi regions
    auto textDirection = fParagraphStyle.getTextDirection() == TextDirection::kLtr
                              ? SkUnicode::TextDirection::kLTR
                              : SkUnicode::TextDirection::kRTL;
    if (!fUnicode->getBidiRegions(fText.c_str(), fText.size(), textDirection, &fBidiRegions)) {
        return false;
    }

    // Collect all spaces and some extra information
    // (and also substitute \t with a space while we are at it)
    if (!fUnicode->computeCodeUnitFlags(&fText[0],
                                        fText.size(),
                                        this->paragraphStyle().getReplaceTabCharacters(),
                                        &fCodeUnitProperties)) {
        return false;
    }

    // Get some information about trailing spaces / hard line breaks
    fTrailingSpaces = fText.size();
    TextIndex firstWhitespace = EMPTY_INDEX;
    for (int i = 0; i < fCodeUnitProperties.size(); ++i) {
        auto flags = fCodeUnitProperties[i];
        if (SkUnicode::hasPartOfWhiteSpaceBreakFlag(flags)) {
            if (fTrailingSpaces  == fText.size()) {
                fTrailingSpaces = i;
            }
            if (firstWhitespace == EMPTY_INDEX) {
                firstWhitespace = i;
            }
        } else {
            fTrailingSpaces = fText.size();
        }
        if (SkUnicode::hasHardLineBreakFlag(flags)) {
            fHasLineBreaks = true;
        }
        if (flags & SkUnicode::kDefaultIgnorable) {
            fHasDefaultIgnorables = true;
        }
    }

    if (firstWhitespace < fTrailingSpaces) {
        fHasWhitespacesInside = true;
    }

    this->applyWordBreakAndLineBreakStrictness();

    return true;
}

namespace {

bool IsSmallKana(SkUnichar ch) {
    switch (ch) {
        case 0x3041: case 0x3043: case 0x3045: case 0x3047: case 0x3049:
        case 0x3063: case 0x3083: case 0x3085: case 0x3087: case 0x308E:
        case 0x3095: case 0x3096:
        case 0x30A1: case 0x30A3: case 0x30A5: case 0x30A7: case 0x30A9:
        case 0x30C3: case 0x30E3: case 0x30E5: case 0x30E7: case 0x30EE:
        case 0x30F5: case 0x30F6:
            return true;
        default:
            return (ch >= 0x31F0 && ch <= 0x31FF) || (ch >= 0xFF67 && ch <= 0xFF6F);
    }
}

bool IsProlongedSoundMark(SkUnichar ch) {
    return ch == 0x30FC || ch == 0xFF70;
}

bool IsIterationMark(SkUnichar ch) {
    return ch == 0x3005 || ch == 0x303B || ch == 0x309D || ch == 0x309E ||
           ch == 0x30FD || ch == 0x30FE;
}

bool IsKinsokuHyphenOrWaveDash(SkUnichar ch) {
    return ch == 0x301C || ch == 0xFF5E || ch == 0x2010 || ch == 0x2013 ||
           ch == 0x2014 || ch == 0x30A0;
}

bool IsKinsokuMiddleDotOrColon(SkUnichar ch) {
    return ch == 0x30FB || ch == 0xFF1A || ch == 0xFF1B || ch == 0xFF65;
}

bool CanEndLineBeforeKinsoku(SkUnichar prev) {
    if (prev <= 0x20 || ParagraphImpl::IsHangingOpeningPunctuation(prev)) {
        return false;
    }
    const int lb = u_getIntPropertyValue(prev, UCHAR_LINE_BREAK);
    return lb != U_LB_OPEN_PUNCTUATION && lb != U_LB_GLUE &&
           lb != U_LB_WORD_JOINER && lb != U_LB_ZWJ &&
           lb != U_LB_MANDATORY_BREAK && lb != U_LB_CARRIAGE_RETURN &&
           lb != U_LB_LINE_FEED && lb != U_LB_NEXT_LINE;
}

bool IsCjkOrKanaOrHangul(SkUnichar ch) {
    return (ch >= 0x2E80 && ch <= 0x2FDF) ||
           ch == 0x3005 || ch == 0x3007 || ch == 0x303B ||
           (ch >= 0x3040 && ch <= 0x30FF) ||
           (ch >= 0x3100 && ch <= 0x31FF) ||
           (ch >= 0x3400 && ch <= 0x4DBF) ||
           (ch >= 0x4E00 && ch <= 0x9FFF) ||
           (ch >= 0xAC00 && ch <= 0xD7AF) ||
           (ch >= 0xF900 && ch <= 0xFAFF) ||
           (ch >= 0xFF66 && ch <= 0xFF9F) ||
           (ch >= 0x20000 && ch <= 0x323AF);
}

bool IsBreakAllTokenChar(SkUnichar ch) {
    if (IsCjkOrKanaOrHangul(ch)) {
        return true;
    }
    const uint32_t mask = U_MASK(u_charType(ch));
    if (mask & (U_GC_L_MASK | U_GC_N_MASK | U_GC_S_MASK)) {
        return true;
    }
    return ch == '/' || ch == '_' || ch == '-' || ch == '=' || ch == '&' ||
           ch == '?' || ch == '@' || ch == '#';
}

bool IsForbiddenLineStart(SkUnichar ch, LineBreakStrictness strictness) {
    if (ParagraphImpl::IsHangingClosingPunctuation(ch)) {
        return true;
    }
    const int lb = u_getIntPropertyValue(ch, UCHAR_LINE_BREAK);
    if (lb == U_LB_CLOSE_PUNCTUATION || lb == U_LB_CLOSE_PARENTHESIS ||
        lb == U_LB_EXCLAMATION || lb == U_LB_GLUE || lb == U_LB_WORD_JOINER ||
        lb == U_LB_COMBINING_MARK || lb == U_LB_ZWJ) {
        return true;
    }
    if (strictness == LineBreakStrictness::kStrict) {
        if (IsSmallKana(ch) || IsProlongedSoundMark(ch) || IsIterationMark(ch) ||
            IsKinsokuHyphenOrWaveDash(ch) || IsKinsokuMiddleDotOrColon(ch)) {
            return true;
        }
    } else if (strictness != LineBreakStrictness::kLoose) {
        if (IsProlongedSoundMark(ch) || IsIterationMark(ch) || IsKinsokuMiddleDotOrColon(ch)) {
            return true;
        }
    }
    return false;
}

}  // namespace

void ParagraphImpl::applyWordBreakAndLineBreakStrictness() {
    if (fText.isEmpty() || fCodeUnitProperties.empty()) {
        return;
    }

    std::vector<BudouXSegmenter::CodepointSpan> cps;
    const char* ptr = fText.c_str();
    const char* end = ptr + fText.size();
    while (ptr < end) {
        const size_t s = SkToSizeT(ptr - fText.c_str());
        const SkUnichar ch = SkUTF::NextUTF8WithReplacement(&ptr, end);
        const size_t e = SkToSizeT(ptr - fText.c_str());
        cps.push_back({ch, s, e});
    }

    const LineBreakStrictness strictness = fParagraphStyle.getLineBreakStrictness();
    if (strictness != LineBreakStrictness::kAuto) {
        for (size_t i = 1; i < cps.size(); ++i) {
            const size_t pos = cps[i].startUtf8;
            if (!SkUnicode::hasGraphemeStartFlag(fCodeUnitProperties[SkToInt(pos)]) ||
                SkUnicode::hasHardLineBreakFlag(fCodeUnitProperties[SkToInt(pos)])) {
                continue;
            }
            const SkUnichar prev = cps[i - 1].codepoint;
            const SkUnichar cur = cps[i].codepoint;
            const bool smallKana = IsSmallKana(cur);
            const bool prolonged = IsProlongedSoundMark(cur);
            const bool iteration = IsIterationMark(cur);
            const bool dash = IsKinsokuHyphenOrWaveDash(cur);
            const bool midDot = IsKinsokuMiddleDotOrColon(cur);

            if (strictness == LineBreakStrictness::kStrict) {
                if (smallKana || prolonged || iteration || dash || midDot) {
                    fCodeUnitProperties[SkToInt(pos)] &=
                            ~SkUnicode::CodeUnitFlags::kSoftLineBreakBefore;
                }
            } else if (strictness == LineBreakStrictness::kNormal) {
                if (prolonged || iteration || midDot) {
                    fCodeUnitProperties[SkToInt(pos)] &=
                            ~SkUnicode::CodeUnitFlags::kSoftLineBreakBefore;
                } else if ((smallKana || dash) && CanEndLineBeforeKinsoku(prev)) {
                    fCodeUnitProperties[SkToInt(pos)] |=
                            SkUnicode::CodeUnitFlags::kSoftLineBreakBefore;
                }
            } else if (strictness == LineBreakStrictness::kLoose) {
                if ((smallKana || prolonged || iteration || dash ||
                     cur == 0x30FB || cur == 0xFF65) &&
                    CanEndLineBeforeKinsoku(prev)) {
                    fCodeUnitProperties[SkToInt(pos)] |=
                            SkUnicode::CodeUnitFlags::kSoftLineBreakBefore;
                }
            }
        }
    }

    fEmergencyBreakBefore.reset(fCodeUnitProperties.size());
    for (int i = 0; i < fCodeUnitProperties.size(); ++i) {
        fEmergencyBreakBefore[i] =
                SkUnicode::hasSoftLineBreakFlag(fCodeUnitProperties[i]) ? 1 : 0;
    }

    const WordBreakMode wordBreak = fParagraphStyle.getWordBreakMode();
    if (wordBreak == WordBreakMode::kBreakAll) {
        for (size_t i = 1; i < cps.size(); ++i) {
            const size_t pos = cps[i].startUtf8;
            if (!SkUnicode::hasGraphemeStartFlag(fCodeUnitProperties[SkToInt(pos)]) ||
                SkUnicode::hasHardLineBreakFlag(fCodeUnitProperties[SkToInt(pos)]) ||
                SkUnicode::hasPartOfWhiteSpaceBreakFlag(fCodeUnitProperties[SkToInt(pos)])) {
                continue;
            }
            const SkUnichar prev = cps[i - 1].codepoint;
            const SkUnichar cur = cps[i].codepoint;
            if (!CanEndLineBeforeKinsoku(prev) || IsForbiddenLineStart(cur, strictness)) {
                continue;
            }
            if (IsBreakAllTokenChar(prev) && IsBreakAllTokenChar(cur)) {
                fCodeUnitProperties[SkToInt(pos)] |=
                        SkUnicode::CodeUnitFlags::kSoftLineBreakBefore;
                fEmergencyBreakBefore[SkToInt(pos)] = 1;
            }
        }
    } else if (wordBreak == WordBreakMode::kKeepAll) {
        for (size_t i = 1; i < cps.size(); ++i) {
            const size_t pos = cps[i].startUtf8;
            if (IsCjkOrKanaOrHangul(cps[i - 1].codepoint) &&
                IsCjkOrKanaOrHangul(cps[i].codepoint)) {
                fCodeUnitProperties[SkToInt(pos)] &=
                        ~SkUnicode::CodeUnitFlags::kSoftLineBreakBefore;
            }
        }
    } else if (wordBreak == WordBreakMode::kAutoPhrase) {
        SkString locale = fParagraphStyle.getTextStyle().getLocale();
        if (locale.isEmpty() && !fTextStyles.empty()) {
            locale = fTextStyles.front().fStyle.getLocale();
        }
        const auto allow = BudouXSegmenter::computePhraseBoundaries(
                cps, std::string_view(locale.c_str(), locale.size()));
        for (size_t i = 1; i < cps.size(); ++i) {
            if (!allow[i]) {
                const size_t pos = cps[i].startUtf8;
                fCodeUnitProperties[SkToInt(pos)] &=
                        ~SkUnicode::CodeUnitFlags::kSoftLineBreakBefore;
            }
        }
    }
}

void ParagraphImpl::applyNoWrapRanges() {
    for (const auto& range : fNoWrapRanges) {
        const auto end = std::min(range.end, fText.size());
        for (auto index = range.start + 1; index < end; ++index) {
            fCodeUnitProperties[index] &= ~SkUnicode::CodeUnitFlags::kSoftLineBreakBefore;
            if (index < SkToSizeT(fEmergencyBreakBefore.size())) {
                fEmergencyBreakBefore[SkToInt(index)] = 0;
            }
        }
    }
}

static bool is_ascii_7bit_space(int c) {
    SkASSERT(c >= 0 && c <= 127);

    // Extracted from https://en.wikipedia.org/wiki/Whitespace_character
    //
    enum WS {
        kHT    = 9,
        kLF    = 10,
        kVT    = 11,
        kFF    = 12,
        kCR    = 13,
        kSP    = 32,    // too big to use as shift
    };
#define M(shift)    (1 << (shift))
    constexpr uint32_t kSpaceMask = M(kHT) | M(kLF) | M(kVT) | M(kFF) | M(kCR);
    // we check for Space (32) explicitly, since it is too large to shift
    return (c == kSP) || (c <= 31 && (kSpaceMask & M(c)));
#undef M
}

Cluster::Cluster(ParagraphImpl* owner,
                 RunIndex runIndex,
                 size_t start,
                 size_t end,
                 SkSpan<const char> text,
                 SkScalar width)
        : fRunIndex(runIndex)
        , fTextRange(text.begin() - owner->text().begin(), text.end() - owner->text().begin())
        , fStart(start)
        , fEnd(end)
        , fWidth(width)
        , fHalfLetterSpacing(0.0)
        , fIsIdeographic(false)
        // U+00AD has one valid UTF-8 form, so there is no need to decode the text
        , fIsSoftHyphen(text.size() == 2 && static_cast<uint8_t>(text[0]) == 0xC2 &&
                        static_cast<uint8_t>(text[1]) == 0xAD)
        , fIsZeroWidthDefaultIgnorable(false) {
    size_t whiteSpacesBreakLen = 0;
    size_t intraWordBreakLen = 0;

    const char* ch = text.data();
    const char* chEnd = ch + text.size();
    if (chEnd - ch == 1 && *(const unsigned char*)ch <= 0x7F) {
        // I am not even sure it's worth it if we do not save a unicode call
        if (is_ascii_7bit_space(*ch)) {
            ++whiteSpacesBreakLen;
        }
    } else {
        for (auto i = fTextRange.start; i < fTextRange.end; ++i) {
            if (owner->codeUnitHasProperty(i, SkUnicode::CodeUnitFlags::kPartOfWhiteSpaceBreak)) {
                ++whiteSpacesBreakLen;
            }
            if (owner->codeUnitHasProperty(i, SkUnicode::CodeUnitFlags::kPartOfIntraWordBreak)) {
                ++intraWordBreakLen;
            }
            if (owner->codeUnitHasProperty(i, SkUnicode::CodeUnitFlags::kIdeographic)) {
                fIsIdeographic = true;
            }
        }
    }

    fIsWhiteSpaceBreak = whiteSpacesBreakLen == fTextRange.width();
    fIsIntraWordBreak = intraWordBreakLen == fTextRange.width();
    fIsHardBreak = owner->codeUnitHasProperty(fTextRange.end,
                                              SkUnicode::CodeUnitFlags::kHardLineBreakBefore);
}

SkScalar Run::calculateWidth(size_t start, size_t end, bool clip) const {
    SkASSERT(start <= end);
    // clip |= end == size();  // Clip at the end of the run?
    auto correction = 0.0f;
    if (end > start && !fJustificationShifts.empty()) {
        // This is not a typo: we are using Point as a pair of SkScalars
        correction = fJustificationShifts[end - 1].fX - fJustificationShifts[start].fY;
    }
    if (fVertical) {
        return inlinePosition(end) - inlinePosition(start) + correction;
    }
    return posX(end) - posX(start) + correction;
}

// In some cases we apply spacing to glyphs first and then build the cluster table, in some we do
// the opposite - just to optimize the most common case.
void ParagraphImpl::applySpacingAndBuildClusterTable() {

    // Check all text styles to see what we have to do (if anything)
    size_t letterSpacingStyles = 0;
    bool hasWordSpacing = false;
    for (auto& block : fTextStyles) {
        if (block.fRange.width() > 0) {
            if (!SkScalarNearlyZero(block.fStyle.getLetterSpacing())) {
                ++letterSpacingStyles;
            }
            if (!SkScalarNearlyZero(block.fStyle.getWordSpacing())) {
                hasWordSpacing = true;
            }
        }
    }

    if (letterSpacingStyles == 0 && !hasWordSpacing) {
        // We don't have to do anything about spacing (most common case)
        this->buildClusterTable();
        return;
    }

    // Simple case: we have to letter space the entire paragraph (second most common case)
    // With one exception (there are whitespaces, and we have to space them as CSS spec requires)
    // which is treated as a common case down below
    if (letterSpacingStyles == 1 && !hasWordSpacing && fTextStyles.size() == 1 &&
        fTextStyles[0].fRange.width() == fText.size() && fRuns.size() == 1 &&
        !(this->fHasWhitespacesInside && this->fParagraphStyle.getLetterSpacingByCSSSpec()) &&
        // Spacing every glyph would also widen invisible default-ignorables
        !fHasDefaultIgnorables) {
        auto& run = fRuns[0];
        auto& style = fTextStyles[0].fStyle;
        if (!run.isCursiveScript()) {
            // Do not apply letter spacing for script languages (no exception here)
            run.addLetterSpacesEvenly(style.getLetterSpacing());
        }

        this->buildClusterTable();

        // This is something Flutter requires
        for (auto& cluster : fClusters) {
            cluster.setHalfLetterSpacing(style.getLetterSpacing() / 2);
        }

        return;
    }

    // The complex case: many text styles with spacing (possibly not adjusted to glyphs)
    this->buildClusterTable();

    // Walk through all the clusters in the direction of shaped text
    // (we have to walk through the styles in the same order, too)
    // Not breaking the iteration on every run!
    SkScalar shift = 0;
    bool soFarWhitespacesOnly = true;
    bool wordSpacingPending = false;
    Cluster* lastSpaceCluster = nullptr;
    for (auto& run : fRuns) {

        // Skip placeholder runs
        if (run.isPlaceholder()) {
            continue;
        }

        run.iterateThroughClusters([this, &run, &shift, &soFarWhitespacesOnly, &wordSpacingPending, &lastSpaceCluster](Cluster* cluster) {
            // Shift the cluster (shift collected from the previous clusters)
            run.shift(cluster, shift);

            // Synchronize styles (one cluster can be covered by few styles)
            Block* currentStyle = fTextStyles.begin();
            while (!cluster->startsIn(currentStyle->fRange)) {
                currentStyle++;
                SkASSERT(currentStyle != fTextStyles.end());
            }

            SkASSERT(!currentStyle->fStyle.isPlaceholder());

            // Process word spacing
            if (currentStyle->fStyle.getWordSpacing() != 0) {
                if (cluster->isWhitespaceBreak() && cluster->isSoftBreak(this)) {
                    if (!soFarWhitespacesOnly) {
                        lastSpaceCluster = cluster;
                        wordSpacingPending = true;
                    }
                } else if (wordSpacingPending) {
                    SkScalar spacing = currentStyle->fStyle.getWordSpacing();
                    if (cluster->fRunIndex != lastSpaceCluster->fRunIndex) {
                        // If the last space cluster belongs to the previous run
                        // we have to extend that cluster and that run
                        lastSpaceCluster->run(this).addSpacesAtTheEnd(spacing, lastSpaceCluster);
                        lastSpaceCluster->run(this).extend(lastSpaceCluster, spacing);
                    } else {
                        run.addSpacesAtTheEnd(spacing, lastSpaceCluster);
                        // A trailing empty cluster has no glyphs for shift() to move the run end
                        if (cluster->size() == 0 && cluster->endPos() == run.size() &&
                            run.size() > 0) {
                            run.extend(lastSpaceCluster, spacing);
                        }
                    }

                    run.shift(cluster, spacing);
                    shift += spacing;
                    wordSpacingPending = false;
                }
            }
            // We do not apply letter spacing for script languages
            // except for one case (cluster is whitespace, and we have to follow CSS spec)
            // Invisible default-ignorable clusters must not widen the text
            if (!SkScalarNearlyZero(currentStyle->fStyle.getLetterSpacing()) &&
                !cluster->isZeroWidthDefaultIgnorable()) {
                if (!run.isCursiveScript() ||
                    (cluster->isWhitespaceBreak() &&
                     this->fParagraphStyle.getLetterSpacingByCSSSpec())) {
                    shift +=
                        run.addLetterSpacesEvenly(currentStyle->fStyle.getLetterSpacing(), cluster);
                }
            }

            if (soFarWhitespacesOnly && !cluster->isWhitespaceBreak()) {
                soFarWhitespacesOnly = false;
            }
        });
    }
}

// Clusters in the order of the input text
void ParagraphImpl::buildClusterTable() {
    // It's possible that one grapheme includes few runs; we cannot handle it
    // so we break graphemes by the runs instead
    // It's not the ideal solution and has to be revisited later
    constexpr auto kRunEdgeFlags =
            SkUnicode::CodeUnitFlags::kGraphemeStart | SkUnicode::CodeUnitFlags::kGlyphClusterStart;
    int cluster_count = 1;
    for (auto& run : fRuns) {
        // A 0-glyph run still produces one 0-width cluster covering its text range
        cluster_count += (run.isPlaceholder() || run.size() == 0) ? 1 : run.size();
        fCodeUnitProperties[run.fTextRange.start] |= kRunEdgeFlags;
        // Dropped runs leave gaps where run[i].end < run[i + 1].start;
        // mark every run's end (not only fRuns.back().end) so forward
        // grapheme/cluster scans stop at run.end instead of extending into the gap
        fCodeUnitProperties[run.fTextRange.end] |= kRunEdgeFlags;
    }
    fClusters.reserve_exact(fClusters.size() + cluster_count);

    // Walk through all the run in the direction of input text
    for (auto& run : fRuns) {
        auto runIndex = run.index();
        auto runStart = fClusters.size();
        if (run.isPlaceholder()) {
            // Add info to cluster indexes table (text -> cluster)
            for (auto i = run.textRange().start; i < run.textRange().end; ++i) {
              fClustersIndexFromCodeUnit[i] = fClusters.size();
            }
            // There are no glyphs but we want to have one cluster
            fClusters.emplace_back(this, runIndex, 0ul, run.isVertical() ? 0ul : 1ul,
                                   this->text(run.textRange()),
                                   run.isVertical() ? run.inlineAdvance() : run.advance().fX);
            fCodeUnitProperties[run.textRange().start] |= SkUnicode::CodeUnitFlags::kSoftLineBreakBefore;
            fCodeUnitProperties[run.textRange().end] |= SkUnicode::CodeUnitFlags::kSoftLineBreakBefore;
        } else {
            // Walk through the glyph in the direction of input text
            run.iterateThroughClustersInTextOrder([runIndex, this](size_t glyphStart,
                                                                   size_t glyphEnd,
                                                                   size_t charStart,
                                                                   size_t charEnd,
                                                                   SkScalar width) {
                SkASSERT(charEnd >= charStart);
                if (charStart >= charEnd) {
                    // Empty cluster text ranges produce no code units or glyphs and are ignored
                    return;
                }

                bool hasZeroWidth = false;
                bool hasVisible = false;
                const char* p = fText.c_str() + charStart;
                const char* end = fText.c_str() + charEnd;
                while (p < end) {
                    SkUnichar u = SkUTF::NextUTF8(&p, end);
                    if (u < 0) {
                        break;
                    }
                    if (fUnicode->isDefaultIgnorable(u)) {
                        hasZeroWidth = true;
                    } else {
                        hasVisible = true;
                    }
                }

                if (!hasZeroWidth || !hasVisible) {
                    for (auto i = charStart; i < charEnd; ++i) {
                        fClustersIndexFromCodeUnit[i] = fClusters.size();
                    }
                    SkSpan<const char> text(fText.c_str() + charStart, charEnd - charStart);
                    fClusters.emplace_back(this, runIndex, glyphStart, glyphEnd, text, width);
                    // Hangul fillers and GSUB-substituted ignorables advance the pen and must space
                    fClusters.back().fIsZeroWidthDefaultIgnorable =
                            hasZeroWidth && !hasVisible && SkScalarNearlyZero(width);
                    fCodeUnitProperties[charStart] |= SkUnicode::CodeUnitFlags::kGlyphClusterStart;
                    return;
                }

                // Split compound clusters into visible glyphs and zero-width sub-clusters so
                // non-printing codepoints do not expand hit-test bounds or shift caret positioning
                struct SubCluster {
                    TextRange range;
                    bool isZeroWidth;
                };
                skia_private::STArray<8, SubCluster> subClusters;
                size_t segStart = charStart;
                while (segStart < charEnd) {
                    size_t segEnd = segStart + 1;
                    while (segEnd < charEnd &&
                           (fCodeUnitProperties[segEnd] &
                            SkUnicode::CodeUnitFlags::kGraphemeStart) == 0) {
                        ++segEnd;
                    }

                    bool segZeroWidth = true;
                    const char* segPtr = fText.c_str() + segStart;
                    const char* segEndPtr = fText.c_str() + segEnd;
                    while (segPtr < segEndPtr) {
                        SkUnichar u = SkUTF::NextUTF8(&segPtr, segEndPtr);
                        if (u < 0 || !fUnicode->isDefaultIgnorable(u)) {
                            segZeroWidth = false;
                            break;
                        }
                    }

                    if (!subClusters.empty() && subClusters.back().isZeroWidth == segZeroWidth) {
                        subClusters.back().range.end = segEnd;
                    } else {
                        subClusters.push_back({ TextRange(segStart, segEnd), segZeroWidth });
                    }
                    segStart = segEnd;
                }

                size_t visibleCount = 0;
                for (const auto& sub : subClusters) {
                    if (!sub.isZeroWidth) {
                        ++visibleCount;
                    }
                }

                const bool ltr = this->run(runIndex).leftToRight();
                bool visibleEmitted = false;
                for (const auto& sub : subClusters) {
                    size_t gStart = glyphStart;
                    size_t gEnd = glyphEnd;
                    SkScalar subWidth = 0;
                    if (sub.isZeroWidth) {
                        if (ltr) {
                            gStart = visibleEmitted ? glyphEnd : glyphStart;
                        } else {
                            gStart = visibleEmitted ? glyphStart : glyphEnd;
                        }
                        gEnd = gStart;
                        subWidth = 0;
                    } else {
                        visibleEmitted = true;
                        subWidth = visibleCount > 1 ? width / visibleCount : width;
                    }

                    for (auto i = sub.range.start; i < sub.range.end; ++i) {
                        fClustersIndexFromCodeUnit[i] = fClusters.size();
                    }
                    SkSpan<const char> subText(fText.c_str() + sub.range.start, sub.range.width());
                    fClusters.emplace_back(this, runIndex, gStart, gEnd, subText, subWidth);
                    // Zero-width split sub-clusters own no glyphs and zero advance, so skip spacing
                    fClusters.back().fIsZeroWidthDefaultIgnorable = sub.isZeroWidth;
                    fCodeUnitProperties[sub.range.start] |=
                            SkUnicode::CodeUnitFlags::kGlyphClusterStart;
                }
            });
        }
        run.setClusterRange(runStart, fClusters.size());
        fMaxIntrinsicWidth += run.advance().fX;
    }
    fClustersIndexFromCodeUnit[fText.size()] = fClusters.size();
    fClusters.emplace_back(this, EMPTY_RUN, 0, 0, this->text({fText.size(), fText.size()}), 0);

#ifdef SK_DEBUG
    // Every code unit inside each emitted run and the trailing sentinel must map to a cluster;
    // unshaped ranges dropped by OneLineShaper::finish stay EMPTY_INDEX so gaps stay explicit
    for (const auto& run : fRuns) {
        for (size_t i = run.textRange().start; i < run.textRange().end; ++i) {
            SkASSERTF(fClustersIndexFromCodeUnit[i] != EMPTY_INDEX,
                      "code unit %zu in run [%zu, %zu) has no cluster",
                      i,
                      run.textRange().start,
                      run.textRange().end);
        }
    }
    SkASSERT(fClustersIndexFromCodeUnit[fText.size()] != EMPTY_INDEX);
#endif

    this->applyNoWrapRanges();
}

namespace {

enum class CjkPunctuationRole {
    kNone,
    kOpen,
    kClose,
    kDot,
    kColonOrMark,
    kMiddleDot,
};

CjkPunctuationRole ClassifyCjkPunctuationCodePoint(SkUnichar ch) {
    switch (ch) {
        case 0x3008: // 〈
        case 0x300A: // 《
        case 0x300C: // 「
        case 0x300E: // 『
        case 0x3010: // 【
        case 0x3014: // 〔
        case 0x3016: // 〖
        case 0x3018: // 〘
        case 0x301A: // 〚
        case 0x301D: // 〝
        case 0xFF08: // （
        case 0xFF3B: // ［
        case 0xFF5B: // ｛
        case 0xFF5F: // ｟
        case 0x2018: // ‘
        case 0x201C: // “
            return CjkPunctuationRole::kOpen;

        case 0x3009: // 〉
        case 0x300B: // 》
        case 0x300D: // 」
        case 0x300F: // 』
        case 0x3011: // 】
        case 0x3015: // 〕
        case 0x3017: // 〗
        case 0x3019: // 〙
        case 0x301B: // 〛
        case 0x301E: // 〞
        case 0x301F: // 〟
        case 0xFF09: // ）
        case 0xFF3D: // ］
        case 0xFF5D: // ｝
        case 0xFF60: // ｠
        case 0x2019: // ’
        case 0x201D: // ”
            return CjkPunctuationRole::kClose;

        case 0x3001: // 、
        case 0x3002: // 。
        case 0xFF0C: // ，
        case 0xFF0E: // ．
            return CjkPunctuationRole::kDot;

        case 0xFF1A: // ：
        case 0xFF1B: // ；
        case 0xFF01: // ！
        case 0xFF1F: // ？
            return CjkPunctuationRole::kColonOrMark;

        case 0x30FB: // ・
            return CjkPunctuationRole::kMiddleDot;

        default:
            return CjkPunctuationRole::kNone;
    }
}

enum class CjkPunctuationTrimSide {
    kNone,
    kLeading,   // Ink sits in trailing half [0.5, 1.0]; trim leading half (-0.5em shift & advance)
    kTrailing,  // Ink sits in leading half [0.0, 0.5]; trim trailing half (-0.5em advance)
    kCentered,  // Ink sits centered in [0.25, 0.75]; trim both sides (-0.25em shift, -0.5em advance)
    kFull,      // Full-em punctuation glyph with no half-em trimmable whitespace
};

struct CjkPunctuationInfo {
    CjkPunctuationTrimSide side = CjkPunctuationTrimSide::kNone;
    SkScalar baseAdvance = 0;
};

SkUnichar FirstCodePoint(ParagraphImpl* owner, const Cluster& cluster) {
    const auto text = owner->text(cluster.textRange());
    const char* ptr = text.begin();
    const char* end = text.end();
    return ptr < end ? SkUTF::NextUTF8(&ptr, end) : -1;
}

bool IsChwsEnabled(const TextStyle& style, bool uprightVertical) {
    bool enabled = false;
    for (const auto& feature : style.getFontFeatures()) {
        if (feature.fName.equals("chws") || (uprightVertical && feature.fName.equals("vchw"))) {
            enabled = feature.fValue != 0;
        }
    }
    return enabled;
}

CjkPunctuationInfo ClassifyCjkPunctuationCluster(ParagraphImpl* owner, const Cluster& cluster) {
    if (cluster.textRange().empty() || cluster.runIndex() == EMPTY_RUN) {
        return {};
    }
    const CjkPunctuationRole role = ClassifyCjkPunctuationCodePoint(FirstCodePoint(owner, cluster));
    if (role == CjkPunctuationRole::kNone) {
        return {};
    }

    const Run& run = cluster.run(owner);
    if (run.isPlaceholder() || !run.leftToRight() ||
        cluster.endPos() != cluster.startPos() + 1 ||
        cluster.startPos() >= run.size()) {
        return {};
    }

    const SkScalar fontSize = run.font().getSize();
    const SkScalar baseAdvance = cluster.width() - cluster.getHalfLetterSpacing() * 2.0f;
    if (!SkIsFinite(fontSize) || fontSize <= 0 ||
        !SkIsFinite(baseAdvance) || baseAdvance < fontSize * 0.75f || baseAdvance > fontSize * 1.25f) {
        return {};
    }

    const SkGlyphID glyph = run.glyphs()[cluster.startPos()];
    const SkRect bounds = run.font().getBounds(glyph, nullptr);
    if (bounds.isEmpty() || !bounds.isFinite()) {
        return {};
    }

    const SkPoint offset = run.glyphOffset(cluster.startPos());
    SkScalar inkStart = 0;
    SkScalar inkEnd = 0;
    if (run.isVertical()) {
        if (run.isSideways()) {
            inkStart = offset.fY + bounds.fLeft;
            inkEnd = offset.fY + bounds.fRight;
        } else {
            inkStart = offset.fY + bounds.fTop;
            inkEnd = offset.fY + bounds.fBottom;
        }
    } else {
        inkStart = offset.fX + bounds.fLeft;
        inkEnd = offset.fX + bounds.fRight;
    }

    const SkScalar startFrac = inkStart / baseAdvance;
    const SkScalar endFrac = inkEnd / baseAdvance;
    const SkScalar spanFrac = endFrac - startFrac;

    // Small tolerance accommodates minor outline overshoot (e.g. 》 ending at ~0.505em).
    constexpr SkScalar kHalfTolerance = 0.03f;
    constexpr SkScalar kQuarterMin = 0.25f - 0.02f;
    constexpr SkScalar kQuarterMax = 0.75f + 0.02f;
    constexpr SkScalar kCenteredMaxSpan = 0.45f;

    CjkPunctuationTrimSide side = CjkPunctuationTrimSide::kFull;
    switch (role) {
        case CjkPunctuationRole::kOpen:
            side = startFrac >= 0.5f - kHalfTolerance
                    ? CjkPunctuationTrimSide::kLeading
                    : CjkPunctuationTrimSide::kFull;
            break;

        case CjkPunctuationRole::kClose:
            side = endFrac <= 0.5f + kHalfTolerance
                    ? CjkPunctuationTrimSide::kTrailing
                    : CjkPunctuationTrimSide::kFull;
            break;

        case CjkPunctuationRole::kDot:
        case CjkPunctuationRole::kColonOrMark:
            if (endFrac <= 0.5f + kHalfTolerance) {
                side = CjkPunctuationTrimSide::kTrailing;
            } else if (startFrac >= kQuarterMin && endFrac <= kQuarterMax && spanFrac <= kCenteredMaxSpan) {
                side = CjkPunctuationTrimSide::kCentered;
            }
            break;

        case CjkPunctuationRole::kMiddleDot:
            if (startFrac >= kQuarterMin && endFrac <= kQuarterMax && spanFrac <= kCenteredMaxSpan) {
                side = CjkPunctuationTrimSide::kCentered;
            }
            break;

        case CjkPunctuationRole::kNone:
            side = CjkPunctuationTrimSide::kNone;
            break;
    }
    return {side, baseAdvance};
}

bool IsAutospaceIdeograph(SkUnichar ch) {
    return (ch >= 0x2E80 && ch <= 0x2FDF) ||  // CJK radicals
           ch == 0x3005 || ch == 0x3007 ||
           (ch >= 0x3021 && ch <= 0x3029) ||
           (ch >= 0x3041 && ch <= 0x3096) ||  // Hiragana
           (ch >= 0x309D && ch <= 0x309F) ||
           (ch >= 0x30A1 && ch <= 0x30FA) ||  // Katakana
           (ch >= 0x30FC && ch <= 0x30FF) ||
           (ch >= 0x3105 && ch <= 0x312F) ||  // Bopomofo
           (ch >= 0x31F0 && ch <= 0x31FF) ||
           (ch >= 0x3400 && ch <= 0x4DBF) ||  // CJK extension A
           (ch >= 0x4E00 && ch <= 0x9FFF) ||  // CJK unified ideographs
           (ch >= 0xF900 && ch <= 0xFAFF) ||
           (ch >= 0x20000 && ch <= 0x3FFFF);
}

bool IsAutospaceDigit(SkUnichar ch) {
    return ch >= '0' && ch <= '9';
}

bool IsAutospaceAlpha(SkUnichar ch) {
    return (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') ||
           (ch >= 0xC0 && ch <= 0x24F && ch != 0xD7 && ch != 0xF7) ||  // Latin-1 / Extended-A,B
           (ch >= 0x370 && ch <= 0x3FF) ||                             // Greek
           (ch >= 0x400 && ch <= 0x52F);                               // Cyrillic
}

SkUnichar LastCodePoint(ParagraphImpl* owner, const Cluster& cluster) {
    const auto text = owner->text(cluster.textRange());
    const char* begin = text.begin();
    const char* end = text.end();
    if (begin >= end) {
        return -1;
    }
    const char* ptr = end - 1;
    while (ptr > begin && (static_cast<uint8_t>(*ptr) & 0xC0) == 0x80) {
        --ptr;
    }
    return SkUTF::NextUTF8(&ptr, end);
}

}  // namespace

void ParagraphImpl::applyTextAutospace() {
    const auto mode = fParagraphStyle.getTextAutospace();
    if (mode == TextAutospace::kNoAutospace || this->isVertical()) {
        return;
    }
    const bool allowAlpha = mode == TextAutospace::kNormal || mode == TextAutospace::kIdeographAlpha;
    const bool allowDigit = mode == TextAutospace::kNormal || mode == TextAutospace::kIdeographNumeric;
    const auto matchesNonIdeograph = [&](SkUnichar ch) {
        return (allowAlpha && IsAutospaceAlpha(ch)) || (allowDigit && IsAutospaceDigit(ch));
    };

    for (size_t index = 0; index + 1 < fClusters.size(); ++index) {
        auto& current = fClusters[index];
        auto& next = fClusters[index + 1];
        if (current.textRange().empty() || next.textRange().empty() ||
            current.runIndex() == EMPTY_RUN || next.runIndex() == EMPTY_RUN) {
            continue;
        }
        Run& run = current.run(this);
        if (run.isPlaceholder() || run.isVertical() || !run.leftToRight() ||
            !next.run(this).leftToRight()) {
            continue;
        }

        const SkUnichar before = LastCodePoint(this, current);
        const SkUnichar after = FirstCodePoint(this, next);
        const bool boundary = (IsAutospaceIdeograph(before) && matchesNonIdeograph(after)) ||
                              (matchesNonIdeograph(before) && IsAutospaceIdeograph(after));
        if (!boundary) {
            continue;
        }

        const auto styleIndex = std::partition_point(
                fTextStyles.begin(), fTextStyles.end(), [&](const Block& block) {
                    return block.fRange.end <= current.textRange().start;
                });
        if (styleIndex == fTextStyles.end()) {
            continue;
        }
        const SkScalar amount = styleIndex->fStyle.getFontSize() * 0.125f;
        run.expandAfter(&current, amount);
        fMaxIntrinsicWidth += amount;
    }
}

void ParagraphImpl::applyCjkPunctuationCompression() {
    // Chromium-style text-spacing-trim fallback for horizontal fonts without chws
    // and vertical fonts without vchw. Upright vertical runs that shaped with vchw
    // are already compressed by the font.
    //
    // Classify each fullwidth punctuation glyph from its shaped ink bounds so
    // locale-specific forms (e.g. zh-Hant centered periods/commas) and full-height
    // vertical marks (`！`, `？`, `：`, `；`) are handled without colliding:
    // - kTrailing (closing brackets, corner periods/commas): trim trailing half.
    // - kLeading (opening brackets): trim leading half (shift glyph by -0.5em).
    // - kCentered (centered periods/commas/colons): trim quarter-em on each side
    //   (-0.25em shift, -0.5em advance), matching halt/vhal metrics.
    // - kFull (full-height vertical `！`/`？`/`：`/`；`, etc.): never trim itself.
    if (fClusters.size() < 2) {
        return;
    }

    std::vector<CjkPunctuationInfo> infos(fClusters.size());
    for (size_t i = 0; i < fClusters.size(); ++i) {
        infos[i] = ClassifyCjkPunctuationCluster(this, fClusters[i]);
    }

    std::vector<bool> trimmed(fClusters.size(), false);
    std::vector<SkScalar> runInlineDelta(this->isVertical() ? fRuns.size() : 0, 0);
    bool anyVerticalCompressed = false;

    auto canTrimCluster = [&](size_t clusterIdx) -> bool {
        if (trimmed[clusterIdx]) {
            return false;
        }
        Cluster& cluster = fClusters[clusterIdx];
        Run& run = cluster.run(this);
        if (run.isVertical() && run.vchwEnabled()) {
            return false;
        }
        const auto styleIndex = std::partition_point(
                fTextStyles.begin(), fTextStyles.end(), [&](const Block& block) {
                    return block.fRange.end <= cluster.textRange().start;
                });
        if (styleIndex == fTextStyles.end()) {
            return false;
        }
        const bool uprightVertical = run.isVertical() && !run.isSideways();
        return IsChwsEnabled(styleIndex->fStyle, uprightVertical);
    };

    auto applyTrim = [&](size_t clusterIdx, SkScalar leadingTrim, SkScalar trailingTrim) {
        const SkScalar totalTrim = leadingTrim + trailingTrim;
        if (totalTrim <= 0) {
            return;
        }
        Cluster& cluster = fClusters[clusterIdx];
        Run& run = cluster.run(this);
        run.compressCluster(&cluster, leadingTrim, trailingTrim);
        trimmed[clusterIdx] = true;
        if (run.isVertical()) {
            runInlineDelta[run.index()] -= totalTrim;
            anyVerticalCompressed = true;
        } else {
            fMaxIntrinsicWidth -= totalTrim;
        }
    };

    for (size_t index = 0; index + 1 < fClusters.size(); ++index) {
        const CjkPunctuationInfo& cur = infos[index];
        const CjkPunctuationInfo& next = infos[index + 1];
        if (cur.side == CjkPunctuationTrimSide::kNone ||
            next.side == CjkPunctuationTrimSide::kNone) {
            continue;
        }

        if (cur.side == CjkPunctuationTrimSide::kTrailing) {
            if (canTrimCluster(index)) {
                applyTrim(index, 0, cur.baseAdvance * 0.5f);
            }
        } else if (next.side == CjkPunctuationTrimSide::kLeading) {
            if (canTrimCluster(index + 1)) {
                applyTrim(index + 1, next.baseAdvance * 0.5f, 0);
            }
        } else if (cur.side == CjkPunctuationTrimSide::kCentered &&
                   (next.side == CjkPunctuationTrimSide::kTrailing ||
                    next.side == CjkPunctuationTrimSide::kCentered)) {
            if (canTrimCluster(index)) {
                const SkScalar quarter = cur.baseAdvance * 0.25f;
                applyTrim(index, quarter, quarter);
            }
        }
    }

    if (anyVerticalCompressed) {
        SkScalar cumulative = 0;
        for (size_t r = 0; r < fRuns.size(); ++r) {
            fRuns[r].fOffset.fY += cumulative;
            cumulative += runInlineDelta[r];
        }
    }
}

bool ParagraphImpl::shapeTextIntoEndlessLine() {

    if (fText.size() == 0) {
        return false;
    }

    // Release the set, do not clear it: a ParagraphCache entry may share it
    fUnresolvedCodepoints.reset();
    fFontSwitches.clear();

    OneLineShaper oneLineShaper(this);
    auto result = oneLineShaper.shape();
    fUnresolvedGlyphs = oneLineShaper.unresolvedGlyphs();

    if (result && this->isVertical()) {
        this->shapeVerticalRuns();
    }

    fRuns.shrink_to_fit();
    this->applySpacingAndBuildClusterTable();
    this->applyCjkPunctuationCompression();
    this->applyTextAutospace();

    return result;
}

bool ParagraphImpl::IsHangingOpeningPunctuation(SkUnichar ch) {
    switch (ch) {
        case 0x201C: // “
        case 0x2018: // ‘
        case 0x300C: // 「
        case 0x300E: // 『
        case 0xFF08: // （
        case 0x300A: // 《
        case 0x3010: // 【
        case 0x3008: // 〈
        case 0x3016: // 〖
        case 0x3014: // 〔
        case 0x3018: // 〘
        case 0x301A: // 〚
            return true;
        default:
            return false;
    }
}

bool ParagraphImpl::IsHangingClosingPunctuation(SkUnichar ch) {
    switch (ch) {
        case '.':
        case ',':
        case 0x3002: // 。
        case 0x3001: // 、
        case 0xFF0E: // ．
        case 0xFF0C: // ，
        case 0x201D: // ”
        case 0x2019: // ’
        case 0x300D: // 」
        case 0x300F: // 』
        case 0xFF09: // ）
        case 0x300B: // 》
        case 0x3011: // 】
        case 0x3009: // 〉
        case 0x3017: // 〗
        case 0x3015: // 〕
        case 0x3019: // 〙
        case 0x301B: // 〛
            return true;
        default:
            return false;
    }
}

SkUnichar ParagraphImpl::firstCodePointOfCluster(const Cluster& cluster) const {
    const auto r = cluster.textRange();
    if (r.empty() || r.start >= fText.size()) {
        return -1;
    }
    const char* ptr = fText.c_str() + r.start;
    const char* end = fText.c_str() + std::min(r.end, fText.size());
    return ptr < end ? SkUTF::NextUTF8(&ptr, end) : -1;
}

void ParagraphImpl::breakShapedTextIntoLinesSinglePass(SkScalar maxWidth) {
    // Both branches below add new lines without text blobs, including the single-line fast path
    fTextBlobsReady.store(false, std::memory_order_relaxed);

    // Ensure the single run spans all of fText: blocks with no resolved font are
    // dropped with fUnresolvedGlyphs == 0, and must go through TextWrapper
    if (!hasRuby() && !fHasLineBreaks &&
        !fHasWhitespacesInside &&
        fParagraphStyle.getHangingPunctuation() == HangingPunctuationFlags::kHangingNone &&
        fPlaceholders.size() == 1 &&
        fRuns.size() == 1 && fRuns[0].textRange() == TextRange(0, fText.size()) &&
        fRuns[0].fAdvance.fX <= firstLineWidth(maxWidth)) {
        // This is a short version of a line breaking when we know that:
        // 1. We have only one line of text
        // 2. It's shaped into a single run
        // 3. There are no placeholders
        // 4. There are no linebreaks (which will format text into multiple lines)
        // 5. There are no whitespaces so the minIntrinsicWidth=maxIntrinsicWidth
        // (To think about that, the last condition is not quite right;
        // we should calculate minIntrinsicWidth by soft line breaks.
        // However, it's how it's done in Flutter now)
        auto& run = this->fRuns[0];
        auto advance = run.advance();
        auto textRange = TextRange(0, this->text().size());
        auto textExcludingSpaces = TextRange(0, fTrailingSpaces);
        InternalLineMetrics metrics(this->strutForceHeight());
        metrics.add(&run);
        auto disableFirstAscent = this->paragraphStyle().getTextHeightBehavior() &
                                  TextHeightBehavior::kDisableFirstAscent;
        auto disableLastDescent = this->paragraphStyle().getTextHeightBehavior() &
                                  TextHeightBehavior::kDisableLastDescent;
        if (disableFirstAscent) {
            metrics.fAscent = metrics.fRawAscent;
        }
        if (disableLastDescent) {
            metrics.fDescent = metrics.fRawDescent;
        }
        if (this->strutEnabled()) {
            this->strutMetrics().updateLineMetrics(metrics);
        }
        ClusterIndex trailingSpaces = fClusters.size();
        do {
            --trailingSpaces;
            auto& cluster = fClusters[trailingSpaces];
            if (!cluster.isWhitespaceBreak()) {
                ++trailingSpaces;
                break;
            }
            advance.fX -= cluster.width();
        } while (trailingSpaces != 0);

        advance.fY = metrics.height();
        auto clusterRange = ClusterRange(0, trailingSpaces);
        auto clusterRangeWithGhosts = ClusterRange(0, this->clusters().size() - 1);
        this->addLine(SkPoint::Make(firstLineOffset(), 0), advance,
                      textExcludingSpaces, textRange, textRange,
                      clusterRange, clusterRangeWithGhosts, run.advance().x(),
                      metrics);

        auto longestLine = nearlyZero(advance.fX) ? run.advance().fX : advance.fX;
        fLongestLine = std::max(SkScalar(0), longestLine + fTextIndent);
        fHeight = advance.fY;
        fWidth = maxWidth;
        fMaxIntrinsicWidth = std::max(SkScalar(0), run.advance().fX + fTextIndent);
        fMinIntrinsicWidth = std::max(SkScalar(0), advance.fX + fTextIndent);
        fAlphabeticBaseline = fLines.empty() ? fEmptyMetrics.alphabeticBaseline() : fLines.front().alphabeticBaseline();
        fIdeographicBaseline = fLines.empty() ? fEmptyMetrics.ideographicBaseline() : fLines.front().ideographicBaseline();
        fExceededMaxLines = false;
        return;
    }

    TextWrapper textWrapper;
    textWrapper.breakTextIntoLines(
            this,
            maxWidth,
            [&](TextRange textExcludingSpaces,
                TextRange text,
                TextRange textWithNewlines,
                ClusterRange clusters,
                ClusterRange clustersWithGhosts,
                SkScalar widthWithSpaces,
                size_t startPos,
                size_t endPos,
                SkVector offset,
                SkVector advance,
                InternalLineMetrics metrics,
                bool addEllipsis) {
                // TODO: Take in account clipped edges
                auto firstLine = this->fLines.empty();
                if (firstLine) {
                    offset.fX = this->firstLineOffset();
                }
                auto& line = this->addLine(offset, advance, textExcludingSpaces, text, textWithNewlines, clusters, clustersWithGhosts, widthWithSpaces, metrics);
                if (addEllipsis) {
                    line.createEllipsis(firstLine ? this->firstLineWidth(maxWidth) : maxWidth,
                                        this->getEllipsis(), true);
                }
                if (this->paragraphStyle().getRenderSoftHyphens()) {
                    line.createSoftHyphen();
                }
                auto longestLine = nearlyZero(line.width()) ? widthWithSpaces : line.width();
                fLongestLine = std::max(fLongestLine, longestLine + (firstLine ? fTextIndent : 0));
                if (firstLine) {
                    this->fMaxWidthWithTrailingSpaces = std::max(this->fMaxWidthWithTrailingSpaces,
                                                                 widthWithSpaces + fTextIndent);
                }
            });

    fHeight = textWrapper.height();
    fWidth = maxWidth;
    fMaxIntrinsicWidth = textWrapper.maxIntrinsicWidth();
    fMinIntrinsicWidth = textWrapper.minIntrinsicWidth();
    fAlphabeticBaseline = fLines.empty() ? fEmptyMetrics.alphabeticBaseline() : fLines.front().alphabeticBaseline();
    fIdeographicBaseline = fLines.empty() ? fEmptyMetrics.ideographicBaseline() : fLines.front().ideographicBaseline();
    fExceededMaxLines = textWrapper.exceededMaxLines();
}

bool ParagraphImpl::breakShapedTextIntoLinesPretty(SkScalar maxWidth) {
    if (hasRuby() || !SkIsFinite(maxWidth) || maxWidth <= 0 || fClusters.size() <= 2) {
        return false;
    }
    const size_t totalClusters = SkToSizeT(fClusters.size() - 1);
    const SkString* softHyphen = nullptr;
    if (fParagraphStyle.getRenderSoftHyphens() &&
        !fParagraphStyle.getSoftHyphenString().isEmpty()) {
        softHyphen = &fParagraphStyle.getSoftHyphenString();
    }

    auto measureSoftHyphen = [&](const Cluster& cl) -> SkScalar {
        if (softHyphen == nullptr || !cl.isSoftHyphen() ||
            cl.textRange().end >= this->text().size()) {
            return 0.0f;
        }
        const SkFont& font = cl.run(this).font();
        skia_private::AutoSTArray<8, SkGlyphID> glyphs(softHyphen->size());
        const size_t glyphCount = font.textToGlyphs(
                softHyphen->c_str(), softHyphen->size(), SkTextEncoding::kUTF8, glyphs);
        bool resolved = glyphCount > 0;
        for (size_t g = 0; g < glyphCount; ++g) {
            if (glyphs[g] == 0) {
                resolved = false;
                break;
            }
        }
        if (resolved) {
            return font.measureText(
                    softHyphen->c_str(), softHyphen->size(), SkTextEncoding::kUTF8);
        }
        auto hyphenRun = TextLine::ShapeString(
                this, this->findAllBlocks(cl.textRange()), *softHyphen, &cl);
        return hyphenRun ? hyphenRun->advance().fX : 0.0f;
    };

    std::vector<SkScalar> prefixWidth(totalClusters + 1, 0.0f);
    for (size_t i = 0; i < totalClusters; ++i) {
        prefixWidth[i + 1] = prefixWidth[i] + fClusters[SkToInt(i)].width();
    }

    struct ChosenLine {
        ClusterIndex startC;
        ClusterIndex trimEndC;
        ClusterIndex ghostEndC;
        bool hardBreak;
    };
    std::vector<ChosenLine> allChosenLines;

    const uint32_t hangingFlags = fParagraphStyle.getHangingPunctuation();
    const bool allowFirstHang = (hangingFlags & HangingPunctuationFlags::kHangingFirst) != 0;
    const bool allowEndHang = (hangingFlags & HangingPunctuationFlags::kHangingAllowEnd) != 0;
    const bool allowLastHang = (hangingFlags & HangingPunctuationFlags::kHangingLast) != 0;

    size_t segStart = 0;
    while (segStart < totalClusters) {
        size_t segEnd = segStart;
        bool segHardBreak = false;
        while (segEnd < totalClusters) {
            if (fClusters[SkToInt(segEnd)].isHardBreak()) {
                ++segEnd;
                segHardBreak = true;
                break;
            }
            ++segEnd;
        }

        const size_t contentEnd = segHardBreak ? (segEnd - 1) : segEnd;
        // Skip leading nothing or empty hard line
        if (segStart == contentEnd) {
            allChosenLines.push_back({segStart, segStart, segEnd, segHardBreak});
            segStart = segEnd;
            continue;
        }

        struct BreakNode {
            ClusterIndex nextStart; // start of next line (or segEnd for final node)
            ClusterIndex prevTrimEnd; // trimmed end of line ending at this node
            ClusterIndex prevGhostEnd; // ghost end of line ending at this node
            SkScalar hyphenWidth;
            bool isSoftHyphenBreak;
        };
        std::vector<BreakNode> nodes;
        nodes.push_back({segStart, segStart, segStart, 0.0f, false});

        for (size_t c = segStart + 1; c < contentEnd; ++c) {
            if (fClusters[SkToInt(c)].isWhitespaceBreak()) {
                continue;
            }
            if (!fClusters[SkToInt(c - 1)].isWhitespaceBreak()) {
                const bool canBreak =
                        (fClusters[SkToInt(c - 1)].isSoftBreak(this) ||
                         (fClusters[SkToInt(c)].run(this).isPlaceholder() &&
                          fClusters[SkToInt(c)].canBreakBefore(this))) &&
                        !this->isNoWrapBoundary(fClusters[SkToInt(c)].textRange().start, false);
                if (canBreak) {
                    const bool sh = fClusters[SkToInt(c - 1)].isSoftHyphen();
                    const SkScalar hw = sh ? measureSoftHyphen(fClusters[SkToInt(c - 1)]) : 0.0f;
                    nodes.push_back({c, c, c, hw, sh});
                }
            } else {
                size_t wsStart = c - 1;
                bool hasBreakInSpaces = false;
                while (true) {
                    if (fClusters[SkToInt(wsStart)].isSoftBreak(this) &&
                        !this->isNoWrapBoundary(
                                fClusters[SkToInt(wsStart)].textRange().end, false)) {
                        hasBreakInSpaces = true;
                    }
                    if (wsStart == segStart ||
                        !fClusters[SkToInt(wsStart - 1)].isWhitespaceBreak()) {
                        break;
                    }
                    --wsStart;
                }
                if (hasBreakInSpaces && wsStart > segStart) {
                    nodes.push_back({c, wsStart, c, 0.0f, false});
                }
            }
        }

        size_t finalTrimEnd = contentEnd;
        while (finalTrimEnd > segStart && fClusters[SkToInt(finalTrimEnd - 1)].isWhitespaceBreak()) {
            --finalTrimEnd;
        }
        nodes.push_back({segEnd, finalTrimEnd, segEnd, 0.0f, false});

        const size_t M = nodes.size() - 1;
        if (M > 256) {
            return false;
        }

        constexpr double kInf = 1e18;
        std::vector<double> dp(M + 1, kInf);
        std::vector<size_t> prevNode(M + 1, 0);
        dp[0] = 0.0;

        const bool isFirstParagraphLine = allChosenLines.empty();
        for (size_t j = 1; j <= M; ++j) {
            for (size_t i = j; i-- > 0;) {
                if (dp[i] >= kInf) {
                    continue;
                }
                const ClusterIndex lineStartC = nodes[i].nextStart;
                const ClusterIndex lineTrimEndC = nodes[j].prevTrimEnd;
                SkScalar avail = (isFirstParagraphLine && i == 0)
                                         ? this->firstLineWidth(maxWidth)
                                         : maxWidth;
                if (isFirstParagraphLine && i == 0 && allowFirstHang && lineStartC < lineTrimEndC &&
                    IsHangingOpeningPunctuation(
                            this->firstCodePointOfCluster(fClusters[SkToInt(lineStartC)]))) {
                    avail += fClusters[SkToInt(lineStartC)].width();
                }

                SkScalar lineW =
                        (lineTrimEndC > lineStartC
                                 ? (prefixWidth[lineTrimEndC] - prefixWidth[lineStartC])
                                 : 0.0f) +
                        nodes[j].hyphenWidth;

                SkScalar effectiveW = lineW;
                if (lineTrimEndC > lineStartC && (allowEndHang || (allowLastHang && j == M))) {
                    const Cluster& tail = fClusters[SkToInt(lineTrimEndC - 1)];
                    if (IsHangingClosingPunctuation(this->firstCodePointOfCluster(tail))) {
                        effectiveW = std::max(0.0f, effectiveW - tail.width());
                    }
                }

                if (avail <= 0.0f || effectiveW > avail + 0.05f) {
                    if (effectiveW > avail + 0.05f) {
                        // Since prefixWidth is monotonic, smaller `i` only increases width.
                        break;
                    }
                    continue;
                }

                double cost = 0.001; // mild preference for fewer lines when slack is zero
                if (j < M) {
                    const double slack = std::max(0.0, static_cast<double>(avail - std::min(avail, lineW)) /
                                                               static_cast<double>(avail));
                    cost += slack * slack;
                    if (nodes[j].isSoftHyphenBreak) {
                        cost += 0.05;
                    }
                } else if (i > 0) {
                    // Multi-line segment final line: penalize orphans (1 short word/grapheme or < 15% width)
                    const size_t unitsOnLastLine = j - i;
                    const bool tooNarrow = lineW < 0.15f * avail;
                    const bool singleShortUnit = (unitsOnLastLine <= 1) && (lineW < 0.35f * avail);
                    if (tooNarrow || singleShortUnit) {
                        cost += 0.50;
                    }
                }

                if (dp[i] + cost < dp[j]) {
                    dp[j] = dp[i] + cost;
                    prevNode[j] = i;
                }
            }
        }

        if (dp[M] >= kInf) {
            return false;
        }

        std::vector<ChosenLine> segLines;
        for (size_t cur = M; cur > 0; cur = prevNode[cur]) {
            const size_t p = prevNode[cur];
            segLines.push_back({nodes[p].nextStart,
                                nodes[cur].prevTrimEnd,
                                nodes[cur].prevGhostEnd,
                                cur == M && segHardBreak});
        }
        std::reverse(segLines.begin(), segLines.end());
        for (const auto& l : segLines) {
            allChosenLines.push_back(l);
        }

        if (segHardBreak && segEnd == totalClusters) {
            // Trailing newline creates an empty final line (matching TextWrapper)
            allChosenLines.push_back({totalClusters, totalClusters, totalClusters, false});
        }
        segStart = segEnd;
    }

    if (allChosenLines.size() > fParagraphStyle.getMaxLines()) {
        return false;
    }

    // Materialize fLines from allChosenLines
    this->resetContext();
    this->fLines.clear();

    const auto disableFirstAscent =
            fParagraphStyle.getTextHeightBehavior() & TextHeightBehavior::kDisableFirstAscent;
    const auto disableLastDescent =
            fParagraphStyle.getTextHeightBehavior() & TextHeightBehavior::kDisableLastDescent;

    SkScalar cumulativeY = 0.0f;
    for (size_t idx = 0; idx < allChosenLines.size(); ++idx) {
        const auto& cl = allChosenLines[idx];
        const bool isFirst = (idx == 0);
        const bool isLast = (idx + 1 == allChosenLines.size());

        InternalLineMetrics metrics(this->strutForceHeight());
        Run* lastPlaceholderRun = nullptr;
        for (ClusterIndex c = cl.startC; c < cl.ghostEndC; ++c) {
            auto* r = fClusters[SkToInt(c)].runOrNull(this);
            if (r == nullptr) {
                continue;
            }
            if (!fClusters[SkToInt(c)].isHardBreak() && !r->isPlaceholder()) {
                metrics.add(r);
            }
            if (r->placeholderStyle() != nullptr && r != lastPlaceholderRun) {
                lastPlaceholderRun = r;
                r->updateMetrics(&metrics);
            }
        }
        if (metrics.isClean()) {
            metrics = this->getEmptyMetrics();
        }
        InternalLineMetrics maxRunMetrics = metrics;
        maxRunMetrics.setForceStrut(false);

        if (disableFirstAscent && isFirst) {
            metrics.fAscent = metrics.fRawAscent;
        }
        if (disableLastDescent && isLast) {
            metrics.fDescent = metrics.fRawDescent;
        }
        if (this->strutEnabled()) {
            this->strutMetrics().updateLineMetrics(metrics);
        }

        const SkScalar lineHeight = metrics.height();
        const SkScalar visibleWidth =
                cl.trimEndC > cl.startC ? (prefixWidth[cl.trimEndC] - prefixWidth[cl.startC]) : 0.0f;
        const SkScalar ghostEndForSpaces =
                cl.hardBreak && cl.ghostEndC > cl.startC ? (cl.ghostEndC - 1) : cl.ghostEndC;
        const SkScalar widthWithSpaces =
                ghostEndForSpaces > cl.startC
                        ? (prefixWidth[ghostEndForSpaces] - prefixWidth[cl.startC])
                        : 0.0f;

        const TextIndex tStart = cl.startC < totalClusters
                                         ? fClusters[SkToInt(cl.startC)].textRange().start
                                         : fText.size();
        const TextIndex tTrimEnd = cl.trimEndC > cl.startC
                                           ? fClusters[SkToInt(cl.trimEndC - 1)].textRange().end
                                           : tStart;
        const TextIndex tWithNewlinesEnd =
                cl.ghostEndC > cl.startC ? fClusters[SkToInt(cl.ghostEndC - 1)].textRange().end
                                         : tStart;
        const TextIndex tEnd =
                (cl.hardBreak && cl.ghostEndC > cl.startC)
                        ? fClusters[SkToInt(cl.ghostEndC - 1)].textRange().start
                        : tWithNewlinesEnd;

        auto& line = this->addLine(SkPoint::Make(isFirst ? this->firstLineOffset() : 0.0f, cumulativeY),
                                   SkVector::Make(visibleWidth, lineHeight),
                                   TextRange(tStart, tTrimEnd),
                                   TextRange(tStart, std::max(tEnd, tTrimEnd)),
                                   TextRange(tStart, tWithNewlinesEnd),
                                   ClusterRange(cl.startC, cl.trimEndC),
                                   ClusterRange(cl.startC, cl.ghostEndC),
                                   widthWithSpaces,
                                   metrics);
        line.setMaxRunMetrics(maxRunMetrics);
        if (fParagraphStyle.getRenderSoftHyphens()) {
            line.createSoftHyphen();
        }
        if (disableFirstAscent && isFirst) {
            line.setAscentStyle(LineMetricStyle::Typographic);
        }
        if (disableLastDescent && isLast) {
            line.setDescentStyle(LineMetricStyle::Typographic);
        }

        const SkScalar longest = nearlyZero(line.width()) ? widthWithSpaces : line.width();
        fLongestLine = std::max(fLongestLine, longest + (isFirst ? fTextIndent : 0.0f));
        fMaxWidthWithTrailingSpaces = std::max(
                fMaxWidthWithTrailingSpaces, widthWithSpaces + (isFirst ? fTextIndent : 0.0f));
        cumulativeY += lineHeight;
    }

    fHeight = cumulativeY;
    fWidth = maxWidth;
    fAlphabeticBaseline = fLines.empty() ? fEmptyMetrics.alphabeticBaseline()
                                         : fLines.front().alphabeticBaseline();
    fIdeographicBaseline = fLines.empty() ? fEmptyMetrics.ideographicBaseline()
                                          : fLines.front().ideographicBaseline();
    fExceededMaxLines = false;
    return true;
}

void ParagraphImpl::applyHangingPunctuationToLines(SkScalar maxWidth) {
    const uint32_t flags = fParagraphStyle.getHangingPunctuation();
    if (flags == HangingPunctuationFlags::kHangingNone || fLines.empty() || !SkIsFinite(maxWidth)) {
        return;
    }

    for (size_t idx = 0; idx < SkToSizeT(fLines.size()); ++idx) {
        TextLine& line = fLines[SkToInt(idx)];
        if (line.clusters().empty()) {
            continue;
        }
        SkScalar hangStart = 0.0f;
        SkScalar hangEnd = 0.0f;

        if (idx == 0 && (flags & HangingPunctuationFlags::kHangingFirst) != 0) {
            const Cluster& firstC = fClusters[SkToInt(line.clusters().start)];
            if (IsHangingOpeningPunctuation(this->firstCodePointOfCluster(firstC))) {
                hangStart = firstC.width();
                line.setHorizontalOffset(line.offset().fX - hangStart);
            }
        }

        const bool isLastOrHardBroken =
                (idx + 1 == SkToSizeT(fLines.size())) ||
                (line.clustersWithSpaces().width() > 0 &&
                 fClusters[SkToInt(line.clustersWithSpaces().end - 1)].isHardBreak());
        const bool checkLast = (flags & HangingPunctuationFlags::kHangingLast) != 0 && isLastOrHardBroken;
        const bool checkAllowEnd = (flags & HangingPunctuationFlags::kHangingAllowEnd) != 0;

        if ((checkLast || checkAllowEnd) && line.ellipsis() == nullptr) {
            SkScalar trailingHangWidth = 0.0f;
            int count = 0;
            for (ClusterIndex c = line.clusters().end;
                 c > line.clusters().start && count < 2;
                 --c, ++count) {
                const Cluster& cl = fClusters[SkToInt(c - 1)];
                if (!IsHangingClosingPunctuation(this->firstCodePointOfCluster(cl))) {
                    break;
                }
                trailingHangWidth += cl.width();
            }
            if (trailingHangWidth > 0.0f) {
                if (checkLast) {
                    hangEnd = trailingHangWidth;
                } else {
                    const SkScalar avail =
                            (idx == 0 ? this->firstLineWidth(maxWidth) : maxWidth) + hangStart;
                    if (line.width() > avail) {
                        hangEnd = std::min(trailingHangWidth, line.width() - avail);
                    }
                }
            }
        }

        line.setHangingWidths(hangStart, hangEnd);
    }
}

void ParagraphImpl::applyTextBoxTrim() {
    const TextBoxTrim trim = fParagraphStyle.getTextBoxTrim();
    if (trim == TextBoxTrim::kNone || fLines.empty()) {
        return;
    }

    const bool trimStart = (trim == TextBoxTrim::kTrimStart || trim == TextBoxTrim::kTrimBoth);
    const bool trimEnd = (trim == TextBoxTrim::kTrimEnd || trim == TextBoxTrim::kTrimBoth);

    struct EdgeMetrics {
        SkScalar maxCapHeight = 0.0f;
        SkScalar maxXHeight = 0.0f;
        SkScalar maxIdeographicOver = 0.0f;
        SkScalar maxIdeographicUnder = 0.0f;
        bool hasMetrics = false;
    };

    auto computeLineEdgeMetrics = [&](const TextLine& line) -> EdgeMetrics {
        EdgeMetrics em;
        const Run* prevRun = nullptr;
        for (ClusterIndex c = line.clusters().start; c < line.clusters().end; ++c) {
            const Cluster& cl = fClusters[SkToInt(c)];
            if (cl.isHardBreak()) {
                continue;
            }
            const Run* r = cl.runOrNull(this);
            if (r == nullptr || r == prevRun) {
                continue;
            }
            prevRun = r;
            if (r->isPlaceholder()) {
                em.maxCapHeight = std::max(em.maxCapHeight, -r->ascent());
                em.maxXHeight = std::max(em.maxXHeight, -r->ascent());
                em.maxIdeographicOver = std::max(em.maxIdeographicOver, -r->ascent());
                em.maxIdeographicUnder = std::max(em.maxIdeographicUnder, r->descent());
                em.hasMetrics = true;
                continue;
            }
            const SkScalar fontSize = r->font().getSize();
            const SkScalar shift = r->baselineShift();
            const SkScalar capH =
                    (r->fFontMetrics.fCapHeight > 0 ? r->fFontMetrics.fCapHeight : 0.7f * fontSize) -
                    shift;
            const SkScalar xH =
                    (r->fFontMetrics.fXHeight > 0 ? r->fFontMetrics.fXHeight : 0.5f * fontSize) -
                    shift;
            const SkScalar ideoOver = 0.88f * fontSize - shift;
            const SkScalar ideoUnder = 0.12f * fontSize + shift;
            em.maxCapHeight = std::max(em.maxCapHeight, capH);
            em.maxXHeight = std::max(em.maxXHeight, xH);
            em.maxIdeographicOver = std::max(em.maxIdeographicOver, ideoOver);
            em.maxIdeographicUnder = std::max(em.maxIdeographicUnder, ideoUnder);
            em.hasMetrics = true;
        }
        if (!em.hasMetrics) {
            const TextStyle& ts = fParagraphStyle.getTextStyle();
            auto typefaces = fFontCollection->findTypefaces(
                    ts.getFontFamilies(), ts.getFontStyle(), ts.getFontArguments());
            SkFont font(typefaces.empty() ? nullptr : typefaces.front(), ts.getFontSize());
            SkFontMetrics fm;
            font.getMetrics(&fm);
            const SkScalar fontSize = ts.getFontSize();
            em.maxCapHeight = fm.fCapHeight > 0 ? fm.fCapHeight : 0.7f * fontSize;
            em.maxXHeight = fm.fXHeight > 0 ? fm.fXHeight : 0.5f * fontSize;
            em.maxIdeographicOver = 0.88f * fontSize;
            em.maxIdeographicUnder = 0.12f * fontSize;
        }
        return em;
    };

    if (trimStart) {
        TextLine& first = fLines.front();
        const EdgeMetrics em = computeLineEdgeMetrics(first);
        InternalLineMetrics& sizes = first.sizesRef();
        SkScalar targetAscent = sizes.fRawAscent;
        switch (fParagraphStyle.getTextOverEdge()) {
            case TextOverEdge::kText:
                targetAscent = sizes.fRawAscent;
                break;
            case TextOverEdge::kCap:
                targetAscent = -em.maxCapHeight;
                break;
            case TextOverEdge::kEx:
                targetAscent = -em.maxXHeight;
                break;
            case TextOverEdge::kIdeographic:
                targetAscent = -em.maxIdeographicOver;
                break;
        }
        // Do not trim past above-ruby if ruby extends higher on the first line.
        if (hasRuby()) {
            const ClusterRange cr = first.clustersWithSpaces();
            for (const auto& span : fRubySpans) {
                if (span.clusters.start < cr.end && span.clusters.end > cr.start &&
                    span.input.style.position == RubyPosition::Above) {
                    const SkScalar rubyAscent = span.baseTop - span.input.style.gap -
                                                span.annotationBounds.height() - 1.0f;
                    targetAscent = std::min(targetAscent, rubyAscent);
                }
            }
        }

        const SkScalar oldBaseline = sizes.baseline();
        const SkScalar bottomFromBaseline = sizes.fDescent + sizes.fLeading * 0.5f;
        const SkScalar newBaseline = -targetAscent;
        const SkScalar topDelta = oldBaseline - newBaseline;
        sizes.fAscent = targetAscent;
        sizes.fDescent = bottomFromBaseline;
        sizes.fLeading = 0.0f;
        first.setLineHeight(std::max(0.0f, first.height() - topDelta));
        first.setAscentStyle(LineMetricStyle::Typographic);

        for (int i = 1; i < fLines.size(); ++i) {
            fLines[i].shiftVertically(-topDelta);
        }
        fHeight -= topDelta;
    }

    if (trimEnd) {
        TextLine& last = fLines.back();
        const EdgeMetrics em = computeLineEdgeMetrics(last);
        InternalLineMetrics& sizes = last.sizesRef();
        SkScalar targetDescent = sizes.fRawDescent;
        switch (fParagraphStyle.getTextUnderEdge()) {
            case TextUnderEdge::kText:
                targetDescent = sizes.fRawDescent;
                break;
            case TextUnderEdge::kAlphabetic:
                targetDescent = 0.0f;
                break;
            case TextUnderEdge::kIdeographic:
                targetDescent = em.maxIdeographicUnder;
                break;
        }
        // Do not trim past below-ruby if ruby extends lower on the last line.
        if (hasRuby()) {
            const ClusterRange cr = last.clustersWithSpaces();
            for (const auto& span : fRubySpans) {
                if (span.clusters.start < cr.end && span.clusters.end > cr.start &&
                    span.input.style.position == RubyPosition::Below) {
                    const SkScalar rubyDescent = span.baseBottom + span.input.style.gap +
                                                 span.annotationBounds.height() + 1.0f;
                    targetDescent = std::max(targetDescent, rubyDescent);
                }
            }
        }

        const SkScalar topToBaseline = sizes.baseline();
        const SkScalar oldBottomFromBaseline = last.height() - topToBaseline;
        const SkScalar bottomDelta = oldBottomFromBaseline - targetDescent;
        sizes.fAscent = -topToBaseline;
        sizes.fDescent = targetDescent;
        sizes.fLeading = 0.0f;
        last.setLineHeight(std::max(0.0f, last.height() - bottomDelta));
        last.setDescentStyle(LineMetricStyle::Typographic);
        fHeight -= bottomDelta;
    }

    fHeight = std::max(0.0f, fHeight);
    fAlphabeticBaseline = fLines.front().alphabeticBaseline();
    fIdeographicBaseline = fLines.front().ideographicBaseline();
}

void ParagraphImpl::breakShapedTextIntoLines(SkScalar maxWidth) {
    this->breakShapedTextIntoLinesSinglePass(maxWidth);

    const TextWrapMode wrapMode = fParagraphStyle.getTextWrapMode();
    if (wrapMode != TextWrapMode::kWrap && SkIsFinite(maxWidth) && maxWidth > 0.0f &&
        !fExceededMaxLines && fLines.size() >= 2) {
        bool anyEllipsis = false;
        for (const auto& line : fLines) {
            if (line.ellipsis() != nullptr) {
                anyEllipsis = true;
                break;
            }
        }
        if (!anyEllipsis) {
            const SkScalar origMinIntrinsic = fMinIntrinsicWidth;
            const SkScalar origMaxIntrinsic = fMaxIntrinsicWidth;
            const SkScalar origMaxTrailing = fMaxWidthWithTrailingSpaces;

            if (wrapMode == TextWrapMode::kPretty && !hasRuby()) {
                if (this->breakShapedTextIntoLinesPretty(maxWidth)) {
                    fWidth = maxWidth;
                    fMinIntrinsicWidth = origMinIntrinsic;
                    fMaxIntrinsicWidth = origMaxIntrinsic;
                    fMaxWidthWithTrailingSpaces =
                            std::max(fMaxWidthWithTrailingSpaces, origMaxTrailing);
                }
            } else if (wrapMode == TextWrapMode::kBalance && fLines.size() <= 8) {
                const size_t targetLines = SkToSizeT(fLines.size());
                SkScalar low = std::clamp(origMinIntrinsic, 0.0f, maxWidth);
                SkScalar high = maxWidth;
                SkScalar bestWidth = maxWidth;
                auto resetAndBreakAt = [&](SkScalar trialWidth) {
                    this->resetContext();
                    this->fLines.clear();
                    if (hasRuby()) {
                        for (auto& run : fRuns) {
                            std::copy(fRubyOffsets[run.index()].begin(),
                                      fRubyOffsets[run.index()].end(),
                                      run.fGlyphData->offsets());
                        }
                    }
                    this->breakShapedTextIntoLinesSinglePass(trialWidth);
                };

                for (int iter = 0; iter < 10; ++iter) {
                    const SkScalar mid = (low + high) * 0.5f;
                    resetAndBreakAt(mid);
                    bool valid = SkToSizeT(fLines.size()) <= targetLines && !fExceededMaxLines;
                    if (valid) {
                        for (const auto& l : fLines) {
                            if (l.ellipsis() != nullptr || l.width() > maxWidth + 0.5f) {
                                valid = false;
                                break;
                            }
                        }
                    }
                    if (valid) {
                        bestWidth = mid;
                        high = mid;
                    } else {
                        low = mid;
                    }
                }
                resetAndBreakAt(bestWidth);
                fWidth = maxWidth;
                fMinIntrinsicWidth = origMinIntrinsic;
                fMaxIntrinsicWidth = origMaxIntrinsic;
                fMaxWidthWithTrailingSpaces =
                        std::max(fMaxWidthWithTrailingSpaces, origMaxTrailing);
            }
        }
    }

    this->applyHangingPunctuationToLines(maxWidth);
    this->applyTextBoxTrim();
}

void ParagraphImpl::formatLines(SkScalar maxWidth) {
    auto effectiveAlign = fParagraphStyle.effective_align();
    const bool isLeftAligned = effectiveAlign == TextAlign::kLeft
        || (effectiveAlign == TextAlign::kJustify && fParagraphStyle.getTextDirection() == TextDirection::kLtr);

    if (!SkIsFinite(maxWidth) && !isLeftAligned) {
        // Special case: clean all text in case of maxWidth == INF & align != left
        // We had to go through shaping though because we need all the measurement numbers
        fLines.clear();
        return;
    }

    for (auto& line : fLines) {
        line.format(effectiveAlign, maxWidth);
    }
}

void ParagraphImpl::resolveStrut() {
    auto strutStyle = this->paragraphStyle().getStrutStyle();
    if (!strutStyle.getStrutEnabled() || strutStyle.getFontSize() < 0) {
        return;
    }

    std::vector<sk_sp<SkTypeface>> typefaces = fFontCollection->findTypefaces(strutStyle.getFontFamilies(), strutStyle.getFontStyle(), std::nullopt);
    if (typefaces.empty()) {
        SkDEBUGF("Could not resolve strut font\n");
        return;
    }

    SkFont font(typefaces.front(), strutStyle.getFontSize());
    SkFontMetrics metrics;
    font.getMetrics(&metrics);
    const SkScalar strutLeading = strutStyle.getLeading() < 0 ? 0 : strutStyle.getLeading() * strutStyle.getFontSize();

    if (strutStyle.getHeightOverride()) {
        SkScalar strutAscent = 0.0f;
        SkScalar strutDescent = 0.0f;
        // The half leading flag doesn't take effect unless there's height override.
        if (strutStyle.getHalfLeading() ||
            this->paragraphStyle().getLeadingDistribution() == LeadingDistribution::kEven) {
            const auto occupiedHeight = metrics.fDescent - metrics.fAscent;
            auto flexibleHeight = strutStyle.getHeight() * strutStyle.getFontSize() - occupiedHeight;
            // Distribute the flexible height evenly over and under.
            flexibleHeight /= 2;
            strutAscent = metrics.fAscent - flexibleHeight;
            strutDescent = metrics.fDescent + flexibleHeight;
        } else {
            const SkScalar strutMetricsHeight = metrics.fDescent - metrics.fAscent + metrics.fLeading;
            const auto strutHeightMultiplier = strutMetricsHeight == 0
              ? strutStyle.getHeight()
              : strutStyle.getHeight() * strutStyle.getFontSize() / strutMetricsHeight;
            strutAscent = metrics.fAscent * strutHeightMultiplier;
            strutDescent = metrics.fDescent * strutHeightMultiplier;
        }
        fStrutMetrics = InternalLineMetrics(
            strutAscent,
            strutDescent,
            strutLeading,
            metrics.fAscent, metrics.fDescent, metrics.fLeading);
    } else {
        fStrutMetrics = InternalLineMetrics(
                metrics.fAscent,
                metrics.fDescent,
                strutLeading);
    }
    fStrutMetrics.setForceStrut(this->paragraphStyle().getStrutStyle().getForceStrutHeight());
}

BlockRange ParagraphImpl::findAllBlocks(TextRange textRange) {
    // The blocks are in text order. A binary search finds the first block, so that
    // a call for each line does not make line breaking quadratic in the number of blocks.
    auto first =
            std::partition_point(fTextStyles.begin(), fTextStyles.end(), [&](const Block& block) {
                return block.fRange.end <= textRange.start;
            });
    auto last = first;
    while (last != fTextStyles.end() && last->fRange.start < textRange.end) {
        ++last;
    }

    if (first == last) {
        // It's possible if some text is not covered with any text style
        // Not in Flutter but in direct use of SkParagraph
        return EMPTY_RANGE;
    }

    return {SkToSizeT(first - fTextStyles.begin()), SkToSizeT(last - fTextStyles.begin())};
}

TextLine& ParagraphImpl::addLine(SkVector offset,
                                 SkVector advance,
                                 TextRange textExcludingSpaces,
                                 TextRange text,
                                 TextRange textIncludingNewLines,
                                 ClusterRange clusters,
                                 ClusterRange clustersWithGhosts,
                                 SkScalar widthWithSpaces,
                                 InternalLineMetrics sizes) {
    // Define a list of styles that covers the line
    auto blocks = findAllBlocks(textExcludingSpaces);
    return fLines.emplace_back(this, offset, advance, blocks,
                               textExcludingSpaces, text, textIncludingNewLines,
                               clusters, clustersWithGhosts, widthWithSpaces, sizes);
}

// Returns a vector of bounding boxes that enclose all text between
// start and end glyph indexes, including start and excluding end
std::vector<TextBox> ParagraphImpl::getRectsForRange(unsigned start,
                                                     unsigned end,
                                                     RectHeightStyle rectHeightStyle,
                                                     RectWidthStyle rectWidthStyle) {
    if (this->isVertical()) {
        if (rectHeightStyle != RectHeightStyle::kTight || rectWidthStyle != RectWidthStyle::kTight) {
            throw std::logic_error("vertical-rl getRectsForRange supports only tight height and width styles");
        }
        return this->getVerticalRectsForRange(start, end);
    }
    std::vector<TextBox> results;
    if (fText.isEmpty()) {
        if (start == 0 && end > 0) {
            // On account of implied "\n" that is always at the end of the text
            //SkDebugf("getRectsForRange(%d, %d): %f\n", start, end, fHeight);
            results.emplace_back(SkRect::MakeXYWH(0, 0, 0, fHeight), fParagraphStyle.getTextDirection());
        }
        return results;
    }

    this->ensureUTF16Mapping();

    if (start >= end || start > SkToSizeT(fUTF8IndexForUTF16Index.size()) || end == 0) {
        return results;
    }

    // Adjust the text to grapheme edges
    // Apparently, text editor CAN move inside graphemes but CANNOT select a part of it.
    // I don't know why - the solution I have here returns an empty box for every query that
    // does not contain an end of a grapheme.
    // Once a cursor is inside a complex grapheme I can press backspace and cause trouble.
    // To avoid any problems, I will not allow any selection of a part of a grapheme.
    // One flutter test fails because of it but the editing experience is correct
    // (although you have to press the cursor many times before it moves to the next grapheme).
    TextRange text(fText.size(), fText.size());
    // TODO: This is probably a temp change that makes SkParagraph work as TxtLib
    //  (so we can compare the results). We now include in the selection box only the graphemes
    //  that belongs to the given [start:end) range entirely (not the ones that intersect with it)
    if (start < SkToSizeT(fUTF8IndexForUTF16Index.size())) {
        auto utf8 = fUTF8IndexForUTF16Index[start];
        // If start points to a trailing surrogate, skip it
        if (start > 0 && fUTF8IndexForUTF16Index[start - 1] == utf8) {
            utf8 = fUTF8IndexForUTF16Index[start + 1];
        }
        text.start = this->findNextGraphemeBoundary(utf8);
    }
    if (end < SkToSizeT(fUTF8IndexForUTF16Index.size())) {
        auto utf8 = this->findPreviousGraphemeBoundary(fUTF8IndexForUTF16Index[end]);
        text.end = utf8;
    }
    //SkDebugf("getRectsForRange(%d,%d) -> (%d:%d)\n", start, end, text.start, text.end);
    for (auto& line : fLines) {
        auto lineText = line.textWithNewlines();
        auto intersect = lineText * text;
        if (intersect.empty() && lineText.start != text.start) {
            continue;
        }

        line.getRectsForRange(intersect, rectHeightStyle, rectWidthStyle, results);
    }
/*
    SkDebugf("getRectsForRange(%d, %d)\n", start, end);
    for (auto& r : results) {
        r.rect.fLeft = littleRound(r.rect.fLeft);
        r.rect.fRight = littleRound(r.rect.fRight);
        r.rect.fTop = littleRound(r.rect.fTop);
        r.rect.fBottom = littleRound(r.rect.fBottom);
        SkDebugf("[%f:%f * %f:%f]\n", r.rect.fLeft, r.rect.fRight, r.rect.fTop, r.rect.fBottom);
    }
*/
    return results;
}

std::vector<TextBox> ParagraphImpl::getInlineRectsForRange(unsigned start,
                                                           unsigned end,
                                                           bool excludePlaceholders) {
    if (this->isVertical()) {
        return this->getVerticalRectsForRange(start, end, /*inlineBox=*/true, excludePlaceholders);
    }
    std::vector<TextBox> results;
    if (fText.isEmpty()) {
        if (start == 0 && end > 0) {
            results.emplace_back(SkRect::MakeXYWH(0, 0, 0, fHeight), fParagraphStyle.getTextDirection());
        }
        return results;
    }

    this->ensureUTF16Mapping();

    if (start >= end || start > SkToSizeT(fUTF8IndexForUTF16Index.size()) || end == 0) {
        return results;
    }

    TextRange text(fText.size(), fText.size());
    if (start < SkToSizeT(fUTF8IndexForUTF16Index.size())) {
        auto utf8 = fUTF8IndexForUTF16Index[start];
        if (start > 0 && fUTF8IndexForUTF16Index[start - 1] == utf8) {
            utf8 = fUTF8IndexForUTF16Index[start + 1];
        }
        text.start = this->findNextGraphemeBoundary(utf8);
    }
    if (end < SkToSizeT(fUTF8IndexForUTF16Index.size())) {
        auto utf8 = this->findPreviousGraphemeBoundary(fUTF8IndexForUTF16Index[end]);
        text.end = utf8;
    }
    for (auto& line : fLines) {
        auto lineText = line.textWithNewlines();
        auto intersect = lineText * text;
        if (intersect.empty() && lineText.start != text.start) {
            continue;
        }

        line.getInlineRectsForRange(intersect, excludePlaceholders, results);
    }
    return results;
}

std::vector<TextBox> ParagraphImpl::getRectsForPlaceholders() {
  std::vector<TextBox> boxes;
  if (this->isVertical()) {
      ensureVerticalLayoutReady();
      for (size_t index = 0; index < fClusters.size(); ++index) {
          const Run* run = fClusters[index].runOrNull(this);
          SkRect cell;
          if (run != nullptr && run->isPlaceholder() && run->textRange().width() > 0 &&
              getVerticalClusterCell(index, &cell) && !cell.isEmpty()) {
              boxes.emplace_back(cell, TextDirection::kLtr);
          }
      }
      return boxes;
  }
  if (fText.isEmpty()) {
       return boxes;
  }
  if (fPlaceholders.size() == 1) {
       // We always have one fake placeholder
       return boxes;
  }
  for (auto& line : fLines) {
      line.getRectsForPlaceholders(boxes);
  }
  /*
  SkDebugf("getRectsForPlaceholders('%s'): %d\n", fText.c_str(), boxes.size());
  for (auto& r : boxes) {
      r.rect.fLeft = littleRound(r.rect.fLeft);
      r.rect.fRight = littleRound(r.rect.fRight);
      r.rect.fTop = littleRound(r.rect.fTop);
      r.rect.fBottom = littleRound(r.rect.fBottom);
      SkDebugf("[%f:%f * %f:%f] %s\n", r.rect.fLeft, r.rect.fRight, r.rect.fTop, r.rect.fBottom,
               (r.direction == TextDirection::kLtr ? "left" : "right"));
  }
  */
  return boxes;
}

// TODO: Optimize (save cluster <-> codepoint connection)
PositionWithAffinity ParagraphImpl::getGlyphPositionAtCoordinate(SkScalar dx, SkScalar dy) {

    if (this->isVertical()) {
        return this->getVerticalGlyphPositionAtCoordinate(dx, dy);
    }

    if (fText.isEmpty()) {
        return {0, Affinity::kDownstream};
    }

    this->ensureUTF16Mapping();

    for (auto& line : fLines) {
        // Let's figure out if we can stop looking
        auto offsetY = line.offset().fY;
        if (dy >= offsetY + line.height() && &line != &fLines.back()) {
            // This line is not good enough
            continue;
        }

        // This is so far the the line vertically closest to our coordinates
        // (or the first one, or the only one - all the same)

        auto result = line.getGlyphPositionAtCoordinate(dx);
        //SkDebugf("getGlyphPositionAtCoordinate(%f, %f): %d %s\n", dx, dy, result.position,
        //   result.affinity == Affinity::kUpstream ? "up" : "down");
        return result;
    }

    return {0, Affinity::kDownstream};
}

// Finds the first and last glyphs that define a word containing
// the glyph at index offset.
// By "glyph" they mean a character index - indicated by Minikin's code
SkRange<size_t> ParagraphImpl::getWordBoundary(unsigned offset) {
    // Mutex + flag rather than SkOnce because ParagraphCache::updateTo overwrites fWords.
    // fWords may already come from the cache; the flag stays clear when getWords fails, so the
    // next call retries. fText never changes, so nothing clears the flag after it is set
    if (!fWordsReady.load(std::memory_order_acquire)) {
        SkAutoMutexExclusive lock(fLazyCacheMutex);
        if (!fWordsReady.load(std::memory_order_relaxed)) {
            if (fWords.empty() &&
                !fUnicode->getWords(fText.c_str(), fText.size(), nullptr, &fWords)) {
                return {0, 0};
            }
            fWordsReady.store(true, std::memory_order_release);
        }
    }

    int32_t start = 0;
    int32_t end = 0;
    for (size_t i = 0; i < fWords.size(); ++i) {
        auto word = fWords[i];
        if (word <= offset) {
            start = word;
            end = word;
        } else if (word > offset) {
            end = word;
            break;
        }
    }

    //SkDebugf("getWordBoundary(%d): %d - %d\n", offset, start, end);
    return { SkToU32(start), SkToU32(end) };
}

void ParagraphImpl::getLineMetrics(std::vector<LineMetrics>& metrics) {
    if (this->isVertical()) {
        throw std::logic_error("vertical-rl does not support LineMetrics; use getLayoutMetrics().columns");
    }
    metrics.clear();
    for (auto& line : fLines) {
        metrics.emplace_back(line.getMetrics());
    }
}

SkSpan<const char> ParagraphImpl::text(TextRange textRange) {
    SkASSERT(textRange.start <= fText.size() && textRange.end <= fText.size());
    auto start = fText.c_str() + textRange.start;
    return SkSpan<const char>(start, textRange.width());
}

SkSpan<Cluster> ParagraphImpl::clusters(ClusterRange clusterRange) {
    SkASSERT(clusterRange.start < SkToSizeT(fClusters.size()) &&
             clusterRange.end <= SkToSizeT(fClusters.size()));
    return SkSpan<Cluster>(&fClusters[clusterRange.start], clusterRange.width());
}

Cluster& ParagraphImpl::cluster(ClusterIndex clusterIndex) {
    SkASSERT(clusterIndex < SkToSizeT(fClusters.size()));
    return fClusters[clusterIndex];
}

Run& ParagraphImpl::runByCluster(ClusterIndex clusterIndex) {
    auto start = cluster(clusterIndex);
    return this->run(start.fRunIndex);
}

SkSpan<Block> ParagraphImpl::blocks(BlockRange blockRange) {
    SkASSERT(blockRange.start < SkToSizeT(fTextStyles.size()) &&
             blockRange.end <= SkToSizeT(fTextStyles.size()));
    return SkSpan<Block>(&fTextStyles[blockRange.start], blockRange.width());
}

Block& ParagraphImpl::block(BlockIndex blockIndex) {
    SkASSERT(blockIndex < SkToSizeT(fTextStyles.size()));
    return fTextStyles[blockIndex];
}

void ParagraphImpl::setState(InternalState state) {
    if (fState <= state) {
        fState = state;
        return;
    }

    fState = state;
    switch (fState) {
        case kUnknown:
            SkASSERT(false);
            /*
            // The text is immutable and so are all the text indexing properties
            // taken from SkUnicode
            fCodeUnitProperties.reset();
            fWords.clear();
            fBidiRegions.clear();
            fUTF8IndexForUTF16Index.reset();
            fUTF16IndexForUTF8Index.reset();
            */
            [[fallthrough]];

        case kIndexed:
            fRuns.clear();
            fClusters.clear();
            [[fallthrough]];

        case kShaped:
            fLines.clear();
            fTextBlobsReady.store(false, std::memory_order_relaxed);
            [[fallthrough]];

        case kLineBroken:
            fPicture = nullptr;
            // Any step back from the laid-out state also voids an empty layout
            fEmptyLaidOut = false;
            [[fallthrough]];

        default:
            break;
    }
}

void ParagraphImpl::computeEmptyMetrics() {

    // The empty metrics is used to define the height of the empty lines
    // Unfortunately, Flutter has 2 different cases for that:
    // 1. An empty line inside the text
    // 2. An empty paragraph
    // In the first case SkParagraph takes the metrics from the default paragraph style
    // In the second case it should take it from the current text style
    bool emptyParagraph = fRuns.empty();
    TextStyle textStyle = paragraphStyle().getTextStyle();
    if (emptyParagraph && !fTextStyles.empty()) {
        textStyle = fTextStyles.back().fStyle;
    }

    auto typefaces = fontCollection()->findTypefaces(
      textStyle.getFontFamilies(), textStyle.getFontStyle(), textStyle.getFontArguments());
    auto typeface = typefaces.empty() ? nullptr : typefaces.front();

    SkFont font(typeface, textStyle.getFontSize());
    fEmptyMetrics = InternalLineMetrics(font, paragraphStyle().getStrutStyle().getForceStrutHeight());

    if (!paragraphStyle().getStrutStyle().getForceStrutHeight() &&
        textStyle.getHeightOverride()) {
        const auto intrinsicHeight = fEmptyMetrics.height();
        const auto strutHeight = textStyle.getHeight() * textStyle.getFontSize();
        // The override comes from textStyle, so its own half-leading flag decides the split;
        // the strut style is applied to empty lines separately below
        if (textStyle.getHalfLeading() ||
            paragraphStyle().getLeadingDistribution() == LeadingDistribution::kEven) {
            fEmptyMetrics.update(
                fEmptyMetrics.ascent(),
                fEmptyMetrics.descent(),
                fEmptyMetrics.leading() + strutHeight - intrinsicHeight);
        } else {
            const auto multiplier = strutHeight / intrinsicHeight;
            fEmptyMetrics.update(
                fEmptyMetrics.ascent() * multiplier,
                fEmptyMetrics.descent() * multiplier,
                fEmptyMetrics.leading() * multiplier);
        }
    }

    if (emptyParagraph) {
        // For an empty text we apply both TextHeightBehaviour flags
        // In case of non-empty paragraph TextHeightBehaviour flags will be applied at the appropriate place
        // We have to do it here because we skip wrapping for an empty text
        auto disableFirstAscent = (paragraphStyle().getTextHeightBehavior() & TextHeightBehavior::kDisableFirstAscent) == TextHeightBehavior::kDisableFirstAscent;
        auto disableLastDescent = (paragraphStyle().getTextHeightBehavior() & TextHeightBehavior::kDisableLastDescent) == TextHeightBehavior::kDisableLastDescent;
        fEmptyMetrics.update(
            disableFirstAscent ? fEmptyMetrics.rawAscent() : fEmptyMetrics.ascent(),
            disableLastDescent ? fEmptyMetrics.rawDescent() : fEmptyMetrics.descent(),
            fEmptyMetrics.leading());
    }

    if (fParagraphStyle.getStrutStyle().getStrutEnabled()) {
        fStrutMetrics.updateLineMetrics(fEmptyMetrics);
    }
}

SkString ParagraphImpl::getEllipsis() const {

    auto ellipsis8 = fParagraphStyle.getEllipsis();
    auto ellipsis16 = fParagraphStyle.getEllipsisUtf16();
    if (!ellipsis8.isEmpty()) {
        return ellipsis8;
    } else {
        return SkUnicode::convertUtf16ToUtf8(fParagraphStyle.getEllipsisUtf16());
    }
}

void ParagraphImpl::updateFontSize(size_t from, size_t to, SkScalar fontSize) {

    if (this->isVertical() && (!SkIsFinite(fontSize) || fontSize <= 0)) {
        throw std::invalid_argument("vertical-rl requires a finite positive font size");
    }

  SkASSERT(from == 0 && to == fText.size());
    if (this->isVertical()) {
        this->invalidateVerticalLayout();
    }
  auto defaultStyle = fParagraphStyle.getTextStyle();
  defaultStyle.setFontSize(fontSize);
  fParagraphStyle.setTextStyle(defaultStyle);

  for (auto& textStyle : fTextStyles) {
    textStyle.fStyle.setFontSize(fontSize);
  }

  fState = std::min(fState, kIndexed);
  // An empty paragraph must reshape too: its height comes from the font size
  fEmptyLaidOut = false;
  fOldWidth = 0;
  fOldHeight = 0;
}

void ParagraphImpl::updateTextAlign(TextAlign textAlign) {
    if (this->isVertical()) {
        if (textAlign != TextAlign::kStart && textAlign != TextAlign::kEnd &&
            textAlign != TextAlign::kCenter && textAlign != TextAlign::kJustify) {
            throw std::invalid_argument(
                    "vertical-rl supports only Start, End, Center, and Justify alignment");
        }
        fParagraphStyle.setTextAlign(textAlign);
        fLines.clear();
        fVerticalColumns.clear();
        fVerticalDecorations.clear();
        fVerticalBackgrounds.clear();
        fLayoutMetrics = ParagraphLayoutMetrics{};
        fExceededMaxLines = false;
        fOldInlineExtent = 0;
        if (fState >= kLineBroken) {
            fState = kShaped;
        }
        return;
    }
    fParagraphStyle.setTextAlign(textAlign);

    if (fState >= kLineBroken) {
        fState = hasRuby() ? kShaped : kLineBroken;
        // Relayout at the same width only reformats the lines: drop the blobs built at the
        // old offsets so the next paint rebuilds them
        this->resetLinePaints();
    }
}

void ParagraphImpl::updateForegroundPaint(size_t from, size_t to, SkPaint paint) {
    SkASSERT(from == 0 && to == fText.size());
    auto defaultStyle = fParagraphStyle.getTextStyle();
    defaultStyle.setForegroundColor(paint);
    fParagraphStyle.setTextStyle(defaultStyle);

    for (auto& textStyle : fTextStyles) {
        textStyle.fStyle.setForegroundColor(paint);
    }
    if (!this->isVertical()) {
        for (auto& span : fRubySpans) {
            if (!span.input.style.textStyle.has_value() && span.input.runs.empty()) {
                span.annotation->updateForegroundPaint(0, span.input.text.size(), paint);
            }
        }
    }
    if (this->isVertical()) {
        for (auto& span : fVerticalTateChuYoko) {
            if (span.styleIsDefault) {
                span.content->updateForegroundPaint(0, span.range.width(), paint);
            }
        }
        for (auto& span : fVerticalRuby) {
            if (!span.input.style.textStyle.has_value() && span.input.runs.empty()) {
                span.annotation->updateForegroundPaint(0, span.input.text.size(), paint);
            }
        }
    }
    this->resetLinePaints();
}

void ParagraphImpl::updateBackgroundPaint(size_t from, size_t to, SkPaint paint) {
    if (this->isVertical()) {
        this->invalidateVerticalLayout();
    }
    SkASSERT(from == 0 && to == fText.size());
    auto defaultStyle = fParagraphStyle.getTextStyle();
    defaultStyle.setBackgroundColor(paint);
    fParagraphStyle.setTextStyle(defaultStyle);

    for (auto& textStyle : fTextStyles) {
        textStyle.fStyle.setBackgroundColor(paint);
    }
    this->resetLinePaints();
}

void ParagraphImpl::resetLinePaints() {
    for (auto& line : fLines) {
        line.resetPaint();
    }
    fTextBlobsReady.store(false, std::memory_order_relaxed);
}

TArray<TextIndex> ParagraphImpl::countSurroundingGraphemes(TextRange textRange) const {
    textRange = textRange.intersection({0, fText.size()});
    TArray<TextIndex> graphemes;
    if ((fCodeUnitProperties[textRange.start] & SkUnicode::CodeUnitFlags::kGraphemeStart) == 0) {
        // Count the previous partial grapheme
        graphemes.emplace_back(textRange.start);
    }
    for (auto index = textRange.start; index < textRange.end; ++index) {
        if ((fCodeUnitProperties[index] & SkUnicode::CodeUnitFlags::kGraphemeStart) != 0) {
            graphemes.emplace_back(index);
        }
    }
    return graphemes;
}

TextIndex ParagraphImpl::findPreviousGraphemeBoundary(TextIndex utf8) const {
    while (utf8 > 0 &&
          (fCodeUnitProperties[utf8] & SkUnicode::CodeUnitFlags::kGraphemeStart) == 0) {
        --utf8;
    }
    return utf8;
}

TextIndex ParagraphImpl::findNextGraphemeBoundary(TextIndex utf8) const {
    while (utf8 < fText.size() &&
          (fCodeUnitProperties[utf8] & SkUnicode::CodeUnitFlags::kGraphemeStart) == 0) {
        ++utf8;
    }
    return utf8;
}

TextIndex ParagraphImpl::findNextGlyphClusterBoundary(TextIndex utf8) const {
    while (utf8 < fText.size() &&
          (fCodeUnitProperties[utf8] & SkUnicode::CodeUnitFlags::kGlyphClusterStart) == 0) {
        ++utf8;
    }
    return utf8;
}

TextIndex ParagraphImpl::findPreviousGlyphClusterBoundary(TextIndex utf8) const {
    while (utf8 > 0 &&
          (fCodeUnitProperties[utf8] & SkUnicode::CodeUnitFlags::kGlyphClusterStart) == 0) {
        --utf8;
    }
    return utf8;
}

void ParagraphImpl::ensureUTF16Mapping() const {
    fillUTF16MappingOnce([&] {
        SkUnicode::extractUtfConversionMapping(
                this->text(),
                [&](size_t index) { fUTF8IndexForUTF16Index.emplace_back(index); },
                [&](size_t index) { fUTF16IndexForUTF8Index.emplace_back(index); });
    });
}

void ParagraphImpl::visit(const Visitor& visitor) {
    if (this->isVertical()) {
        throw std::logic_error("the legacy visit() API has horizontal-only semantics; use extendedVisit()");
    }
    this->ensureTextBlobs();
    int lineNumber = 0;
    for (auto& line : fLines) {
        for (auto& rec : line.fTextBlobCache) {
            if (rec.fBlob == nullptr) {
                continue;
            }
            SkTextBlob::Iter iter(*rec.fBlob);
            SkTextBlob::Iter::ExperimentalRun run;

            STArray<128, uint32_t> clusterStorage;
            const Run* R = rec.fVisitor_Run;
            const uint32_t* clusterPtr = R->clusterIndexes().data();

            if (R->fClusterStart > 0) {
                int count = R->clusterIndexes().size();
                clusterStorage.reset(count);
                for (int i = 0; i < count; ++i) {
                    clusterStorage[i] = R->globalClusterIndex(i);
                }
                clusterPtr = &clusterStorage[0];
            }
            clusterPtr += rec.fVisitor_Pos;

            while (iter.experimentalNext(&run)) {
                const Paragraph::VisitorInfo info = {
                    run.font,
                    rec.fOffset,
                    rec.fClipRect.fRight,
                    run.count,
                    run.glyphs,
                    run.positions,
                    clusterPtr,
                    0,  // flags
                };
                visitor(lineNumber, &info);
                clusterPtr += run.count;
            }
        }
        for (const auto& placement : rubyPlacements(line)) {
            placement.span->annotation->visit([&](int, const VisitorInfo* info) {
                if (!info) return;
                auto mapped = *info;
                std::vector<uint32_t> starts(info->count + 1, placement.span->input.baseRange.start);
                starts.back() = placement.span->input.baseRange.end;
                mapped.origin += placement.origin;
                mapped.utf8Starts = starts.data();
                mapped.flags |= kRubyAnnotation_VisitorFlag;
                visitor(lineNumber, &mapped);
            });
        }
        visitor(lineNumber, nullptr);   // signal end of line
        lineNumber += 1;
    }
}

int ParagraphImpl::getLineNumberAt(TextIndex codeUnitIndex) const {
    if (codeUnitIndex >= fText.size() || fLines.empty()) {
        return -1;
    }
    // Reject empty layouts (e.g. no fonts) and tails truncated by maxLines
    if (fLines.back().textWithNewlines().end <= codeUnitIndex) {
        return -1;
    }
    // Unshaped gaps left by OneLineShaper::finish remain EMPTY_INDEX, including
    // a leading gap before the first line and gaps inside a line's span
    SkASSERT(codeUnitIndex < SkToSizeT(fClustersIndexFromCodeUnit.size()));
    if (fClustersIndexFromCodeUnit[codeUnitIndex] == EMPTY_INDEX) {
        return -1;
    }
    if (codeUnitIndex < fLines.front().textWithNewlines().start) {
        return -1;
    }
    size_t startLine = 0;
    size_t endLine = SkToSizeT(fLines.size() - 1);

    size_t foundLine = startLine;
    bool matched = false;
    while (endLine >= startLine) {
        const size_t midLine = (endLine + startLine) / 2;
        const TextRange midLineRange = fLines[SkToInt(midLine)].textWithNewlines();
        if (codeUnitIndex < midLineRange.start) {
            if (midLine == 0) {
                return -1;
            }
            endLine = midLine - 1;
        } else if (midLineRange.end <= codeUnitIndex) {
            startLine = midLine + 1;
        } else {
            foundLine = midLine;
            matched = true;
            break;
        }
    }
    if (!matched || fLines[SkToInt(foundLine)].isCodeUnitElided(codeUnitIndex)) {
        return -1;
    }
    return SkToInt(foundLine);
}

int ParagraphImpl::getLineNumberAtUTF16Offset(size_t codeUnitIndex) {
    this->ensureUTF16Mapping();
    if (codeUnitIndex >= SkToSizeT(fUTF8IndexForUTF16Index.size())) {
        return -1;
    }
    const TextIndex utf8 = fUTF8IndexForUTF16Index[codeUnitIndex];
    return getLineNumberAt(utf8);
}

bool ParagraphImpl::getLineMetricsAt(int lineNumber, LineMetrics* lineMetrics) const {
    if (this->isVertical()) {
        throw std::logic_error("vertical-rl does not support LineMetrics; use getLayoutMetrics().columns");
    }
    if (lineNumber < 0 || lineNumber >= fLines.size()) {
        return false;
    }
    auto& line = fLines[lineNumber];
    if (lineMetrics) {
        *lineMetrics = line.getMetrics();
    }
    return true;
}

TextRange ParagraphImpl::getActualTextRange(int lineNumber, bool includeSpaces) const {
    if (lineNumber < 0 || lineNumber >= fLines.size()) {
        return EMPTY_TEXT;
    }
    auto& line = fLines[lineNumber];
    return includeSpaces ? line.text() : line.trimmedText();
}

bool ParagraphImpl::getGlyphClusterAt(TextIndex codeUnitIndex, GlyphClusterInfo* glyphInfo) {
    if (this->isVertical()) {
        return this->getVerticalGlyphClusterAt(codeUnitIndex, glyphInfo);
    }
    const int lineNumber = getLineNumberAt(codeUnitIndex);
    if (lineNumber == -1) {
        return false;
    }
    auto& line = fLines[lineNumber];
    for (auto c = line.clustersWithSpaces().start; c < line.clustersWithSpaces().end; ++c) {
        auto& cluster = fClusters[c];
        if (cluster.contains(codeUnitIndex)) {
            std::vector<TextBox> boxes;
            line.getRectsForRange(cluster.textRange(),
                                    RectHeightStyle::kTight,
                                    RectWidthStyle::kTight,
                                    boxes);
            if (!boxes.empty()) {
                if (glyphInfo) {
                    *glyphInfo = {boxes[0].rect, cluster.textRange(), boxes[0].direction};
                }
                return true;
            }
        }
    }
    return false;
}

bool ParagraphImpl::getClosestGlyphClusterAt(SkScalar dx, SkScalar dy, GlyphClusterInfo* glyphInfo) {
    if (this->isVertical()) {
        return this->getVerticalClosestGlyphClusterAt(dx, dy, glyphInfo);
    }
    const PositionWithAffinity res = this->getGlyphPositionAtCoordinate(dx, dy);
    SkASSERT(res.position != 0 || res.affinity != Affinity::kUpstream);
    const size_t utf16Offset = res.position + (res.affinity == Affinity::kDownstream ? 0 : -1);
    this->ensureUTF16Mapping();
    SkASSERT(utf16Offset < SkToSizeT(fUTF8IndexForUTF16Index.size()));
    return this->getGlyphClusterAt(fUTF8IndexForUTF16Index[utf16Offset], glyphInfo);
}

bool ParagraphImpl::getGlyphInfoAtUTF16Offset(size_t codeUnitIndex, GlyphInfo* glyphInfo) {
    if (this->isVertical()) {
        return this->getVerticalGlyphInfoAtUTF16Offset(codeUnitIndex, glyphInfo);
    }
    this->ensureUTF16Mapping();
    if (codeUnitIndex >= SkToSizeT(fUTF8IndexForUTF16Index.size())) {
        return false;
    }
    const TextIndex utf8 = fUTF8IndexForUTF16Index[codeUnitIndex];
    const int lineNumber = getLineNumberAt(utf8);
    if (lineNumber == -1) {
        return false;
    }
    if (glyphInfo == nullptr) {
        return true;
    }
    const TextLine& line = fLines[lineNumber];
    const TextIndex startIndex = findPreviousGraphemeBoundary(utf8);
    const TextIndex endIndex = findNextGraphemeBoundary(utf8 + 1);
    const ClusterIndex glyphClusterIndex = clusterIndex(utf8);
    const Cluster& glyphCluster = cluster(glyphClusterIndex);

    // `startIndex` and `endIndex` must be on the same line.
    std::vector<TextBox> boxes;
    line.getRectsForRange({startIndex, endIndex}, RectHeightStyle::kTight, RectWidthStyle::kTight, boxes);
    // TODO: currently placeholders with height=0 and width=0 are ignored so boxes
    // can be empty. These placeholders should still be reported for their
    // offset information.
    if (glyphInfo && !boxes.empty()) {
        *glyphInfo = {
            boxes[0].rect,
            { fUTF16IndexForUTF8Index[startIndex], fUTF16IndexForUTF8Index[endIndex] },
            boxes[0].direction,
            glyphCluster.run(this).isEllipsis(),
        };
    }
    return true;
}

bool ParagraphImpl::getClosestUTF16GlyphInfoAt(SkScalar dx, SkScalar dy, GlyphInfo* glyphInfo) {
    if (this->isVertical()) {
        return this->getVerticalClosestUTF16GlyphInfoAt(dx, dy, glyphInfo);
    }
    const PositionWithAffinity res = this->getGlyphPositionAtCoordinate(dx, dy);
    SkASSERT(res.position != 0 || res.affinity != Affinity::kUpstream);
    const size_t utf16Offset = res.position + (res.affinity == Affinity::kDownstream ? 0 : -1);
    return getGlyphInfoAtUTF16Offset(utf16Offset, glyphInfo);
}

SkFont ParagraphImpl::getFontAt(TextIndex codeUnitIndex) const {
    for (auto& run : fRuns) {
        const auto textRange = run.textRange();
        if (textRange.start <= codeUnitIndex && codeUnitIndex < textRange.end) {
            return run.font();
        }
    }
    return SkFont();
}

SkFont ParagraphImpl::getFontAtUTF16Offset(size_t codeUnitIndex) {
    ensureUTF16Mapping();
    if (codeUnitIndex >= SkToSizeT(fUTF8IndexForUTF16Index.size())) {
        return SkFont();
    }
    const TextIndex utf8 = fUTF8IndexForUTF16Index[codeUnitIndex];
    for (auto& run : fRuns) {
        const auto textRange = run.textRange();
        if (textRange.start <= utf8 && utf8 < textRange.end) {
            return run.font();
        }
    }
    return SkFont();
}

std::vector<Paragraph::FontInfo> ParagraphImpl::getFonts() const {
    std::vector<FontInfo> results;
    for (auto& run : fRuns) {
        results.emplace_back(run.font(), run.textRange());
    }
    return results;
}

void ParagraphImpl::extendedVisit(const ExtendedVisitor& visitor) {
    if (this->isVertical()) {
        this->extendedVisitVertical(visitor);
        return;
    }
    int lineNumber = 0;
    for (auto& line : fLines) {
        line.iterateThroughVisualRuns(
            false,
            [&](const Run* run,
                SkScalar runOffsetInLine,
                TextRange textRange,
                SkScalar* runWidthInLine) {
                *runWidthInLine = line.iterateThroughSingleRunByStyles(
                TextLine::TextAdjustment::GlyphCluster,
                run,
                runOffsetInLine,
                textRange,
                StyleType::kNone,
                [&](TextRange textRange,
                    const TextStyle& style,
                    const TextLine::ClipContext& context) {
                    // 0-glyph runs have no glyph or position entries to pass to the visitor
                    if (context.size == 0) {
                        return;
                    }
                    SkScalar correctedBaseline = SkScalarFloorToScalar(
                        line.baseline() + style.getBaselineShift() + 0.5);
                    SkPoint offset =
                        SkPoint::Make(line.offset().fX + context.fTextShift,
                                      line.offset().fY + correctedBaseline);
                    SkRect rect = context.clip.makeOffset(line.offset());
                    AutoSTArray<16, SkRect> glyphBounds;
                    glyphBounds.reset(SkToInt(run->size()));
                    run->font().getBounds(run->glyphs(), glyphBounds, nullptr);
                    STArray<128, uint32_t> clusterStorage;
                    const uint32_t* clusterPtr = run->clusterIndexes().data();
                    if (hasRuby()) {
                        clusterStorage.reset(context.size + 1);
                        for (size_t i = 0; i <= context.size; ++i) {
                            clusterStorage[i] = run->globalClusterIndex(context.pos + i);
                        }
                        clusterPtr = clusterStorage.data();
                    } else if ((run->fClusterStart > 0) && (context.size > 0)) {
                        clusterStorage.reset(context.size);
                        for (size_t i = 0; i < context.size; ++i) {
                            clusterStorage[i] = run->globalClusterIndex(i);
                        }
                        clusterPtr = &clusterStorage[0];
                    }
                    const bool needAdjustedPositions = hasRuby() || !run->offsets().empty();
                    std::vector<SkPoint> adjustedPositions;
                    if (needAdjustedPositions) {
                        adjustedPositions.reserve(context.size);
                        for (size_t index = context.pos; index < context.pos + context.size; ++index) {
                            auto position = run->positions()[index] + run->glyphOffset(index);
                            if (!run->fJustificationShifts.empty()) position.fX += run->fJustificationShifts[index].fX;
                            adjustedPositions.push_back(position);
                        }
                    }
                    const Paragraph::ExtendedVisitorInfo info = {
                        run->font(),
                        offset,
                        SkSize::Make(rect.width(), rect.height()),
                        SkToS16(context.size),
                        &run->glyphs()[context.pos],
                        needAdjustedPositions ? adjustedPositions.data() : &run->fGlyphData->positions()[context.pos],
                        &glyphBounds[context.pos],
                        clusterPtr,
                        0,  // flags
                    };
                    visitor(lineNumber, &info);
                });
            return true;
            });
        for (const auto& placement : rubyPlacements(line)) {
            placement.span->annotation->visit([&](int, const VisitorInfo* info) {
                if (!info) return;
                std::vector<uint32_t> starts(info->count + 1, placement.span->input.baseRange.start);
                starts.back() = placement.span->input.baseRange.end;
                std::vector<SkRect> bounds(info->count);
                info->font.getBounds({info->glyphs, static_cast<size_t>(info->count)}, bounds, nullptr);
                std::vector<SkPoint> positions(info->positions, info->positions + info->count);
                ExtendedVisitorInfo mapped = {info->font, info->origin + placement.origin,
                    SkSize::Make(placement.span->annotationBounds.width(), placement.span->annotationBounds.height()),
                    info->count, info->glyphs,
                    positions.data(), bounds.data(), starts.data(), info->flags | kRubyAnnotation_VisitorFlag};
                visitor(lineNumber, &mapped);
            });
        }
        visitor(lineNumber, nullptr);   // signal end of line
        lineNumber += 1;
    }
}

int ParagraphImpl::getPath(int lineNumber, SkPath* dest) {
    if (this->isVertical()) {
        return this->getVerticalPath(lineNumber, dest);
    }
    if (hasRuby()) {
        SkPathBuilder rubyPath;
        int missing = 0;
        this->extendedVisit([&](int currentLine, const ExtendedVisitorInfo* info) {
            if (currentLine != lineNumber || !info) return;
            for (int index = 0; index < info->count; ++index) {
                auto path = info->font.getPath(info->glyphs[index]);
                if (path) {
                    auto position = info->origin + info->positions[index];
                    rubyPath.addPath(*path, position.x(), position.y());
                } else {
                    ++missing;
                }
            }
        });
        *dest = rubyPath.detach();
        return missing;
    }
    SkPathBuilder builder;
    int notConverted = 0;
    auto& line = fLines[lineNumber];
    line.iterateThroughVisualRuns(
              false,
              [&](const Run* run,
                  SkScalar runOffsetInLine,
                  TextRange textRange,
                  SkScalar* runWidthInLine) {
          *runWidthInLine = line.iterateThroughSingleRunByStyles(
          TextLine::TextAdjustment::GlyphCluster,
          run,
          runOffsetInLine,
          textRange,
          StyleType::kNone,
          [&](TextRange textRange,
              const TextStyle& style,
              const TextLine::ClipContext& context) {
              // 0-glyph runs have no glyph or position entries to convert to paths
              if (context.size == 0) {
                  return;
              }
              const SkFont& font = run->font();
              SkScalar correctedBaseline = SkScalarFloorToScalar(
                line.baseline() + style.getBaselineShift() + 0.5);
              SkPoint offset =
                  SkPoint::Make(line.offset().fX + context.fTextShift,
                                line.offset().fY + correctedBaseline);
              SkRect rect = context.clip.makeOffset(offset);
              struct Rec {
                  SkPathBuilder* fBuilder;
                  SkPoint fOffset;
                  const SkPoint* fPos;
                  int fNotConverted;
              } rec =
                  {&builder, SkPoint::Make(rect.left(), rect.top()), &run->positions()[context.pos], 0};
              font.getPaths({&run->glyphs()[context.pos], context.size},
                    [](const SkPath* path, const SkMatrix& mx, void* ctx) {
                        Rec* rec = reinterpret_cast<Rec*>(ctx);
                        if (path) {
                            SkMatrix total = mx;
                            total.postTranslate(rec->fPos->fX + rec->fOffset.fX,
                                                rec->fPos->fY + rec->fOffset.fY);
                            rec->fBuilder->addPath(*path, total);
                        } else {
                            rec->fNotConverted++;
                        }
                        rec->fPos += 1; // move to the next glyph's position
                    }, &rec);
              notConverted += rec.fNotConverted;
          });
        *dest = builder.detach();
        return true;
    });

    return notConverted;
}

SkPath Paragraph::GetPath(SkTextBlob* textBlob) {
    SkPathBuilder builder;
    SkTextBlobRunIterator iter(textBlob);
    while (!iter.done()) {
        SkFont font = iter.font();
        struct Rec { SkPathBuilder* fBuilder; SkPoint fOffset; const SkPoint* fPos; } rec =
            {&builder, {textBlob->bounds().left(), textBlob->bounds().top()},
             iter.points()};
        font.getPaths({iter.glyphs(), iter.glyphCount()},
            [](const SkPath* src, const SkMatrix& mx, void* ctx) {
                Rec* rec = (Rec*)ctx;
                if (src) {
                    SkMatrix tmp(mx);
                    tmp.postTranslate(rec->fPos->fX - rec->fOffset.fX,
                                      rec->fPos->fY - rec->fOffset.fY);
                    rec->fBuilder->addPath(*src, tmp);
                }
                rec->fPos += 1;
            },
            &rec);
        iter.next();
    }
    return builder.detach();
}

bool ParagraphImpl::containsEmoji(SkTextBlob* textBlob) {
    bool result = false;
    SkTextBlobRunIterator iter(textBlob);
    while (!iter.done() && !result) {
        // Walk through all the text by codepoints
        this->getUnicode()->forEachCodepoint(iter.text(), iter.textSize(),
           [&](SkUnichar unichar, int32_t start, int32_t end, int32_t count) {
                if (this->getUnicode()->isEmoji(unichar)) {
                    result = true;
                }
            });
        iter.next();
    }
    return result;
}

bool ParagraphImpl::containsColorFontOrBitmap(SkTextBlob* textBlob) {
    SkTextBlobRunIterator iter(textBlob);
    bool flag = false;
    while (!iter.done() && !flag) {
        iter.font().getPaths(
            {(const SkGlyphID*) iter.glyphs(), iter.glyphCount()},
            [](const SkPath* path, const SkMatrix& mx, void* ctx) {
                if (path == nullptr) {
                    bool* flag1 = (bool*)ctx;
                    *flag1 = true;
                }
            }, &flag);
        iter.next();
    }
    return flag;
}

}  // namespace textlayout
}  // namespace skia
