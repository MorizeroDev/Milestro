#include "Milestro/milestro_game_interface.h"

extern "C" {

#ifdef __clang__
#pragma clang diagnostic push
#pragma clang diagnostic ignored "-Wunknown-attributes"
#endif

int64_t FrameworkBindingMilestroGetVersion (int32_t& major, int32_t& minor, int32_t& patch) {
    return MilestroGetVersion(major, minor, patch);
}

int64_t FrameworkBindingMilestroImeCancelComposition (int32_t& result) {
    return MilestroImeCancelComposition(result);
}

void * FrameworkBindingMilestroUnityRenderGetRenderEventAndDataFunc () {
    return MilestroUnityRenderGetRenderEventAndDataFunc();
}

int64_t FrameworkBindingMilestroUnityRenderGetMetalRenderEventId (int32_t& eventId) {
    return MilestroUnityRenderGetMetalRenderEventId(eventId);
}

int64_t FrameworkBindingMilestroUnityRenderGetRenderTextureEventId (int32_t graphicsBackend, int32_t& eventId) {
    return MilestroUnityRenderGetRenderTextureEventId(graphicsBackend, eventId);
}

int64_t FrameworkBindingMilestroUnityRenderGetVulkanRenderEventIds (int32_t vulkanBackend,
                                                    int32_t& firstEventId,
                                                    int32_t& secondEventId) {
    return MilestroUnityRenderGetVulkanRenderEventIds(vulkanBackend, firstEventId, secondEventId);
}

int64_t FrameworkBindingMilestroUnityRenderEnqueueSubmission (int32_t graphicsBackend,
                                              [[milize::CSharpType("IntPtr")]] void* submission) {
    return MilestroUnityRenderEnqueueSubmission(graphicsBackend, submission);
}

int64_t FrameworkBindingMilestroUnityRenderCreateDrain (int32_t graphicsBackend,
                                        int32_t vulkanBackend,
                                        uint64_t batchToken,
                                        [[milize::CSharpType("IntPtr")]] void*& drain) {
    return MilestroUnityRenderCreateDrain(graphicsBackend, vulkanBackend, batchToken, drain);
}

int64_t FrameworkBindingMilestroUnityRenderGetDrainState ([[milize::CSharpType("IntPtr")]] void* drain,
                                          int32_t& queuePopped,
                                          int32_t& completed) {
    return MilestroUnityRenderGetDrainState(drain, queuePopped, completed);
}

int64_t FrameworkBindingMilestroUnityRenderReleaseDrain ([[milize::RefType("ref")]] [[milize::CSharpType("IntPtr")]] void*& drain) {
    return MilestroUnityRenderReleaseDrain(drain);
}

int64_t FrameworkBindingMilestroUnityRenderCancelUnissuedDrain ([[milize::RefType("ref")]] [[milize::CSharpType("IntPtr")]] void*& drain) {
    return MilestroUnityRenderCancelUnissuedDrain(drain);
}

int64_t FrameworkBindingMilestroUnityRenderRecordDrawCommands (milestro::skia::PictureDrawSnapshot*& ret,
                                               [[milize::CSharpType("IntPtr")]] void* commands,
                                               int32_t commandCount) {
    return MilestroUnityRenderRecordDrawCommands(ret, commands, commandCount);
}

int64_t FrameworkBindingMilestroUnityRenderCreateVulkanTarget ([[milize::CSharpType("IntPtr")]] void* nativeTexture,
                                               int32_t width,
                                               int32_t height,
                                               int32_t vulkanBackend,
                                               uint64_t deviceEpoch,
                                               [[milize::CSharpType("IntPtr")]] void*& target,
                                               uint64_t& generation) {
    return MilestroUnityRenderCreateVulkanTarget(nativeTexture, width, height, vulkanBackend, deviceEpoch, target, generation);
}

int64_t FrameworkBindingMilestroUnityRenderDestroyVulkanTarget ([[milize::RefType("ref")]] [[milize::CSharpType("IntPtr")]] void*& target,
                           uint64_t generation,
                           uint64_t deviceEpoch,
                           int32_t& retirementPending) {
    return MilestroUnityRenderDestroyVulkanTarget(target, generation, deviceEpoch, retirementPending);
}

int64_t FrameworkBindingMilestroUnityRenderGetPayloadAbiInfo (uint32_t& abiVersion,
                                              uint64_t& layoutFingerprint,
                                              uint32_t& targetSize,
                                              uint32_t& submissionSize,
                                              uint32_t& targetEffectiveScaleOffset,
                                              uint32_t& targetDeviceEpochOffset,
                                              uint32_t& submissionTargetOffset,
                                              uint32_t& submissionCompletedOffset) {
    return MilestroUnityRenderGetPayloadAbiInfo(abiVersion, layoutFingerprint, targetSize, submissionSize, targetEffectiveScaleOffset, targetDeviceEpochOffset, submissionTargetOffset, submissionCompletedOffset);
}

int64_t FrameworkBindingMilestroUnityRenderGetDeviceEpoch (uint64_t& deviceEpoch) {
    return MilestroUnityRenderGetDeviceEpoch(deviceEpoch);
}

int64_t FrameworkBindingMilestroUnityRenderGetDiagnosticsSnapshot (uint32_t& abiVersion,
                                                   uint32_t& structSize,
                                                   uint64_t& acceptedSubmissionCount,
                                                   uint64_t& rejectedSubmissionCount,
                                                   int32_t& hasLastAcceptedSubmission,
                                                   int32_t& lastAcceptedGraphicsBackend,
                                                   int32_t& lastAcceptedRasterWidth,
                                                   int32_t& lastAcceptedRasterHeight,
                                                   float& lastAcceptedEffectiveScale,
                                                   uint64_t& lastAcceptedDeviceEpoch,
                                                   uint64_t& currentDeviceEpoch) {
    return MilestroUnityRenderGetDiagnosticsSnapshot(abiVersion, structSize, acceptedSubmissionCount, rejectedSubmissionCount, hasLastAcceptedSubmission, lastAcceptedGraphicsBackend, lastAcceptedRasterWidth, lastAcceptedRasterHeight, lastAcceptedEffectiveScale, lastAcceptedDeviceEpoch, currentDeviceEpoch);
}

int64_t FrameworkBindingMilestroUnityRenderCreateD3D12ExternalTexture (int32_t width,
                                                       int32_t height,
                                                       int32_t storageSrgb,
                                                       int32_t preferredFormat,
                                                       [[milize::CSharpType("IntPtr")]] void*& texture) {
    return MilestroUnityRenderCreateD3D12ExternalTexture(width, height, storageSrgb, preferredFormat, texture);
}

    int64_t FrameworkBindingMilestroUnityRenderDestroyD3D12ExternalTexture (
[[milize::RefType("ref")]] [[milize::CSharpType("IntPtr")]] void*& texture) {
        return MilestroUnityRenderDestroyD3D12ExternalTexture(texture);
    }

int64_t FrameworkBindingMilestroUnityRenderDestroyD3D11Target ([[milize::CSharpType("IntPtr")]] void* nativeTexture) {
    return MilestroUnityRenderDestroyD3D11Target(nativeTexture);
}

int64_t FrameworkBindingMilestroGameModelDataEnvelopDestroy ([[milize::RefType("ref")]] milestro::game::model::DataEnvelop*& ret) {
    return MilestroGameModelDataEnvelopDestroy(ret);
}

int64_t FrameworkBindingMilestroGameModelBytesWrapperCreate (milestro::game::model::BytesWrapper*& ret,
                                             [[milize::CSharpType("byte*")]] uint8_t* ptr,
                                             uint64_t size) {
    return MilestroGameModelBytesWrapperCreate(ret, ptr, size);
}

int64_t FrameworkBindingMilestroGameModelBytesWrapperCStr (milestro::game::model::BytesWrapper* ret,
                                           [[milize::CSharpType("IntPtr")]] uint8_t*& ptr,
                                           uint64_t& size) {
    return MilestroGameModelBytesWrapperCStr(ret, ptr, size);
}

int64_t FrameworkBindingMilestroGameModelNumberWrapperCreate (milestro::game::model::NumberWrapper*& ret, double number) {
    return MilestroGameModelNumberWrapperCreate(ret, number);
}

int64_t FrameworkBindingMilestroGameModelNumberWrapperValue (milestro::game::model::NumberWrapper* ret, double& value) {
    return MilestroGameModelNumberWrapperValue(ret, value);
}

int64_t FrameworkBindingMilestroSkiaFontRegistryRegisterFontFromFile ([[milize::CSharpType("byte*")]] uint8_t* path,
                                                      uint64_t pathSize) {
    return MilestroSkiaFontRegistryRegisterFontFromFile(path, pathSize);
}

int64_t FrameworkBindingMilestroSkiaFontRegistryRegisterFontFromMemory ([[milize::CSharpType("byte*")]] uint8_t* data,
                                                        uint64_t dataSize,
                                                        [[milize::CSharpType("byte*")]] uint8_t* alias,
                                                        uint64_t aliasSize) {
    return MilestroSkiaFontRegistryRegisterFontFromMemory(data, dataSize, alias, aliasSize);
}

int64_t FrameworkBindingMilestroSkiaFontRegistryGetRegisteredFontFamilyList (milestro::skia::MilestroFontFamilyList*& ret) {
    return MilestroSkiaFontRegistryGetRegisteredFontFamilyList(ret);
}

int64_t FrameworkBindingMilestroSkiaFontRegistryResolveTypeface (milestro::skia::Font*& ret,
                                                 [[milize::CSharpType("byte*")]] uint8_t* family,
                                                 uint64_t familySize,
                                                 int32_t weight,
                                                 float size,
                                                 int32_t fallbackToSystem) {
    return MilestroSkiaFontRegistryResolveTypeface(ret, family, familySize, weight, size, fallbackToSystem);
}

int64_t FrameworkBindingMilestroSkiaFontRegistryResolveTypefaceFromFamilies (milestro::skia::Font*& ret,
                                        [[milize::CSharpType("void**")]] uint8_t** families,
                                        uint32_t familyCount,
                                        int32_t weight,
                                        float size,
                                        int32_t fallbackToSystem) {
    return MilestroSkiaFontRegistryResolveTypefaceFromFamilies(ret, families, familyCount, weight, size, fallbackToSystem);
}

int64_t FrameworkBindingMilestroSkiaFontRegistryResolveTypefaceFromFamilyTokens (milestro::skia::Font*& ret,
                                            [[milize::CSharpType("void**")]] uint8_t** families,
                                            [[milize::CSharpType("int*")]] int32_t* familyKinds,
                                            uint32_t familyCount,
                                            int32_t weight,
                                            float size,
                                            int32_t fallbackToSystem) {
    return MilestroSkiaFontRegistryResolveTypefaceFromFamilyTokens(ret, families, familyKinds, familyCount, weight, size, fallbackToSystem);
}

int64_t FrameworkBindingMilestroSkiaFontRegistryResetFontFamilyKeywordMappings () {
    return MilestroSkiaFontRegistryResetFontFamilyKeywordMappings();
}

int64_t FrameworkBindingMilestroSkiaFontRegistryReplaceFontFamilyKeywordMappings ([[milize::CSharpType("void**")]] uint8_t** keywords,
                                             [[milize::CSharpType("ulong*")]] uint64_t* keywordSizes,
                                             [[milize::CSharpType("void**")]] uint8_t** families,
                                             [[milize::CSharpType("int*")]] int32_t* familyKinds,
                                             [[milize::CSharpType("uint*")]] uint32_t* familyCounts,
                                             uint32_t mappingCount) {
    return MilestroSkiaFontRegistryReplaceFontFamilyKeywordMappings(keywords, keywordSizes, families, familyKinds, familyCounts, mappingCount);
}

int64_t FrameworkBindingMilestroSkiaFontRegistrySetFontFamilyKeywordMapping ([[milize::CSharpType("byte*")]] uint8_t* keyword,
                                        uint64_t keywordSize,
                                        [[milize::CSharpType("void**")]] uint8_t** families,
                                        [[milize::CSharpType("int*")]] int32_t* familyKinds,
                                        uint32_t familyCount) {
    return MilestroSkiaFontRegistrySetFontFamilyKeywordMapping(keyword, keywordSize, families, familyKinds, familyCount);
}

int64_t FrameworkBindingMilestroSkiaFontFamilyListDestroy ([[milize::RefType("ref")]] milestro::skia::MilestroFontFamilyList*& ret) {
    return MilestroSkiaFontFamilyListDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaFontFamilyListGetSize (milestro::skia::MilestroFontFamilyList* list, uint64_t& size) {
    return MilestroSkiaFontFamilyListGetSize(list, size);
}

int64_t FrameworkBindingMilestroSkiaFontFamilyListRefElementAt (milestro::skia::MilestroFontFamilyList* list,
                                                milestro::skia::MilestroFontFamilyInfo*& ret,
                                                uint64_t index) {
    return MilestroSkiaFontFamilyListRefElementAt(list, ret, index);
}

int64_t FrameworkBindingMilestroSkiaFontFamilyListGetElementAt (milestro::skia::MilestroFontFamilyList* list,
                                                milestro::skia::MilestroFontFamilyInfo*& ret,
                                                uint64_t index) {
    return MilestroSkiaFontFamilyListGetElementAt(list, ret, index);
}

int64_t FrameworkBindingMilestroSkiaFontFamilyInfoDestroy ([[milize::RefType("ref")]] milestro::skia::MilestroFontFamilyInfo*& ret) {
    return MilestroSkiaFontFamilyInfoDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaFontFamilyInfoGetName (milestro::skia::MilestroFontFamilyInfo* ret,
                                           [[milize::CSharpType("IntPtr")]] uint8_t*& ptr,
                                           uint64_t& size) {
    return MilestroSkiaFontFamilyInfoGetName(ret, ptr, size);
}

int64_t FrameworkBindingMilestroSkiaFontRegistryGetRegisteredFontFaceList (milestro::skia::MilestroFontFaceList*& ret) {
    return MilestroSkiaFontRegistryGetRegisteredFontFaceList(ret);
}

int64_t FrameworkBindingMilestroSkiaFontFaceListDestroy ([[milize::RefType("ref")]] milestro::skia::MilestroFontFaceList*& ret) {
    return MilestroSkiaFontFaceListDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaFontFaceListGetSize (milestro::skia::MilestroFontFaceList* list, uint64_t& size) {
    return MilestroSkiaFontFaceListGetSize(list, size);
}

int64_t FrameworkBindingMilestroSkiaFontFaceListRefElementAt (milestro::skia::MilestroFontFaceList* list,
                                              milestro::skia::MilestroFontFaceInfo*& ret,
                                              uint64_t index) {
    return MilestroSkiaFontFaceListRefElementAt(list, ret, index);
}

int64_t FrameworkBindingMilestroSkiaFontFaceListGetElementAt (milestro::skia::MilestroFontFaceList* list,
                                              milestro::skia::MilestroFontFaceInfo*& ret,
                                              uint64_t index) {
    return MilestroSkiaFontFaceListGetElementAt(list, ret, index);
}

int64_t FrameworkBindingMilestroSkiaFontFaceInfoDestroy ([[milize::RefType("ref")]] milestro::skia::MilestroFontFaceInfo*& ret) {
    return MilestroSkiaFontFaceInfoDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaFontFaceInfoGetSourcePath (milestro::skia::MilestroFontFaceInfo* ret,
                                               [[milize::CSharpType("IntPtr")]] uint8_t*& ptr,
                                               uint64_t& size) {
    return MilestroSkiaFontFaceInfoGetSourcePath(ret, ptr, size);
}

int64_t FrameworkBindingMilestroSkiaFontFaceInfoGetFamilyName (milestro::skia::MilestroFontFaceInfo* ret,
                                               [[milize::CSharpType("IntPtr")]] uint8_t*& ptr,
                                               uint64_t& size) {
    return MilestroSkiaFontFaceInfoGetFamilyName(ret, ptr, size);
}

int64_t FrameworkBindingMilestroSkiaFontFaceInfoGetFaceIndex (milestro::skia::MilestroFontFaceInfo* ret, int32_t& value) {
    return MilestroSkiaFontFaceInfoGetFaceIndex(ret, value);
}

int64_t FrameworkBindingMilestroSkiaFontFaceInfoGetInstanceIndex (milestro::skia::MilestroFontFaceInfo* ret,
                                                  int32_t& value) {
    return MilestroSkiaFontFaceInfoGetInstanceIndex(ret, value);
}

int64_t FrameworkBindingMilestroSkiaFontFaceInfoGetPackedIndex (milestro::skia::MilestroFontFaceInfo* ret, int32_t& value) {
    return MilestroSkiaFontFaceInfoGetPackedIndex(ret, value);
}

int64_t FrameworkBindingMilestroSkiaFontFaceInfoGetWeight (milestro::skia::MilestroFontFaceInfo* ret, int32_t& value) {
    return MilestroSkiaFontFaceInfoGetWeight(ret, value);
}

int64_t FrameworkBindingMilestroSkiaFontFaceInfoGetWidth (milestro::skia::MilestroFontFaceInfo* ret, int32_t& value) {
    return MilestroSkiaFontFaceInfoGetWidth(ret, value);
}

int64_t FrameworkBindingMilestroSkiaFontFaceInfoGetSlant (milestro::skia::MilestroFontFaceInfo* ret, int32_t& value) {
    return MilestroSkiaFontFaceInfoGetSlant(ret, value);
}

int64_t FrameworkBindingMilestroSkiaFontFaceInfoGetFixedPitch (milestro::skia::MilestroFontFaceInfo* ret, int32_t& value) {
    return MilestroSkiaFontFaceInfoGetFixedPitch(ret, value);
}

int64_t FrameworkBindingMilestroSkiaTypefaceDestroy ([[milize::RefType("ref")]] milestro::skia::Typeface*& ret) {
    return MilestroSkiaTypefaceDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaTypefaceGetFamilyNameList (milestro::skia::Typeface* typeFace,
                                               milestro::skia::MilestroTypefaceFamilyNameList*& ret) {
    return MilestroSkiaTypefaceGetFamilyNameList(typeFace, ret);
}

    int64_t FrameworkBindingMilestroSkiaTypefaceFamilyNameListDestroy (
[[milize::RefType("ref")]] milestro::skia::MilestroTypefaceFamilyNameList*& ret) {
        return MilestroSkiaTypefaceFamilyNameListDestroy(ret);
    }

int64_t FrameworkBindingMilestroSkiaTypefaceFamilyNameListGetSize (milestro::skia::MilestroTypefaceFamilyNameList* list,
                                                   uint64_t& size) {
    return MilestroSkiaTypefaceFamilyNameListGetSize(list, size);
}

int64_t FrameworkBindingMilestroSkiaTypefaceFamilyNameListRefElementAt (milestro::skia::MilestroTypefaceFamilyNameList* list,
                                   milestro::skia::FontFamilyName*& ret,
                                   uint64_t index) {
    return MilestroSkiaTypefaceFamilyNameListRefElementAt(list, ret, index);
}

int64_t FrameworkBindingMilestroSkiaTypefaceFamilyNameListGetElementAt (milestro::skia::MilestroTypefaceFamilyNameList* list,
                                   milestro::skia::FontFamilyName*& ret,
                                   uint64_t index) {
    return MilestroSkiaTypefaceFamilyNameListGetElementAt(list, ret, index);
}

int64_t FrameworkBindingMilestroSkiaTypefaceFamilyNameDestroy ([[milize::RefType("ref")]] milestro::skia::FontFamilyName*& ret) {
    return MilestroSkiaTypefaceFamilyNameDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaTypefaceFamilyNameGetName (milestro::skia::FontFamilyName* ret,
                                               [[milize::CSharpType("IntPtr")]] uint8_t*& ptr,
                                               uint64_t& size) {
    return MilestroSkiaTypefaceFamilyNameGetName(ret, ptr, size);
}

int64_t FrameworkBindingMilestroSkiaTypefaceFamilyNameGetLanguage (milestro::skia::FontFamilyName* ret,
                                                   [[milize::CSharpType("IntPtr")]] uint8_t*& ptr,
                                                   uint64_t& size) {
    return MilestroSkiaTypefaceFamilyNameGetLanguage(ret, ptr, size);
}

int64_t FrameworkBindingMilestroSkiaFontDestroy ([[milize::RefType("ref")]] milestro::skia::Font*& ret) {
    return MilestroSkiaFontDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaFontGetPath (milestro::skia::Font* font, milestro::skia::Path*& path, uint16_t glyphId) {
    return MilestroSkiaFontGetPath(font, path, glyphId);
}

int64_t FrameworkBindingMilestroSkiaFontGetMetrics (milestro::skia::Font* font,
                                    float& ascent,
                                    float& descent,
                                    float& leading) {
    return MilestroSkiaFontGetMetrics(font, ascent, descent, leading);
}

int64_t FrameworkBindingMilestroSkiaFontMeasureText (milestro::skia::Font* font,
                                     [[milize::CSharpType("byte*")]] const uint8_t* text,
                                     uint64_t textSize,
                                     float& boundsLeft,
                                     float& boundsTop,
                                     float& boundsRight,
                                     float& boundsBottom,
                                     float& advanceX) {
    return MilestroSkiaFontMeasureText(font, text, textSize, boundsLeft, boundsTop, boundsRight, boundsBottom, advanceX);
}

int64_t FrameworkBindingMilestroSkiaTextDrawSnapshotCreate (milestro::skia::TextLineDrawSnapshot*& ret,
                                            milestro::skia::Font* font,
                                            [[milize::CSharpType("byte*")]] const uint8_t* text,
                                            uint64_t textSize,
                                            int32_t r,
                                            int32_t g,
                                            int32_t b,
                                            int32_t a) {
    return MilestroSkiaTextDrawSnapshotCreate(ret, font, text, textSize, r, g, b, a);
}

int64_t FrameworkBindingMilestroSkiaTextDrawSnapshotDestroy ([[milize::RefType("ref")]] milestro::skia::TextLineDrawSnapshot*& ret) {
    return MilestroSkiaTextDrawSnapshotDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaReusableTextDrawSnapshotCreate (milestro::skia::TextLineDrawSnapshot*& ret,
                                                    milestro::skia::Font* font,
                                                    uint64_t capacity,
                                                    int32_t r,
                                                    int32_t g,
                                                    int32_t b,
                                                    int32_t a) {
    return MilestroSkiaReusableTextDrawSnapshotCreate(ret, font, capacity, r, g, b, a);
}

int64_t FrameworkBindingMilestroSkiaReusableTextDrawSnapshotUpdateText (milestro::skia::TextLineDrawSnapshot* ret,
                                                        [[milize::CSharpType("byte*")]] const uint8_t* text,
                                                        uint64_t textSize) {
    return MilestroSkiaReusableTextDrawSnapshotUpdateText(ret, text, textSize);
}

int64_t FrameworkBindingMilestroSkiaReusableTextDrawSnapshotCopyTextFrom (milestro::skia::TextLineDrawSnapshot* ret,
                                                          milestro::skia::TextLineDrawSnapshot* source) {
    return MilestroSkiaReusableTextDrawSnapshotCopyTextFrom(ret, source);
}

int64_t FrameworkBindingMilestroSkiaReusableTextDrawSnapshotMeasureText (milestro::skia::TextLineDrawSnapshot* ret,
                                                         float& boundsLeft,
                                                         float& boundsTop,
                                                         float& boundsRight,
                                                         float& boundsBottom,
                                                         float& advanceX) {
    return MilestroSkiaReusableTextDrawSnapshotMeasureText(ret, boundsLeft, boundsTop, boundsRight, boundsBottom, advanceX);
}

int64_t FrameworkBindingMilestroSkiaReusableTextDrawSnapshotDestroy ([[milize::RefType("ref")]] milestro::skia::TextLineDrawSnapshot*& ret) {
    return MilestroSkiaReusableTextDrawSnapshotDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaPictureDrawSnapshotRetain (milestro::skia::PictureDrawSnapshot* snapshot) {
    return MilestroSkiaPictureDrawSnapshotRetain(snapshot);
}

int64_t FrameworkBindingMilestroSkiaPictureDrawSnapshotDestroy ([[milize::RefType("ref")]] milestro::skia::PictureDrawSnapshot*& ret) {
    return MilestroSkiaPictureDrawSnapshotDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaGlyphLayoutSnapshotCreateFromText (milestro::skia::TextLineDrawSnapshot* source,
                                                       milestro::skia::GlyphLayoutSnapshot*& ret) {
    return MilestroSkiaGlyphLayoutSnapshotCreateFromText(source, ret);
}

int64_t FrameworkBindingMilestroSkiaReusableTextDrawSnapshotCopyGlyphs (milestro::skia::TextLineDrawSnapshot* source,
                                                        [[milize::CSharpType("byte*")]] uint8_t* fontData,
                                                        [[milize::CSharpType("byte*")]] uint8_t* glyphData,
                                                        uint64_t capacityBytes,
                                                        uint64_t& count) {
    return MilestroSkiaReusableTextDrawSnapshotCopyGlyphs(source, fontData, glyphData, capacityBytes, count);
}

int64_t FrameworkBindingMilestroSkiaReusableTextDrawSnapshotCopyLayoutGlyphs (milestro::skia::TextLineDrawSnapshot* source,
                                         [[milize::CSharpType("byte*")]] uint8_t* glyphData,
                                         uint64_t capacityBytes,
                                         uint64_t& count) {
    return MilestroSkiaReusableTextDrawSnapshotCopyLayoutGlyphs(source, glyphData, capacityBytes, count);
}

int64_t FrameworkBindingMilestroSkiaReusableTextDrawSnapshotGetRasterBounds (milestro::skia::TextLineDrawSnapshot* source,
                                                             uint64_t index,
                                                             float scale,
                                                             float phaseX,
                                                             float phaseY,
                                                             int32_t& left,
                                                             int32_t& top,
                                                             int32_t& width,
                                                             int32_t& height) {
    return MilestroSkiaReusableTextDrawSnapshotGetRasterBounds(source, index, scale, phaseX, phaseY, left, top, width, height);
}

int64_t FrameworkBindingMilestroSkiaReusableTextDrawSnapshotRasterize (milestro::skia::TextLineDrawSnapshot* source,
                                                       uint64_t index,
                                                       float scale,
                                                       float phaseX,
                                                       float phaseY,
                                                       [[milize::CSharpType("byte*")]] uint8_t* pixels,
                                                       uint64_t capacity) {
    return MilestroSkiaReusableTextDrawSnapshotRasterize(source, index, scale, phaseX, phaseY, pixels, capacity);
}

int64_t FrameworkBindingMilestroSkiaGlyphLayoutSnapshotCreateFromParagraph (milestro::skia::textlayout::Paragraph* source,
                                                            milestro::skia::GlyphLayoutSnapshot*& ret) {
    return MilestroSkiaGlyphLayoutSnapshotCreateFromParagraph(source, ret);
}

int64_t FrameworkBindingMilestroSkiaGlyphLayoutSnapshotDestroy ([[milize::RefType("ref")]] milestro::skia::GlyphLayoutSnapshot*& ret) {
    return MilestroSkiaGlyphLayoutSnapshotDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaGlyphLayoutSnapshotGetGlyphCount (milestro::skia::GlyphLayoutSnapshot* snapshot,
                                                      uint64_t& count) {
    return MilestroSkiaGlyphLayoutSnapshotGetGlyphCount(snapshot, count);
}

int64_t FrameworkBindingMilestroSkiaGlyphLayoutSnapshotCopyGlyphs (milestro::skia::GlyphLayoutSnapshot* snapshot,
                                                   [[milize::CSharpType("byte*")]] uint8_t* data,
                                                   uint64_t capacityBytes) {
    return MilestroSkiaGlyphLayoutSnapshotCopyGlyphs(snapshot, data, capacityBytes);
}

int64_t FrameworkBindingMilestroSkiaGlyphLayoutSnapshotGetRasterBounds (milestro::skia::GlyphLayoutSnapshot* snapshot,
                                                        uint64_t index,
                                                        float scale,
                                                        float phaseX,
                                                        float phaseY,
                                                        int32_t& left,
                                                        int32_t& top,
                                                        int32_t& width,
                                                        int32_t& height) {
    return MilestroSkiaGlyphLayoutSnapshotGetRasterBounds(snapshot, index, scale, phaseX, phaseY, left, top, width, height);
}

int64_t FrameworkBindingMilestroSkiaGlyphLayoutSnapshotRasterize (milestro::skia::GlyphLayoutSnapshot* snapshot,
                                                  uint64_t index,
                                                  float scale,
                                                  float phaseX,
                                                  float phaseY,
                                                  [[milize::CSharpType("byte*")]] uint8_t* pixels,
                                                  uint64_t capacity) {
    return MilestroSkiaGlyphLayoutSnapshotRasterize(snapshot, index, scale, phaseX, phaseY, pixels, capacity);
}

int64_t FrameworkBindingMilestroSkiaPathDestroy (milestro::skia::Path*& ret) {
    return MilestroSkiaPathDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaPathToAATriangles (milestro::skia::Path* p,
                                       milestro::skia::VertexData*& vertexData,
                                       float tolerance) {
    return MilestroSkiaPathToAATriangles(p, vertexData, tolerance);
}

int64_t FrameworkBindingMilestroSkiaSvgCreate (milestro::skia::Svg*& ret,
                               [[milize::CSharpType("void*")]] void* data,
                               uint64_t size) {
    return MilestroSkiaSvgCreate(ret, data, size);
}

int64_t FrameworkBindingMilestroSkiaSvgDestroy (milestro::skia::Svg*& ret) {
    return MilestroSkiaSvgDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaSvgRender (milestro::skia::Svg* svg, milestro::skia::Canvas* canvas) {
    return MilestroSkiaSvgRender(svg, canvas);
}

int64_t FrameworkBindingMilestroSkiaSvgRasterize (milestro::skia::Svg* svg, milestro::skia::Image*& image) {
    return MilestroSkiaSvgRasterize(svg, image);
}

int64_t FrameworkBindingMilestroSkiaVertexDataDestroy (milestro::skia::VertexData*& ret) {
    return MilestroSkiaVertexDataDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaVertexDataGetVertexCount (milestro::skia::VertexData* d, uint64_t& numVertices) {
    return MilestroSkiaVertexDataGetVertexCount(d, numVertices);
}

int64_t FrameworkBindingMilestroSkiaVertexDataGetVertexSize (milestro::skia::VertexData* d, uint64_t& vertexSize) {
    return MilestroSkiaVertexDataGetVertexSize(d, vertexSize);
}

int64_t FrameworkBindingMilestroSkiaVertexDataFillData (milestro::skia::VertexData* d,
                                        [[milize::CSharpType("void*")]] void* dst) {
    return MilestroSkiaVertexDataFillData(d, dst);
}

int64_t FrameworkBindingMilestroSkiaFontCollectionClearCaches () {
    return MilestroSkiaFontCollectionClearCaches();
}

int64_t FrameworkBindingMilestroSkiaFontCollectionIsFontFallbackEnabled (int32_t& enabled) {
    return MilestroSkiaFontCollectionIsFontFallbackEnabled(enabled);
}

int64_t FrameworkBindingMilestroSkiaFontCollectionSetFontFallbackEnabled (int32_t enabled) {
    return MilestroSkiaFontCollectionSetFontFallbackEnabled(enabled);
}

int64_t FrameworkBindingMilestroSkiaCanvasCreate (milestro::skia::Canvas*& ret, int32_t width, int32_t height) {
    return MilestroSkiaCanvasCreate(ret, width, height);
}

int64_t FrameworkBindingMilestroSkiaCanvasCreateWithMemory (milestro::skia::Canvas*& ret,
                                            int32_t width,
                                            int32_t height,
                                            [[milize::CSharpType("void*")]] void* pixels,
                                            int64_t verticalFlip,
                                            int64_t clearPixels) {
    return MilestroSkiaCanvasCreateWithMemory(ret, width, height, pixels, verticalFlip, clearPixels);
}

int64_t FrameworkBindingMilestroSkiaCanvasDestroy (milestro::skia::Canvas*& ret) {
    return MilestroSkiaCanvasDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaCanvasGetTexture (milestro::skia::Canvas* ret,
                                      [[milize::CSharpType("void*")]] void* targetSpace) {
    return MilestroSkiaCanvasGetTexture(ret, targetSpace);
}

int64_t FrameworkBindingMilestroSkiaCanvasDrawImageSimple (milestro::skia::Canvas* ret,
                                           milestro::skia::Image* image,
                                           float x,
                                           float y) {
    return MilestroSkiaCanvasDrawImageSimple(ret, image, x, y);
}

int64_t FrameworkBindingMilestroSkiaCanvasDrawImage (milestro::skia::Canvas* ret,
                                     milestro::skia::Image* image,
                                     float srcLeft,
                                     float srcTop,
                                     float srcRight,
                                     float srcBottom,
                                     float dstLeft,
                                     float dstTop,
                                     float dstRight,
                                     float dstBottom) {
    return MilestroSkiaCanvasDrawImage(ret, image, srcLeft, srcTop, srcRight, srcBottom, dstLeft, dstTop, dstRight, dstBottom);
}

int64_t FrameworkBindingMilestroSkiaImageCreate (milestro::skia::Image*& ret,
                                 [[milize::CSharpType("void*")]] void* data,
                                 uint64_t size) {
    return MilestroSkiaImageCreate(ret, data, size);
}

int64_t FrameworkBindingMilestroSkiaImageSetColorType (milestro::skia::Image* img, int32_t targetColorType) {
    return MilestroSkiaImageSetColorType(img, targetColorType);
}

int64_t FrameworkBindingMilestroSkiaImageGetWidth (milestro::skia::Image* img, int32_t& width) {
    return MilestroSkiaImageGetWidth(img, width);
}

int64_t FrameworkBindingMilestroSkiaImageGetHeight (milestro::skia::Image* img, int32_t& height) {
    return MilestroSkiaImageGetHeight(img, height);
}

int64_t FrameworkBindingMilestroSkiaImageReadRgba (milestro::skia::Image* img, uint8_t* pixels, uint64_t size) {
    return MilestroSkiaImageReadRgba(img, pixels, size);
}

int64_t FrameworkBindingMilestroSkiaImageDestroy (milestro::skia::Image*& ret) {
    return MilestroSkiaImageDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphDestroy (milestro::skia::textlayout::Paragraph*& ret) {
    return MilestroSkiaTextlayoutParagraphDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphRetain (milestro::skia::textlayout::Paragraph* p) {
    return MilestroSkiaTextlayoutParagraphRetain(p);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphLayout (milestro::skia::textlayout::Paragraph* p, float width) {
    return MilestroSkiaTextlayoutParagraphLayout(p, width);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutContainsStrongRtl ([[milize::CSharpType("byte*")]] uint8_t* text,
                                                 uint64_t size,
                                                 int32_t& containsStrongRtl) {
    return MilestroSkiaTextlayoutContainsStrongRtl(text, size, containsStrongRtl);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphLayoutWithInlineExtent (milestro::skia::textlayout::Paragraph* p,
                                                               float inlineExtent) {
    return MilestroSkiaTextlayoutParagraphLayoutWithInlineExtent(p, inlineExtent);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetWritingMode (milestro::skia::textlayout::Paragraph* p,
                                                       int32_t& writingMode) {
    return MilestroSkiaTextlayoutParagraphGetWritingMode(p, writingMode);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetLayoutMetrics (milestro::skia::textlayout::Paragraph* p,
                                                         float& physicalWidth,
                                                         float& physicalHeight,
                                                         float& contentLeft,
                                                         float& contentTop,
                                                         float& contentRight,
                                                         float& contentBottom,
                                                         float& inkLeft,
                                                         float& inkTop,
                                                         float& inkRight,
                                                         float& inkBottom,
                                                         float& longestInlineExtent,
                                                         float& minIntrinsicInlineExtent,
                                                         float& maxIntrinsicInlineExtent,
                                                         uint64_t& columnCount) {
    return MilestroSkiaTextlayoutParagraphGetLayoutMetrics(p, physicalWidth, physicalHeight, contentLeft, contentTop, contentRight, contentBottom, inkLeft, inkTop, inkRight, inkBottom, longestInlineExtent, minIntrinsicInlineExtent, maxIntrinsicInlineExtent, columnCount);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetColumnMetrics (milestro::skia::textlayout::Paragraph* p,
                                                         uint64_t columnIndex,
                                                         uint64_t& lineNumber,
                                                         int32_t& hardBreak,
                                                         float& left,
                                                         float& top,
                                                         float& right,
                                                         float& bottom,
                                                         float& inlineExtent,
                                                         float& blockThickness,
                                                         float& physicalBaseline,
                                                         uint64_t& utf16Start,
                                                         uint64_t& utf16End,
                                                         uint64_t& utf16EndExcludingWhitespace,
                                                         uint64_t& utf16EndIncludingNewline) {
    return MilestroSkiaTextlayoutParagraphGetColumnMetrics(p, columnIndex, lineNumber, hardBreak, left, top, right, bottom, inlineExtent, blockThickness, physicalBaseline, utf16Start, utf16End, utf16EndExcludingWhitespace, utf16EndIncludingNewline);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetHeight (milestro::skia::textlayout::Paragraph* p, float& height) {
    return MilestroSkiaTextlayoutParagraphGetHeight(p, height);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetLongestLine (milestro::skia::textlayout::Paragraph* p,
                                                       float& longestLine) {
    return MilestroSkiaTextlayoutParagraphGetLongestLine(p, longestLine);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetMinIntrinsicWidth (milestro::skia::textlayout::Paragraph* p,
                                                             float& minIntrinsicWidth) {
    return MilestroSkiaTextlayoutParagraphGetMinIntrinsicWidth(p, minIntrinsicWidth);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetMaxIntrinsicWidth (milestro::skia::textlayout::Paragraph* p,
                                                             float& maxIntrinsicWidth) {
    return MilestroSkiaTextlayoutParagraphGetMaxIntrinsicWidth(p, maxIntrinsicWidth);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphResolveNoWrapContentWidth (milestro::skia::textlayout::Paragraph* p,
                                                                  uint64_t utf16Length,
                                                                  float& width) {
    return MilestroSkiaTextlayoutParagraphResolveNoWrapContentWidth(p, utf16Length, width);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphHitTestRange (milestro::skia::textlayout::Paragraph* p,
                                                     uint64_t startUtf16,
                                                     uint64_t endUtf16,
                                                     float x,
                                                     float y,
                                                     int32_t& hit) {
    return MilestroSkiaTextlayoutParagraphHitTestRange(p, startUtf16, endUtf16, x, y, hit);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetPositionAtUtf16 (milestro::skia::textlayout::Paragraph* p,
                                                           uint64_t utf16,
                                                           float& x,
                                                           float& y,
                                                           int32_t& found) {
    return MilestroSkiaTextlayoutParagraphGetPositionAtUtf16(p, utf16, x, y, found);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphForEachRectInRange (milestro::skia::textlayout::Paragraph* p,
                                      uint64_t startUtf16,
                                      uint64_t endUtf16,
                                      [[milize::CSharpType("IntPtr")]] void* context,
                                      MilestroSkiaTextlayoutParagraphRectCallback callback) {
    return MilestroSkiaTextlayoutParagraphForEachRectInRange(p, startUtf16, endUtf16, context, callback);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphForEachInlineRectInRange (milestro::skia::textlayout::Paragraph* p,
                                            uint64_t startUtf16,
                                            uint64_t endUtf16,
                                            int32_t excludePlaceholders,
                                            [[milize::CSharpType("IntPtr")]] void* context,
                                            MilestroSkiaTextlayoutParagraphRectCallback callback) {
    return MilestroSkiaTextlayoutParagraphForEachInlineRectInRange(p, startUtf16, endUtf16, excludePlaceholders, context, callback);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetRectsForPlaceholders (milestro::skia::textlayout::Paragraph* p,
                                           [[milize::CSharpType("IntPtr")]] void* context,
                                           MilestroSkiaTextlayoutParagraphRectCallback callback) {
    return MilestroSkiaTextlayoutParagraphGetRectsForPlaceholders(p, context, callback);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphForEachTextBoxInRange (milestro::skia::textlayout::Paragraph* p,
                                         uint64_t startUtf16,
                                         uint64_t endUtf16,
                                         int32_t heightStyle,
                                         int32_t widthStyle,
                                         [[milize::CSharpType("IntPtr")]] void* context,
                                         MilestroSkiaTextlayoutParagraphTextBoxCallback callback) {
    return MilestroSkiaTextlayoutParagraphForEachTextBoxInRange(p, startUtf16, endUtf16, heightStyle, widthStyle, context, callback);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetGlyphInfoAtUtf16 (milestro::skia::textlayout::Paragraph* p,
                                                            uint64_t utf16,
                                                            float& left,
                                                            float& top,
                                                            float& right,
                                                            float& bottom,
                                                            uint64_t& clusterStartUtf16,
                                                            uint64_t& clusterEndUtf16,
                                                            int32_t& direction,
                                                            int32_t& isEllipsis,
                                                            int32_t& found) {
    return MilestroSkiaTextlayoutParagraphGetGlyphInfoAtUtf16(p, utf16, left, top, right, bottom, clusterStartUtf16, clusterEndUtf16, direction, isEllipsis, found);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetClosestGlyphInfoAt (milestro::skia::textlayout::Paragraph* p,
                                                              float x,
                                                              float y,
                                                              float& left,
                                                              float& top,
                                                              float& right,
                                                              float& bottom,
                                                              uint64_t& clusterStartUtf16,
                                                              uint64_t& clusterEndUtf16,
                                                              int32_t& direction,
                                                              int32_t& isEllipsis,
                                                              int32_t& exact,
                                                              int32_t& found) {
    return MilestroSkiaTextlayoutParagraphGetClosestGlyphInfoAt(p, x, y, left, top, right, bottom, clusterStartUtf16, clusterEndUtf16, direction, isEllipsis, exact, found);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetGlyphPositionAtCoordinate (milestro::skia::textlayout::Paragraph* p,
                                                float x,
                                                float y,
                                                int32_t& position,
                                                int32_t& affinity) {
    return MilestroSkiaTextlayoutParagraphGetGlyphPositionAtCoordinate(p, x, y, position, affinity);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetWordBoundary (milestro::skia::textlayout::Paragraph* p,
                                                        uint64_t utf16,
                                                        uint64_t& startUtf16,
                                                        uint64_t& endUtf16) {
    return MilestroSkiaTextlayoutParagraphGetWordBoundary(p, utf16, startUtf16, endUtf16);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetLineCount (milestro::skia::textlayout::Paragraph* p,
                                                     uint64_t& count) {
    return MilestroSkiaTextlayoutParagraphGetLineCount(p, count);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetLineMetricsAt (milestro::skia::textlayout::Paragraph* p,
                                                         uint64_t lineIndex,
                                                         uint64_t& startUtf16,
                                                         uint64_t& endUtf16,
                                                         uint64_t& endExcludingWhitespaceUtf16,
                                                         uint64_t& endIncludingNewlineUtf16,
                                                         int32_t& hardBreak,
                                                         float& left,
                                                         float& baseline,
                                                         float& ascent,
                                                         float& descent,
                                                         float& width,
                                                         float& height) {
    return MilestroSkiaTextlayoutParagraphGetLineMetricsAt(p, lineIndex, startUtf16, endUtf16, endExcludingWhitespaceUtf16, endIncludingNewlineUtf16, hardBreak, left, baseline, ascent, descent, width, height);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetLineNumberAtUtf16 (milestro::skia::textlayout::Paragraph* p,
                                                             uint64_t utf16,
                                                             int32_t& lineNumber) {
    return MilestroSkiaTextlayoutParagraphGetLineNumberAtUtf16(p, utf16, lineNumber);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutResolveNoWrapProbeLayoutWidth (uint64_t textSize,
                                                             float fontSize,
                                                             float viewportWidth,
                                                             float& width) {
    return MilestroSkiaTextlayoutResolveNoWrapProbeLayoutWidth(textSize, fontSize, viewportWidth, width);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutResolveNoWrapLayoutWidth (float viewportWidth,
                                                        float contentWidth,
                                                        float& width) {
    return MilestroSkiaTextlayoutResolveNoWrapLayoutWidth(viewportWidth, contentWidth, width);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphPaint (milestro::skia::textlayout::Paragraph* p,
                                              milestro::skia::Canvas* canvas,
                                              float x,
                                              float y) {
    return MilestroSkiaTextlayoutParagraphPaint(p, canvas, x, y);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetGraphemeCount (milestro::skia::textlayout::Paragraph* p,
                                                         uint64_t& count) {
    return MilestroSkiaTextlayoutParagraphGetGraphemeCount(p, count);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetGraphemeUtf16Range (milestro::skia::textlayout::Paragraph* p,
                                                              uint64_t graphemeIndex,
                                                              uint64_t& startUtf16,
                                                              uint64_t& endUtf16,
                                                              int32_t& found) {
    return MilestroSkiaTextlayoutParagraphGetGraphemeUtf16Range(p, graphemeIndex, startUtf16, endUtf16, found);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphGetGraphemeIndexAtUtf16 (milestro::skia::textlayout::Paragraph* p,
                                                                uint64_t utf16Offset,
                                                                uint64_t& graphemeIndex) {
    return MilestroSkiaTextlayoutParagraphGetGraphemeIndexAtUtf16(p, utf16Offset, graphemeIndex);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphPaintRevealed (milestro::skia::textlayout::Paragraph* p,
                                                      milestro::skia::Canvas* canvas,
                                                      float x,
                                                      float y,
                                                      float revealedGraphemes,
                                                      float fadeGraphemes,
                                                      float fadeOffsetY) {
    return MilestroSkiaTextlayoutParagraphPaintRevealed(p, canvas, x, y, revealedGraphemes, fadeGraphemes, fadeOffsetY);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphSplitGlyph (milestro::skia::textlayout::Paragraph* p,
                              [[milize::CSharpType("IntPtr")]] void* context,
                              float x,
                              float y,
                              MilestroSkiaTextlayoutParagraphSplitGlyphCallback callback) {
    return MilestroSkiaTextlayoutParagraphSplitGlyph(p, context, x, y, callback);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphToSDF (milestro::skia::textlayout::Paragraph* p,
                                              int32_t sdfWidth,
                                              int32_t sdfHeight,
                                              float sdfScale,
                                              float x,
                                              float y,
                                              [[milize::CSharpType("void*")]] void* distanceField) {
    return MilestroSkiaTextlayoutParagraphToSDF(p, sdfWidth, sdfHeight, sdfScale, x, y, distanceField);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphToPath (milestro::skia::textlayout::Paragraph* p,
                                               milestro::skia::Path*& path,
                                               float x,
                                               float y) {
    return MilestroSkiaTextlayoutParagraphToPath(p, path, x, y);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextCreate (milestro::skia::textlayout::EditableText*& ret,
                             milestro::skia::textlayout::ParagraphStyle* paragraphStyle,
                             milestro::skia::textlayout::TextStyle* textStyle) {
    return MilestroSkiaTextlayoutEditableTextCreate(ret, paragraphStyle, textStyle);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextDestroy ([[milize::RefType("ref")]] milestro::skia::textlayout::EditableText*& ret) {
    return MilestroSkiaTextlayoutEditableTextDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextCreateDrawSnapshot (milestro::skia::textlayout::EditableText* editableText,
                                         milestro::skia::textlayout::EditableTextDrawSnapshot*& ret) {
    return MilestroSkiaTextlayoutEditableTextCreateDrawSnapshot(editableText, ret);
}

    int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextDrawSnapshotDestroy (
[[milize::RefType("ref")]] milestro::skia::textlayout::EditableTextDrawSnapshot*& ret) {
        return MilestroSkiaTextlayoutEditableTextDrawSnapshotDestroy(ret);
    }

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSetText (milestro::skia::textlayout::EditableText* editableText,
                                                   [[milize::CSharpType("void*")]] void* text,
                                                   uint64_t size) {
    return MilestroSkiaTextlayoutEditableTextSetText(editableText, text, size);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextGetText (milestro::skia::textlayout::EditableText* editableText,
                                                   milestro::game::model::BytesWrapper*& value) {
    return MilestroSkiaTextlayoutEditableTextGetText(editableText, value);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSetViewport (milestro::skia::textlayout::EditableText* editableText,
                                  float width,
                                  float height) {
    return MilestroSkiaTextlayoutEditableTextSetViewport(editableText, width, height);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSetSoftWrap (milestro::skia::textlayout::EditableText* editableText, int32_t softWrap) {
    return MilestroSkiaTextlayoutEditableTextSetSoftWrap(editableText, softWrap);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextGetSoftWrap (milestro::skia::textlayout::EditableText* editableText,
                                  int32_t& softWrap) {
    return MilestroSkiaTextlayoutEditableTextGetSoftWrap(editableText, softWrap);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSetFocused (milestro::skia::textlayout::EditableText* editableText, int32_t focused) {
    return MilestroSkiaTextlayoutEditableTextSetFocused(editableText, focused);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextGetFocused (milestro::skia::textlayout::EditableText* editableText, int32_t& focused) {
    return MilestroSkiaTextlayoutEditableTextGetFocused(editableText, focused);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSetTextOverflow (milestro::skia::textlayout::EditableText* editableText,
                                      int32_t textOverflow) {
    return MilestroSkiaTextlayoutEditableTextSetTextOverflow(editableText, textOverflow);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextGetTextOverflow (milestro::skia::textlayout::EditableText* editableText,
                                      int32_t& textOverflow) {
    return MilestroSkiaTextlayoutEditableTextGetTextOverflow(editableText, textOverflow);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSetEllipsis (milestro::skia::textlayout::EditableText* editableText,
                                  [[milize::CSharpType("void*")]] void* text,
                                  uint64_t size) {
    return MilestroSkiaTextlayoutEditableTextSetEllipsis(editableText, text, size);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSetMaskInput (milestro::skia::textlayout::EditableText* editableText,
                                   int32_t maskInput) {
    return MilestroSkiaTextlayoutEditableTextSetMaskInput(editableText, maskInput);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextGetMaskInput (milestro::skia::textlayout::EditableText* editableText,
                                   int32_t& maskInput) {
    return MilestroSkiaTextlayoutEditableTextGetMaskInput(editableText, maskInput);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSetMaskChar (milestro::skia::textlayout::EditableText* editableText,
                                  [[milize::CSharpType("void*")]] void* text,
                                  uint64_t size) {
    return MilestroSkiaTextlayoutEditableTextSetMaskChar(editableText, text, size);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSetCaretColor (milestro::skia::textlayout::EditableText* editableText,
                                    int32_t r,
                                    int32_t g,
                                    int32_t b,
                                    int32_t a) {
    return MilestroSkiaTextlayoutEditableTextSetCaretColor(editableText, r, g, b, a);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSetSelectionColor (milestro::skia::textlayout::EditableText* editableText,
                                        int32_t r,
                                        int32_t g,
                                        int32_t b,
                                        int32_t a) {
    return MilestroSkiaTextlayoutEditableTextSetSelectionColor(editableText, r, g, b, a);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSetCaretWidth (milestro::skia::textlayout::EditableText* editableText, float width) {
    return MilestroSkiaTextlayoutEditableTextSetCaretWidth(editableText, width);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSetCaretVisible (milestro::skia::textlayout::EditableText* editableText,
                                      int32_t visible) {
    return MilestroSkiaTextlayoutEditableTextSetCaretVisible(editableText, visible);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSetAutoMargin (milestro::skia::textlayout::EditableText* editableText,
                                    int32_t left,
                                    int32_t top,
                                    int32_t right,
                                    int32_t bottom) {
    return MilestroSkiaTextlayoutEditableTextSetAutoMargin(editableText, left, top, right, bottom);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextGetAutoMargin (milestro::skia::textlayout::EditableText* editableText,
                                    int32_t& left,
                                    int32_t& top,
                                    int32_t& right,
                                    int32_t& bottom) {
    return MilestroSkiaTextlayoutEditableTextGetAutoMargin(editableText, left, top, right, bottom);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextInsertText (milestro::skia::textlayout::EditableText* editableText,
                                 [[milize::CSharpType("void*")]] void* text,
                                 uint64_t size) {
    return MilestroSkiaTextlayoutEditableTextInsertText(editableText, text, size);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSetComposition (milestro::skia::textlayout::EditableText* editableText,
                                     [[milize::CSharpType("void*")]] void* text,
                                     uint64_t size,
                                     int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextSetComposition(editableText, text, size, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextCommitComposition (milestro::skia::textlayout::EditableText* editableText,
                                        [[milize::CSharpType("void*")]] void* text,
                                        uint64_t size,
                                        int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextCommitComposition(editableText, text, size, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextClearComposition (milestro::skia::textlayout::EditableText* editableText,
                                       int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextClearComposition(editableText, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextDeleteBackward (milestro::skia::textlayout::EditableText* editableText,
                                     int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextDeleteBackward(editableText, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextDeleteForward (milestro::skia::textlayout::EditableText* editableText,
                                    int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextDeleteForward(editableText, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextUndo (milestro::skia::textlayout::EditableText* editableText,
                                                int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextUndo(editableText, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextRedo (milestro::skia::textlayout::EditableText* editableText,
                                                int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextRedo(editableText, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextBreakUndoGroup (milestro::skia::textlayout::EditableText* editableText) {
    return MilestroSkiaTextlayoutEditableTextBreakUndoGroup(editableText);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextMovePrevious (milestro::skia::textlayout::EditableText* editableText,
                                   int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextMovePrevious(editableText, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextMoveNext (milestro::skia::textlayout::EditableText* editableText,
                                                    int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextMoveNext(editableText, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextMovePreviousExtendingSelection (milestro::skia::textlayout::EditableText* editableText,
                                                     int32_t extendSelection,
                                                     int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextMovePreviousExtendingSelection(editableText, extendSelection, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextMoveNextExtendingSelection (milestro::skia::textlayout::EditableText* editableText,
                                                 int32_t extendSelection,
                                                 int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextMoveNextExtendingSelection(editableText, extendSelection, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextMoveUpExtendingSelection (milestro::skia::textlayout::EditableText* editableText,
                                               int32_t extendSelection,
                                               int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextMoveUpExtendingSelection(editableText, extendSelection, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextMoveDownExtendingSelection (milestro::skia::textlayout::EditableText* editableText,
                                                 int32_t extendSelection,
                                                 int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextMoveDownExtendingSelection(editableText, extendSelection, changed);
}

    int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextMoveLineStartExtendingSelection (
milestro::skia::textlayout::EditableText* editableText,
int32_t extendSelection,
int32_t& changed) {
        return MilestroSkiaTextlayoutEditableTextMoveLineStartExtendingSelection(editableText, extendSelection, changed);
    }

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextMoveLineEndExtendingSelection (milestro::skia::textlayout::EditableText* editableText,
                                                    int32_t extendSelection,
                                                    int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextMoveLineEndExtendingSelection(editableText, extendSelection, changed);
}

    int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextMoveDocumentStartExtendingSelection (
milestro::skia::textlayout::EditableText* editableText,
int32_t extendSelection,
int32_t& changed) {
        return MilestroSkiaTextlayoutEditableTextMoveDocumentStartExtendingSelection(editableText, extendSelection, changed);
    }

    int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextMoveDocumentEndExtendingSelection (
milestro::skia::textlayout::EditableText* editableText,
int32_t extendSelection,
int32_t& changed) {
        return MilestroSkiaTextlayoutEditableTextMoveDocumentEndExtendingSelection(editableText, extendSelection, changed);
    }

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextHitTest (milestro::skia::textlayout::EditableText* editableText,
                                                   float x,
                                                   float y,
                                                   int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextHitTest(editableText, x, y, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextHitTestExtendingSelection (milestro::skia::textlayout::EditableText* editableText,
                                                float x,
                                                float y,
                                                int32_t extendSelection,
                                                int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextHitTestExtendingSelection(editableText, x, y, extendSelection, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextEnsureCaretVisible (milestro::skia::textlayout::EditableText* editableText) {
    return MilestroSkiaTextlayoutEditableTextEnsureCaretVisible(editableText);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextScrollByX (milestro::skia::textlayout::EditableText* editableText,
                                                     float delta,
                                                     int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextScrollByX(editableText, delta, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextScrollByY (milestro::skia::textlayout::EditableText* editableText,
                                                     float delta,
                                                     int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextScrollByY(editableText, delta, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextGetCursor (milestro::skia::textlayout::EditableText* editableText,
                                                     uint64_t& utf8Offset,
                                                     uint64_t& utf16Offset,
                                                     int32_t& affinity) {
    return MilestroSkiaTextlayoutEditableTextGetCursor(editableText, utf8Offset, utf16Offset, affinity);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSetCursorUtf8 (milestro::skia::textlayout::EditableText* editableText,
                                    uint64_t utf8Offset,
                                    int32_t affinity) {
    return MilestroSkiaTextlayoutEditableTextSetCursorUtf8(editableText, utf8Offset, affinity);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextGetSelection (milestro::skia::textlayout::EditableText* editableText,
                                   uint64_t& anchorUtf8,
                                   uint64_t& focusUtf8,
                                   uint64_t& startUtf8,
                                   uint64_t& endUtf8,
                                   int32_t& anchorAffinity,
                                   int32_t& focusAffinity,
                                   int32_t& hasSelection) {
    return MilestroSkiaTextlayoutEditableTextGetSelection(editableText, anchorUtf8, focusUtf8, startUtf8, endUtf8, anchorAffinity, focusAffinity, hasSelection);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextGetSelectedText (milestro::skia::textlayout::EditableText* editableText,
                                      milestro::game::model::BytesWrapper*& ret) {
    return MilestroSkiaTextlayoutEditableTextGetSelectedText(editableText, ret);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSetSelectionUtf8 (milestro::skia::textlayout::EditableText* editableText,
                                       uint64_t anchorUtf8,
                                       uint64_t focusUtf8,
                                       int32_t anchorAffinity,
                                       int32_t focusAffinity,
                                       int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextSetSelectionUtf8(editableText, anchorUtf8, focusUtf8, anchorAffinity, focusAffinity, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextClearSelection (milestro::skia::textlayout::EditableText* editableText,
                                     int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextClearSelection(editableText, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextDeleteWordBackward (milestro::skia::textlayout::EditableText* editableText,
                                         int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextDeleteWordBackward(editableText, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextDeleteWordForward (milestro::skia::textlayout::EditableText* editableText,
                                        int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextDeleteWordForward(editableText, changed);
}

    int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextMovePreviousWordExtendingSelection (
milestro::skia::textlayout::EditableText* editableText,
int32_t extendSelection,
int32_t& changed) {
        return MilestroSkiaTextlayoutEditableTextMovePreviousWordExtendingSelection(editableText, extendSelection, changed);
    }

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextMoveNextWordExtendingSelection (milestro::skia::textlayout::EditableText* editableText,
                                                     int32_t extendSelection,
                                                     int32_t stopAtWordEnd,
                                                     int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextMoveNextWordExtendingSelection(editableText, extendSelection, stopAtWordEnd, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextMovePageUpExtendingSelection (milestro::skia::textlayout::EditableText* editableText,
                                                   int32_t extendSelection,
                                                   int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextMovePageUpExtendingSelection(editableText, extendSelection, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextMovePageDownExtendingSelection (milestro::skia::textlayout::EditableText* editableText,
                                                     int32_t extendSelection,
                                                     int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextMovePageDownExtendingSelection(editableText, extendSelection, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSelectWordAt (milestro::skia::textlayout::EditableText* editableText,
                                   float x,
                                   float y,
                                   int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextSelectWordAt(editableText, x, y, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSelectParagraphAt (milestro::skia::textlayout::EditableText* editableText,
                                        float x,
                                        float y,
                                        int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextSelectParagraphAt(editableText, x, y, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSetParagraphDirection (milestro::skia::textlayout::EditableText* editableText,
                                            int32_t direction) {
    return MilestroSkiaTextlayoutEditableTextSetParagraphDirection(editableText, direction);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSelectAll (milestro::skia::textlayout::EditableText* editableText,
                                                     int32_t& changed) {
    return MilestroSkiaTextlayoutEditableTextSelectAll(editableText, changed);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextUtf8ToUtf16 (milestro::skia::textlayout::EditableText* editableText,
                                  uint64_t utf8Offset,
                                  uint64_t& utf16Offset) {
    return MilestroSkiaTextlayoutEditableTextUtf8ToUtf16(editableText, utf8Offset, utf16Offset);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextUtf16ToUtf8 (milestro::skia::textlayout::EditableText* editableText,
                                  uint64_t utf16Offset,
                                  uint64_t& utf8Offset) {
    return MilestroSkiaTextlayoutEditableTextUtf16ToUtf8(editableText, utf16Offset, utf8Offset);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextSnapUtf8 (milestro::skia::textlayout::EditableText* editableText,
                                                    uint64_t utf8Offset,
                                                    int32_t mode,
                                                    uint64_t& snappedUtf8Offset) {
    return MilestroSkiaTextlayoutEditableTextSnapUtf8(editableText, utf8Offset, mode, snappedUtf8Offset);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextGetCaretRect (milestro::skia::textlayout::EditableText* editableText,
                                   float& left,
                                   float& top,
                                   float& right,
                                   float& bottom) {
    return MilestroSkiaTextlayoutEditableTextGetCaretRect(editableText, left, top, right, bottom);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextGetCompositionRect (milestro::skia::textlayout::EditableText* editableText,
                                         float& left,
                                         float& top,
                                         float& right,
                                         float& bottom) {
    return MilestroSkiaTextlayoutEditableTextGetCompositionRect(editableText, left, top, right, bottom);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextGetMetrics (milestro::skia::textlayout::EditableText* editableText,
                                 float& height,
                                 float& longestLine,
                                 float& minIntrinsicWidth,
                                 float& maxIntrinsicWidth,
                                 float& contentWidth,
                                 float& scrollX,
                                 float& scrollY,
                                 float& viewportWidth,
                                 float& viewportHeight) {
    return MilestroSkiaTextlayoutEditableTextGetMetrics(editableText, height, longestLine, minIntrinsicWidth, maxIntrinsicWidth, contentWidth, scrollX, scrollY, viewportWidth, viewportHeight);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextGetLineCount (milestro::skia::textlayout::EditableText* editableText,
                                   uint64_t& lineCount) {
    return MilestroSkiaTextlayoutEditableTextGetLineCount(editableText, lineCount);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutEditableTextGetLineMetrics (milestro::skia::textlayout::EditableText* editableText,
                                     uint64_t lineNumber,
                                     uint64_t& startUtf8,
                                     uint64_t& endUtf8,
                                     float& ascent,
                                     float& descent,
                                     float& unscaledAscent,
                                     float& height,
                                     float& width,
                                     float& left,
                                     float& baseline) {
    return MilestroSkiaTextlayoutEditableTextGetLineMetrics(editableText, lineNumber, startUtf8, endUtf8, ascent, descent, unscaledAscent, height, width, left, baseline);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphBuilderCreate (milestro::skia::textlayout::ParagraphBuilder*& ret,
                                                      milestro::skia::textlayout::ParagraphStyle* style) {
    return MilestroSkiaTextlayoutParagraphBuilderCreate(ret, style);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphBuilderDestroy (milestro::skia::textlayout::ParagraphBuilder*& ret) {
    return MilestroSkiaTextlayoutParagraphBuilderDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphBuilderPushStyle (milestro::skia::textlayout::ParagraphBuilder* b,
                                                         milestro::skia::textlayout::TextStyle* style) {
    return MilestroSkiaTextlayoutParagraphBuilderPushStyle(b, style);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphBuilderPop (milestro::skia::textlayout::ParagraphBuilder* b) {
    return MilestroSkiaTextlayoutParagraphBuilderPop(b);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphBuilderBuild (milestro::skia::textlayout::ParagraphBuilder* b,
                                                     milestro::skia::textlayout::Paragraph*& paragraph) {
    return MilestroSkiaTextlayoutParagraphBuilderBuild(b, paragraph);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphBuilderAddText (milestro::skia::textlayout::ParagraphBuilder* b,
                                                       [[milize::CSharpType("byte*")]] uint8_t* text,
                                                       size_t len) {
    return MilestroSkiaTextlayoutParagraphBuilderAddText(b, text, len);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphBuilderAddPlaceholder (milestro::skia::textlayout::ParagraphBuilder* b,
                                         float width,
                                         float height,
                                         int32_t alignment,
                                         int32_t baseline,
                                         float baselineOffset) {
    return MilestroSkiaTextlayoutParagraphBuilderAddPlaceholder(b, width, height, alignment, baseline, baselineOffset);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphBuilderAddRuby (milestro::skia::textlayout::ParagraphBuilder* b,
                                                       size_t startUtf8,
                                                       size_t endUtf8,
                                                       [[milize::CSharpType("byte*")]] const uint8_t* text,
                                                       size_t len) {
    return MilestroSkiaTextlayoutParagraphBuilderAddRuby(b, startUtf8, endUtf8, text, len);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphBuilderAddTateChuYoko (milestro::skia::textlayout::ParagraphBuilder* b,
                                         size_t startUtf8,
                                         size_t endUtf8,
                                         int32_t sizing) {
    return MilestroSkiaTextlayoutParagraphBuilderAddTateChuYoko(b, startUtf8, endUtf8, sizing);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphBuilderAddOrientationOverride (milestro::skia::textlayout::ParagraphBuilder* b,
                                                 size_t startUtf8,
                                                 size_t endUtf8,
                                                 int32_t orientation) {
    return MilestroSkiaTextlayoutParagraphBuilderAddOrientationOverride(b, startUtf8, endUtf8, orientation);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphBuilderAddNoWrap (milestro::skia::textlayout::ParagraphBuilder* b,
                                                         size_t startUtf8,
                                                         size_t endUtf8) {
    return MilestroSkiaTextlayoutParagraphBuilderAddNoWrap(b, startUtf8, endUtf8);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphBuilderAddRubyWithStyle (milestro::skia::textlayout::ParagraphBuilder* b,
                                           size_t startUtf8,
                                           size_t endUtf8,
                                           [[milize::CSharpType("byte*")]] const uint8_t* text,
                                           size_t len,
                                           milestro::skia::textlayout::TextStyle* rubyTextStyle,
                                           float fontSizeMultiplier,
                                           float gap,
                                           int32_t position,
                                           int32_t alignment,
                                           int32_t overhang,
                                           int32_t overflow) {
    return MilestroSkiaTextlayoutParagraphBuilderAddRubyWithStyle(b, startUtf8, endUtf8, text, len, rubyTextStyle, fontSizeMultiplier, gap, position, alignment, overhang, overflow);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphBuilderAddRubyWithRuns (milestro::skia::textlayout::ParagraphBuilder* b,
                                          size_t startUtf8,
                                          size_t endUtf8,
                                          [[milize::CSharpType("void**")]] const uint8_t** runTexts,
                                          [[milize::CSharpType("ulong*")]] const uint64_t* runLengths,
                                          [[milize::CSharpType("int*")]] const int32_t* hasColors,
                                          [[milize::CSharpType("uint*")]] const uint32_t* colorsArgb,
                                          [[milize::CSharpType("int*")]] const int32_t* fontWeights,
                                          [[milize::CSharpType("int*")]] const int32_t* fontSlants,
                                          uint32_t runCount,
                                          milestro::skia::textlayout::TextStyle* rubyTextStyle,
                                          float fontSizeMultiplier,
                                          float gap,
                                          int32_t position,
                                          int32_t alignment,
                                          int32_t overhang,
                                          int32_t overflow) {
    return MilestroSkiaTextlayoutParagraphBuilderAddRubyWithRuns(b, startUtf8, endUtf8, runTexts, runLengths, hasColors, colorsArgb, fontWeights, fontSlants, runCount, rubyTextStyle, fontSizeMultiplier, gap, position, alignment, overhang, overflow);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleCreate (milestro::skia::textlayout::ParagraphStyle*& ret) {
    return MilestroSkiaTextlayoutParagraphStyleCreate(ret);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleDestroy (milestro::skia::textlayout::ParagraphStyle*& ret) {
    return MilestroSkiaTextlayoutParagraphStyleDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetStrutStyle (milestro::skia::textlayout::ParagraphStyle* s,
                                      milestro::skia::textlayout::StrutStyle*& strutStyle) {
    return MilestroSkiaTextlayoutParagraphStyleGetStrutStyle(s, strutStyle);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetStrutStyle (milestro::skia::textlayout::ParagraphStyle* s,
                                      milestro::skia::textlayout::StrutStyle* strutStyle) {
    return MilestroSkiaTextlayoutParagraphStyleSetStrutStyle(s, strutStyle);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetTextStyle (milestro::skia::textlayout::ParagraphStyle* s,
                                     milestro::skia::textlayout::TextStyle*& textStyle) {
    return MilestroSkiaTextlayoutParagraphStyleGetTextStyle(s, textStyle);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetTextStyle (milestro::skia::textlayout::ParagraphStyle* s,
                                                          milestro::skia::textlayout::TextStyle* textStyle) {
    return MilestroSkiaTextlayoutParagraphStyleSetTextStyle(s, textStyle);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetWritingMode (milestro::skia::textlayout::ParagraphStyle* s,
                                                            int32_t& writingMode) {
    return MilestroSkiaTextlayoutParagraphStyleGetWritingMode(s, writingMode);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetWritingMode (milestro::skia::textlayout::ParagraphStyle* s,
                                                            int32_t writingMode) {
    return MilestroSkiaTextlayoutParagraphStyleSetWritingMode(s, writingMode);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetTextDirection (milestro::skia::textlayout::ParagraphStyle* s,
                                                              int32_t& direction) {
    return MilestroSkiaTextlayoutParagraphStyleGetTextDirection(s, direction);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetTextDirection (milestro::skia::textlayout::ParagraphStyle* s,
                                                              int32_t direction) {
    return MilestroSkiaTextlayoutParagraphStyleSetTextDirection(s, direction);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetTextAlign (milestro::skia::textlayout::ParagraphStyle* s,
                                                          int32_t& align) {
    return MilestroSkiaTextlayoutParagraphStyleGetTextAlign(s, align);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetTextAlign (milestro::skia::textlayout::ParagraphStyle* s,
                                                          int32_t align) {
    return MilestroSkiaTextlayoutParagraphStyleSetTextAlign(s, align);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetTextIndent (milestro::skia::textlayout::ParagraphStyle* s,
                                                           float& value,
                                                           int32_t& isPercentage) {
    return MilestroSkiaTextlayoutParagraphStyleGetTextIndent(s, value, isPercentage);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetTextIndent (milestro::skia::textlayout::ParagraphStyle* s,
                                                           float value,
                                                           int32_t isPercentage) {
    return MilestroSkiaTextlayoutParagraphStyleSetTextIndent(s, value, isPercentage);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetMaxLines (milestro::skia::textlayout::ParagraphStyle* s,
                                                         uint64_t& maxLines) {
    return MilestroSkiaTextlayoutParagraphStyleGetMaxLines(s, maxLines);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetMaxLines (milestro::skia::textlayout::ParagraphStyle* s,
                                                         uint64_t maxLines) {
    return MilestroSkiaTextlayoutParagraphStyleSetMaxLines(s, maxLines);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleClearMaxLines (milestro::skia::textlayout::ParagraphStyle* s) {
    return MilestroSkiaTextlayoutParagraphStyleClearMaxLines(s);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetEllipsis (milestro::skia::textlayout::ParagraphStyle* s,
                                                         [[milize::CSharpType("byte*")]] uint8_t* ellipsis) {
    return MilestroSkiaTextlayoutParagraphStyleSetEllipsis(s, ellipsis);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetHeight (milestro::skia::textlayout::ParagraphStyle* s,
                                                       float& height) {
    return MilestroSkiaTextlayoutParagraphStyleGetHeight(s, height);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetHeight (milestro::skia::textlayout::ParagraphStyle* s,
                                                       float height) {
    return MilestroSkiaTextlayoutParagraphStyleSetHeight(s, height);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetTextHeightBehavior (milestro::skia::textlayout::ParagraphStyle* s,
                                              int32_t& behavior) {
    return MilestroSkiaTextlayoutParagraphStyleGetTextHeightBehavior(s, behavior);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetTextHeightBehavior (milestro::skia::textlayout::ParagraphStyle* s,
                                              int32_t behavior) {
    return MilestroSkiaTextlayoutParagraphStyleSetTextHeightBehavior(s, behavior);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleIsUnlimitedLines (milestro::skia::textlayout::ParagraphStyle* s,
                                                              int32_t& unlimitedLines) {
    return MilestroSkiaTextlayoutParagraphStyleIsUnlimitedLines(s, unlimitedLines);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleIsEllipsized (milestro::skia::textlayout::ParagraphStyle* s,
                                                          int32_t& isEllipsized) {
    return MilestroSkiaTextlayoutParagraphStyleIsEllipsized(s, isEllipsized);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetEffectiveAlign (milestro::skia::textlayout::ParagraphStyle* s,
                                          int32_t& effectiveAlign) {
    return MilestroSkiaTextlayoutParagraphStyleGetEffectiveAlign(s, effectiveAlign);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleIsHintingOn (milestro::skia::textlayout::ParagraphStyle* s,
                                                         int32_t& hintingIsOn) {
    return MilestroSkiaTextlayoutParagraphStyleIsHintingOn(s, hintingIsOn);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleTurnHintingOff (milestro::skia::textlayout::ParagraphStyle* s) {
    return MilestroSkiaTextlayoutParagraphStyleTurnHintingOff(s);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetReplaceTabCharacters (milestro::skia::textlayout::ParagraphStyle* s, int32_t& v) {
    return MilestroSkiaTextlayoutParagraphStyleGetReplaceTabCharacters(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetReplaceTabCharacters (milestro::skia::textlayout::ParagraphStyle* s, int32_t v) {
    return MilestroSkiaTextlayoutParagraphStyleSetReplaceTabCharacters(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetApplyRoundingHack (milestro::skia::textlayout::ParagraphStyle* s, int32_t& v) {
    return MilestroSkiaTextlayoutParagraphStyleGetApplyRoundingHack(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetApplyRoundingHack (milestro::skia::textlayout::ParagraphStyle* s, int32_t v) {
    return MilestroSkiaTextlayoutParagraphStyleSetApplyRoundingHack(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetRenderSoftHyphens (milestro::skia::textlayout::ParagraphStyle* s, int32_t& v) {
    return MilestroSkiaTextlayoutParagraphStyleGetRenderSoftHyphens(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetRenderSoftHyphens (milestro::skia::textlayout::ParagraphStyle* s, int32_t v) {
    return MilestroSkiaTextlayoutParagraphStyleSetRenderSoftHyphens(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetTextAutospace (milestro::skia::textlayout::ParagraphStyle* s,
                                                              int32_t& v) {
    return MilestroSkiaTextlayoutParagraphStyleGetTextAutospace(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetTextAutospace (milestro::skia::textlayout::ParagraphStyle* s,
                                                              int32_t v) {
    return MilestroSkiaTextlayoutParagraphStyleSetTextAutospace(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetEllipsisPosition (milestro::skia::textlayout::ParagraphStyle* s, int32_t& v) {
    return MilestroSkiaTextlayoutParagraphStyleGetEllipsisPosition(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetEllipsisPosition (milestro::skia::textlayout::ParagraphStyle* s, int32_t v) {
    return MilestroSkiaTextlayoutParagraphStyleSetEllipsisPosition(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetEllipsisMiddleRatio (milestro::skia::textlayout::ParagraphStyle* s, float& v) {
    return MilestroSkiaTextlayoutParagraphStyleGetEllipsisMiddleRatio(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetEllipsisMiddleRatio (milestro::skia::textlayout::ParagraphStyle* s, float v) {
    return MilestroSkiaTextlayoutParagraphStyleSetEllipsisMiddleRatio(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetLeadingDistribution (milestro::skia::textlayout::ParagraphStyle* s, int32_t& v) {
    return MilestroSkiaTextlayoutParagraphStyleGetLeadingDistribution(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetLeadingDistribution (milestro::skia::textlayout::ParagraphStyle* s, int32_t v) {
    return MilestroSkiaTextlayoutParagraphStyleSetLeadingDistribution(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetTextBoxTrim (milestro::skia::textlayout::ParagraphStyle* s,
                                                            int32_t& v) {
    return MilestroSkiaTextlayoutParagraphStyleGetTextBoxTrim(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetTextBoxTrim (milestro::skia::textlayout::ParagraphStyle* s,
                                                            int32_t v) {
    return MilestroSkiaTextlayoutParagraphStyleSetTextBoxTrim(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetTextBoxEdge (milestro::skia::textlayout::ParagraphStyle* s,
                                                            int32_t& overEdge,
                                                            int32_t& underEdge) {
    return MilestroSkiaTextlayoutParagraphStyleGetTextBoxEdge(s, overEdge, underEdge);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetTextBoxEdge (milestro::skia::textlayout::ParagraphStyle* s,
                                                            int32_t overEdge,
                                                            int32_t underEdge) {
    return MilestroSkiaTextlayoutParagraphStyleSetTextBoxEdge(s, overEdge, underEdge);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetWordBreak (milestro::skia::textlayout::ParagraphStyle* s,
                                                          int32_t& v) {
    return MilestroSkiaTextlayoutParagraphStyleGetWordBreak(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetWordBreak (milestro::skia::textlayout::ParagraphStyle* s,
                                                          int32_t v) {
    return MilestroSkiaTextlayoutParagraphStyleSetWordBreak(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetLineBreakStrictness (milestro::skia::textlayout::ParagraphStyle* s, int32_t& v) {
    return MilestroSkiaTextlayoutParagraphStyleGetLineBreakStrictness(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetLineBreakStrictness (milestro::skia::textlayout::ParagraphStyle* s, int32_t v) {
    return MilestroSkiaTextlayoutParagraphStyleSetLineBreakStrictness(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetTextWrapMode (milestro::skia::textlayout::ParagraphStyle* s,
                                                             int32_t& v) {
    return MilestroSkiaTextlayoutParagraphStyleGetTextWrapMode(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetTextWrapMode (milestro::skia::textlayout::ParagraphStyle* s,
                                                             int32_t v) {
    return MilestroSkiaTextlayoutParagraphStyleSetTextWrapMode(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleGetHangingPunctuation (milestro::skia::textlayout::ParagraphStyle* s, int32_t& v) {
    return MilestroSkiaTextlayoutParagraphStyleGetHangingPunctuation(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutParagraphStyleSetHangingPunctuation (milestro::skia::textlayout::ParagraphStyle* s, int32_t v) {
    return MilestroSkiaTextlayoutParagraphStyleSetHangingPunctuation(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleCreate (milestro::skia::textlayout::StrutStyle*& ret) {
    return MilestroSkiaTextlayoutStrutStyleCreate(ret);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleDestroy (milestro::skia::textlayout::StrutStyle*& ret) {
    return MilestroSkiaTextlayoutStrutStyleDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleSetFontFamilies (milestro::skia::textlayout::StrutStyle* s,
                                    [[milize::CSharpType("void**")]] uint8_t** families,
                                    uint32_t size) {
    return MilestroSkiaTextlayoutStrutStyleSetFontFamilies(s, families, size);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleSetFontFamilyTokens (milestro::skia::textlayout::StrutStyle* s,
                                        [[milize::CSharpType("void**")]] uint8_t** families,
                                        [[milize::CSharpType("int*")]] int32_t* familyKinds,
                                        uint32_t size) {
    return MilestroSkiaTextlayoutStrutStyleSetFontFamilyTokens(s, families, familyKinds, size);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleSetFontStyle (milestro::skia::textlayout::StrutStyle* s,
                                                      int32_t weight,
                                                      int32_t width,
                                                      int32_t slant) {
    return MilestroSkiaTextlayoutStrutStyleSetFontStyle(s, weight, width, slant);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleGetFontStyle (milestro::skia::textlayout::StrutStyle* s,
                                                      int32_t& weight,
                                                      int32_t& width,
                                                      int32_t& slant) {
    return MilestroSkiaTextlayoutStrutStyleGetFontStyle(s, weight, width, slant);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleSetFontSize (milestro::skia::textlayout::StrutStyle* s, float size) {
    return MilestroSkiaTextlayoutStrutStyleSetFontSize(s, size);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleGetFontSize (milestro::skia::textlayout::StrutStyle* s,
                                                     float& size) {
    return MilestroSkiaTextlayoutStrutStyleGetFontSize(s, size);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleSetHeight (milestro::skia::textlayout::StrutStyle* s, float height) {
    return MilestroSkiaTextlayoutStrutStyleSetHeight(s, height);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleGetHeight (milestro::skia::textlayout::StrutStyle* s,
                                                   float& height) {
    return MilestroSkiaTextlayoutStrutStyleGetHeight(s, height);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleSetLeading (milestro::skia::textlayout::StrutStyle* s,
                                                    float leading) {
    return MilestroSkiaTextlayoutStrutStyleSetLeading(s, leading);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleGetLeading (milestro::skia::textlayout::StrutStyle* s,
                                                    float& leading) {
    return MilestroSkiaTextlayoutStrutStyleGetLeading(s, leading);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleSetStrutEnabled (milestro::skia::textlayout::StrutStyle* s,
                                                         int32_t v) {
    return MilestroSkiaTextlayoutStrutStyleSetStrutEnabled(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleGetStrutEnabled (milestro::skia::textlayout::StrutStyle* s,
                                                         int32_t& v) {
    return MilestroSkiaTextlayoutStrutStyleGetStrutEnabled(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleSetForceStrutHeight (milestro::skia::textlayout::StrutStyle* s,
                                                             int32_t v) {
    return MilestroSkiaTextlayoutStrutStyleSetForceStrutHeight(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleGetForceStrutHeight (milestro::skia::textlayout::StrutStyle* s,
                                                             int32_t& v) {
    return MilestroSkiaTextlayoutStrutStyleGetForceStrutHeight(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleSetHeightOverride (milestro::skia::textlayout::StrutStyle* s,
                                                           int32_t v) {
    return MilestroSkiaTextlayoutStrutStyleSetHeightOverride(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleGetHeightOverride (milestro::skia::textlayout::StrutStyle* s,
                                                           int32_t& v) {
    return MilestroSkiaTextlayoutStrutStyleGetHeightOverride(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleSetHalfLeading (milestro::skia::textlayout::StrutStyle* s,
                                                        int32_t halfLeading) {
    return MilestroSkiaTextlayoutStrutStyleSetHalfLeading(s, halfLeading);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutStrutStyleGetHalfLeading (milestro::skia::textlayout::StrutStyle* s,
                                                        int32_t& halfLeading) {
    return MilestroSkiaTextlayoutStrutStyleGetHalfLeading(s, halfLeading);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleCreate (milestro::skia::textlayout::TextStyle*& ret) {
    return MilestroSkiaTextlayoutTextStyleCreate(ret);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleCreateRichTextBase (milestro::skia::textlayout::TextStyle* source,
                                                           milestro::skia::textlayout::TextStyle*& ret) {
    return MilestroSkiaTextlayoutTextStyleCreateRichTextBase(source, ret);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleDestroy (milestro::skia::textlayout::TextStyle*& ret) {
    return MilestroSkiaTextlayoutTextStyleDestroy(ret);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetColor (milestro::skia::textlayout::TextStyle* s,
                                                 int32_t r,
                                                 int32_t g,
                                                 int32_t b,
                                                 int32_t a) {
    return MilestroSkiaTextlayoutTextStyleSetColor(s, r, g, b, a);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetColor (milestro::skia::textlayout::TextStyle* s,
                                                 int32_t& r,
                                                 int32_t& g,
                                                 int32_t& b,
                                                 int32_t& a) {
    return MilestroSkiaTextlayoutTextStyleGetColor(s, r, g, b, a);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleHasBackground (milestro::skia::textlayout::TextStyle* s,
                                                      int32_t& ret) {
    return MilestroSkiaTextlayoutTextStyleHasBackground(s, ret);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetBackgroundColor (milestro::skia::textlayout::TextStyle* s,
                                                           int32_t r,
                                                           int32_t g,
                                                           int32_t b,
                                                           int32_t a) {
    return MilestroSkiaTextlayoutTextStyleSetBackgroundColor(s, r, g, b, a);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetBackgroundColor (milestro::skia::textlayout::TextStyle* s,
                                                           int32_t& r,
                                                           int32_t& g,
                                                           int32_t& b,
                                                           int32_t& a) {
    return MilestroSkiaTextlayoutTextStyleGetBackgroundColor(s, r, g, b, a);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleClearBackgroundColor (milestro::skia::textlayout::TextStyle* s) {
    return MilestroSkiaTextlayoutTextStyleClearBackgroundColor(s);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetDecoration (milestro::skia::textlayout::TextStyle* s,
                                                      int32_t& decoration) {
    return MilestroSkiaTextlayoutTextStyleGetDecoration(s, decoration);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetDecoration (milestro::skia::textlayout::TextStyle* s,
                                                      int32_t decoration) {
    return MilestroSkiaTextlayoutTextStyleSetDecoration(s, decoration);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetDecorationMode (milestro::skia::textlayout::TextStyle* s,
                                                          int32_t& decoration) {
    return MilestroSkiaTextlayoutTextStyleGetDecorationMode(s, decoration);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetDecorationMode (milestro::skia::textlayout::TextStyle* s,
                                                          int32_t decorationMode) {
    return MilestroSkiaTextlayoutTextStyleSetDecorationMode(s, decorationMode);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetDecorationColor (milestro::skia::textlayout::TextStyle* s,
                                                           int32_t& r,
                                                           int32_t& g,
                                                           int32_t& b,
                                                           int32_t& a) {
    return MilestroSkiaTextlayoutTextStyleGetDecorationColor(s, r, g, b, a);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetDecorationColor (milestro::skia::textlayout::TextStyle* s,
                                                           int32_t r,
                                                           int32_t g,
                                                           int32_t b,
                                                           int32_t a) {
    return MilestroSkiaTextlayoutTextStyleSetDecorationColor(s, r, g, b, a);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetDecorationStyle (milestro::skia::textlayout::TextStyle* s,
                                                           int32_t& decorationStyle) {
    return MilestroSkiaTextlayoutTextStyleGetDecorationStyle(s, decorationStyle);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetDecorationStyle (milestro::skia::textlayout::TextStyle* s,
                                                           int32_t decorationStyle) {
    return MilestroSkiaTextlayoutTextStyleSetDecorationStyle(s, decorationStyle);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetDecorationThicknessMultiplier (milestro::skia::textlayout::TextStyle* s,
                                                    float& multiplier) {
    return MilestroSkiaTextlayoutTextStyleGetDecorationThicknessMultiplier(s, multiplier);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetDecorationThicknessMultiplier (milestro::skia::textlayout::TextStyle* s,
                                                    float multiplier) {
    return MilestroSkiaTextlayoutTextStyleSetDecorationThicknessMultiplier(s, multiplier);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetFontStyle (milestro::skia::textlayout::TextStyle* s,
                                                     int32_t weight,
                                                     int32_t width,
                                                     int32_t slant) {
    return MilestroSkiaTextlayoutTextStyleSetFontStyle(s, weight, width, slant);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetFontStyle (milestro::skia::textlayout::TextStyle* s,
                                                     int32_t& weight,
                                                     int32_t& width,
                                                     int32_t& slant) {
    return MilestroSkiaTextlayoutTextStyleGetFontStyle(s, weight, width, slant);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleAddShadow (milestro::skia::textlayout::TextStyle* s,
                                                  int32_t colorR,
                                                  int32_t colorG,
                                                  int32_t colorB,
                                                  int32_t colorA,
                                                  float offsetX,
                                                  float offsetY,
                                                  double blurSigma) {
    return MilestroSkiaTextlayoutTextStyleAddShadow(s, colorR, colorG, colorB, colorA, offsetX, offsetY, blurSigma);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleResetShadow (milestro::skia::textlayout::TextStyle* s) {
    return MilestroSkiaTextlayoutTextStyleResetShadow(s);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetFontFeatureNumber (milestro::skia::textlayout::TextStyle* s,
                                                             uint64_t& num) {
    return MilestroSkiaTextlayoutTextStyleGetFontFeatureNumber(s, num);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleAddFontFeature (milestro::skia::textlayout::TextStyle* s,
                                                       [[milize::CSharpType("byte*")]] uint8_t* fontFeature,
                                                       int32_t value) {
    return MilestroSkiaTextlayoutTextStyleAddFontFeature(s, fontFeature, value);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetFontFeature (milestro::skia::textlayout::TextStyle* s,
                                                       [[milize::CSharpType("byte*")]] uint8_t* fontFeature,
                                                       int32_t value) {
    return MilestroSkiaTextlayoutTextStyleSetFontFeature(s, fontFeature, value);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleRemoveFontFeature (milestro::skia::textlayout::TextStyle* s,
                                     [[milize::CSharpType("byte*")]] uint8_t* fontFeature) {
    return MilestroSkiaTextlayoutTextStyleRemoveFontFeature(s, fontFeature);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleCopyFontFeaturesFrom (milestro::skia::textlayout::TextStyle* s,
                                                             milestro::skia::textlayout::TextStyle* other) {
    return MilestroSkiaTextlayoutTextStyleCopyFontFeaturesFrom(s, other);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleResetFontFeatures (milestro::skia::textlayout::TextStyle* s) {
    return MilestroSkiaTextlayoutTextStyleResetFontFeatures(s);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetFontSize (milestro::skia::textlayout::TextStyle* s, float size) {
    return MilestroSkiaTextlayoutTextStyleSetFontSize(s, size);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetFontSize (milestro::skia::textlayout::TextStyle* s, float& size) {
    return MilestroSkiaTextlayoutTextStyleGetFontSize(s, size);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetFontFamilies (milestro::skia::textlayout::TextStyle* s,
                                                        [[milize::CSharpType("void**")]] uint8_t** families,
                                                        uint32_t size) {
    return MilestroSkiaTextlayoutTextStyleSetFontFamilies(s, families, size);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetFontFamilyTokens (milestro::skia::textlayout::TextStyle* s,
                                       [[milize::CSharpType("void**")]] uint8_t** families,
                                       [[milize::CSharpType("int*")]] int32_t* familyKinds,
                                       uint32_t size) {
    return MilestroSkiaTextlayoutTextStyleSetFontFamilyTokens(s, families, familyKinds, size);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetBaselineShift (milestro::skia::textlayout::TextStyle* s,
                                                         float baselineShift) {
    return MilestroSkiaTextlayoutTextStyleSetBaselineShift(s, baselineShift);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetBaselineShift (milestro::skia::textlayout::TextStyle* s,
                                                         float& baselineShift) {
    return MilestroSkiaTextlayoutTextStyleGetBaselineShift(s, baselineShift);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetHeight (milestro::skia::textlayout::TextStyle* s, float height) {
    return MilestroSkiaTextlayoutTextStyleSetHeight(s, height);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetHeight (milestro::skia::textlayout::TextStyle* s, float& height) {
    return MilestroSkiaTextlayoutTextStyleGetHeight(s, height);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetHeightOverride (milestro::skia::textlayout::TextStyle* s,
                                                          int32_t v) {
    return MilestroSkiaTextlayoutTextStyleSetHeightOverride(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetHeightOverride (milestro::skia::textlayout::TextStyle* s,
                                                          int32_t& v) {
    return MilestroSkiaTextlayoutTextStyleGetHeightOverride(s, v);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetHalfLeading (milestro::skia::textlayout::TextStyle* s,
                                                       int32_t halfLeading) {
    return MilestroSkiaTextlayoutTextStyleSetHalfLeading(s, halfLeading);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetHalfLeading (milestro::skia::textlayout::TextStyle* s,
                                                       int32_t& halfLeading) {
    return MilestroSkiaTextlayoutTextStyleGetHalfLeading(s, halfLeading);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetLetterSpacing (milestro::skia::textlayout::TextStyle* s,
                                                         float letterSpacing) {
    return MilestroSkiaTextlayoutTextStyleSetLetterSpacing(s, letterSpacing);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetLetterSpacing (milestro::skia::textlayout::TextStyle* s,
                                                         float& letterSpacing) {
    return MilestroSkiaTextlayoutTextStyleGetLetterSpacing(s, letterSpacing);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetWordSpacing (milestro::skia::textlayout::TextStyle* s,
                                                       float wordSpacing) {
    return MilestroSkiaTextlayoutTextStyleSetWordSpacing(s, wordSpacing);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetWordSpacing (milestro::skia::textlayout::TextStyle* s,
                                                       float& wordSpacing) {
    return MilestroSkiaTextlayoutTextStyleGetWordSpacing(s, wordSpacing);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetTypeface (milestro::skia::textlayout::TextStyle* s,
                                                    milestro::skia::Typeface* typeFace) {
    return MilestroSkiaTextlayoutTextStyleSetTypeface(s, typeFace);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetLocale (milestro::skia::textlayout::TextStyle* s,
                                                  [[milize::CSharpType("byte*")]] uint8_t* locale) {
    return MilestroSkiaTextlayoutTextStyleSetLocale(s, locale);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetTextBaseline (milestro::skia::textlayout::TextStyle* s,
                                                        int32_t textBaseline) {
    return MilestroSkiaTextlayoutTextStyleSetTextBaseline(s, textBaseline);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetTextBaseline (milestro::skia::textlayout::TextStyle* s,
                                                        int32_t& textBaseline) {
    return MilestroSkiaTextlayoutTextStyleGetTextBaseline(s, textBaseline);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetPlaceholder (milestro::skia::textlayout::TextStyle* s) {
    return MilestroSkiaTextlayoutTextStyleSetPlaceholder(s);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleIsPlaceholder (milestro::skia::textlayout::TextStyle* s,
                                                      int32_t& isPlaceholder) {
    return MilestroSkiaTextlayoutTextStyleIsPlaceholder(s, isPlaceholder);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetOutline (milestro::skia::textlayout::TextStyle* s,
                                                   int32_t colorR,
                                                   int32_t colorG,
                                                   int32_t colorB,
                                                   int32_t colorA,
                                                   float width) {
    return MilestroSkiaTextlayoutTextStyleSetOutline(s, colorR, colorG, colorB, colorA, width);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetOutline (milestro::skia::textlayout::TextStyle* s,
                                                   int32_t& colorR,
                                                   int32_t& colorG,
                                                   int32_t& colorB,
                                                   int32_t& colorA,
                                                   float& width) {
    return MilestroSkiaTextlayoutTextStyleGetOutline(s, colorR, colorG, colorB, colorA, width);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleClearOutline (milestro::skia::textlayout::TextStyle* s) {
    return MilestroSkiaTextlayoutTextStyleClearOutline(s);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetFontVariationNumber (milestro::skia::textlayout::TextStyle* s,
                                                               uint64_t& num) {
    return MilestroSkiaTextlayoutTextStyleGetFontVariationNumber(s, num);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleGetFontVariationAt (milestro::skia::textlayout::TextStyle* s,
                                                           uint64_t index,
                                                           uint32_t& tag,
                                                           float& value) {
    return MilestroSkiaTextlayoutTextStyleGetFontVariationAt(s, index, tag, value);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleSetFontVariation (milestro::skia::textlayout::TextStyle* s,
                                                         uint32_t tag,
                                                         float value) {
    return MilestroSkiaTextlayoutTextStyleSetFontVariation(s, tag, value);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleRemoveFontVariation (milestro::skia::textlayout::TextStyle* s,
                                                            uint32_t tag) {
    return MilestroSkiaTextlayoutTextStyleRemoveFontVariation(s, tag);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleResetFontVariations (milestro::skia::textlayout::TextStyle* s) {
    return MilestroSkiaTextlayoutTextStyleResetFontVariations(s);
}

int64_t FrameworkBindingMilestroSkiaTextlayoutTextStyleCopyFontVariationsFrom (milestro::skia::textlayout::TextStyle* s,
                                          milestro::skia::textlayout::TextStyle* other) {
    return MilestroSkiaTextlayoutTextStyleCopyFontVariationsFrom(s, other);
}

int64_t FrameworkBindingMilestroStringComparatorCreate (milestro::unicode::StringComparator*& ret,
                                        [[milize::CSharpType("byte*")]] uint8_t* collation) {
    return MilestroStringComparatorCreate(ret, collation);
}

int64_t FrameworkBindingMilestroStringComparatorDestroy ([[milize::RefType("ref")]] milestro::unicode::StringComparator*& ret) {
    return MilestroStringComparatorDestroy(ret);
}

int64_t FrameworkBindingMilestroStringComparatorCompare (milestro::unicode::StringComparator* cmp,
                                         int32_t& result,
                                         [[milize::CSharpType("byte*")]] uint8_t* a,
                                         [[milize::CSharpType("byte*")]] uint8_t* b) {
    return MilestroStringComparatorCompare(cmp, result, a, b);
}

int64_t FrameworkBindingMilestroCopyAndLoadICU ([[milize::CSharpType("byte*")]] uint8_t* ptr,
                                uint64_t size,
                                [[milize::CSharpType("byte*")]] uint8_t* dir) {
    return MilestroCopyAndLoadICU(ptr, size, dir);
}

int64_t FrameworkBindingMilestroLoadICU ([[milize::CSharpType("byte*")]] uint8_t* ptr,
                         [[milize::CSharpType("byte*")]] uint8_t* dir) {
    return MilestroLoadICU(ptr, dir);
}

int64_t FrameworkBindingMilestroIsICULoaded (int32_t& loaded) {
    return MilestroIsICULoaded(loaded);
}

int64_t FrameworkBindingMilestroUnicodeNormalizerCreate (milestro::unicode::Normalizer*& ret,
                                         [[milize::CSharpType("byte*")]] uint8_t* name,
                                         int32_t mode) {
    return MilestroUnicodeNormalizerCreate(ret, name, mode);
}

int64_t FrameworkBindingMilestroUnicodeNormalizerDestroy ([[milize::RefType("ref")]] milestro::unicode::Normalizer*& ret) {
    return MilestroUnicodeNormalizerDestroy(ret);
}

int64_t FrameworkBindingMilestroUnicodeNormalizerNormalize (milestro::unicode::Normalizer* seg,
                                            milestro::game::model::BytesWrapper*& ret,
                                            [[milize::CSharpType("byte*")]] uint8_t* text) {
    return MilestroUnicodeNormalizerNormalize(seg, ret, text);
}

int64_t FrameworkBindingMilestroUnicodeSegmenterCreate (milestro::unicode::Segmenter*& ret,
                                        [[milize::CSharpType("byte*")]] uint8_t* locale,
                                        [[milize::CSharpType("byte*")]] uint8_t* text) {
    return MilestroUnicodeSegmenterCreate(ret, locale, text);
}

int64_t FrameworkBindingMilestroUnicodeSegmenterDestroy ([[milize::RefType("ref")]] milestro::unicode::Segmenter*& ret) {
    return MilestroUnicodeSegmenterDestroy(ret);
}

int64_t FrameworkBindingMilestroUnicodeSegmenterFirst (milestro::unicode::Segmenter* seg, int32_t& ret) {
    return MilestroUnicodeSegmenterFirst(seg, ret);
}

int64_t FrameworkBindingMilestroUnicodeSegmenterNext (milestro::unicode::Segmenter* seg, int32_t& ret) {
    return MilestroUnicodeSegmenterNext(seg, ret);
}

int64_t FrameworkBindingMilestroUnicodeSegmenterCurrent (milestro::unicode::Segmenter* seg, int32_t& ret) {
    return MilestroUnicodeSegmenterCurrent(seg, ret);
}

int64_t FrameworkBindingMilestroUnicodeSegmenterPrevious (milestro::unicode::Segmenter* seg, int32_t& ret) {
    return MilestroUnicodeSegmenterPrevious(seg, ret);
}

int64_t FrameworkBindingMilestroUnicodeSegmenterSubString (milestro::unicode::Segmenter* seg,
                                           milestro::game::model::BytesWrapper*& ret,
                                           int32_t start,
                                           int32_t len) {
    return MilestroUnicodeSegmenterSubString(seg, ret, start, len);
}

int64_t FrameworkBindingMilestroUnicodeTransliteratorCreate (milestro::unicode::Transliterator*& ret,
                                             [[milize::CSharpType("byte*")]] uint8_t* id,
                                             int32_t direction) {
    return MilestroUnicodeTransliteratorCreate(ret, id, direction);
}

int64_t FrameworkBindingMilestroUnicodeTransliteratorDestroy ([[milize::RefType("ref")]] milestro::unicode::Transliterator*& ret) {
    return MilestroUnicodeTransliteratorDestroy(ret);
}

int64_t FrameworkBindingMilestroUnicodeTransliteratorTransliterate (milestro::unicode::Transliterator* t,
                                                    milestro::game::model::BytesWrapper*& output,
                                                    [[milize::CSharpType("byte*")]] uint8_t* input) {
    return MilestroUnicodeTransliteratorTransliterate(t, output, input);
}

int64_t FrameworkBindingMilestroUnicodeCaseMapToUpper (milestro::game::model::BytesWrapper*& ret,
                                       [[milize::CSharpType("byte*")]] uint8_t* locale,
                                       [[milize::CSharpType("byte*")]] uint8_t* text) {
    return MilestroUnicodeCaseMapToUpper(ret, locale, text);
}

int64_t FrameworkBindingMilestroUnicodeCaseMapToLower (milestro::game::model::BytesWrapper*& ret,
                                       [[milize::CSharpType("byte*")]] uint8_t* locale,
                                       [[milize::CSharpType("byte*")]] uint8_t* text) {
    return MilestroUnicodeCaseMapToLower(ret, locale, text);
}

#ifdef __clang__
#pragma clang diagnostic pop
#endif

}
