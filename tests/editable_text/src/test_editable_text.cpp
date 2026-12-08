#include "Milestro/game/milestro_game_interface.h"
#include "Milestro/game/milestro_game_model.h"
#include "Milestro/game/milestro_game_retcode.h"
#include "Milestro/skia/Canvas.h"
#include "Milestro/skia/FontRegistry.h"
#include "Milestro/skia/textlayout/EditableText.h"
#include "Milestro/skia/textlayout/ParagraphStyle.h"
#include "Milestro/skia/textlayout/TextStyle.h"

#include "include/core/SkString.h"
#include "modules/skunicode/include/SkUnicode.h"

#include <algorithm>
#include <cmath>
#include <filesystem>
#include <fstream>
#include <gtest/gtest.h>
#include <memory>
#include <string>
#include <vector>

namespace fs = std::filesystem;
namespace milestro_text = milestro::skia::textlayout;

namespace {

struct PaintedEditableText {
    int width = 0;
    int height = 0;
    std::vector<uint8_t> pixels;
};

int RegisterFontsInDirectory(const fs::path& dirPath) {
    auto* fontRegistry = milestro::skia::GetFontRegistry();
    int successCount = 0;
    if (!fs::exists(dirPath) || !fs::is_directory(dirPath)) {
        return successCount;
    }

    for (const auto& entry: fs::directory_iterator(dirPath)) {
        if (entry.path().extension() != ".bytes") {
            continue;
        }

        const auto utf8Path = entry.path().u8string();
        const std::string fontPath(utf8Path.begin(), utf8Path.end());
        const auto result = fontRegistry->RegisterFontFromFile(fontPath.c_str());
        if (result == milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Succeed ||
            result == milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Duplicated) {
            ++successCount;
        }
    }
    return successCount;
}

std::unique_ptr<milestro_text::EditableText>
MakeEditableText(::skia::textlayout::TextAlign textAlign = ::skia::textlayout::TextAlign::kLeft,
             bool useMonospace = false,
             bool unlimitedLines = false,
             ::skia::textlayout::TextDirection textDirection = ::skia::textlayout::TextDirection::kLtr) {
    auto textStyle = std::make_unique<milestro_text::TextStyle>();
    std::vector<SkString> fontFamilies;
    fontFamilies.emplace_back(useMonospace ? "Fira Code" : "Source Han Sans VF");
    fontFamilies.emplace_back("Noto Color Emoji");
    textStyle->setFontFamilies(fontFamilies);
    textStyle->setFontSize(36);
    textStyle->setLocale(SkString("en"));
    textStyle->setColor(SK_ColorWHITE);

    auto paragraphStyle = std::make_unique<milestro_text::ParagraphStyle>();
    paragraphStyle->setTextStyle(textStyle.get());
    if (unlimitedLines) {
        paragraphStyle->clearMaxLines();
    } else {
        paragraphStyle->setMaxLines(1);
    }
    paragraphStyle->setTextAlign(textAlign);
    paragraphStyle->setTextDirection(textDirection);

    auto editableText = std::make_unique<milestro_text::EditableText>(paragraphStyle.get(), textStyle.get());
    editableText->setViewport(320, 64);
    return editableText;
}

std::string MixedNoWrapPiText() {
    return "\xF0\x9F\xA4\x94 \xF0\xB0\xBB\x9D \xF0\x9F\xAB\x84 \xF0\x9F\xA4\xB0 "
           "\xF0\x9F\xA7\x91\xE2\x80\x8D\xF0\x9F\xA7\x91\xE2\x80\x8D\xF0\x9F\xA7\x92 "
           "\xE6\xB5\x8B\xE8\xAF\x95 123 "
           "\xE5\x95\x8A\xE5\x90\xA7\xE6\xAC\xA1\xE7\x9A\x84\xE9\xA2\x9D\xE4\xBD\x9B\xE6\xAD\x8C "
           "3.14159265358979323846264338327950288";
}

std::u16string ToUtf16(const std::string& text) {
    return SkUnicode::convertUtf8ToUtf16(text.c_str(), static_cast<int>(text.size()));
}

PaintedEditableText PaintSnapshot(milestro_text::EditableText& editableText,
                              int width = 320,
                              int height = 96,
                              float paintWidth = -1.0f,
                              float paintHeight = -1.0f,
                              float paintX = 0.0f,
                              float paintY = 0.0f,
                              float presentationOffsetX = 0.0f,
                              float presentationOffsetY = 0.0f) {
    PaintedEditableText result{
            width,
            height,
            std::vector<uint8_t>(static_cast<size_t>(width * height * 4), 0),
    };
    milestro::skia::Canvas canvas(width, height, result.pixels.data());
    auto snapshot = editableText.createDrawSnapshot();
    snapshot->paint(canvas.unwrap(),
                    paintX,
                    paintY,
                    paintWidth > 0.0f ? paintWidth : static_cast<float>(width),
                    paintHeight > 0.0f ? paintHeight : static_cast<float>(height),
                    presentationOffsetX,
                    presentationOffsetY);
    return result;
}

size_t CountInkPixels(const PaintedEditableText& image, int left = 0, int right = -1) {
    if (right < 0) {
        right = image.width;
    }
    left = std::max(0, std::min(left, image.width));
    right = std::max(left, std::min(right, image.width));

    size_t count = 0;
    for (int y = 0; y < image.height; ++y) {
        for (int x = left; x < right; ++x) {
            const auto base = static_cast<size_t>((y * image.width + x) * 4);
            if (image.pixels[base] != 0 || image.pixels[base + 1] != 0 || image.pixels[base + 2] != 0 ||
                image.pixels[base + 3] != 0) {
                ++count;
            }
        }
    }
    return count;
}

void ExpectSingleLineInkInsideViewport(::skia::textlayout::TextAlign textAlign,
                                       ::skia::textlayout::TextDirection textDirection,
                                       float minLeft,
                                       float maxRight) {
    auto editableText = MakeEditableText(textAlign, true, false, textDirection);
    editableText->setViewport(320, 96);
    editableText->setSoftWrap(false);
    editableText->setText("abc", 3);

    milestro_text::EditableTextLineMetrics lineMetrics;
    ASSERT_TRUE(editableText->getLineMetrics(0, lineMetrics));
    EXPECT_GE(lineMetrics.left, minLeft);
    EXPECT_LE(lineMetrics.left + lineMetrics.width, maxRight);

    const auto image = PaintSnapshot(*editableText, 320, 96, 320.0f, 96.0f);
    EXPECT_GT(CountInkPixels(image, 0, 320), 0U);
}

bool ImagesEqual(const PaintedEditableText& left, const PaintedEditableText& right) {
    return left.width == right.width && left.height == right.height && left.pixels == right.pixels;
}

void ExpectImageTranslated(const PaintedEditableText& source, const PaintedEditableText& translated, int deltaX, int deltaY) {
    ASSERT_EQ(source.width, translated.width);
    ASSERT_EQ(source.height, translated.height);
    for (int y = 0; y < source.height; ++y) {
        for (int x = 0; x < source.width; ++x) {
            const int sourceX = x - deltaX;
            const int sourceY = y - deltaY;
            for (int channel = 0; channel < 4; ++channel) {
                const auto translatedIndex = static_cast<size_t>((y * source.width + x) * 4 + channel);
                const uint8_t expected =
                        sourceX >= 0 && sourceX < source.width && sourceY >= 0 && sourceY < source.height
                                ? source.pixels[static_cast<size_t>((sourceY * source.width + sourceX) * 4 + channel)]
                                : 0;
                ASSERT_EQ(translated.pixels[translatedIndex], expected)
                        << "pixel=" << x << "," << y << " channel=" << channel;
            }
        }
    }
}

size_t GraphemeClusterCount(const std::string& text) {
    milestro_text::TextBoundaryMap map(text);
    return map.boundaryCount() == 0 ? 0 : map.boundaryCount() - 1;
}

void ExpectWrappedMultiLineNoHorizontalScroll(const std::string& text) {
    auto editableText = MakeEditableText();
    editableText->setViewport(180, 64);
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(text.size(), skia::textlayout::Affinity::kDownstream);

    const auto metrics = editableText->getMetrics();
    const auto caret = editableText->getCaretRect();
    EXPECT_GT(editableText->getLineCount(), 1U);
    EXPECT_FLOAT_EQ(metrics.contentWidth, metrics.viewportWidth);
    EXPECT_FLOAT_EQ(metrics.scrollX, 0.0f);
    EXPECT_GT(metrics.scrollY, 0.0f);
    EXPECT_GE(caret.top - metrics.scrollY, -0.001f);
    EXPECT_LE(caret.bottom - metrics.scrollY, metrics.viewportHeight + 0.001f);

    milestro_text::EditableTextLineMetrics secondLineMetrics;
    EXPECT_TRUE(editableText->getLineMetrics(1, secondLineMetrics));
}

void ExpectNoSelectionRectOverlap(const std::vector<milestro_text::EditableTextCaretRect>& rects) {
    constexpr float epsilon = 0.001f;
    for (size_t i = 0; i < rects.size(); ++i) {
        for (size_t j = i + 1; j < rects.size(); ++j) {
            const auto overlapWidth = std::min(rects[i].right, rects[j].right) - std::max(rects[i].left, rects[j].left);
            const auto overlapHeight =
                    std::min(rects[i].bottom, rects[j].bottom) - std::max(rects[i].top, rects[j].top);
            EXPECT_FALSE(overlapWidth > epsilon && overlapHeight > epsilon)
                    << "rect " << i << " overlaps rect " << j << " width=" << overlapWidth
                    << " height=" << overlapHeight;
        }
    }
}

} // namespace

class EditableTextTest : public ::testing::Test {
protected:
    static void SetUpTestSuite() {
        std::ifstream icudtl(MILESTRO_TEST_ICUDTL_PATH, std::ios::binary);
        ASSERT_TRUE(icudtl.is_open()) << MILESTRO_TEST_ICUDTL_PATH;
        std::vector<uint8_t> data((std::istreambuf_iterator<char>(icudtl)), std::istreambuf_iterator<char>());
        ASSERT_FALSE(data.empty());
        ASSERT_EQ(MilestroCopyAndLoadICU(data.data(), data.size(), nullptr), MILESTRO_API_RET_OK);
    }

    void SetUp() override {
        const auto fontDir = fs::current_path() / "data" / "font";
        ASSERT_GT(RegisterFontsInDirectory(fontDir), 0);
    }
};

TEST_F(EditableTextTest, BoundaryMapConvertsUtf8AndUtf16Offsets) {
    const std::string text = "A \xE6\x97\xA5 e\xCC\x81 \xF0\x9F\x91\x8D\xF0\x9F\x8F\xBD";
    milestro_text::TextBoundaryMap map(text);

    EXPECT_EQ(map.utf8ToUtf16(0), 0U);
    EXPECT_EQ(map.utf8ToUtf16(text.size()), ToUtf16(text).size());
    EXPECT_EQ(map.utf16ToUtf8(0), 0U);
    EXPECT_EQ(map.utf16ToUtf8(ToUtf16(text).size()), text.size());

    const auto emojiByteOffset = text.find("\xF0\x9F\x91\x8D");
    ASSERT_NE(emojiByteOffset, std::string::npos);
    const auto emojiUtf16Offset = map.utf8ToUtf16(emojiByteOffset);
    EXPECT_EQ(map.utf16ToUtf8(emojiUtf16Offset), emojiByteOffset);
}

TEST_F(EditableTextTest, BackspaceDeletesWholeRepresentativeClusters) {
    struct Case {
        std::string text;
        std::string expectedAfterBackspace;
    };

    const std::vector<Case> cases = {
            {"abc", "ab"},
            {"\xE6\x97\xA5\xE6\x9C\xAC", "\xE6\x97\xA5"},
            {"e\xCC\x81", ""},
            {"\xC3\xA9", ""},
            {"x\xF0\x9F\x91\x8D\xF0\x9F\x8F\xBD", "x"},
            {"x\xF0\x9F\x91\xA8\xE2\x80\x8D\xF0\x9F\x91\xA9\xE2\x80\x8D\xF0\x9F\x91\xA7", "x"},
    };

    for (const auto& entry: cases) {
        auto editableText = MakeEditableText();
        editableText->setText(entry.text.c_str(), entry.text.size());
        editableText->setCursorUtf8(entry.text.size(), skia::textlayout::Affinity::kDownstream);

        ASSERT_TRUE(editableText->deleteBackward()) << entry.text;
        EXPECT_EQ(editableText->getText(), entry.expectedAfterBackspace);
        EXPECT_EQ(editableText->getCursorUtf8(), entry.expectedAfterBackspace.size());
    }
}

TEST_F(EditableTextTest, CaretMovementSnapsToBoundaryMapForComplexScripts) {
    const std::string text = "A e\xCC\x81 \xE6\x97\xA5\xE6\x9C\xAC "
                             "\xF0\x9F\x91\xA8\xE2\x80\x8D\xF0\x9F\x91\xA9\xE2\x80\x8D\xF0\x9F\x91\xA7 "
                             "\xF0\x9F\x91\x8D\xF0\x9F\x8F\xBD "
                             "\xE0\xB8\xAA\xE0\xB8\xA7\xE0\xB8\xB1\xE0\xB8\xAA\xE0\xB8\x94\xE0\xB8\xB5";

    auto editableText = MakeEditableText();
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(0, skia::textlayout::Affinity::kDownstream);

    size_t previous = 0;
    int steps = 0;
    while (editableText->moveNext()) {
        const auto cursor = editableText->getCursorUtf8();
        EXPECT_GT(cursor, previous);
        EXPECT_EQ(cursor, editableText->snapUtf8(cursor, milestro_text::TextBoundarySnapMode::Nearest));
        EXPECT_EQ(cursor, editableText->snapUtf8(previous, milestro_text::TextBoundarySnapMode::Next));
        previous = cursor;
        ++steps;
    }

    EXPECT_EQ(previous, text.size());
    EXPECT_GT(steps, 1);
}

TEST_F(EditableTextTest, DeleteForwardUsesThaiBoundaryInsteadOfRawBytes) {
    const std::string thai = "\xE0\xB8\xAA\xE0\xB8\xA7\xE0\xB8\xB1\xE0\xB8\xAA\xE0\xB8\x94\xE0\xB8\xB5";
    auto editableText = MakeEditableText();
    editableText->setText(thai.c_str(), thai.size());
    editableText->setCursorUtf8(0, skia::textlayout::Affinity::kDownstream);

    const auto firstBoundary = editableText->snapUtf8(0, milestro_text::TextBoundarySnapMode::Next);
    ASSERT_GT(firstBoundary, 0U);
    ASSERT_LE(firstBoundary, thai.size());

    ASSERT_TRUE(editableText->deleteForward());
    EXPECT_EQ(editableText->getText().size(), thai.size() - firstBoundary);
    EXPECT_EQ(editableText->getCursorUtf8(), 0U);
}

TEST_F(EditableTextTest, CaretMetricsHitTestAndVerticalScrollAreNative) {
    const std::string text = "ASCII long horizontal input 1234567890";
    auto editableText = MakeEditableText();
    editableText->setViewport(80, 64);
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(text.size(), skia::textlayout::Affinity::kDownstream);

    const auto metrics = editableText->getMetrics();
    const auto caret = editableText->getCaretRect();
    EXPECT_GT(editableText->getLineCount(), 1U);
    EXPECT_FLOAT_EQ(metrics.contentWidth, metrics.viewportWidth);
    EXPECT_FLOAT_EQ(metrics.scrollX, 0.0f);
    EXPECT_GT(metrics.scrollY, 0.0f);
    EXPECT_GT(caret.right, caret.left);
    EXPECT_GT(caret.bottom, caret.top);
    EXPECT_GE(caret.top - metrics.scrollY, -0.001f);
    EXPECT_LE(caret.bottom - metrics.scrollY, metrics.viewportHeight + 0.001f);

    EXPECT_TRUE(editableText->hitTest(0, 18));
    EXPECT_LT(editableText->getCursorUtf8(), text.size());
    EXPECT_EQ(editableText->getCursorUtf8(),
              editableText->snapUtf8(editableText->getCursorUtf8(), milestro_text::TextBoundarySnapMode::Nearest));
}

TEST_F(EditableTextTest, CompositionEnsureVisibleUsesScrolledVerticalViewport) {
    const std::string text = "line one\nline two\nline three\nline four\nline five";
    const std::string composition = "\xE6\x97\xA5\xE6\x9C\xAC";
    auto editableText = MakeEditableText();
    editableText->setViewport(160, 72);
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(text.size(), skia::textlayout::Affinity::kDownstream);

    ASSERT_TRUE(editableText->setComposition(composition.c_str(), composition.size()));
    const auto metrics = editableText->getMetrics();
    const auto compositionRect = editableText->getCompositionRect();
    EXPECT_FLOAT_EQ(metrics.scrollX, 0.0f);
    EXPECT_GT(metrics.scrollY, 0.0f);
    EXPECT_GE(compositionRect.top - metrics.scrollY, -0.001f);
    EXPECT_LE(compositionRect.bottom - metrics.scrollY, metrics.viewportHeight + 0.001f);
}

TEST_F(EditableTextTest, ManualVerticalScrollClampsAndLeavesEnsureVisibleIntact) {
    const std::string text = "line one\nline two\nline three\nline four\nline five";
    auto editableText = MakeEditableText();
    editableText->setViewport(160, 72);
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(text.size(), skia::textlayout::Affinity::kDownstream);

    const auto initialMetrics = editableText->getMetrics();
    ASSERT_GT(initialMetrics.height, initialMetrics.viewportHeight);
    ASSERT_GT(initialMetrics.scrollY, 0.0f);
    const auto maxScrollY = std::ceil(initialMetrics.height - initialMetrics.viewportHeight);

    EXPECT_TRUE(editableText->scrollByY(-100000.0f));
    EXPECT_FLOAT_EQ(editableText->getMetrics().scrollY, 0.0f);
    EXPECT_FALSE(editableText->scrollByY(-1.0f));

    EXPECT_TRUE(editableText->scrollByY(maxScrollY * 2.0f));
    EXPECT_FLOAT_EQ(editableText->getMetrics().scrollY, maxScrollY);
    EXPECT_FALSE(editableText->scrollByY(1.0f));

    EXPECT_TRUE(editableText->scrollByY(-100000.0f));
    EXPECT_FLOAT_EQ(editableText->getMetrics().scrollY, 0.0f);
    editableText->ensureCaretVisible();
    EXPECT_GT(editableText->getMetrics().scrollY, 0.0f);
}

TEST_F(EditableTextTest, ManualVerticalScrollDoesNotConsumeWhenContentFits) {
    auto editableText = MakeEditableText();
    editableText->setViewport(320, 64);
    editableText->setText("short", 5);

    const auto metrics = editableText->getMetrics();
    ASSERT_FLOAT_EQ(metrics.scrollY, 0.0f);
    ASSERT_LE(metrics.height, metrics.viewportHeight);
    EXPECT_FALSE(editableText->scrollByY(48.0f));
    EXPECT_FLOAT_EQ(editableText->getMetrics().scrollY, 0.0f);
}

TEST_F(EditableTextTest, MixedEmojiCjkAndLongNumberWrapWithoutHorizontalScroll) {
    const std::string firstRuntimeCase = "\xF0\x9F\xA4\x94 \xF0\xB0\xBB\x9D \xF0\x9F\xAB\x84 \xF0\x9F\xA4\xB0 "
                                         "\xF0\x9F\xA7\x91\xE2\x80\x8D\xF0\x9F\xA7\x91\xE2\x80\x8D\xF0\x9F\xA7\x92 "
                                         "\xE6\xB5\x8B\xE8\xAF\x95 123 "
                                         "3.14159265358979323846264338327950288419716939937510";
    const std::string secondRuntimeCase =
            "\xF0\x9F\xA4\x94 \xF0\xB0\xBB\x9D \xF0\x9F\xAB\x84 \xF0\x9F\xA4\xB0 "
            "\xF0\x9F\xA7\x91\xE2\x80\x8D\xF0\x9F\xA7\x91\xE2\x80\x8D\xF0\x9F\xA7\x92 "
            "\xE6\xB5\x8B\xE8\xAF\x95 123 "
            "\xE5\x95\x8A\xE5\x90\xA7\xE6\xAC\xA1\xE7\x9A\x84\xE9\xA2\x9D\xE4\xBD\x9B\xE6\xAD\x8C "
            "3.14159265358979323846264338327950288";

    ExpectWrappedMultiLineNoHorizontalScroll(firstRuntimeCase);
    ExpectWrappedMultiLineNoHorizontalScroll(secondRuntimeCase);
}

TEST_F(EditableTextTest, WrapModeSoftWrapsLongTextWithoutHorizontalScroll) {
    const std::string text = "soft wrap keeps this long text inside the viewport 12345678901234567890";
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true);
    editableText->setViewport(96, 72);
    editableText->setSoftWrap(true);
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(text.size(), skia::textlayout::Affinity::kDownstream);

    const auto metrics = editableText->getMetrics();
    EXPECT_GT(editableText->getLineCount(), 1U);
    EXPECT_FLOAT_EQ(metrics.contentWidth, metrics.viewportWidth);
    EXPECT_FLOAT_EQ(metrics.scrollX, 0.0f);
    EXPECT_FALSE(editableText->scrollByX(48.0f));
    EXPECT_FLOAT_EQ(editableText->getMetrics().scrollX, 0.0f);
}

TEST_F(EditableTextTest, NoWrapModeKeepsLongNumberOnOneLineAndScrollsHorizontally) {
    const std::string text = "12345678901234567890123456789012345678901234567890";
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true);
    editableText->setViewport(96, 72);
    editableText->setSoftWrap(false);
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(text.size(), skia::textlayout::Affinity::kDownstream);

    const auto metrics = editableText->getMetrics();
    const auto caret = editableText->getCaretRect();
    EXPECT_EQ(editableText->getLineCount(), 1U);
    EXPECT_GT(metrics.contentWidth, metrics.viewportWidth);
    EXPECT_GT(metrics.scrollX, 0.0f);
    EXPECT_LE(caret.right - metrics.scrollX, metrics.viewportWidth + 0.001f);
    EXPECT_GE(caret.left - metrics.scrollX, -0.001f);

    EXPECT_TRUE(editableText->scrollByX(-metrics.scrollX));
    EXPECT_FLOAT_EQ(editableText->getMetrics().scrollX, 0.0f);
}

TEST_F(EditableTextTest, NoWrapSingleLineCenterAndEndAlignTextInsideViewport) {
    ExpectSingleLineInkInsideViewport(::skia::textlayout::TextAlign::kCenter,
                                      ::skia::textlayout::TextDirection::kLtr,
                                      40.0f,
                                      280.0f);
    ExpectSingleLineInkInsideViewport(::skia::textlayout::TextAlign::kRight,
                                      ::skia::textlayout::TextDirection::kLtr,
                                      120.0f,
                                      320.0f);
    ExpectSingleLineInkInsideViewport(::skia::textlayout::TextAlign::kEnd,
                                      ::skia::textlayout::TextDirection::kLtr,
                                      120.0f,
                                      320.0f);
    ExpectSingleLineInkInsideViewport(::skia::textlayout::TextAlign::kEnd,
                                      ::skia::textlayout::TextDirection::kRtl,
                                      0.0f,
                                      200.0f);
}

TEST_F(EditableTextTest, SharedNoWrapMeasurementKeepsMixedPiLineOnOneLine) {
    const auto text = MixedNoWrapPiText();
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, true);
    editableText->setViewport(320, 160);
    editableText->setSoftWrap(false);
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(text.size(), skia::textlayout::Affinity::kDownstream);

    const auto metrics = editableText->getMetrics();
    ASSERT_EQ(editableText->getLineCount(), 1U);
    EXPECT_GT(metrics.contentWidth, metrics.viewportWidth);
    EXPECT_GT(metrics.scrollX, 0.0f);

    milestro_text::EditableTextLineMetrics lineMetrics;
    ASSERT_TRUE(editableText->getLineMetrics(0, lineMetrics));
    EXPECT_EQ(lineMetrics.startUtf8, 0U);
    EXPECT_EQ(lineMetrics.endUtf8, text.size());
}

TEST_F(EditableTextTest, FocusedEllipsisUsesNoWrapEditScrollForMixedPiLine) {
    const auto text = MixedNoWrapPiText();
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, false);
    editableText->setViewport(160, 96);
    editableText->setSoftWrap(false);
    editableText->setTextOverflow(milestro_text::TextOverflow::Ellipsis);
    editableText->setFocused(true);
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(text.size(), skia::textlayout::Affinity::kDownstream);

    const auto metrics = editableText->getMetrics();
    const auto caret = editableText->getCaretRect();
    ASSERT_EQ(editableText->getLineCount(), 1U);
    EXPECT_GT(metrics.contentWidth, metrics.viewportWidth);
    EXPECT_GT(metrics.scrollX, 0.0f);
    EXPECT_LE(caret.right - metrics.scrollX, metrics.viewportWidth + 0.001f);
    EXPECT_EQ(editableText->getText(), text);

    milestro_text::EditableTextLineMetrics lineMetrics;
    ASSERT_TRUE(editableText->getLineMetrics(0, lineMetrics));
    EXPECT_EQ(lineMetrics.startUtf8, 0U);
    EXPECT_EQ(lineMetrics.endUtf8, text.size());
}

TEST_F(EditableTextTest, UnfocusedEllipsisIsDisplayOnlyAndDoesNotMutateEditingState) {
    const auto text = MixedNoWrapPiText();
    auto focusedEditableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, false);
    focusedEditableText->setViewport(160, 96);
    focusedEditableText->setSoftWrap(false);
    focusedEditableText->setTextOverflow(milestro_text::TextOverflow::Ellipsis);
    focusedEditableText->setText(text.c_str(), text.size());
    focusedEditableText->setCursorUtf8(text.size(), skia::textlayout::Affinity::kDownstream);

    auto unfocusedEditableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, false);
    unfocusedEditableText->setViewport(160, 96);
    unfocusedEditableText->setSoftWrap(false);
    unfocusedEditableText->setTextOverflow(milestro_text::TextOverflow::Ellipsis);
    unfocusedEditableText->setText(text.c_str(), text.size());
    unfocusedEditableText->setCursorUtf8(text.size(), skia::textlayout::Affinity::kDownstream);
    ASSERT_TRUE(unfocusedEditableText->setSelectionUtf8(0,
                                                    text.size(),
                                                    skia::textlayout::Affinity::kDownstream,
                                                    skia::textlayout::Affinity::kDownstream));
    unfocusedEditableText->setFocused(false);

    const auto beforeSelection = unfocusedEditableText->getSelection();
    const auto beforeScrollX = unfocusedEditableText->getMetrics().scrollX;
    ASSERT_GT(beforeScrollX, 0.0f);

    const auto focusedPaint = PaintSnapshot(*focusedEditableText, 260, 96, 160.0f, 96.0f);
    const auto unfocusedPaint = PaintSnapshot(*unfocusedEditableText, 260, 96, 160.0f, 96.0f);
    EXPECT_FALSE(ImagesEqual(focusedPaint, unfocusedPaint));
    EXPECT_EQ(CountInkPixels(unfocusedPaint, 160, 260), 0U);

    EXPECT_EQ(unfocusedEditableText->getText(), text);
    EXPECT_EQ(unfocusedEditableText->getCursorUtf8(), text.size());
    const auto afterSelection = unfocusedEditableText->getSelection();
    EXPECT_EQ(afterSelection.anchorUtf8, beforeSelection.anchorUtf8);
    EXPECT_EQ(afterSelection.focusUtf8, beforeSelection.focusUtf8);
    EXPECT_EQ(afterSelection.startUtf8, beforeSelection.startUtf8);
    EXPECT_EQ(afterSelection.endUtf8, beforeSelection.endUtf8);
    EXPECT_EQ(unfocusedEditableText->getMetrics().scrollX, beforeScrollX);
}

TEST_F(EditableTextTest, UnfocusedOverflowCanPaintPastSingleLineViewport) {
    const std::string text = "123456789012345678901234567890";
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, false);
    editableText->setViewport(96, 72);
    editableText->setSoftWrap(false);
    editableText->setTextOverflow(milestro_text::TextOverflow::Overflow);
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(0, skia::textlayout::Affinity::kDownstream);
    editableText->setFocused(false);

    const auto image = PaintSnapshot(*editableText, 240, 72, 96.0f, 72.0f);
    EXPECT_GT(CountInkPixels(image, 96, 240), 0U);
}

TEST_F(EditableTextTest, MultilineIgnoresEllipsisDisplayMode) {
    const std::string text = "first long line wraps in multiline mode\nsecond line";
    auto clipEditableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, true);
    clipEditableText->setViewport(160, 120);
    clipEditableText->setSoftWrap(true);
    clipEditableText->setTextOverflow(milestro_text::TextOverflow::Clip);
    clipEditableText->setText(text.c_str(), text.size());
    clipEditableText->setFocused(false);

    auto ellipsisEditableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, true);
    ellipsisEditableText->setViewport(160, 120);
    ellipsisEditableText->setSoftWrap(true);
    ellipsisEditableText->setTextOverflow(milestro_text::TextOverflow::Ellipsis);
    ellipsisEditableText->setText(text.c_str(), text.size());
    ellipsisEditableText->setFocused(false);

    EXPECT_GT(ellipsisEditableText->getLineCount(), 1U);
    EXPECT_TRUE(ImagesEqual(PaintSnapshot(*clipEditableText, 160, 120), PaintSnapshot(*ellipsisEditableText, 160, 120)));
}

TEST_F(EditableTextTest, CompositionSuppressesUnfocusedEllipsisDisplay) {
    const std::string text = "123456789012345678901234567890";
    const std::string composition = "\xE6\x97\xA5";
    auto withoutComposition = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, false);
    withoutComposition->setViewport(96, 72);
    withoutComposition->setSoftWrap(false);
    withoutComposition->setTextOverflow(milestro_text::TextOverflow::Ellipsis);
    withoutComposition->setText(text.c_str(), text.size());
    withoutComposition->setFocused(false);

    auto focusedWithComposition = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, false);
    focusedWithComposition->setViewport(96, 72);
    focusedWithComposition->setSoftWrap(false);
    focusedWithComposition->setTextOverflow(milestro_text::TextOverflow::Ellipsis);
    focusedWithComposition->setText(text.c_str(), text.size());
    focusedWithComposition->setCursorUtf8(text.size(), skia::textlayout::Affinity::kDownstream);
    ASSERT_TRUE(focusedWithComposition->setComposition(composition.c_str(), composition.size()));

    auto withComposition = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, false);
    withComposition->setViewport(96, 72);
    withComposition->setSoftWrap(false);
    withComposition->setTextOverflow(milestro_text::TextOverflow::Ellipsis);
    withComposition->setText(text.c_str(), text.size());
    withComposition->setCursorUtf8(text.size(), skia::textlayout::Affinity::kDownstream);
    ASSERT_TRUE(withComposition->setComposition(composition.c_str(), composition.size()));
    withComposition->setFocused(false);

    const auto withoutCompositionPaint = PaintSnapshot(*withoutComposition, 180, 72, 96.0f, 72.0f);
    const auto focusedWithCompositionPaint = PaintSnapshot(*focusedWithComposition, 180, 72, 96.0f, 72.0f);
    const auto withCompositionPaint = PaintSnapshot(*withComposition, 180, 72, 96.0f, 72.0f);
    EXPECT_FALSE(ImagesEqual(withoutCompositionPaint, withCompositionPaint));
    EXPECT_TRUE(ImagesEqual(focusedWithCompositionPaint, withCompositionPaint));
    EXPECT_EQ(CountInkPixels(withCompositionPaint, 96, 180), 0U);
    EXPECT_EQ(withComposition->getText(), text);
    EXPECT_TRUE(withComposition->hasComposition());
}

TEST_F(EditableTextTest, PresentationOffsetMovesTextSelectionAndCaretTogetherWithoutChangingMetrics) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, false);
    editableText->setViewport(200, 80);
    editableText->setText("abc", 3);
    editableText->setFocused(true);
    editableText->setCaretVisible(true);
    ASSERT_TRUE(editableText->selectAll());
    const auto metricsBefore = editableText->getMetrics();
    const auto selectionBefore = editableText->getSelection();

    const auto baseline = PaintSnapshot(*editableText, 320, 120, 200.0f, 80.0f, 20.0f, 10.0f);
    const auto translated = PaintSnapshot(*editableText, 320, 120, 200.0f, 80.0f, 20.0f, 10.0f, 7.0f, 5.0f);

    ASSERT_GT(CountInkPixels(baseline), 0U);
    ExpectImageTranslated(baseline, translated, 7, 5);
    const auto metricsAfter = editableText->getMetrics();
    const auto selectionAfter = editableText->getSelection();
    EXPECT_FLOAT_EQ(metricsAfter.scrollX, metricsBefore.scrollX);
    EXPECT_FLOAT_EQ(metricsAfter.scrollY, metricsBefore.scrollY);
    EXPECT_EQ(selectionAfter.anchorUtf8, selectionBefore.anchorUtf8);
    EXPECT_EQ(selectionAfter.focusUtf8, selectionBefore.focusUtf8);
}

TEST_F(EditableTextTest, PresentationOffsetMovesCompositionUnderlineWithSnapshot) {
    const std::string composition = "xy";
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, false);
    editableText->setViewport(200, 80);
    editableText->setText("abc", 3);
    editableText->setCursorUtf8(3, skia::textlayout::Affinity::kDownstream);
    editableText->setFocused(true);
    editableText->setCaretVisible(true);
    ASSERT_TRUE(editableText->setComposition(composition.c_str(), composition.size()));

    const auto baseline = PaintSnapshot(*editableText, 320, 120, 200.0f, 80.0f, 20.0f, 10.0f);
    const auto translated = PaintSnapshot(*editableText, 320, 120, 200.0f, 80.0f, 20.0f, 10.0f, 7.0f, 5.0f);

    ASSERT_GT(CountInkPixels(baseline), 0U);
    ExpectImageTranslated(baseline, translated, 7, 5);
    EXPECT_TRUE(editableText->hasComposition());
    EXPECT_EQ(editableText->getText(), "abc");
}

TEST_F(EditableTextTest, NoWrapModeOnlyBreaksAtHardNewlines) {
    const std::string firstLine = "123456789012345678901234567890";
    const std::string secondLine = "abc";
    const std::string text = firstLine + "\n" + secondLine;
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true);
    editableText->setViewport(96, 160);
    editableText->setSoftWrap(false);
    editableText->setText(text.c_str(), text.size());

    ASSERT_EQ(editableText->getLineCount(), 2U);
    milestro_text::EditableTextLineMetrics firstMetrics;
    milestro_text::EditableTextLineMetrics secondMetrics;
    ASSERT_TRUE(editableText->getLineMetrics(0, firstMetrics));
    ASSERT_TRUE(editableText->getLineMetrics(1, secondMetrics));
    EXPECT_EQ(firstMetrics.startUtf8, 0U);
    EXPECT_EQ(firstMetrics.endUtf8, firstLine.size());
    EXPECT_EQ(secondMetrics.startUtf8, firstLine.size() + 1U);
    EXPECT_EQ(secondMetrics.endUtf8, text.size());
    EXPECT_GT(editableText->getMetrics().contentWidth, editableText->getMetrics().viewportWidth);
}

TEST_F(EditableTextTest, NoWrapModeDoesNotSoftBreakMixedLineAfterTrailingNewlineInsert) {
    const auto text = MixedNoWrapPiText();
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, true);
    editableText->setViewport(320, 160);
    editableText->setSoftWrap(false);
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(text.size(), skia::textlayout::Affinity::kDownstream);
    ASSERT_GT(editableText->getMetrics().scrollX, 0.0f);

    editableText->insertText("\n", 1);

    EXPECT_EQ(editableText->getText(), text + "\n");
    EXPECT_EQ(editableText->getCursorUtf8(), text.size() + 1U);
    ASSERT_GE(editableText->getLineCount(), 1U);
    milestro_text::EditableTextLineMetrics firstMetrics;
    ASSERT_TRUE(editableText->getLineMetrics(0, firstMetrics));
    EXPECT_EQ(firstMetrics.startUtf8, 0U);
    EXPECT_EQ(firstMetrics.endUtf8, text.size());
    EXPECT_LE(editableText->getLineCount(), 2U);
}

TEST_F(EditableTextTest, LineEndUsesUtf8OffsetForMixedNoWrapLine) {
    const auto text = MixedNoWrapPiText();
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, true);
    editableText->setViewport(320, 160);
    editableText->setSoftWrap(false);
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(0, skia::textlayout::Affinity::kDownstream);

    ASSERT_TRUE(editableText->moveLineEnd());
    EXPECT_EQ(editableText->getCursorUtf8(), text.size());

    editableText->insertText("\n", 1);
    EXPECT_EQ(editableText->getText(), text + "\n");
}

TEST_F(EditableTextTest, FixedMarginsDoNotVerticallyCenterSingleVisualLine) {
    auto singleLineEditableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, false);
    singleLineEditableText->setViewport(320, 160);
    singleLineEditableText->setText("abc", 3);

    auto multiLineEditableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, true);
    multiLineEditableText->setViewport(320, 160);
    multiLineEditableText->setText("abc", 3);

    const auto singleLineCaret = singleLineEditableText->getCaretRect();
    const auto multiLineCaret = multiLineEditableText->getCaretRect();
    EXPECT_NEAR(singleLineCaret.top, 0.0f, 1.0f);
    EXPECT_NEAR(multiLineCaret.top, 0.0f, 1.0f);
}

TEST_F(EditableTextTest, AutoVerticalMarginsMoveContentWithinViewport) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, true);
    editableText->setViewport(320, 160);
    editableText->setText("abc", 3);

    editableText->setAutoMargin(false, false, false, false);
    const auto startCaret = editableText->getCaretRect();
    EXPECT_NEAR(startCaret.top, 0.0f, 1.0f);

    editableText->setAutoMargin(false, true, false, true);
    const auto centerCaret = editableText->getCaretRect();
    EXPECT_GT(centerCaret.top, startCaret.top + 20.0f);
    EXPECT_LT(centerCaret.bottom, 160.0f);

    editableText->setAutoMargin(false, true, false, false);
    const auto endCaret = editableText->getCaretRect();
    EXPECT_GT(endCaret.top, centerCaret.top + 20.0f);
    EXPECT_LE(endCaret.bottom, 160.0f);
}

TEST_F(EditableTextTest, AutoHorizontalMarginsMoveContentWithinViewport) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, true);
    editableText->setViewport(320, 96);
    editableText->setSoftWrap(false);
    editableText->setText("abc", 3);
    editableText->setCursorUtf8(0, skia::textlayout::Affinity::kDownstream);

    editableText->setAutoMargin(false, false, false, false);
    const auto startCaret = editableText->getCaretRect();
    EXPECT_NEAR(startCaret.left, 0.0f, 1.0f);

    editableText->setAutoMargin(true, false, true, false);
    const auto centerCaret = editableText->getCaretRect();
    EXPECT_GT(centerCaret.left, startCaret.left + 40.0f);
    EXPECT_LT(centerCaret.right, 320.0f);

    editableText->setAutoMargin(true, false, false, false);
    const auto endCaret = editableText->getCaretRect();
    EXPECT_GT(endCaret.left, centerCaret.left + 40.0f);
    EXPECT_LE(endCaret.right, 320.0f);
}

TEST_F(EditableTextTest, MaskInputDoesNotMutateTextSelectionOrEditingOffsets) {
    const std::string text = "ab\xE6\x97\xA5\xE6\x9C\xAC\xF0\x9F\x91\x8D";
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, false, true);
    editableText->setViewport(320, 160);
    editableText->setText(text.c_str(), text.size());

    editableText->setMaskInput(true);
    EXPECT_TRUE(editableText->getMaskInput());
    EXPECT_EQ(editableText->getText(), text);

    const auto selectionStart = text.find("\xE6\x97\xA5");
    ASSERT_NE(selectionStart, std::string::npos);
    ASSERT_TRUE(editableText->setSelectionUtf8(selectionStart,
                                           text.size(),
                                           skia::textlayout::Affinity::kDownstream,
                                           skia::textlayout::Affinity::kDownstream));
    auto selection = editableText->getSelection();
    ASSERT_TRUE(selection.hasSelection);
    EXPECT_EQ(selection.startUtf8, selectionStart);
    EXPECT_EQ(selection.endUtf8, text.size());

    editableText->insertText("X", 1);
    EXPECT_EQ(editableText->getText(), text.substr(0, selectionStart) + "X");
    EXPECT_EQ(editableText->getCursorUtf8(), selectionStart + 1U);
}

TEST_F(EditableTextTest, MaskInputRendersOneMaskClusterPerVisibleTextCluster) {
    const std::string text = "ab"
                             "\xE6\x97\xA5\xE6\x9C\xAC"
                             "e\xCC\x81"
                             "\xF0\x9F\x91\x8D\xF0\x9F\x8F\xBD"
                             "\xF0\x9F\x91\xA8\xE2\x80\x8D\xF0\x9F\x91\xA9\xE2\x80\x8D\xF0\x9F\x91\xA7";
    const auto clusterCount = GraphemeClusterCount(text);
    ASSERT_GT(clusterCount, 1U);

    auto maskedEditableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, true);
    maskedEditableText->setViewport(520, 120);
    maskedEditableText->setSoftWrap(false);
    maskedEditableText->setText(text.c_str(), text.size());
    maskedEditableText->setMaskInput(true);
    maskedEditableText->setMaskChar("#", 1);

    std::string expectedMask(clusterCount, '#');
    auto expectedEditableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, true);
    expectedEditableText->setViewport(520, 120);
    expectedEditableText->setSoftWrap(false);
    expectedEditableText->setText(expectedMask.c_str(), expectedMask.size());

    EXPECT_TRUE(ImagesEqual(PaintSnapshot(*maskedEditableText, 520, 120), PaintSnapshot(*expectedEditableText, 520, 120)));
    EXPECT_EQ(maskedEditableText->getText(), text);
    EXPECT_EQ(maskedEditableText->getCursorUtf8(), 0U);

    maskedEditableText->setCursorUtf8(text.size(), skia::textlayout::Affinity::kDownstream);
    ASSERT_TRUE(maskedEditableText->deleteBackward());
    EXPECT_EQ(maskedEditableText->getText(),
              text.substr(0,
                          text.size() - std::string("\xF0\x9F\x91\xA8\xE2\x80\x8D"
                                                    "\xF0\x9F\x91\xA9\xE2\x80\x8D"
                                                    "\xF0\x9F\x91\xA7")
                                                .size()));
}

TEST_F(EditableTextTest, MaskCharUsesFirstVisibleClusterAndFallbackForEmptyInput) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, true);
    editableText->setViewport(240, 96);
    editableText->setSoftWrap(false);
    editableText->setText("abc", 3);
    editableText->setMaskInput(true);
    editableText->setMaskChar("XY", 2);

    auto expectedX = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, true);
    expectedX->setViewport(240, 96);
    expectedX->setSoftWrap(false);
    expectedX->setText("XXX", 3);
    EXPECT_TRUE(ImagesEqual(PaintSnapshot(*editableText, 240, 96), PaintSnapshot(*expectedX, 240, 96)));

    editableText->setMaskChar(nullptr, 0);
    auto expectedFallback = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, true);
    expectedFallback->setViewport(240, 96);
    expectedFallback->setSoftWrap(false);
    expectedFallback->setText("***", 3);
    EXPECT_TRUE(ImagesEqual(PaintSnapshot(*editableText, 240, 96), PaintSnapshot(*expectedFallback, 240, 96)));
}

TEST_F(EditableTextTest, MaskInputPreservesHardNewlineLineBoundaries) {
    const std::string firstLine = "abc";
    const std::string secondLine = "\xE6\x97\xA5\xE6\x9C\xAC";
    const std::string text = firstLine + "\n" + secondLine;
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, false, true);
    editableText->setViewport(320, 160);
    editableText->setText(text.c_str(), text.size());
    editableText->setMaskInput(true);

    ASSERT_EQ(editableText->getLineCount(), 2U);
    milestro_text::EditableTextLineMetrics firstMetrics;
    milestro_text::EditableTextLineMetrics secondMetrics;
    ASSERT_TRUE(editableText->getLineMetrics(0, firstMetrics));
    ASSERT_TRUE(editableText->getLineMetrics(1, secondMetrics));
    EXPECT_EQ(firstMetrics.startUtf8, 0U);
    EXPECT_EQ(firstMetrics.endUtf8, firstLine.size());
    EXPECT_EQ(secondMetrics.startUtf8, firstLine.size() + 1U);
    EXPECT_EQ(secondMetrics.endUtf8, text.size());
}

TEST_F(EditableTextTest, EmptyTextCaretUsesTextMetricsInsteadOfViewportHeight) {
    auto editableText = MakeEditableText();
    editableText->setViewport(320, 96);
    editableText->setText("", 0);

    const auto caret = editableText->getCaretRect();
    EXPECT_GT(caret.right, caret.left);
    EXPECT_GT(caret.bottom, caret.top);
    EXPECT_LT(caret.bottom - caret.top, 96.0f);
}

TEST_F(EditableTextTest, MixedScriptInputKeepsSingleLineBaselineStable) {
    auto editableText = MakeEditableText();
    editableText->setViewport(320, 96);

    editableText->setText("123", 3);
    milestro_text::EditableTextLineMetrics asciiMetrics;
    ASSERT_TRUE(editableText->getLineMetrics(0, asciiMetrics));
    const auto asciiCaret = editableText->getCaretRect();

    const std::string mixed = "123\xE4\xB8\xAD\xE6\x96\x87";
    editableText->setText(mixed.c_str(), mixed.size());
    milestro_text::EditableTextLineMetrics mixedMetrics;
    ASSERT_TRUE(editableText->getLineMetrics(0, mixedMetrics));
    const auto mixedCaret = editableText->getCaretRect();

    EXPECT_NEAR(mixedMetrics.baseline, asciiMetrics.baseline, 0.5f);
    EXPECT_NEAR(mixedCaret.top, asciiCaret.top, 0.5f);
    EXPECT_NEAR(mixedCaret.bottom, asciiCaret.bottom, 0.5f);
}

TEST_F(EditableTextTest, CompositionIsTransientUntilCommit) {
    const std::string committed = "ab";
    const std::string composition = "\xE6\x97\xA5";
    auto editableText = MakeEditableText();
    editableText->setText(committed.c_str(), committed.size());
    editableText->setCursorUtf8(1, skia::textlayout::Affinity::kDownstream);

    ASSERT_TRUE(editableText->setComposition(composition.c_str(), composition.size()));
    EXPECT_EQ(editableText->getText(), committed);
    EXPECT_EQ(editableText->getCursorUtf8(), 1U);

    const auto compositionRect = editableText->getCompositionRect();
    const auto caretRect = editableText->getCaretRect();
    EXPECT_GT(compositionRect.right, compositionRect.left);
    EXPECT_GT(compositionRect.bottom, compositionRect.top);
    EXPECT_GE(caretRect.left, compositionRect.left);

    ASSERT_TRUE(editableText->commitComposition(composition.c_str(), composition.size()));
    EXPECT_EQ(editableText->getText(), "a" + composition + "b");
    EXPECT_EQ(editableText->getCursorUtf8(), 1U + composition.size());
}

TEST_F(EditableTextTest, CompositionClearDoesNotMutateCommittedText) {
    const std::string committed = "ab";
    const std::string composition = "\xE3\x81\x8B";
    auto editableText = MakeEditableText();
    editableText->setText(committed.c_str(), committed.size());
    editableText->setCursorUtf8(1, skia::textlayout::Affinity::kDownstream);

    ASSERT_TRUE(editableText->setComposition(composition.c_str(), composition.size()));
    ASSERT_TRUE(editableText->clearComposition());
    EXPECT_EQ(editableText->getText(), committed);
    EXPECT_EQ(editableText->getCursorUtf8(), 1U);
    EXPECT_FALSE(editableText->clearComposition());
}

TEST_F(EditableTextTest, EmptyCommitUsesCurrentCompositionText) {
    const std::string composition = "\xE4\xBD\xA0";
    auto editableText = MakeEditableText();
    editableText->setText("", 0);

    ASSERT_TRUE(editableText->setComposition(composition.c_str(), composition.size()));
    ASSERT_TRUE(editableText->commitComposition(nullptr, 0));
    EXPECT_EQ(editableText->getText(), composition);
    EXPECT_EQ(editableText->getCursorUtf8(), composition.size());
}

TEST_F(EditableTextTest, SelectionReplacementUsesClusterBoundaries) {
    const std::string family = "\xF0\x9F\x91\xA8\xE2\x80\x8D\xF0\x9F\x91\xA9\xE2\x80\x8D\xF0\x9F\x91\xA7";
    const std::string text = "a" + family + "b";
    auto editableText = MakeEditableText();
    editableText->setText(text.c_str(), text.size());

    ASSERT_TRUE(editableText->setSelectionUtf8(1,
                                           1 + family.size(),
                                           skia::textlayout::Affinity::kDownstream,
                                           skia::textlayout::Affinity::kDownstream));
    const auto selection = editableText->getSelection();
    ASSERT_TRUE(selection.hasSelection);
    EXPECT_EQ(selection.startUtf8, 1U);
    EXPECT_EQ(selection.endUtf8, 1U + family.size());

    editableText->insertText("X", 1);
    EXPECT_EQ(editableText->getText(), "aXb");
    EXPECT_EQ(editableText->getCursorUtf8(), 2U);
    EXPECT_FALSE(editableText->hasSelection());
}

TEST_F(EditableTextTest, DeleteBackwardAndForwardRemoveSelectionFirst) {
    auto editableText = MakeEditableText();
    editableText->setText("abcd", 4);

    ASSERT_TRUE(editableText->setSelectionUtf8(1,
                                           3,
                                           skia::textlayout::Affinity::kDownstream,
                                           skia::textlayout::Affinity::kDownstream));
    ASSERT_TRUE(editableText->deleteBackward());
    EXPECT_EQ(editableText->getText(), "ad");
    EXPECT_EQ(editableText->getCursorUtf8(), 1U);
    EXPECT_FALSE(editableText->hasSelection());

    editableText->setText("abcd", 4);
    ASSERT_TRUE(editableText->setSelectionUtf8(1,
                                           3,
                                           skia::textlayout::Affinity::kDownstream,
                                           skia::textlayout::Affinity::kDownstream));
    ASSERT_TRUE(editableText->deleteForward());
    EXPECT_EQ(editableText->getText(), "ad");
    EXPECT_EQ(editableText->getCursorUtf8(), 1U);
    EXPECT_FALSE(editableText->hasSelection());
}

TEST_F(EditableTextTest, MovementCanExtendAndCollapseSelection) {
    auto editableText = MakeEditableText();
    editableText->setText("abcd", 4);
    editableText->setCursorUtf8(1, skia::textlayout::Affinity::kDownstream);

    ASSERT_TRUE(editableText->moveNext(true));
    auto selection = editableText->getSelection();
    ASSERT_TRUE(selection.hasSelection);
    EXPECT_EQ(selection.anchorUtf8, 1U);
    EXPECT_EQ(selection.focusUtf8, 2U);
    EXPECT_EQ(selection.startUtf8, 1U);
    EXPECT_EQ(selection.endUtf8, 2U);

    ASSERT_TRUE(editableText->moveNext(false));
    selection = editableText->getSelection();
    EXPECT_FALSE(selection.hasSelection);
    EXPECT_EQ(editableText->getCursorUtf8(), 2U);

    ASSERT_TRUE(editableText->movePrevious(true));
    selection = editableText->getSelection();
    ASSERT_TRUE(selection.hasSelection);
    EXPECT_EQ(selection.startUtf8, 1U);
    EXPECT_EQ(selection.endUtf8, 2U);
}

TEST_F(EditableTextTest, NewlineIsPlainTextAndCreatesParagraphLines) {
    auto editableText = MakeEditableText();
    const std::string text = "ab\ncd";
    editableText->setText(text.c_str(), text.size());

    EXPECT_EQ(editableText->getText(), text);
    EXPECT_EQ(editableText->getLineCount(), 2U);

    milestro_text::EditableTextLineMetrics firstLine;
    milestro_text::EditableTextLineMetrics secondLine;
    ASSERT_TRUE(editableText->getLineMetrics(0, firstLine));
    ASSERT_TRUE(editableText->getLineMetrics(1, secondLine));
    EXPECT_EQ(firstLine.startUtf8, 0U);
    EXPECT_EQ(firstLine.endUtf8, 2U);
    EXPECT_EQ(secondLine.startUtf8, 3U);
    EXPECT_EQ(secondLine.endUtf8, text.size());

    editableText->setCursorUtf8(3, skia::textlayout::Affinity::kDownstream);
    ASSERT_TRUE(editableText->deleteBackward());
    EXPECT_EQ(editableText->getText(), "abcd");
    EXPECT_EQ(editableText->getLineCount(), 1U);
    EXPECT_EQ(editableText->getCursorUtf8(), 2U);
}

TEST_F(EditableTextTest, CaretMovesToEmptyTrailingLineAfterInsertedNewline) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, true);
    editableText->setViewport(320, 160);
    editableText->setText("ab", 2);
    editableText->setCursorUtf8(2, skia::textlayout::Affinity::kDownstream);
    const auto firstLineCaret = editableText->getCaretRect();

    editableText->insertText("\n", 1);

    EXPECT_EQ(editableText->getText(), "ab\n");
    EXPECT_EQ(editableText->getCursorUtf8(), 3U);
    const auto trailingLineCaret = editableText->getCaretRect();
    EXPECT_GT(trailingLineCaret.top, firstLineCaret.top + 1.0f);
    EXPECT_GT(trailingLineCaret.bottom, firstLineCaret.bottom + 1.0f);
    EXPECT_NEAR(trailingLineCaret.left, 0.0f, 0.001f);
}

TEST_F(EditableTextTest, TrailingAsciiSpacesAdvanceCaretAndEditingState) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true);
    editableText->setSoftWrap(false);
    editableText->setText("ab", 2);
    editableText->setCursorUtf8(2, skia::textlayout::Affinity::kDownstream);
    const auto beforeSpace = editableText->getCaretRect();

    editableText->insertText(" ", 1);
    const auto afterOneSpace = editableText->getCaretRect();
    EXPECT_EQ(editableText->getText(), "ab ");
    EXPECT_EQ(editableText->getCursorUtf8(), 3U);
    EXPECT_FALSE(editableText->hasSelection());
    EXPECT_GT(afterOneSpace.left, beforeSpace.left);

    editableText->insertText(" ", 1);
    const auto afterTwoSpaces = editableText->getCaretRect();
    EXPECT_EQ(editableText->getText(), "ab  ");
    EXPECT_EQ(editableText->getCursorUtf8(), 4U);
    EXPECT_GT(afterTwoSpaces.left, afterOneSpace.left);

    ASSERT_TRUE(editableText->movePrevious(true));
    const auto selection = editableText->getSelection();
    ASSERT_TRUE(selection.hasSelection);
    EXPECT_EQ(selection.startUtf8, 3U);
    EXPECT_EQ(selection.endUtf8, 4U);
    EXPECT_NEAR(editableText->getCaretRect().left, afterOneSpace.left, 0.001f);
    const auto selectionRects = editableText->getSelectionRects();
    ASSERT_FALSE(selectionRects.empty());
    EXPECT_GT(selectionRects.back().right, selectionRects.back().left);

    ASSERT_TRUE(editableText->moveNext(false));
    EXPECT_FALSE(editableText->hasSelection());
    EXPECT_EQ(editableText->getCursorUtf8(), 4U);
    EXPECT_NEAR(editableText->getCaretRect().left, afterTwoSpaces.left, 0.001f);

    ASSERT_TRUE(editableText->deleteBackward());
    EXPECT_EQ(editableText->getText(), "ab ");
    EXPECT_NEAR(editableText->getCaretRect().left, afterOneSpace.left, 0.001f);
    ASSERT_TRUE(editableText->undo());
    EXPECT_EQ(editableText->getText(), "ab  ");
    EXPECT_NEAR(editableText->getCaretRect().left, afterTwoSpaces.left, 0.001f);
    ASSERT_TRUE(editableText->redo());
    EXPECT_EQ(editableText->getText(), "ab ");
    EXPECT_NEAR(editableText->getCaretRect().left, afterOneSpace.left, 0.001f);
}

TEST_F(EditableTextTest, TrailingAsciiSpacesAdvanceAtAlignedAndExplicitLineEnds) {
    const std::vector<::skia::textlayout::TextAlign> alignments = {
            ::skia::textlayout::TextAlign::kLeft,
            ::skia::textlayout::TextAlign::kCenter,
            ::skia::textlayout::TextAlign::kRight,
    };

    for (const auto alignment: alignments) {
        auto editableText = MakeEditableText(alignment, true, true);
        editableText->setViewport(320, 160);
        editableText->setSoftWrap(false);

        const std::string text = "ab  \ncd  ";
        editableText->setText(text.c_str(), text.size());

        editableText->setCursorUtf8(2, skia::textlayout::Affinity::kDownstream);
        const auto firstLineBeforeSpaces = editableText->getCaretRect();
        editableText->setCursorUtf8(3, skia::textlayout::Affinity::kDownstream);
        const auto firstLineAfterOneSpace = editableText->getCaretRect();
        editableText->setCursorUtf8(4, skia::textlayout::Affinity::kDownstream);
        const auto firstLineAfterTwoSpaces = editableText->getCaretRect();
        EXPECT_GT(firstLineAfterOneSpace.left, firstLineBeforeSpaces.left);
        EXPECT_GT(firstLineAfterTwoSpaces.left, firstLineAfterOneSpace.left);
        EXPECT_NEAR(firstLineAfterTwoSpaces.top, firstLineBeforeSpaces.top, 0.001f);

        editableText->setCursorUtf8(7, skia::textlayout::Affinity::kDownstream);
        const auto finalLineBeforeSpaces = editableText->getCaretRect();
        editableText->setCursorUtf8(8, skia::textlayout::Affinity::kDownstream);
        const auto finalLineAfterOneSpace = editableText->getCaretRect();
        editableText->setCursorUtf8(9, skia::textlayout::Affinity::kDownstream);
        const auto finalLineAfterTwoSpaces = editableText->getCaretRect();
        EXPECT_GT(finalLineAfterOneSpace.left, finalLineBeforeSpaces.left);
        EXPECT_GT(finalLineAfterTwoSpaces.left, finalLineAfterOneSpace.left);
        EXPECT_NEAR(finalLineAfterTwoSpaces.top, finalLineBeforeSpaces.top, 0.001f);
        EXPECT_GT(finalLineAfterTwoSpaces.top, firstLineAfterTwoSpaces.top);
    }
}

TEST_F(EditableTextTest, SoftWrappedTrailingSpaceAdvancesCaretOnItsResolvedLine) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, true);
    editableText->setViewport(58, 160);
    editableText->setSoftWrap(true);
    const std::string text = "ab  cd";
    editableText->setText(text.c_str(), text.size());

    ASSERT_GT(editableText->getLineCount(), 1U);
    milestro_text::EditableTextLineMetrics firstLine;
    ASSERT_TRUE(editableText->getLineMetrics(0, firstLine));
    ASSERT_GT(firstLine.endUtf8, firstLine.startUtf8);
    const auto trailingSpaceStart = text.find("  ");
    ASSERT_NE(trailingSpaceStart, std::string::npos);
    milestro_text::EditableTextLineMetrics secondLine;
    ASSERT_TRUE(editableText->getLineMetrics(1, secondLine));
    ASSERT_EQ(firstLine.endUtf8, trailingSpaceStart);
    ASSERT_GT(secondLine.startUtf8, trailingSpaceStart + 1);

    editableText->setCursorUtf8(trailingSpaceStart, skia::textlayout::Affinity::kUpstream);
    const auto beforeTrailingSpace = editableText->getCaretRect();
    editableText->setCursorUtf8(trailingSpaceStart + 1, skia::textlayout::Affinity::kUpstream);
    const auto afterTrailingSpace = editableText->getCaretRect();
    EXPECT_NEAR(afterTrailingSpace.top, beforeTrailingSpace.top, 0.001f);
    EXPECT_GT(afterTrailingSpace.left, beforeTrailingSpace.left);
    EXPECT_FLOAT_EQ(editableText->getMetrics().scrollX, 0.0f);

    auto unwrappedEditableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, true);
    unwrappedEditableText->setSoftWrap(false);
    unwrappedEditableText->setText(text.c_str(), text.size());
    unwrappedEditableText->setCursorUtf8(trailingSpaceStart, skia::textlayout::Affinity::kUpstream);
    const auto unwrappedBeforeSpace = unwrappedEditableText->getCaretRect();
    unwrappedEditableText->setCursorUtf8(trailingSpaceStart + 1, skia::textlayout::Affinity::kUpstream);
    const auto unwrappedAfterSpace = unwrappedEditableText->getCaretRect();
    EXPECT_NEAR(afterTrailingSpace.left - beforeTrailingSpace.left,
                unwrappedAfterSpace.left - unwrappedBeforeSpace.left,
                0.001f);

    editableText->setCursorUtf8(secondLine.startUtf8, skia::textlayout::Affinity::kDownstream);
    const auto nextLineCaret = editableText->getCaretRect();
    EXPECT_GT(nextLineCaret.top, afterTrailingSpace.top);
    EXPECT_NEAR(nextLineCaret.left, secondLine.left, 0.001f);
}

TEST_F(EditableTextTest, NbspRemainsVisibleWhileAsciiTrailingSpacesUseCaretGeometry) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true);
    const std::string text = "ab\xC2\xA0";
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(2, skia::textlayout::Affinity::kDownstream);
    const auto beforeNbsp = editableText->getCaretRect();
    editableText->setCursorUtf8(text.size(), skia::textlayout::Affinity::kDownstream);
    const auto afterNbsp = editableText->getCaretRect();
    EXPECT_GT(afterNbsp.left, beforeNbsp.left);
}

TEST_F(EditableTextTest, LineEndRangeProbePreservesEmojiAndRtlDirection) {
    const std::string family = "\xF0\x9F\x91\xA8\xE2\x80\x8D\xF0\x9F\x91\xA9\xE2\x80\x8D\xF0\x9F\x91\xA7";
    auto emojiEditableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, false);
    emojiEditableText->setText(("a" + family).c_str(), 1 + family.size());
    emojiEditableText->setCursorUtf8(1, skia::textlayout::Affinity::kDownstream);
    const auto beforeEmoji = emojiEditableText->getCaretRect();
    emojiEditableText->setCursorUtf8(1 + family.size(), skia::textlayout::Affinity::kDownstream);
    EXPECT_GT(emojiEditableText->getCaretRect().left, beforeEmoji.left);

    const std::string rtlText = "\xD7\x90\xD7\x91  ";
    auto rtlEditableText =
            MakeEditableText(::skia::textlayout::TextAlign::kRight, true, false, ::skia::textlayout::TextDirection::kRtl);
    rtlEditableText->setText(rtlText.c_str(), rtlText.size());
    rtlEditableText->setCursorUtf8(4, skia::textlayout::Affinity::kDownstream);
    const auto beforeSpaces = rtlEditableText->getCaretRect();
    rtlEditableText->setCursorUtf8(5, skia::textlayout::Affinity::kDownstream);
    const auto afterOneSpace = rtlEditableText->getCaretRect();
    rtlEditableText->setCursorUtf8(6, skia::textlayout::Affinity::kDownstream);
    const auto afterTwoSpaces = rtlEditableText->getCaretRect();
    EXPECT_LT(afterOneSpace.left, beforeSpaces.left);
    EXPECT_LT(afterTwoSpaces.left, afterOneSpace.left);
}

TEST_F(EditableTextTest, CompositionTrailingSpacesAdvanceAndStayHorizontallyVisible) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true);
    editableText->setViewport(96, 72);
    editableText->setSoftWrap(false);
    const std::string committed = "1234567890";
    editableText->setText(committed.c_str(), committed.size());
    editableText->setCursorUtf8(committed.size(), skia::textlayout::Affinity::kDownstream);
    const auto beforeComposition = editableText->getCaretRect();

    ASSERT_TRUE(editableText->setComposition("  ", 2));
    const auto duringComposition = editableText->getCaretRect();
    EXPECT_GT(duringComposition.left, beforeComposition.left);
    EXPECT_LE(duringComposition.right - editableText->getMetrics().scrollX, editableText->getMetrics().viewportWidth + 0.001f);

    ASSERT_TRUE(editableText->commitComposition(nullptr, 0));
    EXPECT_EQ(editableText->getText(), committed + "  ");
    EXPECT_EQ(editableText->getCursorUtf8(), committed.size() + 2U);
    const auto afterCommit = editableText->getCaretRect();
    EXPECT_NEAR(afterCommit.left, duringComposition.left, 0.001f);
    const auto metrics = editableText->getMetrics();
    EXPECT_GT(metrics.scrollX, 0.0f);
    EXPECT_LE(afterCommit.right - metrics.scrollX, metrics.viewportWidth + 0.001f);

    ASSERT_TRUE(editableText->hitTest(afterCommit.left - 1.0f, (afterCommit.top + afterCommit.bottom) * 0.5f));
    EXPECT_GE(editableText->getCursorUtf8(), committed.size() + 1U);
}

TEST_F(EditableTextTest, CaretWidthCanBeZeroForHiddenCaretGeometry) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, true);
    editableText->setViewport(320, 160);
    editableText->setText("ab", 2);
    editableText->setCursorUtf8(2, skia::textlayout::Affinity::kDownstream);

    editableText->setCaretWidth(0.0f);

    const auto caret = editableText->getCaretRect();
    EXPECT_FLOAT_EQ(caret.left, caret.right);
}

TEST_F(EditableTextTest, UpDownNavigationPreservesCaretXAcrossLines) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true);
    editableText->setViewport(320, 160);
    const std::string text = "aaaa\naaaa\naaaa";
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(2, skia::textlayout::Affinity::kDownstream);
    const auto firstCaret = editableText->getCaretRect();

    ASSERT_TRUE(editableText->moveDown());
    EXPECT_EQ(editableText->getCursorUtf8(), 7U);
    const auto secondCaret = editableText->getCaretRect();
    EXPECT_NEAR(secondCaret.left, firstCaret.left, 0.5f);
    EXPECT_GT(secondCaret.top, firstCaret.top);

    ASSERT_TRUE(editableText->moveDown());
    EXPECT_EQ(editableText->getCursorUtf8(), 12U);
    const auto thirdCaret = editableText->getCaretRect();
    EXPECT_NEAR(thirdCaret.left, firstCaret.left, 0.5f);
    EXPECT_GT(thirdCaret.top, secondCaret.top);

    ASSERT_TRUE(editableText->moveUp());
    EXPECT_EQ(editableText->getCursorUtf8(), 7U);
}

TEST_F(EditableTextTest, ShiftUpDownExtendsSelectionAcrossLines) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true);
    editableText->setViewport(320, 160);
    editableText->setText("aaaa\naaaa\naaaa", 14);
    editableText->setCursorUtf8(7, skia::textlayout::Affinity::kDownstream);

    ASSERT_TRUE(editableText->moveDown(true));
    auto selection = editableText->getSelection();
    ASSERT_TRUE(selection.hasSelection);
    EXPECT_EQ(selection.anchorUtf8, 7U);
    EXPECT_EQ(selection.focusUtf8, 12U);
    EXPECT_EQ(selection.startUtf8, 7U);
    EXPECT_EQ(selection.endUtf8, 12U);

    ASSERT_TRUE(editableText->moveUp(true));
    selection = editableText->getSelection();
    EXPECT_FALSE(selection.hasSelection);
    EXPECT_EQ(editableText->getCursorUtf8(), 7U);
}

TEST_F(EditableTextTest, HomeEndUseLineBoundariesAndDocumentModifierUsesDocumentBoundaries) {
    auto editableText = MakeEditableText();
    const std::string text = "aaaa\nbbbb\ncccc";
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(7, skia::textlayout::Affinity::kDownstream);

    ASSERT_TRUE(editableText->moveLineStart());
    EXPECT_EQ(editableText->getCursorUtf8(), 5U);

    ASSERT_TRUE(editableText->moveLineEnd());
    EXPECT_EQ(editableText->getCursorUtf8(), 9U);

    ASSERT_TRUE(editableText->moveDocumentStart());
    EXPECT_EQ(editableText->getCursorUtf8(), 0U);

    ASSERT_TRUE(editableText->moveDocumentEnd());
    EXPECT_EQ(editableText->getCursorUtf8(), text.size());
}

TEST_F(EditableTextTest, SelectAllReplacesFullText) {
    const std::string text = "ab\xE6\x97\xA5";
    auto editableText = MakeEditableText();
    editableText->setText(text.c_str(), text.size());

    ASSERT_TRUE(editableText->selectAll());
    auto selection = editableText->getSelection();
    ASSERT_TRUE(selection.hasSelection);
    EXPECT_EQ(selection.startUtf8, 0U);
    EXPECT_EQ(selection.endUtf8, text.size());

    editableText->insertText("x", 1);
    EXPECT_EQ(editableText->getText(), "x");
    EXPECT_EQ(editableText->getCursorUtf8(), 1U);
    EXPECT_FALSE(editableText->hasSelection());
}

TEST_F(EditableTextTest, ContinuousTypingUndoRedoUsesSingleGroup) {
    auto editableText = MakeEditableText();

    editableText->insertText("a", 1);
    editableText->insertText("b", 1);
    editableText->insertText("c", 1);

    EXPECT_EQ(editableText->getText(), "abc");
    ASSERT_TRUE(editableText->undo());
    EXPECT_EQ(editableText->getText(), "");
    EXPECT_EQ(editableText->getCursorUtf8(), 0U);

    ASSERT_TRUE(editableText->redo());
    EXPECT_EQ(editableText->getText(), "abc");
    EXPECT_EQ(editableText->getCursorUtf8(), 3U);
}

TEST_F(EditableTextTest, MovementBreaksTypingUndoGroup) {
    auto editableText = MakeEditableText();

    editableText->insertText("a", 1);
    editableText->insertText("b", 1);
    editableText->insertText("c", 1);
    ASSERT_TRUE(editableText->movePrevious());
    editableText->insertText("X", 1);

    EXPECT_EQ(editableText->getText(), "abXc");
    ASSERT_TRUE(editableText->undo());
    EXPECT_EQ(editableText->getText(), "abc");
    EXPECT_EQ(editableText->getCursorUtf8(), 2U);

    ASSERT_TRUE(editableText->undo());
    EXPECT_EQ(editableText->getText(), "");
}

TEST_F(EditableTextTest, SelectionReplacementUndoRestoresSelectionAndRedoRestoresCaret) {
    auto editableText = MakeEditableText();
    editableText->setText("abcd", 4);

    ASSERT_TRUE(editableText->setSelectionUtf8(1,
                                           3,
                                           skia::textlayout::Affinity::kDownstream,
                                           skia::textlayout::Affinity::kDownstream));
    editableText->insertText("X", 1);
    EXPECT_EQ(editableText->getText(), "aXd");
    EXPECT_FALSE(editableText->hasSelection());
    EXPECT_EQ(editableText->getCursorUtf8(), 2U);

    ASSERT_TRUE(editableText->undo());
    EXPECT_EQ(editableText->getText(), "abcd");
    auto selection = editableText->getSelection();
    ASSERT_TRUE(selection.hasSelection);
    EXPECT_EQ(selection.startUtf8, 1U);
    EXPECT_EQ(selection.endUtf8, 3U);
    EXPECT_EQ(editableText->getCursorUtf8(), 3U);

    ASSERT_TRUE(editableText->redo());
    EXPECT_EQ(editableText->getText(), "aXd");
    EXPECT_FALSE(editableText->hasSelection());
    EXPECT_EQ(editableText->getCursorUtf8(), 2U);
}

TEST_F(EditableTextTest, RepeatedBackspaceAndDeleteUndoRestoreDeletedRuns) {
    auto editableText = MakeEditableText();
    editableText->setText("abcd", 4);
    editableText->setCursorUtf8(4, skia::textlayout::Affinity::kDownstream);

    ASSERT_TRUE(editableText->deleteBackward());
    ASSERT_TRUE(editableText->deleteBackward());
    EXPECT_EQ(editableText->getText(), "ab");

    ASSERT_TRUE(editableText->undo());
    EXPECT_EQ(editableText->getText(), "abcd");
    EXPECT_EQ(editableText->getCursorUtf8(), 4U);

    editableText->breakUndoGroup();
    editableText->setCursorUtf8(0, skia::textlayout::Affinity::kDownstream);
    ASSERT_TRUE(editableText->deleteForward());
    ASSERT_TRUE(editableText->deleteForward());
    EXPECT_EQ(editableText->getText(), "cd");

    ASSERT_TRUE(editableText->undo());
    EXPECT_EQ(editableText->getText(), "abcd");
    EXPECT_EQ(editableText->getCursorUtf8(), 0U);
}

TEST_F(EditableTextTest, ImeCommitIsSingleUndoGroupAndPreeditIsNotHistory) {
    const std::string composition = "\xE4\xBD\xA0";
    auto editableText = MakeEditableText();

    ASSERT_TRUE(editableText->setComposition("n", 1));
    ASSERT_TRUE(editableText->setComposition("ni", 2));
    EXPECT_FALSE(editableText->undo());

    ASSERT_TRUE(editableText->commitComposition(composition.c_str(), composition.size()));
    EXPECT_EQ(editableText->getText(), composition);

    ASSERT_TRUE(editableText->undo());
    EXPECT_EQ(editableText->getText(), "");

    ASSERT_TRUE(editableText->redo());
    EXPECT_EQ(editableText->getText(), composition);
}

TEST_F(EditableTextTest, NewEditAfterUndoClearsRedoStack) {
    auto editableText = MakeEditableText();

    editableText->insertText("a", 1);
    editableText->breakUndoGroup();
    editableText->insertText("b", 1);
    EXPECT_EQ(editableText->getText(), "ab");

    ASSERT_TRUE(editableText->undo());
    EXPECT_EQ(editableText->getText(), "a");
    editableText->insertText("c", 1);
    EXPECT_EQ(editableText->getText(), "ac");
    EXPECT_FALSE(editableText->redo());
}

TEST_F(EditableTextTest, ProgrammaticSetTextClearsEditHistory) {
    auto editableText = MakeEditableText();

    editableText->insertText("abc", 3);
    ASSERT_TRUE(editableText->undo());
    ASSERT_TRUE(editableText->redo());

    editableText->setText("reset", 5);
    EXPECT_EQ(editableText->getText(), "reset");
    EXPECT_FALSE(editableText->undo());
    EXPECT_FALSE(editableText->redo());
}

TEST_F(EditableTextTest, UndoRedoPreservesRepresentativeUnicodeClusters) {
    const std::string text = "e\xCC\x81"
                             "\xF0\x9F\xA4\x94"
                             "\xF0\xB0\xBB\x9D"
                             "\xF0\x9F\xA7\x91\xE2\x80\x8D\xF0\x9F\xA7\x91\xE2\x80\x8D\xF0\x9F\xA7\x92";
    auto editableText = MakeEditableText();

    editableText->insertText(text.c_str(), text.size());
    EXPECT_EQ(editableText->getText(), text);

    ASSERT_TRUE(editableText->undo());
    EXPECT_EQ(editableText->getText(), "");

    ASSERT_TRUE(editableText->redo());
    EXPECT_EQ(editableText->getText(), text);
}

TEST_F(EditableTextTest, SelectedTextAbiReturnsClusterSafeUtf8Slice) {
    auto editableText = MakeEditableText();
    const std::string family = "\xF0\x9F\x91\xA8\xE2\x80\x8D\xF0\x9F\x91\xA9\xE2\x80\x8D\xF0\x9F\x91\xA7";
    const std::string text = "x" + family + "y";
    editableText->setText(text.c_str(), text.size());

    ASSERT_TRUE(editableText->setSelectionUtf8(1,
                                           1 + family.size(),
                                           skia::textlayout::Affinity::kDownstream,
                                           skia::textlayout::Affinity::kDownstream));

    milestro::game::model::BytesWrapper* selectedText = nullptr;
    ASSERT_EQ(MilestroSkiaTextlayoutEditableTextGetSelectedText(editableText.get(), selectedText), 0);
    ASSERT_NE(selectedText, nullptr);
    std::unique_ptr<milestro::game::model::BytesWrapper> selectedTextOwner(selectedText);
    EXPECT_EQ(std::string(reinterpret_cast<char*>(selectedTextOwner->GetPtr()), selectedTextOwner->GetSize()), family);

    ASSERT_TRUE(editableText->clearSelection());
    selectedText = nullptr;
    ASSERT_EQ(MilestroSkiaTextlayoutEditableTextGetSelectedText(editableText.get(), selectedText), 0);
    ASSERT_NE(selectedText, nullptr);
    selectedTextOwner.reset(selectedText);
    EXPECT_EQ(selectedTextOwner->GetSize(), 0U);
}

TEST_F(EditableTextTest, RightAlignedSelectionRectsUseParagraphGeometry) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kRight);
    editableText->setViewport(320, 64);

    const auto emptyCaret = editableText->getCaretRect();
    EXPECT_GT(emptyCaret.left, 300.0f);

    editableText->setText("abc", 3);

    ASSERT_TRUE(editableText->selectAll());
    const auto rects = editableText->getSelectionRects();
    ASSERT_FALSE(rects.empty());
    EXPECT_GT(rects.front().left, 1.0f);

    ASSERT_TRUE(editableText->hitTest(319, 18));
    EXPECT_GT(editableText->getCursorUtf8(), 0U);
}

TEST_F(EditableTextTest, SelectionRectsUseUniformLineHeightAcrossFontRuns) {
    auto editableText = MakeEditableText();
    const std::string text = "A\xF0\x9F\xA4\x94\xE6\x97\xA5"
                             "B";
    editableText->setText(text.c_str(), text.size());

    ASSERT_TRUE(editableText->selectAll());
    const auto caret = editableText->getCaretRect();
    const auto rects = editableText->getSelectionRects();
    ASSERT_GE(rects.size(), 2U);

    for (const auto& rect: rects) {
        EXPECT_NEAR(rect.top, caret.top, 0.001f);
        EXPECT_NEAR(rect.bottom, caret.bottom, 0.001f);
        EXPECT_GT(rect.right, rect.left);
    }
    ExpectNoSelectionRectOverlap(rects);
}

TEST_F(EditableTextTest, SelectionRectsPreservePerLineHeightAcrossLines) {
    auto editableText = MakeEditableText();
    editableText->setViewport(320, 160);
    const std::string text = "A\xF0\x9F\xA4\x94\nB\xE6\x97\xA5";
    editableText->setText(text.c_str(), text.size());

    ASSERT_TRUE(editableText->selectAll());
    const auto rects = editableText->getSelectionRects();
    ASSERT_GE(rects.size(), 2U);

    milestro_text::EditableTextLineMetrics firstLine;
    milestro_text::EditableTextLineMetrics secondLine;
    ASSERT_TRUE(editableText->getLineMetrics(0, firstLine));
    ASSERT_TRUE(editableText->getLineMetrics(1, secondLine));
    const auto firstLineTop = firstLine.baseline - firstLine.ascent;
    const auto firstLineBottom = firstLine.baseline + firstLine.descent;
    const auto secondLineTop = secondLine.baseline - secondLine.ascent;
    const auto secondLineBottom = secondLine.baseline + secondLine.descent;
    const auto firstTop = rects.front().top;
    const auto firstBottom = rects.front().bottom;
    const auto lastTop = rects.back().top;
    const auto lastBottom = rects.back().bottom;
    EXPECT_NEAR(firstTop, firstLineTop, 0.001f);
    EXPECT_NEAR(firstBottom, firstLineBottom, 0.001f);
    EXPECT_GE(lastTop, secondLineTop - 0.001f);
    EXPECT_NEAR(lastBottom, secondLineBottom, 0.001f);
    EXPECT_LE(lastBottom - lastTop, secondLine.ascent + secondLine.descent + 0.001f);
    EXPECT_GT(lastBottom - lastTop, 0.0f);
    EXPECT_GT(lastTop, firstTop);
    ExpectNoSelectionRectOverlap(rects);
}

TEST_F(EditableTextTest, SelectionRectsDoNotOverlapForWrappedMixedParagraph) {
    const std::string text = "大型语言模型（英语：large language model，LLM），也称大语言模型，简称大模型，"
                             "是一种基于人工神经网络的语言模型。其名称中的“大型”指模型具有庞大的参数量"
                             "（通常23在数十亿至数万亿级别，如GPT-3含1750亿参数）以及巨大的训练数据规模。"
                             "大语言模型通常采用自监督机器学习方法，从而能够基于海量无标注的文本进行训练。"
                             "大语言模型专为自然语言处理任务而设计，尤其适用于语言生成。[1][2]其中包含"
                             "Gemini和GPT-4o在内的部分多模态大模型能够同时处理文字、图片、音频和视频等"
                             "不同输入形式。规模最大、功能最强大的LLM基本采用生成式预训练 Transformer (GPT) "
                             "模型，它们为ChatGPT、Gemini、Perplexity和Claude等聊天机器人提供了核心功能。";
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, false, true);
    editableText->setViewport(1680, 480);
    editableText->setSoftWrap(true);
    editableText->setText(text.c_str(), text.size());

    ASSERT_TRUE(editableText->selectAll());
    const auto rects = editableText->getSelectionRects();
    ASSERT_GT(rects.size(), 1U);
    ExpectNoSelectionRectOverlap(rects);
}

TEST_F(EditableTextTest, SelectionRectsDoNotOverlapForNoWrapMixedParagraph) {
    const std::string text = "大型语言模型（英语：large language model，LLM），也称大语言模型，简称大模型，"
                             "是一种基于人工神经网络的语言模型。\n其名称中的“大型”指模型具有庞大的参数量"
                             "（通常23在数十亿至数万亿级别，如GPT-3含1750亿参数）以及巨大的训练数据规模。";
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, false, true);
    editableText->setViewport(1680, 240);
    editableText->setSoftWrap(false);
    editableText->setText(text.c_str(), text.size());

    ASSERT_TRUE(editableText->selectAll());
    const auto rects = editableText->getSelectionRects();
    ASSERT_GT(rects.size(), 1U);
    ExpectNoSelectionRectOverlap(rects);
}

TEST_F(EditableTextTest, SingleLineGeometryUsesStableBaselineInViewport) {
    auto editableText = MakeEditableText();
    editableText->setViewport(320, 96);
    editableText->setAutoMargin(false, true, false, true);
    editableText->setText("abc", 3);

    const auto metrics = editableText->getMetrics();
    const auto caret = editableText->getCaretRect();
    milestro_text::EditableTextLineMetrics lineMetrics;
    ASSERT_TRUE(editableText->getLineMetrics(0, lineMetrics));
    const auto baseline = caret.top + lineMetrics.ascent;
    ASSERT_GT(metrics.viewportHeight, metrics.height);
    EXPECT_GT(caret.top, 0.0f);
    EXPECT_LT(caret.bottom, metrics.viewportHeight);

    const std::string mixedText = "A\xF0\x9F\xA4\x94\xE6\x97\xA5"
                                  "B";
    editableText->setText(mixedText.c_str(), mixedText.size());
    const auto mixedCaret = editableText->getCaretRect();
    milestro_text::EditableTextLineMetrics mixedLineMetrics;
    ASSERT_TRUE(editableText->getLineMetrics(0, mixedLineMetrics));
    EXPECT_NEAR(mixedCaret.top + mixedLineMetrics.ascent, baseline, 0.001f);

    ASSERT_TRUE(editableText->selectAll());
    const auto rects = editableText->getSelectionRects();
    ASSERT_FALSE(rects.empty());
    for (const auto& rect: rects) {
        EXPECT_NEAR(rect.top, mixedCaret.top, 0.001f);
        EXPECT_NEAR(rect.bottom, mixedCaret.bottom, 0.001f);
    }

    EXPECT_TRUE(editableText->hitTest(1.0f, (mixedCaret.top + mixedCaret.bottom) * 0.5f));
}

TEST_F(EditableTextTest, CaretWidthChangeInvalidatesAutoMarginSelectionAndCaretCache) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, false);
    editableText->setViewport(320, 64);
    editableText->setSoftWrap(false);
    editableText->setAutoMargin(true, false, true, false);
    editableText->setCaretWidth(2.0f);
    editableText->setText("abc", 3);

    ASSERT_TRUE(editableText->selectAll());
    const auto caretBefore = editableText->getCaretRect();
    const auto rectsBefore = editableText->getSelectionRects();
    ASSERT_FALSE(rectsBefore.empty());

    editableText->setCaretWidth(26.0f);
    const auto caretAfter = editableText->getCaretRect();
    const auto rectsAfter = editableText->getSelectionRects();
    ASSERT_EQ(rectsAfter.size(), rectsBefore.size());

    // Wider caret increases visualContentWidth, reducing centered auto-margin visualOffsetX.
    EXPECT_LT(caretAfter.left, caretBefore.left - 5.0f);
    EXPECT_NEAR(caretAfter.right - caretAfter.left, 26.0f, 0.001f);
    EXPECT_NEAR(rectsAfter.front().left - rectsBefore.front().left, caretAfter.left - caretBefore.left, 0.001f);
}

TEST_F(EditableTextTest, ViewportHeightChangeUpdatesVerticalAutoMarginGeometryWithoutBreakingLayout) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, false);
    editableText->setViewport(320, 64);
    editableText->setSoftWrap(false);
    editableText->setAutoMargin(false, true, false, true);
    editableText->setText("hello", 5);
    ASSERT_TRUE(editableText->selectAll());

    const auto caret64 = editableText->getCaretRect();
    const auto rects64 = editableText->getSelectionRects();
    ASSERT_FALSE(rects64.empty());

    editableText->setViewport(320, 144);
    const auto caret144 = editableText->getCaretRect();
    const auto rects144 = editableText->getSelectionRects();
    ASSERT_EQ(rects144.size(), rects64.size());
    EXPECT_EQ(editableText->getLineCount(), 1U);
    EXPECT_FLOAT_EQ(caret144.left, caret64.left);
    EXPECT_GT(caret144.top, caret64.top + 30.0f);
    EXPECT_NEAR(rects144.front().top - rects64.front().top, caret144.top - caret64.top, 0.001f);
}

TEST_F(EditableTextTest, FocusAndEllipsisTogglesInvalidatePaintSnapshotWithoutStaleLayout) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, true, false);
    editableText->setViewport(120, 64);
    editableText->setSoftWrap(false);
    editableText->setTextOverflow(milestro_text::TextOverflow::Ellipsis);
    const std::string text = "abcdefghijklmnopqrstuvwxyz0123456789";
    editableText->setText(text.c_str(), text.size());
    ASSERT_TRUE(editableText->selectAll());

    editableText->setFocused(false);
    const auto defaultEllipsisImage = PaintSnapshot(*editableText, 120, 64, 120.0f, 64.0f);
    EXPECT_GT(CountInkPixels(defaultEllipsisImage), 0U);

    editableText->setEllipsis(">>>", 3);
    const auto customEllipsisImage = PaintSnapshot(*editableText, 120, 64, 120.0f, 64.0f);
    EXPECT_FALSE(ImagesEqual(defaultEllipsisImage, customEllipsisImage));

    editableText->setFocused(true);
    const auto focusedImage = PaintSnapshot(*editableText, 120, 64, 120.0f, 64.0f);
    EXPECT_FALSE(ImagesEqual(customEllipsisImage, focusedImage));
    EXPECT_FALSE(editableText->getSelectionRects().empty());
}

TEST_F(EditableTextTest, LongMultiLineSelectionAndClippedPaintPreserveExactGeometry) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, false, true);
    editableText->setViewport(320, 120);
    editableText->setSoftWrap(true);

    std::string text;
    for (int i = 0; i < 80; ++i) {
        text += "Line " + std::to_string(i) +
                ": A\xF0\x9F\xA4\x94\xE6\x97\xA5"
                "B mixed fallback text for scrolling.\n";
    }
    editableText->setText(text.c_str(), text.size());
    ASSERT_GT(editableText->getLineCount(), 80U);

    // Trailing newline at end of long document places caret on a new line below the last content line.
    editableText->setCursorUtf8(text.size() - 1, ::skia::textlayout::Affinity::kUpstream);
    const auto caretBeforeFinalNewline = editableText->getCaretRect();
    editableText->setCursorUtf8(text.size(), ::skia::textlayout::Affinity::kDownstream);
    const auto trailingCaret = editableText->getCaretRect();
    EXPECT_GT(trailingCaret.top, caretBeforeFinalNewline.top + 1.0f);
    EXPECT_NEAR(trailingCaret.left, 0.0f, 0.001f);

    ASSERT_TRUE(editableText->selectAll());
    const auto rects = editableText->getSelectionRects();
    ASSERT_GT(rects.size(), 80U);
    ExpectNoSelectionRectOverlap(rects);

    // Scroll to middle of document and verify snapshot paint matches direct EditableText::paint pixel-for-pixel.
    editableText->setCursorUtf8(0, ::skia::textlayout::Affinity::kDownstream);
    ASSERT_TRUE(editableText->setSelectionUtf8(0,
                                           text.size(),
                                           ::skia::textlayout::Affinity::kDownstream,
                                           ::skia::textlayout::Affinity::kDownstream));
    editableText->scrollByY(-100000.0f);
    ASSERT_TRUE(editableText->scrollByY(600.0f));

    const auto snapshotImage = PaintSnapshot(*editableText, 320, 120, 320.0f, 120.0f);
    PaintedEditableText directImage{
            320,
            120,
            std::vector<uint8_t>(320U * 120U * 4U, 0),
    };
    milestro::skia::Canvas directCanvas(320, 120, directImage.pixels.data());
    editableText->paint(directCanvas.unwrap(), 0.0f, 0.0f, 320.0f, 120.0f);

    EXPECT_GT(CountInkPixels(snapshotImage), 0U);
    EXPECT_TRUE(ImagesEqual(snapshotImage, directImage));
}

TEST_F(EditableTextTest, MaskedMultilineCursorAndCompositionInvalidationStayConsistent) {
    auto editableText = MakeEditableText(::skia::textlayout::TextAlign::kLeft, false, true);
    editableText->setViewport(320, 120);
    editableText->setMaskInput(true);
    editableText->setMaskChar("\xE2\x97\x8F", 3); // "●"

    const std::string text = "A\xF0\x9F\xA4\x94\xE6\x97\xA5\nBC\xE6\xB5\x8B";
    editableText->setText(text.c_str(), text.size());
    ASSERT_EQ(editableText->getLineCount(), 2U);

    editableText->setCursorUtf8(0, ::skia::textlayout::Affinity::kDownstream);
    const auto caretStart = editableText->getCaretRect();
    ASSERT_TRUE(editableText->moveNext(false));
    const auto caretCluster1 = editableText->getCaretRect();
    EXPECT_GT(caretCluster1.left, caretStart.left);

    ASSERT_TRUE(editableText->moveDown(false));
    const auto caretLine2 = editableText->getCaretRect();
    EXPECT_GT(caretLine2.top, caretStart.top);

    ASSERT_TRUE(editableText->setComposition("\xE6\x8B\xBC\xE9\x9F\xB3", 6));
    const auto compRect = editableText->getCompositionRect();
    const auto caretDuringComp = editableText->getCaretRect();
    EXPECT_GT(compRect.right, compRect.left);
    EXPECT_GE(caretDuringComp.left, compRect.right - 1.0f);
    EXPECT_TRUE(editableText->getSelectionRects().empty());

    ASSERT_TRUE(editableText->clearComposition());
    const auto caretAfterClear = editableText->getCaretRect();
    EXPECT_NEAR(caretAfterClear.left, caretLine2.left, 0.001f);
    EXPECT_NEAR(caretAfterClear.top, caretLine2.top, 0.001f);
}

TEST_F(EditableTextTest, WordNavigationSkipsWhitespaceAndStopsAtPunctuation) {
    const std::string text = "foo bar,  baz";
    auto editableText = MakeEditableText();
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(0, skia::textlayout::Affinity::kDownstream);

    ASSERT_TRUE(editableText->moveNextWord());
    EXPECT_EQ(editableText->getCursorUtf8(), 4U);  // start of "bar"
    ASSERT_TRUE(editableText->moveNextWord());
    EXPECT_EQ(editableText->getCursorUtf8(), 7U);  // ","
    ASSERT_TRUE(editableText->moveNextWord());
    EXPECT_EQ(editableText->getCursorUtf8(), 10U);  // start of "baz"
    ASSERT_TRUE(editableText->moveNextWord());
    EXPECT_EQ(editableText->getCursorUtf8(), text.size());
    EXPECT_FALSE(editableText->moveNextWord());

    ASSERT_TRUE(editableText->movePreviousWord());
    EXPECT_EQ(editableText->getCursorUtf8(), 10U);
    ASSERT_TRUE(editableText->movePreviousWord());
    EXPECT_EQ(editableText->getCursorUtf8(), 7U);
    ASSERT_TRUE(editableText->movePreviousWord());
    EXPECT_EQ(editableText->getCursorUtf8(), 4U);
    ASSERT_TRUE(editableText->movePreviousWord());
    EXPECT_EQ(editableText->getCursorUtf8(), 0U);
    EXPECT_FALSE(editableText->movePreviousWord());

    // macOS style: stop at the end of the word.
    editableText->setCursorUtf8(0, skia::textlayout::Affinity::kDownstream);
    ASSERT_TRUE(editableText->moveNextWord(false, true));
    EXPECT_EQ(editableText->getCursorUtf8(), 3U);
    ASSERT_TRUE(editableText->moveNextWord(false, true));
    EXPECT_EQ(editableText->getCursorUtf8(), 7U);
}

TEST_F(EditableTextTest, WordNavigationExtendsSelectionAndTreatsCjkRunsAsWords) {
    const std::string text = "ab cd";
    auto editableText = MakeEditableText();
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(0, skia::textlayout::Affinity::kDownstream);
    ASSERT_TRUE(editableText->moveNextWord(true));
    ASSERT_TRUE(editableText->moveNextWord(true));
    const auto selection = editableText->getSelection();
    EXPECT_TRUE(selection.hasSelection);
    EXPECT_EQ(selection.startUtf8, 0U);
    EXPECT_EQ(selection.endUtf8, text.size());

    const std::string cjk = "\xE6\x97\xA5\xE6\x9C\xAC\xE8\xAA\x9E abc";
    editableText->setText(cjk.c_str(), cjk.size());
    editableText->setCursorUtf8(cjk.size(), skia::textlayout::Affinity::kDownstream);
    ASSERT_TRUE(editableText->movePreviousWord());
    EXPECT_EQ(editableText->getCursorUtf8(), cjk.find("abc"));
    ASSERT_TRUE(editableText->movePreviousWord());
    EXPECT_EQ(editableText->getCursorUtf8(), 0U);
}

TEST_F(EditableTextTest, DeleteWordBackwardAndForwardRemoveWholeWordsAndUndoAsUnit) {
    const std::string text = "foo bar baz";
    auto editableText = MakeEditableText();
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(text.size(), skia::textlayout::Affinity::kDownstream);

    ASSERT_TRUE(editableText->deleteWordBackward());
    EXPECT_EQ(editableText->getText(), "foo bar ");
    EXPECT_EQ(editableText->getCursorUtf8(), 8U);
    ASSERT_TRUE(editableText->deleteWordBackward());
    EXPECT_EQ(editableText->getText(), "foo ");
    ASSERT_TRUE(editableText->undo());
    EXPECT_EQ(editableText->getText(), "foo bar ");

    editableText->setCursorUtf8(4, skia::textlayout::Affinity::kDownstream);
    ASSERT_TRUE(editableText->deleteWordForward());
    EXPECT_EQ(editableText->getText(), "foo ");
    EXPECT_EQ(editableText->getCursorUtf8(), 4U);
    EXPECT_FALSE(editableText->deleteWordForward());

    editableText->setCursorUtf8(0, skia::textlayout::Affinity::kDownstream);
    EXPECT_FALSE(editableText->deleteWordBackward());

    // With a selection the selection is deleted instead of a word.
    editableText->setSelectionUtf8(0, 2, skia::textlayout::Affinity::kDownstream, skia::textlayout::Affinity::kDownstream);
    ASSERT_TRUE(editableText->deleteWordBackward());
    EXPECT_EQ(editableText->getText(), "o ");
}

TEST_F(EditableTextTest, SelectWordAtAndParagraphAtUseHitPoint) {
    const std::string text = "hello world\nsecond line here";
    auto editableText = MakeEditableText(skia::textlayout::TextAlign::kLeft, false, true);
    editableText->setViewport(1000, 200);
    editableText->setText(text.c_str(), text.size());

    ASSERT_TRUE(editableText->selectWordAt(2, 18));
    auto selection = editableText->getSelection();
    EXPECT_TRUE(selection.hasSelection);
    EXPECT_EQ(text.substr(selection.startUtf8, selection.endUtf8 - selection.startUtf8), "hello");

    ASSERT_TRUE(editableText->selectParagraphAt(2, 18));
    selection = editableText->getSelection();
    EXPECT_EQ(text.substr(selection.startUtf8, selection.endUtf8 - selection.startUtf8), "hello world");

    const auto secondLine = editableText->getCaretRect();
    (void) secondLine;
    editableText->setCursorUtf8(text.size(), skia::textlayout::Affinity::kDownstream);
    const auto caret = editableText->getCaretRect();
    ASSERT_TRUE(editableText->selectParagraphAt(2, (caret.top + caret.bottom) / 2 - editableText->getMetrics().scrollY));
    selection = editableText->getSelection();
    EXPECT_EQ(text.substr(selection.startUtf8, selection.endUtf8 - selection.startUtf8), "second line here");
}

TEST_F(EditableTextTest, PageUpAndPageDownMoveByViewportAndClampToDocument) {
    std::string text;
    for (int i = 0; i < 30; ++i) {
        text += "line" + std::to_string(i) + (i == 29 ? "" : "\n");
    }
    auto editableText = MakeEditableText(skia::textlayout::TextAlign::kLeft, false, true);
    editableText->setViewport(400, 120);
    editableText->setText(text.c_str(), text.size());
    editableText->setCursorUtf8(0, skia::textlayout::Affinity::kDownstream);

    ASSERT_TRUE(editableText->movePageDown());
    const auto afterFirstPage = editableText->getCursorUtf8();
    EXPECT_GE(afterFirstPage, 6U);
    ASSERT_TRUE(editableText->movePageDown());
    EXPECT_GT(editableText->getCursorUtf8(), afterFirstPage);
    ASSERT_TRUE(editableText->movePageUp(true));
    EXPECT_TRUE(editableText->hasSelection());

    editableText->setCursorUtf8(0, skia::textlayout::Affinity::kDownstream);
    for (int i = 0; i < 60; ++i) {
        editableText->movePageDown();
    }
    EXPECT_EQ(editableText->getCursorUtf8(), text.size());
    for (int i = 0; i < 60; ++i) {
        editableText->movePageUp();
    }
    EXPECT_EQ(editableText->getCursorUtf8(), 0U);
}

TEST_F(EditableTextTest, ParagraphDirectionAutoResolvesFromFirstStrongCharacter) {
    const std::string arabic = "\xD9\x85\xD8\xB1\xD8\xAD\xD8\xA8\xD8\xA7";
    const std::string latin = "abc";
    auto editableText = MakeEditableText(skia::textlayout::TextAlign::kStart, false, true);
    editableText->setViewport(300, 80);

    editableText->setParagraphDirection(0);
    editableText->setText(latin.c_str(), latin.size());
    editableText->setCursorUtf8(0, skia::textlayout::Affinity::kDownstream);
    EXPECT_LT(editableText->getCaretRect().left, 20.0f);

    editableText->setParagraphDirection(1);
    EXPECT_EQ(editableText->getParagraphDirection(), 1);
    editableText->setCursorUtf8(0, skia::textlayout::Affinity::kDownstream);
    EXPECT_GT(editableText->getCaretRect().left, 50.0f);

    editableText->setParagraphDirection(2);
    editableText->setCursorUtf8(0, skia::textlayout::Affinity::kDownstream);
    EXPECT_LT(editableText->getCaretRect().left, 20.0f);

    editableText->setParagraphDirection(0);
    editableText->setText(arabic.c_str(), arabic.size());
    editableText->setCursorUtf8(0, skia::textlayout::Affinity::kDownstream);
    const auto ltrCaret = editableText->getCaretRect();
    editableText->setParagraphDirection(2);
    editableText->setCursorUtf8(0, skia::textlayout::Affinity::kDownstream);
    EXPECT_GT(editableText->getCaretRect().left, ltrCaret.left + 20.0f);
}