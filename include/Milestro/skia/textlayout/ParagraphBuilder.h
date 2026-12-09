#ifndef MILESTRO_SKIA_TEXTLAYOUT_PARAGRAPHBUILDER_H
#define MILESTRO_SKIA_TEXTLAYOUT_PARAGRAPHBUILDER_H

#include "../unicode/Unicode.h"
#include "FontCollection.h"
#include "Paragraph.h"
#include "ParagraphStyle.h"
#include "RubyStyle.h"
#include "TextStyle.h"
#include "modules/skparagraph/include/ParagraphBuilder.h"

namespace milestro::skia::textlayout {

class MILESTRO_API ParagraphBuilder {
public:
    explicit ParagraphBuilder(ParagraphStyle* style) {
        auto fontCollection = GetFontCollection();
        auto unicodeProvider = GetUnicodeProvider();
        builder = fontCollection->MakeParagraphBuilder(*style, unicodeProvider->unwrap());
    }

    MILESTRO_DECLARE_NON_COPYABLE(ParagraphBuilder)

    void pushStyle(TextStyle* style) {
        GetFontCollection()->PushStyle(builder.get(), *style);
    };

    void pop() {
        builder->pop();
    };

    void addText(const char* text, size_t len) {
        builder->addText(text, len);
    }

    void addPlaceholder(
            float width,
            float height,
            ::skia::textlayout::PlaceholderAlignment alignment = ::skia::textlayout::PlaceholderAlignment::kMiddle,
            ::skia::textlayout::TextBaseline baseline = ::skia::textlayout::TextBaseline::kAlphabetic,
            float baselineOffset = 0) {
        builder->addPlaceholder({width, height, alignment, baseline, baselineOffset});
    }

    void addRuby(size_t startUtf8, size_t endUtf8, const char* text, size_t length) {
        builder->addRuby({{startUtf8, endUtf8}, std::string(text, length)});
    }

    void addRuby(size_t startUtf8, size_t endUtf8, const char* text, size_t length, const RubyStyle& style) {
        builder->addRuby({{startUtf8, endUtf8}, std::string(text, length), style.spawn()});
    }

    void addRubyWithRuns(size_t startUtf8,
                         size_t endUtf8,
                         std::vector<::skia::textlayout::RubyTextRun> runs,
                         const RubyStyle& style) {
        builder->addRuby({{startUtf8, endUtf8}, std::move(runs), style.spawn()});
    }

    void
    addTateChuYoko(size_t startUtf8,
                   size_t endUtf8,
                   ::skia::textlayout::TateChuYokoSizing sizing = ::skia::textlayout::TateChuYokoSizing::kSqueeze) {
        builder->addTateChuYoko({startUtf8, endUtf8}, sizing);
    }

    void addOrientationOverride(::skia::textlayout::TextRange range,
                                ::skia::textlayout::VerticalTextOrientation orientation) {
        builder->addOrientationOverride(range, orientation);
    }

    void
    addOrientationOverride(size_t startUtf8, size_t endUtf8, ::skia::textlayout::VerticalTextOrientation orientation) {
        builder->addOrientationOverride({startUtf8, endUtf8}, orientation);
    }

    void addNoWrap(size_t startUtf8, size_t endUtf8) {
        builder->addNoWrap({startUtf8, endUtf8});
    }

    Paragraph* build() {
        auto paragraph = builder->Build();
        auto ret = new Paragraph(std::move(paragraph));
        return ret;
    }

private:
    std::unique_ptr<::skia::textlayout::ParagraphBuilder> builder;
};

} // namespace milestro::skia::textlayout

#endif //MILESTRO_SKIA_TEXTLAYOUT_PARAGRAPHBUILDER_H
