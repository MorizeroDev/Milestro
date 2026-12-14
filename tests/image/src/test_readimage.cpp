#include "Milestro/game/milestro_game_interface.h"
#include "Milestro/io/milestro_io.h"
#include "Milestro/skia/textlayout/ParagraphBuilder.h"
#include "Milestro/util/milestro_encoding.h"
#include "Milestro/util/milestro_time.h"
#include <algorithm>
#include <filesystem>
#include <gtest/gtest.h>
#include <iostream>
#include <string>
#include <vector>

namespace fs = std::filesystem;

class ReadFontTest : public ::testing::Test {
protected:
    void SetUp() override {
        imageDir = fs::current_path() / "data" / "image";
    }

    void TearDown() override {
    }

    void TestDrawSimpleImage(std::string name) {
        milestro::skia::Image *img;
#if defined(WIN32) || defined(_WIN32) || defined(__WIN32__) || defined(__NT__)
        auto data = milestro::io::readFile(milestro::util::encoding::WStringToString((imageDir / name).wstring()));
#else
        auto data = milestro::io::readFile(imageDir / name);
#endif
        EXPECT_GE(MilestroSkiaImageCreate(img, data.data(), data.size()), 0);
        data.clear();

        EXPECT_GE(MilestroSkiaImageSetColorType(img, 4 /* kRGBA_8888_SkColorType */), 0);

        int width;
        EXPECT_GE(MilestroSkiaImageGetWidth(img, width), 0);
        int height;
        EXPECT_GE(MilestroSkiaImageGetHeight(img, height), 0);

        milestro::skia::Canvas canvas(width, height, nullptr);
        EXPECT_GE(MilestroSkiaCanvasDrawImageSimple(&canvas, img, 0, 0), 0);
#ifdef MILESTRO_USE_CLI
        canvas.SaveToPng((name + ".simple.png").c_str());
#endif
        EXPECT_GE(MilestroSkiaImageDestroy(img), 0);
    }

    void TestDrawImage(std::string name) {
        milestro::skia::Image *img;
#if defined(WIN32) || defined(_WIN32) || defined(__WIN32__) || defined(__NT__)
        auto data = milestro::io::readFile(milestro::util::encoding::WStringToString((imageDir / name).wstring()));
#else
        auto data = milestro::io::readFile(imageDir / name);
#endif
        EXPECT_GE(MilestroSkiaImageCreate(img, data.data(), data.size()), 0);
        data.clear();

        EXPECT_GE(MilestroSkiaImageSetColorType(img, 4 /* kRGBA_8888_SkColorType */), 0);

        int width;
        EXPECT_GE(MilestroSkiaImageGetWidth(img, width), 0);
        int height;
        EXPECT_GE(MilestroSkiaImageGetHeight(img, height), 0);

        milestro::skia::Canvas canvas(width / 2, height / 2, nullptr);
        EXPECT_GE(MilestroSkiaCanvasDrawImage(&canvas, img, 0, 0, width, height, 0, 0, width / 2, height / 2), 0);
#ifdef MILESTRO_USE_CLI
        canvas.SaveToPng((name + ".full.png").c_str());
#endif

        EXPECT_GE(MilestroSkiaImageDestroy(img), 0);
    }


    void TestDrawSimpleImageYFlipped(std::string name) {
        milestro::skia::Image *img;
#if defined(WIN32) || defined(_WIN32) || defined(__WIN32__) || defined(__NT__)
        auto data = milestro::io::readFile(milestro::util::encoding::WStringToString((imageDir / name).wstring()));
#else
        auto data = milestro::io::readFile(imageDir / name);
#endif
        EXPECT_GE(MilestroSkiaImageCreate(img, data.data(), data.size()), 0);
        data.clear();

        EXPECT_GE(MilestroSkiaImageSetColorType(img, 4 /* kRGBA_8888_SkColorType */), 0);

        int width;
        EXPECT_GE(MilestroSkiaImageGetWidth(img, width), 0);
        int height;
        EXPECT_GE(MilestroSkiaImageGetHeight(img, height), 0);

        std::vector<uint8_t> pixels(width * height * 4);
        milestro::skia::Canvas canvas(width, height, pixels.data(), false, true);
        EXPECT_GE(MilestroSkiaCanvasDrawImageSimple(&canvas, img, 0, 0), 0);
#ifdef MILESTRO_USE_CLI
        canvas.SaveToPng((name + ".simple.yflipped.png").c_str());
#endif
        EXPECT_GE(MilestroSkiaImageDestroy(img), 0);
    }

    void TestRenderSvg(std::string name) {
#if defined(WIN32) || defined(_WIN32) || defined(__WIN32__) || defined(__NT__)
        auto data = milestro::io::readFile(milestro::util::encoding::WStringToString((imageDir / name).wstring()));
#else
        auto data = milestro::io::readFile(imageDir / name);
#endif
        milestro::skia::Svg *svg;
        EXPECT_GE(MilestroSkiaSvgCreate(svg, data.data(), data.size()), 0);
        data.clear();

        int width = 1024;
        int height = 1024;
        std::vector<uint8_t> pixels(width * height * 4);
        milestro::skia::Canvas canvas(width, height, pixels.data(), false, true);
        EXPECT_GE(MilestroSkiaSvgRender(svg, &canvas), 0);
#ifdef MILESTRO_USE_CLI
        canvas.SaveToPng((name + ".svg.png").c_str());
#endif
        EXPECT_GE(MilestroSkiaSvgDestroy(svg), 0);
    }

    fs::path imageDir;
};

TEST_F(ReadFontTest, DrawSimpleImage) {
    TestDrawSimpleImage("a_reincarnation_of_a_scattering_spring.jpg");
    TestDrawSimpleImage("bg_day_character.png");
#if defined(MILESTRO_ENABLE_AVIF)
    TestDrawSimpleImage("test-large.avif");
    TestDrawSimpleImage("test-small.avif");
#endif
}

TEST_F(ReadFontTest, DrawImage) {
    TestDrawImage("a_reincarnation_of_a_scattering_spring.jpg");
    TestDrawImage("bg_day_character.png");
#if defined(MILESTRO_ENABLE_AVIF)
    TestDrawImage("test-large.avif");
    TestDrawImage("test-small.avif");
#endif
}

TEST_F(ReadFontTest, DrawSimpleImageYFlipped) {
    TestDrawSimpleImageYFlipped("a_reincarnation_of_a_scattering_spring.jpg");
    TestDrawSimpleImageYFlipped("bg_day_character.png");
#if defined(MILESTRO_ENABLE_AVIF)
    TestDrawSimpleImageYFlipped("test-large.avif");
    TestDrawSimpleImageYFlipped("test-small.avif");
#endif
}

TEST_F(ReadFontTest, SpeedCompareTest) {
    milestro::util::time::StopWatch([&]() {
        TestDrawSimpleImage("a_reincarnation_of_a_scattering_spring.jpg");
        TestDrawSimpleImage("bg_day_character.png");
#if defined(MILESTRO_ENABLE_AVIF)
        TestDrawSimpleImage("test-large.avif");
        TestDrawSimpleImage("test-small.avif");
#endif
    }, "normal");
    milestro::util::time::StopWatch([&]() {
        TestDrawSimpleImageYFlipped("a_reincarnation_of_a_scattering_spring.jpg");
        TestDrawSimpleImageYFlipped("bg_day_character.png");
#if defined(MILESTRO_ENABLE_AVIF)
        TestDrawSimpleImageYFlipped("test-large.avif");
        TestDrawSimpleImageYFlipped("test-small.avif");
#endif
    }, "yflipped");
}

#if defined(MILESTRO_ENABLE_AVIF)
TEST_F(ReadFontTest, AvifDecodeReadRgbaAndRejectCorrupt) {
    for (const char* name : {"test-large.avif", "test-small.avif"}) {
#if defined(WIN32) || defined(_WIN32) || defined(__WIN32__) || defined(__NT__)
        auto data = milestro::io::readFile(milestro::util::encoding::WStringToString((imageDir / name).wstring()));
#else
        auto data = milestro::io::readFile(imageDir / name);
#endif
        ASSERT_FALSE(data.empty());
        milestro::skia::Image* image = nullptr;
        ASSERT_GE(MilestroSkiaImageCreate(image, data.data(), data.size()), 0);
        ASSERT_NE(image, nullptr);

        int32_t width = 0;
        int32_t height = 0;
        ASSERT_GE(MilestroSkiaImageGetWidth(image, width), 0);
        ASSERT_GE(MilestroSkiaImageGetHeight(image, height), 0);
        ASSERT_GT(width, 0);
        ASSERT_GT(height, 0);

        std::vector<uint8_t> rgba(static_cast<size_t>(width) * static_cast<size_t>(height) * 4, 0);
        EXPECT_GE(MilestroSkiaImageReadRgba(image, rgba.data(), rgba.size()), 0);

        bool hasNonZeroPixel = false;
        for (uint8_t byte : rgba) {
            if (byte != 0) {
                hasNonZeroPixel = true;
                break;
            }
        }
        EXPECT_TRUE(hasNonZeroPixel);
        EXPECT_GE(MilestroSkiaImageDestroy(image), 0);

        // Truncated AVIF header/payload must fail cleanly without crashing.
        std::vector<uint8_t> truncated(data.begin(), data.begin() + std::min<size_t>(data.size(), 24));
        milestro::skia::Image* badImage = nullptr;
        EXPECT_LT(MilestroSkiaImageCreate(badImage, truncated.data(), truncated.size()), 0);
        EXPECT_GE(MilestroSkiaImageDestroy(badImage), 0);
    }
}
#else
TEST_F(ReadFontTest, AvifDecodeIsUnsupported) {
    for (const char* name : {"test-large.avif", "test-small.avif"}) {
#if defined(WIN32) || defined(_WIN32) || defined(__WIN32__) || defined(__NT__)
        auto data = milestro::io::readFile(milestro::util::encoding::WStringToString((imageDir / name).wstring()));
#else
        auto data = milestro::io::readFile(imageDir / name);
#endif
        ASSERT_FALSE(data.empty());
        milestro::skia::Image* image = nullptr;
        EXPECT_LT(MilestroSkiaImageCreate(image, data.data(), data.size()), 0);
        EXPECT_GE(MilestroSkiaImageDestroy(image), 0);
    }
}
#endif

TEST_F(ReadFontTest, RenderSvg) {
    TestRenderSvg("RectSvg.svg");
}

int main(int argc, char **argv) {
    std::cout << "Milestro Test - Read Image" << std::endl;

    testing::InitGoogleTest(&argc, argv);
    return RUN_ALL_TESTS();
}
