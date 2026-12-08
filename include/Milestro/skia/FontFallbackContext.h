#ifndef MILESTRO_SKIA_FONT_FALLBACK_CONTEXT_H
#define MILESTRO_SKIA_FONT_FALLBACK_CONTEXT_H

#include <include/core/SkFontStyle.h>
#include <include/core/SkRefCnt.h>
#include <include/core/SkString.h>
#include <include/core/SkTypeface.h>
#include <modules/skparagraph/include/FontCollection.h>
#include <vector>

namespace milestro::skia {

struct FontFallbackContext {
    sk_sp<::skia::textlayout::FontCollection> fontCollection;
    std::vector<sk_sp<SkTypeface>> candidateTypefaces;
    std::vector<SkString> resolvedFamilies;
    SkFontStyle fontStyle;
    bool fallbackToSystem = false;
};

} // namespace milestro::skia

#endif // MILESTRO_SKIA_FONT_FALLBACK_CONTEXT_H
