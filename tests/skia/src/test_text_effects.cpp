#include "Milestro/game/milestro_game_interface.h"
#include "Milestro/game/milestro_game_retcode.h"
#include "Milestro/skia/FontRegistry.h"
#include "Milestro/skia/MilestroRegisteredFontMgr.h"
#include "Milestro/skia/textlayout/FontCollection.h"
#include "Milestro/skia/textlayout/Paragraph.h"
#include "Milestro/skia/textlayout/ParagraphBuilder.h"
#include "Milestro/skia/textlayout/ParagraphStyle.h"
#include "Milestro/skia/textlayout/TextStyle.h"

#include "include/core/SkCanvas.h"
#include "include/core/SkImageInfo.h"
#include "include/core/SkPixmap.h"
#include "include/core/SkString.h"
#include "include/core/SkSurface.h"

#include <gtest/gtest.h>
#include <cstring>
#include <fstream>
#include <iterator>
#include <vector>
#include <memory>
#include <string>

namespace milestro_text = milestro::skia::textlayout;
namespace skia_text = skia::textlayout;

namespace {

constexpr float kFontSize = 40.0f;

milestro_text::TextStyle MakeStyle(const char *family = "Source Han Sans VF") {
    milestro_text::TextStyle textStyle;
    textStyle.setFontFamilies({SkString(family)});
    textStyle.setFontSize(kFontSize);
    textStyle.setLocale(SkString("zh-Hans"));
    textStyle.setColor(SK_ColorWHITE);
    return textStyle;
}

std::unique_ptr<milestro_text::Paragraph> Build(milestro_text::ParagraphStyle &paragraphStyle,
                                                milestro_text::TextStyle &style,
                                                const std::string &text,
                                                float width = 2000.0f) {
    paragraphStyle.setTextStyle(&style);
    milestro_text::ParagraphBuilder builder(&paragraphStyle);
    builder.pushStyle(&style);
    builder.addText(text.c_str(), text.size());
    std::unique_ptr<milestro_text::Paragraph> paragraph(builder.build());
    paragraph->layout(width);
    return paragraph;
}

float LongestLine(milestro_text::TextStyle style,
                  const std::string &text,
                  skia_text::TextAutospace autospace = skia_text::TextAutospace::kNoAutospace) {
    milestro_text::ParagraphStyle paragraphStyle;
    paragraphStyle.setTextAutospace(autospace);
    return Build(paragraphStyle, style, text)->getLongestLine();
}

int CountPixelsNear(const SkPixmap &pixmap, SkColor target) {
    int count = 0;
    for (int y = 0; y < pixmap.height(); ++y) {
        for (int x = 0; x < pixmap.width(); ++x) {
            const SkColor color = pixmap.getColor(x, y);
            if (SkColorGetA(color) > 200 && std::abs((int) SkColorGetR(color) - (int) SkColorGetR(target)) < 40 &&
                std::abs((int) SkColorGetG(color) - (int) SkColorGetG(target)) < 40 &&
                std::abs((int) SkColorGetB(color) - (int) SkColorGetB(target)) < 40) {
                ++count;
            }
        }
    }
    return count;
}

} // namespace

class SkiaTextEffectsTest : public ::testing::Test {
protected:
    static void SetUpTestSuite() {
        // Real ICU gives UAX #14 line breaks (soft hyphens) and grapheme segmentation.
        std::ifstream icudtl(MILESTRO_TEST_ICUDTL_PATH, std::ios::binary);
        ASSERT_TRUE(icudtl.is_open()) << MILESTRO_TEST_ICUDTL_PATH;
        std::vector<uint8_t> data((std::istreambuf_iterator<char>(icudtl)), std::istreambuf_iterator<char>());
        ASSERT_FALSE(data.empty());
        ASSERT_EQ(MilestroCopyAndLoadICU(data.data(), data.size(), nullptr), MILESTRO_API_RET_OK);
    }

    void SetUp() override {
        auto registry = milestro::skia::GetFontRegistry();
        ASSERT_NE(registry->RegisterFontFromFile(MILESTRO_TEST_FONT_PATH),
                  milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed);
        ASSERT_NE(registry->RegisterFontFromFile(MILESTRO_TEST_FALLBACK_FONT_PATH),
                  milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed);
        milestro_text::GetFontCollection()->clearCaches();
    }
};

// ---- P1.7 text-autospace -------------------------------------------------------------------

TEST_F(SkiaTextEffectsTest, AutospaceAddsEighthEmAtIdeographLatinBoundaries) {
    const std::string text = "\xE4\xB8\xAD" "A" "\xE6\x96\x87";  // 中A文: two boundaries
    const float base = LongestLine(MakeStyle(), text);
    const float spaced = LongestLine(MakeStyle(), text, skia_text::TextAutospace::kNormal);
    EXPECT_NEAR(spaced - base, 2 * 0.125f * kFontSize, 0.05f);
}

TEST_F(SkiaTextEffectsTest, AutospaceModesSelectLettersOrDigits) {
    const std::string alpha = "\xE4\xB8\xAD" "A";
    const std::string digit = "\xE4\xB8\xAD" "1";
    const float eighth = 0.125f * kFontSize;
    EXPECT_NEAR(LongestLine(MakeStyle(), alpha, skia_text::TextAutospace::kIdeographAlpha) -
                        LongestLine(MakeStyle(), alpha),
                eighth, 0.05f);
    EXPECT_NEAR(LongestLine(MakeStyle(), digit, skia_text::TextAutospace::kIdeographAlpha) -
                        LongestLine(MakeStyle(), digit),
                0.0f, 0.05f);
    EXPECT_NEAR(LongestLine(MakeStyle(), digit, skia_text::TextAutospace::kIdeographNumeric) -
                        LongestLine(MakeStyle(), digit),
                eighth, 0.05f);
    EXPECT_NEAR(LongestLine(MakeStyle(), alpha, skia_text::TextAutospace::kIdeographNumeric) -
                        LongestLine(MakeStyle(), alpha),
                0.0f, 0.05f);
}

TEST_F(SkiaTextEffectsTest, AutospaceSkipsWhitespaceAndPureScripts) {
    const float eighth = 0.125f * kFontSize;
    (void) eighth;
    for (const std::string &text: {std::string("\xE4\xB8\xAD \xE6\x96\x87"), std::string("abc"),
                                   std::string("\xE4\xB8\xAD\xE6\x96\x87"), std::string("A B")}) {
        EXPECT_NEAR(LongestLine(MakeStyle(), text, skia_text::TextAutospace::kNormal) -
                            LongestLine(MakeStyle(), text),
                    0.0f, 0.05f)
                << text;
    }
}

TEST_F(SkiaTextEffectsTest, AutospaceAppliesAcrossFontRunBoundaries) {
    milestro_text::TextStyle cjk = MakeStyle("Source Han Sans VF");
    milestro_text::TextStyle latin = MakeStyle("Liberation Sans");
    auto measure = [&](skia_text::TextAutospace mode) {
        milestro_text::ParagraphStyle paragraphStyle;
        paragraphStyle.setTextAutospace(mode);
        paragraphStyle.setTextStyle(&cjk);
        milestro_text::ParagraphBuilder builder(&paragraphStyle);
        builder.pushStyle(&cjk);
        builder.addText("\xE4\xB8\xAD", 3);
        builder.pop();
        builder.pushStyle(&latin);
        builder.addText("AB", 2);
        builder.pop();
        builder.pushStyle(&cjk);
        builder.addText("\xE6\x96\x87", 3);
        builder.pop();
        std::unique_ptr<milestro_text::Paragraph> paragraph(builder.build());
        paragraph->layout(2000);
        return paragraph->getLongestLine();
    };
    EXPECT_NEAR(measure(skia_text::TextAutospace::kNormal) - measure(skia_text::TextAutospace::kNoAutospace),
                2 * 0.125f * kFontSize, 0.1f);
}

TEST_F(SkiaTextEffectsTest, AutospaceDoesNotChangeIntrinsicTextCoordinates) {
    // Selection and copy operate on the untouched text buffer: UTF-16 positions map 1:1.
    milestro_text::ParagraphStyle paragraphStyle;
    paragraphStyle.setTextAutospace(skia_text::TextAutospace::kNormal);
    auto style = MakeStyle();
    auto paragraph = Build(paragraphStyle, style, "\xE4\xB8\xAD" "A" "\xE6\x96\x87");
    SkPoint position;
    ASSERT_TRUE(paragraph->getPositionAtUtf16(3, position));
    SkPoint start;
    ASSERT_TRUE(paragraph->getPositionAtUtf16(0, start));
    EXPECT_GT(position.x(), start.x());
}

// ---- P1.1 outline --------------------------------------------------------------------------

namespace {
int PaintAndCount(milestro_text::TextStyle style, SkColor target) {
    milestro_text::ParagraphStyle paragraphStyle;
    auto paragraph = Build(paragraphStyle, style, "I", 400);
    auto surface = SkSurfaces::Raster(SkImageInfo::MakeN32Premul(200, 120));
    surface->getCanvas()->clear(SK_ColorTRANSPARENT);
    paragraph->paint(surface->getCanvas(), 40, 20);
    SkPixmap pixmap;
    EXPECT_TRUE(surface->peekPixels(&pixmap));
    return CountPixelsNear(pixmap, target);
}
} // namespace

TEST_F(SkiaTextEffectsTest, OutlineDrawsStrokeBehindFill) {
    auto plain = MakeStyle();
    EXPECT_EQ(PaintAndCount(plain, SK_ColorRED), 0);

    auto outlined = MakeStyle();
    outlined.setOutline(SK_ColorRED, 4.0f);
    EXPECT_GT(PaintAndCount(outlined, SK_ColorRED), 100);
    // The fill still renders on top.
    EXPECT_GT(PaintAndCount(outlined, SK_ColorWHITE), 50);
    EXPECT_NEAR(PaintAndCount(outlined, SK_ColorWHITE), PaintAndCount(plain, SK_ColorWHITE),
                PaintAndCount(plain, SK_ColorWHITE) * 0.05);

    outlined.clearOutline();
    EXPECT_EQ(PaintAndCount(outlined, SK_ColorRED), 0);
}

TEST_F(SkiaTextEffectsTest, VerticalLayoutDrawsOutlineBehindFill) {
    auto count = [&](bool outline) {
        auto style = MakeStyle();
        if (outline) {
            style.setOutline(SK_ColorRED, 4.0f);
        }
        milestro_text::ParagraphStyle paragraphStyle;
        paragraphStyle.setWritingMode(skia_text::WritingMode::kVerticalRl);
        auto paragraph = Build(paragraphStyle, style, "\xE4\xB8\xAD\xE6\x96\x87", 400);
        auto surface = SkSurfaces::Raster(SkImageInfo::MakeN32Premul(200, 200));
        surface->getCanvas()->clear(SK_ColorTRANSPARENT);
        paragraph->paint(surface->getCanvas(), 40, 20);
        SkPixmap pixmap;
        EXPECT_TRUE(surface->peekPixels(&pixmap));
        return CountPixelsNear(pixmap, SK_ColorRED);
    };
    EXPECT_EQ(count(false), 0);
    EXPECT_GT(count(true), 100);
}
TEST_F(SkiaTextEffectsTest, OutlineSurvivesRichTextProjectionAndSplitsStyles) {
    auto outlined = MakeStyle();
    outlined.setOutline(SK_ColorRED, 3.0f);
    auto projected = outlined.richTextBase();
    EXPECT_FLOAT_EQ(projected.getOutlineWidth(), 3.0f);
    EXPECT_EQ(projected.getOutlineColor(), SK_ColorRED);
    EXPECT_FALSE(outlined.spawn() == MakeStyle().spawn());
}

// ---- P1.5 variable-font axes and bounded caches --------------------------------------------

TEST_F(SkiaTextEffectsTest, FontVariationsFlowIntoTextStyleAndRichTextBase) {
    auto style = MakeStyle();
    const uint32_t wght = milestro_text::TextStyle::makeVariationTag("wght");
    const uint32_t wdth = milestro_text::TextStyle::makeVariationTag("wdth");
    EXPECT_FALSE(style.spawn().getFontArguments().has_value());
    style.setFontVariation(wght, 900);
    style.setFontVariation(wdth, 75);
    style.setFontVariation(wght, 100);  // replaces, does not duplicate
    EXPECT_EQ(style.getFontVariationNumber(), 2u);
    uint32_t tag = 0;
    float value = 0;
    ASSERT_TRUE(style.getFontVariationAt(0, tag, value));
    EXPECT_EQ(tag, wght);
    EXPECT_FLOAT_EQ(value, 100);
    EXPECT_TRUE(style.spawn().getFontArguments().has_value());

    auto projected = style.richTextBase();
    EXPECT_EQ(projected.getFontVariationNumber(), 2u);
    EXPECT_TRUE(projected.spawn().getFontArguments().has_value());
    projected.removeFontVariation(wdth);
    EXPECT_EQ(projected.getFontVariationNumber(), 1u);
    EXPECT_EQ(style.getFontVariationNumber(), 2u);
    projected.resetFontVariations();
    EXPECT_FALSE(projected.spawn().getFontArguments().has_value());
}

TEST_F(SkiaTextEffectsTest, WeightAxisThroughVariationsChangesLayout) {
    auto thin = MakeStyle();
    thin.setFontVariation(milestro_text::TextStyle::makeVariationTag("wght"), 100);
    auto black = MakeStyle();
    black.setFontVariation(milestro_text::TextStyle::makeVariationTag("wght"), 900);
    const std::string text = "Variable fonts WWWW";
    EXPECT_GT(LongestLine(black, text), LongestLine(thin, text) + 1.0f);
}

TEST_F(SkiaTextEffectsTest, RegisteredFontVariationCacheIsBounded) {
    auto registry = milestro::skia::GetFontRegistry();
    sk_sp<SkFontStyleSet> set = registry->GetRegisteredFontMgr()->matchFamily("Source Han Sans VF");
    ASSERT_NE(set, nullptr);
    auto *registered = static_cast<milestro::skia::MilestroRegisteredFontStyleSet *>(set.get());
    for (int weight = 1; weight <= 1000; weight += 3) {
        set->matchStyle(SkFontStyle(weight, SkFontStyle::kNormal_Width, SkFontStyle::kUpright_Slant));
    }
    EXPECT_GT(registered->variationCacheSize(), 0u);
    EXPECT_LE(registered->variationCacheSize(), 128u);
}

// ---- P1.6 soft hyphens ---------------------------------------------------------------------

TEST_F(SkiaTextEffectsTest, SoftHyphenStyleRoundTrips) {
    milestro_text::ParagraphStyle style;
    EXPECT_FALSE(style.getRenderSoftHyphens());
    style.setRenderSoftHyphens(true);
    EXPECT_TRUE(style.getRenderSoftHyphens());
    EXPECT_EQ(style.getTextAutospace(), skia_text::TextAutospace::kNoAutospace);
}

TEST_F(SkiaTextEffectsTest, SoftHyphenDrawsHyphenOnlyWhereTheLineBreaks) {
    // "extra\u00ADordinary" must break at the soft hyphen when the box is narrow.
    const std::string text = "extra\xC2\xAD" "ordinary";
    auto render = [&](bool renderHyphens, float width) {
        milestro_text::ParagraphStyle paragraphStyle;
        paragraphStyle.setRenderSoftHyphens(renderHyphens);
        auto style = MakeStyle("Liberation Sans");
        auto paragraph = Build(paragraphStyle, style, text, width);
        auto surface = SkSurfaces::Raster(SkImageInfo::MakeN32Premul(500, 140));
        surface->getCanvas()->clear(SK_ColorTRANSPARENT);
        paragraph->paint(surface->getCanvas(), 10, 10);
        SkPixmap pixmap;
        EXPECT_TRUE(surface->peekPixels(&pixmap));
        return std::make_pair(paragraph->getLineCount(), CountPixelsNear(pixmap, SK_ColorWHITE));
    };
    const float narrow = kFontSize * 6.0f;
    const auto without = render(false, narrow);
    const auto with = render(true, narrow);
    EXPECT_EQ(with.first, 2u);
    EXPECT_EQ(without.first, 2u);
    // The hyphen glyph adds ink at the break.
    EXPECT_GT(with.second, without.second + 20);
    // Unbroken, the soft hyphen stays invisible whether or not rendering is enabled.
    const auto unbrokenOn = render(true, 4000);
    const auto unbrokenOff = render(false, 4000);
    EXPECT_EQ(unbrokenOn.first, 1u);
    EXPECT_EQ(unbrokenOn.second, unbrokenOff.second);
}

TEST_F(SkiaTextEffectsTest, DecorationInheritsForegroundPaintAndUpdatePaintRefreshesTextBlobs) {
    milestro_text::ParagraphStyle paragraphStyle;
    auto style = MakeStyle("Liberation Sans");
    style.setColor(SK_ColorWHITE);
    style.setDecoration(skia_text::TextDecoration::kUnderline);
    style.setDecorationColor(SK_ColorTRANSPARENT);
    style.setDecorationThicknessMultiplier(3.0f);

    const std::string text = "Hi";
    auto paragraph = Build(paragraphStyle, style, text, 300.0f);

    auto surface = SkSurfaces::Raster(SkImageInfo::MakeN32Premul(320, 100));
    surface->getCanvas()->clear(SK_ColorTRANSPARENT);
    paragraph->paint(surface->getCanvas(), 10, 10);
    SkPixmap pixmap;
    ASSERT_TRUE(surface->peekPixels(&pixmap));
    EXPECT_GT(CountPixelsNear(pixmap, SK_ColorWHITE), 50);

    // updateForegroundPaint after paint() must invalidate cached TextBlobs without needing layout(),
    // and the transparent-color underline must inherit the new foreground SkPaint (not white TextStyle::color).
    SkPaint magenta;
    magenta.setColor(SK_ColorMAGENTA);
    paragraph->unwrap()->updateForegroundPaint(0, text.size(), magenta);
    surface->getCanvas()->clear(SK_ColorTRANSPARENT);
    paragraph->paint(surface->getCanvas(), 10, 10);
    ASSERT_TRUE(surface->peekPixels(&pixmap));
    const int underlinedMagenta = CountPixelsNear(pixmap, SK_ColorMAGENTA);
    EXPECT_GT(underlinedMagenta, 50);
    EXPECT_EQ(CountPixelsNear(pixmap, SK_ColorWHITE), 0);

    // Control without underline proves the underline itself contributed magenta pixels.
    auto plainStyle = MakeStyle("Liberation Sans");
    plainStyle.setColor(SK_ColorWHITE);
    milestro_text::ParagraphStyle plainParagraphStyle;
    auto plainParagraph = Build(plainParagraphStyle, plainStyle, text, 300.0f);
    plainParagraph->unwrap()->updateForegroundPaint(0, text.size(), magenta);
    surface->getCanvas()->clear(SK_ColorTRANSPARENT);
    plainParagraph->paint(surface->getCanvas(), 10, 10);
    ASSERT_TRUE(surface->peekPixels(&pixmap));
    const int plainMagenta = CountPixelsNear(pixmap, SK_ColorMAGENTA);
    EXPECT_GT(underlinedMagenta, plainMagenta + 20);

    // updateTextAlign + same-width layout() must invalidate cached TextBlobs and paint at the new alignment.
    paragraph->unwrap()->updateTextAlign(skia_text::TextAlign::kRight);
    paragraph->layout(300.0f);
    surface->getCanvas()->clear(SK_ColorTRANSPARENT);
    paragraph->paint(surface->getCanvas(), 10, 10);
    ASSERT_TRUE(surface->peekPixels(&pixmap));
    int leftHalfMagenta = 0;
    int rightHalfMagenta = 0;
    for (int y = 0; y < pixmap.height(); ++y) {
        for (int x = 0; x < pixmap.width(); ++x) {
            const SkColor c = pixmap.getColor(x, y);
            if (SkColorGetA(c) > 200 && SkColorGetR(c) > 200 && SkColorGetG(c) < 50 && SkColorGetB(c) > 200) {
                if (x < pixmap.width() / 2) {
                    ++leftHalfMagenta;
                } else {
                    ++rightHalfMagenta;
                }
            }
        }
    }
    EXPECT_EQ(leftHalfMagenta, 0);
    EXPECT_GT(rightHalfMagenta, 50);
}