#ifndef MILESTRO_MILESTROREGISTEREDFONTMGR_H
#define MILESTRO_MILESTROREGISTEREDFONTMGR_H

#include "include/core/SkFontArguments.h"
#include "include/core/SkFontMgr.h"
#include "include/core/SkFontParameters.h"
#include "include/core/SkFontScanner.h"
#include "include/core/SkFontStyle.h"
#include "include/core/SkRefCnt.h"
#include "include/core/SkString.h"
#include "include/core/SkTypes.h"
#include "Milestro/common/milestro_export_macros.h"
#include "FontRegistryTypes.h"
#include <cstdint>
#include <map>
#include <mutex>
#include <string>
#include <vector>
#include <src/ports/SkTypeface_FreeType.h>

class SkData;
class SkStreamAsset;
class SkTypeface;

namespace milestro::skia {

class MILESTRO_API MilestroRegisteredFontStyleSet : public SkFontStyleSet {
public:
    explicit MilestroRegisteredFontStyleSet(SkString familyName);

    /** Should only be called during the initial build phase. */
    void appendTypeface(sk_sp<SkTypeface> typeface);
    int count() override;
    void getStyle(int index, SkFontStyle *style, SkString *name) override;
    sk_sp<SkTypeface> createTypeface(int index) override;
    sk_sp<SkTypeface> matchStyle(const SkFontStyle &pattern) override;
    SkString getFamilyName();
    /** Number of resolved variable-font instances currently cached (bounded LRU). */
    size_t variationCacheSize();

private:
    using VariationAxis = SkFontParameters::Variation::Axis;
    using VariationCoordinate = SkFontArguments::VariationPosition::Coordinate;

    struct RegisteredTypeface {
        sk_sp<SkTypeface> typeface;
        sk_sp<SkTypeface> baseTypeface;
        std::string sourcePath;
        int faceIndex;
        std::vector<VariationAxis> axes;
        std::vector<VariationCoordinate> position;
    };

    struct VariationCacheKey {
        std::string sourcePath;
        int faceIndex;
        std::vector<VariationCoordinate> coordinates;
    };

    struct VariationCacheKeyLess {
        bool operator()(const VariationCacheKey& left, const VariationCacheKey& right) const;
    };

    void appendTypefaceWithVariations(sk_sp<SkTypeface> typeface,
                                      sk_sp<SkTypeface> baseTypeface,
                                      std::string sourcePath,
                                      int faceIndex,
                                      std::vector<VariationAxis> axes,
                                      std::vector<VariationCoordinate> position);

    std::vector<RegisteredTypeface> fStyles;
    struct VariationCacheEntry {
        sk_sp<SkTypeface> typeface;
        uint64_t lastUse;
    };

    // Bounded LRU so animated weight/width axes cannot grow the cache without limit.
    static constexpr size_t kMaxVariationCacheEntries = 128;

    std::map<VariationCacheKey, VariationCacheEntry, VariationCacheKeyLess> fVariationCache;
    uint64_t fVariationCacheTick = 0;
    std::mutex fVariationCacheMutex;
    SkString fFamilyName;

    friend class MilestroRegisteredFontMgr;
};

// SkFontMgr for fonts explicitly registered from Milestro asset files.
// It intentionally keeps the FreeType scanner/typeface path because it preserves
// TTC face indices and named variable-font instances across platforms.
class MILESTRO_API MilestroRegisteredFontMgr : public SkFontMgr {
public:
    enum class RegisterResult : int32_t {
        Succeed = 0,
        Duplicated = 1,
        Failed = -1,
    };

    explicit MilestroRegisteredFontMgr();

    // When memoryData is set, typefaces are backed by that buffer instead of re-opening `filename`
    // (which is then only a unique registration key).
    MilestroRegisteredFontMgr::RegisterResult registerFont(std::unique_ptr<SkStreamAsset> stream,
                                                           const SkString &filename,
                                                           sk_sp<SkData> memoryData = nullptr);
    std::vector<MilestroFontFaceInfo> getFontFaces() const;

protected:
    int onCountFamilies() const override;
    void onGetFamilyName(int index, SkString *familyName) const override;
    sk_sp<SkFontStyleSet> onCreateStyleSet(int index) const override;
    sk_sp<SkFontStyleSet> onMatchFamily(const char familyName[]) const override;
    sk_sp<SkTypeface> onMatchFamilyStyle(const char familyName[],
                                         const SkFontStyle &fontStyle) const override;
    sk_sp<SkTypeface> onMatchFamilyStyleCharacter(const char familyName[], const SkFontStyle &,
                                                  const char *bcp47[], int bcp47Count,
                                                  SkUnichar character) const override;
    sk_sp<SkTypeface> onMakeFromData(sk_sp<SkData> data, int ttcIndex) const override;
    sk_sp<SkTypeface> onMakeFromStreamIndex(std::unique_ptr<SkStreamAsset>, int ttcIndex) const override;
    sk_sp<SkTypeface> onMakeFromStreamArgs(std::unique_ptr<SkStreamAsset>, const SkFontArguments &) const override;
    sk_sp<SkTypeface> onMakeFromFile(const char path[], int ttcIndex) const override;
    sk_sp<SkTypeface> onLegacyMakeTypeface(const char familyName[], SkFontStyle style) const override;

private:
    std::unique_ptr<SkFontScanner> fScanner;
    std::vector<sk_sp<MilestroRegisteredFontStyleSet>> fFamilies;
    std::vector<MilestroFontFaceInfo> fFaces;
    std::vector<SkString> fFontRegistered;
//    std::vector<std::unique_ptr<SkStreamAsset>> fStreamHolder;
};

}

#endif //MILESTRO_MILESTROREGISTEREDFONTMGR_H
