#include <Milestro/game/milestro_game_interface.h>
#include "Milestro/skia/Font.h"
#include "Milestro/skia/FontRegistry.h"
#include "milestro_game_retcode.h"
#include "Milestro/skia/textlayout/FontCollection.h"
#include "milestro_game_skia_fontfamilytokens.h"
#include <include/core/SkFontMgr.h>
#include <include/core/SkTypeface.h>
#include <algorithm>
#include <cmath>
#include <limits>
#include <string>
#include <utility>
#include <vector>

extern "C" {
// Keep the existing FontRegistry C ABI while TextLayout FontCollection owns resolution policy.
int64_t MilestroSkiaFontRegistryResolveTypeface(milestro::skia::Font *&ret,
                                        uint8_t *family,
                                        uint64_t familySize,
                                        int32_t weight,
                                        float size,
                                        int32_t fallbackToSystem) try {
    std::string familyName;
    if (family != nullptr && familySize > 0) {
        familyName.assign(reinterpret_cast<const char *>(family), static_cast<size_t>(familySize));
    }

    std::vector<milestro::skia::FontFamilyToken> families;
    if (!familyName.empty()) {
        families.emplace_back(milestro::skia::FontFamilyToken::Bare(std::move(familyName)));
    }

    auto fontCollection = milestro::skia::textlayout::GetFontCollection();
    ret = fontCollection->ResolveFont(families, weight, size, fallbackToSystem != 0).release();
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaFontRegistryResolveTypefaceFromFamilies(milestro::skia::Font *&ret,
                                                            uint8_t **families,
                                                            uint32_t familyCount,
                                                            int32_t weight,
                                                            float size,
                                                            int32_t fallbackToSystem) try {
    auto fontCollection = milestro::skia::textlayout::GetFontCollection();
    ret = fontCollection->ResolveFont(ReadBareFamilyTokens(families, familyCount),
                                      weight,
                                      size,
                                      fallbackToSystem != 0).release();
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaFontRegistryResolveTypefaceFromFamilyTokens(milestro::skia::Font *&ret,
                                                                uint8_t **families,
                                                                int32_t *familyKinds,
                                                                uint32_t familyCount,
                                                                int32_t weight,
                                                                float size,
                                                                int32_t fallbackToSystem) try {
    auto fontCollection = milestro::skia::textlayout::GetFontCollection();
    ret = fontCollection->ResolveFont(ReadFamilyTokens(families, familyKinds, familyCount),
                                      weight,
                                      size,
                                      fallbackToSystem != 0).release();
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaFontRegistryResetFontFamilyKeywordMappings() try {
    auto fontCollection = milestro::skia::textlayout::GetFontCollection();
    fontCollection->ClearFontFamilyKeywordMappings();
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaFontRegistryReplaceFontFamilyKeywordMappings(uint8_t **keywords,
                                                               uint64_t *keywordSizes,
                                                               uint8_t **families,
                                                               int32_t *familyKinds,
                                                               uint32_t *familyCounts,
                                                               uint32_t mappingCount) try {
    if (mappingCount > 0 && (keywords == nullptr || keywordSizes == nullptr || familyCounts == nullptr)) {
        return MILESTRO_API_RET_FAILED;
    }
    milestro::skia::FontFamilyKeywordMap mappings;
    size_t offset = 0;
    for (uint32_t index = 0; index < mappingCount; ++index) {
        auto count = familyCounts[index];
        if (keywords[index] == nullptr || (count > 0 && (families == nullptr || familyKinds == nullptr))) {
            return MILESTRO_API_RET_FAILED;
        }
        mappings.SetUserMapping(std::string(reinterpret_cast<const char *>(keywords[index]), keywordSizes[index]),
                               ReadFamilyTokens(count == 0 ? nullptr : families + offset,
                                                count == 0 ? nullptr : familyKinds + offset, count));
        offset += count;
    }
    milestro::skia::textlayout::GetFontCollection()->ReplaceFontFamilyKeywordMappings(std::move(mappings));
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaFontRegistrySetFontFamilyKeywordMapping(uint8_t *keyword,
                                                            uint64_t keywordSize,
                                                            uint8_t **families,
                                                            int32_t *familyKinds,
                                                            uint32_t familyCount) try {
    std::string keywordName;
    if (keyword != nullptr && keywordSize > 0) {
        keywordName.assign(reinterpret_cast<const char *>(keyword), static_cast<size_t>(keywordSize));
    }

    auto fontCollection = milestro::skia::textlayout::GetFontCollection();
    fontCollection->SetFontFamilyKeywordMapping(std::move(keywordName),
                                                ReadFamilyTokens(families, familyKinds, familyCount));
    return MILESTRO_API_RET_OK;
} catch (...) {
    return MILESTRO_API_RET_FAILED;
}

int64_t MilestroSkiaFontRegistryRegisterFontFromFile(uint8_t *path, uint64_t pathSize) {
    std::string pathString;
    if (path != nullptr && pathSize > 0) {
        pathString.assign(reinterpret_cast<const char *>(path), static_cast<size_t>(pathSize));
    }

    auto fontRegistry = milestro::skia::GetFontRegistry();
    const auto result = fontRegistry->RegisterFontFromFile(pathString.c_str());
    if (result != milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed) {
        milestro::skia::textlayout::GetFontCollection()->clearCaches();
    }
    return static_cast<int64_t>(result);
}

int64_t MilestroSkiaFontRegistryRegisterFontFromMemory(uint8_t *data,
                                                       uint64_t dataSize,
                                                       uint8_t *alias,
                                                       uint64_t aliasSize) try {
    if (data == nullptr || dataSize == 0 || dataSize > static_cast<uint64_t>(std::numeric_limits<size_t>::max())) {
        return static_cast<int64_t>(milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed);
    }

    std::string aliasString;
    if (alias != nullptr && aliasSize > 0) {
        aliasString.assign(reinterpret_cast<const char *>(alias), static_cast<size_t>(aliasSize));
    }

    auto fontRegistry = milestro::skia::GetFontRegistry();
    const auto result = fontRegistry->RegisterFontFromMemory(data, static_cast<size_t>(dataSize), aliasString.c_str());
    if (result != milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed) {
        milestro::skia::textlayout::GetFontCollection()->clearCaches();
    }
    return static_cast<int64_t>(result);
} catch (...) {
    return static_cast<int64_t>(milestro::skia::MilestroRegisteredFontMgr::RegisterResult::Failed);
}

int64_t MilestroSkiaFontRegistryGetRegisteredFontFamilyList(milestro::skia::MilestroFontFamilyList *&ret) {
    auto fontRegistry = milestro::skia::GetFontRegistry();
    ret = new milestro::skia::MilestroFontFamilyList(fontRegistry->GetRegisteredFontFamilies());
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFamilyListDestroy(milestro::skia::MilestroFontFamilyList *&ret) {
    if (ret == nullptr) {
        return MILESTRO_API_RET_OK;
    }
    delete ret;
    ret = nullptr;
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFamilyListGetSize(milestro::skia::MilestroFontFamilyList *list,
                                          uint64_t &size) {
    size = list->Size();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFamilyListRefElementAt(milestro::skia::MilestroFontFamilyList *list,
                                               milestro::skia::MilestroFontFamilyInfo *&ret,
                                               uint64_t index) {
    ret = list->At(index);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFamilyListGetElementAt(milestro::skia::MilestroFontFamilyList *list,
                                               milestro::skia::MilestroFontFamilyInfo *&ret,
                                               uint64_t index) {
    ret = new milestro::skia::MilestroFontFamilyInfo(list->Get(index));
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFamilyInfoDestroy(milestro::skia::MilestroFontFamilyInfo *&ret) {
    if (ret == nullptr) {
        return MILESTRO_API_RET_OK;
    }
    delete ret;
    ret = nullptr;
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFamilyInfoGetName(milestro::skia::MilestroFontFamilyInfo *ret,
                                          uint8_t *&ptr,
                                          uint64_t &size) {
    ptr = reinterpret_cast<uint8_t *>(ret->name.data());
    size = ret->name.size();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontRegistryGetRegisteredFontFaceList(milestro::skia::MilestroFontFaceList *&ret) {
    auto fontRegistry = milestro::skia::GetFontRegistry();
    ret = new milestro::skia::MilestroFontFaceList(fontRegistry->GetRegisteredFontFaces());
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFaceListDestroy(milestro::skia::MilestroFontFaceList *&ret) {
    if (ret == nullptr) {
        return MILESTRO_API_RET_OK;
    }
    delete ret;
    ret = nullptr;
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFaceListGetSize(milestro::skia::MilestroFontFaceList *list,
                                        uint64_t &size) {
    size = list->Size();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFaceListRefElementAt(milestro::skia::MilestroFontFaceList *list,
                                             milestro::skia::MilestroFontFaceInfo *&ret,
                                             uint64_t index) {
    ret = list->At(index);
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFaceListGetElementAt(milestro::skia::MilestroFontFaceList *list,
                                             milestro::skia::MilestroFontFaceInfo *&ret,
                                             uint64_t index) {
    ret = new milestro::skia::MilestroFontFaceInfo(list->Get(index));
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFaceInfoDestroy(milestro::skia::MilestroFontFaceInfo *&ret) {
    if (ret == nullptr) {
        return MILESTRO_API_RET_OK;
    }
    delete ret;
    ret = nullptr;
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFaceInfoGetSourcePath(milestro::skia::MilestroFontFaceInfo *ret,
                                              uint8_t *&ptr,
                                              uint64_t &size) {
    ptr = reinterpret_cast<uint8_t *>(ret->sourcePath.data());
    size = ret->sourcePath.size();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFaceInfoGetFamilyName(milestro::skia::MilestroFontFaceInfo *ret,
                                              uint8_t *&ptr,
                                              uint64_t &size) {
    ptr = reinterpret_cast<uint8_t *>(ret->familyName.data());
    size = ret->familyName.size();
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFaceInfoGetFaceIndex(milestro::skia::MilestroFontFaceInfo *ret,
                                             int32_t &value) {
    value = ret->faceIndex;
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFaceInfoGetInstanceIndex(milestro::skia::MilestroFontFaceInfo *ret,
                                                 int32_t &value) {
    value = ret->instanceIndex;
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFaceInfoGetPackedIndex(milestro::skia::MilestroFontFaceInfo *ret,
                                               int32_t &value) {
    value = ret->packedIndex;
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFaceInfoGetWeight(milestro::skia::MilestroFontFaceInfo *ret,
                                          int32_t &value) {
    value = ret->weight;
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFaceInfoGetWidth(milestro::skia::MilestroFontFaceInfo *ret,
                                         int32_t &value) {
    value = ret->width;
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFaceInfoGetSlant(milestro::skia::MilestroFontFaceInfo *ret,
                                         int32_t &value) {
    value = ret->slant;
    return MILESTRO_API_RET_OK;
}

int64_t MilestroSkiaFontFaceInfoGetFixedPitch(milestro::skia::MilestroFontFaceInfo *ret,
                                              int32_t &value) {
    value = ret->fixedPitch ? 1 : 0;
    return MILESTRO_API_RET_OK;
}
}
