#include "modules/skparagraph/src/ParagraphImpl.h"
#include "modules/skparagraph/src/ParagraphBuilderImpl.h"
#include "modules/skparagraph/src/TextWrapper.h"
#include <algorithm>
#include <cmath>
#include <numeric>
#include <stdexcept>
#include <unordered_set>
#include <unicode/uchar.h>

namespace skia::textlayout {

namespace {

SkRect paragraphInk(Paragraph& paragraph) {
    SkRect result = SkRect::MakeEmpty();
    paragraph.visit([&](int, const Paragraph::VisitorInfo* info) {
        if (!info) return;
        std::vector<SkRect> bounds(info->count);
        info->font.getBounds({info->glyphs, static_cast<size_t>(info->count)}, bounds, nullptr);
        for (int index = 0; index < info->count; ++index) {
            bounds[index].offset(info->origin + info->positions[index]);
            result.join(bounds[index]);
        }
    });
    return result;
}

bool emergencyBoundary(int before, int after) {
    return before != U_LB_OPEN_PUNCTUATION && before != U_LB_QUOTATION &&
           before != U_LB_GLUE && before != U_LB_WORD_JOINER &&
           after != U_LB_CLOSE_PUNCTUATION && after != U_LB_CLOSE_PARENTHESIS &&
           after != U_LB_EXCLAMATION && after != U_LB_INFIX_NUMERIC &&
           after != U_LB_NONSTARTER && after != U_LB_BREAK_SYMBOLS &&
           after != U_LB_QUOTATION && after != U_LB_GLUE && after != U_LB_WORD_JOINER &&
           after != U_LB_COMBINING_MARK && after != U_LB_ZWJ;
}

SkScalar inlineBefore(RubyAlignment alignment, SkScalar extra) {
    switch (alignment) {
        case RubyAlignment::Start:
            return 0;
        case RubyAlignment::Center:
            return extra / 2;
        case RubyAlignment::End:
            return extra;
        case RubyAlignment::SpaceAround:
        case RubyAlignment::SpaceBetween:
            return extra / 2;
    }
    return extra / 2;
}

bool validRubyStyle(const RubyStyle& style) {
    if (!SkIsFinite(style.fontSizeMultiplier) || style.fontSizeMultiplier <= 0 || !SkIsFinite(style.gap) ||
        style.gap < 0)
        return false;
    switch (style.position) {
        case RubyPosition::Above:
        case RubyPosition::Below:
            break;
        default:
            return false;
    }
    switch (style.alignment) {
        case RubyAlignment::Start:
        case RubyAlignment::Center:
        case RubyAlignment::End:
        case RubyAlignment::SpaceAround:
        case RubyAlignment::SpaceBetween:
            break;
        default:
            return false;
    }
    switch (style.overhang) {
        case RubyOverhang::None:
        case RubyOverhang::Allow:
            break;
        default:
            return false;
    }
    switch (style.overflow) {
        case RubyOverflow::PreserveBase:
        case RubyOverflow::Inline:
            return true;
        default:
            return false;
    }
}

}

void ParagraphImpl::setRubyAnnotations(std::vector<RubyAnnotation> annotations) {
    for (auto& annotation : annotations) {
        if (annotation.text.empty() && !annotation.runs.empty()) {
            for (const auto& run : annotation.runs) {
                annotation.text += run.text;
            }
        }
    }
    std::sort(annotations.begin(), annotations.end(), [](const auto& first, const auto& second) {
        if (first.baseRange.start != second.baseRange.start) {
            return first.baseRange.start < second.baseRange.start;
        }
        if (first.baseRange.end != second.baseRange.end) {
            return first.baseRange.end < second.baseRange.end;
        }
        return static_cast<int>(first.style.position) < static_cast<int>(second.style.position);
    });
    size_t previousEndAbove = 0;
    size_t previousEndBelow = 0;
    for (const auto& annotation : annotations) {
        if (!validRubyStyle(annotation.style))
            throw std::invalid_argument("invalid ruby style");
        const auto range = annotation.baseRange;
        size_t& previousEnd = annotation.style.position == RubyPosition::Above
                                      ? previousEndAbove
                                      : previousEndBelow;
        if (range.start < previousEnd || range.start >= range.end || range.end > fText.size())
            throw std::invalid_argument("invalid or overlapping ruby range");
        if (annotation.text.empty() || annotation.text.find('\t') != std::string::npos)
            throw std::invalid_argument("ruby annotation must be nonempty single-line text without tabs");
        previousEnd = range.end;
    }
    fRubyAnnotations = std::move(annotations);
    fRubyPrepared = false;
    this->markDirty();
}

void ParagraphImpl::prepareRuby() {
    auto original = std::string(fText.c_str(), fText.size());
    skia_private::TArray<SkUnicode::CodeUnitFlags, true> rawFlags;
    if (!fUnicode->computeCodeUnitFlags(original.data(), original.size(), false, &rawFlags))
        throw std::runtime_error("ruby Unicode analysis failed");
    fRubySpans.clear();
    fRubyUnits.clear();

    struct PreparedRuby {
        RubyAnnotation input;
        ClusterRange clusters;
        std::unique_ptr<Paragraph> annotation;
        SkRect annotationBounds;
        SkScalar advance = 0;
        SkScalar baseTop = 0;
        SkScalar baseBottom = 0;
        SkScalar baseLeft = 0;
        SkScalar baseWidth = 0;
        SkScalar baseFontSize = 0;
        SkScalar safetyBefore = 0;
        SkScalar safetyAfter = 0;
        SkScalar wantedBefore = 0;
        SkScalar wantedAfter = 0;
        SkScalar clampedBefore = 0;
        SkScalar clampedAfter = 0;
        SkScalar extraBefore = 0;
        SkScalar extraAfter = 0;
        SkScalar desiredWidth = 0;
        bool leftToRight = true;
        bool ideographic = false;
    };

    std::vector<PreparedRuby> prepared;
    prepared.reserve(fRubyAnnotations.size());

    for (const auto& input : fRubyAnnotations) {
        const auto range = input.baseRange;
        if (!SkUnicode::hasGraphemeStartFlag(rawFlags[range.start]) ||
            !SkUnicode::hasGraphemeStartFlag(rawFlags[range.end]))
            throw std::invalid_argument("ruby raw-grapheme boundary rejected");
        for (TextIndex i = range.start; i < range.end; ++i) {
            if (i >= SkToSizeT(fClustersIndexFromCodeUnit.size()) ||
                fClustersIndexFromCodeUnit[i] == EMPTY_INDEX)
                throw std::invalid_argument("ruby shaped-cluster boundary rejected");
        }
        auto first = clusterIndex(range.start);
        auto last = clusterIndex(range.end - 1) + 1;
        if (fClusters[first].textRange().start != range.start ||
            fClusters[last - 1].textRange().end != range.end)
            throw std::invalid_argument("ruby shaped-cluster boundary rejected");
        auto level = fClusters[first].run(this).fBidiLevel;
        bool ideographic = false;
        for (size_t index = first; index < last; ++index) {
            if (fClusters[index].isHardBreak())
                throw std::invalid_argument("ruby range crosses hard line break");
            if (fClusters[index].run(this).isPlaceholder())
                throw std::invalid_argument("ruby range contains placeholder");
            if (fClusters[index].run(this).fBidiLevel != level)
                throw std::invalid_argument("ruby range crosses bidi levels");
            ideographic |= fClusters[index].isIdeographic();
        }
        fUnicode->forEachCodepoint(original.data() + range.start, range.width(),
            [&](SkUnichar codepoint, int, int, int) {
                if (u_hasBinaryProperty(codepoint, UCHAR_BIDI_CONTROL))
                    throw std::invalid_argument("ruby range contains bidi controls");
            });
        auto annotationText = input.text;
        skia_private::TArray<SkUnicode::CodeUnitFlags, true> annotationFlags;
        if (!fUnicode->computeCodeUnitFlags(annotationText.data(), annotationText.size(), false,
                                           &annotationFlags))
            throw std::runtime_error("ruby annotation Unicode analysis failed");
        for (auto flags : annotationFlags) {
            if (SkUnicode::hasHardLineBreakFlag(flags))
                throw std::invalid_argument("ruby annotation must be single-line");
        }
        auto textStyle = input.style.textStyle.value_or(fTextStyles[findAllBlocks(range).start].fStyle);
        textStyle.setFontSize(textStyle.getFontSize() * input.style.fontSizeMultiplier);
        // Keep annotation line metrics on the base line-height grid.
        textStyle.setHeightOverride(false);
        textStyle.setHeight(1);
        auto buildAnnotation = [&](const TextStyle& annotationTextStyle) {
            auto annotationStyle = fParagraphStyle;
            annotationStyle.setTextStyle(annotationTextStyle);
            annotationStyle.setTextAlign(TextAlign::kLeft);
            annotationStyle.setMaxLines(std::numeric_limits<size_t>::max());
            annotationStyle.setEllipsis(SkString());
            annotationStyle.setEllipsis(std::u16string());
            annotationStyle.setStrutStyle(StrutStyle());
            annotationStyle.setTextBoxTrim(TextBoxTrim::kNone);
            annotationStyle.setTextWrapMode(TextWrapMode::kWrap);
            annotationStyle.setHangingPunctuation(HangingPunctuationFlags::kHangingNone);
            ParagraphBuilderImpl builder(annotationStyle, fFontCollection, fUnicode);
            if (input.runs.empty()) {
                builder.addText(input.text.data(), input.text.size());
            } else {
                for (const auto& rtRun : input.runs) {
                    if (rtRun.text.empty()) {
                        continue;
                    }
                    TextStyle runStyle = annotationTextStyle;
                    if (rtRun.hasColor) {
                        runStyle.clearForegroundColor();
                        runStyle.setColor(rtRun.color);
                    }
                    if (rtRun.fontWeight > 0 || rtRun.fontSlant >= 0) {
                        const SkFontStyle baseFs = runStyle.getFontStyle();
                        const int weight = rtRun.fontWeight > 0 ? rtRun.fontWeight : baseFs.weight();
                        const SkFontStyle::Slant slant =
                                (rtRun.fontSlant >= 0 &&
                                 rtRun.fontSlant <= static_cast<int>(SkFontStyle::kOblique_Slant))
                                        ? static_cast<SkFontStyle::Slant>(rtRun.fontSlant)
                                        : baseFs.slant();
                        runStyle.setFontStyle(SkFontStyle(weight, baseFs.width(), slant));
                    }
                    builder.pushStyle(runStyle);
                    builder.addText(rtRun.text.data(), rtRun.text.size());
                    builder.pop();
                }
            }
            auto paragraph = builder.Build();
            paragraph->layout(std::numeric_limits<SkScalar>::infinity());
            auto bounds = paragraphInk(*paragraph);
            bounds.fLeft = std::min(0.f, bounds.left());
            bounds.fRight = std::max(paragraph->getMaxIntrinsicWidth(), bounds.right());
            bounds.fTop = std::min(0.f, bounds.top());
            bounds.fBottom = std::max(paragraph->getHeight(), bounds.bottom());
            return std::make_pair(std::move(paragraph), bounds);
        };
        auto [annotation, annotationBounds] = buildAnnotation(textStyle);
        SkScalar advance = 0;
        SkScalar baseTop = 0;
        SkScalar baseBottom = 0;
        SkScalar baseFontSize = 0;
        SkRect baseInk = SkRect::MakeEmpty();
        for (size_t visual = 0; visual < last - first; ++visual) {
            auto index = level % 2 == 0 ? first + visual : last - visual - 1;
            const auto& cluster = fClusters[index];
            const auto& run = cluster.run(this);
            baseTop = std::min(baseTop, run.ascent());
            baseBottom = std::max(baseBottom, run.descent());
            baseFontSize = std::max(baseFontSize, run.font().getSize());
            std::vector<SkRect> bounds(cluster.size());
            run.font().getBounds(run.glyphs().subspan(cluster.startPos(), cluster.size()), bounds, nullptr);
            for (size_t glyph = 0; glyph < cluster.size(); ++glyph) {
                auto position = run.positions()[cluster.startPos() + glyph] + run.glyphOffset(cluster.startPos() + glyph);
                position.fX += advance - run.posX(cluster.startPos());
                bounds[glyph].offset(position);
                baseInk.join(bounds[glyph]);
            }
            advance += cluster.width();
        }
        baseTop = std::min(baseTop, baseInk.top());
        baseBottom = std::max(baseBottom, baseInk.bottom());
        auto baseLeft = std::min(0.f, baseInk.left());
        auto baseWidth = std::max(advance, baseInk.right()) - baseLeft;
        auto distributed = input.style.alignment == RubyAlignment::SpaceAround ||
                           input.style.alignment == RubyAlignment::SpaceBetween;
        size_t annotationGraphemes = 0;
        for (size_t index = 0; index < input.text.size(); ++index) {
            if (SkUnicode::hasGraphemeStartFlag(annotationFlags[index]))
                ++annotationGraphemes;
        }
        auto canDistribute =
                input.style.alignment == RubyAlignment::SpaceAround ? annotationGraphemes > 0 : annotationGraphemes > 1;
        if (distributed && canDistribute && annotationBounds.width() < baseWidth) {
            auto trialStyle = textStyle;
            trialStyle.setLetterSpacing(textStyle.getLetterSpacing() + 1);
            auto [trial, trialBounds] = buildAnnotation(trialStyle);
            auto unitWidth = trialBounds.width() - annotationBounds.width();
            if (unitWidth > 0) {
                textStyle.setLetterSpacing(textStyle.getLetterSpacing() +
                                           (baseWidth - annotationBounds.width()) / unitWidth);
                std::tie(annotation, annotationBounds) = buildAnnotation(textStyle);
            }
        }

        const bool leftToRight = level % 2 == 0;
        const SkScalar safetyLeft = -baseLeft;
        const SkScalar safetyRight = baseWidth - advance - safetyLeft;
        const SkScalar safetyBefore = leftToRight ? safetyLeft : safetyRight;
        const SkScalar safetyAfter = leftToRight ? safetyRight : safetyLeft;

        SkScalar wantedBefore = 0;
        SkScalar wantedAfter = 0;
        if (input.style.overhang == RubyOverhang::Allow && annotationBounds.width() > baseWidth) {
            const SkScalar totalOver = annotationBounds.width() - baseWidth;
            wantedBefore = inlineBefore(input.style.alignment, totalOver);
            wantedAfter = totalOver - wantedBefore;
        }

        PreparedRuby item;
        item.input = input;
        item.clusters = {first, last};
        item.annotation = std::move(annotation);
        item.annotationBounds = annotationBounds;
        item.advance = advance;
        item.baseTop = baseTop;
        item.baseBottom = baseBottom;
        item.baseLeft = baseLeft;
        item.baseWidth = baseWidth;
        item.baseFontSize = baseFontSize;
        item.safetyBefore = safetyBefore;
        item.safetyAfter = safetyAfter;
        item.wantedBefore = wantedBefore;
        item.wantedAfter = wantedAfter;
        item.leftToRight = leftToRight;
        item.ideographic = ideographic;
        prepared.push_back(std::move(item));
    }

    // Check whether an adjacent non-ruby cluster intrudes into `sp`'s vertical ruby band.
    auto clusterIntrudesRubyBand = [&](ClusterIndex c, const PreparedRuby& sp) -> bool {
        const auto& cl = fClusters[c];
        if (cl.isHardBreak()) {
            return false;
        }
        const Run* r = cl.runOrNull(this);
        if (r == nullptr) {
            return false;
        }
        if (r->isPlaceholder()) {
            return true;
        }
        if (sp.baseFontSize > 0 && r->font().getSize() > 1.05f * sp.baseFontSize) {
            return true;
        }
        SkRect ink = SkRect::MakeEmpty();
        if (cl.size() > 0) {
            std::vector<SkRect> gBounds(cl.size());
            r->font().getBounds(r->glyphs().subspan(cl.startPos(), cl.size()), gBounds, nullptr);
            for (size_t g = 0; g < cl.size(); ++g) {
                auto pos = r->positions()[cl.startPos() + g] + r->glyphOffset(cl.startPos() + g);
                pos.fY += r->baselineShift();
                gBounds[g].offset(0, pos.fY);
                ink.join(gBounds[g]);
            }
        }
        if (!ink.isEmpty()) {
            if (sp.input.style.position == RubyPosition::Above) {
                if (ink.top() < sp.baseTop - sp.input.style.gap - 0.5f) {
                    return true;
                }
            } else {
                if (ink.bottom() > sp.baseBottom + sp.input.style.gap + 0.5f) {
                    return true;
                }
            }
        }
        return false;
    };

    const size_t realClusterCount = fClusters.empty() ? 0 : (fClusters.size() - 1);
    auto findSameSideSpanAt = [&](ClusterIndex c, RubyPosition side, size_t excludeIdx) -> int {
        for (size_t k = 0; k < prepared.size(); ++k) {
            if (k != excludeIdx && prepared[k].input.style.position == side &&
                c >= prepared[k].clusters.start && c < prepared[k].clusters.end) {
                return static_cast<int>(k);
            }
        }
        return -1;
    };

    for (size_t idx = 0; idx < prepared.size(); ++idx) {
        auto& sp = prepared[idx];
        if (sp.input.style.overhang != RubyOverhang::Allow ||
            sp.annotationBounds.width() <= sp.baseWidth) {
            sp.clampedBefore = 0;
            sp.clampedAfter = 0;
            const SkScalar w = std::max(sp.baseWidth, sp.annotationBounds.width());
            const SkScalar extra = w - sp.baseWidth;
            const SkScalar visLeft = inlineBefore(sp.input.style.alignment, extra);
            sp.extraBefore = sp.leftToRight ? visLeft : (extra - visLeft);
            sp.extraAfter = extra - sp.extraBefore;
            sp.desiredWidth = w;
            continue;
        }

        // Clamp logical-before overhang
        SkScalar availBefore = 0;
        if (sp.wantedBefore > 0 && sp.clusters.start > 0) {
            SkScalar safe = 0;
            bool resolved = false;
            for (ClusterIndex c = sp.clusters.start; c > 0; --c) {
                const ClusterIndex prevC = c - 1;
                const int neighborSpanIdx =
                        findSameSideSpanAt(prevC, sp.input.style.position, idx);
                if (neighborSpanIdx >= 0) {
                    const auto& nb = prepared[static_cast<size_t>(neighborSpanIdx)];
                    if (nb.input.style.overhang == RubyOverhang::Allow && nb.wantedAfter > 0) {
                        if (nb.wantedAfter + sp.wantedBefore > safe) {
                            const SkScalar half = safe * 0.5f;
                            if (nb.wantedAfter < half) {
                                availBefore = safe - nb.wantedAfter;
                            } else if (sp.wantedBefore < half) {
                                availBefore = sp.wantedBefore;
                            } else {
                                availBefore = half;
                            }
                        } else {
                            availBefore = sp.wantedBefore;
                        }
                    } else {
                        const SkScalar nbFree =
                                std::max(0.0f, nb.baseWidth - nb.annotationBounds.width()) * 0.5f;
                        availBefore = std::min(sp.wantedBefore, safe + nbFree);
                    }
                    resolved = true;
                    break;
                }
                if (fClusters[prevC].isHardBreak() || clusterIntrudesRubyBand(prevC, sp)) {
                    availBefore = safe;
                    resolved = true;
                    break;
                }
                safe += fClusters[prevC].width();
                if (safe >= sp.wantedBefore) {
                    availBefore = sp.wantedBefore;
                    resolved = true;
                    break;
                }
            }
            if (!resolved) {
                availBefore = safe;
            }
        }

        // Clamp logical-after overhang
        SkScalar availAfter = 0;
        if (sp.wantedAfter > 0 && sp.clusters.end < realClusterCount) {
            SkScalar safe = 0;
            bool resolved = false;
            for (ClusterIndex c = sp.clusters.end; c < realClusterCount; ++c) {
                const int neighborSpanIdx = findSameSideSpanAt(c, sp.input.style.position, idx);
                if (neighborSpanIdx >= 0) {
                    const auto& nb = prepared[static_cast<size_t>(neighborSpanIdx)];
                    if (nb.input.style.overhang == RubyOverhang::Allow && nb.wantedBefore > 0) {
                        if (nb.wantedBefore + sp.wantedAfter > safe) {
                            const SkScalar half = safe * 0.5f;
                            if (nb.wantedBefore < half) {
                                availAfter = safe - nb.wantedBefore;
                            } else if (sp.wantedAfter < half) {
                                availAfter = sp.wantedAfter;
                            } else {
                                availAfter = half;
                            }
                        } else {
                            availAfter = sp.wantedAfter;
                        }
                    } else {
                        const SkScalar nbFree =
                                std::max(0.0f, nb.baseWidth - nb.annotationBounds.width()) * 0.5f;
                        availAfter = std::min(sp.wantedAfter, safe + nbFree);
                    }
                    resolved = true;
                    break;
                }
                if (fClusters[c].isHardBreak() || clusterIntrudesRubyBand(c, sp)) {
                    availAfter = safe;
                    resolved = true;
                    break;
                }
                safe += fClusters[c].width();
                if (safe >= sp.wantedAfter) {
                    availAfter = sp.wantedAfter;
                    resolved = true;
                    break;
                }
            }
            if (!resolved) {
                availAfter = safe;
            }
        }

        sp.clampedBefore = std::clamp(availBefore, 0.0f, sp.wantedBefore);
        sp.clampedAfter = std::clamp(availAfter, 0.0f, sp.wantedAfter);
        sp.extraBefore = sp.wantedBefore - sp.clampedBefore;
        sp.extraAfter = sp.wantedAfter - sp.clampedAfter;
        sp.desiredWidth = sp.baseWidth + sp.extraBefore + sp.extraAfter;
    }

    // Apply leading/trailing padding without double-padding dual-side (Above + Below) spans.
    std::vector<SkScalar> leading(fClusters.size(), 0);
    std::vector<SkScalar> trailing(fClusters.size(), 0);
    std::vector<bool> safetyAppliedBefore(fClusters.size(), false);
    std::vector<bool> safetyAppliedAfter(fClusters.size(), false);
    std::vector<bool> clusterDistributed(fClusters.size(), false);

    std::vector<size_t> order(prepared.size());
    std::iota(order.begin(), order.end(), 0);
    std::sort(order.begin(), order.end(), [&](size_t a, size_t b) {
        if (prepared[a].clusters.width() != prepared[b].clusters.width()) {
            return prepared[a].clusters.width() < prepared[b].clusters.width();
        }
        return a < b;
    });

    for (size_t idx : order) {
        const auto& sp = prepared[idx];
        const size_t first = sp.clusters.start;
        const size_t last = sp.clusters.end;
        if (!safetyAppliedBefore[first]) {
            leading[first] += sp.safetyBefore;
            safetyAppliedBefore[first] = true;
        }
        if (!safetyAppliedAfter[last - 1]) {
            trailing[last - 1] += sp.safetyAfter;
            safetyAppliedAfter[last - 1] = true;
        }

        const bool distributeSpaceBetween =
                sp.input.style.alignment == RubyAlignment::SpaceBetween && last - first > 1 &&
                sp.input.style.overhang == RubyOverhang::None;
        const bool distributeSpaceAround =
                sp.input.style.alignment == RubyAlignment::SpaceAround &&
                sp.input.style.overhang == RubyOverhang::None;

        if (distributeSpaceBetween || distributeSpaceAround) {
            SkScalar currentSpanWidth = 0;
            for (size_t c = first; c < last; ++c) {
                currentSpanWidth += fClusters[c].width() + leading[c] + trailing[c];
            }
            if (sp.desiredWidth <= currentSpanWidth) {
                continue;
            }
            const SkScalar neededExtra = sp.desiredWidth - currentSpanWidth;
            if (distributeSpaceBetween) {
                const SkScalar spacing = neededExtra / static_cast<SkScalar>(last - first - 1);
                for (size_t c = first; c + 1 < last; ++c) {
                    trailing[c] += spacing;
                }
            } else {
                const SkScalar spacing = neededExtra / static_cast<SkScalar>(last - first);
                for (size_t c = first; c < last; ++c) {
                    leading[c] += spacing * 0.5f;
                    trailing[c] += spacing * 0.5f;
                }
            }
            for (size_t c = first; c < last; ++c) {
                clusterDistributed[c] = true;
            }
        } else {
            const SkScalar targetLeading = sp.safetyBefore + sp.extraBefore;
            const SkScalar targetTrailing = sp.safetyAfter + sp.extraAfter;
            if (leading[first] < targetLeading) {
                leading[first] = targetLeading;
            }
            if (trailing[last - 1] < targetTrailing) {
                trailing[last - 1] = targetTrailing;
            }
        }
    }

    for (auto& sp : prepared) {
        const size_t first = sp.clusters.start;
        const size_t last = sp.clusters.end;
        SkScalar finalWidth = 0;
        bool baseDistributed = false;
        for (size_t c = first; c < last; ++c) {
            finalWidth += fClusters[c].width() + leading[c] + trailing[c];
            baseDistributed |= clusterDistributed[c];
        }
        // Compute where the base's visual left edge sits inside `[0, finalWidth]`.
        const SkScalar padBefore = leading[first] - sp.safetyBefore;
        const SkScalar padAfter = trailing[last - 1] - sp.safetyAfter;
        SkScalar baseVisualLeftInCell = 0;
        if (baseDistributed && finalWidth > sp.baseWidth) {
            // Distributed base glyphs span across `[0, finalWidth]`,
            // so align the annotation over the full cell width.
            const SkScalar annExtra = finalWidth - sp.annotationBounds.width();
            const SkScalar annBefore = inlineBefore(sp.input.style.alignment, annExtra);
            const SkScalar annotationLeft =
                    sp.leftToRight ? annBefore : (annExtra - annBefore);
            const SkScalar leftPad = (sp.leftToRight ? padBefore : padAfter) + (-sp.baseLeft);
            fRubySpans.push_back({sp.input,
                                  sp.clusters,
                                  std::move(sp.annotation),
                                  sp.annotationBounds,
                                  sp.baseTop,
                                  sp.baseBottom,
                                  sp.baseLeft + leftPad,
                                  sp.baseWidth,
                                  finalWidth,
                                  annotationLeft,
                                  sp.ideographic});
            continue;
        }

        baseVisualLeftInCell = sp.leftToRight ? padBefore : padAfter;
        const SkScalar totalOver = sp.annotationBounds.width() - sp.baseWidth;
        const SkScalar visualLeftOver =
                sp.leftToRight ? inlineBefore(sp.input.style.alignment, totalOver)
                               : (totalOver - inlineBefore(sp.input.style.alignment, totalOver));
        const SkScalar annotationLeft = baseVisualLeftInCell - visualLeftOver;
        const SkScalar leftPad = baseVisualLeftInCell + (-sp.baseLeft);

        fRubySpans.push_back({sp.input,
                              sp.clusters,
                              std::move(sp.annotation),
                              sp.annotationBounds,
                              sp.baseTop,
                              sp.baseBottom,
                              sp.baseLeft + leftPad,
                              sp.baseWidth,
                              finalWidth,
                              annotationLeft,
                              sp.ideographic});
    }

    skia_private::TArray<Run> detached;
    for (const auto& run : fRuns) detached.emplace_back(run, true);
    fRuns = std::move(detached);
    for (auto& run : fRuns) {
        SkScalar shift = 0;
        run.iterateThroughClusters([&](Cluster* cluster) {
            auto index = static_cast<size_t>(cluster - fClusters.begin());
            for (size_t glyph = cluster->startPos(); glyph < cluster->endPos(); ++glyph) {
                run.fGlyphData->positions()[glyph].fX += shift;
                run.fGlyphData->offsets()[glyph].fX += leading[index];
            }
            shift += leading[index] + trailing[index];
            cluster->space(leading[index] + trailing[index]);
        });
        run.fGlyphData->positions()[run.size()].fX += shift;
        run.fAdvance.fX += shift;
    }
    fRubyOffsets.clear();
    for (const auto& run : fRuns)
        fRubyOffsets.emplace_back(run.offsets().begin(), run.offsets().end());
    std::vector<int> before(original.size() + 1, U_LB_UNKNOWN);
    std::vector<int> after(original.size() + 1, U_LB_UNKNOWN);
    fUnicode->forEachCodepoint(original.data(), original.size(), [&](SkUnichar codepoint, int start, int end, int) {
        auto property = u_getIntPropertyValue(codepoint, UCHAR_LINE_BREAK);
        before[end] = property;
        after[start] = property;
    });
    size_t spanIndex = 0;
    for (size_t first = 0; first + 1 < static_cast<size_t>(fClusters.size());) {
        size_t last = first + 1;
        bool ruby = spanIndex < fRubySpans.size() && fRubySpans[spanIndex].clusters.start == first;
        if (ruby) {
            last = fRubySpans[spanIndex++].clusters.end;
            while (spanIndex < fRubySpans.size() && fRubySpans[spanIndex].clusters.start < last) {
                last = std::max(last, fRubySpans[spanIndex].clusters.end);
                ++spanIndex;
            }
        } else {
            while (last + 1 < static_cast<size_t>(fClusters.size()) &&
                   !SkUnicode::hasGraphemeStartFlag(rawFlags[fClusters[last - 1].textRange().end])) ++last;
        }
        SkScalar width = 0;
        bool whitespace = !ruby;
        for (size_t index = first; index < last; ++index) {
            width += fClusters[index].width();
            whitespace &= fClusters[index].isWhitespaceBreak();
        }
        auto end = fClusters[last - 1].textRange().end;
        fRubyUnits.push_back({{first, last}, width, whitespace,
                             codeUnitHasProperty(end, SkUnicode::CodeUnitFlags::kSoftLineBreakBefore),
                             codeUnitHasProperty(end, SkUnicode::CodeUnitFlags::kHardLineBreakBefore),
                             emergencyBoundary(before[end], after[end])});
        first = last;
    }
    fRubyPrepared = true;
}

const RubySpan* ParagraphImpl::rubySpanAt(TextIndex index) const {
    for (const auto& span : fRubySpans) {
        if (index >= span.input.baseRange.start && index < span.input.baseRange.end) {
            return &span;
        }
    }
    return nullptr;
}

bool ParagraphImpl::rubyBoundary(ClusterIndex index) const {
    auto unit = std::lower_bound(fRubyUnits.begin(), fRubyUnits.end(), index,
        [](const RubyLayoutUnit& value, ClusterIndex position) { return value.clusters.end < position; });
    return index == 0 || (unit != fRubyUnits.end() && unit->clusters.end == index);
}

void ParagraphImpl::addRubyMetrics(ClusterRange clusters, InternalLineMetrics& metrics) const {
    for (const auto& span : fRubySpans) {
        if (span.clusters.start >= clusters.end || span.clusters.end <= clusters.start)
            continue;
        if (span.input.style.position == RubyPosition::Above) {
            auto ascent = span.baseTop - span.input.style.gap - span.annotationBounds.height() - 1;
            metrics.fAscent = std::min(metrics.fAscent, ascent);
            metrics.fRawAscent = std::min(metrics.fRawAscent, ascent);
        } else {
            auto descent = span.baseBottom + span.input.style.gap + span.annotationBounds.height() + 1;
            metrics.fDescent = std::max(metrics.fDescent, descent);
            metrics.fRawDescent = std::max(metrics.fRawDescent, descent);
        }
    }
}

std::vector<RubyPlacement> ParagraphImpl::rubyPlacements(const TextLine& line) const {
    std::vector<RubyPlacement> result;
    for (const auto& span : fRubySpans) {
        if (!line.containsRubyBaseRange(span.input.baseRange)) continue;
        SkRect cell = SkRect::MakeEmpty();
        line.iterateThroughVisualRuns(false, [&](const Run* run, SkScalar offset, TextRange text, SkScalar* width) {
            auto full = line.measureTextInsideOneRun(text, run, offset, 0, true, TextLine::GlyphCluster);
            *width = full.clip.width();
            auto start = std::max(text.start, span.input.baseRange.start);
            auto end = std::min(text.end, span.input.baseRange.end);
            if (start < end) {
                auto part = line.measureTextInsideOneRun({start, end}, run, offset, 0, true, TextLine::GlyphCluster);
                part.clip.offset(line.offset().x() + full.fTextShift - part.fTextShift, 0);
                cell.join(part.clip);
            }
            return true;
        });
        auto visualFirst = fClusters[span.clusters.start].run(this).leftToRight()
            ? span.clusters.start : span.clusters.end - 1;
        const auto& firstCluster = fClusters[visualFirst];
        const auto& firstRun = firstCluster.run(this);
        if (!firstRun.fJustificationShifts.empty()) {
            auto shift = firstRun.fJustificationShifts[firstCluster.startPos()];
            cell.fLeft += shift.fX - shift.fY;
        }
        auto baseline = line.offset().y() + std::floor(line.baseline() + 0.5f);
        auto annotationTop = span.input.style.position == RubyPosition::Above
                                     ? baseline + span.baseTop - span.input.style.gap - span.annotationBounds.bottom()
                                     : baseline + span.baseBottom + span.input.style.gap - span.annotationBounds.top();
        auto origin =
                SkPoint::Make(cell.left() + span.annotationLeft - span.annotationBounds.left() + span.overflowShift,
                              annotationTop);
        result.push_back({&span, origin});
    }
    return result;
}

void ParagraphImpl::positionRuby() {
    for (auto& span : fRubySpans) span.overflowShift = 0;
    if (!SkIsFinite(fWidth)) return;
    std::unordered_set<size_t> shiftedBaseClusters;
    for (const auto& line : fLines) {
        for (const auto& placement : rubyPlacements(line)) {
            auto& span = fRubySpans[placement.span - fRubySpans.data()];
            if (span.input.style.overflow != RubyOverflow::PreserveBase || span.width <= fWidth)
                continue;
            auto cellLeft = placement.origin.x() - span.annotationLeft + span.annotationBounds.left();
            auto anchor = std::max(cellLeft, (fWidth - span.baseWidth) / 2);
            span.overflowShift = anchor - cellLeft - span.baseLeft;
            for (size_t index = span.clusters.start; index < span.clusters.end; ++index) {
                if (!shiftedBaseClusters.insert(index).second) {
                    continue;
                }
                const auto& cluster = fClusters[index];
                auto& run = cluster.run(this);
                for (size_t glyph = cluster.startPos(); glyph < cluster.endPos(); ++glyph)
                    run.fGlyphData->offsets()[glyph].fX += span.overflowShift;
            }
        }
    }
}

void TextWrapper::breakRubyTextIntoLines(ParagraphImpl* parent, SkScalar maxWidth,
                                        const AddLineToParagraph& addLine) {
    const auto& units = parent->rubyUnits();
    fHeight = 0;
    fMinIntrinsicWidth = 0;
    fMaxIntrinsicWidth = 0;
    fExceededMaxLines = false;
    SkScalar hardLineWidth = parent->textIndent();
    SkScalar wordWidth = parent->textIndent();
    for (const auto& unit : units) {
        hardLineWidth += unit.width;
        wordWidth += unit.width;
        if (unit.softBreak || unit.hardBreak) {
            fMinIntrinsicWidth = std::max(fMinIntrinsicWidth, wordWidth - (unit.whitespace ? unit.width : 0));
            wordWidth = 0;
        }
        if (unit.hardBreak) {
            fMaxIntrinsicWidth = std::max(fMaxIntrinsicWidth, hardLineWidth);
            hardLineWidth = 0;
        }
    }
    fMinIntrinsicWidth = std::max(fMinIntrinsicWidth, wordWidth);
    fMaxIntrinsicWidth = std::max(fMaxIntrinsicWidth, hardLineWidth);
    auto maxLines = parent->paragraphStyle().getMaxLines();
    if (maxLines == 0) {
        fExceededMaxLines = !units.empty();
        return;
    }
    auto unlimitedEllipsis = parent->paragraphStyle().unlimited_lines() &&
                             parent->paragraphStyle().ellipsized();
    auto heightBehavior = parent->paragraphStyle().getTextHeightBehavior();
    auto emit = [&](size_t first, size_t last, bool hardBreak) {
        auto clusterStart = first == units.size() ? parent->clusters().size() - 1 : units[first].clusters.start;
        auto clusterEnd = first == last ? clusterStart : units[last - 1].clusters.end;
        auto trimmedEnd = clusterEnd;
        SkScalar widthWithSpaces = 0;
        SkScalar width = 0;
        InternalLineMetrics metrics(parent->strutForceHeight());
        for (size_t index = clusterStart; index < clusterEnd; ++index) {
            const auto& cluster = parent->cluster(index);
            widthWithSpaces += cluster.width();
            if (!cluster.isHardBreak() && !cluster.run(parent).isPlaceholder()) metrics.add(&cluster.run(parent));
        }
        auto trimmedUnitEnd = last;
        while (trimmedUnitEnd > first && units[trimmedUnitEnd - 1].whitespace) --trimmedUnitEnd;
        trimmedEnd = trimmedUnitEnd == first ? clusterStart : units[trimmedUnitEnd - 1].clusters.end;
        for (size_t index = clusterStart; index < trimmedEnd; ++index) width += parent->cluster(index).width();
        if (metrics.isClean()) metrics = parent->getEmptyMetrics();
        parent->addRubyMetrics({clusterStart, clusterEnd}, metrics);
        for (size_t index = clusterStart; index < clusterEnd; ++index) {
            auto& run = parent->cluster(index).run(parent);
            if (run.isPlaceholder()) run.updateMetrics(&metrics);
        }
        auto maxRunMetrics = metrics;
        maxRunMetrics.setForceStrut(false);
        auto lastLine = parent->lines().size() + 1 >= maxLines || (unlimitedEllipsis && !hardBreak);
        if ((heightBehavior & TextHeightBehavior::kDisableFirstAscent) && parent->lines().empty())
            metrics.fAscent = metrics.fRawAscent;
        if ((heightBehavior & TextHeightBehavior::kDisableLastDescent) &&
            (lastLine || (last == units.size() && !hardBreak)))
            metrics.fDescent = metrics.fRawDescent;
        if (parent->strutEnabled()) parent->strutMetrics().updateLineMetrics(metrics);
        parent->addRubyMetrics({clusterStart, clusterEnd}, metrics);
        auto textStart = parent->cluster(clusterStart).textRange().start;
        auto textEnd = clusterEnd == clusterStart ? textStart : parent->cluster(clusterEnd - 1).textRange().end;
        auto trimmedTextEnd = trimmedEnd == clusterStart ? textStart : parent->cluster(trimmedEnd - 1).textRange().end;
        auto ellipsis = lastLine && last < units.size() && parent->paragraphStyle().ellipsized() &&
                        SkIsFinite(maxWidth) && !hardBreak;
        auto textWithoutNewlineEnd = hardBreak
            ? parent->cluster(units[last - 1].clusters.start).textRange().start : textEnd;
        addLine({textStart, trimmedTextEnd}, {textStart, textWithoutNewlineEnd}, {textStart, textEnd},
                {clusterStart, trimmedEnd}, {clusterStart, clusterEnd}, widthWithSpaces,
                0, 0, {0, fHeight}, {width, metrics.height()}, metrics, ellipsis);
        parent->lines().back().setMaxRunMetrics(maxRunMetrics);
        fHeight += metrics.height();
        parent->fMaxWidthWithTrailingSpaces = std::max(parent->fMaxWidthWithTrailingSpaces, widthWithSpaces);
    };
    size_t first = 0;
    while (first < units.size()) {
        auto lineWidth = parent->lines().empty() ? parent->firstLineWidth(maxWidth) : maxWidth;
        size_t cursor = first;
        size_t softBreak = first;
        size_t emergencyBreak = first;
        SkScalar width = 0;
        bool hardBreak = false;
        while (cursor < units.size()) {
            const auto& unit = units[cursor];
            if (cursor > first && !unit.whitespace && width + unit.width > lineWidth) {
                auto boundary = softBreak > first ? softBreak : emergencyBreak;
                if (boundary > first) { cursor = boundary; break; }
            }
            width += unit.width;
            ++cursor;
            if (unit.hardBreak) { hardBreak = true; break; }
            if (unit.softBreak) softBreak = cursor;
            if (unit.emergencyBreak) emergencyBreak = cursor;
        }
        emit(first, cursor, hardBreak);
        first = cursor;
        if (parent->lines().size() >= maxLines || (unlimitedEllipsis && !hardBreak)) {
            fExceededMaxLines = first < units.size() || hardBreak;
            break;
        }
    }
    if (first == units.size() && !units.empty() && units.back().hardBreak && parent->lines().size() < maxLines)
        emit(units.size(), units.size(), false);
    if (!parent->lines().empty()) {
        if (heightBehavior & TextHeightBehavior::kDisableFirstAscent)
            parent->lines().front().setAscentStyle(LineMetricStyle::Typographic);
        if (heightBehavior & TextHeightBehavior::kDisableLastDescent)
            parent->lines().back().setDescentStyle(LineMetricStyle::Typographic);
    }
}

}
