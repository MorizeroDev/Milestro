#pragma once

#include "modules/skparagraph/include/TextStyle.h"
#include <optional>
#include <string>
#include <utility>
#include <vector>

namespace skia::textlayout {

enum class RubyOverflow { PreserveBase, Inline };

enum class RubyPosition { Above, Below };

enum class RubyAlignment { Start, Center, End, SpaceAround, SpaceBetween };

enum class RubyOverhang { None, Allow };

struct RubyStyle {
    std::optional<TextStyle> textStyle;
    SkScalar fontSizeMultiplier = 0.5f;
    SkScalar gap = 2;
    RubyPosition position = RubyPosition::Above;
    RubyAlignment alignment = RubyAlignment::Center;
    RubyOverhang overhang = RubyOverhang::None;
    RubyOverflow overflow = RubyOverflow::PreserveBase;
};

struct RubyTextRun {
    std::string text;
    bool hasColor = false;
    SkColor color = SK_ColorBLACK;
    int fontWeight = 0;   // <= 0 inherits ruby base style
    int fontSlant = -1;   // < 0 inherits; else SkFontStyle::Slant
};

struct RubyAnnotation {
    TextRange baseRange = EMPTY_TEXT;
    std::string text;
    RubyStyle style;
    std::vector<RubyTextRun> runs;

    RubyAnnotation() = default;

    RubyAnnotation(TextRange range, std::string annotation) : baseRange(range), text(std::move(annotation)) {
    }

    RubyAnnotation(TextRange range, std::string annotation, RubyOverflow overflow)
        : baseRange(range), text(std::move(annotation)) {
        style.overflow = overflow;
    }

    RubyAnnotation(TextRange range, std::string annotation, RubyStyle rubyStyle)
        : baseRange(range), text(std::move(annotation)), style(std::move(rubyStyle)) {
    }

    RubyAnnotation(TextRange range, std::vector<RubyTextRun> styledRuns, RubyStyle rubyStyle = {})
        : baseRange(range), style(std::move(rubyStyle)), runs(std::move(styledRuns)) {
        for (const auto& run : runs) {
            text += run.text;
        }
    }
};

}
