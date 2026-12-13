#include "Milestro/game/milestro_game_interface.h"
#include "Milestro/game/milestro_game_retcode.h"
#include "Milestro/skia/FontRegistry.h"
#include "Milestro/skia/textlayout/FontCollection.h"
#include "Milestro/skia/textlayout/Paragraph.h"
#include "Milestro/skia/textlayout/ParagraphBuilder.h"
#include "Milestro/skia/textlayout/ParagraphStyle.h"
#include "Milestro/skia/textlayout/TextStyle.h"

#include "include/core/SkString.h"
#include "modules/skparagraph/include/Paragraph.h"
#include "modules/skparagraph/include/ParagraphPainter.h"
#include "modules/skunicode/include/SkUnicode.h"

#include <gtest/gtest.h>
#include <algorithm>
#include <fstream>
#include <iterator>
#include <limits>
#include <memory>
#include <string>
#include <vector>

namespace milestro_text = milestro::skia::textlayout;
namespace skia_text = skia::textlayout;

namespace {

std::unique_ptr<milestro_text::Paragraph>
BuildParagraph(const std::string& text,
               SkScalar layoutWidth,
               skia_text::TextAlign align = skia_text::TextAlign::kLeft,
               skia_text::TextDirection direction = skia_text::TextDirection::kLtr,
               size_t maxLines = std::numeric_limits<size_t>::max()) {
    milestro_text::TextStyle textStyle;
    textStyle.setFontFamilies({SkString("Source Han Sans VF")});
    textStyle.setFontSize(36);
    textStyle.setLocale(SkString("en"));
    textStyle.setColor(SK_ColorWHITE);

    milestro_text::ParagraphStyle paragraphStyle;
    paragraphStyle.setTextStyle(&textStyle);
    paragraphStyle.setTextAlign(align);
    paragraphStyle.setTextDirection(direction);
    if (maxLines != std::numeric_limits<size_t>::max()) {
        paragraphStyle.setMaxLines(maxLines);
        paragraphStyle.setEllipsis(SkString("\xE2\x80\xA6"));
    }

    milestro_text::ParagraphBuilder builder(&paragraphStyle);
    builder.pushStyle(&textStyle);
    builder.addText(text.c_str(), text.size());
    std::unique_ptr<milestro_text::Paragraph> paragraph(builder.build());
    paragraph->layout(layoutWidth);
    return paragraph;
}

size_t Utf16Length(const std::string& text) {
    return SkUnicode::convertUtf8ToUtf16(text.c_str(), static_cast<int>(text.size())).size();
}

SkPoint Center(const skia_text::TextBox& box) {
    return SkPoint::Make(box.rect.centerX(), box.rect.centerY());
}

std::vector<skia_text::TextBox> BoxesForRange(milestro_text::Paragraph* paragraph, size_t startUtf16, size_t endUtf16) {
    return paragraph->unwrap()->getRectsForRange(static_cast<unsigned>(startUtf16),
                                                 static_cast<unsigned>(endUtf16),
                                                 skia_text::RectHeightStyle::kTight,
                                                 skia_text::RectWidthStyle::kTight);
}

} // namespace

class SkiaParagraphHitTest : public ::testing::Test {
protected:
    void SetUp() override {
        const auto result = milestro::skia::GetFontRegistry()->RegisterFontFromFile(MILESTRO_TEST_FONT_PATH);
        ASSERT_NE(result, milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed);
        milestro_text::GetFontCollection()->clearCaches();
    }
};

TEST_F(SkiaParagraphHitTest, HitsEveryTightBoxForWrappedUnicodeRangeOnly) {
    const std::string prefix = "prefix ";
    const std::string linked = "\xF0\x9F\x98\x80 linked words \xE6\x9B\x9C";
    auto paragraph = BuildParagraph(prefix + linked + " suffix", 150);
    const auto start = Utf16Length(prefix);
    const auto end = start + Utf16Length(linked);
    const auto boxes = BoxesForRange(paragraph.get(), start, end);

    ASSERT_GE(boxes.size(), 2u);
    for (const auto& box: boxes) {
        const auto center = Center(box);
        EXPECT_TRUE(paragraph->hitTestRange(start, end, center.x(), center.y()));
    }

    const auto prefixBoxes = BoxesForRange(paragraph.get(), 0, start);
    ASSERT_FALSE(prefixBoxes.empty());
    const auto prefixCenter = Center(prefixBoxes.front());
    EXPECT_FALSE(paragraph->hitTestRange(start, end, prefixCenter.x(), prefixCenter.y()));
}

TEST_F(SkiaParagraphHitTest, UsesLaidOutRtlAndAlignmentGeometry) {
    const std::string linked = "\xD7\xA9\xD7\x9C\xD7\x95\xD7\x9D";
    auto paragraph = BuildParagraph(linked, 300, skia_text::TextAlign::kRight, skia_text::TextDirection::kRtl);
    const auto boxes = BoxesForRange(paragraph.get(), 0, Utf16Length(linked));

    ASSERT_FALSE(boxes.empty());
    const auto center = Center(boxes.front());
    EXPECT_TRUE(paragraph->hitTestRange(0, Utf16Length(linked), center.x(), center.y()));
    EXPECT_FALSE(paragraph->hitTestRange(0, Utf16Length(linked), 1, center.y()));
}

TEST_F(SkiaParagraphHitTest, TrailingSpacesFollowParagraphDirectionForBoxesAndCaret) {
    const std::string text = "abc \xD7\x90\xD7\x91  ";
    for (auto direction : {skia_text::TextDirection::kLtr, skia_text::TextDirection::kRtl}) {
        auto paragraph = BuildParagraph(text, 400, skia_text::TextAlign::kLeft, direction);
        const bool leftToRight = direction == skia_text::TextDirection::kLtr;
        const auto first = BoxesForRange(paragraph.get(), 6, 7);
        const auto second = BoxesForRange(paragraph.get(), 7, 8);
        ASSERT_EQ(first.size(), 1u);
        ASSERT_EQ(second.size(), 1u);
        EXPECT_EQ(first.front().direction, direction);
        EXPECT_EQ(second.front().direction, direction);
        const auto& firstRect = first.front().rect;
        const auto& secondRect = second.front().rect;
        ASSERT_GT(firstRect.width(), 0);
        ASSERT_GT(secondRect.width(), 0);
        if (leftToRight) {
            EXPECT_NEAR(firstRect.right(), secondRect.left(), 0.01f);
        } else {
            EXPECT_NEAR(secondRect.right(), firstRect.left(), 0.01f);
        }
        const auto leading = paragraph->unwrap()->getGlyphPositionAtCoordinate(
                firstRect.left() + firstRect.width() * (leftToRight ? 0.25f : 0.75f),
                firstRect.centerY());
        const auto trailing = paragraph->unwrap()->getGlyphPositionAtCoordinate(
                secondRect.left() + secondRect.width() * (leftToRight ? 0.75f : 0.25f),
                secondRect.centerY());
        EXPECT_EQ(leading.position, 6);
        EXPECT_EQ(trailing.position, 8);
    }
}

TEST_F(SkiaParagraphHitTest, EnumeratesTheSameTightBoxesUsedByHitTesting) {
    const std::string linked = "linked words that wrap";
    auto paragraph = BuildParagraph(linked, 100);
    const auto expected = BoxesForRange(paragraph.get(), 0, Utf16Length(linked));
    std::vector<SkRect> actual;

    const auto result = paragraph->forEachRectInRange(0,
                                                      Utf16Length(linked),
                                                      &actual,
                                                      [](const void* context,
                                                         float left,
                                                         float top,
                                                         float right,
                                                         float bottom) -> uint64_t {
                                                          auto* output = static_cast<std::vector<SkRect>*>(
                                                                  const_cast<void*>(context));
                                                          output->push_back(SkRect::MakeLTRB(left, top, right, bottom));
                                                          return 0;
                                                      });

    ASSERT_EQ(result, 0u);
    ASSERT_EQ(actual.size(), expected.size());
    for (size_t index = 0; index < actual.size(); ++index) {
        EXPECT_EQ(actual[index], expected[index].rect);
    }
}

TEST_F(SkiaParagraphHitTest, EllipsizedHiddenRangeHasNoHitBox) {
    const std::string visiblePrefix = "visible text before ";
    const std::string hiddenLink = "HIDDEN-LINK-RANGE";
    auto paragraph = BuildParagraph(visiblePrefix + hiddenLink,
                                    145,
                                    skia_text::TextAlign::kLeft,
                                    skia_text::TextDirection::kLtr,
                                    1);
    const auto hiddenStart = Utf16Length(visiblePrefix);
    const auto hiddenEnd = hiddenStart + Utf16Length(hiddenLink);
    const auto hiddenBoxes = BoxesForRange(paragraph.get(), hiddenStart, hiddenEnd);
    const auto visibleBoxes = BoxesForRange(paragraph.get(), 0, 1);

    ASSERT_TRUE(hiddenBoxes.empty());
    ASSERT_FALSE(visibleBoxes.empty());
    const auto visibleCenter = Center(visibleBoxes.front());
    EXPECT_FALSE(paragraph->hitTestRange(hiddenStart, hiddenEnd, visibleCenter.x(), visibleCenter.y()));
}

TEST_F(SkiaParagraphHitTest, ResolvesUtf16InsertionPositionsAndEmptyParagraphs) {
    auto paragraph = BuildParagraph("ab", 200);
    const auto first = BoxesForRange(paragraph.get(), 0, 1);
    const auto second = BoxesForRange(paragraph.get(), 1, 2);
    ASSERT_FALSE(first.empty());
    ASSERT_FALSE(second.empty());

    SkPoint position;
    ASSERT_TRUE(paragraph->getPositionAtUtf16(0, position));
    EXPECT_FLOAT_EQ(position.x(), first.front().rect.left());
    EXPECT_FLOAT_EQ(position.y(), first.front().rect.top());
    ASSERT_TRUE(paragraph->getPositionAtUtf16(1, position));
    EXPECT_FLOAT_EQ(position.x(), second.front().rect.left());
    ASSERT_TRUE(paragraph->getPositionAtUtf16(2, position));
    EXPECT_FLOAT_EQ(position.x(), second.front().rect.right());

    float x = -1;
    float y = -1;
    int32_t found = 0;
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphGetPositionAtUtf16(paragraph.get(), 1, x, y, found),
              MILESTRO_API_RET_OK);
    EXPECT_EQ(found, 1);
    EXPECT_FLOAT_EQ(x, second.front().rect.left());
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphGetPositionAtUtf16(nullptr, 0, x, y, found),
              MILESTRO_API_RET_FAILED);

    auto empty = BuildParagraph("", 200, skia_text::TextAlign::kCenter);
    const auto emptyBoxes = BoxesForRange(empty.get(), 0, 1);
    ASSERT_FALSE(emptyBoxes.empty());
    ASSERT_TRUE(empty->getPositionAtUtf16(0, position));
    EXPECT_FLOAT_EQ(position.x(), emptyBoxes.front().rect.left());
    EXPECT_FLOAT_EQ(position.y(), emptyBoxes.front().rect.top());
}

TEST_F(SkiaParagraphHitTest, RejectsInvalidRangesCoordinatesAndNullCAbiParagraph) {
    auto paragraph = BuildParagraph("link", 200);
    EXPECT_FALSE(paragraph->hitTestRange(1, 1, 10, 10));
    EXPECT_FALSE(paragraph->hitTestRange(0, 4, std::numeric_limits<float>::quiet_NaN(), 10));
    EXPECT_FALSE(paragraph->hitTestRange(0, 4, 10, std::numeric_limits<float>::infinity()));

    int32_t hit = -1;
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphHitTestRange(nullptr, 0, 4, 10, 10, hit), MILESTRO_API_RET_FAILED);

    EXPECT_EQ(MilestroSkiaTextlayoutParagraphHitTestRange(paragraph.get(),
                                                          std::numeric_limits<uint64_t>::max() - 1,
                                                          std::numeric_limits<uint64_t>::max(),
                                                          10,
                                                          10,
                                                          hit),
              MILESTRO_API_RET_OK);
    EXPECT_EQ(hit, 0);

    const auto boxes = BoxesForRange(paragraph.get(), 0, 4);
    ASSERT_FALSE(boxes.empty());
    const auto center = Center(boxes.front());
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphHitTestRange(paragraph.get(), 0, 4, center.x(), center.y(), hit),
              MILESTRO_API_RET_OK);
    EXPECT_EQ(hit, 1);
}

// Grapheme, word, line and bidi queries need real ICU segmentation data.
class SkiaParagraphGeometry : public SkiaParagraphHitTest {
protected:
    static void SetUpTestSuite() {
        std::ifstream icudtl(MILESTRO_TEST_ICUDTL_PATH, std::ios::binary);
        ASSERT_TRUE(icudtl.is_open()) << MILESTRO_TEST_ICUDTL_PATH;
        std::vector<uint8_t> data((std::istreambuf_iterator<char>(icudtl)), std::istreambuf_iterator<char>());
        ASSERT_FALSE(data.empty());
        ASSERT_EQ(MilestroCopyAndLoadICU(data.data(), data.size(), nullptr), MILESTRO_API_RET_OK);
    }
};

TEST_F(SkiaParagraphGeometry, ReportsLineMetricsWithUtf16OffsetsAndLineNumbers) {
    const std::string text = "\xF0\x9F\x98\x80 first line words\nsecond line words that wrap further";
    auto paragraph = BuildParagraph(text, 160);
    const auto utf16Length = Utf16Length(text);

    uint64_t lineCount = 0;
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphGetLineCount(paragraph.get(), lineCount), MILESTRO_API_RET_OK);
    ASSERT_GE(lineCount, 3u);

    uint64_t previousEnd = 0;
    bool sawHardBreak = false;
    for (uint64_t index = 0; index < lineCount; ++index) {
        uint64_t start = 0, end = 0, endWs = 0, endNl = 0;
        int32_t hardBreak = 0;
        float left = 0, baseline = 0, ascent = 0, descent = 0, width = 0, height = 0;
        ASSERT_EQ(MilestroSkiaTextlayoutParagraphGetLineMetricsAt(paragraph.get(), index, start, end, endWs, endNl,
                                                                  hardBreak, left, baseline, ascent, descent, width,
                                                                  height),
                  MILESTRO_API_RET_OK);
        EXPECT_EQ(start, previousEnd) << "line " << index;
        EXPECT_LE(start, end);
        EXPECT_LE(end, endNl);
        EXPECT_LE(endNl, utf16Length);
        EXPECT_GT(height, 0.0f);
        EXPECT_GT(ascent, 0.0f);
        sawHardBreak = sawHardBreak || hardBreak != 0;
        previousEnd = endNl;

        int32_t lineNumber = -2;
        const uint64_t probe = end > start ? start + (end - start) / 2 : start;
        ASSERT_EQ(MilestroSkiaTextlayoutParagraphGetLineNumberAtUtf16(paragraph.get(), probe, lineNumber),
                  MILESTRO_API_RET_OK);
        EXPECT_EQ(lineNumber, static_cast<int32_t>(index)) << "probe " << probe << " start " << start << " end " << end;
    }
    EXPECT_EQ(previousEnd, utf16Length);
    EXPECT_TRUE(sawHardBreak);

    uint64_t start = 0, end = 0, endWs = 0, endNl = 0;
    int32_t hardBreak = 0;
    float left = 0, baseline = 0, ascent = 0, descent = 0, width = 0, height = 0;
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphGetLineMetricsAt(paragraph.get(), lineCount, start, end, endWs, endNl,
                                                              hardBreak, left, baseline, ascent, descent, width,
                                                              height),
              MILESTRO_API_RET_FAILED);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphGetLineCount(nullptr, lineCount), MILESTRO_API_RET_FAILED);
}

TEST_F(SkiaParagraphGeometry, ResolvesGraphemeClustersHitTestsAndWordBoundaries) {
    // U+1F600 is a surrogate pair; "e" + U+0301 is one grapheme cluster of two UTF-16 units.
    const std::string text = "\xF0\x9F\x98\x80" "e\xCC\x81 hello world";
    auto paragraph = BuildParagraph(text, 400);

    const auto query = [&](uint64_t utf16, float& l, float& t, float& r, float& b, uint64_t& cs, uint64_t& ce,
                           int32_t& direction, int32_t& ellipsis) {
        int32_t found = 0;
        EXPECT_EQ(MilestroSkiaTextlayoutParagraphGetGlyphInfoAtUtf16(paragraph.get(), utf16, l, t, r, b, cs, ce,
                                                                     direction, ellipsis, found),
                  MILESTRO_API_RET_OK);
        return found != 0;
    };

    float l = 0, t = 0, r = 0, b = 0;
    uint64_t cs = 99, ce = 99;
    int32_t direction = -1, ellipsis = -1;
    ASSERT_TRUE(query(0, l, t, r, b, cs, ce, direction, ellipsis));
    EXPECT_EQ(cs, 0u);
    EXPECT_EQ(ce, 2u) << "surrogate pair must be one cluster";
    EXPECT_EQ(direction, 1);
    EXPECT_EQ(ellipsis, 0);
    EXPECT_GT(r, l);

    ASSERT_TRUE(query(2, l, t, r, b, cs, ce, direction, ellipsis));
    EXPECT_EQ(cs, 2u);
    EXPECT_EQ(ce, 4u) << "base letter plus combining mark must be one cluster";
    const float clusterCenterX = (l + r) / 2;
    const float clusterCenterY = (t + b) / 2;

    int32_t found = -1;
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphGetGlyphInfoAtUtf16(paragraph.get(), 100000, l, t, r, b, cs, ce,
                                                                 direction, ellipsis, found),
              MILESTRO_API_RET_OK);
    EXPECT_EQ(found, 0);

    int32_t exact = 0;
    float hl = 0, ht = 0, hr = 0, hb = 0;
    uint64_t hs = 0, he = 0;
    int32_t hd = 0, he2 = 0;
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphGetClosestGlyphInfoAt(paragraph.get(), clusterCenterX, clusterCenterY,
                                                                   hl, ht, hr, hb, hs, he, hd, he2, exact, found),
              MILESTRO_API_RET_OK);
    ASSERT_EQ(found, 1);
    EXPECT_EQ(exact, 1);
    EXPECT_EQ(hs, 2u);
    EXPECT_EQ(he, 4u);

    // Far below the text: nearest cluster is still reported, but not as an exact hit.
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphGetClosestGlyphInfoAt(paragraph.get(), clusterCenterX, 5000,
                                                                   hl, ht, hr, hb, hs, he, hd, he2, exact, found),
              MILESTRO_API_RET_OK);
    EXPECT_EQ(found, 1);
    EXPECT_EQ(exact, 0);

    int32_t position = -1, affinity = -1;
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphGetGlyphPositionAtCoordinate(paragraph.get(), 0.5f, clusterCenterY,
                                                                          position, affinity),
              MILESTRO_API_RET_OK);
    EXPECT_EQ(position, 0);

    // "hello world" starts at UTF-16 offset 5 (after the cluster pair and a space).
    uint64_t wordStart = 0, wordEnd = 0;
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphGetWordBoundary(paragraph.get(), 7, wordStart, wordEnd),
              MILESTRO_API_RET_OK);
    EXPECT_EQ(wordStart, 5u);
    EXPECT_EQ(wordEnd, 10u);

    // The final cluster must end at the paragraph's UTF-16 length (16).
    ASSERT_TRUE(query(15, l, t, r, b, cs, ce, direction, ellipsis));
    EXPECT_EQ(cs, 15u);
    EXPECT_EQ(ce, 16u);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphGetWordBoundary(nullptr, 0, wordStart, wordEnd), MILESTRO_API_RET_FAILED);
}

TEST_F(SkiaParagraphGeometry, SplitsMixedDirectionRangeIntoDirectionalTextBoxes) {
    // Latin, Hebrew, Latin: one logical range, three physical runs in an LTR paragraph.
    const std::string text = "abc \xD7\xA9\xD7\x9C\xD7\x95\xD7\x9D def";
    auto paragraph = BuildParagraph(text, 400);

    struct Collected {
        std::vector<SkRect> rects;
        std::vector<int32_t> directions;
    } collected;
    const auto result = MilestroSkiaTextlayoutParagraphForEachTextBoxInRange(
            paragraph.get(), 0, Utf16Length(text), 0, 0, &collected,
            [](const void* context, float left, float top, float right, float bottom, int32_t direction) -> uint64_t {
                auto* output = static_cast<Collected*>(const_cast<void*>(context));
                output->rects.push_back(SkRect::MakeLTRB(left, top, right, bottom));
                output->directions.push_back(direction);
                return 0;
            });
    ASSERT_EQ(result, 0);
    ASSERT_GE(collected.rects.size(), 2u);
    EXPECT_NE(std::find(collected.directions.begin(), collected.directions.end(), 0), collected.directions.end());
    EXPECT_NE(std::find(collected.directions.begin(), collected.directions.end(), 1), collected.directions.end());

    // Invalid styles and null callbacks are rejected.
    EXPECT_NE(MilestroSkiaTextlayoutParagraphForEachTextBoxInRange(paragraph.get(), 0, 4, 99, 0, &collected,
                                                                   [](const void*, float, float, float, float,
                                                                      int32_t) -> uint64_t { return 0; }),
              0);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphForEachTextBoxInRange(paragraph.get(), 0, 4, 0, 0, &collected, nullptr),
              MILESTRO_API_RET_FAILED);
}

TEST(SkiaFontRegistryMemory, RegistersFontBytesWithoutBackingFile) {
    std::ifstream file(MILESTRO_TEST_FALLBACK_FONT_PATH, std::ios::binary);
    ASSERT_TRUE(file.good());
    std::vector<uint8_t> bytes((std::istreambuf_iterator<char>(file)), std::istreambuf_iterator<char>());
    ASSERT_FALSE(bytes.empty());

    const std::string alias = "unit-test-memory-font";
    auto* aliasPtr = reinterpret_cast<uint8_t*>(const_cast<char*>(alias.data()));
    EXPECT_EQ(MilestroSkiaFontRegistryRegisterFontFromMemory(nullptr, 0, nullptr, 0),
              static_cast<int64_t>(milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed));
    std::vector<uint8_t> garbage(256, 0x41);
    EXPECT_EQ(MilestroSkiaFontRegistryRegisterFontFromMemory(garbage.data(), garbage.size(), nullptr, 0),
              static_cast<int64_t>(milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed));

    ASSERT_EQ(MilestroSkiaFontRegistryRegisterFontFromMemory(bytes.data(), bytes.size(), aliasPtr, alias.size()),
              static_cast<int64_t>(milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Succeed));
    EXPECT_EQ(MilestroSkiaFontRegistryRegisterFontFromMemory(bytes.data(), bytes.size(), aliasPtr, alias.size()),
              static_cast<int64_t>(milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Duplicated));

    // The registry must have copied the data: scribble over and release the caller's buffer.
    std::fill(bytes.begin(), bytes.end(), 0);
    bytes.clear();
    bytes.shrink_to_fit();

    std::string family;
    for (const auto& face: milestro::skia::GetFontRegistry()->GetRegisteredFontFaces()) {
        if (face.sourcePath == "memory:" + alias) {
            family = face.familyName;
        }
    }
    ASSERT_FALSE(family.empty());

    auto typeface = milestro::skia::GetFontRegistry()->GetRegisteredFontMgr()->matchFamilyStyle(
            family.c_str(), SkFontStyle());
    ASSERT_NE(typeface, nullptr);
    EXPECT_GT(typeface->countGlyphs(), 0);
    SkGlyphID glyph = typeface->unicharToGlyph('A');
    EXPECT_NE(glyph, 0);

    // Alias-less registration deduplicates by content hash.
    std::ifstream again(MILESTRO_TEST_FALLBACK_FONT_PATH, std::ios::binary);
    std::vector<uint8_t> second((std::istreambuf_iterator<char>(again)), std::istreambuf_iterator<char>());
    const auto first = MilestroSkiaFontRegistryRegisterFontFromMemory(second.data(), second.size(), nullptr, 0);
    EXPECT_EQ(first, static_cast<int64_t>(milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Succeed));
    EXPECT_EQ(MilestroSkiaFontRegistryRegisterFontFromMemory(second.data(), second.size(), nullptr, 0),
              static_cast<int64_t>(milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Duplicated));
}

TEST_F(SkiaParagraphHitTest, RubyCAbiBuildsNativeParagraphAndReportsInvalidInput) {
    milestro_text::TextStyle textStyle;
    textStyle.setFontFamilies({SkString("Source Han Sans VF")});
    textStyle.setFontSize(36);
    milestro_text::ParagraphStyle paragraphStyle;
    paragraphStyle.setTextStyle(&textStyle);
    milestro_text::ParagraphBuilder builder(&paragraphStyle);
    const std::string text = "\xE6\xBC\xA2\xE5\xAD\x97\xE5\xBE\x8C";
    const std::string reading = "kanji";
    const auto* payload = reinterpret_cast<const uint8_t*>(reading.data());
    builder.addText(text.data(), text.size());
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphBuilderAddRuby(nullptr, 0, 6, payload, reading.size()),
              MILESTRO_API_RET_FAILED);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphBuilderAddRuby(&builder, 0, 6, nullptr, reading.size()),
              MILESTRO_API_RET_FAILED);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphBuilderAddRuby(&builder, 6, 0, payload, reading.size()),
              MILESTRO_API_RET_FAILED);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphBuilderAddRuby(&builder, 0, 6, payload, 0),
              MILESTRO_API_RET_FAILED);
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphBuilderAddRuby(&builder, 0, 6, payload, reading.size()),
              MILESTRO_API_RET_OK);
    milestro_text::Paragraph* built = nullptr;
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphBuilderBuild(&builder, built), MILESTRO_API_RET_OK);
    std::unique_ptr<milestro_text::Paragraph> paragraph(built);
    paragraph->layout(80);
    EXPECT_EQ(paragraph->unwrap()->getLineNumberAt(0), paragraph->unwrap()->getLineNumberAt(3));
    auto plain = BuildParagraph(text, 80);
    EXPECT_GT(paragraph->unwrap()->getHeight(), plain->unwrap()->getHeight());
    auto boxes = BoxesForRange(paragraph.get(), 0, 2);
    ASSERT_FALSE(boxes.empty());
    const auto center = Center(boxes.front());
    EXPECT_TRUE(paragraph->hitTestRange(0, 2, center.x(), center.y()));
    int annotations = 0;
    paragraph->unwrap()->visit([&](int, const skia_text::Paragraph::VisitorInfo* info) {
        if (info && (info->flags & skia_text::Paragraph::kRubyAnnotation_VisitorFlag)) annotations += info->count;
    });
    EXPECT_GT(annotations, 0);

    milestro_text::ParagraphBuilder invalid(&paragraphStyle);
    invalid.addText(text.data(), text.size());
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphBuilderAddRuby(&invalid, 0, text.size() + 1, payload, reading.size()),
              MILESTRO_API_RET_OK);
    built = nullptr;
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphBuilderBuild(&invalid, built), MILESTRO_API_RET_FAILED);
    EXPECT_EQ(built, nullptr);
}

TEST_F(SkiaParagraphHitTest, RubyCAbiAcceptsStyleAndRejectsInvalidEnums) {
    milestro_text::TextStyle textStyle;
    textStyle.setFontFamilies({SkString("Source Han Sans VF")});
    textStyle.setFontSize(36);
    milestro_text::ParagraphStyle paragraphStyle;
    paragraphStyle.setTextStyle(&textStyle);
    milestro_text::ParagraphBuilder builder(&paragraphStyle);
    const std::string text = "\xE6\xBC\xA2";
    const std::string reading = "kan";
    builder.addText(text.data(), text.size());

    EXPECT_EQ(MilestroSkiaTextlayoutParagraphBuilderAddRubyWithStyle(&builder,
                                                                     0,
                                                                     text.size(),
                                                                     reinterpret_cast<const uint8_t*>(reading.data()),
                                                                     reading.size(),
                                                                     &textStyle,
                                                                     0.5f,
                                                                     8,
                                                                     1,
                                                                     1,
                                                                     0,
                                                                     0),
              MILESTRO_API_RET_OK);
    milestro_text::Paragraph* built = nullptr;
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphBuilderBuild(&builder, built), MILESTRO_API_RET_OK);
    std::unique_ptr<milestro_text::Paragraph> paragraph(built);
    paragraph->layout(200);
    SkRect base = SkRect::MakeEmpty();
    SkRect annotation = SkRect::MakeEmpty();
    paragraph->unwrap()->visit([&](int, const skia_text::Paragraph::VisitorInfo* info) {
        if (!info)
            return;
        std::vector<SkRect> bounds(info->count);
        info->font.getBounds({info->glyphs, static_cast<size_t>(info->count)}, bounds, nullptr);
        for (int index = 0; index < info->count; ++index) {
            bounds[index].offset(info->origin + info->positions[index]);
            if (info->flags & skia_text::Paragraph::kRubyAnnotation_VisitorFlag)
                annotation.join(bounds[index]);
            else
                base.join(bounds[index]);
        }
    });
    EXPECT_GT(annotation.top(), base.bottom());

    milestro_text::ParagraphBuilder invalid(&paragraphStyle);
    invalid.addText(text.data(), text.size());
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphBuilderAddRubyWithStyle(&invalid,
                                                                     0,
                                                                     text.size(),
                                                                     reinterpret_cast<const uint8_t*>(reading.data()),
                                                                     reading.size(),
                                                                     nullptr,
                                                                     0.5f,
                                                                     2,
                                                                     99,
                                                                     1,
                                                                     0,
                                                                     0),
              MILESTRO_API_RET_FAILED);
}

namespace {

class RecordingDecorationPainter final : public skia_text::ParagraphPainter {
public:
    std::vector<SkRect> backgrounds;
    std::vector<SkRect> decorations;
    int shadowCount = 0;

    void drawTextBlob(const sk_sp<SkTextBlob>&, SkScalar, SkScalar, const SkPaintOrID&) override {}
    void drawTextShadow(const sk_sp<SkTextBlob>&, SkScalar, SkScalar, SkColor, SkScalar) override {
        ++shadowCount;
    }
    void drawRect(const SkRect& rect, const SkPaintOrID&) override {
        backgrounds.push_back(rect.makeOffset(tx, ty));
    }
    void drawFilledRect(const SkRect& rect, const DecorationStyle&) override {
        decorations.push_back(rect.makeOffset(tx, ty));
    }
    void drawPath(const SkPath&, const DecorationStyle&) override {}
    void drawLine(SkScalar x0, SkScalar y0, SkScalar x1, SkScalar y1, const DecorationStyle&) override {
        decorations.push_back(SkRect::MakeLTRB(x0, y0, x1, y1).makeOffset(tx, ty));
    }
    void clipRect(const SkRect&) override {}
    void translate(SkScalar dx, SkScalar dy) override {
        tx += dx;
        ty += dy;
    }
    void scale(SkScalar, SkScalar) override {}
    void rotate(SkScalar) override {}
    void save() override { stack.emplace_back(tx, ty); }
    void restore() override {
        if (!stack.empty()) {
            tx = stack.back().first;
            ty = stack.back().second;
            stack.pop_back();
        }
    }

private:
    SkScalar tx = 0;
    SkScalar ty = 0;
    std::vector<std::pair<SkScalar, SkScalar>> stack;
};

std::vector<SkRect> CollectInlineRects(milestro_text::Paragraph* paragraph,
                                       uint64_t startUtf16,
                                       uint64_t endUtf16,
                                       bool excludePlaceholders) {
    std::vector<SkRect> rects;
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphForEachInlineRectInRange(
                      paragraph,
                      startUtf16,
                      endUtf16,
                      excludePlaceholders ? 1 : 0,
                      &rects,
                      [](const void* context, float left, float top, float right, float bottom) -> uint64_t {
                          auto* out = static_cast<std::vector<SkRect>*>(const_cast<void*>(context));
                          out->push_back(SkRect::MakeLTRB(left, top, right, bottom));
                          return 0;
                      }),
              MILESTRO_API_RET_OK);
    return rects;
}

} // namespace

TEST_F(SkiaParagraphGeometry, HorizontalPaintSkipsPlaceholderDecorationsBackgroundsAndShadows) {
    milestro_text::TextStyle textStyle;
    textStyle.setFontFamilies({SkString("Source Han Sans VF")});
    textStyle.setFontSize(19.0f);
    textStyle.setLocale(SkString("en"));
    textStyle.setColor(SK_ColorGREEN);
    textStyle.setBackgroundColor(SK_ColorBLUE);
    textStyle.setDecoration(skia_text::TextDecoration::kUnderline);
    textStyle.setDecorationColor(SK_ColorGREEN);
    textStyle.addShadow(SK_ColorBLACK, {1.0f, 1.0f}, 2.0);

    milestro_text::ParagraphStyle paragraphStyle;
    paragraphStyle.setTextStyle(&textStyle);

    milestro_text::ParagraphBuilder builder(&paragraphStyle);
    builder.pushStyle(&textStyle);
    const std::string left = "Reward [";
    const std::string right = "] claim";
    builder.addText(left.data(), left.size());
    builder.addPlaceholder(32.0f, 32.0f, skia_text::PlaceholderAlignment::kMiddle, skia_text::TextBaseline::kAlphabetic, 0.0f);
    builder.addText(right.data(), right.size());
    std::unique_ptr<milestro_text::Paragraph> paragraph(builder.build());
    paragraph->layout(600.0f);

    const auto placeholders = paragraph->unwrap()->getRectsForPlaceholders();
    ASSERT_EQ(placeholders.size(), 1u);
    const SkRect phRect = placeholders[0].rect;

    RecordingDecorationPainter painter;
    paragraph->unwrap()->paint(&painter, 0.0f, 0.0f);

    ASSERT_EQ(painter.decorations.size(), 2u);
    EXPECT_NEAR(painter.decorations[0].top(), painter.decorations[1].top(), 0.01f);
    EXPECT_NEAR(painter.decorations[0].bottom(), painter.decorations[1].bottom(), 0.01f);
    EXPECT_LE(painter.decorations[0].right(), phRect.left() + 0.05f);
    EXPECT_GE(painter.decorations[1].left(), phRect.right() - 0.05f);

    ASSERT_EQ(painter.backgrounds.size(), 2u);
    EXPECT_LE(painter.backgrounds[0].right(), phRect.left() + 0.05f);
    EXPECT_GE(painter.backgrounds[1].left(), phRect.right() - 0.05f);
    EXPECT_EQ(painter.shadowCount, 2);
}

TEST_F(SkiaParagraphGeometry, InlineRectsUnifyTextHeightAcrossPlaceholdersAndSkipPlaceholderWhenRequested) {
    milestro_text::TextStyle textStyle;
    textStyle.setFontFamilies({SkString("Source Han Sans VF")});
    textStyle.setFontSize(19.0f);
    textStyle.setHeight(1.55f);
    textStyle.setHeightOverride(true);
    textStyle.setLocale(SkString("en"));
    textStyle.setColor(SK_ColorWHITE);

    milestro_text::ParagraphStyle paragraphStyle;
    paragraphStyle.setTextStyle(&textStyle);

    milestro_text::ParagraphBuilder builder(&paragraphStyle);
    builder.pushStyle(&textStyle);
    const std::string prefix = "Tall box: [";
    const std::string mid = "] / ";
    const std::string linkLeft = "Reward [";
    const std::string linkRight = "] claim";
    builder.addText(prefix.data(), prefix.size());
    builder.addPlaceholder(24.0f, 64.0f, skia_text::PlaceholderAlignment::kMiddle, skia_text::TextBaseline::kAlphabetic, 0.0f);
    builder.addText(mid.data(), mid.size());
    const uint64_t linkStart = Utf16Length(prefix) + 1 + Utf16Length(mid);
    builder.addText(linkLeft.data(), linkLeft.size());
    const uint64_t phIndex = linkStart + Utf16Length(linkLeft);
    builder.addPlaceholder(32.0f, 32.0f, skia_text::PlaceholderAlignment::kMiddle, skia_text::TextBaseline::kAlphabetic, 0.0f);
    builder.addText(linkRight.data(), linkRight.size());
    const uint64_t linkEnd = phIndex + 1 + Utf16Length(linkRight);

    std::unique_ptr<milestro_text::Paragraph> paragraph(builder.build());
    paragraph->layout(800.0f);

    const auto placeholders = paragraph->unwrap()->getRectsForPlaceholders();
    ASSERT_EQ(placeholders.size(), 2u);
    const SkRect rewardPh = placeholders[1].rect;
    ASSERT_FLOAT_EQ(rewardPh.width(), 32.0f);
    ASSERT_FLOAT_EQ(rewardPh.height(), 32.0f);

    // Hit-testing retains the full 32x32 placeholder bounds, including its top/bottom overhang.
    EXPECT_TRUE(paragraph->hitTestRange(linkStart, linkEnd, rewardPh.centerX(), rewardPh.top() + 1.0f));
    EXPECT_TRUE(paragraph->hitTestRange(linkStart, linkEnd, rewardPh.centerX(), rewardPh.bottom() - 1.0f));

    // Fill inline rects span continuously at uniform 19px text height (not 32px or 64px).
    const auto fillRects = CollectInlineRects(paragraph.get(), linkStart, linkEnd, false);
    ASSERT_EQ(fillRects.size(), 1u);
    EXPECT_LT(fillRects[0].height(), 30.0f);
    EXPECT_GT(fillRects[0].top(), rewardPh.top() + 1.0f);
    EXPECT_LT(fillRects[0].bottom(), rewardPh.bottom() - 1.0f);

    // Decoration inline rects omit the placeholder slot while sharing the exact same top and bottom.
    const auto underlineRects = CollectInlineRects(paragraph.get(), linkStart, linkEnd, true);
    ASSERT_EQ(underlineRects.size(), 2u);
    EXPECT_NEAR(underlineRects[0].top(), fillRects[0].top(), 0.01f);
    EXPECT_NEAR(underlineRects[0].bottom(), fillRects[0].bottom(), 0.01f);
    EXPECT_NEAR(underlineRects[1].top(), fillRects[0].top(), 0.01f);
    EXPECT_NEAR(underlineRects[1].bottom(), fillRects[0].bottom(), 0.01f);
    EXPECT_NEAR(underlineRects[0].left(), fillRects[0].left(), 0.01f);
    EXPECT_NEAR(underlineRects[0].right(), rewardPh.left(), 0.05f);
    EXPECT_NEAR(underlineRects[1].left(), rewardPh.right(), 0.05f);
    EXPECT_NEAR(underlineRects[1].right(), fillRects[0].right(), 0.01f);

    // Placeholder-only link range still yields a non-empty inline strut box for hover fill, and 0 decoration boxes.
    const auto objectOnlyFill = CollectInlineRects(paragraph.get(), phIndex, phIndex + 1, false);
    ASSERT_EQ(objectOnlyFill.size(), 1u);
    EXPECT_NEAR(objectOnlyFill[0].width(), 32.0f, 0.05f);
    EXPECT_LT(objectOnlyFill[0].height(), 30.0f);
    const auto objectOnlyUnderline = CollectInlineRects(paragraph.get(), phIndex, phIndex + 1, true);
    EXPECT_TRUE(objectOnlyUnderline.empty());

    // Vertical writing mode normalizes placeholder thickness to column inline font thickness and skips when requested.
    milestro_text::TextStyle verticalTextStyle;
    verticalTextStyle.setFontFamilies({SkString("Source Han Sans VF")});
    verticalTextStyle.setFontSize(30.0f);
    verticalTextStyle.setLocale(SkString("zh-Hans"));
    milestro_text::ParagraphStyle verticalParaStyle;
    verticalParaStyle.setTextStyle(&verticalTextStyle);
    verticalParaStyle.setWritingMode(skia_text::WritingMode::kVerticalRl);
    milestro_text::ParagraphBuilder verticalBuilder(&verticalParaStyle);
    verticalBuilder.pushStyle(&verticalTextStyle);
    const std::string cjkA = "\xE5\xA4\xA9";
    const std::string cjkB = "\xE5\x9C\xB0";
    verticalBuilder.addText(cjkA.data(), cjkA.size());
    verticalBuilder.addPlaceholder(70.0f, 20.0f, skia_text::PlaceholderAlignment::kMiddle, skia_text::TextBaseline::kAlphabetic, 0.0f);
    verticalBuilder.addText(cjkB.data(), cjkB.size());
    std::unique_ptr<milestro_text::Paragraph> verticalParagraph(verticalBuilder.build());
    verticalParagraph->layoutWithInlineExtent(200.0f);

    const auto verticalFill = CollectInlineRects(verticalParagraph.get(), 0, 3, false);
    ASSERT_EQ(verticalFill.size(), 3u);
    for (const auto& rect : verticalFill) {
        EXPECT_NEAR(rect.left(), verticalFill[0].left(), 0.01f);
        EXPECT_NEAR(rect.right(), verticalFill[0].right(), 0.01f);
        EXPECT_LT(rect.width(), 50.0f);
    }
    const auto verticalUnderline = CollectInlineRects(verticalParagraph.get(), 0, 3, true);
    ASSERT_EQ(verticalUnderline.size(), 2u);
    EXPECT_NEAR(verticalUnderline[0].left(), verticalFill[0].left(), 0.01f);
    EXPECT_NEAR(verticalUnderline[1].left(), verticalFill[0].left(), 0.01f);
    EXPECT_NEAR(verticalUnderline[1].top() - verticalUnderline[0].bottom(), 20.0f, 0.05f);
}
