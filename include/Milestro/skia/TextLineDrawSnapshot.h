#ifndef MILESTRO_SKIA_TEXT_LINE_DRAW_SNAPSHOT_H
#define MILESTRO_SKIA_TEXT_LINE_DRAW_SNAPSHOT_H

#include "Milestro/common/milestro_export_macros.h"
#include "Milestro/util/milestro_class.h"
#include <include/core/SkCanvas.h>
#include <include/core/SkFont.h>
#include <include/core/SkRect.h>
#include <cstddef>

namespace milestro::skia {

struct FontFallbackContext;
class GlyphLayoutSnapshot;

class MILESTRO_API TextLineDrawSnapshot {
public:
    virtual ~TextLineDrawSnapshot() = default;

    MILESTRO_DECLARE_NON_COPYABLE(TextLineDrawSnapshot)

    virtual void paintText(SkCanvas* canvas, SkScalar x, SkScalar baselineY) const = 0;

    virtual const GlyphLayoutSnapshot* glyphLayout() const { return nullptr; }

    virtual const SkFont* simpleFont() const { return nullptr; }

    virtual const FontFallbackContext* fontFallbackContext() const { return nullptr; }

    virtual bool updateText(const char* source, size_t size) {
        (void) source;
        (void) size;
        return false;
    }

    virtual bool copyTextFrom(const TextLineDrawSnapshot& source) {
        return updateText(source.textData(), source.textSize());
    }

    virtual SkScalar measureText(SkRect* bounds) const {
        if (bounds != nullptr) {
            bounds->setEmpty();
        }

        return 0.0f;
    }

    virtual const char* textData() const {
        return nullptr;
    }

    virtual size_t textSize() const {
        return 0;
    }

protected:
    TextLineDrawSnapshot() = default;
};

} // namespace milestro::skia

#endif // MILESTRO_SKIA_TEXT_LINE_DRAW_SNAPSHOT_H
