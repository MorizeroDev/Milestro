#ifndef MILESTRO_SKIA_TEXTLAYOUT_PARAGRAPHSTYLE_H
#define MILESTRO_SKIA_TEXTLAYOUT_PARAGRAPHSTYLE_H

#include "Milestro/common/milestro_export_macros.h"
#include "Milestro/skia/FontFamilyDeclaration.h"
#include "TextStyle.h"
#include "modules/skparagraph/include/ParagraphStyle.h"

#include <cstddef>
#include <limits>
#include <string>
#include <utility>
#include <vector>

namespace milestro::skia::textlayout {

class MILESTRO_API StrutStyle {
public:
    StrutStyle() {
    }

    explicit StrutStyle(::skia::textlayout::StrutStyle style) {
        this->style = std::move(style);
        setFontFamilyDeclarationFromSkiaFamilies(this->style.getFontFamilies(), false);
    }

    const std::vector<SkString>& getFontFamilies() const {
        return style.getFontFamilies();
    }
    void setFontFamilies(std::vector<SkString> families) {
        setFontFamilyDeclarationFromSkiaFamilies(families, true);
        style.setFontFamilies(std::move(families));
    }
    void setFontFamilyTokens(std::vector<FontFamilyToken> families) {
        fontFamilyTokens = std::move(families);
        hasFontFamilyDeclaration = true;
        style.setFontFamilies(toSkiaFamilies(fontFamilyTokens));
    }
    const std::vector<FontFamilyToken>& getFontFamilyTokens() const {
        return fontFamilyTokens;
    }
    bool hasFontFamilyTokens() const {
        return hasFontFamilyDeclaration;
    }

    SkFontStyle getFontStyle() const {
        return style.getFontStyle();
    }
    void setFontStyle(SkFontStyle fontStyle) {
        style.setFontStyle(fontStyle);
    }

    SkScalar getFontSize() const {
        return style.getFontSize();
    }
    void setFontSize(SkScalar size) {
        style.setFontSize(size);
    }

    void setHeight(SkScalar height) {
        style.setHeight(height);
    }
    SkScalar getHeight() const {
        return style.getHeight();
    }

    void setLeading(SkScalar Leading) {
        style.setLeading(Leading);
    }
    SkScalar getLeading() const {
        return style.getLeading();
    }

    bool getStrutEnabled() const {
        return style.getStrutEnabled();
    }
    void setStrutEnabled(bool v) {
        style.setStrutEnabled(v);
    }

    bool getForceStrutHeight() const {
        return style.getForceStrutHeight();
    }
    void setForceStrutHeight(bool v) {
        style.setForceStrutHeight(v);
    }

    bool getHeightOverride() const {
        return style.getHeightOverride();
    }
    void setHeightOverride(bool v) {
        style.setHeightOverride(v);
    }

    void setHalfLeading(bool halfLeading) {
        style.setHalfLeading(halfLeading);
    }
    bool getHalfLeading() const {
        return style.getHalfLeading();
    }

    const ::skia::textlayout::StrutStyle spawn() const {
        return style;
    }

private:
    static std::vector<SkString> toSkiaFamilies(const std::vector<FontFamilyToken>& families) {
        std::vector<SkString> ret;
        ret.reserve(families.size());
        for (const auto& family: families) {
            ret.emplace_back(family.value.c_str());
        }

        return ret;
    }

    void setFontFamilyDeclarationFromSkiaFamilies(const std::vector<SkString>& families, bool declarationSet) {
        fontFamilyTokens.clear();
        fontFamilyTokens.reserve(families.size());
        for (const auto& family: families) {
            fontFamilyTokens.emplace_back(FontFamilyToken::Bare(family.c_str()));
        }

        hasFontFamilyDeclaration = declarationSet || !fontFamilyTokens.empty();
    }

    ::skia::textlayout::StrutStyle style;
    std::vector<FontFamilyToken> fontFamilyTokens;
    bool hasFontFamilyDeclaration = false;
};

class MILESTRO_API ParagraphStyle {
public:
    ParagraphStyle();
    ParagraphStyle(const ParagraphStyle& other);
    ParagraphStyle(ParagraphStyle&& other);
    ParagraphStyle& operator=(const ParagraphStyle& other);
    ParagraphStyle& operator=(ParagraphStyle&& other);
    ~ParagraphStyle();

    StrutStyle* getStrutStyle() const {
        auto ret = new StrutStyle(style.getStrutStyle());
        if (hasStrutFontFamilyDeclaration) {
            ret->setFontFamilyTokens(strutFontFamilyTokens);
        }
        return ret;
    }
    void setStrutStyle(StrutStyle* strutStyle) {
        style.setStrutStyle(strutStyle->spawn());
        strutFontFamilyTokens = strutStyle->getFontFamilyTokens();
        hasStrutFontFamilyDeclaration = strutStyle->hasFontFamilyTokens();
    }

    TextStyle* getTextStyle() const;
    void setTextStyle(TextStyle* textStyle);

    const std::vector<FontFamilyToken>& getTextFontFamilyTokens() const {
        return textFontFamilyTokens;
    }
    bool hasTextFontFamilyTokens() const {
        return hasTextFontFamilyDeclaration;
    }
    const std::vector<FontFamilyToken>& getStrutFontFamilyTokens() const {
        return strutFontFamilyTokens;
    }
    bool hasStrutFontFamilyTokens() const {
        return hasStrutFontFamilyDeclaration;
    }

    ::skia::textlayout::TextDirection getTextDirection() const {
        return style.getTextDirection();
    }
    void setTextDirection(::skia::textlayout::TextDirection direction) {
        style.setTextDirection(direction);
    }

    ::skia::textlayout::WritingMode getWritingMode() const {
        return style.getWritingMode();
    }
    void setWritingMode(::skia::textlayout::WritingMode mode) {
        style.setWritingMode(mode);
    }

    ::skia::textlayout::TextAlign getTextAlign() const {
        return style.getTextAlign();
    }
    void setTextAlign(::skia::textlayout::TextAlign align) {
        style.setTextAlign(align);
    }

    SkScalar getTextIndent() const {
        return style.getTextIndent();
    }
    bool getTextIndentIsPercentage() const {
        return style.getTextIndentIsPercentage();
    }
    void setTextIndent(SkScalar value, bool isPercentage) {
        style.setTextIndent(value, isPercentage);
    }

    size_t getMaxLines() const {
        return style.getMaxLines();
    }
    void setMaxLines(size_t maxLines) {
        style.setMaxLines(maxLines);
    }
    void clearMaxLines() {
        style.setMaxLines(std::numeric_limits<size_t>::max());
    }

    SkString getEllipsis() const {
        const auto ellipsis = getEllipsisUtf8();
        return SkString(ellipsis.data(), ellipsis.size());
    }
    //    std::u16string getEllipsisUtf16() const { return style.getEllipsisUtf16(); }

    //    void setEllipsis(const std::u16string &ellipsis) { style.setEllipsis(ellipsis); }
    void setEllipsis(const SkString& ellipsis);

    SkScalar getHeight() const {
        return style.getHeight();
    }
    void setHeight(SkScalar height) {
        style.setHeight(height);
    }

    ::skia::textlayout::TextHeightBehavior getTextHeightBehavior() const {
        return style.getTextHeightBehavior();
    }
    void setTextHeightBehavior(::skia::textlayout::TextHeightBehavior v) {
        style.setTextHeightBehavior(v);
    }

    bool unlimited_lines() const {
        return style.unlimited_lines();
    }
    bool ellipsized() const {
        return style.ellipsized();
    }
    ::skia::textlayout::TextAlign effective_align() const {
        return style.effective_align();
    }

    bool hintingIsOn() const {
        return style.hintingIsOn();
    }
    void turnHintingOff() {
        style.turnHintingOff();
    }

    bool getReplaceTabCharacters() const {
        return style.getReplaceTabCharacters();
    }
    void setReplaceTabCharacters(bool value) {
        style.setReplaceTabCharacters(value);
    }

    bool getApplyRoundingHack() const {
        return style.getApplyRoundingHack();
    }
    void setApplyRoundingHack(bool value) {
        style.setApplyRoundingHack(value);
    }

    // Draws a hyphen at line breaks that occur at U+00AD (soft hyphen). Off by default.
    bool getRenderSoftHyphens() const {
        return style.getRenderSoftHyphens();
    }
    void setRenderSoftHyphens(bool value) {
        style.setRenderSoftHyphens(value);
    }

    // CSS `text-autospace`: 0 = no-autospace (default), 1 = normal, 2 = ideograph-alpha,
    // 3 = ideograph-numeric. Applies to horizontal text only.
    ::skia::textlayout::TextAutospace getTextAutospace() const {
        return style.getTextAutospace();
    }
    void setTextAutospace(::skia::textlayout::TextAutospace value) {
        style.setTextAutospace(value);
    }

    ::skia::textlayout::EllipsisPosition getEllipsisPosition() const {
        return style.getEllipsisPosition();
    }
    void setEllipsisPosition(::skia::textlayout::EllipsisPosition value) {
        style.setEllipsisPosition(value);
    }

    SkScalar getEllipsisMiddleRatio() const {
        return style.getEllipsisMiddleRatio();
    }
    void setEllipsisMiddleRatio(SkScalar value) {
        style.setEllipsisMiddleRatio(value);
    }

    ::skia::textlayout::LeadingDistribution getLeadingDistribution() const {
        return style.getLeadingDistribution();
    }
    void setLeadingDistribution(::skia::textlayout::LeadingDistribution value) {
        style.setLeadingDistribution(value);
    }

    ::skia::textlayout::TextBoxTrim getTextBoxTrim() const {
        return style.getTextBoxTrim();
    }
    void setTextBoxTrim(::skia::textlayout::TextBoxTrim value) {
        style.setTextBoxTrim(value);
    }

    ::skia::textlayout::TextOverEdge getTextOverEdge() const {
        return style.getTextOverEdge();
    }
    ::skia::textlayout::TextUnderEdge getTextUnderEdge() const {
        return style.getTextUnderEdge();
    }
    void setTextBoxEdge(::skia::textlayout::TextOverEdge over, ::skia::textlayout::TextUnderEdge under) {
        style.setTextBoxEdge(over, under);
    }

    ::skia::textlayout::WordBreakMode getWordBreakMode() const {
        return style.getWordBreakMode();
    }
    void setWordBreakMode(::skia::textlayout::WordBreakMode value) {
        style.setWordBreakMode(value);
    }

    ::skia::textlayout::LineBreakStrictness getLineBreakStrictness() const {
        return style.getLineBreakStrictness();
    }
    void setLineBreakStrictness(::skia::textlayout::LineBreakStrictness value) {
        style.setLineBreakStrictness(value);
    }

    ::skia::textlayout::TextWrapMode getTextWrapMode() const {
        return style.getTextWrapMode();
    }
    void setTextWrapMode(::skia::textlayout::TextWrapMode value) {
        style.setTextWrapMode(value);
    }

    uint32_t getHangingPunctuation() const {
        return style.getHangingPunctuation();
    }
    void setHangingPunctuation(uint32_t value) {
        style.setHangingPunctuation(value);
    }

private:
    std::string getEllipsisUtf8() const;

    ::skia::textlayout::ParagraphStyle style;
    std::vector<FontFamilyToken> textFontFamilyTokens;
    std::vector<FontFamilyToken> strutFontFamilyTokens;
    bool hasTextFontFamilyDeclaration = false;
    bool hasStrutFontFamilyDeclaration = false;

public:
    const ::skia::textlayout::ParagraphStyle unwrap() const;
};
} // namespace milestro::skia::textlayout

#endif //MILESTRO_TEXTLAYOUT_PARAGRAPHS_H
