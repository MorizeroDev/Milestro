#include <Milestro/game/milestro_game_interface.h>
#include <Milestro/log/log.h>
#include "milestro_game_retcode.h"
#include "Milestro/skia/textlayout/TextStyle.h"
#include "Milestro/skia/Typeface.h"
#include "milestro_game_skia_fontfamilytokens.h"

extern "C" {
int64_t MilestroSkiaTextlayoutTextStyleCreate(milestro::skia::textlayout::TextStyle *&ret) try {
    ret = new milestro::skia::textlayout::TextStyle();
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutTextStyleCreateRichTextBase(milestro::skia::textlayout::TextStyle *source,
                                                       milestro::skia::textlayout::TextStyle *&ret) try {
    ret = nullptr;
    if (source == nullptr) {
        return MILESTRO_API_RET_FAILED;
    }
    ret = new milestro::skia::textlayout::TextStyle(source->richTextBase());
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutTextStyleDestroy(milestro::skia::textlayout::TextStyle *&ret) try {
    delete ret;
    ret = nullptr;
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutTextStyleSetColor(milestro::skia::textlayout::TextStyle *s,
                                                int32_t r,
                                                int32_t g,
                                                int32_t b,
                                                int32_t a) {
    s->setColor(SkColorSetARGB(a, r, g, b));
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetColor(milestro::skia::textlayout::TextStyle *s,
                                                int32_t &r,
                                                int32_t &g,
                                                int32_t &b,
                                                int32_t &a) {
    auto color = s->getColor();
    r = SkColorGetR(color);
    g = SkColorGetG(color);
    b = SkColorGetB(color);
    a = SkColorGetA(color);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleHasBackground(milestro::skia::textlayout::TextStyle *s,
                                                      int32_t &ret) {
    ret = s->hasBackground() ? 1 : 0;
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetBackgroundColor(milestro::skia::textlayout::TextStyle *s,
                                                           int32_t r,
                                                           int32_t g,
                                                           int32_t b,
                                                           int32_t a) {
    s->setBackgroundColor(SkColorSetARGB(a, r, g, b));
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetBackgroundColor(milestro::skia::textlayout::TextStyle *s,
                                                           int32_t &r,
                                                           int32_t &g,
                                                           int32_t &b,
                                                           int32_t &a) {
    auto color = s->getBackgroundColor();
    r = SkColorGetR(color);
    g = SkColorGetG(color);
    b = SkColorGetB(color);
    a = SkColorGetA(color);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleClearBackgroundColor(milestro::skia::textlayout::TextStyle *s) {
    s->clearBackgroundColor();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetDecoration(milestro::skia::textlayout::TextStyle *s, int32_t &decoration) {
    decoration = s->getDecoration();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetDecoration(milestro::skia::textlayout::TextStyle *s, int32_t decoration) {
    s->setDecoration((::skia::textlayout::TextDecoration) decoration);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetDecorationMode(milestro::skia::textlayout::TextStyle *s,
                                                         int32_t &decoration) {
    decoration = s->getDecorationMode();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetDecorationMode(milestro::skia::textlayout::TextStyle *s,
                                                         int32_t decorationMode) {
    s->setDecorationMode((::skia::textlayout::TextDecorationMode) decorationMode);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetDecorationColor(milestro::skia::textlayout::TextStyle *s,
                                                          int32_t &r,
                                                          int32_t &g,
                                                          int32_t &b,
                                                          int32_t &a) {
    auto color = s->getDecorationColor();
    r = SkColorGetR(color);
    g = SkColorGetG(color);
    b = SkColorGetB(color);
    a = SkColorGetA(color);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetDecorationColor(milestro::skia::textlayout::TextStyle *s,
                                                          int32_t r,
                                                          int32_t g,
                                                          int32_t b,
                                                          int32_t a) {
    s->setDecorationColor(SkColorSetARGB(a, r, g, b));
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetDecorationStyle(milestro::skia::textlayout::TextStyle *s,
                                                          int32_t &decorationStyle) {
    decorationStyle = s->getDecorationStyle();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetDecorationStyle(milestro::skia::textlayout::TextStyle *s,
                                                          int32_t decorationStyle) {
    s->setDecorationStyle((::skia::textlayout::TextDecorationStyle) decorationStyle);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetDecorationThicknessMultiplier(milestro::skia::textlayout::TextStyle *s,
                                                                        float &multiplier) {
    multiplier = s->getDecorationThicknessMultiplier();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetDecorationThicknessMultiplier(milestro::skia::textlayout::TextStyle *s,
                                                                        float multiplier) {
    s->setDecorationThicknessMultiplier(multiplier);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetFontStyle(milestro::skia::textlayout::TextStyle *s,
                                                    int32_t weight, int32_t width, int32_t slant) {
    SkFontStyle style(weight, width, (SkFontStyle::Slant) slant);
    s->setFontStyle(style);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetFontStyle(milestro::skia::textlayout::TextStyle *s,
                                                    int32_t &weight, int32_t &width, int32_t &slant) {
    auto style = s->getFontStyle();
    weight = style.weight();
    width = style.width();
    slant = style.slant();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleAddShadow(milestro::skia::textlayout::TextStyle *s,
                                                 int32_t colorR, int32_t colorG, int32_t colorB, int32_t colorA,
                                                 float offsetX, float offsetY,
                                                 double blurSigma) {
    s->addShadow(SkColorSetARGB(colorA, colorR, colorG, colorB), {offsetX, offsetY}, blurSigma);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleResetShadow(milestro::skia::textlayout::TextStyle *s) {
    s->resetShadows();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetFontFeatureNumber(milestro::skia::textlayout::TextStyle *s, uint64_t &num) {
    num = s->getFontFeatureNumber();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleAddFontFeature(milestro::skia::textlayout::TextStyle *s,
                                                      uint8_t *fontFeature,
                                                      int32_t value) {
    s->addFontFeature(SkString(reinterpret_cast<const char *>(fontFeature)), value);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetFontFeature(milestro::skia::textlayout::TextStyle *s,
                                                      uint8_t *fontFeature,
                                                      int32_t value) {
    s->setFontFeature(SkString(reinterpret_cast<const char *>(fontFeature)), value);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleRemoveFontFeature(milestro::skia::textlayout::TextStyle *s,
                                                         uint8_t *fontFeature) {
    s->removeFontFeature(SkString(reinterpret_cast<const char *>(fontFeature)));
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleCopyFontFeaturesFrom(milestro::skia::textlayout::TextStyle *s,
                                                            milestro::skia::textlayout::TextStyle *other) {
    s->copyFontFeaturesFrom(*other);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleResetFontFeatures(milestro::skia::textlayout::TextStyle *s) {
    s->resetFontFeatures();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetFontSize(milestro::skia::textlayout::TextStyle *s,
                                                   float size) {
    s->setFontSize(size);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetFontSize(milestro::skia::textlayout::TextStyle *s,
                                                   float &size) {
    size = s->getFontSize();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetFontFamilies(milestro::skia::textlayout::TextStyle *s,
                                                       uint8_t **families,
                                                       uint32_t size) {
    s->setFontFamilyTokens(ReadFamilyTokens(families, nullptr, size));
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetFontFamilyTokens(milestro::skia::textlayout::TextStyle *s,
                                                           uint8_t **families,
                                                           int32_t *familyKinds,
                                                           uint32_t size) {
    s->setFontFamilyTokens(ReadFamilyTokens(families, familyKinds, size));
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetBaselineShift(milestro::skia::textlayout::TextStyle *s, float baselineShift) {
    s->setBaselineShift(baselineShift);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetBaselineShift(milestro::skia::textlayout::TextStyle *s,
                                                        float &baselineShift) {
    baselineShift = s->getBaselineShift();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetHeight(milestro::skia::textlayout::TextStyle *s,
                                                 float height) {
    s->setHeight(height);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetHeight(milestro::skia::textlayout::TextStyle *s,
                                                 float &height) {
    height = s->getHeight();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetHeightOverride(milestro::skia::textlayout::TextStyle *s,
                                                         int32_t v) {
    s->setHeightOverride(v != 0);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetHeightOverride(milestro::skia::textlayout::TextStyle *s,
                                                         int32_t &v) {
    v = s->getHeightOverride() ? 1 : 0;
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetHalfLeading(milestro::skia::textlayout::TextStyle *s,
                                                      int32_t halfLeading) {
    s->setHalfLeading(halfLeading != 0);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetHalfLeading(milestro::skia::textlayout::TextStyle *s,
                                                      int32_t &halfLeading) {
    halfLeading = s->getHalfLeading() ? 1 : 0;
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetLetterSpacing(milestro::skia::textlayout::TextStyle *s,
                                                        float letterSpacing) {
    s->setLetterSpacing(letterSpacing);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetLetterSpacing(milestro::skia::textlayout::TextStyle *s,
                                                        float &letterSpacing) {
    letterSpacing = s->getLetterSpacing();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetWordSpacing(milestro::skia::textlayout::TextStyle *s,
                                                      float wordSpacing) {
    s->setWordSpacing(wordSpacing);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetWordSpacing(milestro::skia::textlayout::TextStyle *s,
                                                      float &wordSpacing) {
    wordSpacing = s->getWordSpacing();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetTypeface(milestro::skia::textlayout::TextStyle *s,
                                                   milestro::skia::Typeface *typeFace) {
    s->setTypeface(typeFace->unwrap());
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetLocale(milestro::skia::textlayout::TextStyle *s,
                                                 uint8_t *locale) {
    s->setLocale(SkString(reinterpret_cast<const char *>(locale)));
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetTextBaseline(milestro::skia::textlayout::TextStyle *s,
                                                       int32_t textBaseline) {
    s->setTextBaseline((::skia::textlayout::TextBaseline) textBaseline);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetTextBaseline(milestro::skia::textlayout::TextStyle *s,
                                                       int32_t &textBaseline) {
    textBaseline = static_cast<int32_t>(s->getTextBaseline());
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetPlaceholder(milestro::skia::textlayout::TextStyle *s) {
    s->setPlaceholder();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleIsPlaceholder(milestro::skia::textlayout::TextStyle *s,
                                                     int32_t &isPlaceholder) {
    isPlaceholder = s->isPlaceholder() ? 1 : 0;
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleSetOutline(milestro::skia::textlayout::TextStyle *s,
                                                  int32_t colorR, int32_t colorG, int32_t colorB, int32_t colorA,
                                                  float width) {
    s->setOutline(SkColorSetARGB(colorA, colorR, colorG, colorB), width);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetOutline(milestro::skia::textlayout::TextStyle *s,
                                                  int32_t &colorR, int32_t &colorG, int32_t &colorB,
                                                  int32_t &colorA, float &width) {
    const SkColor color = s->getOutlineColor();
    colorR = SkColorGetR(color);
    colorG = SkColorGetG(color);
    colorB = SkColorGetB(color);
    colorA = SkColorGetA(color);
    width = s->getOutlineWidth();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleClearOutline(milestro::skia::textlayout::TextStyle *s) {
    s->clearOutline();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetFontVariationNumber(milestro::skia::textlayout::TextStyle *s,
                                                              uint64_t &num) {
    num = s->getFontVariationNumber();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleGetFontVariationAt(milestro::skia::textlayout::TextStyle *s,
                                                          uint64_t index, uint32_t &tag, float &value) {
    return s->getFontVariationAt(static_cast<size_t>(index), tag, value) ? MILESTRO_API_RET_OK
                                                                         : MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaTextlayoutTextStyleSetFontVariation(milestro::skia::textlayout::TextStyle *s,
                                                        uint32_t tag, float value) {
    s->setFontVariation(tag, value);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleRemoveFontVariation(milestro::skia::textlayout::TextStyle *s,
                                                           uint32_t tag) {
    s->removeFontVariation(tag);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleResetFontVariations(milestro::skia::textlayout::TextStyle *s) {
    s->resetFontVariations();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaTextlayoutTextStyleCopyFontVariationsFrom(milestro::skia::textlayout::TextStyle *s,
                                                              milestro::skia::textlayout::TextStyle *other) {
    s->copyFontVariationsFrom(*other);
    return MILESTRO_API_RET_OK;
}

}