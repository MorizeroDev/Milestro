#ifndef MILESTRO_SKIA_FONT_H
#define MILESTRO_SKIA_FONT_H

#include "Milestro/common/milestro_export_macros.h"
#include "Milestro/util/milestro_class.h"
#include "Path.h"
#include <include/core/SkFont.h>
#include <include/core/SkFontTypes.h>
#include <include/core/SkFontMetrics.h>
#include <include/core/SkRect.h>
#include <cstddef>
#include <memory>
#include <utility>

namespace milestro::skia {

struct FontFallbackContext;

class MILESTRO_API Font {
public:
    explicit Font(SkFont font, std::shared_ptr<const FontFallbackContext> fallback = nullptr)
        : font(std::move(font)), fallback(std::move(fallback)) {}

    MILESTRO_DECLARE_NON_COPYABLE(Font)

    SkFont unwrap() const {
        return font;
    }

    const std::shared_ptr<const FontFallbackContext>& fallbackContext() const {
        return fallback;
    }

    Path* getPath(SkGlyphID glyphID) {
        auto path = font.getPath(glyphID);
        return path ? new Path(*path) : nullptr;
    }

    SkFontMetrics getMetrics() const {
        SkFontMetrics metrics;
        font.getMetrics(&metrics);
        return metrics;
    }

    SkScalar measureText(const char* text, size_t size, SkRect* bounds) const;

private:
    SkFont font;
    std::shared_ptr<const FontFallbackContext> fallback;
};

}

#endif //MILESTRO_SKIA_FONT_H
