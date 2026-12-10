#include "Milestro/game/milestro_game_retcode.h"
#include "Milestro/skia/Canvas.h"
#include "Milestro/skia/FontRegistry.h"
#include "Milestro/skia/MilestroRegisteredFontMgr.h"
#include "Milestro/skia/textlayout/FontCollection.h"
#include "Milestro/skia/textlayout/Paragraph.h"
#include "Milestro/skia/textlayout/ParagraphBuilder.h"
#include "Milestro/skia/textlayout/ParagraphStyle.h"
#include "Milestro/skia/textlayout/RubyStyle.h"
#include "Milestro/skia/textlayout/TextStyle.h"
#include "Milestro/skia/unicode/Unicode.h"
#include "include/core/SkBitmap.h"
#include "include/core/SkCanvas.h"
#include "include/core/SkColor.h"
#include "modules/skparagraph/src/ParagraphImpl.h"
#include "unity_render/MilestroUnityRenderSubmission.h"
#include "unity_render/MilestroUnityRenderSubmissionDraw.h"
#include <Milestro/game/milestro_game_interface.h>

#include <gtest/gtest.h>

#include <algorithm>
#include <cmath>
#include <cstdint>
#include <cstring>
#include <fstream>
#include <functional>
#include <limits>
#include <memory>
#include <string>
#include <vector>

namespace skia_text = ::skia::textlayout;
namespace milestro_text = ::milestro::skia::textlayout;

namespace {

std::vector<uint8_t> ReadBinaryFile(const char* path) {
    std::ifstream file(path, std::ios::binary | std::ios::ate);
    if (!file) {
        return {};
    }
    const auto size = file.tellg();
    if (size <= 0) {
        return {};
    }
    std::vector<uint8_t> bytes(static_cast<size_t>(size));
    file.seekg(0, std::ios::beg);
    file.read(reinterpret_cast<char*>(bytes.data()), size);
    return file ? bytes : std::vector<uint8_t>{};
}

struct ParagraphReleaseDeleter {
    void operator()(milestro_text::Paragraph* p) const {
        if (p != nullptr) {
            p->release();
        }
    }
};

using OwnedParagraph = std::unique_ptr<milestro_text::Paragraph, ParagraphReleaseDeleter>;

struct BitmapStats {
    size_t nonWhitePixels = 0;
    size_t midGrayPixels = 0;
    size_t redPixels = 0;
    size_t bluePixels = 0;
    double weightedY = 0.0;
    double totalInkWeight = 0.0;
    int minX = std::numeric_limits<int>::max();
    int maxX = -1;
    int minY = std::numeric_limits<int>::max();
    int maxY = -1;
};

BitmapStats AnalyzeBitmap(const SkBitmap& bmp, SkIRect region = SkIRect::MakeEmpty()) {
    BitmapStats stats;
    const SkIRect bounds = region.isEmpty() ? SkIRect::MakeWH(bmp.width(), bmp.height()) : region;
    for (int y = std::max(0, bounds.top()); y < std::min(bmp.height(), bounds.bottom()); ++y) {
        for (int x = std::max(0, bounds.left()); x < std::min(bmp.width(), bounds.right()); ++x) {
            const SkColor c = bmp.getColor(x, y);
            const int r = SkColorGetR(c);
            const int g = SkColorGetG(c);
            const int b = SkColorGetB(c);
            if (r < 250 || g < 250 || b < 250) {
                ++stats.nonWhitePixels;
                stats.minX = std::min(stats.minX, x);
                stats.maxX = std::max(stats.maxX, x);
                stats.minY = std::min(stats.minY, y);
                stats.maxY = std::max(stats.maxY, y);
                const double darkness = (765.0 - static_cast<double>(r + g + b)) / 765.0;
                stats.weightedY += darkness * static_cast<double>(y);
                stats.totalInkWeight += darkness;
                if (r > 35 && r < 225 && g > 35 && g < 225 && b > 35 && b < 225) {
                    ++stats.midGrayPixels;
                }
                if (r > 170 && g < 90 && b < 90) {
                    ++stats.redPixels;
                }
                if (b > 170 && r < 90 && g < 90) {
                    ++stats.bluePixels;
                }
            }
        }
    }
    return stats;
}

bool BitmapsEqual(const SkBitmap& a, const SkBitmap& b) {
    if (a.width() != b.width() || a.height() != b.height() || a.computeByteSize() != b.computeByteSize()) {
        return false;
    }
    return std::memcmp(a.getPixels(), b.getPixels(), a.computeByteSize()) == 0;
}

class Phase2TypographyTest : public ::testing::Test {
protected:
    static void SetUpTestSuite() {
        auto icuBytes = ReadBinaryFile(MILESTRO_TEST_ICUDTL_PATH);
        ASSERT_FALSE(icuBytes.empty());
        ASSERT_EQ(MilestroCopyAndLoadICU(icuBytes.data(), icuBytes.size(), nullptr), MILESTRO_API_RET_OK);

        auto registry = milestro::skia::GetFontRegistry();
        ASSERT_NE(registry, nullptr);
        ASSERT_NE(registry->RegisterFontFromFile(MILESTRO_TEST_FONT_PATH),
                  milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed);
        ASSERT_NE(registry->RegisterFontFromFile(MILESTRO_TEST_FALLBACK_FONT_PATH),
                  milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed);
        ASSERT_NE(registry->RegisterFontFromFile(MILESTRO_TEST_EMOJI_FONT_PATH),
                  milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed);
        milestro_text::GetFontCollection()->setFontFallbackEnabled(true);
    }

    void SetUp() override {
        milestro_text::GetFontCollection()->clearCaches();
    }

    milestro_text::TextStyle DefaultTextStyle(float fontSize = 32.0f, const char* locale = "ja") const {
        milestro_text::TextStyle ts;
        ts.setFontFamilies({SkString("Source Han Sans VF"), SkString("Liberation Sans"), SkString("Noto Color Emoji")});
        ts.setFontSize(fontSize);
        ts.setColor(SK_ColorBLACK);
        if (locale != nullptr && locale[0] != '\0') {
            ts.setLocale(SkString(locale));
        }
        return ts;
    }

    OwnedParagraph BuildParagraph(const std::string& text,
                                  float layoutExtent,
                                  const std::function<void(milestro_text::ParagraphStyle&)>& configurePara = {},
                                  const std::function<void(milestro_text::TextStyle&)>& configureText = {},
                                  const std::function<void(milestro_text::ParagraphBuilder&)>& configureBuilder = {}) {
        milestro_text::ParagraphStyle ps;
        auto ts = DefaultTextStyle();
        if (configureText) {
            configureText(ts);
        }
        ps.setTextStyle(&ts);
        if (configurePara) {
            configurePara(ps);
        }
        milestro_text::ParagraphBuilder builder(&ps);
        if (!text.empty()) {
            builder.addText(text.data(), text.size());
        }
        if (configureBuilder) {
            configureBuilder(builder);
        }
        OwnedParagraph p(builder.build());
        if (p->isVertical()) {
            p->layoutWithInlineExtent(layoutExtent);
        } else {
            p->layout(layoutExtent);
        }
        return p;
    }
};

// ============================================================================
// P2.1 — Zero-Reflow Typewriter / Grapheme Cluster Queries & Progressive Paint
// ============================================================================

TEST_F(Phase2TypographyTest, P2_1_GraphemeQueriesHandleEmptyCombiningSurrogatesZwjAndPlaceholders) {
    // 1. Empty paragraph
    auto emptyP = BuildParagraph("", 200.0f);
    EXPECT_EQ(emptyP->getGraphemeCount(), 0u);
    size_t s16 = 99, e16 = 99;
    EXPECT_FALSE(emptyP->getGraphemeUtf16Range(0, s16, e16));
    EXPECT_EQ(emptyP->getGraphemeIndexAtUtf16(0), 0u);
    EXPECT_EQ(emptyP->getGraphemeIndexAtUtf16(5), 0u);

    uint64_t cCount = 99;
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphGetGraphemeCount(emptyP.get(), cCount), MILESTRO_API_RET_OK);
    EXPECT_EQ(cCount, 0u);

    // 2. Mixed paragraph:
    //   g0: "A" (1 UTF-16)
    //   g1: "e\u0301" (2 UTF-16: 'e' + combining acute)
    //   g2: "漢" (1 UTF-16)
    //   g3: "😀" (2 UTF-16: surrogate pair)
    //   g4: "\uFFFC" placeholder (1 UTF-16)
    //   g5: "👨‍👩‍👧" (8 UTF-16: man + ZWJ + woman + ZWJ + girl)
    milestro_text::ParagraphStyle ps;
    auto ts = DefaultTextStyle(28.0f, "en");
    ps.setTextStyle(&ts);
    milestro_text::ParagraphBuilder builder(&ps);
    const std::string prefix = "Ae\xCC\x81\xE6\xBC\xA2\xF0\x9F\x98\x80";
    const std::string zwjFamily = "\xF0\x9F\x91\xA8\xE2\x80\x8D\xF0\x9F\x91\xA9\xE2\x80\x8D\xF0\x9F\x91\xA7";
    builder.addText(prefix.data(), prefix.size());
    builder.addPlaceholder(20.0f, 20.0f);
    builder.addText(zwjFamily.data(), zwjFamily.size());
    OwnedParagraph p(builder.build());
    p->layout(500.0f);

    ASSERT_EQ(p->getGraphemeCount(), 6u);
    const std::vector<std::pair<size_t, size_t>> expectedRanges = {
            {0, 1},  // "A"
            {1, 3},  // "e\u0301"
            {3, 4},  // "漢"
            {4, 6},  // "😀"
            {6, 7},  // placeholder U+FFFC
            {7, 15}, // "👨‍👩‍👧"
    };

    for (size_t g = 0; g < expectedRanges.size(); ++g) {
        uint64_t cs = 0, ce = 0;
        int32_t found = 0;
        ASSERT_EQ(MilestroSkiaTextlayoutParagraphGetGraphemeUtf16Range(p.get(), g, cs, ce, found), MILESTRO_API_RET_OK);
        EXPECT_EQ(found, 1);
        EXPECT_EQ(cs, expectedRanges[g].first);
        EXPECT_EQ(ce, expectedRanges[g].second);

        for (size_t u = expectedRanges[g].first; u < expectedRanges[g].second; ++u) {
            uint64_t idx = 999;
            ASSERT_EQ(MilestroSkiaTextlayoutParagraphGetGraphemeIndexAtUtf16(p.get(), u, idx), MILESTRO_API_RET_OK);
            EXPECT_EQ(idx, g) << "utf16Offset=" << u;
        }
    }

    uint64_t outOfBoundsStart = 0, outOfBoundsEnd = 0;
    int32_t outOfBoundsFound = 1;
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphGetGraphemeUtf16Range(p.get(),
                                                                   6,
                                                                   outOfBoundsStart,
                                                                   outOfBoundsEnd,
                                                                   outOfBoundsFound),
              MILESTRO_API_RET_OK);
    EXPECT_EQ(outOfBoundsFound, 0);

    uint64_t pastEndIdx = 0;
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphGetGraphemeIndexAtUtf16(p.get(), 15, pastEndIdx), MILESTRO_API_RET_OK);
    EXPECT_EQ(pastEndIdx, 6u);
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphGetGraphemeIndexAtUtf16(p.get(), 100, pastEndIdx), MILESTRO_API_RET_OK);
    EXPECT_EQ(pastEndIdx, 6u);
}

TEST_F(Phase2TypographyTest, P2_1_PaintRevealedHorizontalZeroReflowFadeAndRubyGate) {
    // Centered paragraph with ruby on 3rd character ("漢字語"): zero-reflow reveal must NOT shift X!
    auto p = BuildParagraph(
            "漢字語",
            300.0f,
            [](milestro_text::ParagraphStyle& ps) {
                ps.setTextAlign(skia_text::TextAlign::kCenter);
            },
            {},
            [](milestro_text::ParagraphBuilder& b) {
                // Ruby on "語" (UTF-8 bytes [6, 9))
                b.addRuby(6, 9, "ご", 3);
            });

    ASSERT_EQ(p->getGraphemeCount(), 3u);

    auto renderRevealed = [&](float revealed, float fade, float offsetY) {
        SkBitmap bmp;
        bmp.allocN32Pixels(320, 120);
        bmp.eraseColor(SK_ColorWHITE);
        SkCanvas canvas(bmp);
        p->paintRevealed(&canvas, 10.0f, 10.0f, revealed, fade, offsetY);
        return bmp;
    };

    SkBitmap bmpFullPaint;
    bmpFullPaint.allocN32Pixels(320, 120);
    bmpFullPaint.eraseColor(SK_ColorWHITE);
    {
        SkCanvas canvas(bmpFullPaint);
        p->paint(&canvas, 10.0f, 10.0f);
    }

    // 0 revealed -> completely blank
    const auto bmp0 = renderRevealed(0.0f, 0.0f, 0.0f);
    EXPECT_EQ(AnalyzeBitmap(bmp0).nonWhitePixels, 0u);

    // 1, 2, 3 revealed -> strictly increasing pixels without shifting character 0's minX!
    const auto bmp1 = renderRevealed(1.0f, 0.0f, 0.0f);
    const auto bmp2 = renderRevealed(2.0f, 0.0f, 0.0f);
    const auto bmp3 = renderRevealed(3.0f, 0.0f, 0.0f);
    const auto stats1 = AnalyzeBitmap(bmp1);
    const auto stats2 = AnalyzeBitmap(bmp2);
    const auto stats3 = AnalyzeBitmap(bmp3);
    EXPECT_GT(stats1.nonWhitePixels, 0u);
    EXPECT_GT(stats2.nonWhitePixels, stats1.nonWhitePixels);
    EXPECT_GT(stats3.nonWhitePixels, stats2.nonWhitePixels);
    EXPECT_EQ(stats1.minX, stats3.minX) << "Character 0 shifted X during centered typewriter reveal!";

    // Ruby above "語" (grapheme 2) must NOT paint when revealedGraphemes == 2, and MUST paint at 3
    EXPECT_LT(stats3.minY, stats2.minY) << "Ruby above grapheme 2 should appear only once grapheme 2 reveals";

    // Full reveal fast path matches normal paint() pixel-for-pixel
    EXPECT_TRUE(BitmapsEqual(bmp3, bmpFullPaint));
    const auto bmpNeg = renderRevealed(-1.0f, 0.0f, 0.0f);
    EXPECT_TRUE(BitmapsEqual(bmpNeg, bmpFullPaint));

    // Fractional fade + fadeOffsetY produces intermediate alpha & downward Y shift on fading grapheme
    const auto bmpFadeNoOffset = renderRevealed(0.5f, 1.0f, 0.0f);
    const auto bmpFadeWithOffset = renderRevealed(0.5f, 1.0f, 12.0f);
    const auto fadeStats0 = AnalyzeBitmap(bmpFadeNoOffset);
    const auto fadeStats12 = AnalyzeBitmap(bmpFadeWithOffset);
    EXPECT_GT(fadeStats0.midGrayPixels, 0u);
    ASSERT_GT(fadeStats0.totalInkWeight, 0.0);
    ASSERT_GT(fadeStats12.totalInkWeight, 0.0);
    const double meanY0 = fadeStats0.weightedY / fadeStats0.totalInkWeight;
    const double meanY12 = fadeStats12.weightedY / fadeStats12.totalInkWeight;
    EXPECT_NEAR(meanY12 - meanY0, 6.0, 1.5); // weight=0.5 => (1 - 0.5) * 12 = +6px

    // Decoupled pause fade: during a <wait> at grapheme 1 with fade=3, advancing pause extraFade
    // completes grapheme 0's fade/slide without revealing grapheme 1.
    auto renderWithParams = [&](const skia_text::Paragraph::RevealParams& params) {
        SkBitmap bmp;
        bmp.allocN32Pixels(320, 120);
        bmp.eraseColor(SK_ColorWHITE);
        SkCanvas canvas(bmp);
        p->paintRevealed(&canvas, 10.0f, 10.0f, params);
        return bmp;
    };

    const skia_text::Paragraph::RevealPauseSegment pauseAt1{1.0f, 2.0f};
    skia_text::Paragraph::RevealParams waitSettledParams;
    waitSettledParams.revealedGraphemes = 1.0f;
    waitSettledParams.fadeGraphemes = 3.0f;
    waitSettledParams.fadeOffsetY = 12.0f;
    waitSettledParams.pauses = &pauseAt1;
    waitSettledParams.pauseCount = 1;
    const auto bmpWaitSettled = renderWithParams(waitSettledParams);
    EXPECT_TRUE(BitmapsEqual(bmpWaitSettled, bmp1));

    // Also verify Unity render submission forwards settledGraphemes & revealPauses identically.
    MilestroUnityDrawCommand pauseCmd;
    pauseCmd.kind = static_cast<int32_t>(MilestroUnityDrawCommandKind::Paragraph);
    pauseCmd.resource = p.get();
    pauseCmd.x = 10.0f;
    pauseCmd.y = 10.0f;
    pauseCmd.revealedGraphemes = 1.0f;
    pauseCmd.fadeGraphemes = 3.0f;
    pauseCmd.fadeOffsetY = 12.0f;
    pauseCmd.revealPauseCount = 1;
    pauseCmd.revealPauses[0] = {1.0f, 2.0f};

    MilestroUnityRenderSubmission pauseSub;
    pauseSub.abiVersion = kMilestroUnityRenderPayloadAbiVersion;
    pauseSub.structSize = kMilestroUnityRenderSubmissionSize;
    pauseSub.target.abiVersion = kMilestroUnityRenderPayloadAbiVersion;
    pauseSub.target.structSize = kMilestroUnityRenderTargetPayloadSize;
    pauseSub.target.effectiveScale = 1.0f;
    pauseSub.target.deviceEpoch = 1;
    pauseSub.target.clearBeforeDraw = 0;
    pauseSub.commands = &pauseCmd;
    pauseSub.commandCount = 1;

    SkBitmap bmpSubPause;
    bmpSubPause.allocN32Pixels(320, 120);
    bmpSubPause.eraseColor(SK_ColorWHITE);
    {
        SkCanvas canvas(bmpSubPause);
        milestro::unity_render::DrawSubmission(&canvas, pauseSub);
    }
    EXPECT_TRUE(BitmapsEqual(bmpSubPause, bmp1));
}

TEST_F(Phase2TypographyTest, P2_1_PaintRevealedVerticalCAbiAndUnitySubmission) {
    auto p = BuildParagraph(
            "あ12漢",
            300.0f,
            [](milestro_text::ParagraphStyle& ps) {
                ps.setWritingMode(skia_text::WritingMode::kVerticalRl);
            },
            {},
            [](milestro_text::ParagraphBuilder& b) {
                // "12" at UTF-8 [3, 5) as tate-chu-yoko; "漢" at [5, 8) with ruby
                b.addTateChuYoko(3, 5);
                b.addRuby(5, 8, "かん", 6);
            });
    ASSERT_EQ(p->getGraphemeCount(), 4u);

    milestro::skia::Canvas c0(200, 240, nullptr);
    milestro::skia::Canvas c2(200, 240, nullptr);
    milestro::skia::Canvas cFull(200, 240, nullptr);
    milestro::skia::Canvas cNormal(200, 240, nullptr);
    c0.unwrap()->clear(SK_ColorWHITE);
    c2.unwrap()->clear(SK_ColorWHITE);
    cFull.unwrap()->clear(SK_ColorWHITE);
    cNormal.unwrap()->clear(SK_ColorWHITE);

    ASSERT_EQ(MilestroSkiaTextlayoutParagraphPaintRevealed(p.get(), &c0, 10, 10, 0.0f, 0.0f, 0.0f),
              MILESTRO_API_RET_OK);
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphPaintRevealed(p.get(), &c2, 10, 10, 2.0f, 0.0f, 0.0f),
              MILESTRO_API_RET_OK);
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphPaintRevealed(p.get(), &cFull, 10, 10, 4.0f, 0.0f, 0.0f),
              MILESTRO_API_RET_OK);
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphPaint(p.get(), &cNormal, 10, 10), MILESTRO_API_RET_OK);

    SkBitmap b0, b2, bFull, bNormal;
    b0.allocN32Pixels(200, 240);
    b2.allocN32Pixels(200, 240);
    bFull.allocN32Pixels(200, 240);
    bNormal.allocN32Pixels(200, 240);
    ASSERT_TRUE(c0.unwrap()->readPixels(b0, 0, 0));
    ASSERT_TRUE(c2.unwrap()->readPixels(b2, 0, 0));
    ASSERT_TRUE(cFull.unwrap()->readPixels(bFull, 0, 0));
    ASSERT_TRUE(cNormal.unwrap()->readPixels(bNormal, 0, 0));

    EXPECT_EQ(AnalyzeBitmap(b0).nonWhitePixels, 0u);
    EXPECT_GT(AnalyzeBitmap(b2).nonWhitePixels, 0u);
    EXPECT_GT(AnalyzeBitmap(bFull).nonWhitePixels, AnalyzeBitmap(b2).nonWhitePixels);
    EXPECT_TRUE(BitmapsEqual(bFull, bNormal));

    // Verify Unity render submission command dispatches paintRevealed when revealedGraphemes >= 0
    MilestroUnityDrawCommand cmd;
    cmd.kind = static_cast<int32_t>(MilestroUnityDrawCommandKind::Paragraph);
    cmd.resource = p.get();
    cmd.x = 10.0f;
    cmd.y = 10.0f;
    cmd.revealedGraphemes = 0.0f;
    cmd.fadeGraphemes = 0.0f;
    cmd.fadeOffsetY = 0.0f;

    MilestroUnityRenderSubmission sub;
    sub.abiVersion = kMilestroUnityRenderPayloadAbiVersion;
    sub.structSize = kMilestroUnityRenderSubmissionSize;
    sub.target.abiVersion = kMilestroUnityRenderPayloadAbiVersion;
    sub.target.structSize = kMilestroUnityRenderTargetPayloadSize;
    sub.target.effectiveScale = 1.0f;
    sub.target.deviceEpoch = 1;
    sub.target.clearBeforeDraw = 0;
    sub.commands = &cmd;
    sub.commandCount = 1;

    SkBitmap subBmp0, subBmp2;
    subBmp0.allocN32Pixels(200, 240);
    subBmp0.eraseColor(SK_ColorWHITE);
    {
        SkCanvas skc(subBmp0);
        milestro::unity_render::DrawSubmission(&skc, sub);
    }
    EXPECT_EQ(AnalyzeBitmap(subBmp0).nonWhitePixels, 0u);

    cmd.revealedGraphemes = 2.0f;
    subBmp2.allocN32Pixels(200, 240);
    subBmp2.eraseColor(SK_ColorWHITE);
    {
        SkCanvas skc(subBmp2);
        milestro::unity_render::DrawSubmission(&skc, sub);
    }
    EXPECT_TRUE(BitmapsEqual(subBmp2, b2));
}

// ============================================================================
// P2.3 — text-box-trim, LeadingDistribution, Head / Middle / Tail Ellipsis
// ============================================================================

TEST_F(Phase2TypographyTest, P2_3_CAbiRoundTripsAndValidatesAllParagraphStyleProperties) {
    milestro_text::ParagraphStyle* ps = nullptr;
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphStyleCreate(ps), MILESTRO_API_RET_OK);
    ASSERT_NE(ps, nullptr);

    int32_t v = -1;
    float ratio = -1.0f;
    int32_t over = -1, under = -1;

    // Defaults
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleGetEllipsisPosition(ps, v), MILESTRO_API_RET_OK);
    EXPECT_EQ(v, 0);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleGetEllipsisMiddleRatio(ps, ratio), MILESTRO_API_RET_OK);
    EXPECT_FLOAT_EQ(ratio, 0.5f);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleGetLeadingDistribution(ps, v), MILESTRO_API_RET_OK);
    EXPECT_EQ(v, 0);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleGetTextBoxTrim(ps, v), MILESTRO_API_RET_OK);
    EXPECT_EQ(v, 0);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleGetTextBoxEdge(ps, over, under), MILESTRO_API_RET_OK);
    EXPECT_EQ(over, 0);
    EXPECT_EQ(under, 0);

    // Valid updates & clamping
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetEllipsisPosition(ps, 2), MILESTRO_API_RET_OK);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleGetEllipsisPosition(ps, v), MILESTRO_API_RET_OK);
    EXPECT_EQ(v, 2);

    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetEllipsisMiddleRatio(ps, 1.8f), MILESTRO_API_RET_OK);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleGetEllipsisMiddleRatio(ps, ratio), MILESTRO_API_RET_OK);
    EXPECT_FLOAT_EQ(ratio, 1.0f);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetEllipsisMiddleRatio(ps, -0.4f), MILESTRO_API_RET_OK);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleGetEllipsisMiddleRatio(ps, ratio), MILESTRO_API_RET_OK);
    EXPECT_FLOAT_EQ(ratio, 0.0f);

    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetLeadingDistribution(ps, 1), MILESTRO_API_RET_OK);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleGetLeadingDistribution(ps, v), MILESTRO_API_RET_OK);
    EXPECT_EQ(v, 1);

    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetTextBoxTrim(ps, 3), MILESTRO_API_RET_OK);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleGetTextBoxTrim(ps, v), MILESTRO_API_RET_OK);
    EXPECT_EQ(v, 3);

    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetTextBoxEdge(ps, 1, 1), MILESTRO_API_RET_OK);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleGetTextBoxEdge(ps, over, under), MILESTRO_API_RET_OK);
    EXPECT_EQ(over, 1);
    EXPECT_EQ(under, 1);

    // Out-of-range rejections
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetEllipsisPosition(ps, 3), MILESTRO_API_RET_FAILED);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetEllipsisMiddleRatio(ps, std::numeric_limits<float>::quiet_NaN()),
              MILESTRO_API_RET_FAILED);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetLeadingDistribution(ps, 2), MILESTRO_API_RET_FAILED);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetTextBoxTrim(ps, 4), MILESTRO_API_RET_FAILED);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetTextBoxEdge(ps, 4, 0), MILESTRO_API_RET_FAILED);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetTextBoxEdge(ps, 0, 3), MILESTRO_API_RET_FAILED);

    ASSERT_EQ(MilestroSkiaTextlayoutParagraphStyleDestroy(ps), MILESTRO_API_RET_OK);
}

TEST_F(Phase2TypographyTest, P2_3_TextBoxTrimAndLeadingDistributionAdjustVerticalMetricsAndProtectRuby) {
    auto pNone = BuildParagraph("Hello\nWorld", 400.0f, {}, [](auto& ts) {
        ts.setHeightOverride(true);
        ts.setHeight(2.0f);
    });
    auto pTrimStartCap = BuildParagraph(
            "Hello\nWorld",
            400.0f,
            [](auto& ps) {
                ps.setTextBoxTrim(skia_text::TextBoxTrim::kTrimStart);
                ps.setTextBoxEdge(skia_text::TextOverEdge::kCap, skia_text::TextUnderEdge::kText);
            },
            [](auto& ts) {
                ts.setHeightOverride(true);
                ts.setHeight(2.0f);
            });
    auto pTrimStartEx = BuildParagraph(
            "Hello\nWorld",
            400.0f,
            [](auto& ps) {
                ps.setTextBoxTrim(skia_text::TextBoxTrim::kTrimStart);
                ps.setTextBoxEdge(skia_text::TextOverEdge::kEx, skia_text::TextUnderEdge::kText);
            },
            [](auto& ts) {
                ts.setHeightOverride(true);
                ts.setHeight(2.0f);
            });
    auto pTrimBothCapAlpha = BuildParagraph(
            "Hello\nWorld",
            400.0f,
            [](auto& ps) {
                ps.setTextBoxTrim(skia_text::TextBoxTrim::kTrimBoth);
                ps.setTextBoxEdge(skia_text::TextOverEdge::kCap, skia_text::TextUnderEdge::kAlphabetic);
            },
            [](auto& ts) {
                ts.setHeightOverride(true);
                ts.setHeight(2.0f);
            });

    EXPECT_LT(pTrimStartCap->getHeight(), pNone->getHeight());
    EXPECT_LT(pTrimStartEx->getHeight(), pTrimStartCap->getHeight());
    EXPECT_LT(pTrimBothCapAlpha->getHeight(), pTrimStartCap->getHeight());

    milestro_text::Paragraph::LineMetricsResult lmNone, lmTrim;
    ASSERT_TRUE(pNone->getLineMetricsAt(0, lmNone));
    ASSERT_TRUE(pTrimStartCap->getLineMetricsAt(0, lmTrim));
    const float heightReduction = pNone->getHeight() - pTrimStartCap->getHeight();
    EXPECT_NEAR(lmNone.baseline - lmTrim.baseline, heightReduction, 0.1f);

    // Above-ruby protection: TrimBoth with kCap must not clip above-ruby annotation above y = 0
    auto pRubyTrim = BuildParagraph(
            "漢字",
            400.0f,
            [](auto& ps) {
                ps.setTextBoxTrim(skia_text::TextBoxTrim::kTrimBoth);
                ps.setTextBoxEdge(skia_text::TextOverEdge::kCap, skia_text::TextUnderEdge::kIdeographic);
            },
            {},
            [](auto& b) {
                b.addRuby(0, 6, "かんじ", 9);
            });
    SkRect minRubyY = SkRect::MakeEmpty();
    pRubyTrim->unwrap()->visit([&](int, const skia_text::Paragraph::VisitorInfo* info) {
        if (info == nullptr || (info->flags & skia_text::Paragraph::kRubyAnnotation_VisitorFlag) == 0) {
            return;
        }
        for (int i = 0; i < info->count; ++i) {
            SkRect gb = info->font.getBounds(info->glyphs[i], nullptr);
            gb.offset(info->origin + info->positions[i]);
            minRubyY.join(gb);
        }
    });
    EXPECT_FALSE(minRubyY.isEmpty());
    EXPECT_GE(minRubyY.top(), -0.5f);

    // LeadingDistribution::kEven changes baseline compared to kProportional when line-height > 1
    auto pProp = BuildParagraph(
            "Ag",
            400.0f,
            [](auto& ps) {
                ps.setLeadingDistribution(skia_text::LeadingDistribution::kProportional);
            },
            [](auto& ts) {
                ts.setHeightOverride(true);
                ts.setHeight(3.0f);
            });
    auto pEven = BuildParagraph(
            "Ag",
            400.0f,
            [](auto& ps) {
                ps.setLeadingDistribution(skia_text::LeadingDistribution::kEven);
            },
            [](auto& ts) {
                ts.setHeightOverride(true);
                ts.setHeight(3.0f);
            });
    milestro_text::Paragraph::LineMetricsResult lmProp, lmEven;
    ASSERT_TRUE(pProp->getLineMetricsAt(0, lmProp));
    ASSERT_TRUE(pEven->getLineMetricsAt(0, lmEven));
    EXPECT_NEAR(pProp->getHeight(), pEven->getHeight(), 0.5f);
    // verify half-leading matches TextStyle::setHalfLeading(true)
    auto pHalf = BuildParagraph("Ag", 400.0f, {}, [](auto& ts) {
        ts.setHeightOverride(true);
        ts.setHeight(3.0f);
        ts.setHalfLeading(true);
    });
    milestro_text::Paragraph::LineMetricsResult lmHalf;
    ASSERT_TRUE(pHalf->getLineMetricsAt(0, lmHalf));
    EXPECT_NEAR(lmEven.baseline, lmHalf.baseline, 0.05f);
}

TEST_F(Phase2TypographyTest, P2_3_HeadMiddleAndTailEllipsisHorizontalAndVertical) {
    const std::string ascii = "ABCDEFGHIJKLMNOP";
    auto makeHoriz = [&](skia_text::EllipsisPosition pos) {
        return BuildParagraph(ascii, 140.0f, [pos](auto& ps) {
            ps.setMaxLines(1);
            ps.setEllipsis(SkString("..."));
            ps.setEllipsisPosition(pos);
            ps.setEllipsisMiddleRatio(0.5f);
        });
    };

    auto hEnd = makeHoriz(skia_text::EllipsisPosition::kEnd);
    auto hStart = makeHoriz(skia_text::EllipsisPosition::kStart);
    auto hMid = makeHoriz(skia_text::EllipsisPosition::kMiddle);

    milestro_text::Paragraph::GlyphInfoResult gi0, giMid, giLast;
    // kEnd: start kept, end elided
    EXPECT_TRUE(hEnd->getGlyphInfoAtUtf16(0, gi0));
    EXPECT_FALSE(hEnd->getGlyphInfoAtUtf16(15, giLast));

    // kStart: start elided, end kept and shifted right after leading "..."
    EXPECT_FALSE(hStart->getGlyphInfoAtUtf16(0, gi0));
    ASSERT_TRUE(hStart->getGlyphInfoAtUtf16(15, giLast));
    EXPECT_GT(giLast.bounds.left(), 20.0f);

    // kMiddle: both start and end kept, middle elided, 2 disjoint range boxes
    ASSERT_TRUE(hMid->getGlyphInfoAtUtf16(0, gi0));
    EXPECT_FALSE(hMid->getGlyphInfoAtUtf16(8, giMid));
    ASSERT_TRUE(hMid->getGlyphInfoAtUtf16(15, giLast));
    EXPECT_GT(giLast.bounds.left(), gi0.bounds.right() + 10.0f);

    const auto midBoxes = hMid->unwrap()->getRectsForRange(0,
                                                           16,
                                                           skia_text::RectHeightStyle::kTight,
                                                           skia_text::RectWidthStyle::kTight);
    ASSERT_EQ(midBoxes.size(), 2u);
    EXPECT_LT(midBoxes[0].rect.right(), midBoxes[1].rect.left());

    auto expectTrailingGlyphPainted = [](milestro_text::Paragraph* para,
                                         const milestro_text::Paragraph::GlyphInfoResult& trailing) {
        SkBitmap bmp;
        bmp.allocN32Pixels(180, 60);
        bmp.eraseColor(SK_ColorWHITE);
        SkCanvas canvas(bmp);
        para->paint(&canvas, 0, 0);

        const int x0 = std::max(0, static_cast<int>(std::floor(trailing.bounds.left())));
        const int x1 = std::min(bmp.width(), static_cast<int>(std::ceil(trailing.bounds.right())));
        const int y0 = std::max(0, static_cast<int>(std::floor(trailing.bounds.top())));
        const int y1 = std::min(bmp.height(), static_cast<int>(std::ceil(trailing.bounds.bottom())));
        bool hasInkInTrailingGlyph = false;
        for (int y = y0; y < y1 && !hasInkInTrailingGlyph; ++y) {
            for (int x = x0; x < x1; ++x) {
                if (bmp.getColor(x, y) != SK_ColorWHITE) {
                    hasInkInTrailingGlyph = true;
                    break;
                }
            }
        }
        EXPECT_TRUE(hasInkInTrailingGlyph);
    };
    milestro_text::Paragraph::GlyphInfoResult giStartLast;
    ASSERT_TRUE(hStart->getGlyphInfoAtUtf16(15, giStartLast));
    expectTrailingGlyphPainted(hStart.get(), giStartLast);
    expectTrailingGlyphPainted(hMid.get(), giLast);

    // Vertical kStart & kMiddle
    const std::string kana = "あいうえおかきくけこ";
    auto makeVert = [&](skia_text::EllipsisPosition pos, skia_text::WritingMode wm) {
        return BuildParagraph(kana, 150.0f, [pos, wm](auto& ps) {
            ps.setWritingMode(wm);
            ps.setMaxLines(1);
            ps.setEllipsis(SkString("…"));
            ps.setEllipsisPosition(pos);
            ps.setEllipsisMiddleRatio(0.5f);
        });
    };

    for (auto wm: {skia_text::WritingMode::kVerticalRl, skia_text::WritingMode::kVerticalLr}) {
        auto vStart = makeVert(skia_text::EllipsisPosition::kStart, wm);
        auto vMid = makeVert(skia_text::EllipsisPosition::kMiddle, wm);

        EXPECT_TRUE(
                vStart->unwrap()
                        ->getRectsForRange(0, 1, skia_text::RectHeightStyle::kTight, skia_text::RectWidthStyle::kTight)
                        .empty());
        const auto vStartTail = vStart->unwrap()->getRectsForRange(9,
                                                                   10,
                                                                   skia_text::RectHeightStyle::kTight,
                                                                   skia_text::RectWidthStyle::kTight);
        ASSERT_EQ(vStartTail.size(), 1u);
        EXPECT_GT(vStartTail[0].rect.top(), 20.0f);

        const auto vMidAll = vMid->unwrap()->getRectsForRange(0,
                                                              10,
                                                              skia_text::RectHeightStyle::kTight,
                                                              skia_text::RectWidthStyle::kTight);
        ASSERT_EQ(vMidAll.size(), 2u);
        EXPECT_LT(vMidAll[0].rect.bottom(), vMidAll[1].rect.top());

        SkBitmap bmp;
        bmp.allocN32Pixels(120, 180);
        bmp.eraseColor(SK_ColorWHITE);
        SkCanvas canvas(bmp);
        vMid->paint(&canvas, 10, 10);
        EXPECT_GT(AnalyzeBitmap(bmp).nonWhitePixels, 0u);
    }
}

// ============================================================================
// P2.4 — BudouX auto-phrase, word-break, line-break, balance/pretty, hanging
// ============================================================================

TEST_F(Phase2TypographyTest, P2_4_CAbiRoundTripsAndValidatesLineBreakingProperties) {
    milestro_text::ParagraphStyle* ps = nullptr;
    ASSERT_EQ(MilestroSkiaTextlayoutParagraphStyleCreate(ps), MILESTRO_API_RET_OK);

    int32_t v = -1;
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetWordBreak(ps, 3), MILESTRO_API_RET_OK);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleGetWordBreak(ps, v), MILESTRO_API_RET_OK);
    EXPECT_EQ(v, 3);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetWordBreak(ps, 4), MILESTRO_API_RET_FAILED);

    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetLineBreakStrictness(ps, 3), MILESTRO_API_RET_OK);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleGetLineBreakStrictness(ps, v), MILESTRO_API_RET_OK);
    EXPECT_EQ(v, 3);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetLineBreakStrictness(ps, -1), MILESTRO_API_RET_FAILED);

    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetTextWrapMode(ps, 2), MILESTRO_API_RET_OK);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleGetTextWrapMode(ps, v), MILESTRO_API_RET_OK);
    EXPECT_EQ(v, 2);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetTextWrapMode(ps, 3), MILESTRO_API_RET_FAILED);

    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetHangingPunctuation(ps, 7), MILESTRO_API_RET_OK);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleGetHangingPunctuation(ps, v), MILESTRO_API_RET_OK);
    EXPECT_EQ(v, 7);
    EXPECT_EQ(MilestroSkiaTextlayoutParagraphStyleSetHangingPunctuation(ps, 8), MILESTRO_API_RET_FAILED);

    ASSERT_EQ(MilestroSkiaTextlayoutParagraphStyleDestroy(ps), MILESTRO_API_RET_OK);
}

TEST_F(Phase2TypographyTest, P2_4_BudouXAutoPhraseSegmentsJapaneseAndChineseAndEmergencyBreaks) {
    // Japanese: "今日は天気がいいですね" -> bunsetsu: "今日は" (3) | "天気が" (3) | "いいですね" (5)
    // At width = 5 * 32px = 160px:
    //   kNormal puts 5 chars "今日は天気" on line 0 and orphans particle "が..." at start of line 1!
    //   kAutoPhrase breaks after "今日は" (3 chars) so line 1 starts cleanly with "天気が"!
    const std::string jaText = "今日は天気がいいですね";
    auto jaNormal = BuildParagraph(jaText, 162.0f);
    auto jaPhrase = BuildParagraph(jaText, 162.0f, [](auto& ps) {
        ps.setWordBreakMode(skia_text::WordBreakMode::kAutoPhrase);
    });

    milestro_text::Paragraph::LineMetricsResult lmNormal0, lmPhrase0;
    ASSERT_TRUE(jaNormal->getLineMetricsAt(0, lmNormal0));
    ASSERT_TRUE(jaPhrase->getLineMetricsAt(0, lmPhrase0));
    EXPECT_EQ(lmNormal0.endUtf16, 5u); // "今日は天気" (splits "天気が"!)
    EXPECT_EQ(lmPhrase0.endUtf16, 3u); // "今日は" (keeps "天気が" intact!)

    // Chinese: "我们在公园里散步" -> "我们" (2) | "在..." (breaks before preposition "在", keeps "我们" together)
    // At width = 3 * 32px = 98px:
    //   kNormal puts 3 chars "我们在" on line 0
    //   kAutoPhrase breaks before "在" or keeps phrase intact
    const std::string zhText = "我们在公园里散步";
    auto zhPhrase = BuildParagraph(
            zhText,
            100.0f,
            [](auto& ps) {
                ps.setWordBreakMode(skia_text::WordBreakMode::kAutoPhrase);
            },
            [](auto& ts) {
                ts.setLocale(SkString("zh-Hans"));
            });
    milestro_text::Paragraph::LineMetricsResult lmZh0;
    ASSERT_TRUE(zhPhrase->getLineMetricsAt(0, lmZh0));
    EXPECT_EQ(lmZh0.endUtf16, 2u); // "我们"

    // Emergency break when a single compound phrase exceeds the entire container width/height
    const std::string longCompound = "東京都千代田区永田町";
    auto narrowHoriz = BuildParagraph(longCompound, 105.0f, [](auto& ps) {
        ps.setWordBreakMode(skia_text::WordBreakMode::kAutoPhrase);
    });
    EXPECT_GE(narrowHoriz->getLineCount(), 3u);
    EXPECT_LE(narrowHoriz->getLongestLine(), 110.0f);

    auto narrowVert = BuildParagraph(longCompound, 105.0f, [](auto& ps) {
        ps.setWritingMode(skia_text::WritingMode::kVerticalRl);
        ps.setWordBreakMode(skia_text::WordBreakMode::kAutoPhrase);
    });
    EXPECT_GE(narrowVert->getLayoutMetrics().columns.size(), 3u);
    EXPECT_LE(narrowVert->getLayoutMetrics().longestInlineExtent, 110.0f);
}

TEST_F(Phase2TypographyTest, P2_4_WordBreakKeepAllBreakAllAndLineBreakStrictness) {
    // kBreakAll wraps long URL without overflowing narrow box
    const std::string url = "https://milestro.example.com/very/long/unbroken/identifier_path";
    auto pBreakAll = BuildParagraph(url, 150.0f, [](auto& ps) {
        ps.setWordBreakMode(skia_text::WordBreakMode::kBreakAll);
    });
    EXPECT_GE(pBreakAll->getLineCount(), 4u);
    EXPECT_LE(pBreakAll->getLongestLine(), 155.0f);

    // kKeepAll does not break inside CJK run when space break exists before it
    const std::string cjkWords = "東京 大阪名古屋";
    auto pKeepAll = BuildParagraph(cjkWords, 140.0f, [](auto& ps) {
        ps.setWordBreakMode(skia_text::WordBreakMode::kKeepAll);
    });
    milestro_text::Paragraph::LineMetricsResult lmKeep0;
    ASSERT_TRUE(pKeepAll->getLineMetricsAt(0, lmKeep0));
    EXPECT_LE(lmKeep0.endExcludingWhitespaceUtf16, 2u); // breaks at space after "東京"

    // LineBreakStrictness: small kana 'っ' after 4 kana at width = 4 * 32px = 130px
    // "あいうえっ" -> 5 chars. At width = 132px (fits 4 chars):
    //   kLoose permits breaking before 'っ', so line 0 = "あいうえ" (4), line 1 = "っ" (1)
    //   kStrict forbids breaking before 'っ', so line 0 = "あいう" (3), line 1 = "えっ" (2)
    const std::string smallKana = "あいうえっ";
    auto pLoose = BuildParagraph(smallKana, 132.0f, [](auto& ps) {
        ps.setLineBreakStrictness(skia_text::LineBreakStrictness::kLoose);
    });
    auto pStrict = BuildParagraph(smallKana, 132.0f, [](auto& ps) {
        ps.setLineBreakStrictness(skia_text::LineBreakStrictness::kStrict);
    });
    milestro_text::Paragraph::LineMetricsResult lmLoose0, lmStrict0;
    ASSERT_TRUE(pLoose->getLineMetricsAt(0, lmLoose0));
    ASSERT_TRUE(pStrict->getLineMetricsAt(0, lmStrict0));
    EXPECT_EQ(lmLoose0.endUtf16, 4u);
    EXPECT_EQ(lmStrict0.endUtf16, 3u);
}

TEST_F(Phase2TypographyTest, P2_4_TextWrapBalancePrettyAndHangingPunctuation) {
    // kBalance: 6 equal-width CJK/space groups at width fitting 5 groups -> greedy gives 5 + 1,
    // balance gives 3 + 3 while preserving Center alignment around container width!
    const std::string headline = "AA BB CC DD EE FF";
    const float oneLineW = BuildParagraph(headline, 2000.0f)->getMaxIntrinsicWidth();
    const float wrapWidth = oneLineW * 0.86f; // fits 5 tokens on line 0, 1 token on line 1

    auto pGreedy = BuildParagraph(
            headline,
            wrapWidth,
            [](auto& ps) {
                ps.setTextAlign(skia_text::TextAlign::kCenter);
                ps.setTextWrapMode(skia_text::TextWrapMode::kWrap);
            },
            [](auto& ts) {
                ts.setLocale(SkString("en"));
            });

    auto pBalanced = BuildParagraph(
            headline,
            wrapWidth,
            [](auto& ps) {
                ps.setTextAlign(skia_text::TextAlign::kCenter);
                ps.setTextWrapMode(skia_text::TextWrapMode::kBalance);
            },
            [](auto& ts) {
                ts.setLocale(SkString("en"));
            });

    ASSERT_EQ(pGreedy->getLineCount(), 2u);
    ASSERT_EQ(pBalanced->getLineCount(), 2u);
    milestro_text::Paragraph::LineMetricsResult g0, g1, b0, b1;
    ASSERT_TRUE(pGreedy->getLineMetricsAt(0, g0));
    ASSERT_TRUE(pGreedy->getLineMetricsAt(1, g1));
    ASSERT_TRUE(pBalanced->getLineMetricsAt(0, b0));
    ASSERT_TRUE(pBalanced->getLineMetricsAt(1, b1));
    EXPECT_LT(std::abs(b0.width - b1.width), std::abs(g0.width - g1.width));
    // Verify centered around true container wrapWidth (not narrowed search width!)
    EXPECT_NEAR(b0.left + b0.width * 0.5f, wrapWidth * 0.5f, 2.0f);

    // kPretty: avoids 1-word short orphan on the final line
    const std::string body = "alpha beta gamma delta epsilon go";
    const float bodyFullW = BuildParagraph(body, 2000.0f)->getMaxIntrinsicWidth();
    const float orphanTriggerW = bodyFullW * 0.94f; // greedy leaves tiny "go" alone on line 1
    auto pBodyGreedy = BuildParagraph(
            body,
            orphanTriggerW,
            [](auto& ps) {
                ps.setTextWrapMode(skia_text::TextWrapMode::kWrap);
            },
            [](auto& ts) {
                ts.setLocale(SkString("en"));
            });
    auto pBodyPretty = BuildParagraph(
            body,
            orphanTriggerW,
            [](auto& ps) {
                ps.setTextWrapMode(skia_text::TextWrapMode::kPretty);
            },
            [](auto& ts) {
                ts.setLocale(SkString("en"));
            });

    ASSERT_EQ(pBodyGreedy->getLineCount(), 2u);
    ASSERT_EQ(pBodyPretty->getLineCount(), 2u);
    milestro_text::Paragraph::LineMetricsResult pg1, pp1;
    ASSERT_TRUE(pBodyGreedy->getLineMetricsAt(1, pg1));
    ASSERT_TRUE(pBodyPretty->getLineMetricsAt(1, pp1));
    EXPECT_GT(pp1.width, pg1.width) << "kPretty should pull an earlier word onto line 1 to avoid orphan";

    // HangingPunctuation: kHangingFirst shifts opening bracket left (< 0),
    // kHangingAllowEnd lets closing stop hang outside right edge without premature wrap
    auto pHangFirst = BuildParagraph("「あいうえお」", 300.0f, [](auto& ps) {
        ps.setHangingPunctuation(skia_text::HangingPunctuationFlags::kHangingFirst);
    });
    milestro_text::Paragraph::LineMetricsResult lmHang0;
    ASSERT_TRUE(pHangFirst->getLineMetricsAt(0, lmHang0));
    EXPECT_LT(lmHang0.left, -5.0f);

    const float fourKanaW = BuildParagraph("あいうえ", 1000.0f)->getMaxIntrinsicWidth() + 1.0f;
    auto pNoHangEnd = BuildParagraph("あいうえ。かきく", fourKanaW);
    auto pHangEnd = BuildParagraph("あいうえ。かきく", fourKanaW, [](auto& ps) {
        ps.setHangingPunctuation(skia_text::HangingPunctuationFlags::kHangingAllowEnd);
    });
    milestro_text::Paragraph::LineMetricsResult lmNoHangEnd0, lmHangEnd0;
    ASSERT_TRUE(pNoHangEnd->getLineMetricsAt(0, lmNoHangEnd0));
    ASSERT_TRUE(pHangEnd->getLineMetricsAt(0, lmHangEnd0));
    EXPECT_EQ(lmNoHangEnd0.endUtf16, 3u); // "。" pulls "え。" onto line 1 without hanging
    EXPECT_EQ(lmHangEnd0.endUtf16, 5u);   // "あいうえ。" stays on line 0 with "。" hanging!
}

// ============================================================================
// P2.7 — vertical-lr, Dual-Side Ruby, Rich <rt> Runs, Overhang Clamping
// ============================================================================

TEST_F(Phase2TypographyTest, P2_7_VerticalLrProgressesLeftToRightWithAccurateHitTestingAndRects) {
    auto pRl = BuildParagraph("あい\nうえ\nおか", 200.0f, [](auto& ps) {
        ps.setWritingMode(skia_text::WritingMode::kVerticalRl);
    });
    auto pLr = BuildParagraph("あい\nうえ\nおか", 200.0f, [](auto& ps) {
        ps.setWritingMode(skia_text::WritingMode::kVerticalLr);
    });

    EXPECT_TRUE(pLr->isVertical());
    EXPECT_EQ(pLr->getWritingMode(), skia_text::WritingMode::kVerticalLr);

    const auto& mRl = pRl->getLayoutMetrics();
    const auto& mLr = pLr->getLayoutMetrics();
    ASSERT_EQ(mRl.columns.size(), 3u);
    ASSERT_EQ(mLr.columns.size(), 3u);
    EXPECT_EQ(mLr.writingMode, skia_text::WritingMode::kVerticalLr);

    // vertical-rl: col 0 is rightmost, col 2 is leftmost (0)
    EXPECT_GT(mRl.columns[0].physicalBounds.left(), mRl.columns[1].physicalBounds.left());
    EXPECT_NEAR(mRl.columns[2].physicalBounds.left(), 0.0f, 0.01f);

    // vertical-lr: col 0 is leftmost (0), col 1 is to the right of col 0, col 2 is rightmost!
    EXPECT_NEAR(mLr.columns[0].physicalBounds.left(), 0.0f, 0.01f);
    EXPECT_NEAR(mLr.columns[1].physicalBounds.left(), mLr.columns[0].physicalBounds.right(), 0.01f);
    EXPECT_NEAR(mLr.columns[2].physicalBounds.left(), mLr.columns[1].physicalBounds.right(), 0.01f);

    // Hit-testing in column 0 (leftmost) vs column 2 (rightmost) in vertical-lr
    int32_t pos0 = -1, aff0 = 0, pos2 = -1, aff2 = 0;
    ASSERT_TRUE(pLr->getGlyphPositionAtCoordinate(mLr.columns[0].physicalBounds.centerX(), 10.0f, pos0, aff0));
    ASSERT_TRUE(pLr->getGlyphPositionAtCoordinate(mLr.columns[2].physicalBounds.centerX(), 10.0f, pos2, aff2));
    EXPECT_LT(pos0, 2);
    EXPECT_GE(pos2, 6);

    // Caret / UTF-16 position in vertical-lr uses left edge as block-start
    SkPoint pt0;
    ASSERT_TRUE(pLr->getPositionAtUtf16(0, pt0));
    EXPECT_NEAR(pt0.x(), mLr.columns[0].physicalBounds.left(), 0.5f);
}

TEST_F(Phase2TypographyTest, P2_7_DualSideRubyInHorizontalAndVerticalAndSameSideOverlapRejection) {
    // 1. Horizontal dual-side ruby (Above + Below on "漢字")
    auto hSingle = BuildParagraph("漢字", 300.0f, {}, {}, [](auto& b) {
        milestro_text::RubyStyle rs;
        rs.position = milestro_text::RubyPosition::Above;
        b.addRuby(0, 6, "かんじ", 9, rs);
    });
    auto hDual = BuildParagraph("漢字", 300.0f, {}, {}, [](auto& b) {
        milestro_text::RubyStyle above;
        above.position = milestro_text::RubyPosition::Above;
        milestro_text::RubyStyle below;
        below.position = milestro_text::RubyPosition::Below;
        b.addRuby(0, 6, "かんじ", 9, above);
        b.addRuby(0, 6, "KANJI", 5, below);
    });
    EXPECT_GT(hDual->getHeight(), hSingle->getHeight());

    // 2. Vertical dual-side ruby (Above = right of column, Below = left of column)
    for (auto wm: {skia_text::WritingMode::kVerticalRl, skia_text::WritingMode::kVerticalLr}) {
        auto vSingle = BuildParagraph(
                "漢字",
                300.0f,
                [wm](auto& ps) {
                    ps.setWritingMode(wm);
                },
                {},
                [](auto& b) {
                    milestro_text::RubyStyle above;
                    above.position = milestro_text::RubyPosition::Above;
                    b.addRuby(0, 6, "かんじ", 9, above);
                });
        auto vDual = BuildParagraph(
                "漢字",
                300.0f,
                [wm](auto& ps) {
                    ps.setWritingMode(wm);
                },
                {},
                [](auto& b) {
                    milestro_text::RubyStyle above;
                    above.position = milestro_text::RubyPosition::Above;
                    milestro_text::RubyStyle below;
                    below.position = milestro_text::RubyPosition::Below;
                    b.addRuby(0, 6, "かんじ", 9, above);
                    b.addRuby(0, 6, "KANJI", 5, below);
                });
        const auto& colSingle = vSingle->getLayoutMetrics().columns[0];
        const auto& colDual = vDual->getLayoutMetrics().columns[0];
        EXPECT_GT(colDual.blockThickness, colSingle.blockThickness);

        // Verify ruby ink appears on BOTH right (> baseline) and left (< baseline) of column!
        bool hasRightRuby = false;
        bool hasLeftRuby = false;
        vDual->unwrap()->extendedVisit([&](int, const skia_text::Paragraph::ExtendedVisitorInfo* info) {
            if (info == nullptr || (info->flags & skia_text::Paragraph::kRubyAnnotation_VisitorFlag) == 0) {
                return;
            }
            if (info->origin.x() > colDual.physicalBaseline) {
                hasRightRuby = true;
            }
            if (info->origin.x() < colDual.physicalBaseline) {
                hasLeftRuby = true;
            }
        });
        EXPECT_TRUE(hasRightRuby);
        EXPECT_TRUE(hasLeftRuby);
    }

    // 3. Overlapping ruby on the SAME side must still be rejected
    EXPECT_THROW(
            {
                BuildParagraph("漢字", 300.0f, {}, {}, [](auto& b) {
                    milestro_text::RubyStyle below;
                    below.position = milestro_text::RubyPosition::Below;
                    b.addRuby(0, 6, "かんじ", 9, below);
                    b.addRuby(0, 3, "かん", 6, below);
                });
            },
            std::invalid_argument);
}

TEST_F(Phase2TypographyTest, P2_7_RichRtStyledRunsViaCAbiHorizontalAndVertical) {
    for (auto wm: {skia_text::WritingMode::kHorizontalTb, skia_text::WritingMode::kVerticalLr}) {
        milestro_text::ParagraphStyle ps;
        ps.setWritingMode(wm);
        auto ts = DefaultTextStyle(40.0f);
        ps.setTextStyle(&ts);

        milestro_text::ParagraphBuilder* builder = nullptr;
        ASSERT_EQ(MilestroSkiaTextlayoutParagraphBuilderCreate(builder, &ps), MILESTRO_API_RET_OK);
        const std::string base = "漢字";
        ASSERT_EQ(MilestroSkiaTextlayoutParagraphBuilderAddText(
                          builder,
                          reinterpret_cast<uint8_t*>(const_cast<char*>(base.data())),
                          base.size()),
                  MILESTRO_API_RET_OK);

        const char* r0 = "かん";
        const char* r1 = "じ";
        const uint8_t* runTexts[2] = {reinterpret_cast<const uint8_t*>(r0), reinterpret_cast<const uint8_t*>(r1)};
        const uint64_t runLengths[2] = {std::strlen(r0), std::strlen(r1)};
        const int32_t hasColors[2] = {1, 1};
        const uint32_t colorsArgb[2] = {0xFFFF0000u, 0xFF0000FFu};
        const int32_t fontWeights[2] = {700, 400};
        const int32_t fontSlants[2] = {0, 1};

        ASSERT_EQ(MilestroSkiaTextlayoutParagraphBuilderAddRubyWithRuns(builder,
                                                                        0,
                                                                        base.size(),
                                                                        runTexts,
                                                                        runLengths,
                                                                        hasColors,
                                                                        colorsArgb,
                                                                        fontWeights,
                                                                        fontSlants,
                                                                        2,
                                                                        nullptr,
                                                                        0.5f,
                                                                        2.0f,
                                                                        0, // Above
                                                                        1, // Center
                                                                        0, // None
                                                                        0  // PreserveBase
                                                                        ),
                  MILESTRO_API_RET_OK);

        milestro_text::Paragraph* rawP = nullptr;
        ASSERT_EQ(MilestroSkiaTextlayoutParagraphBuilderBuild(builder, rawP), MILESTRO_API_RET_OK);
        ASSERT_EQ(MilestroSkiaTextlayoutParagraphBuilderDestroy(builder), MILESTRO_API_RET_OK);
        OwnedParagraph p(rawP);
        p->layoutWithInlineExtent(300.0f);

        SkBitmap bmp;
        bmp.allocN32Pixels(240, 200);
        bmp.eraseColor(SK_ColorWHITE);
        SkCanvas canvas(bmp);
        p->paint(&canvas, 20.0f, 20.0f);

        const auto stats = AnalyzeBitmap(bmp);
        EXPECT_GT(stats.redPixels, 0u) << "Expected red pixels from first <rt> run";
        EXPECT_GT(stats.bluePixels, 0u) << "Expected blue pixels from second <rt> run";
    }
}

TEST_F(Phase2TypographyTest, P2_7_RubyOverhangClampsAgainstTallNeighborsAndAdjacentRubySpans) {
    // 1. Tall neighbor font ("大漢大" where outer "大" are 64px and inner "漢" is 32px with long Overhang::Allow ruby)
    {
        milestro_text::ParagraphStyle ps;
        auto baseTs = DefaultTextStyle(32.0f);
        auto bigTs = DefaultTextStyle(64.0f);
        ps.setTextStyle(&baseTs);
        milestro_text::ParagraphBuilder builder(&ps);

        const std::string big = "大";
        const std::string mid = "漢";
        builder.pushStyle(&bigTs);
        builder.addText(big.data(), big.size()); // [0, 3)
        builder.pop();
        builder.addText(mid.data(), mid.size()); // [3, 6)
        builder.pushStyle(&bigTs);
        builder.addText(big.data(), big.size()); // [6, 9)
        builder.pop();

        milestro_text::RubyStyle rs;
        rs.overhang = milestro_text::RubyOverhang::Allow;
        builder.addRuby(3, 6, "かんじよみかた", 21, rs);

        OwnedParagraph p(builder.build());
        p->layout(600.0f);

        const auto leftBigBox = p->unwrap()->getRectsForRange(0,
                                                              1,
                                                              skia_text::RectHeightStyle::kTight,
                                                              skia_text::RectWidthStyle::kTight);
        const auto rightBigBox = p->unwrap()->getRectsForRange(2,
                                                               3,
                                                               skia_text::RectHeightStyle::kTight,
                                                               skia_text::RectWidthStyle::kTight);
        ASSERT_EQ(leftBigBox.size(), 1u);
        ASSERT_EQ(rightBigBox.size(), 1u);

        SkRect rubyInk = SkRect::MakeEmpty();
        p->unwrap()->visit([&](int, const skia_text::Paragraph::VisitorInfo* info) {
            if (info == nullptr || (info->flags & skia_text::Paragraph::kRubyAnnotation_VisitorFlag) == 0) {
                return;
            }
            for (int i = 0; i < info->count; ++i) {
                SkRect gb = info->font.getBounds(info->glyphs[i], nullptr);
                gb.offset(info->origin + info->positions[i]);
                rubyInk.join(gb);
            }
        });
        ASSERT_FALSE(rubyInk.isEmpty());
        EXPECT_GE(rubyInk.left(), leftBigBox[0].rect.right() - 1.0f);
        EXPECT_LE(rubyInk.right(), rightBigBox[0].rect.left() + 1.0f);
    }

    // 2. Two adjacent Overhang::Allow spans ("漢語") must split/clamp without overlapping each other!
    {
        auto pAdj = BuildParagraph("漢語", 600.0f, {}, {}, [](auto& b) {
            milestro_text::RubyStyle rs;
            rs.overhang = milestro_text::RubyOverhang::Allow;
            b.addRuby(0, 3, "かんじよみ", 15, rs);
            b.addRuby(3, 6, "ごいよみ", 12, rs);
        });
        SkRect ruby0 = SkRect::MakeEmpty();
        SkRect ruby1 = SkRect::MakeEmpty();
        pAdj->unwrap()->visit([&](int, const skia_text::Paragraph::VisitorInfo* info) {
            if (info == nullptr || (info->flags & skia_text::Paragraph::kRubyAnnotation_VisitorFlag) == 0) {
                return;
            }
            for (int i = 0; i < info->count; ++i) {
                SkRect gb = info->font.getBounds(info->glyphs[i], nullptr);
                gb.offset(info->origin + info->positions[i]);
                if (info->utf8Starts[i] < 3) {
                    ruby0.join(gb);
                } else {
                    ruby1.join(gb);
                }
            }
        });
        ASSERT_FALSE(ruby0.isEmpty());
        ASSERT_FALSE(ruby1.isEmpty());
        EXPECT_LE(ruby0.right(), ruby1.left() + 0.5f);
    }
}

} // namespace
