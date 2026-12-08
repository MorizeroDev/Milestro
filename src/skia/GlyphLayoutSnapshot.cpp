#include "Milestro/skia/GlyphLayoutSnapshot.h"
#include "Milestro/skia/FontFallbackContext.h"
#include "Milestro/skia/GlyphFontDescriptor.h"
#include "Milestro/skia/GlyphPlacement.h"
#include "Milestro/skia/textlayout/Paragraph.h"
#include "Milestro/skia/unicode/Unicode.h"
#include "include/core/SkBitmap.h"
#include "include/core/SkTypeface.h"
#include "modules/skparagraph/include/ParagraphPainter.h"
#include "modules/skunicode/src/SkUnicode_hardcoded.h"
#include "src/core/SkTextBlobPriv.h"
#include "src/core/SkUTF.h"
#include <cmath>
#include <cstring>
#include <iterator>
#include <limits>
#include <optional>
#include <utility>

namespace milestro::skia {
namespace {

uint32_t FontFlags(const SkFont& font) {
    return uint32_t(font.isForceAutoHinting()) | (uint32_t(font.isEmbeddedBitmaps()) << 1) |
           (uint32_t(font.isSubpixel()) << 2) | (uint32_t(font.isLinearMetrics()) << 3) |
           (uint32_t(font.isEmbolden()) << 4) | (uint32_t(font.isBaselineSnap()) << 5) |
           (uint32_t(font.getEdging()) << 8) | (uint32_t(font.getHinting()) << 16);
}

bool SupportsFont(const SkFont& font) {
    const auto* face = font.getTypeface();
    if (face == nullptr || !std::isfinite(font.getSize()) || font.getSize() < 0 ||
        !std::isfinite(font.getScaleX()) || !std::isfinite(font.getSkewX())) {
        return false;
    }
    return face->getTableSize(SkSetFourByteTag('C', 'O', 'L', 'R')) == 0 &&
           face->getTableSize(SkSetFourByteTag('C', 'B', 'D', 'T')) == 0 &&
           face->getTableSize(SkSetFourByteTag('s', 'b', 'i', 'x')) == 0 &&
           face->getTableSize(SkSetFourByteTag('S', 'V', 'G', ' ')) == 0;
}

bool IsFallbackIgnorable(SkUnichar unichar) {
    return unichar < 0x20 || (unichar >= 0x7f && unichar <= 0x9f) ||
           SkUnicodeHardCodedCharProperties::IsDefaultIgnorable(unichar);
}

SkUnichar PeekEmojiSequenceStart(SkUnicode* unicode, const char* begin, const char* end) {
    if (unicode == nullptr || begin >= end) {
        return -1;
    }

    const char* next = begin;
    const SkUnichar codepoint1 = SkUTF::NextUTF8WithReplacement(&next, end);
    if (!unicode->isEmoji(codepoint1)) {
        return -1;
    }
    if (!unicode->isEmojiComponent(codepoint1)) {
        return codepoint1;
    }
    if (next >= end) {
        return -1;
    }

    const char* last = next;
    const SkUnichar codepoint2 = SkUTF::NextUTF8WithReplacement(&last, end);
    if (unicode->isRegionalIndicator(codepoint1) && unicode->isRegionalIndicator(codepoint2)) {
        return codepoint1;
    }
    if (codepoint2 == 0xFE0F && last < end) {
        const SkUnichar codepoint3 = SkUTF::NextUTF8WithReplacement(&last, end);
        if (codepoint3 == 0x20E3) {
            return codepoint1;
        }
    }
    return -1;
}

bool AllowSystemFallback(const FontFallbackContext* fallback) {
    return fallback != nullptr &&
           fallback->fallbackToSystem &&
           fallback->fontCollection != nullptr &&
           fallback->fontCollection->fontFallbackEnabled();
}

bool CanFallback(const FontFallbackContext* fallback, bool allowSystemFallback) {
    return fallback != nullptr &&
           (fallback->candidateTypefaces.size() > 1 || allowSystemFallback);
}

struct FallbackCodepointResolver {
    const FontFallbackContext* fallback;
    bool allowSystemFallback;
    sk_sp<SkTypeface> primaryTypeface;
    sk_sp<SkTypeface> inlineDiscovered[8];
    size_t inlineDiscoveredCount = 0;
    std::vector<sk_sp<SkTypeface>> overflowDiscovered;
    SkUnicode* unicode = nullptr;
    bool unicodeQueried = false;

    FallbackCodepointResolver(const SkFont& primaryFont,
                              const FontFallbackContext* fallback,
                              bool allowSystemFallback)
        : fallback(fallback),
          allowSystemFallback(allowSystemFallback),
          primaryTypeface(primaryFont.refTypeface()) {
        if (primaryTypeface == nullptr) {
            primaryTypeface = SkTypeface::MakeEmpty();
        }
    }

    void recordDiscovered(const sk_sp<SkTypeface>& face) {
        const SkTypefaceID id = face->uniqueID();
        for (size_t i = 0; i < inlineDiscoveredCount; ++i) {
            if (inlineDiscovered[i]->uniqueID() == id) {
                return;
            }
        }
        for (const auto& item : overflowDiscovered) {
            if (item->uniqueID() == id) {
                return;
            }
        }
        if (inlineDiscoveredCount < std::size(inlineDiscovered)) {
            inlineDiscovered[inlineDiscoveredCount++] = face;
        } else {
            overflowDiscovered.push_back(face);
        }
    }

    bool resolveMissing(SkUnichar unichar,
                        const char* codepointStart,
                        const char* textEnd,
                        sk_sp<SkTypeface>& outTypeface,
                        SkGlyphID& outGlyph) {
        for (size_t i = 1; i < fallback->candidateTypefaces.size(); ++i) {
            const auto& candidate = fallback->candidateTypefaces[i];
            if (candidate != nullptr) {
                const SkGlyphID glyph = candidate->unicharToGlyph(unichar);
                if (glyph != 0) {
                    outTypeface = candidate;
                    outGlyph = glyph;
                    return true;
                }
            }
        }

        if (!allowSystemFallback) {
            return false;
        }

        if (!unicodeQueried) {
            unicodeQueried = true;
            if (auto* provider = GetUnicodeProvider()) {
                unicode = provider->unwrap().get();
            }
        }

        const SkUnichar emojiStart = PeekEmojiSequenceStart(unicode, codepointStart, textEnd);
        if (emojiStart != -1) {
            auto emojiFace = fallback->fontCollection->defaultEmojiFallback(
                    emojiStart, fallback->fontStyle, SkString());
            if (emojiFace != nullptr) {
                const SkGlyphID glyph = emojiFace->unicharToGlyph(unichar);
                if (glyph != 0) {
                    recordDiscovered(emojiFace);
                    outTypeface = std::move(emojiFace);
                    outGlyph = glyph;
                    return true;
                }
            }
        }

        for (size_t i = 0; i < inlineDiscoveredCount; ++i) {
            const SkGlyphID glyph = inlineDiscovered[i]->unicharToGlyph(unichar);
            if (glyph != 0) {
                outTypeface = inlineDiscovered[i];
                outGlyph = glyph;
                return true;
            }
        }
        for (const auto& item : overflowDiscovered) {
            const SkGlyphID glyph = item->unicharToGlyph(unichar);
            if (glyph != 0) {
                outTypeface = item;
                outGlyph = glyph;
                return true;
            }
        }

        auto systemFace = fallback->fontCollection->defaultFallback(
                unichar, fallback->resolvedFamilies, fallback->fontStyle, SkString(), std::nullopt);
        if (systemFace != nullptr) {
            const SkGlyphID glyph = systemFace->unicharToGlyph(unichar);
            if (glyph != 0) {
                recordDiscovered(systemFace);
                outTypeface = std::move(systemFace);
                outGlyph = glyph;
                return true;
            }
        }

        return false;
    }
};

class GlyphCapturePainter final : public ::skia::textlayout::ParagraphPainter {
public:
    explicit GlyphCapturePainter(GlyphLayoutSnapshot& target) : target(target) {}
    bool supported = true;

    void drawTextBlob(const sk_sp<SkTextBlob>& blob, SkScalar originX, SkScalar baselineY,
                      const SkPaintOrID& paintValue) override {
        const auto* paint = std::get_if<SkPaint>(&paintValue);
        if (paint == nullptr || paint->getStyle() != SkPaint::kFill_Style ||
            paint->getShader() || paint->getColorFilter() || paint->getMaskFilter() ||
            paint->getImageFilter() || paint->getPathEffect() ||
            paint->asBlendMode() != SkBlendMode::kSrcOver) {
            supported = false;
            return;
        }
        if (!blob) {
            return;
        }
        for (SkTextBlobRunIterator iterator(blob.get()); !iterator.done(); iterator.next()) {
            GlyphLayoutSnapshot::Run run;
            run.font = iterator.font();
            run.color = paint->getColor();
            run.glyphs.assign(iterator.glyphs(), iterator.glyphs() + iterator.glyphCount());
            run.positions.resize(run.glyphs.size());
            const SkPoint origin = iterator.offset() + SkPoint::Make(originX, baselineY) + translation;
            switch (iterator.positioning()) {
                case SkTextBlobRunIterator::kDefault_Positioning:
                    run.font.getPos(run.glyphs, run.positions, origin);
                    break;
                case SkTextBlobRunIterator::kHorizontal_Positioning:
                    for (size_t index = 0; index < run.positions.size(); ++index) {
                        run.positions[index] = origin + SkPoint::Make(iterator.pos()[index], 0);
                    }
                    break;
                case SkTextBlobRunIterator::kFull_Positioning:
                    for (size_t index = 0; index < run.positions.size(); ++index) {
                        run.positions[index] = origin + iterator.points()[index];
                    }
                    break;
                default:
                    supported = false;
                    return;
            }
            target.appendRun(std::move(run));
        }
    }
    void drawTextShadow(const sk_sp<SkTextBlob>&, SkScalar, SkScalar, SkColor, SkScalar) override { supported = false; }
    void drawRect(const SkRect&, const SkPaintOrID&) override { supported = false; }
    void drawFilledRect(const SkRect&, const DecorationStyle&) override { supported = false; }
    void drawPath(const SkPath&, const DecorationStyle&) override { supported = false; }
    void drawLine(SkScalar, SkScalar, SkScalar, SkScalar, const DecorationStyle&) override { supported = false; }
    void clipRect(const SkRect&) override { supported = false; }
    void translate(SkScalar offsetX, SkScalar offsetY) override { translation += SkPoint::Make(offsetX, offsetY); }
    void scale(SkScalar, SkScalar) override { supported = false; }
    void rotate(SkScalar) override { supported = false; }
    void save() override { translations.push_back(translation); }
    void restore() override {
        if (translations.empty()) { supported = false; return; }
        translation = translations.back();
        translations.pop_back();
    }
private:
    GlyphLayoutSnapshot& target;
    SkPoint translation = {0, 0};
    std::vector<SkPoint> translations;
};

}

void GlyphLayoutSnapshot::recycleRunsToSingle(const SkFont& font, SkColor color) {
    while (runs.size() > 1) {
        auto& tail = runs.back();
        tail.glyphs.clear();
        tail.positions.clear();
        tail.bounds.clear();
        spareRuns.push_back(std::move(tail));
        runs.pop_back();
    }
    if (runs.empty()) {
        if (!spareRuns.empty()) {
            runs.push_back(std::move(spareRuns.back()));
            spareRuns.pop_back();
        } else {
            runs.emplace_back();
        }
    }
    auto& firstRun = runs.front();
    firstRun.font = font;
    firstRun.color = color;
    firstRun.glyphs.clear();
    firstRun.positions.clear();
    firstRun.bounds.clear();
}

void GlyphLayoutSnapshot::recycleAllRuns() {
    while (!runs.empty()) {
        auto& tail = runs.back();
        tail.glyphs.clear();
        tail.positions.clear();
        tail.bounds.clear();
        spareRuns.push_back(std::move(tail));
        runs.pop_back();
    }
}

void GlyphLayoutSnapshot::updateSimpleText(const SkFont& font, const char* text, size_t size, SkColor color) {
    updateSimpleText(font, nullptr, text, size, color);
}

void GlyphLayoutSnapshot::updateSimpleText(const SkFont& font,
                                           const FontFallbackContext* fallback,
                                           const char* text,
                                           size_t size,
                                           SkColor color) {
    inkBounds.setEmpty();
    advance = 0;
    recycleRunsToSingle(font, color);
    auto& firstRun = runs.front();
    const int count = (text == nullptr || size == 0) ? 0 : font.countText(text, size, SkTextEncoding::kUTF8);
    if (count <= 0) { return; }
    firstRun.glyphs.resize(count);
    firstRun.bounds.resize(count);
    firstRun.positions.resize(count);
    font.textToGlyphs(text, size, SkTextEncoding::kUTF8, firstRun.glyphs);

    const bool allowSystemFallback = AllowSystemFallback(fallback);
    const bool canFallback = CanFallback(fallback, allowSystemFallback);
    bool hasMissingGlyph = false;
    if (canFallback) {
        for (const SkGlyphID glyph : firstRun.glyphs) {
            if (glyph == 0) {
                hasMissingGlyph = true;
                break;
            }
        }
    }

    if (!hasMissingGlyph) {
        simpleAdvances.resize(count);
        font.getWidthsBounds(firstRun.glyphs, simpleAdvances, firstRun.bounds, nullptr);
        for (size_t index = 0; index < firstRun.glyphs.size(); ++index) {
            firstRun.positions[index] = SkPoint::Make(advance, 0);
            inkBounds.join(firstRun.bounds[index].makeOffset(firstRun.positions[index]));
            advance += simpleAdvances[index];
        }
        return;
    }

    std::swap(primaryGlyphScratch, firstRun.glyphs);
    recycleAllRuns();

    FallbackCodepointResolver resolver(font, fallback, allowSystemFallback);

    auto appendGlyphToRuns = [&](const sk_sp<SkTypeface>& typeface, SkGlyphID glyph) {
        const SkTypefaceID targetId = typeface->uniqueID();
        if (runs.empty() || runs.back().font.getTypeface() == nullptr ||
            runs.back().font.getTypeface()->uniqueID() != targetId) {
            SkFont runFont = font;
            if (font.getTypeface() == nullptr || font.getTypeface()->uniqueID() != targetId) {
                runFont.setTypeface(typeface);
            }
            Run nextRun;
            if (!spareRuns.empty()) {
                nextRun = std::move(spareRuns.back());
                spareRuns.pop_back();
            }
            nextRun.font = std::move(runFont);
            nextRun.color = color;
            nextRun.glyphs.clear();
            nextRun.positions.clear();
            nextRun.bounds.clear();
            runs.push_back(std::move(nextRun));
        }
        runs.back().glyphs.push_back(glyph);
    };

    const char* cursor = text;
    const char* const end = text + size;
    size_t codepointIndex = 0;
    while (cursor < end && codepointIndex < primaryGlyphScratch.size()) {
        const char* const codepointStart = cursor;
        const SkUnichar unichar = SkUTF::NextUTF8(&cursor, end);
        if (unichar < 0) {
            break;
        }

        const SkGlyphID primaryGlyph = primaryGlyphScratch[codepointIndex++];
        if (primaryGlyph != 0) {
            appendGlyphToRuns(resolver.primaryTypeface, primaryGlyph);
            continue;
        }

        if (IsFallbackIgnorable(unichar)) {
            continue;
        }

        sk_sp<SkTypeface> matchedTypeface;
        SkGlyphID matchedGlyph = 0;
        if (resolver.resolveMissing(unichar, codepointStart, end, matchedTypeface, matchedGlyph)) {
            appendGlyphToRuns(matchedTypeface, matchedGlyph);
        } else {
            appendGlyphToRuns(resolver.primaryTypeface, 0);
        }
    }

    if (runs.empty()) {
        recycleRunsToSingle(font, color);
        return;
    }

    for (auto& run : runs) {
        const size_t runCount = run.glyphs.size();
        run.bounds.resize(runCount);
        run.positions.resize(runCount);
        simpleAdvances.resize(runCount);
        run.font.getWidthsBounds(run.glyphs, simpleAdvances, run.bounds, nullptr);
        for (size_t index = 0; index < runCount; ++index) {
            run.positions[index] = SkPoint::Make(advance, 0);
            inkBounds.join(run.bounds[index].makeOffset(run.positions[index]));
            advance += simpleAdvances[index];
        }
    }
}

SkScalar GlyphLayoutSnapshot::MeasureSimpleText(const SkFont& font,
                                                const FontFallbackContext* fallback,
                                                const char* text,
                                                size_t size,
                                                SkRect* bounds) {
    if (text == nullptr || size == 0) {
        if (bounds != nullptr) {
            bounds->setEmpty();
        }
        return 0.0f;
    }

    const bool allowSystemFallback = AllowSystemFallback(fallback);
    const bool canFallback = CanFallback(fallback, allowSystemFallback);
    if (!canFallback) {
        return font.measureText(text, size, SkTextEncoding::kUTF8, bounds);
    }

    const int count = font.countText(text, size, SkTextEncoding::kUTF8);
    if (count <= 0) {
        if (bounds != nullptr) {
            bounds->setEmpty();
        }
        return 0.0f;
    }

    constexpr int kStackGlyphCapacity = 128;
    if (count > kStackGlyphCapacity) {
        GlyphLayoutSnapshot snapshot;
        snapshot.updateSimpleText(font, fallback, text, size, SK_ColorWHITE);
        return snapshot.measure(bounds);
    }

    SkGlyphID primaryGlyphs[kStackGlyphCapacity];
    SkScalar widths[kStackGlyphCapacity];
    SkRect glyphBounds[kStackGlyphCapacity];
    const size_t glyphTotal = static_cast<size_t>(count);
    font.textToGlyphs(text, size, SkTextEncoding::kUTF8, {primaryGlyphs, glyphTotal});

    bool hasMissingGlyph = false;
    for (size_t i = 0; i < glyphTotal; ++i) {
        if (primaryGlyphs[i] == 0) {
            hasMissingGlyph = true;
            break;
        }
    }

    if (!hasMissingGlyph) {
        SkScalar totalAdvance = 0;
        if (bounds == nullptr) {
            font.getWidths({primaryGlyphs, glyphTotal}, {widths, glyphTotal});
            for (size_t i = 0; i < glyphTotal; ++i) {
                totalAdvance += widths[i];
            }
            return totalAdvance;
        }
        font.getWidthsBounds({primaryGlyphs, glyphTotal},
                             {widths, glyphTotal},
                             {glyphBounds, glyphTotal},
                             nullptr);
        bounds->setEmpty();
        for (size_t i = 0; i < glyphTotal; ++i) {
            bounds->join(glyphBounds[i].makeOffset(totalAdvance, 0));
            totalAdvance += widths[i];
        }
        return totalAdvance;
    }

    if (bounds != nullptr) {
        bounds->setEmpty();
    }
    SkScalar totalAdvance = 0;
    FallbackCodepointResolver resolver(font, fallback, allowSystemFallback);
    sk_sp<SkTypeface> currentRunFace;
    SkGlyphID runGlyphs[kStackGlyphCapacity];
    size_t runLength = 0;

    auto flushRun = [&]() {
        if (runLength == 0 || currentRunFace == nullptr) {
            return;
        }
        SkFont runFont = font;
        if (font.getTypeface() == nullptr || font.getTypeface()->uniqueID() != currentRunFace->uniqueID()) {
            runFont.setTypeface(currentRunFace);
        }
        if (bounds == nullptr) {
            runFont.getWidths({runGlyphs, runLength}, {widths, runLength});
            for (size_t i = 0; i < runLength; ++i) {
                totalAdvance += widths[i];
            }
        } else {
            runFont.getWidthsBounds({runGlyphs, runLength},
                                    {widths, runLength},
                                    {glyphBounds, runLength},
                                    nullptr);
            for (size_t i = 0; i < runLength; ++i) {
                bounds->join(glyphBounds[i].makeOffset(totalAdvance, 0));
                totalAdvance += widths[i];
            }
        }
        runLength = 0;
    };

    auto appendGlyph = [&](const sk_sp<SkTypeface>& typeface, SkGlyphID glyph) {
        if (currentRunFace == nullptr || currentRunFace->uniqueID() != typeface->uniqueID()) {
            flushRun();
            currentRunFace = typeface;
        }
        runGlyphs[runLength++] = glyph;
    };

    const char* cursor = text;
    const char* const end = text + size;
    size_t codepointIndex = 0;
    while (cursor < end && codepointIndex < glyphTotal) {
        const char* const codepointStart = cursor;
        const SkUnichar unichar = SkUTF::NextUTF8(&cursor, end);
        if (unichar < 0) {
            break;
        }

        const SkGlyphID primaryGlyph = primaryGlyphs[codepointIndex++];
        if (primaryGlyph != 0) {
            appendGlyph(resolver.primaryTypeface, primaryGlyph);
            continue;
        }
        if (IsFallbackIgnorable(unichar)) {
            continue;
        }

        sk_sp<SkTypeface> matchedTypeface;
        SkGlyphID matchedGlyph = 0;
        if (resolver.resolveMissing(unichar, codepointStart, end, matchedTypeface, matchedGlyph)) {
            appendGlyph(matchedTypeface, matchedGlyph);
        } else {
            appendGlyph(resolver.primaryTypeface, 0);
        }
    }

    flushRun();
    return totalAdvance;
}

bool GlyphLayoutSnapshot::copySimpleText(const GlyphLayoutSnapshot& source, const SkFont& font, SkColor color) {
    if (source.runs.size() != 1 || source.runs.front().font != font) { return false; }
    return copyWithColor(source, color);
}

bool GlyphLayoutSnapshot::copyWithColor(const GlyphLayoutSnapshot& source, SkColor color) {
    if (source.runs.empty()) { return false; }
    while (runs.size() > source.runs.size()) {
        auto& tail = runs.back();
        tail.glyphs.clear();
        tail.positions.clear();
        tail.bounds.clear();
        spareRuns.push_back(std::move(tail));
        runs.pop_back();
    }
    while (runs.size() < source.runs.size()) {
        if (!spareRuns.empty()) {
            runs.push_back(std::move(spareRuns.back()));
            spareRuns.pop_back();
        } else {
            runs.emplace_back();
        }
    }
    for (size_t index = 0; index < source.runs.size(); ++index) {
        auto& dst = runs[index];
        const auto& src = source.runs[index];
        dst.font = src.font;
        dst.color = color;
        dst.glyphs = src.glyphs;
        dst.positions = src.positions;
        dst.bounds = src.bounds;
    }
    advance = source.advance;
    inkBounds = source.inkBounds;
    return true;
}

void GlyphLayoutSnapshot::appendRun(Run run) {
    if (run.bounds.empty()) {
        run.bounds.resize(run.glyphs.size());
        run.font.getBounds(run.glyphs, run.bounds, nullptr);
    }
    for (size_t index = 0; index < run.glyphs.size(); ++index) {
        inkBounds.join(run.bounds[index].makeOffset(run.positions[index]));
    }
    runs.push_back(std::move(run));
}

void GlyphLayoutSnapshot::paint(SkCanvas* canvas, SkScalar originX, SkScalar baselineY) const {
    if (!canvas) { return; }
    for (const auto& run : runs) {
        SkPaint paint;
        paint.setColor(run.color);
        canvas->drawGlyphs(run.glyphs, run.positions, SkPoint::Make(originX, baselineY), run.font, paint);
    }
}

SkScalar GlyphLayoutSnapshot::measure(SkRect* bounds) const {
    if (bounds) { *bounds = inkBounds; }
    return advance;
}

bool GlyphLayoutSnapshot::supportsAtlas() const {
    for (const auto& run : runs) {
        if (!SupportsFont(run.font)) { return false; }
        for (const auto& point : run.positions) {
            if (!std::isfinite(point.x()) || !std::isfinite(point.y())) { return false; }
        }
        for (const auto& bounds : run.bounds) {
            if (!bounds.isFinite()) { return false; }
        }
    }
    return true;
}

size_t GlyphLayoutSnapshot::glyphCount() const {
    size_t count = 0;
    for (const auto& run : runs) { count += run.glyphs.size(); }
    return count;
}

bool GlyphLayoutSnapshot::copyGlyphs(void* destination, size_t capacityBytes) const {
    const size_t count = glyphCount();
    if (count > capacityBytes / sizeof(GlyphLayoutDescriptor) || (count > 0 && !destination)) { return false; }
    auto* output = static_cast<uint8_t*>(destination);
    for (const auto& run : runs) {
        for (size_t index = 0; index < run.glyphs.size(); ++index) {
            const auto& bounds = run.bounds[index];
            const auto& position = run.positions[index];
            const GlyphLayoutDescriptor descriptor = {
                run.font.getTypeface()->uniqueID(), run.glyphs[index], FontFlags(run.font), run.color,
                run.font.getSize(), run.font.getScaleX(), run.font.getSkewX(), position.x(), position.y(),
                bounds.left(), bounds.top(), bounds.right(), bounds.bottom()};
            std::memcpy(output, &descriptor, sizeof(descriptor));
            output += sizeof(descriptor);
        }
    }
    return true;
}

bool GlyphLayoutSnapshot::copySimpleGlyphs(void* fontDestination, void* glyphDestination,
                                         size_t capacityBytes, size_t& count) const {
    count = 0;
    if (runs.size() != 1 || !fontDestination || !supportsAtlas()) { return false; }
    const auto& run = runs.front();
    count = run.glyphs.size();
    const GlyphFontDescriptor descriptor = {run.font.getTypeface()->uniqueID(), FontFlags(run.font),
        run.color, run.font.getSize(), run.font.getScaleX(), run.font.getSkewX()};
    std::memcpy(fontDestination, &descriptor, sizeof(descriptor));
    if (count > capacityBytes / sizeof(GlyphPlacement) || (count > 0 && !glyphDestination)) { return false; }
    auto* output = static_cast<uint8_t*>(glyphDestination);
    for (size_t index = 0; index < count; ++index) {
        const GlyphPlacement placement = {run.glyphs[index], run.positions[index].x(), run.positions[index].y()};
        std::memcpy(output, &placement, sizeof(placement));
        output += sizeof(placement);
    }
    return true;
}

const GlyphLayoutSnapshot::Run* GlyphLayoutSnapshot::findGlyph(size_t& index) const {
    for (const auto& run : runs) {
        if (index < run.glyphs.size()) { return &run; }
        index -= run.glyphs.size();
    }
    return nullptr;
}

bool GlyphLayoutSnapshot::rasterBounds(size_t index, float scale, float phaseX, float phaseY,
                                      SkIRect& bounds) const {
    const auto* run = findGlyph(index);
    if (!run || !std::isfinite(scale) || scale <= 0 || !SupportsFont(run->font) ||
        !std::isfinite(phaseX) || !std::isfinite(phaseY) ||
        phaseX < 0 || phaseX >= 1 || phaseY < 0 || phaseY >= 1 ||
        std::floor(phaseX * 4) != phaseX * 4 || std::floor(phaseY * 4) != phaseY * 4) {
        return false;
    }
    SkFont font = run->font;
    font.setSize(font.getSize() * scale);
    font.setEdging(SkFont::Edging::kAntiAlias);
    if (!std::isfinite(font.getSize())) { return false; }
    SkRect rect = font.getBounds(run->glyphs[index], nullptr);
    if (!rect.isFinite() || rect.width() > 16382 || rect.height() > 16382 ||
        std::abs(rect.left()) > 1000000 || std::abs(rect.top()) > 1000000) { return false; }
    if (rect.isEmpty()) { bounds.setEmpty(); return true; }
    rect.offset(phaseX, phaseY);
    rect.outset(1, 1);
    rect.roundOut(&bounds);
    return true;
}

bool GlyphLayoutSnapshot::rasterize(size_t index, float scale, float phaseX, float phaseY,
                                   uint8_t* pixels, size_t capacity) const {
    SkIRect bounds;
    if (!rasterBounds(index, scale, phaseX, phaseY, bounds)) { return false; }
    const size_t required = size_t(bounds.width()) * size_t(bounds.height());
    if (required == 0) { return true; }
    if (!pixels || capacity < required) { return false; }
    const auto* run = findGlyph(index);
    SkFont font = run->font;
    font.setEdging(SkFont::Edging::kAntiAlias);
    SkBitmap bitmap;
    if (!bitmap.installPixels(SkImageInfo::MakeA8(bounds.width(), bounds.height()), pixels, bounds.width())) { return false; }
    bitmap.eraseColor(SK_ColorTRANSPARENT);
    SkCanvas canvas(bitmap);
    canvas.translate(-bounds.left(), -bounds.top());
    canvas.scale(scale, scale);
    SkPaint paint;
    paint.setColor(SK_ColorWHITE);
    const SkPoint position = SkPoint::Make(phaseX / scale, phaseY / scale);
    canvas.drawGlyphs({&run->glyphs[index], 1}, {&position, 1}, SkPoint::Make(0, 0), font, paint);
    return true;
}

std::unique_ptr<GlyphLayoutSnapshot> GlyphLayoutSnapshot::FromParagraph(textlayout::Paragraph& paragraph) {
    if (paragraph.isVertical() || !paragraph.unwrap()->getRectsForPlaceholders().empty()) { return nullptr; }
    auto snapshot = std::make_unique<GlyphLayoutSnapshot>();
    GlyphCapturePainter painter(*snapshot);
    paragraph.unwrap()->paint(&painter, 0, 0);
    return painter.supported && snapshot->supportsAtlas() ? std::move(snapshot) : nullptr;
}

}
