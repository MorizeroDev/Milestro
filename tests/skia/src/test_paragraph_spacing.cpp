#include "Milestro/skia/FontRegistry.h"
#include "Milestro/skia/textlayout/FontCollection.h"
#include "Milestro/skia/textlayout/Paragraph.h"
#include "Milestro/skia/textlayout/ParagraphBuilder.h"
#include "Milestro/skia/textlayout/ParagraphStyle.h"
#include "Milestro/skia/textlayout/TextStyle.h"

#include "include/core/SkString.h"

#include <gtest/gtest.h>
#include <cstring>
#include <memory>

namespace milestro_text = milestro::skia::textlayout;

namespace {

constexpr float kFontSize = 36.0f;
constexpr float kLayoutWidth = 500.0f;

milestro_text::TextStyle MakeBaseStyle() {
    milestro_text::TextStyle textStyle;
    textStyle.setFontFamilies({SkString("Source Han Sans VF")});
    textStyle.setFontSize(kFontSize);
    textStyle.setLocale(SkString("en"));
    textStyle.setColor(SK_ColorWHITE);
    return textStyle;
}

float MeasureHeight(milestro_text::TextStyle &style, const char *text, size_t len) {
    milestro_text::ParagraphStyle paragraphStyle;
    paragraphStyle.setTextStyle(&style);
    milestro_text::ParagraphBuilder builder(&paragraphStyle);
    builder.pushStyle(&style);
    builder.addText(text, len);
    std::unique_ptr<milestro_text::Paragraph> paragraph(builder.build());
    paragraph->layout(kLayoutWidth);
    return paragraph->getHeight();
}

float MeasureLongestLine(milestro_text::TextStyle &style, const char *text, size_t len) {
    milestro_text::ParagraphStyle paragraphStyle;
    paragraphStyle.setTextStyle(&style);
    milestro_text::ParagraphBuilder builder(&paragraphStyle);
    builder.pushStyle(&style);
    builder.addText(text, len);
    std::unique_ptr<milestro_text::Paragraph> paragraph(builder.build());
    paragraph->layout(kLayoutWidth);
    return paragraph->getLongestLine();
}

} // namespace

class SkiaParagraphSpacingTest : public ::testing::Test {
protected:
    void SetUp() override {
        const auto result = milestro::skia::GetFontRegistry()->RegisterFontFromFile(MILESTRO_TEST_FONT_PATH);
        ASSERT_NE(result, milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed);
        const auto chwsResult = milestro::skia::GetFontRegistry()->RegisterFontFromFile(
                MILESTRO_TEST_CHWS_FONT_PATH);
        ASSERT_NE(chwsResult, milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed);
        milestro_text::GetFontCollection()->clearCaches();
    }
};

TEST_F(SkiaParagraphSpacingTest, LetterSpacingWidensLongestLine) {
    auto baseStyle = MakeBaseStyle();
    auto spacedStyle = MakeBaseStyle();
    spacedStyle.setLetterSpacing(10.0f);

    float baseWidth = MeasureLongestLine(baseStyle, "Hello", 5);
    float spacedWidth = MeasureLongestLine(spacedStyle, "Hello", 5);

    EXPECT_NEAR(spacedWidth - baseWidth, 50.0f, 6.0f)
        << "base=" << baseWidth << " spaced=" << spacedWidth;
}

TEST_F(SkiaParagraphSpacingTest, WordSpacingOnlyWidensAtWordBoundaries) {
    auto baseStyle = MakeBaseStyle();
    auto spacedStyle = MakeBaseStyle();
    spacedStyle.setWordSpacing(30.0f);

    const std::string twoWords = "Hello World";
    const std::string oneWord = "Hello";
    float baseTwoWords = MeasureLongestLine(baseStyle, twoWords.c_str(), twoWords.size());
    float spacedTwoWords = MeasureLongestLine(spacedStyle, twoWords.c_str(), twoWords.size());
    float baseOneWord = MeasureLongestLine(baseStyle, oneWord.c_str(), oneWord.size());
    float spacedOneWord = MeasureLongestLine(spacedStyle, oneWord.c_str(), oneWord.size());

    EXPECT_NEAR(spacedTwoWords - baseTwoWords, 30.0f, 3.0f);
    EXPECT_NEAR(spacedOneWord - baseOneWord, 0.0f, 1.0f);
}

TEST_F(SkiaParagraphSpacingTest, DefaultIgnorablesDoNotGainLetterSpacing) {
    auto style = MakeBaseStyle();
    style.setLetterSpacing(10.0f);
    const float expected = MeasureLongestLine(style, "AB", 2);
    for (const char* text : {"A\xC2\xAD" "B", "A\xE2\x80\x8B" "B",
                             "A\xEF\xBB\xBF" "B", "AB\xE2\x80\x8B"}) {
        EXPECT_NEAR(MeasureLongestLine(style, text, std::strlen(text)), expected, 0.01f);
    }
}

TEST_F(SkiaParagraphSpacingTest, CjkPunctuationCompressionKeepsTrailingMarkFullWidth) {
    auto compressedStyle = MakeBaseStyle();

    const float separate = MeasureLongestLine(compressedStyle, "、", strlen("、")) +
                           MeasureLongestLine(compressedStyle, "，", strlen("，"));
    const float compressed = MeasureLongestLine(compressedStyle, "、，", strlen("、，"));

    // Adjacent marks share one half-width gap instead of two full-width gaps.
    EXPECT_GT(separate - compressed, 10.0f)
            << "separate=" << separate << " compressed=" << compressed;
}

TEST_F(SkiaParagraphSpacingTest, ChwsFeatureControlsCjkPunctuationCompression) {
    auto enabledStyle = MakeBaseStyle();
    auto disabledStyle = MakeBaseStyle();
    disabledStyle.setFontFeature(SkString("chws"), 0);

    const float enabledWidth = MeasureLongestLine(enabledStyle, "、，", strlen("、，"));
    const float disabledWidth = MeasureLongestLine(disabledStyle, "、，", strlen("、，"));

    EXPECT_GT(disabledWidth - enabledWidth, 10.0f)
            << "disabled=" << disabledWidth << " enabled=" << enabledWidth;
}

TEST_F(SkiaParagraphSpacingTest, ChwsFeaturePositiveBranchWithLxgwWenKai) {
    auto enabledStyle = MakeBaseStyle();
    enabledStyle.setFontFamilies({SkString("LXGW WenKai")});
    auto disabledStyle = enabledStyle;
    disabledStyle.setFontFeature(SkString("chws"), 0);

    const char text[] = "压括号：《书名》：压括号";
    const float enabledWidth = MeasureLongestLine(enabledStyle, text, strlen(text));
    const float disabledWidth = MeasureLongestLine(disabledStyle, text, strlen(text));

    EXPECT_GT(disabledWidth - enabledWidth, 10.0f)
            << "disabled=" << disabledWidth << " enabled=" << enabledWidth;
}

TEST_F(SkiaParagraphSpacingTest, CjkPunctuationCompressionSkipsInvalidPairsAndPreservesNonOverlap) {
    auto makeStyle = [](const char* locale, int chws) {
        auto style = MakeBaseStyle();
        style.setLocale(SkString(locale));
        style.setFontFeature(SkString("chws"), chws);
        return style;
    };

    // Empty quotes and double ellipsis must not collapse onto each other.
    for (const char* text : {"「」", "（）", "……"}) {
        auto on = makeStyle("zh-Hant", 1);
        auto off = makeStyle("zh-Hant", 0);
        EXPECT_NEAR(MeasureLongestLine(on, text, strlen(text)),
                    MeasureLongestLine(off, text, strlen(text)),
                    0.5f)
                << text;
    }

    // Traditional Chinese centered full stop followed by closing quote compresses cleanly
    // without overlapping ink, and Simplified Chinese `？」` stays compressed.
    auto checkNoHorizontalOverlap = [&](const char* locale, const char* text, bool expectCompressed) {
        auto on = makeStyle(locale, 1);
        auto off = makeStyle(locale, 0);
        const float onWidth = MeasureLongestLine(on, text, strlen(text));
        const float offWidth = MeasureLongestLine(off, text, strlen(text));
        if (expectCompressed) {
            EXPECT_GT(offWidth - onWidth, kFontSize * 0.4f) << locale << " " << text;
        } else {
            EXPECT_NEAR(offWidth, onWidth, 0.5f) << locale << " " << text;
        }

        milestro_text::ParagraphStyle pStyle;
        pStyle.setTextStyle(&on);
        milestro_text::ParagraphBuilder builder(&pStyle);
        builder.pushStyle(&on);
        builder.addText(text, strlen(text));
        std::unique_ptr<milestro_text::Paragraph> paragraph(builder.build());
        paragraph->layout(kLayoutWidth);

        std::vector<SkRect> inks;
        paragraph->unwrap()->extendedVisit([&](int, const ::skia::textlayout::Paragraph::ExtendedVisitorInfo* info) {
            if (!info) return;
            for (int i = 0; i < info->count; ++i) {
                SkRect r = info->bounds[i];
                r.offset(info->origin.x() + info->positions[i].x(),
                         info->origin.y() + info->positions[i].y());
                inks.push_back(r);
            }
        });
        ASSERT_GE(inks.size(), 2u) << locale << " " << text;
        for (size_t i = 1; i < inks.size(); ++i) {
            EXPECT_GT(inks[i].left(), inks[i - 1].right() - 0.5f)
                    << locale << " " << text << " idx=" << i
                    << " prevR=" << inks[i - 1].right() << " curL=" << inks[i].left();
        }
    };

    checkNoHorizontalOverlap("zh-Hant", "者。」", true);
    checkNoHorizontalOverlap("zh-Hant", "曰：「", true);
    checkNoHorizontalOverlap("zh-Hans", "「真的？」他说。", true);
}

TEST_F(SkiaParagraphSpacingTest, LineHeightMultiplierRequiresHeightOverride) {
    auto baseStyle = MakeBaseStyle();
    float twoLineHeight = MeasureHeight(baseStyle, "Hello\nWorld", 11);

    auto tallStyle = MakeBaseStyle();
    tallStyle.setHeight(2.0f);
    float tallNoOverrideHeight = MeasureHeight(tallStyle, "Hello\nWorld", 11);

    auto tallOverrideStyle = MakeBaseStyle();
    tallOverrideStyle.setHeight(2.0f);
    tallOverrideStyle.setHeightOverride(true);
    float tallOverrideHeight = MeasureHeight(tallOverrideStyle, "Hello\nWorld", 11);

    EXPECT_NEAR(tallNoOverrideHeight, twoLineHeight, 0.5f)
        << "Height without HeightOverride must be a no-op: twoLine=" << twoLineHeight
        << " tallNoOverride=" << tallNoOverrideHeight;
    EXPECT_GT(tallOverrideHeight, twoLineHeight * 1.25f)
        << "Height with HeightOverride must scale lines: twoLine=" << twoLineHeight
        << " tallOverride=" << tallOverrideHeight;
}
