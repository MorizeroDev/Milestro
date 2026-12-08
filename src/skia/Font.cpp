#include "Milestro/skia/Font.h"
#include "Milestro/skia/GlyphLayoutSnapshot.h"

namespace milestro::skia {

SkScalar Font::measureText(const char* text, size_t size, SkRect* bounds) const {
    return GlyphLayoutSnapshot::MeasureSimpleText(font, fallback.get(), text, size, bounds);
}

} // namespace milestro::skia
