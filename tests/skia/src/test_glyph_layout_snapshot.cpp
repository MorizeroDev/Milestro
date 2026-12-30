#include "Milestro/game/milestro_game_interface.h"
#include "Milestro/skia/FontRegistry.h"
#include "Milestro/skia/GlyphLayoutSnapshot.h"
#include "Milestro/skia/ReusableTextDrawSnapshot.h"
#include "Milestro/skia/TextDrawSnapshot.h"
#include "Milestro/skia/textlayout/FontCollection.h"
#include "Milestro/skia/textlayout/Paragraph.h"
#include "Milestro/skia/textlayout/ParagraphBuilder.h"
#include "Milestro/skia/textlayout/ParagraphStyle.h"
#include "Milestro/skia/textlayout/TextStyle.h"
#include "include/core/SkBitmap.h"
#include "include/core/SkImage.h"
#include "include/core/SkTypeface.h"
#include "include/ports/SkFontMgr_empty.h"
#include <gtest/gtest.h>
#include <algorithm>
#include <cmath>
#include <cstring>
#include <limits>

namespace {

namespace textlayout = milestro::skia::textlayout;
using milestro::skia::GlyphLayoutDescriptor;
using milestro::skia::GlyphLayoutSnapshot;

SkFont TestFont() {
    return SkFont(SkFontMgr_New_Custom_Empty()->makeFromFile(MILESTRO_TEST_FONT_PATH), 31.25f);
}

SkBitmap Bitmap() {
    SkBitmap bitmap;
    bitmap.allocN32Pixels(512, 192);
    bitmap.eraseColor(SK_ColorTRANSPARENT);
    return bitmap;
}

void ExpectPixelsEqual(const SkBitmap& expected, const SkBitmap& actual) {
    ASSERT_EQ(expected.computeByteSize(), actual.computeByteSize());
    EXPECT_EQ(std::memcmp(expected.getPixels(), actual.getPixels(), expected.computeByteSize()), 0);
}

std::vector<GlyphLayoutDescriptor> Descriptors(const GlyphLayoutSnapshot& snapshot) {
    std::vector<GlyphLayoutDescriptor> descriptors(snapshot.glyphCount());
    EXPECT_TRUE(snapshot.copyGlyphs(descriptors.data(), descriptors.size() * sizeof(GlyphLayoutDescriptor)));
    return descriptors;
}

void ExpectAtlasCompositionMatchesPaint(const GlyphLayoutSnapshot& snapshot, float scale,
                                       SkPoint origin) {
    SkBitmap expected;
    SkBitmap actual;
    ASSERT_TRUE(expected.tryAllocPixels(SkImageInfo::MakeA8(512, 192)));
    ASSERT_TRUE(actual.tryAllocPixels(SkImageInfo::MakeA8(512, 192)));
    expected.eraseColor(SK_ColorTRANSPARENT);
    actual.eraseColor(SK_ColorTRANSPARENT);
    SkCanvas expectedCanvas(expected);
    expectedCanvas.scale(scale, scale);
    snapshot.paint(&expectedCanvas, origin.x(), origin.y());
    SkCanvas actualCanvas(actual);
    const auto descriptors = Descriptors(snapshot);
    for (size_t index = 0; index < descriptors.size(); ++index) {
        const auto& descriptor = descriptors[index];
        const bool subpixel = (descriptor.fontFlags & 4) != 0;
        const bool baselineSnap = (descriptor.fontFlags & 32) != 0;
        const float samplesX = subpixel ? 4.0f : 1.0f;
        const float samplesY = subpixel && !baselineSnap ? 4.0f : 1.0f;
        const float roundedX = std::floor((origin.x() + descriptor.x) * scale * samplesX + 0.5f) / samplesX;
        const float roundedY = std::floor((origin.y() + descriptor.y) * scale * samplesY + 0.5f) / samplesY;
        const float anchorX = std::floor(roundedX);
        const float anchorY = std::floor(roundedY);
        const float phaseX = roundedX - anchorX;
        const float phaseY = roundedY - anchorY;
        SkIRect bounds;
        ASSERT_TRUE(snapshot.rasterBounds(index, scale, phaseX, phaseY, bounds));
        if (bounds.isEmpty()) continue;
        std::vector<uint8_t> pixels(size_t(bounds.width()) * size_t(bounds.height()));
        ASSERT_TRUE(snapshot.rasterize(index, scale, phaseX, phaseY, pixels.data(), pixels.size()));
        SkBitmap glyph;
        ASSERT_TRUE(glyph.installPixels(SkImageInfo::MakeA8(bounds.width(), bounds.height()),
                                       pixels.data(), bounds.width()));
        SkPaint paint;
        paint.setColor(SK_ColorWHITE);
        actualCanvas.drawImage(SkImages::RasterFromBitmap(glyph), anchorX + bounds.left(),
                               anchorY + bounds.top(), SkSamplingOptions(), &paint);
    }
    int differentPixels = 0;
    int maximumDifference = 0;
    SkIPoint largestDifference = SkIPoint::Make(0, 0);
    for (int row = 0; row < expected.height(); ++row) {
        for (int column = 0; column < expected.width(); ++column) {
            const int difference = std::abs(int(*expected.getAddr8(column, row)) - int(*actual.getAddr8(column, row)));
            if (difference > 0) ++differentPixels;
            if (difference > maximumDifference) {
                maximumDifference = difference;
                largestDifference = SkIPoint::Make(column, row);
            }
        }
    }
    EXPECT_EQ(differentPixels, 0) << "maximumDifference=" << maximumDifference
        << " at=" << largestDifference.x() << "," << largestDifference.y()
        << " expected=" << int(*expected.getAddr8(largestDifference.x(), largestDifference.y()))
        << " actual=" << int(*actual.getAddr8(largestDifference.x(), largestDifference.y()));
}

std::unique_ptr<textlayout::Paragraph> MakeParagraph(bool decorated = false, bool vertical = false,
                                                   bool whiteForeground = false) {
    textlayout::TextStyle style;
    style.setFontFamilies({SkString("Source Han Sans VF")});
    style.setFontSize(28);
    style.setColor(whiteForeground ? SK_ColorWHITE : SK_ColorRED);
    if (decorated) { style.setDecoration(::skia::textlayout::TextDecoration::kUnderline); }
    textlayout::ParagraphStyle paragraphStyle;
    paragraphStyle.setTextStyle(&style);
    if (vertical) { paragraphStyle.setWritingMode(::skia::textlayout::WritingMode::kVerticalRl); }
    textlayout::ParagraphBuilder builder(&paragraphStyle);
    builder.pushStyle(&style);
    const std::string first = "12 fi \xE5\xA4\xA9\n";
    builder.addText(first.data(), first.size());
    style.setColor(whiteForeground ? SK_ColorWHITE : SK_ColorBLUE);
    style.setFontSize(34);
    builder.pushStyle(&style);
    const std::string second = "345\xE5\x9C\xB0";
    builder.addText(second.data(), second.size());
    auto paragraph = std::unique_ptr<textlayout::Paragraph>(builder.build());
    paragraph->layout(220);
    return paragraph;
}

class GlyphLayoutSnapshotTest : public testing::Test {
protected:
    void SetUp() override {
        ASSERT_NE(milestro::skia::GetFontRegistry()->RegisterFontFromFile(MILESTRO_TEST_FONT_PATH),
                  milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed);
        textlayout::GetFontCollection()->clearCaches();
    }
};

TEST_F(GlyphLayoutSnapshotTest, ReusableMeasureAndPaintMatchSimpleTextIncludingWhitespace) {
    auto font = TestFont();
    ASSERT_NE(font.getTypeface(), nullptr);
    milestro::skia::Font wrapped(font);
    milestro::skia::ReusableTextDrawSnapshot snapshot(wrapped, 128, SK_ColorGREEN);
    const std::vector<std::string> samples = {"", "   ", "jAf 01239", "Wj", "\xE5\xA4\xA9 12"};
    for (const auto& text : samples) {
        ASSERT_TRUE(snapshot.updateText(text.data(), text.size()));
        SkRect expectedBounds;
        const float expectedAdvance = font.measureText(text.data(), text.size(), SkTextEncoding::kUTF8, &expectedBounds);
        SkRect actualBounds;
        EXPECT_NEAR(snapshot.measureText(&actualBounds), expectedAdvance, 0.001f);
        EXPECT_NEAR(actualBounds.left(), expectedBounds.left(), 0.001f);
        EXPECT_NEAR(actualBounds.top(), expectedBounds.top(), 0.001f);
        EXPECT_NEAR(actualBounds.right(), expectedBounds.right(), 0.001f);
        EXPECT_NEAR(actualBounds.bottom(), expectedBounds.bottom(), 0.001f);
        auto expected = Bitmap();
        auto actual = Bitmap();
        SkCanvas expectedCanvas(expected);
        SkCanvas actualCanvas(actual);
        SkPaint paint;
        paint.setColor(SK_ColorGREEN);
        expectedCanvas.drawSimpleText(text.data(), text.size(), SkTextEncoding::kUTF8, 21.25f, 70.5f, font, paint);
        snapshot.paintText(&actualCanvas, 21.25f, 70.5f);
        ExpectPixelsEqual(expected, actual);
    }
}

TEST_F(GlyphLayoutSnapshotTest, OwnedExportSurvivesSourceChangeAndDestructionAndCopyRecolors) {
    auto font = TestFont();
    milestro::skia::GlyphLayoutSnapshot* owned = nullptr;
    {
        milestro::skia::Font wrapped(font);
        milestro::skia::ReusableTextDrawSnapshot source(wrapped, 32, SK_ColorRED);
        milestro::skia::ReusableTextDrawSnapshot destination(wrapped, 32, SK_ColorBLUE);
        ASSERT_TRUE(source.updateText("123", 3));
        ASSERT_TRUE(destination.copyTextFrom(source));
        const auto descriptors = Descriptors(*destination.glyphLayout());
        ASSERT_EQ(descriptors.size(), 3u);
        EXPECT_EQ(descriptors.front().color, SK_ColorBLUE);
        ASSERT_EQ(MilestroSkiaGlyphLayoutSnapshotCreateFromText(&source, owned), 0);
        ASSERT_NE(owned, nullptr);
        ASSERT_TRUE(source.updateText("9", 1));
    }
    EXPECT_EQ(owned->glyphCount(), 3u);
    EXPECT_EQ(Descriptors(*owned).front().color, SK_ColorRED);
    SkIRect bounds;
    ASSERT_TRUE(owned->rasterBounds(0, 2, 0, 0, bounds));
    std::vector<uint8_t> pixels(size_t(bounds.width()) * size_t(bounds.height()));
    ASSERT_TRUE(owned->rasterize(0, 2, 0, 0, pixels.data(), pixels.size()));
    EXPECT_TRUE(std::any_of(pixels.begin(), pixels.end(), [](uint8_t pixel) { return pixel != 0; }));
    EXPECT_EQ(MilestroSkiaGlyphLayoutSnapshotDestroy(owned), 0);
    EXPECT_EQ(owned, nullptr);
}

TEST_F(GlyphLayoutSnapshotTest, CompactSimpleExportMatchesOwnedLayoutAndRejectsShortBuffers) {
    milestro::skia::Font wrapped(TestFont());
    milestro::skia::ReusableTextDrawSnapshot source(wrapped, 128, SK_ColorWHITE);
    struct FontDescriptor {
        uint32_t typefaceId, flags, color;
        float size, scaleX, skewX;
    } fontData{};
    struct Placement { uint32_t glyphId; float x, y; };
    std::vector<Placement> placements(128);
    for (const std::string text : {"123456789", "9", "", " 12", "\xE5\xA4\xA9"}) {
        ASSERT_TRUE(source.updateText(text.data(), text.size()));
        const auto expected = Descriptors(*source.glyphLayout());
        uint64_t count = 0;
        EXPECT_EQ(MilestroSkiaReusableTextDrawSnapshotCopyGlyphs(&source,
            reinterpret_cast<uint8_t*>(&fontData), reinterpret_cast<uint8_t*>(placements.data()),
            placements.size() * sizeof(Placement), count), 0);
        ASSERT_EQ(count, expected.size());
        for (size_t index = 0; index < expected.size(); ++index) {
            EXPECT_EQ(placements[index].glyphId, expected[index].glyphId);
            EXPECT_EQ(placements[index].x, expected[index].x);
            EXPECT_EQ(placements[index].y, expected[index].y);
            EXPECT_EQ(fontData.typefaceId, expected[index].typefaceId);
            EXPECT_EQ(fontData.flags, expected[index].fontFlags);
            EXPECT_EQ(fontData.color, expected[index].color);
            EXPECT_EQ(fontData.size, expected[index].fontSize);
            EXPECT_EQ(fontData.scaleX, expected[index].fontScaleX);
            EXPECT_EQ(fontData.skewX, expected[index].fontSkewX);
            SkIRect expectedBounds;
            ASSERT_TRUE(source.glyphLayout()->rasterBounds(index, 1.25f, 0.25f, 0, expectedBounds));
            int32_t left, top, width, height;
            ASSERT_EQ(MilestroSkiaReusableTextDrawSnapshotGetRasterBounds(&source, index,
                1.25f, 0.25f, 0, left, top, width, height), 0);
            EXPECT_EQ(SkIRect::MakeXYWH(left, top, width, height), expectedBounds);
            std::vector<uint8_t> expectedPixels(size_t(width) * size_t(height));
            auto actualPixels = expectedPixels;
            ASSERT_TRUE(source.glyphLayout()->rasterize(index, 1.25f, 0.25f, 0,
                expectedPixels.data(), expectedPixels.size()));
            ASSERT_EQ(MilestroSkiaReusableTextDrawSnapshotRasterize(&source, index,
                1.25f, 0.25f, 0, actualPixels.data(), actualPixels.size()), 0);
            EXPECT_EQ(expectedPixels, actualPixels);
        }
        if (!expected.empty()) {
            placements.front().glyphId = 0xffffffff;
            EXPECT_LT(MilestroSkiaReusableTextDrawSnapshotCopyGlyphs(&source,
                reinterpret_cast<uint8_t*>(&fontData), reinterpret_cast<uint8_t*>(placements.data()),
                expected.size() * sizeof(Placement) - 1, count), 0);
            EXPECT_EQ(placements.front().glyphId, 0xffffffff);
        }
    }
    uint64_t count = 99;
    EXPECT_LT(MilestroSkiaReusableTextDrawSnapshotCopyGlyphs(nullptr,
        reinterpret_cast<uint8_t*>(&fontData), nullptr, 0, count), 0);
    EXPECT_EQ(count, 0u);
}

TEST_F(GlyphLayoutSnapshotTest, ParagraphCapturesMultilineRunsAndReplaysPixelsAfterSourceLifetime) {
    auto paragraph = MakeParagraph();
    auto snapshot = GlyphLayoutSnapshot::FromParagraph(*paragraph);
    ASSERT_NE(snapshot, nullptr);
    const auto descriptors = Descriptors(*snapshot);
    ASSERT_FALSE(descriptors.empty());
    EXPECT_TRUE(std::any_of(descriptors.begin(), descriptors.end(), [](const auto& glyph) { return glyph.color == SK_ColorRED; }));
    EXPECT_TRUE(std::any_of(descriptors.begin(), descriptors.end(), [](const auto& glyph) { return glyph.color == SK_ColorBLUE; }));
    EXPECT_GT(descriptors.back().y, descriptors.front().y);
    auto expected = Bitmap();
    SkCanvas expectedCanvas(expected);
    paragraph->paint(&expectedCanvas, 23, 17);
    paragraph.reset();
    auto actual = Bitmap();
    SkCanvas actualCanvas(actual);
    snapshot->paint(&actualCanvas, 23, 17);
    ExpectPixelsEqual(expected, actual);
}

TEST_F(GlyphLayoutSnapshotTest, UnsupportedParagraphIsRejectedAsWholeAndApiReturnsNull) {
    for (const bool vertical : {false, true}) {
        auto paragraph = MakeParagraph(!vertical, vertical);
        EXPECT_EQ(GlyphLayoutSnapshot::FromParagraph(*paragraph), nullptr);
        GlyphLayoutSnapshot* snapshot = nullptr;
        EXPECT_EQ(MilestroSkiaGlyphLayoutSnapshotCreateFromParagraph(paragraph.get(), snapshot), 0);
        EXPECT_EQ(snapshot, nullptr);
    }
}

TEST_F(GlyphLayoutSnapshotTest, ParagraphKeepsActualFallbackFontsAndShapedGlyphPositions) {
    ASSERT_NE(milestro::skia::GetFontRegistry()->RegisterFontFromFile(MILESTRO_TEST_FALLBACK_FONT_PATH),
              milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed);
    textlayout::GetFontCollection()->clearCaches();
    textlayout::TextStyle style;
    style.setFontFamilies({SkString("Liberation Sans"), SkString("Source Han Sans VF")});
    style.setFontSize(28);
    style.setColor(SK_ColorWHITE);
    textlayout::ParagraphStyle paragraphStyle;
    paragraphStyle.setTextStyle(&style);
    textlayout::ParagraphBuilder builder(&paragraphStyle);
    builder.pushStyle(&style);
    const std::string text = "office \xE5\xA4\xA9";
    builder.addText(text.data(), text.size());
    auto paragraph = std::unique_ptr<textlayout::Paragraph>(builder.build());
    paragraph->layout(300);
    auto snapshot = GlyphLayoutSnapshot::FromParagraph(*paragraph);
    ASSERT_NE(snapshot, nullptr);
    const auto descriptors = Descriptors(*snapshot);
    ASSERT_GE(descriptors.size(), 2u);
    EXPECT_TRUE(std::any_of(descriptors.begin(), descriptors.end(), [&](const auto& glyph) {
        return glyph.typefaceId != descriptors.front().typefaceId;
    }));
    size_t glyphIndex = 0;
    paragraph->unwrap()->extendedVisit([&](int, const ::skia::textlayout::Paragraph::ExtendedVisitorInfo* info) {
        if (!info) { return; }
        for (int index = 0; index < info->count; ++index) {
            ASSERT_LT(glyphIndex, descriptors.size());
            const auto& glyph = descriptors[glyphIndex++];
            EXPECT_EQ(glyph.glyphId, info->glyphs[index]);
            EXPECT_EQ(glyph.typefaceId, info->font.getTypeface()->uniqueID());
            EXPECT_NEAR(glyph.x, info->origin.x() + info->positions[index].x(), 0.001f);
            EXPECT_NEAR(glyph.y, info->origin.y() + info->positions[index].y(), 0.001f);
        }
    });
    EXPECT_EQ(glyphIndex, descriptors.size());
}

TEST_F(GlyphLayoutSnapshotTest, RasterAndBulkCopyRejectInvalidIndicesScaleAndCapacity) {
    GlyphLayoutSnapshot snapshot;
    auto font = TestFont();
    snapshot.updateSimpleText(font, "1 ", 2, SK_ColorWHITE);
    SkIRect bounds;
    EXPECT_FALSE(snapshot.rasterBounds(2, 1, 0, 0, bounds));
    EXPECT_FALSE(snapshot.rasterBounds(0, 0, 0, 0, bounds));
    EXPECT_FALSE(snapshot.rasterBounds(0, std::numeric_limits<float>::infinity(), 0, 0, bounds));
    EXPECT_FALSE(snapshot.rasterBounds(0, 1, -0.25f, 0, bounds));
    EXPECT_FALSE(snapshot.rasterBounds(0, 1, 0.1f, 0, bounds));
    EXPECT_FALSE(snapshot.rasterBounds(0, 1, 0, 1, bounds));
    EXPECT_FALSE(snapshot.rasterBounds(0, 1, 0, std::numeric_limits<float>::quiet_NaN(), bounds));
    EXPECT_FALSE(snapshot.copyGlyphs(nullptr, 0));
    ASSERT_TRUE(snapshot.rasterBounds(0, 1.5f, 0, 0, bounds));
    EXPECT_FALSE(snapshot.rasterize(0, 1.5f, 0, 0, nullptr, 0));
    ASSERT_TRUE(snapshot.rasterBounds(1, 1.5f, 0, 0, bounds));
    EXPECT_TRUE(bounds.isEmpty());
    EXPECT_TRUE(snapshot.rasterize(1, 1.5f, 0, 0, nullptr, 0));
}

TEST_F(GlyphLayoutSnapshotTest, AtlasMaskUsesZeroPhaseGrayscaleAndDoesNotApplyForegroundAlpha) {
    auto font = TestFont();
    font.setEdging(SkFont::Edging::kSubpixelAntiAlias);
    GlyphLayoutSnapshot opaque;
    GlyphLayoutSnapshot transparent;
    opaque.updateSimpleText(font, "1", 1, SK_ColorWHITE);
    transparent.updateSimpleText(font, "1", 1, SkColorSetARGB(64, 5, 90, 210));
    EXPECT_EQ(Descriptors(transparent).front().color, SkColorSetARGB(64, 5, 90, 210));
    SkIRect bounds;
    ASSERT_TRUE(opaque.rasterBounds(0, 1.5f, 0, 0, bounds));
    std::vector<uint8_t> opaquePixels(size_t(bounds.width()) * size_t(bounds.height()));
    std::vector<uint8_t> transparentPixels(opaquePixels.size());
    ASSERT_TRUE(opaque.rasterize(0, 1.5f, 0, 0, opaquePixels.data(), opaquePixels.size()));
    ASSERT_TRUE(transparent.rasterize(0, 1.5f, 0, 0, transparentPixels.data(), transparentPixels.size()));
    EXPECT_EQ(opaquePixels, transparentPixels);
    SkBitmap expected;
    ASSERT_TRUE(expected.tryAllocPixels(SkImageInfo::MakeA8(bounds.width(), bounds.height())));
    expected.eraseColor(SK_ColorTRANSPARENT);
    SkCanvas canvas(expected);
    font.setEdging(SkFont::Edging::kAntiAlias);
    SkPaint paint;
    paint.setColor(SK_ColorWHITE);
    canvas.translate(-bounds.left(), -bounds.top());
    canvas.scale(1.5f, 1.5f);
    canvas.drawSimpleText("1", 1, SkTextEncoding::kUTF8, 0, 0, font, paint);
    for (int row = 0; row < bounds.height(); ++row) {
        EXPECT_EQ(std::memcmp(expected.getAddr8(0, row), opaquePixels.data() + size_t(row) * bounds.width(), bounds.width()), 0);
    }
}

TEST_F(GlyphLayoutSnapshotTest, QuantizedAtlasPhasesMatchWholeTextUnderCanvasScale) {
    for (const bool subpixel : {false, true}) {
        for (const bool baselineSnap : {false, true}) {
            auto font = TestFont();
            font.setEdging(SkFont::Edging::kAntiAlias);
            font.setSubpixel(subpixel);
            font.setBaselineSnap(baselineSnap);
            GlyphLayoutSnapshot snapshot;
            const std::string text = "AV office 0123456789";
            snapshot.updateSimpleText(font, text.data(), text.size(), SK_ColorWHITE);
            for (const float scale : {1.0f, 1.25f}) {
                for (const auto origin : {SkPoint::Make(20.35f, 60.65f), SkPoint::Make(-3.35f, 60.15f)}) {
                    SCOPED_TRACE(testing::Message() << "subpixel=" << subpixel << " baselineSnap="
                        << baselineSnap << " scale=" << scale << " origin=" << origin.x() << "," << origin.y());
                    ExpectAtlasCompositionMatchesPaint(snapshot, scale, origin);
                }
            }
        }
    }
}

TEST_F(GlyphLayoutSnapshotTest, QuantizedAtlasPhasesMatchParagraphUnderCanvasScale) {
    auto paragraph = MakeParagraph(false, false, true);
    auto snapshot = GlyphLayoutSnapshot::FromParagraph(*paragraph);
    ASSERT_NE(snapshot, nullptr);
    for (const float scale : {1.0f, 1.25f}) {
        for (const auto origin : {SkPoint::Make(20.35f, 10.65f), SkPoint::Make(-3.35f, 10.15f)}) {
            SCOPED_TRACE(testing::Message() << "scale=" << scale << " origin=" << origin.x() << "," << origin.y());
            ExpectAtlasCompositionMatchesPaint(*snapshot, scale, origin);
        }
    }
}

TEST_F(GlyphLayoutSnapshotTest, SkiaColoredCoverageDiffersFromCanonicalWhiteAtlasCoverage) {
    auto coloredParagraph = MakeParagraph();
    auto whiteParagraph = MakeParagraph(false, false, true);
    auto coloredSnapshot = GlyphLayoutSnapshot::FromParagraph(*coloredParagraph);
    auto whiteSnapshot = GlyphLayoutSnapshot::FromParagraph(*whiteParagraph);
    ASSERT_NE(coloredSnapshot, nullptr);
    ASSERT_NE(whiteSnapshot, nullptr);
    const auto coloredDescriptors = Descriptors(*coloredSnapshot);
    const auto whiteDescriptors = Descriptors(*whiteSnapshot);
    ASSERT_EQ(coloredDescriptors.size(), whiteDescriptors.size());
    for (size_t index = 0; index < coloredDescriptors.size(); ++index) {
        EXPECT_EQ(coloredDescriptors[index].glyphId, whiteDescriptors[index].glyphId);
        EXPECT_EQ(coloredDescriptors[index].x, whiteDescriptors[index].x);
        EXPECT_EQ(coloredDescriptors[index].y, whiteDescriptors[index].y);
        SkIRect bounds;
        ASSERT_TRUE(coloredSnapshot->rasterBounds(index, 1, 0, 0, bounds));
        std::vector<uint8_t> coloredPixels(size_t(bounds.width()) * size_t(bounds.height()));
        std::vector<uint8_t> whitePixels(coloredPixels.size());
        ASSERT_TRUE(coloredSnapshot->rasterize(index, 1, 0, 0, coloredPixels.data(), coloredPixels.size()));
        ASSERT_TRUE(whiteSnapshot->rasterize(index, 1, 0, 0, whitePixels.data(), whitePixels.size()));
        EXPECT_EQ(coloredPixels, whitePixels);
    }
    SkBitmap colored;
    SkBitmap white;
    ASSERT_TRUE(colored.tryAllocPixels(SkImageInfo::MakeA8(512, 192)));
    ASSERT_TRUE(white.tryAllocPixels(SkImageInfo::MakeA8(512, 192)));
    colored.eraseColor(SK_ColorTRANSPARENT);
    white.eraseColor(SK_ColorTRANSPARENT);
    SkCanvas coloredCanvas(colored);
    SkCanvas whiteCanvas(white);
    coloredSnapshot->paint(&coloredCanvas, 20, 10);
    whiteSnapshot->paint(&whiteCanvas, 20, 10);
    EXPECT_NE(std::memcmp(colored.getPixels(), white.getPixels(), colored.computeByteSize()), 0);
}

TEST_F(GlyphLayoutSnapshotTest, ColorFontKeepsTextureRenderingAndRejectsAlphaAtlasExport) {
    auto face = SkFontMgr_New_Custom_Empty()->makeFromFile(MILESTRO_TEST_EMOJI_FONT_PATH);
    ASSERT_NE(face, nullptr);
    milestro::skia::Font font(SkFont(std::move(face), 32));
    milestro::skia::TextDrawSnapshot source(font, "\xF0\x9F\x98\x80", SK_ColorWHITE);
    EXPECT_FALSE(source.glyphLayout()->supportsAtlas());
    GlyphLayoutSnapshot* snapshot = nullptr;
    EXPECT_EQ(MilestroSkiaGlyphLayoutSnapshotCreateFromText(&source, snapshot), 0);
    EXPECT_EQ(snapshot, nullptr);
}

TEST_F(GlyphLayoutSnapshotTest, TextLineResolvesCandidateFallbackChainAndMatchesMeasurement) {
    auto* registry = milestro::skia::GetFontRegistry();
    auto* collection = textlayout::GetFontCollection();
    ASSERT_NE(registry->RegisterFontFromFile(MILESTRO_TEST_FALLBACK_FONT_PATH),
              milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed);
    collection->clearCaches();

    const std::vector<milestro::skia::FontFamilyToken> tokens = {
            milestro::skia::FontFamilyToken::Bare("Liberation Sans"),
            milestro::skia::FontFamilyToken::Bare("Source Han Sans VF"),
    };
    auto font = collection->ResolveFont(tokens, SkFontStyle::kNormal_Weight, 28.0f, false);
    ASSERT_NE(font, nullptr);

    const auto typefaces = collection->ResolveTypefaces(tokens, SkFontStyle::kNormal_Weight, false);
    ASSERT_EQ(typefaces.size(), 2u);
    const SkTypefaceID latinId = typefaces[0]->uniqueID();
    const SkTypefaceID cjkId = typefaces[1]->uniqueID();
    ASSERT_NE(latinId, cjkId);

    milestro::skia::ReusableTextDrawSnapshot snapshot(*font, 128, SK_ColorWHITE);

    // Pure CJK falls back to a single CJK run so compact single-run export still succeeds.
    const std::string pureCjk = "\xE5\xA4\xA9\xE5\x9C\xB0";
    ASSERT_TRUE(snapshot.updateText(pureCjk.data(), pureCjk.size()));
    uint8_t fontHeader[24]{};
    uint8_t compactPlacements[64]{};
    uint64_t compactCount = 0;
    EXPECT_EQ(MilestroSkiaReusableTextDrawSnapshotCopyGlyphs(
                      &snapshot, fontHeader, compactPlacements, sizeof(compactPlacements), compactCount),
              0);
    EXPECT_EQ(compactCount, 2u);
    for (const auto& glyph : Descriptors(*snapshot.glyphLayout())) {
        EXPECT_NE(glyph.glyphId, 0u);
        EXPECT_EQ(glyph.typefaceId, cjkId);
    }

    // Mixed Latin + CJK + Latin builds contiguous multi-font runs without tofu.
    const std::string mixed = "AV 01 \xE5\xA4\xA9 12";
    ASSERT_TRUE(snapshot.updateText(mixed.data(), mixed.size()));
    const auto mixedDescriptors = Descriptors(*snapshot.glyphLayout());
    ASSERT_EQ(mixedDescriptors.size(), 10u);
    for (size_t i = 0; i < mixedDescriptors.size(); ++i) {
        EXPECT_NE(mixedDescriptors[i].glyphId, 0u) << "index=" << i;
        if (i == 6) {
            EXPECT_EQ(mixedDescriptors[i].typefaceId, cjkId);
        } else {
            EXPECT_EQ(mixedDescriptors[i].typefaceId, latinId);
        }
    }

    SkRect fontBounds = SkRect::MakeEmpty();
    SkRect snapshotBounds = SkRect::MakeEmpty();
    const float fontAdvance = font->measureText(mixed.data(), mixed.size(), &fontBounds);
    const float fontAdvanceNoBounds = font->measureText(mixed.data(), mixed.size(), nullptr);
    const float snapshotAdvance = snapshot.measureText(&snapshotBounds);
    EXPECT_NEAR(fontAdvance, snapshotAdvance, 0.001f);
    EXPECT_NEAR(fontAdvanceNoBounds, snapshotAdvance, 0.001f);
    EXPECT_NEAR(fontBounds.left(), snapshotBounds.left(), 0.001f);
    EXPECT_NEAR(fontBounds.top(), snapshotBounds.top(), 0.001f);
    EXPECT_NEAR(fontBounds.right(), snapshotBounds.right(), 0.001f);
    EXPECT_NEAR(fontBounds.bottom(), snapshotBounds.bottom(), 0.001f);

    // Verify stack measurement (<=128 glyphs), heap fallback (>128 glyphs), and alternating run reuse.
    std::string longMixed;
    for (int i = 0; i < 40; ++i) {
        longMixed += "12\xE5\xA4\xA9" "3";
    }
    milestro::skia::ReusableTextDrawSnapshot largeSnapshot(*font, 512, SK_ColorWHITE);
    for (const std::string& sample : {std::string(""), std::string("0123456789"), pureCjk, mixed, longMixed, std::string("42"), mixed}) {
        ASSERT_TRUE(largeSnapshot.updateText(sample.data(), sample.size()));
        SkRect expectedSampleBounds = SkRect::MakeEmpty();
        SkRect actualSampleBounds = SkRect::MakeEmpty();
        const float expectedSampleAdvance = largeSnapshot.measureText(&expectedSampleBounds);
        const float actualSampleAdvance = font->measureText(sample.data(), sample.size(), &actualSampleBounds);
        EXPECT_NEAR(actualSampleAdvance, expectedSampleAdvance, 0.001f);
        EXPECT_NEAR(font->measureText(sample.data(), sample.size(), nullptr), expectedSampleAdvance, 0.001f);
        EXPECT_NEAR(actualSampleBounds.left(), expectedSampleBounds.left(), 0.001f);
        EXPECT_NEAR(actualSampleBounds.top(), expectedSampleBounds.top(), 0.001f);
        EXPECT_NEAR(actualSampleBounds.right(), expectedSampleBounds.right(), 0.001f);
        EXPECT_NEAR(actualSampleBounds.bottom(), expectedSampleBounds.bottom(), 0.001f);
    }

    // Multi-run outline fallback rejects compact single-font export but succeeds via layout export.
    EXPECT_LT(MilestroSkiaReusableTextDrawSnapshotCopyGlyphs(
                      &snapshot, fontHeader, compactPlacements, sizeof(compactPlacements), compactCount),
              0);
    std::vector<GlyphLayoutDescriptor> exported(mixedDescriptors.size());
    uint64_t exportedCount = 0;
    EXPECT_EQ(MilestroSkiaReusableTextDrawSnapshotCopyLayoutGlyphs(
                      &snapshot,
                      reinterpret_cast<uint8_t*>(exported.data()),
                      exported.size() * sizeof(GlyphLayoutDescriptor),
                      exportedCount),
              0);
    ASSERT_EQ(exportedCount, mixedDescriptors.size());
    EXPECT_EQ(std::memcmp(exported.data(),
                          mixedDescriptors.data(),
                          exported.size() * sizeof(GlyphLayoutDescriptor)),
              0);

    ExpectAtlasCompositionMatchesPaint(*snapshot.glyphLayout(), 1.25f, SkPoint::Make(20.35f, 60.65f));

    // Recoloring copy preserves all multi-font runs.
    milestro::skia::ReusableTextDrawSnapshot recolored(*font, 128, SK_ColorBLUE);
    ASSERT_TRUE(recolored.copyTextFrom(snapshot));
    const auto recoloredDescriptors = Descriptors(*recolored.glyphLayout());
    ASSERT_EQ(recoloredDescriptors.size(), mixedDescriptors.size());
    for (size_t i = 0; i < recoloredDescriptors.size(); ++i) {
        EXPECT_EQ(recoloredDescriptors[i].glyphId, mixedDescriptors[i].glyphId);
        EXPECT_EQ(recoloredDescriptors[i].typefaceId, mixedDescriptors[i].typefaceId);
        EXPECT_EQ(recoloredDescriptors[i].color, SK_ColorBLUE);
    }

    // Missing default-ignorable and control codepoints (e.g. VS16 U+FE0F, LF) do not emit .notdef tofu.
    ASSERT_EQ(typefaces[0]->unicharToGlyph(0xFE0F), 0u);
    ASSERT_EQ(typefaces[1]->unicharToGlyph(0xFE0F), 0u);
    const std::string withIgnorables = "A\xEF\xB8\x8F\n\xE5\xA4\xA9";
    ASSERT_TRUE(snapshot.updateText(withIgnorables.data(), withIgnorables.size()));
    const auto ignorableDescriptors = Descriptors(*snapshot.glyphLayout());
    ASSERT_EQ(ignorableDescriptors.size(), 2u);
    EXPECT_NE(ignorableDescriptors[0].glyphId, 0u);
    EXPECT_EQ(ignorableDescriptors[0].typefaceId, latinId);
    EXPECT_NE(ignorableDescriptors[1].glyphId, 0u);
    EXPECT_EQ(ignorableDescriptors[1].typefaceId, cjkId);
}

TEST_F(GlyphLayoutSnapshotTest, TextLineSystemFallbackAndColorEmojiRespectCollectionPolicy) {
    auto* registry = milestro::skia::GetFontRegistry();
    auto* collection = textlayout::GetFontCollection();
    ASSERT_NE(registry->RegisterFontFromFile(MILESTRO_TEST_FALLBACK_FONT_PATH),
              milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed);
    ASSERT_NE(registry->RegisterFontFromFile(MILESTRO_TEST_EMOJI_FONT_PATH),
              milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed);
    collection->clearCaches();

    // Mixed outline + color emoji fallback rejects Alpha8 atlas export and renders via Skia paint.
    auto emojiChainFont = collection->ResolveFont(
            {
                    milestro::skia::FontFamilyToken::Bare("Liberation Sans"),
                    milestro::skia::FontFamilyToken::Exact("Noto Color Emoji"),
            },
            SkFontStyle::kNormal_Weight,
            30.0f,
            false);
    ASSERT_NE(emojiChainFont, nullptr);
    milestro::skia::ReusableTextDrawSnapshot emojiSnapshot(*emojiChainFont, 64, SK_ColorWHITE);
    const std::string mixedEmoji = "Hi \xF0\x9F\x98\x80";
    ASSERT_TRUE(emojiSnapshot.updateText(mixedEmoji.data(), mixedEmoji.size()));
    EXPECT_FALSE(emojiSnapshot.glyphLayout()->supportsAtlas());
    uint64_t count = 0;
    std::vector<GlyphLayoutDescriptor> buffer(8);
    EXPECT_LT(MilestroSkiaReusableTextDrawSnapshotCopyLayoutGlyphs(
                      &emojiSnapshot,
                      reinterpret_cast<uint8_t*>(buffer.data()),
                      buffer.size() * sizeof(GlyphLayoutDescriptor),
                      count),
              0);
    auto painted = Bitmap();
    SkCanvas canvas(painted);
    emojiSnapshot.paintText(&canvas, 16.0f, 64.0f);
    const auto* pixels = static_cast<const uint8_t*>(painted.getPixels());
    EXPECT_TRUE(std::any_of(pixels, pixels + painted.computeByteSize(), [](uint8_t byte) { return byte != 0; }));

    if (!registry->IsSystemFontMgrAvailable()) {
        return;
    }

    const SkFontStyle defaultStyle;
    auto systemCjk = registry->GetSystemFontMgr()->matchFamilyStyleCharacter(
            "Liberation Sans", defaultStyle, nullptr, 0, 0x5929);
    if (systemCjk == nullptr || systemCjk->unicharToGlyph(0x5929) == 0) {
        return;
    }

    auto latinWithSystemFallback = collection->ResolveFont(
            {milestro::skia::FontFamilyToken::Bare("Liberation Sans")},
            SkFontStyle::kNormal_Weight,
            28.0f,
            true);
    milestro::skia::ReusableTextDrawSnapshot systemSnapshot(*latinWithSystemFallback, 64, SK_ColorWHITE);
    const std::string latinAndCjk = "A\xE5\xA4\xA9";
    ASSERT_TRUE(systemSnapshot.updateText(latinAndCjk.data(), latinAndCjk.size()));
    const auto resolvedDescriptors = Descriptors(*systemSnapshot.glyphLayout());
    ASSERT_EQ(resolvedDescriptors.size(), 2u);
    EXPECT_NE(resolvedDescriptors[0].glyphId, 0u);
    EXPECT_NE(resolvedDescriptors[1].glyphId, 0u);
    EXPECT_NE(resolvedDescriptors[0].typefaceId, resolvedDescriptors[1].typefaceId);

    // Global FontCollection fallback disable also disables TextLine character fallback, matching TextBlock.
    struct FallbackRestoreGuard {
        textlayout::FontCollection* target;
        bool previous;
        ~FallbackRestoreGuard() { target->setFontFallbackEnabled(previous); }
    } guard{collection, collection->fontFallbackEnabled()};

    collection->setFontFallbackEnabled(false);
    ASSERT_TRUE(systemSnapshot.updateText(latinAndCjk.data(), latinAndCjk.size()));
    const auto disabledDescriptors = Descriptors(*systemSnapshot.glyphLayout());
    ASSERT_EQ(disabledDescriptors.size(), 2u);
    EXPECT_NE(disabledDescriptors[0].glyphId, 0u);
    EXPECT_EQ(disabledDescriptors[1].glyphId, 0u);
}

TEST_F(GlyphLayoutSnapshotTest, SubstitutedEmDashMatchesDirectEmDashVerticalHinting) {
    ASSERT_NE(milestro::skia::GetFontRegistry()->RegisterFontFromFile(MILESTRO_TEST_CHWS_FONT_PATH),
              milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed);
    textlayout::GetFontCollection()->clearCaches();

    const std::string doubleEmDash = "\xE2\x80\x94\xE2\x80\x94";
    for (const float fontSize : {24.0f, 30.0f, 32.0f, 34.0f, 36.0f, 40.0f, 48.0f}) {
        SCOPED_TRACE(testing::Message() << "fontSize=" << fontSize);
        textlayout::TextStyle style;
        style.setFontFamilies({SkString("LXGW WenKai")});
        style.setFontSize(fontSize);
        style.setColor(SK_ColorWHITE);

        textlayout::ParagraphStyle paragraphStyle;
        paragraphStyle.setTextStyle(&style);
        textlayout::ParagraphBuilder builder(&paragraphStyle);
        builder.pushStyle(&style);
        builder.addText(doubleEmDash.data(), doubleEmDash.size());
        auto paragraph = std::unique_ptr<textlayout::Paragraph>(builder.build());
        paragraph->layout(520.0f);

        auto snapshot = GlyphLayoutSnapshot::FromParagraph(*paragraph);
        ASSERT_NE(snapshot, nullptr);
        const auto descriptors = Descriptors(*snapshot);
        ASSERT_EQ(descriptors.size(), 2u);
        ASSERT_EQ(descriptors[0].typefaceId, descriptors[1].typefaceId);
        // LXGW WenKai's GSUB ccmp substitutes the first U+2014 with an unmapped connecting glyph.
        ASSERT_NE(descriptors[0].glyphId, descriptors[1].glyphId);
        EXPECT_FLOAT_EQ(descriptors[0].y, descriptors[1].y);
        EXPECT_FLOAT_EQ(descriptors[0].top, descriptors[1].top);
        EXPECT_FLOAT_EQ(descriptors[0].bottom, descriptors[1].bottom);

        auto painted = Bitmap();
        SkCanvas canvas(painted);
        paragraph->paint(&canvas, 0.0f, 0.0f);

        const int leftCenterX = static_cast<int>(std::lround(descriptors[0].x + fontSize * 0.5f));
        const int rightCenterX = static_cast<int>(std::lround(descriptors[1].x + fontSize * 0.5f));
        ASSERT_GE(leftCenterX, 0);
        ASSERT_LT(rightCenterX, painted.width());

        std::vector<uint8_t> leftColumn;
        std::vector<uint8_t> rightColumn;
        leftColumn.reserve(static_cast<size_t>(painted.height()));
        rightColumn.reserve(static_cast<size_t>(painted.height()));
        bool hasInk = false;
        for (int y = 0; y < painted.height(); ++y) {
            const uint8_t leftAlpha = SkColorGetA(painted.getColor(leftCenterX, y));
            const uint8_t rightAlpha = SkColorGetA(painted.getColor(rightCenterX, y));
            hasInk = hasInk || leftAlpha > 0 || rightAlpha > 0;
            leftColumn.push_back(leftAlpha);
            rightColumn.push_back(rightAlpha);
        }
        ASSERT_TRUE(hasInk);
        EXPECT_EQ(leftColumn, rightColumn);
    }
}

}
