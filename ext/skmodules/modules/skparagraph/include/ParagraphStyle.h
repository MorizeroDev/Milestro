// Copyright 2019 Google LLC
#ifndef ParagraphStyle_DEFINED
#define ParagraphStyle_DEFINED

#include "include/core/SkFontStyle.h"
#include "include/core/SkScalar.h"
#include "include/core/SkString.h"
#include "modules/skparagraph/include/DartTypes.h"
#include "modules/skparagraph/include/TextStyle.h"

#include <stddef.h>
#include <algorithm>
#include <limits>
#include <string>
#include <utility>
#include <vector>

namespace skia {
namespace textlayout {

enum class WritingMode {
    kHorizontalTb = 0,
    kVerticalRl = 1,
    kVerticalLr = 2,
};

enum class EllipsisPosition {
    kEnd = 0,
    kStart = 1,
    kMiddle = 2,
};

enum class LeadingDistribution {
    kProportional = 0,
    kEven = 1,
};

enum class TextBoxTrim {
    kNone = 0,
    kTrimStart = 1,
    kTrimEnd = 2,
    kTrimBoth = 3,
};

enum class TextOverEdge {
    kText = 0,
    kCap = 1,
    kEx = 2,
    kIdeographic = 3,
};

enum class TextUnderEdge {
    kText = 0,
    kAlphabetic = 1,
    kIdeographic = 2,
};

enum class WordBreakMode {
    kNormal = 0,
    kBreakAll = 1,
    kKeepAll = 2,
    kAutoPhrase = 3,
};

enum class LineBreakStrictness {
    kAuto = 0,
    kLoose = 1,
    kNormal = 2,
    kStrict = 3,
};

enum class TextWrapMode {
    kWrap = 0,
    kBalance = 1,
    kPretty = 2,
};

enum HangingPunctuationFlags : uint32_t {
    kHangingNone = 0,
    kHangingFirst = 1,
    kHangingLast = 2,
    kHangingAllowEnd = 4,
};

// CSS Text Level 4 `text-autospace`
enum class TextAutospace {
    kNoAutospace = 0,
    kNormal = 1,
    kIdeographAlpha = 2,
    kIdeographNumeric = 3,
};

struct StrutStyle {
    StrutStyle();

    const std::vector<SkString>& getFontFamilies() const { return fFontFamilies; }
    void setFontFamilies(std::vector<SkString> families) { fFontFamilies = std::move(families); }

    SkFontStyle getFontStyle() const { return fFontStyle; }
    void setFontStyle(SkFontStyle fontStyle) { fFontStyle = fontStyle; }

    SkScalar getFontSize() const { return fFontSize; }
    void setFontSize(SkScalar size) { fFontSize = size; }

    void setHeight(SkScalar height) { fHeight = height; }
    SkScalar getHeight() const { return fHeight; }

    void setLeading(SkScalar Leading) { fLeading = Leading; }
    SkScalar getLeading() const { return fLeading; }

    bool getStrutEnabled() const { return fEnabled; }
    void setStrutEnabled(bool v) { fEnabled = v; }

    bool getForceStrutHeight() const { return fForceHeight; }
    void setForceStrutHeight(bool v) { fForceHeight = v; }

    bool getHeightOverride() const { return fHeightOverride; }
    void setHeightOverride(bool v) { fHeightOverride = v; }

    void setHalfLeading(bool halfLeading) { fHalfLeading = halfLeading; }
    bool getHalfLeading() const { return fHalfLeading; }

    bool operator==(const StrutStyle& rhs) const {
        return this->fEnabled == rhs.fEnabled &&
               this->fHeightOverride == rhs.fHeightOverride &&
               this->fForceHeight == rhs.fForceHeight &&
               this->fHalfLeading == rhs.fHalfLeading &&
               nearlyEqual(this->fLeading, rhs.fLeading) &&
               nearlyEqual(this->fHeight, rhs.fHeight) &&
               nearlyEqual(this->fFontSize, rhs.fFontSize) &&
               this->fFontStyle == rhs.fFontStyle &&
               this->fFontFamilies == rhs.fFontFamilies;
    }

private:

    std::vector<SkString> fFontFamilies;
    SkFontStyle fFontStyle;
    SkScalar fFontSize;
    SkScalar fHeight;
    SkScalar fLeading;
    bool fForceHeight;
    bool fEnabled;
    bool fHeightOverride;
    // true: half leading.
    // false: scale ascent/descent with fHeight.
    bool fHalfLeading;
};

struct ParagraphStyle {
    ParagraphStyle();

    bool operator==(const ParagraphStyle& rhs) const {
        return this->fHeight == rhs.fHeight && this->fEllipsis == rhs.fEllipsis &&
               this->fEllipsisUtf16 == rhs.fEllipsisUtf16 &&
               this->fTextDirection == rhs.fTextDirection && this->fTextAlign == rhs.fTextAlign &&
               this->fWritingMode == rhs.fWritingMode &&
               this->fTextIndent == rhs.fTextIndent &&
               this->fTextIndentIsPercentage == rhs.fTextIndentIsPercentage &&
               this->fDefaultTextStyle == rhs.fDefaultTextStyle &&
               this->fReplaceTabCharacters == rhs.fReplaceTabCharacters &&
               this->fFakeMissingFontStyles == rhs.fFakeMissingFontStyles &&
               this->fRenderSoftHyphens == rhs.fRenderSoftHyphens &&
               this->fSoftHyphenString == rhs.fSoftHyphenString &&
               this->fTextAutospace == rhs.fTextAutospace &&
               this->fEllipsisPosition == rhs.fEllipsisPosition &&
               nearlyEqual(this->fEllipsisMiddleRatio, rhs.fEllipsisMiddleRatio) &&
               this->fLeadingDistribution == rhs.fLeadingDistribution &&
               this->fTextBoxTrim == rhs.fTextBoxTrim &&
               this->fTextOverEdge == rhs.fTextOverEdge &&
               this->fTextUnderEdge == rhs.fTextUnderEdge &&
               this->fWordBreakMode == rhs.fWordBreakMode &&
               this->fLineBreakStrictness == rhs.fLineBreakStrictness &&
               this->fTextWrapMode == rhs.fTextWrapMode &&
               this->fHangingPunctuation == rhs.fHangingPunctuation;
    }

    const StrutStyle& getStrutStyle() const { return fStrutStyle; }
    void setStrutStyle(StrutStyle strutStyle) { fStrutStyle = std::move(strutStyle); }

    const TextStyle& getTextStyle() const { return fDefaultTextStyle; }
    void setTextStyle(const TextStyle& textStyle) { fDefaultTextStyle = textStyle; }

    TextDirection getTextDirection() const { return fTextDirection; }
    void setTextDirection(TextDirection direction) { fTextDirection = direction; }

    WritingMode getWritingMode() const { return fWritingMode; }
    void setWritingMode(WritingMode mode) { fWritingMode = mode; }

    TextAlign getTextAlign() const { return fTextAlign; }
    void setTextAlign(TextAlign align) { fTextAlign = align; }

    SkScalar getTextIndent() const { return fTextIndent; }
    bool getTextIndentIsPercentage() const { return fTextIndentIsPercentage; }
    void setTextIndent(SkScalar value, bool isPercentage) {
        fTextIndent = value;
        fTextIndentIsPercentage = isPercentage;
    }

    size_t getMaxLines() const { return fLinesLimit; }
    void setMaxLines(size_t maxLines) { fLinesLimit = maxLines; }

    SkString getEllipsis() const { return fEllipsis; }
    std::u16string getEllipsisUtf16() const { return fEllipsisUtf16; }
    void setEllipsis(const std::u16string& ellipsis) {  fEllipsisUtf16 = ellipsis; }
    void setEllipsis(const SkString& ellipsis) { fEllipsis = ellipsis; }

    // DEPRECATED: has no effect on layout, line height comes from TextStyle and StrutStyle.
    // Kept until clients stop calling it
    SkScalar getHeight() const { return fHeight; }
    void setHeight(SkScalar height) { fHeight = height; }

    TextHeightBehavior getTextHeightBehavior() const { return fTextHeightBehavior; }
    void setTextHeightBehavior(TextHeightBehavior v) { fTextHeightBehavior = v; }

    bool unlimited_lines() const {
        return fLinesLimit == std::numeric_limits<size_t>::max();
    }
    bool ellipsized() const { return !fEllipsis.isEmpty() || !fEllipsisUtf16.empty(); }
    TextAlign effective_align() const;
    bool hintingIsOn() const { return fHintingIsOn; }
    void turnHintingOff() { fHintingIsOn = false; }

    bool fakeMissingFontStyles() const { return fFakeMissingFontStyles; }
    void setFakeMissingFontStyles(bool value) { fFakeMissingFontStyles = value; }

    bool getReplaceTabCharacters() const { return fReplaceTabCharacters; }
    void setReplaceTabCharacters(bool value) { fReplaceTabCharacters = value; }

    bool getApplyRoundingHack() const { return fApplyRoundingHack; }
    void setApplyRoundingHack(bool value) { fApplyRoundingHack = value; }

    bool getLetterSpacingByCSSSpec() const { return fLetterSpacingByCSSSpec; }
    void setLetterSpacingByCSSSpec(bool value) { fLetterSpacingByCSSSpec = value; }

    // CSS text-autospace: extra spacing between ideographs and Latin letters/digits. Applied
    // after shaping to horizontal runs only; the text buffer is never modified.
    TextAutospace getTextAutospace() const { return fTextAutospace; }
    void setTextAutospace(TextAutospace value) { fTextAutospace = value; }

    bool getRenderSoftHyphens() const { return fRenderSoftHyphens; }
    void setRenderSoftHyphens(bool value) { fRenderSoftHyphens = value; }

    // The string rendered at line breaks that occur at a U+00AD soft hyphen
    // when setRenderSoftHyphens(true). Defaults to "-". Has no effect when
    // soft hyphen rendering is disabled.
    const SkString& getSoftHyphenString() const { return fSoftHyphenString; }
    void setSoftHyphenString(const SkString& value) { fSoftHyphenString = value; }
    // Like setEllipsis, also accepts UTF-16. The string is stored as UTF-8.
    void setSoftHyphenString(const std::u16string& value);

    EllipsisPosition getEllipsisPosition() const { return fEllipsisPosition; }
    void setEllipsisPosition(EllipsisPosition value) { fEllipsisPosition = value; }

    SkScalar getEllipsisMiddleRatio() const { return fEllipsisMiddleRatio; }
    void setEllipsisMiddleRatio(SkScalar value) {
        fEllipsisMiddleRatio = SkIsFinite(value) ? std::clamp(value, 0.0f, 1.0f) : 0.5f;
    }

    LeadingDistribution getLeadingDistribution() const { return fLeadingDistribution; }
    void setLeadingDistribution(LeadingDistribution value) { fLeadingDistribution = value; }

    TextBoxTrim getTextBoxTrim() const { return fTextBoxTrim; }
    void setTextBoxTrim(TextBoxTrim value) { fTextBoxTrim = value; }

    TextOverEdge getTextOverEdge() const { return fTextOverEdge; }
    void setTextOverEdge(TextOverEdge value) { fTextOverEdge = value; }

    TextUnderEdge getTextUnderEdge() const { return fTextUnderEdge; }
    void setTextUnderEdge(TextUnderEdge value) { fTextUnderEdge = value; }

    void setTextBoxEdge(TextOverEdge overEdge, TextUnderEdge underEdge) {
        fTextOverEdge = overEdge;
        fTextUnderEdge = underEdge;
    }

    WordBreakMode getWordBreakMode() const { return fWordBreakMode; }
    void setWordBreakMode(WordBreakMode value) { fWordBreakMode = value; }

    LineBreakStrictness getLineBreakStrictness() const { return fLineBreakStrictness; }
    void setLineBreakStrictness(LineBreakStrictness value) { fLineBreakStrictness = value; }

    TextWrapMode getTextWrapMode() const { return fTextWrapMode; }
    void setTextWrapMode(TextWrapMode value) { fTextWrapMode = value; }

    uint32_t getHangingPunctuation() const { return fHangingPunctuation; }
    void setHangingPunctuation(uint32_t value) { fHangingPunctuation = value; }

private:
    StrutStyle fStrutStyle;
    TextStyle fDefaultTextStyle;
    TextAlign fTextAlign;
    TextDirection fTextDirection;
    WritingMode fWritingMode = WritingMode::kHorizontalTb;
    SkScalar fTextIndent = 0;
    bool fTextIndentIsPercentage = false;
    size_t fLinesLimit;
    std::u16string fEllipsisUtf16;
    SkString fEllipsis;
    SkScalar fHeight;
    TextHeightBehavior fTextHeightBehavior;
    bool fHintingIsOn;
    bool fReplaceTabCharacters;
    bool fFakeMissingFontStyles;
    bool fApplyRoundingHack = true;
    bool fLetterSpacingByCSSSpec = false;
    bool fRenderSoftHyphens = false;
    TextAutospace fTextAutospace = TextAutospace::kNoAutospace;
    SkString fSoftHyphenString = SkString("-");
    EllipsisPosition fEllipsisPosition = EllipsisPosition::kEnd;
    SkScalar fEllipsisMiddleRatio = 0.5f;
    LeadingDistribution fLeadingDistribution = LeadingDistribution::kProportional;
    TextBoxTrim fTextBoxTrim = TextBoxTrim::kNone;
    TextOverEdge fTextOverEdge = TextOverEdge::kText;
    TextUnderEdge fTextUnderEdge = TextUnderEdge::kText;
    WordBreakMode fWordBreakMode = WordBreakMode::kNormal;
    LineBreakStrictness fLineBreakStrictness = LineBreakStrictness::kAuto;
    TextWrapMode fTextWrapMode = TextWrapMode::kWrap;
    uint32_t fHangingPunctuation = kHangingNone;
};
}  // namespace textlayout
}  // namespace skia

#endif  // ParagraphStyle_DEFINED
