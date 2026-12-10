#include "unity_render/MilestroUnityRenderSubmissionDraw.h"
#include "unity_render/MilestroUnityRenderTransform.h"

#include <cmath>
#include <new>
#include <utility>

#include <Milestro/skia/Image.h>
#include <Milestro/skia/PictureDrawSnapshot.h>
#include <Milestro/skia/TextLineDrawSnapshot.h>
#include <Milestro/skia/textlayout/EditableText.h>
#include <Milestro/skia/textlayout/Paragraph.h>

#include "include/core/SkCanvas.h"
#include "include/core/SkColor.h"
#include "include/core/SkImage.h"
#include "include/core/SkPicture.h"
#include "include/core/SkPictureRecorder.h"
#include "include/core/SkSamplingOptions.h"

namespace milestro::unity_render {

namespace {

// Generous finite cull bounds prevent SkRecordCanvas::quickReject from dropping
// negative scroll offsets, shadows, outlines, or ruby overhangs outside [0, w] x [0, h].
constexpr SkScalar kPictureSnapshotCullExtent = 1e7f;

void DrawImageCommand(SkCanvas* canvas, const MilestroUnityDrawCommand& command) {
    auto* milestroImage = static_cast<milestro::skia::Image*>(command.resource);
    if (milestroImage == nullptr) {
        return;
    }

    sk_sp<SkImage> image = milestroImage->unwrap();
    if (image == nullptr) {
        return;
    }

    const SkSamplingOptions sampling(SkFilterMode::kLinear);
    if (command.width > 0.0f && command.height > 0.0f) {
        SkRect dst = SkRect::MakeXYWH(command.x, command.y, command.width, command.height);
        canvas->drawImageRect(image, dst, sampling, nullptr);
        return;
    }

    canvas->drawImage(image, command.x, command.y, sampling);
}

void DrawParagraphCommand(SkCanvas* canvas, const MilestroUnityDrawCommand& command) {
    auto* paragraph = static_cast<milestro::skia::textlayout::Paragraph*>(command.resource);
    if (paragraph == nullptr) {
        return;
    }

    const float contentScale =
            std::isfinite(command.contentScale) && command.contentScale > 0.0f ? command.contentScale : 1.0f;
    const bool hasClip = command.clipWidth > 0.0f && command.clipHeight > 0.0f;
    const bool hasScale = contentScale != 1.0f;
    const bool useRevealed = std::isfinite(command.revealedGraphemes) && command.revealedGraphemes >= 0.0f;
    ::skia::textlayout::Paragraph::RevealPauseSegment revealPauses[kMilestroUnityMaxRevealPauses] = {};
    ::skia::textlayout::Paragraph::RevealParams revealParams;
    if (useRevealed) {
        revealParams.revealedGraphemes = command.revealedGraphemes;
        revealParams.fadeGraphemes = command.fadeGraphemes;
        revealParams.fadeOffsetY = command.fadeOffsetY;
        revealParams.settledGraphemes = command.settledGraphemes;
        const int32_t clampedCount =
                std::clamp(command.revealPauseCount, 0, kMilestroUnityMaxRevealPauses);
        for (int32_t i = 0; i < clampedCount; ++i) {
            revealPauses[i].boundary = command.revealPauses[i].boundary;
            revealPauses[i].extraFade = command.revealPauses[i].extraFade;
        }
        revealParams.pauses = clampedCount > 0 ? revealPauses : nullptr;
        revealParams.pauseCount = static_cast<size_t>(clampedCount);
    }
    auto paintAt = [&](SkScalar drawX, SkScalar drawY) {
        if (useRevealed) {
            paragraph->paintRevealed(canvas, drawX, drawY, revealParams);
        } else {
            paragraph->paint(canvas, drawX, drawY);
        }
    };
    if (!hasClip && !hasScale) {
        paintAt(command.x, command.y);
        return;
    }

    canvas->save();
    if (hasClip) {
        canvas->clipRect(SkRect::MakeXYWH(command.clipX, command.clipY, command.clipWidth, command.clipHeight));
    }
    if (hasScale) {
        canvas->translate(command.x, command.y);
        canvas->scale(contentScale, contentScale);
        paintAt(0.0f, 0.0f);
    } else {
        paintAt(command.x, command.y);
    }
    canvas->restore();
}

void DrawEditableTextSnapshotCommand(SkCanvas* canvas, const MilestroUnityDrawCommand& command) {
    auto* snapshot = static_cast<milestro::skia::textlayout::EditableTextDrawSnapshot*>(command.resource);
    if (snapshot == nullptr) {
        return;
    }

    snapshot->paint(canvas,
                    command.x,
                    command.y,
                    command.width,
                    command.height,
                    command.visualOffsetX,
                    command.visualOffsetY);
}

void DrawTextLineCommand(SkCanvas* canvas, const MilestroUnityDrawCommand& command) {
    auto* snapshot = static_cast<milestro::skia::TextLineDrawSnapshot*>(command.resource);
    if (snapshot == nullptr) {
        return;
    }

    snapshot->paintText(canvas, command.x, command.y);
}

void DrawPictureCommand(SkCanvas* canvas, const MilestroUnityDrawCommand& command) {
    auto* snapshot = static_cast<milestro::skia::PictureDrawSnapshot*>(command.resource);
    if (snapshot == nullptr) {
        return;
    }

    const float contentScale =
            std::isfinite(command.contentScale) && command.contentScale > 0.0f ? command.contentScale : 1.0f;
    const bool hasClip = command.clipWidth > 0.0f && command.clipHeight > 0.0f;
    const bool hasScale = contentScale != 1.0f;
    const bool hasTranslate = command.x != 0.0f || command.y != 0.0f;
    if (!hasClip && !hasScale && !hasTranslate) {
        snapshot->playback(canvas);
        return;
    }

    canvas->save();
    if (hasClip) {
        canvas->clipRect(SkRect::MakeXYWH(command.clipX, command.clipY, command.clipWidth, command.clipHeight));
    }
    if (hasTranslate) {
        canvas->translate(command.x, command.y);
    }
    if (hasScale) {
        canvas->scale(contentScale, contentScale);
    }
    snapshot->playback(canvas);
    canvas->restore();
}

void DrawCommand(SkCanvas* canvas, const MilestroUnityDrawCommand& command) {
    switch (static_cast<MilestroUnityDrawCommandKind>(command.kind)) {
        case MilestroUnityDrawCommandKind::Image:
            DrawImageCommand(canvas, command);
            return;
        case MilestroUnityDrawCommandKind::Paragraph:
            DrawParagraphCommand(canvas, command);
            return;
        case MilestroUnityDrawCommandKind::EditableTextSnapshot:
            DrawEditableTextSnapshotCommand(canvas, command);
            return;
        case MilestroUnityDrawCommandKind::TextLine:
            DrawTextLineCommand(canvas, command);
            return;
        case MilestroUnityDrawCommandKind::Picture:
            DrawPictureCommand(canvas, command);
            return;
        default:
            return;
    }
}

void PlayCommandsOnCanvas(SkCanvas* canvas, const MilestroUnityDrawCommand* commands, int32_t commandCount) {
    const int saveCount = canvas->getSaveCount();
    for (int32_t index = 0; index < commandCount; ++index) {
        const auto& command = commands[index];
        const auto kind = static_cast<MilestroUnityDrawCommandKind>(command.kind);
        if (kind == MilestroUnityDrawCommandKind::BeginRegion) {
            canvas->restoreToCount(saveCount);
            canvas->save();
            canvas->clipRect(SkRect::MakeXYWH(command.x, command.y, command.width, command.height));
            canvas->clear(SK_ColorTRANSPARENT);
            canvas->clipRect(SkRect::MakeXYWH(command.clipX, command.clipY, command.clipWidth, command.clipHeight));
            canvas->translate(command.clipX, command.clipY);
            canvas->scale(command.visualOffsetX, command.visualOffsetX);
        } else if (kind == MilestroUnityDrawCommandKind::EndRegion) {
            canvas->restoreToCount(saveCount);
        } else {
            DrawCommand(canvas, command);
        }
    }
    canvas->restoreToCount(saveCount);
}

} // namespace

milestro::skia::PictureDrawSnapshot* RecordDrawCommands(const MilestroUnityDrawCommand* commands,
                                                        int32_t commandCount) {
    if (commandCount < 0 || (commandCount > 0 && commands == nullptr)) {
        return nullptr;
    }

    const SkRect cullRect = SkRect::MakeLTRB(-kPictureSnapshotCullExtent,
                                             -kPictureSnapshotCullExtent,
                                             kPictureSnapshotCullExtent,
                                             kPictureSnapshotCullExtent);
    SkPictureRecorder recorder;
    SkCanvas* recordingCanvas = recorder.beginRecording(cullRect);
    if (recordingCanvas == nullptr) {
        return nullptr;
    }

    if (commandCount > 0) {
        PlayCommandsOnCanvas(recordingCanvas, commands, commandCount);
    }

    sk_sp<SkPicture> picture = recorder.finishRecordingAsPicture();
    if (picture == nullptr) {
        return nullptr;
    }

    return new (std::nothrow) milestro::skia::PictureDrawSnapshot(std::move(picture));
}

void DrawSubmission(SkCanvas* canvas, const MilestroUnityRenderSubmission& submission) {
    if (submission.target.clearBeforeDraw != 0) {
        canvas->clear(SK_ColorTRANSPARENT);
    }

    if (submission.commands == nullptr || submission.commandCount <= 0) {
        return;
    }

    MilestroUnityRenderWithEffectiveScale(canvas, submission.target.effectiveScale, [&]() {
        PlayCommandsOnCanvas(canvas, submission.commands, submission.commandCount);
    });
}

void ReleaseSubmissionOwnedResources(MilestroUnityRenderSubmission* submission) {
    if (submission == nullptr || submission->commands == nullptr || submission->commandCount <= 0) {
        return;
    }

    for (int32_t i = 0; i < submission->commandCount; ++i) {
        MilestroUnityDrawCommand& command = submission->commands[i];
        if (command.resource != nullptr) {
            switch (static_cast<MilestroUnityDrawResourceOwnership>(command.resourceOwnership)) {
                case MilestroUnityDrawResourceOwnership::Paragraph:
                    static_cast<milestro::skia::textlayout::Paragraph*>(command.resource)->release();
                    break;
                case MilestroUnityDrawResourceOwnership::EditableTextSnapshot:
                    delete static_cast<milestro::skia::textlayout::EditableTextDrawSnapshot*>(command.resource);
                    break;
                case MilestroUnityDrawResourceOwnership::Picture:
                    static_cast<milestro::skia::PictureDrawSnapshot*>(command.resource)->release();
                    break;
                case MilestroUnityDrawResourceOwnership::None:
                default:
                    break;
            }
        }

        command.resource = nullptr;
        command.resourceOwnership = static_cast<int32_t>(MilestroUnityDrawResourceOwnership::None);
    }
}

} // namespace milestro::unity_render
