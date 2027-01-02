#include "../../../include/Milestro/skia/unicode/Unicode.h"
#include "Milestro/game/milestro_game_interface.h"
#include "Milestro/game/milestro_game_model.h"
#include "Milestro/game/milestro_game_retcode.h"
#include "include/core/SkString.h"
#include "modules/skunicode/include/SkUnicode.h"
#include <algorithm>
#include <cstring>
#include <filesystem>
#include <fstream>
#include <gtest/gtest.h>
#include <iostream>
#include <memory>
#include <unicode/icudataver.h>
#include <unicode/uchar.h>
#include <unicode/udata.h>
#include <unicode/uloc.h>
#include <unicode/uversion.h>
#include <vector>

namespace fs = std::filesystem;

class IcuTest : public ::testing::Test {
protected:
    struct alignas(16) AlignedBlock {
        uint8_t bytes[16];
    };
    inline static std::vector<AlignedBlock> icudtlAlignedData;

    static void SetUpTestSuite() {
        std::ifstream icudtl(MILESTRO_TEST_ICUDTL_PATH, std::ios::binary | std::ios::ate);
        ASSERT_TRUE(icudtl.is_open()) << MILESTRO_TEST_ICUDTL_PATH;
        const std::streampos endPos = icudtl.tellg();
        ASSERT_GT(endPos, 0);
        const auto length = static_cast<size_t>(endPos);
        icudtlAlignedData.resize((length + sizeof(AlignedBlock) - 1) / sizeof(AlignedBlock));
        icudtl.seekg(0);
        icudtl.read(reinterpret_cast<char*>(icudtlAlignedData.data()), static_cast<std::streamsize>(length));
        ASSERT_TRUE(icudtl.good());
        ASSERT_EQ(MilestroCopyAndLoadICU(reinterpret_cast<uint8_t*>(icudtlAlignedData.data()), length, nullptr),
                  MILESTRO_API_RET_OK);
        UErrorCode status = U_ZERO_ERROR;
        udata_setCommonData(icudtlAlignedData.data(), &status);
        ASSERT_TRUE(U_SUCCESS(status)) << u_errorName(status);
    }

    void SetUp() override {
    }

    void TearDown() override {
    }
};

TEST_F(IcuTest, CollationPinyinTest) {
    milestro::unicode::StringComparator* col = nullptr;
    ASSERT_EQ(MilestroStringComparatorCreate(col, reinterpret_cast<uint8_t*>(const_cast<char*>("zh-CN@collation=pinyin"))),
              MILESTRO_API_RET_OK);

    int32_t result = 0;
    EXPECT_EQ(MilestroStringComparatorCompare(col, result, reinterpret_cast<uint8_t*>(const_cast<char*>("你")),
                                            reinterpret_cast<uint8_t*>(const_cast<char*>("我"))),
              MILESTRO_API_RET_OK);
    EXPECT_LE(result, 0);
    EXPECT_EQ(MilestroStringComparatorCompare(col, result, reinterpret_cast<uint8_t*>(const_cast<char*>("我")),
                                            reinterpret_cast<uint8_t*>(const_cast<char*>("他"))),
              MILESTRO_API_RET_OK);
    EXPECT_GE(result, 0);
    EXPECT_EQ(MilestroStringComparatorDestroy(col), MILESTRO_API_RET_OK);
}

TEST_F(IcuTest, CollationZhuyinTest) {
    milestro::unicode::StringComparator* col = nullptr;
    ASSERT_EQ(MilestroStringComparatorCreate(col, reinterpret_cast<uint8_t*>(const_cast<char*>("zh-TW@collation=zhuyin"))),
              MILESTRO_API_RET_OK);

    int32_t result = 0;
    EXPECT_EQ(MilestroStringComparatorCompare(col, result, reinterpret_cast<uint8_t*>(const_cast<char*>("譁眾取寵")),
                                            reinterpret_cast<uint8_t*>(const_cast<char*>("至高無上"))),
              MILESTRO_API_RET_OK);
    EXPECT_LE(result, 0);
    EXPECT_EQ(MilestroStringComparatorCompare(col, result, reinterpret_cast<uint8_t*>(const_cast<char*>("色彩缤纷")),
                                            reinterpret_cast<uint8_t*>(const_cast<char*>("博览群书"))),
              MILESTRO_API_RET_OK);
    EXPECT_GE(result, 0);
    EXPECT_EQ(MilestroStringComparatorDestroy(col), MILESTRO_API_RET_OK);
}

TEST_F(IcuTest, CaseMappingUsesFullLocaleAwareMappings) {
    auto asBytes = [](const char* text) {
        return reinterpret_cast<uint8_t*>(const_cast<char*>(text));
    };
    auto readBytes = [](milestro::game::model::BytesWrapper* value) {
        return std::string(reinterpret_cast<char*>(value->GetPtr()), value->GetSize());
    };

    milestro::game::model::BytesWrapper* upper = nullptr;
    ASSERT_EQ(MilestroUnicodeCaseMapToUpper(upper, asBytes("en"), asBytes("Straße")),
              MILESTRO_API_RET_OK);
    std::unique_ptr<milestro::game::model::BytesWrapper> upperOwner(upper);
    EXPECT_EQ(readBytes(upper), "STRASSE");

    milestro::game::model::BytesWrapper* lower = nullptr;
    ASSERT_EQ(MilestroUnicodeCaseMapToLower(lower, asBytes("en"), asBytes("İ")),
              MILESTRO_API_RET_OK);
    std::unique_ptr<milestro::game::model::BytesWrapper> lowerOwner(lower);
    EXPECT_EQ(readBytes(lower), "i̇");

    milestro::game::model::BytesWrapper* turkishUpper = nullptr;
    ASSERT_EQ(MilestroUnicodeCaseMapToUpper(turkishUpper, asBytes("tr"), asBytes("istanbul")),
              MILESTRO_API_RET_OK);
    std::unique_ptr<milestro::game::model::BytesWrapper> turkishUpperOwner(turkishUpper);
    EXPECT_EQ(readBytes(turkishUpper), "İSTANBUL");
}

TEST_F(IcuTest, SkUnicodeProviderUsesIcuBreakIterator) {
    auto provider = milestro::skia::GetUnicodeProvider();
    ASSERT_NE(provider, nullptr);

    auto unicode = provider->unwrap();
    ASSERT_NE(unicode, nullptr);
    EXPECT_TRUE(unicode->isWhitespace(' '));

    SkString upper = unicode->toUpper(SkString("istanbul"), "tr");
    EXPECT_STREQ(upper.c_str(), "İSTANBUL");

    auto iterator = unicode->makeBreakIterator("en-US", SkUnicode::BreakType::kWords);
    ASSERT_NE(iterator, nullptr);
    const char text[] = "hello world";
    ASSERT_TRUE(iterator->setText(text, static_cast<int>(std::char_traits<char>::length(text))));
    EXPECT_EQ(iterator->first(), 0);
    EXPECT_GT(iterator->next(), 0);
}

TEST_F(IcuTest, SkUnicodeProviderComputesArabicBidiRegions) {
    auto provider = milestro::skia::GetUnicodeProvider();
    ASSERT_NE(provider, nullptr);

    auto unicode = provider->unwrap();
    ASSERT_NE(unicode, nullptr);

    const char text[] = "abc \xD9\x85\xD8\xB1\xD8\xAD\xD8\xA8\xD8\xA7";
    std::vector<SkUnicode::BidiRegion> bidiRegions;
    ASSERT_TRUE(unicode->getBidiRegions(text,
                                        static_cast<int>(std::strlen(text)),
                                        SkUnicode::TextDirection::kLTR,
                                        &bidiRegions));

    EXPECT_GT(bidiRegions.size(), 1u);
    EXPECT_EQ(bidiRegions.front().start, 0u);
    EXPECT_EQ(bidiRegions.front().level % 2, 0);

    auto rtlRegion = std::find_if(bidiRegions.begin(),
                                  bidiRegions.end(),
                                  [](const SkUnicode::BidiRegion& region) {
                                      return region.level % 2 == 1;
                                  });
    ASSERT_NE(rtlRegion, bidiRegions.end());
    EXPECT_LT(rtlRegion->start, rtlRegion->end);
}

TEST_F(IcuTest, LoadedRuntimeAndDataMatchIcu79AndUnicode18) {
    UVersionInfo runtimeVersion = {};
    u_getVersion(runtimeVersion);
    EXPECT_EQ(runtimeVersion[0], U_ICU_VERSION_MAJOR_NUM);
    EXPECT_EQ(runtimeVersion[1], U_ICU_VERSION_MINOR_NUM);
    EXPECT_EQ(runtimeVersion[0], 79);
    EXPECT_EQ(runtimeVersion[1], 1);

    UVersionInfo dataVersion = {};
    UErrorCode dataStatus = U_ZERO_ERROR;
    u_getDataVersion(dataVersion, &dataStatus);
    ASSERT_TRUE(U_SUCCESS(dataStatus)) << u_errorName(dataStatus);
    EXPECT_EQ(dataVersion[0], runtimeVersion[0]);
    EXPECT_EQ(dataVersion[1], runtimeVersion[1]);

    UVersionInfo unicodeVersion = {};
    u_getUnicodeVersion(unicodeVersion);
    EXPECT_EQ(unicodeVersion[0], 18);
    EXPECT_EQ(unicodeVersion[1], 0);

    // Exercise Milestro's public C API on a post-Unicode-16 cased pair (U+A7CF -> U+A7CE).
    milestro::game::model::BytesWrapper* mapped = nullptr;
    ASSERT_EQ(MilestroUnicodeCaseMapToUpper(
                      mapped,
                      reinterpret_cast<uint8_t*>(const_cast<char*>("en")),
                      reinterpret_cast<uint8_t*>(const_cast<char*>("\xEA\x9F\x8F"))),
              MILESTRO_API_RET_OK);
    std::unique_ptr<milestro::game::model::BytesWrapper> mappedOwner(mapped);
    EXPECT_EQ(std::string(reinterpret_cast<char*>(mapped->GetPtr()), mapped->GetSize()), "\xEA\x9F\x8E");

    // Regression for ICU-22923 (und-Latn-RS -> sr_Latn_RS) without fork-specific patches.
    char maximized[64] = {};
    UErrorCode locStatus = U_ZERO_ERROR;
    int32_t length = uloc_addLikelySubtags("und-Latn-RS", maximized, sizeof(maximized), &locStatus);
    ASSERT_TRUE(U_SUCCESS(locStatus)) << u_errorName(locStatus);
    ASSERT_GT(length, 0);
    EXPECT_STREQ(maximized, "sr_Latn_RS");
}

int main(int argc, char **argv) {
    std::cout << "Milestro Test - Icu Collation" << std::endl;

    testing::InitGoogleTest(&argc, argv);
    return RUN_ALL_TESTS();
}
