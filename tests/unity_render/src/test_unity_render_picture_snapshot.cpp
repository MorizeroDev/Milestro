#include "Milestro/game/milestro_game_retcode.h"
#include "Milestro/skia/FontRegistry.h"
#include "Milestro/skia/MilestroRegisteredFontMgr.h"
#include "Milestro/skia/PictureDrawSnapshot.h"
#include "Milestro/skia/textlayout/FontCollection.h"
#include "Milestro/skia/textlayout/Paragraph.h"
#include "Milestro/skia/textlayout/ParagraphBuilder.h"
#include "Milestro/skia/textlayout/ParagraphStyle.h"
#include "Milestro/skia/textlayout/TextStyle.h"
#include "Milestro/skia/unicode/Unicode.h"
#include "unity_render/MilestroUnityRenderSubmission.h"
#include "unity_render/MilestroUnityRenderSubmissionDraw.h"
#include <Milestro/game/milestro_game_interface.h>

#include "include/core/SkBitmap.h"
#include "include/core/SkCanvas.h"
#include "include/core/SkColor.h"
#include "include/core/SkSurface.h"
#include <gtest/gtest.h>

#include <atomic>
#include <cstdint>
#include <cstring>
#include <fstream>
#include <memory>
#include <string>
#include <thread>
#include <vector>

namespace {

namespace milestro_text = ::milestro::skia::textlayout;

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
    void operator()(milestro_text::Paragraph* paragraph) const {
        if (paragraph != nullptr) {
            paragraph->release();
        }
    }
};

using OwnedParagraph = std::unique_ptr<milestro_text::Paragraph, ParagraphReleaseDeleter>;

bool BitmapsEqual(const SkBitmap& lhs, const SkBitmap& rhs) {
    if (lhs.width() != rhs.width() || lhs.height() != rhs.height() ||
        lhs.computeByteSize() != rhs.computeByteSize()) {
        return false;
    }
    return std::memcmp(lhs.getPixels(), rhs.getPixels(), lhs.computeByteSize()) == 0;
}

size_t CountNonTransparentPixels(const SkBitmap& bitmap) {
    size_t count = 0;
    for (int y = 0; y < bitmap.height(); ++y) {
        for (int x = 0; x < bitmap.width(); ++x) {
            if (SkColorGetA(bitmap.getColor(x, y)) != 0) {
                ++count;
            }
        }
    }
    return count;
}

class UnityRenderPictureSnapshotTest : public ::testing::Test {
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
        milestro_text::GetFontCollection()->setFontFallbackEnabled(true);
    }

    OwnedParagraph BuildParagraph(const std::string& text, float layoutWidth, SkColor color = SK_ColorWHITE) {
        milestro_text::ParagraphStyle paragraphStyle;
        milestro_text::TextStyle textStyle;
        textStyle.setFontFamilies({SkString("Source Han Sans VF"), SkString("Liberation Sans")});
        textStyle.setFontSize(26.0f);
        textStyle.setColor(color);
        paragraphStyle.setTextStyle(&textStyle);

        milestro_text::ParagraphBuilder builder(&paragraphStyle);
        builder.addText(text.data(), text.size());
        OwnedParagraph paragraph(builder.build());
        paragraph->layout(layoutWidth);
        return paragraph;
    }
};

TEST_F(UnityRenderPictureSnapshotTest, CoalescedPictureMatchesDirectParagraphCommandsAndPreservesNegativeOffsets) {
    const int64_t baselinePictures = milestro::skia::PictureDrawSnapshot::liveInstanceCount();
    auto first = BuildParagraph("Snapshot Alpha Beta", 180.0f, SK_ColorRED);
    auto second = BuildParagraph("Revealed Typewriter Line", 200.0f, SK_ColorGREEN);
    auto scrolledNegative = BuildParagraph("Scrolled Above Origin", 200.0f, SK_ColorBLUE);

    MilestroUnityDrawCommand paragraphCommands[3]{};
    // 1. Standard paint with contentScale and clipRect
    paragraphCommands[0].kind = static_cast<int32_t>(MilestroUnityDrawCommandKind::Paragraph);
    paragraphCommands[0].resource = first.get();
    paragraphCommands[0].x = 8.0f;
    paragraphCommands[0].y = 6.0f;
    paragraphCommands[0].clipX = 4.0f;
    paragraphCommands[0].clipY = 4.0f;
    paragraphCommands[0].clipWidth = 160.0f;
    paragraphCommands[0].clipHeight = 70.0f;
    paragraphCommands[0].contentScale = 1.25f;
    paragraphCommands[0].revealedGraphemes = -1.0f;

    // 2. Progressive paintRevealed with fadeGraphemes and fadeOffsetY
    paragraphCommands[1].kind = static_cast<int32_t>(MilestroUnityDrawCommandKind::Paragraph);
    paragraphCommands[1].resource = second.get();
    paragraphCommands[1].x = 10.0f;
    paragraphCommands[1].y = 76.0f;
    paragraphCommands[1].clipX = 0.0f;
    paragraphCommands[1].clipY = 70.0f;
    paragraphCommands[1].clipWidth = 220.0f;
    paragraphCommands[1].clipHeight = 80.0f;
    paragraphCommands[1].contentScale = 1.0f;
    paragraphCommands[1].revealedGraphemes = 8.5f;
    paragraphCommands[1].fadeGraphemes = 2.0f;
    paragraphCommands[1].fadeOffsetY = 5.0f;

    // 3. Negative coordinates (flow-slice scroll offset) replayed inside a translated canvas/region;
    // must NOT be quick-rejected by SkPictureRecorder cull bounds!
    paragraphCommands[2].kind = static_cast<int32_t>(MilestroUnityDrawCommandKind::Paragraph);
    paragraphCommands[2].resource = scrolledNegative.get();
    paragraphCommands[2].x = -40.0f;
    paragraphCommands[2].y = -60.0f;
    paragraphCommands[2].contentScale = 1.0f;
    paragraphCommands[2].revealedGraphemes = -1.0f;

    milestro::skia::PictureDrawSnapshot* snapshot = nullptr;
    ASSERT_EQ(MilestroUnityRenderRecordDrawCommands(snapshot, paragraphCommands, 3), MILESTRO_API_RET_OK);
    ASSERT_NE(snapshot, nullptr);
    EXPECT_EQ(milestro::skia::PictureDrawSnapshot::liveInstanceCount(), baselinePictures + 1);

    // Destroy scrolledNegative BEFORE replay to prove zero live Paragraph dependency in snapshot.
    scrolledNegative.reset();

    // Render direct reference (first two commands at origin, plus third command translated into view).
    auto directParagraph3 = BuildParagraph("Scrolled Above Origin", 200.0f, SK_ColorBLUE);
    paragraphCommands[2].resource = directParagraph3.get();

    SkBitmap expectedBitmap;
    expectedBitmap.allocN32Pixels(240, 220);
    expectedBitmap.eraseColor(SK_ColorTRANSPARENT);
    {
        SkCanvas expectedCanvas(expectedBitmap);
        expectedCanvas.translate(50.0f, 70.0f);
        MilestroUnityRenderSubmission directSubmission;
        directSubmission.target.clearBeforeDraw = 1;
        directSubmission.target.effectiveScale = 1.0f;
        directSubmission.commands = paragraphCommands;
        directSubmission.commandCount = 3;
        milestro::unity_render::DrawSubmission(&expectedCanvas, directSubmission);
    }
    ASSERT_GT(CountNonTransparentPixels(expectedBitmap), 0U);

    MilestroUnityDrawCommand pictureCommand{};
    pictureCommand.kind = static_cast<int32_t>(MilestroUnityDrawCommandKind::Picture);
    pictureCommand.resource = snapshot;
    pictureCommand.resourceOwnership = static_cast<int32_t>(MilestroUnityDrawResourceOwnership::Picture);
    pictureCommand.contentScale = 1.0f;
    pictureCommand.revealedGraphemes = -1.0f;

    SkBitmap actualBitmap;
    actualBitmap.allocN32Pixels(240, 220);
    actualBitmap.eraseColor(SK_ColorTRANSPARENT);
    MilestroUnityRenderSubmission pictureSubmission;
    pictureSubmission.target.clearBeforeDraw = 1;
    pictureSubmission.target.effectiveScale = 1.0f;
    pictureSubmission.commands = &pictureCommand;
    pictureSubmission.commandCount = 1;
    {
        SkCanvas actualCanvas(actualBitmap);
        actualCanvas.translate(50.0f, 70.0f);
        milestro::unity_render::DrawSubmission(&actualCanvas, pictureSubmission);
    }

    EXPECT_TRUE(BitmapsEqual(actualBitmap, expectedBitmap));

    // Also verify strictly negative local coordinates rendered pixels into the shifted top-left quadrant.
    SkBitmap topQuadrant;
    ASSERT_TRUE(actualBitmap.extractSubset(&topQuadrant, SkIRect::MakeXYWH(0, 0, 180, 60)));
    EXPECT_GT(CountNonTransparentPixels(topQuadrant), 0U);

    milestro::unity_render::ReleaseSubmissionOwnedResources(&pictureSubmission);
    EXPECT_EQ(pictureCommand.resource, nullptr);
    EXPECT_EQ(pictureCommand.resourceOwnership, static_cast<int32_t>(MilestroUnityDrawResourceOwnership::None));
    EXPECT_EQ(milestro::skia::PictureDrawSnapshot::liveInstanceCount(), baselinePictures);
}

TEST_F(UnityRenderPictureSnapshotTest, RetainDestroyAndErrorPathsMaintainZeroLeaks) {
    const int64_t baselinePictures = milestro::skia::PictureDrawSnapshot::liveInstanceCount();

    milestro::skia::PictureDrawSnapshot* invalid = nullptr;
    EXPECT_EQ(MilestroUnityRenderRecordDrawCommands(invalid, nullptr, -1), MILESTRO_API_RET_FAILED);
    EXPECT_EQ(invalid, nullptr);
    EXPECT_EQ(MilestroUnityRenderRecordDrawCommands(invalid, nullptr, 2), MILESTRO_API_RET_FAILED);
    EXPECT_EQ(invalid, nullptr);
    EXPECT_EQ(MilestroSkiaPictureDrawSnapshotRetain(nullptr), MILESTRO_API_RET_FAILED);
    EXPECT_EQ(MilestroSkiaPictureDrawSnapshotDestroy(invalid), MILESTRO_API_RET_OK);

    auto paragraph = BuildParagraph("Refcount verification", 160.0f);
    MilestroUnityDrawCommand cmd{};
    cmd.kind = static_cast<int32_t>(MilestroUnityDrawCommandKind::Paragraph);
    cmd.resource = paragraph.get();

    milestro::skia::PictureDrawSnapshot* snapshot = nullptr;
    ASSERT_EQ(MilestroUnityRenderRecordDrawCommands(snapshot, &cmd, 1), MILESTRO_API_RET_OK);
    ASSERT_NE(snapshot, nullptr);
    EXPECT_EQ(milestro::skia::PictureDrawSnapshot::liveInstanceCount(), baselinePictures + 1);

    // Simulate Atlas CapturedCommands (+1 ref) + MarshalCommands (+1 ref via Retain).
    ASSERT_EQ(MilestroSkiaPictureDrawSnapshotRetain(snapshot), MILESTRO_API_RET_OK);

    MilestroUnityDrawCommand pictureCmd{};
    pictureCmd.kind = static_cast<int32_t>(MilestroUnityDrawCommandKind::Picture);
    pictureCmd.resource = snapshot;
    pictureCmd.resourceOwnership = static_cast<int32_t>(MilestroUnityDrawResourceOwnership::Picture);
    MilestroUnityRenderSubmission submission;
    submission.commands = &pictureCmd;
    submission.commandCount = 1;

    // Native completion drops submission ref; managed CapturedCommands still owns its ref.
    milestro::unity_render::ReleaseSubmissionOwnedResources(&submission);
    EXPECT_EQ(milestro::skia::PictureDrawSnapshot::liveInstanceCount(), baselinePictures + 1);

    // Managed CapturedCommands.Dispose() drops final ref.
    EXPECT_EQ(MilestroSkiaPictureDrawSnapshotDestroy(snapshot), MILESTRO_API_RET_OK);
    EXPECT_EQ(snapshot, nullptr);
    EXPECT_EQ(milestro::skia::PictureDrawSnapshot::liveInstanceCount(), baselinePictures);
}

TEST_F(UnityRenderPictureSnapshotTest, ConcurrentMainThreadRelayoutDoesNotRaceWithRenderThreadPictureReplay) {
    const int64_t baselinePictures = milestro::skia::PictureDrawSnapshot::liveInstanceCount();
    auto sharedParagraph = BuildParagraph(
            "Concurrent main-thread Paragraph::layout mutation must never race with render-thread SkPicture playback!",
            220.0f,
            SK_ColorYELLOW);

    MilestroUnityDrawCommand recordCmds[2]{};
    recordCmds[0].kind = static_cast<int32_t>(MilestroUnityDrawCommandKind::Paragraph);
    recordCmds[0].resource = sharedParagraph.get();
    recordCmds[0].x = 6.0f;
    recordCmds[0].y = 4.0f;
    recordCmds[0].clipX = 0.0f;
    recordCmds[0].clipY = 0.0f;
    recordCmds[0].clipWidth = 230.0f;
    recordCmds[0].clipHeight = 110.0f;
    recordCmds[0].contentScale = 1.1f;
    recordCmds[0].revealedGraphemes = -1.0f;

    recordCmds[1].kind = static_cast<int32_t>(MilestroUnityDrawCommandKind::Paragraph);
    recordCmds[1].resource = sharedParagraph.get();
    recordCmds[1].x = 6.0f;
    recordCmds[1].y = 116.0f;
    recordCmds[1].clipX = 0.0f;
    recordCmds[1].clipY = 112.0f;
    recordCmds[1].clipWidth = 230.0f;
    recordCmds[1].clipHeight = 100.0f;
    recordCmds[1].contentScale = 0.9f;
    recordCmds[1].revealedGraphemes = 24.5f;
    recordCmds[1].fadeGraphemes = 4.0f;
    recordCmds[1].fadeOffsetY = 3.0f;

    milestro::skia::PictureDrawSnapshot* recordedSnapshot = nullptr;
    ASSERT_EQ(MilestroUnityRenderRecordDrawCommands(recordedSnapshot, recordCmds, 2), MILESTRO_API_RET_OK);
    ASSERT_NE(recordedSnapshot, nullptr);

    // Capture golden bitmap before mutating sharedParagraph on Thread A.
    SkBitmap goldenBitmap;
    goldenBitmap.allocN32Pixels(240, 220);
    goldenBitmap.eraseColor(SK_ColorTRANSPARENT);
    {
        SkCanvas goldenCanvas(goldenBitmap);
        MilestroUnityDrawCommand picCmd{};
        picCmd.kind = static_cast<int32_t>(MilestroUnityDrawCommandKind::Picture);
        picCmd.resource = recordedSnapshot;
        MilestroUnityRenderSubmission sub;
        sub.target.clearBeforeDraw = 1;
        sub.target.effectiveScale = 1.0f;
        sub.commands = &picCmd;
        sub.commandCount = 1;
        milestro::unity_render::DrawSubmission(&goldenCanvas, sub);
    }
    ASSERT_GT(CountNonTransparentPixels(goldenBitmap), 0U);

    std::atomic<bool> startFlag{false};
    std::atomic<bool> layoutFinished{false};
    std::atomic<int> mismatchCount{0};
    std::atomic<int> replayIterations{0};

    std::thread renderThread([&]() {
        while (!startFlag.load(std::memory_order_acquire)) {
            std::this_thread::yield();
        }

        SkBitmap frameBitmap;
        frameBitmap.allocN32Pixels(240, 220);
        MilestroUnityDrawCommand picCmd{};
        picCmd.kind = static_cast<int32_t>(MilestroUnityDrawCommandKind::Picture);
        picCmd.resource = recordedSnapshot;
        MilestroUnityRenderSubmission sub;
        sub.target.clearBeforeDraw = 1;
        sub.target.effectiveScale = 1.0f;
        sub.commands = &picCmd;
        sub.commandCount = 1;

        while (!layoutFinished.load(std::memory_order_acquire) || replayIterations.load() < 64) {
            frameBitmap.eraseColor(SK_ColorTRANSPARENT);
            SkCanvas frameCanvas(frameBitmap);
            milestro::unity_render::DrawSubmission(&frameCanvas, sub);
            if (!BitmapsEqual(frameBitmap, goldenBitmap)) {
                mismatchCount.fetch_add(1, std::memory_order_relaxed);
            }
            replayIterations.fetch_add(1, std::memory_order_relaxed);
        }
    });

    startFlag.store(true, std::memory_order_release);
    constexpr float widths[] = {48.0f, 95.0f, 150.0f, 260.0f, 64.0f, 310.0f};
    for (int iter = 0; iter < 180; ++iter) {
        sharedParagraph->layout(widths[iter % 6]);
    }
    layoutFinished.store(true, std::memory_order_release);
    renderThread.join();

    EXPECT_EQ(mismatchCount.load(), 0);
    EXPECT_GE(replayIterations.load(), 64);

    EXPECT_EQ(MilestroSkiaPictureDrawSnapshotDestroy(recordedSnapshot), MILESTRO_API_RET_OK);
    EXPECT_EQ(recordedSnapshot, nullptr);
    EXPECT_EQ(milestro::skia::PictureDrawSnapshot::liveInstanceCount(), baselinePictures);
}

} // namespace
