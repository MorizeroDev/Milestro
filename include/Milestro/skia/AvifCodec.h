#ifndef MILESTRO_SKIA_AVIF_CODEC_H
#define MILESTRO_SKIA_AVIF_CODEC_H

#include "Milestro/common/milestro_export_macros.h"

namespace milestro::skia {

#if defined(MILESTRO_ENABLE_AVIF)
MILESTRO_API void EnsureAvifCodecRegistered();
#else
inline void EnsureAvifCodecRegistered() {}
#endif

} // namespace milestro::skia

#endif // MILESTRO_SKIA_AVIF_CODEC_H
