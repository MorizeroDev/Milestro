// Copyright 2026 Milestro contributors
#ifndef BudouXSegmenter_DEFINED
#define BudouXSegmenter_DEFINED

#include "include/core/SkTypes.h"

#include <cstddef>
#include <string_view>
#include <vector>

namespace skia {
namespace textlayout {

class BudouXSegmenter {
public:
    struct CodepointSpan {
        SkUnichar codepoint;
        size_t startUtf8;
        size_t endUtf8;
    };

    // Computes phrase-level line-break permissions for CJK text (`word-break: auto-phrase`).
    // Returns `allowBreakBefore` of size `cps.size()`: when `allowBreakBefore[i]` is false,
    // soft line breaking before `cps[i]` is suppressed so phrases stay intact.
    static std::vector<bool> computePhraseBoundaries(const std::vector<CodepointSpan>& cps,
                                                     std::string_view localeHint = {});
};

}  // namespace textlayout
}  // namespace skia

#endif  // BudouXSegmenter_DEFINED
