#ifndef MILESTR_SKIA_TEXTLAYOUT_TEXTSTYLE
#define MILESTR_SKIA_TEXTLAYOUT_TEXTSTYLE

#include "modules/skparagraph/include/TextStyle.h"
#include "Milestro/common/milestro_export_macros.h"
#include "Milestro/skia/FontFamilyDeclaration.h"
#include <cstddef>
#include <cstdint>
#include <optional>
#include <string>
#include <utility>
#include <vector>

namespace milestro::skia::textlayout {

class MILESTRO_API TextStyle {
public:
    TextStyle();

    explicit TextStyle(::skia::textlayout::TextStyle textStyle);
    TextStyle(const TextStyle &other);
    TextStyle(TextStyle &&other);
    TextStyle &operator=(const TextStyle &other);
    TextStyle &operator=(TextStyle &&other);
    ~TextStyle();

    TextStyle richTextBase() const;

    SkColor getColor() const { return textStyle.getColor(); }
    void setColor(SkColor color) { textStyle.setColor(color); }

    bool hasBackground() const { return textStyle.hasBackground(); }
    SkColor getBackgroundColor() const { return textStyle.getBackground().getColor(); }
    void setBackgroundColor(SkColor color) {
        SkPaint paint;
        paint.setColor(color);
        textStyle.setBackgroundPaint(std::move(paint));
    }
    void clearBackgroundColor() { textStyle.clearBackgroundColor(); }

    ::skia::textlayout::TextDecoration getDecoration() const { return textStyle.getDecorationType(); }
    ::skia::textlayout::TextDecorationMode getDecorationMode() const { return textStyle.getDecorationMode(); }
    SkColor getDecorationColor() const { return textStyle.getDecorationColor(); }
    ::skia::textlayout::TextDecorationStyle getDecorationStyle() const { return textStyle.getDecorationStyle(); }
    SkScalar getDecorationThicknessMultiplier() const {
        return textStyle.getDecorationThicknessMultiplier();
    }

    void setDecoration(::skia::textlayout::TextDecoration decoration) { textStyle.setDecoration(decoration); }
    void setDecorationMode(::skia::textlayout::TextDecorationMode mode) { textStyle.setDecorationMode(mode); }
    void setDecorationStyle(::skia::textlayout::TextDecorationStyle style) { textStyle.setDecorationStyle(style); }
    void setDecorationColor(SkColor color) { textStyle.setDecorationColor(color); }
    void setDecorationThicknessMultiplier(SkScalar m) { textStyle.setDecorationThicknessMultiplier(m); }

    SkFontStyle getFontStyle() const { return textStyle.getFontStyle(); }
    void setFontStyle(SkFontStyle fontStyle) { textStyle.setFontStyle(fontStyle); }

    void addShadow(SkColor color, SkPoint offset, double blurSigma) {
        textStyle.addShadow(::skia::textlayout::TextShadow(color, offset, blurSigma));
    }
    void resetShadows() { textStyle.resetShadows(); }

    size_t getFontFeatureNumber() const { return textStyle.getFontFeatureNumber(); }
    void addFontFeature(const SkString &fontFeature, int value) { textStyle.addFontFeature(fontFeature, value); }
    void setFontFeature(const SkString &fontFeature, int value) {
        auto features = textStyle.getFontFeatures();
        bool updated = false;
        textStyle.resetFontFeatures();
        for (const auto &feature: features) {
            if (feature.fName == fontFeature) {
                if (!updated) {
                    textStyle.addFontFeature(fontFeature, value);
                    updated = true;
                }
            } else {
                textStyle.addFontFeature(feature.fName, feature.fValue);
            }
        }
        if (!updated) {
            textStyle.addFontFeature(fontFeature, value);
        }
    }
    void removeFontFeature(const SkString &fontFeature) {
        auto features = textStyle.getFontFeatures();
        textStyle.resetFontFeatures();
        for (const auto &feature: features) {
            if (feature.fName != fontFeature) {
                textStyle.addFontFeature(feature.fName, feature.fValue);
            }
        }
    }
    void copyFontFeaturesFrom(const TextStyle &other) {
        textStyle.resetFontFeatures();
        for (const auto &feature: other.textStyle.getFontFeatures()) {
            textStyle.addFontFeature(feature.fName, feature.fValue);
        }
    }
    void resetFontFeatures() { textStyle.resetFontFeatures(); }

    // Open-ended OpenType variation axes (`font-variation-settings`): any four-character tag,
    // e.g. wght, wdth, opsz, slnt, GRAD or a custom axis. Axes the font does not have are ignored.
    // Unspecified axes keep the value resolved from the font style (for example `wght`).
    static uint32_t makeVariationTag(const char tag[4]) {
        return (static_cast<uint32_t>(static_cast<uint8_t>(tag[0])) << 24) |
               (static_cast<uint32_t>(static_cast<uint8_t>(tag[1])) << 16) |
               (static_cast<uint32_t>(static_cast<uint8_t>(tag[2])) << 8) |
               static_cast<uint32_t>(static_cast<uint8_t>(tag[3]));
    }
    size_t getFontVariationNumber() const { return fontVariations.size(); }
    bool getFontVariationAt(size_t index, uint32_t &tag, float &value) const {
        if (index >= fontVariations.size()) {
            return false;
        }
        tag = fontVariations[index].axis;
        value = fontVariations[index].value;
        return true;
    }
    void setFontVariation(uint32_t tag, float value) {
        for (auto &coordinate: fontVariations) {
            if (coordinate.axis == tag) {
                coordinate.value = value;
                applyFontVariations();
                return;
            }
        }
        fontVariations.push_back({tag, value});
        applyFontVariations();
    }
    void removeFontVariation(uint32_t tag) {
        std::erase_if(fontVariations, [tag](const auto &coordinate) { return coordinate.axis == tag; });
        applyFontVariations();
    }
    void resetFontVariations() {
        fontVariations.clear();
        applyFontVariations();
    }
    void copyFontVariationsFrom(const TextStyle &other) {
        fontVariations = other.fontVariations;
        applyFontVariations();
    }

    // Outline (stroke) drawn behind the glyph fill; `width` is the visible outward extent.
    SkColor getOutlineColor() const { return textStyle.getOutlineColor(); }
    SkScalar getOutlineWidth() const { return textStyle.getOutlineWidth(); }
    void setOutline(SkColor color, SkScalar width) { textStyle.setOutline(color, width); }
    void clearOutline() { textStyle.clearOutline(); }

    SkScalar getFontSize() const { return textStyle.getFontSize(); }
    void setFontSize(SkScalar size) { textStyle.setFontSize(size); }

    const std::vector<SkString> &getFontFamilies() const { return textStyle.getFontFamilies(); }
    void setFontFamilies(std::vector<SkString> families) {
        setFontFamilyDeclarationFromSkiaFamilies(families, true);
        textStyle.setFontFamilies(std::move(families));
    }
    const std::vector<FontFamilyToken> &getFontFamilyTokens() const { return fontFamilyTokens; }
    bool hasFontFamilyTokens() const { return hasFontFamilyDeclaration; }
    void setFontFamilyTokens(std::vector<FontFamilyToken> families) {
        fontFamilyTokens = std::move(families);
        hasFontFamilyDeclaration = true;
        textStyle.setFontFamilies(toSkiaFamilies(fontFamilyTokens));
    }

    SkScalar getBaselineShift() const { return textStyle.getBaselineShift(); }
    void setBaselineShift(SkScalar baselineShift) { textStyle.setBaselineShift(baselineShift); }

    void setHeight(SkScalar height) { textStyle.setHeight(height); }
    SkScalar getHeight() const { return textStyle.getHeight(); }

    void setHeightOverride(bool heightOverride) { textStyle.setHeightOverride(heightOverride); }
    bool getHeightOverride() const { return textStyle.getHeightOverride(); }

    void setHalfLeading(bool halfLeading) { textStyle.setHalfLeading(halfLeading); }
    bool getHalfLeading() const { return textStyle.getHalfLeading(); }

    void setLetterSpacing(SkScalar letterSpacing) { textStyle.setLetterSpacing(letterSpacing); }
    SkScalar getLetterSpacing() const { return textStyle.getLetterSpacing(); }

    void setWordSpacing(SkScalar wordSpacing) { textStyle.setWordSpacing(wordSpacing); }
    SkScalar getWordSpacing() const { return textStyle.getWordSpacing(); }

    SkTypeface *getTypeface() const { return textStyle.getTypeface(); }
    sk_sp<SkTypeface> refTypeface() const { return textStyle.refTypeface(); }
    void setTypeface(sk_sp<SkTypeface> typeface) { textStyle.setTypeface(std::move(typeface)); }

    SkString getLocale() const {
        const auto locale = getLocaleUtf8();
        return SkString(locale.data(), locale.size());
    }
    void setLocale(const SkString &locale);

    ::skia::textlayout::TextBaseline getTextBaseline() const { return textStyle.getTextBaseline(); }
    void setTextBaseline(::skia::textlayout::TextBaseline baseline) { textStyle.setTextBaseline(baseline); }

    void getFontMetrics(SkFontMetrics *metrics) const {
        textStyle.getFontMetrics(metrics);
    };

    bool isPlaceholder() const { return textStyle.isPlaceholder(); }
    void setPlaceholder() { textStyle.setPlaceholder(); }

    const ::skia::textlayout::TextStyle &spawn() const;
private:
    void applyFontVariations() {
        if (fontVariations.empty()) {
            textStyle.setFontArguments(std::nullopt);
            return;
        }
        SkFontArguments arguments;
        arguments.setVariationDesignPosition(
                {fontVariations.data(), static_cast<int>(fontVariations.size())});
        textStyle.setFontArguments(arguments);
    }

    std::vector<SkFontArguments::VariationPosition::Coordinate> fontVariations;
    std::string getLocaleUtf8() const;

    static std::vector<SkString> toSkiaFamilies(const std::vector<FontFamilyToken> &families) {
        std::vector<SkString> ret;
        ret.reserve(families.size());
        for (const auto &family: families) {
            ret.emplace_back(family.value.c_str());
        }

        return ret;
    }

    void setFontFamilyDeclarationFromSkiaFamilies(const std::vector<SkString> &families, bool declarationSet) {
        fontFamilyTokens.clear();
        fontFamilyTokens.reserve(families.size());
        for (const auto &family: families) {
            fontFamilyTokens.emplace_back(FontFamilyToken::Bare(family.c_str()));
        }

        hasFontFamilyDeclaration = declarationSet || !fontFamilyTokens.empty();
    }

    ::skia::textlayout::TextStyle textStyle;
    std::vector<FontFamilyToken> fontFamilyTokens;
    bool hasFontFamilyDeclaration = false;
};

}

#endif //MILESTR_TEXTLAYOUT_TEXTILE
