#include "Milestro/skia/PictureDrawSnapshot.h"

#include <utility>

namespace milestro::skia {

namespace {
std::atomic<int64_t> gLivePictureDrawSnapshotCount{0};
} // namespace

PictureDrawSnapshot::PictureDrawSnapshot(sk_sp<const SkPicture> picture) : picture_(std::move(picture)) {
    gLivePictureDrawSnapshotCount.fetch_add(1, std::memory_order_relaxed);
}

PictureDrawSnapshot::~PictureDrawSnapshot() {
    gLivePictureDrawSnapshotCount.fetch_sub(1, std::memory_order_relaxed);
}

void PictureDrawSnapshot::retain() const noexcept {
    refCount_.fetch_add(1, std::memory_order_relaxed);
}

void PictureDrawSnapshot::release() const noexcept {
    if (refCount_.fetch_sub(1, std::memory_order_acq_rel) == 1) {
        delete const_cast<PictureDrawSnapshot*>(this);
    }
}

void PictureDrawSnapshot::playback(SkCanvas* canvas) const {
    if (canvas == nullptr || picture_ == nullptr) {
        return;
    }

    const int saveCount = canvas->getSaveCount();
    picture_->playback(canvas);
    canvas->restoreToCount(saveCount);
}

int64_t PictureDrawSnapshot::liveInstanceCount() noexcept {
    return gLivePictureDrawSnapshotCount.load(std::memory_order_acquire);
}

} // namespace milestro::skia
