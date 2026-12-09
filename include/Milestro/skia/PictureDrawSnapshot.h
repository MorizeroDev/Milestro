#ifndef MILESTRO_SKIA_PICTURE_DRAW_SNAPSHOT_H
#define MILESTRO_SKIA_PICTURE_DRAW_SNAPSHOT_H

#include "Milestro/common/milestro_export_macros.h"
#include "Milestro/util/milestro_class.h"
#include <include/core/SkCanvas.h>
#include <include/core/SkPicture.h>

#include <atomic>
#include <cstdint>

namespace milestro::skia {

class MILESTRO_API PictureDrawSnapshot {
public:
    explicit PictureDrawSnapshot(sk_sp<const SkPicture> picture);
    ~PictureDrawSnapshot();

    MILESTRO_DECLARE_NON_COPYABLE(PictureDrawSnapshot)

    void retain() const noexcept;
    void release() const noexcept;
    void playback(SkCanvas* canvas) const;

    const sk_sp<const SkPicture>& unwrap() const noexcept {
        return picture_;
    }

    static int64_t liveInstanceCount() noexcept;

private:
    sk_sp<const SkPicture> picture_;
    mutable std::atomic<int32_t> refCount_{1};
};

} // namespace milestro::skia

#endif // MILESTRO_SKIA_PICTURE_DRAW_SNAPSHOT_H
