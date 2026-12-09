// Copyright 2026 Milestro contributors
#include "modules/skparagraph/src/BudouXSegmenter.h"

#include <algorithm>
#include <array>
#include <cctype>
#include <string_view>

namespace skia {
namespace textlayout {

namespace {

bool IsHiragana(SkUnichar ch) {
    return (ch >= 0x3041 && ch <= 0x3096) || (ch >= 0x309D && ch <= 0x309F);
}

bool IsKatakana(SkUnichar ch) {
    return (ch >= 0x30A1 && ch <= 0x30FA) || (ch >= 0x30FC && ch <= 0x30FF) ||
           (ch >= 0x31F0 && ch <= 0x31FF) || (ch >= 0xFF66 && ch <= 0xFF9F);
}

bool IsSmallKanaOrProlongedOrIteration(SkUnichar ch) {
    switch (ch) {
        case 0x3041: case 0x3043: case 0x3045: case 0x3047: case 0x3049:
        case 0x3063: case 0x3083: case 0x3085: case 0x3087: case 0x308E:
        case 0x3095: case 0x3096:
        case 0x30A1: case 0x30A3: case 0x30A5: case 0x30A7: case 0x30A9:
        case 0x30C3: case 0x30E3: case 0x30E5: case 0x30E7: case 0x30EE:
        case 0x30F5: case 0x30F6:
        case 0x30FC: case 0xFF70:
        case 0x3005: case 0x303B: case 0x309D: case 0x309E: case 0x30FD: case 0x30FE:
            return true;
        default:
            return (ch >= 0x31F0 && ch <= 0x31FF) || (ch >= 0xFF67 && ch <= 0xFF6F);
    }
}

bool IsHan(SkUnichar ch) {
    return ch == 0x3005 || ch == 0x3007 || ch == 0x303B ||
           (ch >= 0x3400 && ch <= 0x4DBF) ||
           (ch >= 0x4E00 && ch <= 0x9FFF) ||
           (ch >= 0xF900 && ch <= 0xFAFF) ||
           (ch >= 0x20000 && ch <= 0x323AF);
}

bool IsAlnumLike(SkUnichar ch) {
    return (ch >= '0' && ch <= '9') || (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') ||
           (ch >= 0xFF10 && ch <= 0xFF19) || (ch >= 0xFF21 && ch <= 0xFF3A) ||
           (ch >= 0xFF41 && ch <= 0xFF5A);
}

bool IsDigitOrChineseNumeral(SkUnichar ch) {
    if ((ch >= '0' && ch <= '9') || (ch >= 0xFF10 && ch <= 0xFF19)) {
        return true;
    }
    switch (ch) {
        case U'零': case U'〇': case U'一': case U'二': case U'三': case U'四':
        case U'五': case U'六': case U'七': case U'八': case U'九': case U'十':
        case U'百': case U'千': case U'万': case U'萬': case U'亿': case U'億':
        case U'两': case U'兩': case U'几': case U'幾': case U'半': case U'多':
            return true;
        default:
            return false;
    }
}

bool IsOpeningPunct(SkUnichar ch) {
    switch (ch) {
        case '(': case '[': case '{':
        case 0x2018: case 0x201C: case 0x00AB: case 0x2039:
        case 0x3008: case 0x300A: case 0x300C: case 0x300E:
        case 0x3010: case 0x3014: case 0x3016: case 0x3018: case 0x301A:
        case 0xFF08: case 0xFF3B: case 0xFF5B: case 0xFF62:
            return true;
        default:
            return false;
    }
}

bool IsClosingPunct(SkUnichar ch) {
    switch (ch) {
        case ')': case ']': case '}': case '.': case ',': case '!': case '?': case ':': case ';':
        case 0x2019: case 0x201D: case 0x00BB: case 0x203A:
        case 0x2025: case 0x2026:
        case 0x3001: case 0x3002:
        case 0x3009: case 0x300B: case 0x300D: case 0x300F:
        case 0x3011: case 0x3015: case 0x3017: case 0x3019: case 0x301B:
        case 0x301C: case 0xFF5E:
        case 0xFF01: case 0xFF09: case 0xFF0C: case 0xFF0E:
        case 0xFF1A: case 0xFF1B: case 0xFF1F: case 0xFF3D: case 0xFF5D:
        case 0xFF61: case 0xFF63: case 0xFF64:
            return true;
        default:
            return false;
    }
}

bool IsMiddleDot(SkUnichar ch) {
    return ch == 0x30FB || ch == 0xFF65;
}

bool IsWhitespaceOrControl(SkUnichar ch) {
    return ch <= 0x20 || ch == 0x3000 || ch == 0xFFFC;
}

bool MatchesAt(const std::vector<BudouXSegmenter::CodepointSpan>& cps,
               size_t pos,
               std::u32string_view pattern) {
    if (pos + pattern.size() > cps.size()) {
        return false;
    }
    for (size_t i = 0; i < pattern.size(); ++i) {
        if (static_cast<char32_t>(cps[pos + i].codepoint) != pattern[i]) {
            return false;
        }
    }
    return true;
}

size_t MatchLongest(const std::vector<BudouXSegmenter::CodepointSpan>& cps,
                    size_t pos,
                    const std::u32string_view* patterns,
                    size_t count) {
    size_t best = 0;
    for (size_t i = 0; i < count; ++i) {
        if (patterns[i].size() > best && MatchesAt(cps, pos, patterns[i])) {
            best = patterns[i].size();
        }
    }
    return best;
}

// Japanese auxiliary / inflectional suffixes (longest match applied iteratively)
constexpr std::u32string_view kJaAuxiliaries[] = {
    U"ませんでした", U"てしまいます", U"てしまいました", U"ていらっしゃる",
    U"しています", U"していました", U"していません", U"している", U"していた",
    U"してある", U"しておく", U"してしまう", U"してみます", U"してみて",
    U"されます", U"されました", U"されない", U"される", U"された",
    U"させます", U"させる", U"させた",
    U"ています", U"ていました", U"ていません", U"ている", U"ていた",
    U"てある", U"ておく", U"ていく", U"てくる", U"てみる",
    U"でいます", U"でいる", U"でいた",
    U"ましょう", U"ました", U"ません", U"ます",
    U"でしょう", U"でした", U"です",
    U"なかった", U"ない", U"なく",
    U"たかった", U"たい", U"たく",
    U"られる", U"られた", U"れる", U"れた",
    U"しい", U"しく", U"かった", U"なり", U"たる", U"べき",
};

// Japanese particles (longest match applied iteratively)
constexpr std::u32string_view kJaParticles[] = {
    U"けれども", U"けれど", U"ばかり", U"くらい", U"ぐらい",
    U"ながら", U"から", U"まで", U"より", U"だけ", U"ほど", U"など", U"とか",
    U"こそ", U"さえ", U"でも", U"しか", U"ずつ", U"って", U"ので", U"のに",
    U"たり", U"だり", U"つつ", U"とは", U"には", U"では", U"への", U"との",
    U"は", U"が", U"を", U"に", U"で", U"と", U"も", U"の", U"へ", U"や",
    U"か", U"ね", U"よ", U"な", U"わ", U"さ",
};

// Standalone Japanese Hiragana phrase starters (demonstratives, common adverbs/adjectives)
constexpr std::u32string_view kJaHiraganaStarters[] = {
    U"あそこ", U"そして", U"しかし", U"だから", U"けれど", U"とても", U"もっと",
    U"ちょっと", U"すべて", U"いつも", U"あまり",
    U"この", U"その", U"あの", U"どの", U"これ", U"それ", U"あれ", U"どれ",
    U"ここ", U"そこ", U"こう", U"そう", U"どう", U"いい", U"よい",
};

bool IsJaSingleOkurigana(SkUnichar ch) {
    // Common 1-kana verb/adjective okurigana before particles or plain endings
    switch (ch) {
        case U'い': case U'う': case U'く': case U'ぐ': case U'す': case U'つ':
        case U'ぬ': case U'ぶ': case U'む': case U'る':
        case U'き': case U'ぎ': case U'し': case U'じ': case U'ち': case U'び':
        case U'み': case U'り':
        case U'え': case U'け': case U'げ': case U'せ': case U'て': case U'で':
        case U'ね': case U'べ': case U'め': case U'れ':
        case U'っ': case U'ん': case U'た': case U'だ': case U'ば':
            return true;
        default:
            return false;
    }
}

void SegmentJapanese(const std::vector<BudouXSegmenter::CodepointSpan>& cps,
                     std::vector<bool>& allow) {
    const size_t n = cps.size();
    size_t i = 0;
    while (i < n) {
        const SkUnichar ch = cps[i].codepoint;
        if (IsWhitespaceOrControl(ch)) {
            ++i;
            continue;
        }

        // Consume any leading opening punctuation and attach to the phrase that follows.
        size_t phraseStart = i;
        while (i < n && IsOpeningPunct(cps[i].codepoint)) {
            if (i > phraseStart) {
                allow[i] = false;
            }
            ++i;
        }
        if (i > phraseStart && i < n) {
            allow[i] = false;
        }
        if (i >= n) {
            break;
        }

        // Match content stem:
        // 1. Katakana compound (including prolonged sound mark and middle dot inside katakana)
        // 2. Kanji stem (plus counter ヶ/ヵ inside kanji like 一ヶ月)
        // 3. Alphanumeric token (e.g., "Google" in "Googleの")
        // 4. Hiragana demonstrative / word starter or hiragana stem
        if (IsKatakana(cps[i].codepoint)) {
            ++i;
            while (i < n && (IsKatakana(cps[i].codepoint) ||
                             (IsMiddleDot(cps[i].codepoint) && i + 1 < n &&
                              IsKatakana(cps[i + 1].codepoint)))) {
                allow[i] = false;
                ++i;
            }
        } else if (IsHan(cps[i].codepoint) || IsDigitOrChineseNumeral(cps[i].codepoint)) {
            const bool startedDigit = IsDigitOrChineseNumeral(cps[i].codepoint);
            ++i;
            while (i < n) {
                const SkUnichar cur = cps[i].codepoint;
                if (IsHan(cur) || (startedDigit && IsDigitOrChineseNumeral(cur))) {
                    allow[i] = false;
                    ++i;
                } else if ((cur == U'ヶ' || cur == U'ヵ') && i + 1 < n && IsHan(cps[i + 1].codepoint)) {
                    allow[i] = false;
                    ++i;
                } else {
                    break;
                }
            }
        } else if (IsAlnumLike(cps[i].codepoint)) {
            ++i;
            while (i < n && IsAlnumLike(cps[i].codepoint)) {
                allow[i] = false;
                ++i;
            }
        } else if (IsHiragana(cps[i].codepoint)) {
            const size_t starterLen = MatchLongest(
                    cps, i, kJaHiraganaStarters, std::size(kJaHiraganaStarters));
            if (starterLen > 0) {
                for (size_t k = 1; k < starterLen; ++k) {
                    allow[i + k] = false;
                }
                i += starterLen;
                // Demonstratives like この/その/あの/どの/いい break before the following noun
                // (or consume trailing closing punctuation).
                while (i < n && IsClosingPunct(cps[i].codepoint)) {
                    allow[i] = false;
                    ++i;
                }
                if (i < n && !IsWhitespaceOrControl(cps[i].codepoint)) {
                    allow[i] = true;
                }
                continue;
            }
            // Generic hiragana word stem: consume up to an auxiliary/particle or non-hiragana.
            ++i;
            while (i < n && IsHiragana(cps[i].codepoint)) {
                if (MatchLongest(cps, i, kJaAuxiliaries, std::size(kJaAuxiliaries)) > 0 ||
                    MatchLongest(cps, i, kJaParticles, std::size(kJaParticles)) > 0) {
                    break;
                }
                allow[i] = false;
                ++i;
            }
        } else {
            ++i;
            continue;
        }

        // After a Kanji stem, consume okurigana + auxiliary chain.
        // Example: 新 + しい, 食 + べています, 行 + った, 書 + きませんでした.
        bool progressed = true;
        while (i < n && IsHiragana(cps[i].codepoint) && progressed) {
            progressed = false;
            const size_t auxLen = MatchLongest(
                    cps, i, kJaAuxiliaries, std::size(kJaAuxiliaries));
            if (auxLen > 0) {
                for (size_t k = 0; k < auxLen; ++k) {
                    allow[i + k] = false;
                }
                i += auxLen;
                progressed = true;
                continue;
            }
            // If not starting a standalone particle right after stem, consume okurigana kana.
            const size_t partLen = MatchLongest(
                    cps, i, kJaParticles, std::size(kJaParticles));
            if (partLen == 0 && (IsJaSingleOkurigana(cps[i].codepoint) ||
                                 IsSmallKanaOrProlongedOrIteration(cps[i].codepoint))) {
                allow[i] = false;
                ++i;
                progressed = true;
            } else if (partLen == 1 && (cps[i].codepoint == U'て' || cps[i].codepoint == U'で' ||
                                        cps[i].codepoint == U'た' || cps[i].codepoint == U'だ') &&
                       i > 0 && (IsHan(cps[i - 1].codepoint) || IsJaSingleOkurigana(cps[i - 1].codepoint))) {
                // Conjugated verb te/ta form (e.g. 読んで, 見て, 行った)
                allow[i] = false;
                ++i;
                // Stop after te-form before subsidiary verbs like みる / ください so
                // long chains can break cleanly between 読んで | みてください, while keeping
                // ている / てある / ておく attached via kJaAuxiliaries above!
                break;
            }
        }

        // Consume chained particles (e.g., は, が, を, に, で, の, から, には, ですね, ますよ).
        while (i < n && IsHiragana(cps[i].codepoint)) {
            const size_t partLen = MatchLongest(
                    cps, i, kJaParticles, std::size(kJaParticles));
            if (partLen > 0) {
                // Guard against eating a hiragana starter like この/その/これ/それ when 'の' or 'は'
                // was already consumed!
                if (i > 0 && IsHiragana(cps[i - 1].codepoint) &&
                    MatchLongest(cps, i, kJaHiraganaStarters, std::size(kJaHiraganaStarters)) >= 2) {
                    break;
                }
                for (size_t k = 0; k < partLen; ++k) {
                    allow[i + k] = false;
                }
                i += partLen;
                // Check for copula/polite suffix after particle (e.g. ですね, ですよ, ですか, なのか)
                const size_t postAux = MatchLongest(
                        cps, i, kJaAuxiliaries, std::size(kJaAuxiliaries));
                if (postAux > 0) {
                    for (size_t k = 0; k < postAux; ++k) {
                        allow[i + k] = false;
                    }
                    i += postAux;
                }
            } else {
                break;
            }
        }

        // Attach any trailing closing punctuation / small kana / prolonged marks.
        while (i < n && (IsClosingPunct(cps[i].codepoint) ||
                         IsSmallKanaOrProlongedOrIteration(cps[i].codepoint))) {
            allow[i] = false;
            ++i;
        }

        // Phrase complete! Next non-whitespace token starts a new phrase.
        if (i < n && !IsWhitespaceOrControl(cps[i].codepoint)) {
            allow[i] = true;
        }
    }
}

bool IsZhClassifier(SkUnichar ch) {
    switch (ch) {
        case U'个': case U'個': case U'次': case U'年': case U'月': case U'日':
        case U'天': case U'号': case U'號': case U'名': case U'位': case U'种':
        case U'種': case U'条': case U'條': case U'件': case U'本': case U'张':
        case U'張': case U'块': case U'塊': case U'家': case U'只': case U'隻':
        case U'匹': case U'辆': case U'輛': case U'台': case U'臺': case U'套':
        case U'双': case U'雙': case U'杯': case U'碗': case U'瓶': case U'篇':
        case U'章': case U'页': case U'頁': case U'秒': case U'分': case U'点':
        case U'點': case U'岁': case U'歲': case U'元': case U'层': case U'層':
        case U'级': case U'級': case U'段': case U'步': case U'句': case U'行':
            return true;
        default:
            return false;
    }
}

bool IsZhSuffixParticle(SkUnichar ch) {
    switch (ch) {
        case U'的': case U'了': case U'着': case U'著': case U'过': case U'過':
        case U'们': case U'們': case U'地': case U'得': case U'吗': case U'嗎':
        case U'呢': case U'吧': case U'啊': case U'呀': case U'哇': case U'哦':
        case U'嘛': case U'啦':
            return true;
        default:
            return false;
    }
}

bool IsZhPrefix(SkUnichar ch) {
    switch (ch) {
        case U'第': case U'不': case U'非': case U'超': case U'微': case U'总':
        case U'總': case U'副': case U'老': case U'小': case U'阿': case U'没':
        case U'沒': case U'无': case U'無': case U'最': case U'很': case U'太':
        case U'更': case U'真':
            return true;
        default:
            return false;
    }
}

bool IsZhBreakBeforeSingle(SkUnichar ch) {
    switch (ch) {
        case U'在': case U'从': case U'從': case U'向': case U'往': case U'对':
        case U'對': case U'把': case U'被': case U'给': case U'給': case U'和':
        case U'与': case U'與': case U'或': case U'但': case U'而': case U'到':
        case U'为': case U'為': case U'以': case U'按': case U'比':
            return true;
        default:
            return false;
    }
}

bool IsZhAttachPreposition(SkUnichar ch) {
    switch (ch) {
        case U'在': case U'从': case U'從': case U'向': case U'对': case U'對':
        case U'把': case U'被': case U'给': case U'給':
            return true;
        default:
            return false;
    }
}

// Common Chinese multi-character compounds & function words (Simplified & Traditional)
constexpr std::u32string_view kZhCompounds[] = {
    U"为什么", U"為什麼", U"怎么样", U"怎麼樣", U"能不能", U"可以不",
    U"我们", U"我們", U"你们", U"你們", U"他们", U"他們", U"她们", U"她們", U"它们", U"它們",
    U"自己", U"大家", U"这个", U"這個", U"那个", U"那個", U"这些", U"這些", U"那些",
    U"这里", U"這裡", U"那里", U"那裡", U"什么", U"什麼", U"怎么", U"怎麼", U"哪里", U"哪裡",
    U"因为", U"因為", U"所以", U"如果", U"虽然", U"雖然", U"但是", U"而且", U"不过", U"不過",
    U"然后", U"然後", U"或者", U"还是", U"還是", U"以及", U"并且", U"並且",
    U"已经", U"已經", U"正在", U"可以", U"能够", U"能夠", U"应该", U"應該", U"需要", U"必须",
    U"今天", U"明天", U"昨天", U"现在", U"現在", U"时间", U"時間", U"时候", U"時候",
    U"地方", U"东西", U"東西", U"问题", U"問題", U"工作", U"生活", U"世界", U"中国", U"中國",
    U"日本", U"文本", U"排版", U"系统", U"系統", U"功能", U"游戏", U"遊戲", U"角色", U"故事",
    U"画面", U"畫面", U"渲染", U"引擎", U"字体", U"字體", U"设计", U"設計", U"开发", U"開發",
    U"测试", U"測試", U"支持", U"自动", U"自動", U"换行", U"換行", U"短语", U"短語",
    U"分词", U"分詞", U"效果", U"非常", U"一起", U"公园", U"公園", U"散步", U"天气", U"天氣",
    U"喜欢", U"喜歡", U"学习", U"學習", U"研究", U"技术", U"技術", U"文字", U"布局", U"佈局",
};

void SegmentChinese(const std::vector<BudouXSegmenter::CodepointSpan>& cps,
                    std::vector<bool>& allow) {
    const size_t n = cps.size();
    size_t i = 0;
    while (i < n) {
        const SkUnichar ch = cps[i].codepoint;
        if (IsWhitespaceOrControl(ch)) {
            ++i;
            continue;
        }

        // Attach leading opening punctuation
        size_t phraseStart = i;
        while (i < n && IsOpeningPunct(cps[i].codepoint)) {
            if (i > phraseStart) {
                allow[i] = false;
            }
            ++i;
        }
        if (i > phraseStart && i < n) {
            allow[i] = false;
        }
        if (i >= n) {
            break;
        }

        // Attach single-char preposition (在/从/向/对/把/被) or prefix (第/不/非/超/最/很/小/老)
        // to the following word so prepositions/prefixes are not orphaned at line end.
        while (i < n && (IsZhPrefix(cps[i].codepoint) || IsZhAttachPreposition(cps[i].codepoint))) {
            ++i;
            if (i < n && !IsWhitespaceOrControl(cps[i].codepoint) && !IsClosingPunct(cps[i].codepoint)) {
                allow[i] = false;
            } else {
                break;
            }
            // Only chain prefixes (e.g. 最不, 很不, 第一), not preposition+preposition
            if (!IsZhPrefix(cps[i - 1].codepoint)) {
                break;
            }
        }
        if (i >= n) {
            break;
        }

        // Numbers + Classifier (e.g. 三个, 2026年, 第一名, 100块)
        if (IsDigitOrChineseNumeral(cps[i].codepoint)) {
            ++i;
            while (i < n && IsDigitOrChineseNumeral(cps[i].codepoint)) {
                allow[i] = false;
                ++i;
            }
            if (i < n && IsZhClassifier(cps[i].codepoint)) {
                allow[i] = false;
                ++i;
            }
        } else if (IsAlnumLike(cps[i].codepoint)) {
            ++i;
            while (i < n && IsAlnumLike(cps[i].codepoint)) {
                allow[i] = false;
                ++i;
            }
        } else if (IsHan(cps[i].codepoint)) {
            const size_t compLen = MatchLongest(
                    cps, i, kZhCompounds, std::size(kZhCompounds));
            if (compLen > 0) {
                for (size_t k = 1; k < compLen; ++k) {
                    allow[i + k] = false;
                }
                i += compLen;
            } else if (IsZhBreakBeforeSingle(cps[i].codepoint)) {
                // Standalone conjunction like 和 / 与 / 或 / 但 / 而
                ++i;
            } else {
                // Group 2 Han characters as a disyllabic compound unless the second character
                // starts a known compound, prefix, preposition/conjunction, or number+classifier.
                ++i;
                if (i < n && IsHan(cps[i].codepoint) &&
                    !IsZhSuffixParticle(cps[i].codepoint) &&
                    !IsZhPrefix(cps[i].codepoint) &&
                    !IsZhBreakBeforeSingle(cps[i].codepoint) &&
                    !(IsDigitOrChineseNumeral(cps[i].codepoint) && i + 1 < n &&
                      IsZhClassifier(cps[i + 1].codepoint)) &&
                    MatchLongest(cps, i, kZhCompounds, std::size(kZhCompounds)) == 0) {
                    allow[i] = false;
                    ++i;
                }
            }
        } else {
            ++i;
            continue;
        }

        // Attach trailing suffix particles (的, 了, 着, 过, 们, 地, 得, 吗, 呢, 吧, 啊)
        while (i < n && IsZhSuffixParticle(cps[i].codepoint)) {
            allow[i] = false;
            ++i;
        }

        // Attach trailing closing punctuation
        while (i < n && IsClosingPunct(cps[i].codepoint)) {
            allow[i] = false;
            ++i;
        }

        if (i < n && !IsWhitespaceOrControl(cps[i].codepoint)) {
            allow[i] = true;
        }
    }
}

bool LocaleStartsWith(std::string_view locale, std::string_view prefix) {
    if (locale.size() < prefix.size()) {
        return false;
    }
    for (size_t i = 0; i < prefix.size(); ++i) {
        if (std::tolower(static_cast<unsigned char>(locale[i])) !=
            std::tolower(static_cast<unsigned char>(prefix[i]))) {
            return false;
        }
    }
    return true;
}

}  // namespace

std::vector<bool> BudouXSegmenter::computePhraseBoundaries(
        const std::vector<CodepointSpan>& cps, std::string_view localeHint) {
    std::vector<bool> allow(cps.size(), true);
    if (cps.empty()) {
        return allow;
    }
    allow[0] = false;

    bool hasKana = false;
    bool hasHan = false;
    for (const auto& cp : cps) {
        if (IsHiragana(cp.codepoint) || IsKatakana(cp.codepoint)) {
            hasKana = true;
        } else if (IsHan(cp.codepoint)) {
            hasHan = true;
        }
    }

    if (!hasKana && !hasHan) {
        return allow;
    }

    const bool preferChinese = !hasKana && (LocaleStartsWith(localeHint, "zh") || hasHan);
    const bool preferJapanese = hasKana || LocaleStartsWith(localeHint, "ja");
    if (preferJapanese && !(!hasKana && LocaleStartsWith(localeHint, "zh"))) {
        SegmentJapanese(cps, allow);
    } else if (preferChinese) {
        SegmentChinese(cps, allow);
    }

    // Final safety pass: never break right after opening punctuation or right before closing
    // punctuation / small kana / prolonged marks / iteration marks.
    for (size_t i = 1; i < cps.size(); ++i) {
        if (IsOpeningPunct(cps[i - 1].codepoint) ||
            IsClosingPunct(cps[i].codepoint) ||
            IsSmallKanaOrProlongedOrIteration(cps[i].codepoint)) {
            allow[i] = false;
        }
    }

    return allow;
}

}  // namespace textlayout
}  // namespace skia
