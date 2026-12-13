#ifndef MILESTRO_GAME_INTERFACE_H
#define MILESTRO_GAME_INTERFACE_H

#include <cstdint>
#include <cstdlib>
#include <string>
#include <vector>

#ifdef MILESTRO_BUILDING_ENV

#include "milestro_game_types.h"
#include <Milestro/common/milestro_export_macros.h>

#else

#include "milestro_export_macros.h"
#include "milestro_game_types.h"

#endif

#ifdef __clang__
#pragma clang diagnostic push
#pragma clang diagnostic ignored "-Wunknown-attributes"
#endif

extern "C" {

// 返回值为大版本号 major
MILESTRO_API int64_t MilestroGetVersion(int32_t& major, int32_t& minor, int32_t& patch);
MILESTRO_API int64_t MilestroImeCancelComposition(int32_t& result);

[[milize::CSharpType("IntPtr")]] MILESTRO_API void* MilestroUnityRenderGetRenderEventAndDataFunc();
MILESTRO_API int64_t MilestroUnityRenderGetMetalRenderEventId(int32_t& eventId);
MILESTRO_API int64_t MilestroUnityRenderGetRenderTextureEventId(int32_t graphicsBackend, int32_t& eventId);
MILESTRO_API int64_t MilestroUnityRenderGetVulkanRenderEventIds(int32_t vulkanBackend,
                                                                int32_t& firstEventId,
                                                                int32_t& secondEventId);
MILESTRO_API int64_t MilestroUnityRenderEnqueueSubmission(int32_t graphicsBackend,
                                                          [[milize::CSharpType("IntPtr")]] void* submission);
MILESTRO_API int64_t MilestroUnityRenderCreateDrain(int32_t graphicsBackend,
                                                    int32_t vulkanBackend,
                                                    uint64_t batchToken,
                                                    [[milize::CSharpType("IntPtr")]] void*& drain);
MILESTRO_API int64_t MilestroUnityRenderGetDrainState([[milize::CSharpType("IntPtr")]] void* drain,
                                                      int32_t& queuePopped,
                                                      int32_t& completed);
MILESTRO_API int64_t
MilestroUnityRenderReleaseDrain([[milize::RefType("ref")]] [[milize::CSharpType("IntPtr")]] void*& drain);
MILESTRO_API int64_t
MilestroUnityRenderCancelUnissuedDrain([[milize::RefType("ref")]] [[milize::CSharpType("IntPtr")]] void*& drain);
MILESTRO_API int64_t MilestroUnityRenderRecordDrawCommands(milestro::skia::PictureDrawSnapshot*& ret,
                                                           [[milize::CSharpType("IntPtr")]] void* commands,
                                                           int32_t commandCount);
MILESTRO_API int64_t MilestroUnityRenderCreateVulkanTarget([[milize::CSharpType("IntPtr")]] void* nativeTexture,
                                                           int32_t width,
                                                           int32_t height,
                                                           int32_t vulkanBackend,
                                                           uint64_t deviceEpoch,
                                                           [[milize::CSharpType("IntPtr")]] void*& target,
                                                           uint64_t& generation);
MILESTRO_API int64_t
MilestroUnityRenderDestroyVulkanTarget([[milize::RefType("ref")]] [[milize::CSharpType("IntPtr")]] void*& target,
                                       uint64_t generation,
                                       uint64_t deviceEpoch,
                                       int32_t& retirementPending);
MILESTRO_API int64_t MilestroUnityRenderGetPayloadAbiInfo(uint32_t& abiVersion,
                                                          uint64_t& layoutFingerprint,
                                                          uint32_t& targetSize,
                                                          uint32_t& submissionSize,
                                                          uint32_t& targetEffectiveScaleOffset,
                                                          uint32_t& targetDeviceEpochOffset,
                                                          uint32_t& submissionTargetOffset,
                                                          uint32_t& submissionCompletedOffset);
MILESTRO_API int64_t MilestroUnityRenderGetDeviceEpoch(uint64_t& deviceEpoch);
MILESTRO_API int64_t MilestroUnityRenderGetDiagnosticsSnapshot(uint32_t& abiVersion,
                                                               uint32_t& structSize,
                                                               uint64_t& acceptedSubmissionCount,
                                                               uint64_t& rejectedSubmissionCount,
                                                               int32_t& hasLastAcceptedSubmission,
                                                               int32_t& lastAcceptedGraphicsBackend,
                                                               int32_t& lastAcceptedRasterWidth,
                                                               int32_t& lastAcceptedRasterHeight,
                                                               float& lastAcceptedEffectiveScale,
                                                               uint64_t& lastAcceptedDeviceEpoch,
                                                               uint64_t& currentDeviceEpoch);
MILESTRO_API int64_t MilestroUnityRenderCreateD3D12ExternalTexture(int32_t width,
                                                                   int32_t height,
                                                                   int32_t storageSrgb,
                                                                   int32_t preferredFormat,
                                                                   [[milize::CSharpType("IntPtr")]] void*& texture);
MILESTRO_API int64_t MilestroUnityRenderDestroyD3D12ExternalTexture(
        [[milize::RefType("ref")]] [[milize::CSharpType("IntPtr")]] void*& texture);
MILESTRO_API int64_t MilestroUnityRenderDestroyD3D11Target([[milize::CSharpType("IntPtr")]] void* nativeTexture);


MILESTRO_API int64_t
MilestroGameModelDataEnvelopDestroy([[milize::RefType("ref")]] milestro::game::model::DataEnvelop*& ret);
MILESTRO_API int64_t MilestroGameModelBytesWrapperCreate(milestro::game::model::BytesWrapper*& ret,
                                                         [[milize::CSharpType("byte*")]] uint8_t* ptr,
                                                         uint64_t size);
MILESTRO_API int64_t MilestroGameModelBytesWrapperCStr(milestro::game::model::BytesWrapper* ret,
                                                       [[milize::CSharpType("IntPtr")]] uint8_t*& ptr,
                                                       uint64_t& size);
MILESTRO_API int64_t MilestroGameModelNumberWrapperCreate(milestro::game::model::NumberWrapper*& ret, double number);
MILESTRO_API int64_t MilestroGameModelNumberWrapperValue(milestro::game::model::NumberWrapper* ret, double& value);

MILESTRO_API int64_t MilestroSkiaFontRegistryRegisterFontFromFile([[milize::CSharpType("byte*")]] uint8_t* path,
                                                                  uint64_t pathSize);
MILESTRO_API int64_t MilestroSkiaFontRegistryRegisterFontFromMemory([[milize::CSharpType("byte*")]] uint8_t* data,
                                                                    uint64_t dataSize,
                                                                    [[milize::CSharpType("byte*")]] uint8_t* alias,
                                                                    uint64_t aliasSize);
MILESTRO_API int64_t MilestroSkiaFontRegistryGetRegisteredFontFamilyList(milestro::skia::MilestroFontFamilyList*& ret);
MILESTRO_API int64_t MilestroSkiaFontRegistryResolveTypeface(milestro::skia::Font*& ret,
                                                             [[milize::CSharpType("byte*")]] uint8_t* family,
                                                             uint64_t familySize,
                                                             int32_t weight,
                                                             float size,
                                                             int32_t fallbackToSystem);
MILESTRO_API int64_t
MilestroSkiaFontRegistryResolveTypefaceFromFamilies(milestro::skia::Font*& ret,
                                                    [[milize::CSharpType("void**")]] uint8_t** families,
                                                    uint32_t familyCount,
                                                    int32_t weight,
                                                    float size,
                                                    int32_t fallbackToSystem);
MILESTRO_API int64_t
MilestroSkiaFontRegistryResolveTypefaceFromFamilyTokens(milestro::skia::Font*& ret,
                                                        [[milize::CSharpType("void**")]] uint8_t** families,
                                                        [[milize::CSharpType("int*")]] int32_t* familyKinds,
                                                        uint32_t familyCount,
                                                        int32_t weight,
                                                        float size,
                                                        int32_t fallbackToSystem);
MILESTRO_API int64_t MilestroSkiaFontRegistryResetFontFamilyKeywordMappings();
MILESTRO_API int64_t
MilestroSkiaFontRegistryReplaceFontFamilyKeywordMappings([[milize::CSharpType("void**")]] uint8_t** keywords,
                                                         [[milize::CSharpType("ulong*")]] uint64_t* keywordSizes,
                                                         [[milize::CSharpType("void**")]] uint8_t** families,
                                                         [[milize::CSharpType("int*")]] int32_t* familyKinds,
                                                         [[milize::CSharpType("uint*")]] uint32_t* familyCounts,
                                                         uint32_t mappingCount);
MILESTRO_API int64_t
MilestroSkiaFontRegistrySetFontFamilyKeywordMapping([[milize::CSharpType("byte*")]] uint8_t* keyword,
                                                    uint64_t keywordSize,
                                                    [[milize::CSharpType("void**")]] uint8_t** families,
                                                    [[milize::CSharpType("int*")]] int32_t* familyKinds,
                                                    uint32_t familyCount);

MILESTRO_API int64_t
MilestroSkiaFontFamilyListDestroy([[milize::RefType("ref")]] milestro::skia::MilestroFontFamilyList*& ret);
MILESTRO_API int64_t MilestroSkiaFontFamilyListGetSize(milestro::skia::MilestroFontFamilyList* list, uint64_t& size);
MILESTRO_API int64_t MilestroSkiaFontFamilyListRefElementAt(milestro::skia::MilestroFontFamilyList* list,
                                                            milestro::skia::MilestroFontFamilyInfo*& ret,
                                                            uint64_t index);
MILESTRO_API int64_t MilestroSkiaFontFamilyListGetElementAt(milestro::skia::MilestroFontFamilyList* list,
                                                            milestro::skia::MilestroFontFamilyInfo*& ret,
                                                            uint64_t index);
MILESTRO_API int64_t
MilestroSkiaFontFamilyInfoDestroy([[milize::RefType("ref")]] milestro::skia::MilestroFontFamilyInfo*& ret);
// Font registry string accessors intentionally return borrowed buffers instead of BytesWrapper.
// The caller must read them before the owning list/info is destroyed; this avoids an extra native copy.
MILESTRO_API int64_t MilestroSkiaFontFamilyInfoGetName(milestro::skia::MilestroFontFamilyInfo* ret,
                                                       [[milize::CSharpType("IntPtr")]] uint8_t*& ptr,
                                                       uint64_t& size);

MILESTRO_API int64_t MilestroSkiaFontRegistryGetRegisteredFontFaceList(milestro::skia::MilestroFontFaceList*& ret);
MILESTRO_API int64_t
MilestroSkiaFontFaceListDestroy([[milize::RefType("ref")]] milestro::skia::MilestroFontFaceList*& ret);
MILESTRO_API int64_t MilestroSkiaFontFaceListGetSize(milestro::skia::MilestroFontFaceList* list, uint64_t& size);
MILESTRO_API int64_t MilestroSkiaFontFaceListRefElementAt(milestro::skia::MilestroFontFaceList* list,
                                                          milestro::skia::MilestroFontFaceInfo*& ret,
                                                          uint64_t index);
MILESTRO_API int64_t MilestroSkiaFontFaceListGetElementAt(milestro::skia::MilestroFontFaceList* list,
                                                          milestro::skia::MilestroFontFaceInfo*& ret,
                                                          uint64_t index);
MILESTRO_API int64_t
MilestroSkiaFontFaceInfoDestroy([[milize::RefType("ref")]] milestro::skia::MilestroFontFaceInfo*& ret);
MILESTRO_API int64_t MilestroSkiaFontFaceInfoGetSourcePath(milestro::skia::MilestroFontFaceInfo* ret,
                                                           [[milize::CSharpType("IntPtr")]] uint8_t*& ptr,
                                                           uint64_t& size);
MILESTRO_API int64_t MilestroSkiaFontFaceInfoGetFamilyName(milestro::skia::MilestroFontFaceInfo* ret,
                                                           [[milize::CSharpType("IntPtr")]] uint8_t*& ptr,
                                                           uint64_t& size);
MILESTRO_API int64_t MilestroSkiaFontFaceInfoGetFaceIndex(milestro::skia::MilestroFontFaceInfo* ret, int32_t& value);
MILESTRO_API int64_t MilestroSkiaFontFaceInfoGetInstanceIndex(milestro::skia::MilestroFontFaceInfo* ret,
                                                              int32_t& value);
MILESTRO_API int64_t MilestroSkiaFontFaceInfoGetPackedIndex(milestro::skia::MilestroFontFaceInfo* ret, int32_t& value);
MILESTRO_API int64_t MilestroSkiaFontFaceInfoGetWeight(milestro::skia::MilestroFontFaceInfo* ret, int32_t& value);
MILESTRO_API int64_t MilestroSkiaFontFaceInfoGetWidth(milestro::skia::MilestroFontFaceInfo* ret, int32_t& value);
MILESTRO_API int64_t MilestroSkiaFontFaceInfoGetSlant(milestro::skia::MilestroFontFaceInfo* ret, int32_t& value);
MILESTRO_API int64_t MilestroSkiaFontFaceInfoGetFixedPitch(milestro::skia::MilestroFontFaceInfo* ret, int32_t& value);

MILESTRO_API int64_t MilestroSkiaTypefaceDestroy([[milize::RefType("ref")]] milestro::skia::Typeface*& ret);
MILESTRO_API int64_t MilestroSkiaTypefaceGetFamilyNameList(milestro::skia::Typeface* typeFace,
                                                           milestro::skia::MilestroTypefaceFamilyNameList*& ret);
MILESTRO_API int64_t MilestroSkiaTypefaceFamilyNameListDestroy(
        [[milize::RefType("ref")]] milestro::skia::MilestroTypefaceFamilyNameList*& ret);
MILESTRO_API int64_t MilestroSkiaTypefaceFamilyNameListGetSize(milestro::skia::MilestroTypefaceFamilyNameList* list,
                                                               uint64_t& size);
MILESTRO_API int64_t
MilestroSkiaTypefaceFamilyNameListRefElementAt(milestro::skia::MilestroTypefaceFamilyNameList* list,
                                               milestro::skia::FontFamilyName*& ret,
                                               uint64_t index);
MILESTRO_API int64_t
MilestroSkiaTypefaceFamilyNameListGetElementAt(milestro::skia::MilestroTypefaceFamilyNameList* list,
                                               milestro::skia::FontFamilyName*& ret,
                                               uint64_t index);
MILESTRO_API int64_t
MilestroSkiaTypefaceFamilyNameDestroy([[milize::RefType("ref")]] milestro::skia::FontFamilyName*& ret);
MILESTRO_API int64_t MilestroSkiaTypefaceFamilyNameGetName(milestro::skia::FontFamilyName* ret,
                                                           [[milize::CSharpType("IntPtr")]] uint8_t*& ptr,
                                                           uint64_t& size);
MILESTRO_API int64_t MilestroSkiaTypefaceFamilyNameGetLanguage(milestro::skia::FontFamilyName* ret,
                                                               [[milize::CSharpType("IntPtr")]] uint8_t*& ptr,
                                                               uint64_t& size);

MILESTRO_API int64_t MilestroSkiaFontDestroy([[milize::RefType("ref")]] milestro::skia::Font*& ret);
MILESTRO_API int64_t MilestroSkiaFontGetPath(milestro::skia::Font* font, milestro::skia::Path*& path, uint16_t glyphId);
MILESTRO_API int64_t MilestroSkiaFontGetMetrics(milestro::skia::Font* font,
                                                float& ascent,
                                                float& descent,
                                                float& leading);
MILESTRO_API int64_t MilestroSkiaFontMeasureText(milestro::skia::Font* font,
                                                 [[milize::CSharpType("byte*")]] const uint8_t* text,
                                                 uint64_t textSize,
                                                 float& boundsLeft,
                                                 float& boundsTop,
                                                 float& boundsRight,
                                                 float& boundsBottom,
                                                 float& advanceX);
MILESTRO_API int64_t MilestroSkiaTextDrawSnapshotCreate(milestro::skia::TextLineDrawSnapshot*& ret,
                                                        milestro::skia::Font* font,
                                                        [[milize::CSharpType("byte*")]] const uint8_t* text,
                                                        uint64_t textSize,
                                                        int32_t r,
                                                        int32_t g,
                                                        int32_t b,
                                                        int32_t a);
MILESTRO_API int64_t
MilestroSkiaTextDrawSnapshotDestroy([[milize::RefType("ref")]] milestro::skia::TextLineDrawSnapshot*& ret);
MILESTRO_API int64_t MilestroSkiaReusableTextDrawSnapshotCreate(milestro::skia::TextLineDrawSnapshot*& ret,
                                                                milestro::skia::Font* font,
                                                                uint64_t capacity,
                                                                int32_t r,
                                                                int32_t g,
                                                                int32_t b,
                                                                int32_t a);
MILESTRO_API int64_t MilestroSkiaReusableTextDrawSnapshotUpdateText(milestro::skia::TextLineDrawSnapshot* ret,
                                                                    [[milize::CSharpType("byte*")]] const uint8_t* text,
                                                                    uint64_t textSize);
MILESTRO_API int64_t MilestroSkiaReusableTextDrawSnapshotCopyTextFrom(milestro::skia::TextLineDrawSnapshot* ret,
                                                                      milestro::skia::TextLineDrawSnapshot* source);
MILESTRO_API int64_t MilestroSkiaReusableTextDrawSnapshotMeasureText(milestro::skia::TextLineDrawSnapshot* ret,
                                                                     float& boundsLeft,
                                                                     float& boundsTop,
                                                                     float& boundsRight,
                                                                     float& boundsBottom,
                                                                     float& advanceX);
MILESTRO_API int64_t
MilestroSkiaReusableTextDrawSnapshotDestroy([[milize::RefType("ref")]] milestro::skia::TextLineDrawSnapshot*& ret);
MILESTRO_API int64_t MilestroSkiaPictureDrawSnapshotRetain(milestro::skia::PictureDrawSnapshot* snapshot);
MILESTRO_API int64_t
MilestroSkiaPictureDrawSnapshotDestroy([[milize::RefType("ref")]] milestro::skia::PictureDrawSnapshot*& ret);

MILESTRO_API int64_t MilestroSkiaGlyphLayoutSnapshotCreateFromText(milestro::skia::TextLineDrawSnapshot* source,
                                                                   milestro::skia::GlyphLayoutSnapshot*& ret);
MILESTRO_API int64_t MilestroSkiaReusableTextDrawSnapshotCopyGlyphs(milestro::skia::TextLineDrawSnapshot* source,
                                                                    [[milize::CSharpType("byte*")]] uint8_t* fontData,
                                                                    [[milize::CSharpType("byte*")]] uint8_t* glyphData,
                                                                    uint64_t capacityBytes,
                                                                    uint64_t& count);
MILESTRO_API int64_t
MilestroSkiaReusableTextDrawSnapshotCopyLayoutGlyphs(milestro::skia::TextLineDrawSnapshot* source,
                                                     [[milize::CSharpType("byte*")]] uint8_t* glyphData,
                                                     uint64_t capacityBytes,
                                                     uint64_t& count);
MILESTRO_API int64_t MilestroSkiaReusableTextDrawSnapshotGetRasterBounds(milestro::skia::TextLineDrawSnapshot* source,
                                                                         uint64_t index,
                                                                         float scale,
                                                                         float phaseX,
                                                                         float phaseY,
                                                                         int32_t& left,
                                                                         int32_t& top,
                                                                         int32_t& width,
                                                                         int32_t& height);
MILESTRO_API int64_t MilestroSkiaReusableTextDrawSnapshotRasterize(milestro::skia::TextLineDrawSnapshot* source,
                                                                   uint64_t index,
                                                                   float scale,
                                                                   float phaseX,
                                                                   float phaseY,
                                                                   [[milize::CSharpType("byte*")]] uint8_t* pixels,
                                                                   uint64_t capacity);
MILESTRO_API int64_t MilestroSkiaGlyphLayoutSnapshotCreateFromParagraph(milestro::skia::textlayout::Paragraph* source,
                                                                        milestro::skia::GlyphLayoutSnapshot*& ret);
MILESTRO_API int64_t
MilestroSkiaGlyphLayoutSnapshotDestroy([[milize::RefType("ref")]] milestro::skia::GlyphLayoutSnapshot*& ret);
MILESTRO_API int64_t MilestroSkiaGlyphLayoutSnapshotGetGlyphCount(milestro::skia::GlyphLayoutSnapshot* snapshot,
                                                                  uint64_t& count);
MILESTRO_API int64_t MilestroSkiaGlyphLayoutSnapshotCopyGlyphs(milestro::skia::GlyphLayoutSnapshot* snapshot,
                                                               [[milize::CSharpType("byte*")]] uint8_t* data,
                                                               uint64_t capacityBytes);
MILESTRO_API int64_t MilestroSkiaGlyphLayoutSnapshotGetRasterBounds(milestro::skia::GlyphLayoutSnapshot* snapshot,
                                                                    uint64_t index,
                                                                    float scale,
                                                                    float phaseX,
                                                                    float phaseY,
                                                                    int32_t& left,
                                                                    int32_t& top,
                                                                    int32_t& width,
                                                                    int32_t& height);
MILESTRO_API int64_t MilestroSkiaGlyphLayoutSnapshotRasterize(milestro::skia::GlyphLayoutSnapshot* snapshot,
                                                              uint64_t index,
                                                              float scale,
                                                              float phaseX,
                                                              float phaseY,
                                                              [[milize::CSharpType("byte*")]] uint8_t* pixels,
                                                              uint64_t capacity);

MILESTRO_API int64_t MilestroSkiaPathDestroy(milestro::skia::Path*& ret);
MILESTRO_API int64_t MilestroSkiaPathToAATriangles(milestro::skia::Path* p,
                                                   milestro::skia::VertexData*& vertexData,
                                                   float tolerance);

MILESTRO_API int64_t MilestroSkiaSvgCreate(milestro::skia::Svg*& ret,
                                           [[milize::CSharpType("void*")]] void* data,
                                           uint64_t size);
MILESTRO_API int64_t MilestroSkiaSvgDestroy(milestro::skia::Svg*& ret);
MILESTRO_API int64_t MilestroSkiaSvgRender(milestro::skia::Svg* svg, milestro::skia::Canvas* canvas);
MILESTRO_API int64_t MilestroSkiaSvgRasterize(milestro::skia::Svg* svg, milestro::skia::Image*& image);

MILESTRO_API int64_t MilestroSkiaVertexDataDestroy(milestro::skia::VertexData*& ret);
MILESTRO_API int64_t MilestroSkiaVertexDataGetVertexCount(milestro::skia::VertexData* d, uint64_t& numVertices);
MILESTRO_API int64_t MilestroSkiaVertexDataGetVertexSize(milestro::skia::VertexData* d, uint64_t& vertexSize);
MILESTRO_API int64_t MilestroSkiaVertexDataFillData(milestro::skia::VertexData* d,
                                                    [[milize::CSharpType("void*")]] void* dst);

MILESTRO_API int64_t MilestroSkiaFontCollectionClearCaches();
MILESTRO_API int64_t MilestroSkiaFontCollectionIsFontFallbackEnabled(int32_t& enabled);
MILESTRO_API int64_t MilestroSkiaFontCollectionSetFontFallbackEnabled(int32_t enabled);

MILESTRO_API int64_t MilestroSkiaCanvasCreate(milestro::skia::Canvas*& ret, int32_t width, int32_t height);
MILESTRO_API int64_t MilestroSkiaCanvasCreateWithMemory(milestro::skia::Canvas*& ret,
                                                        int32_t width,
                                                        int32_t height,
                                                        [[milize::CSharpType("void*")]] void* pixels,
                                                        int64_t verticalFlip,
                                                        int64_t clearPixels);
MILESTRO_API int64_t MilestroSkiaCanvasDestroy(milestro::skia::Canvas*& ret);
MILESTRO_API int64_t MilestroSkiaCanvasGetTexture(milestro::skia::Canvas* ret,
                                                  [[milize::CSharpType("void*")]] void* targetSpace);
MILESTRO_API int64_t MilestroSkiaCanvasDrawImageSimple(milestro::skia::Canvas* ret,
                                                       milestro::skia::Image* image,
                                                       float x,
                                                       float y);
MILESTRO_API int64_t MilestroSkiaCanvasDrawImage(milestro::skia::Canvas* ret,
                                                 milestro::skia::Image* image,
                                                 float srcLeft,
                                                 float srcTop,
                                                 float srcRight,
                                                 float srcBottom,
                                                 float dstLeft,
                                                 float dstTop,
                                                 float dstRight,
                                                 float dstBottom);

MILESTRO_API int64_t MilestroSkiaImageCreate(milestro::skia::Image*& ret,
                                             [[milize::CSharpType("void*")]] void* data,
                                             uint64_t size);
MILESTRO_API int64_t MilestroSkiaImageSetColorType(milestro::skia::Image* img, int32_t targetColorType);
MILESTRO_API int64_t MilestroSkiaImageGetWidth(milestro::skia::Image* img, int32_t& width);
MILESTRO_API int64_t MilestroSkiaImageGetHeight(milestro::skia::Image* img, int32_t& height);
MILESTRO_API int64_t MilestroSkiaImageReadRgba(milestro::skia::Image* img, uint8_t* pixels, uint64_t size);
MILESTRO_API int64_t MilestroSkiaImageDestroy(milestro::skia::Image*& ret);

MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphDestroy(milestro::skia::textlayout::Paragraph*& ret);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphRetain(milestro::skia::textlayout::Paragraph* p);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphLayout(milestro::skia::textlayout::Paragraph* p, float width);
MILESTRO_API int64_t MilestroSkiaTextlayoutContainsStrongRtl([[milize::CSharpType("byte*")]] uint8_t* text,
                                                             uint64_t size,
                                                             int32_t& containsStrongRtl);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphLayoutWithInlineExtent(milestro::skia::textlayout::Paragraph* p,
                                                                           float inlineExtent);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphGetWritingMode(milestro::skia::textlayout::Paragraph* p,
                                                                   int32_t& writingMode);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphGetLayoutMetrics(milestro::skia::textlayout::Paragraph* p,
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
                                                                     uint64_t& columnCount);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphGetColumnMetrics(milestro::skia::textlayout::Paragraph* p,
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
                                                                     uint64_t& utf16EndIncludingNewline);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphGetHeight(milestro::skia::textlayout::Paragraph* p, float& height);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphGetLongestLine(milestro::skia::textlayout::Paragraph* p,
                                                                   float& longestLine);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphGetMinIntrinsicWidth(milestro::skia::textlayout::Paragraph* p,
                                                                         float& minIntrinsicWidth);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphGetMaxIntrinsicWidth(milestro::skia::textlayout::Paragraph* p,
                                                                         float& maxIntrinsicWidth);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphResolveNoWrapContentWidth(milestro::skia::textlayout::Paragraph* p,
                                                                              uint64_t utf16Length,
                                                                              float& width);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphHitTestRange(milestro::skia::textlayout::Paragraph* p,
                                                                 uint64_t startUtf16,
                                                                 uint64_t endUtf16,
                                                                 float x,
                                                                 float y,
                                                                 int32_t& hit);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphGetPositionAtUtf16(milestro::skia::textlayout::Paragraph* p,
                                                                       uint64_t utf16,
                                                                       float& x,
                                                                       float& y,
                                                                       int32_t& found);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphForEachRectInRange(milestro::skia::textlayout::Paragraph* p,
                                                  uint64_t startUtf16,
                                                  uint64_t endUtf16,
                                                  [[milize::CSharpType("IntPtr")]] void* context,
                                                  MilestroSkiaTextlayoutParagraphRectCallback callback);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphForEachInlineRectInRange(milestro::skia::textlayout::Paragraph* p,
                                                        uint64_t startUtf16,
                                                        uint64_t endUtf16,
                                                        int32_t excludePlaceholders,
                                                        [[milize::CSharpType("IntPtr")]] void* context,
                                                        MilestroSkiaTextlayoutParagraphRectCallback callback);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphGetRectsForPlaceholders(milestro::skia::textlayout::Paragraph* p,
                                                       [[milize::CSharpType("IntPtr")]] void* context,
                                                       MilestroSkiaTextlayoutParagraphRectCallback callback);
// Text queries below take UTF-16 code unit offsets. Rect/point coordinates are paragraph-local.
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphForEachTextBoxInRange(milestro::skia::textlayout::Paragraph* p,
                                                     uint64_t startUtf16,
                                                     uint64_t endUtf16,
                                                     int32_t heightStyle,
                                                     int32_t widthStyle,
                                                     [[milize::CSharpType("IntPtr")]] void* context,
                                                     MilestroSkiaTextlayoutParagraphTextBoxCallback callback);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphGetGlyphInfoAtUtf16(milestro::skia::textlayout::Paragraph* p,
                                                                        uint64_t utf16,
                                                                        float& left,
                                                                        float& top,
                                                                        float& right,
                                                                        float& bottom,
                                                                        uint64_t& clusterStartUtf16,
                                                                        uint64_t& clusterEndUtf16,
                                                                        int32_t& direction,
                                                                        int32_t& isEllipsis,
                                                                        int32_t& found);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphGetClosestGlyphInfoAt(milestro::skia::textlayout::Paragraph* p,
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
                                                                          int32_t& found);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphGetGlyphPositionAtCoordinate(milestro::skia::textlayout::Paragraph* p,
                                                            float x,
                                                            float y,
                                                            int32_t& position,
                                                            int32_t& affinity);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphGetWordBoundary(milestro::skia::textlayout::Paragraph* p,
                                                                    uint64_t utf16,
                                                                    uint64_t& startUtf16,
                                                                    uint64_t& endUtf16);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphGetLineCount(milestro::skia::textlayout::Paragraph* p,
                                                                 uint64_t& count);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphGetLineMetricsAt(milestro::skia::textlayout::Paragraph* p,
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
                                                                     float& height);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphGetLineNumberAtUtf16(milestro::skia::textlayout::Paragraph* p,
                                                                         uint64_t utf16,
                                                                         int32_t& lineNumber);
MILESTRO_API int64_t MilestroSkiaTextlayoutResolveNoWrapProbeLayoutWidth(uint64_t textSize,
                                                                         float fontSize,
                                                                         float viewportWidth,
                                                                         float& width);
MILESTRO_API int64_t MilestroSkiaTextlayoutResolveNoWrapLayoutWidth(float viewportWidth,
                                                                    float contentWidth,
                                                                    float& width);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphPaint(milestro::skia::textlayout::Paragraph* p,
                                                          milestro::skia::Canvas* canvas,
                                                          float x,
                                                          float y);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphGetGraphemeCount(milestro::skia::textlayout::Paragraph* p,
                                                                     uint64_t& count);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphGetGraphemeUtf16Range(milestro::skia::textlayout::Paragraph* p,
                                                                          uint64_t graphemeIndex,
                                                                          uint64_t& startUtf16,
                                                                          uint64_t& endUtf16,
                                                                          int32_t& found);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphGetGraphemeIndexAtUtf16(milestro::skia::textlayout::Paragraph* p,
                                                                            uint64_t utf16Offset,
                                                                            uint64_t& graphemeIndex);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphPaintRevealed(milestro::skia::textlayout::Paragraph* p,
                                                                  milestro::skia::Canvas* canvas,
                                                                  float x,
                                                                  float y,
                                                                  float revealedGraphemes,
                                                                  float fadeGraphemes,
                                                                  float fadeOffsetY);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphSplitGlyph(milestro::skia::textlayout::Paragraph* p,
                                          [[milize::CSharpType("IntPtr")]] void* context,
                                          float x,
                                          float y,
                                          MilestroSkiaTextlayoutParagraphSplitGlyphCallback callback);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphToSDF(milestro::skia::textlayout::Paragraph* p,
                                                          int32_t sdfWidth,
                                                          int32_t sdfHeight,
                                                          float sdfScale,
                                                          float x,
                                                          float y,
                                                          [[milize::CSharpType("void*")]] void* distanceField);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphToPath(milestro::skia::textlayout::Paragraph* p,
                                                           milestro::skia::Path*& path,
                                                           float x,
                                                           float y);

MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextCreate(milestro::skia::textlayout::EditableText*& ret,
                                         milestro::skia::textlayout::ParagraphStyle* paragraphStyle,
                                         milestro::skia::textlayout::TextStyle* textStyle);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextDestroy([[milize::RefType("ref")]] milestro::skia::textlayout::EditableText*& ret);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextCreateDrawSnapshot(milestro::skia::textlayout::EditableText* editableText,
                                                     milestro::skia::textlayout::EditableTextDrawSnapshot*& ret);
MILESTRO_API int64_t MilestroSkiaTextlayoutEditableTextDrawSnapshotDestroy(
        [[milize::RefType("ref")]] milestro::skia::textlayout::EditableTextDrawSnapshot*& ret);
MILESTRO_API int64_t MilestroSkiaTextlayoutEditableTextSetText(milestro::skia::textlayout::EditableText* editableText,
                                                               [[milize::CSharpType("void*")]] void* text,
                                                               uint64_t size);
MILESTRO_API int64_t MilestroSkiaTextlayoutEditableTextGetText(milestro::skia::textlayout::EditableText* editableText,
                                                               milestro::game::model::BytesWrapper*& value);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSetViewport(milestro::skia::textlayout::EditableText* editableText,
                                              float width,
                                              float height);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSetSoftWrap(milestro::skia::textlayout::EditableText* editableText, int32_t softWrap);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextGetSoftWrap(milestro::skia::textlayout::EditableText* editableText,
                                              int32_t& softWrap);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSetFocused(milestro::skia::textlayout::EditableText* editableText, int32_t focused);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextGetFocused(milestro::skia::textlayout::EditableText* editableText, int32_t& focused);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSetTextOverflow(milestro::skia::textlayout::EditableText* editableText,
                                                  int32_t textOverflow);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextGetTextOverflow(milestro::skia::textlayout::EditableText* editableText,
                                                  int32_t& textOverflow);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSetEllipsis(milestro::skia::textlayout::EditableText* editableText,
                                              [[milize::CSharpType("void*")]] void* text,
                                              uint64_t size);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSetMaskInput(milestro::skia::textlayout::EditableText* editableText,
                                               int32_t maskInput);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextGetMaskInput(milestro::skia::textlayout::EditableText* editableText,
                                               int32_t& maskInput);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSetMaskChar(milestro::skia::textlayout::EditableText* editableText,
                                              [[milize::CSharpType("void*")]] void* text,
                                              uint64_t size);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSetCaretColor(milestro::skia::textlayout::EditableText* editableText,
                                                int32_t r,
                                                int32_t g,
                                                int32_t b,
                                                int32_t a);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSetSelectionColor(milestro::skia::textlayout::EditableText* editableText,
                                                    int32_t r,
                                                    int32_t g,
                                                    int32_t b,
                                                    int32_t a);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSetCaretWidth(milestro::skia::textlayout::EditableText* editableText, float width);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSetCaretVisible(milestro::skia::textlayout::EditableText* editableText,
                                                  int32_t visible);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSetAutoMargin(milestro::skia::textlayout::EditableText* editableText,
                                                int32_t left,
                                                int32_t top,
                                                int32_t right,
                                                int32_t bottom);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextGetAutoMargin(milestro::skia::textlayout::EditableText* editableText,
                                                int32_t& left,
                                                int32_t& top,
                                                int32_t& right,
                                                int32_t& bottom);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextInsertText(milestro::skia::textlayout::EditableText* editableText,
                                             [[milize::CSharpType("void*")]] void* text,
                                             uint64_t size);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSetComposition(milestro::skia::textlayout::EditableText* editableText,
                                                 [[milize::CSharpType("void*")]] void* text,
                                                 uint64_t size,
                                                 int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextCommitComposition(milestro::skia::textlayout::EditableText* editableText,
                                                    [[milize::CSharpType("void*")]] void* text,
                                                    uint64_t size,
                                                    int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextClearComposition(milestro::skia::textlayout::EditableText* editableText,
                                                   int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextDeleteBackward(milestro::skia::textlayout::EditableText* editableText,
                                                 int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextDeleteForward(milestro::skia::textlayout::EditableText* editableText,
                                                int32_t& changed);
MILESTRO_API int64_t MilestroSkiaTextlayoutEditableTextUndo(milestro::skia::textlayout::EditableText* editableText,
                                                            int32_t& changed);
MILESTRO_API int64_t MilestroSkiaTextlayoutEditableTextRedo(milestro::skia::textlayout::EditableText* editableText,
                                                            int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextBreakUndoGroup(milestro::skia::textlayout::EditableText* editableText);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextMovePrevious(milestro::skia::textlayout::EditableText* editableText,
                                               int32_t& changed);
MILESTRO_API int64_t MilestroSkiaTextlayoutEditableTextMoveNext(milestro::skia::textlayout::EditableText* editableText,
                                                                int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextMovePreviousExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                                 int32_t extendSelection,
                                                                 int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextMoveNextExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                             int32_t extendSelection,
                                                             int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextMoveUpExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                           int32_t extendSelection,
                                                           int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextMoveDownExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                             int32_t extendSelection,
                                                             int32_t& changed);
MILESTRO_API int64_t MilestroSkiaTextlayoutEditableTextMoveLineStartExtendingSelection(
        milestro::skia::textlayout::EditableText* editableText,
        int32_t extendSelection,
        int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextMoveLineEndExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                                int32_t extendSelection,
                                                                int32_t& changed);
MILESTRO_API int64_t MilestroSkiaTextlayoutEditableTextMoveDocumentStartExtendingSelection(
        milestro::skia::textlayout::EditableText* editableText,
        int32_t extendSelection,
        int32_t& changed);
MILESTRO_API int64_t MilestroSkiaTextlayoutEditableTextMoveDocumentEndExtendingSelection(
        milestro::skia::textlayout::EditableText* editableText,
        int32_t extendSelection,
        int32_t& changed);
MILESTRO_API int64_t MilestroSkiaTextlayoutEditableTextHitTest(milestro::skia::textlayout::EditableText* editableText,
                                                               float x,
                                                               float y,
                                                               int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextHitTestExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                            float x,
                                                            float y,
                                                            int32_t extendSelection,
                                                            int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextEnsureCaretVisible(milestro::skia::textlayout::EditableText* editableText);
MILESTRO_API int64_t MilestroSkiaTextlayoutEditableTextScrollByX(milestro::skia::textlayout::EditableText* editableText,
                                                                 float delta,
                                                                 int32_t& changed);
MILESTRO_API int64_t MilestroSkiaTextlayoutEditableTextScrollByY(milestro::skia::textlayout::EditableText* editableText,
                                                                 float delta,
                                                                 int32_t& changed);
MILESTRO_API int64_t MilestroSkiaTextlayoutEditableTextGetCursor(milestro::skia::textlayout::EditableText* editableText,
                                                                 uint64_t& utf8Offset,
                                                                 uint64_t& utf16Offset,
                                                                 int32_t& affinity);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSetCursorUtf8(milestro::skia::textlayout::EditableText* editableText,
                                                uint64_t utf8Offset,
                                                int32_t affinity);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextGetSelection(milestro::skia::textlayout::EditableText* editableText,
                                               uint64_t& anchorUtf8,
                                               uint64_t& focusUtf8,
                                               uint64_t& startUtf8,
                                               uint64_t& endUtf8,
                                               int32_t& anchorAffinity,
                                               int32_t& focusAffinity,
                                               int32_t& hasSelection);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextGetSelectedText(milestro::skia::textlayout::EditableText* editableText,
                                                  milestro::game::model::BytesWrapper*& ret);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSetSelectionUtf8(milestro::skia::textlayout::EditableText* editableText,
                                                   uint64_t anchorUtf8,
                                                   uint64_t focusUtf8,
                                                   int32_t anchorAffinity,
                                                   int32_t focusAffinity,
                                                   int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextClearSelection(milestro::skia::textlayout::EditableText* editableText,
                                                 int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextDeleteWordBackward(milestro::skia::textlayout::EditableText* editableText,
                                                     int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextDeleteWordForward(milestro::skia::textlayout::EditableText* editableText,
                                                    int32_t& changed);
MILESTRO_API int64_t MilestroSkiaTextlayoutEditableTextMovePreviousWordExtendingSelection(
        milestro::skia::textlayout::EditableText* editableText,
        int32_t extendSelection,
        int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextMoveNextWordExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                                 int32_t extendSelection,
                                                                 int32_t stopAtWordEnd,
                                                                 int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextMovePageUpExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                               int32_t extendSelection,
                                                               int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextMovePageDownExtendingSelection(milestro::skia::textlayout::EditableText* editableText,
                                                                 int32_t extendSelection,
                                                                 int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSelectWordAt(milestro::skia::textlayout::EditableText* editableText,
                                               float x,
                                               float y,
                                               int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSelectParagraphAt(milestro::skia::textlayout::EditableText* editableText,
                                                    float x,
                                                    float y,
                                                    int32_t& changed);
// direction: 0 = left-to-right, 1 = right-to-left, 2 = auto (first strong character).
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextSetParagraphDirection(milestro::skia::textlayout::EditableText* editableText,
                                                        int32_t direction);
MILESTRO_API int64_t MilestroSkiaTextlayoutEditableTextSelectAll(milestro::skia::textlayout::EditableText* editableText,
                                                                 int32_t& changed);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextUtf8ToUtf16(milestro::skia::textlayout::EditableText* editableText,
                                              uint64_t utf8Offset,
                                              uint64_t& utf16Offset);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextUtf16ToUtf8(milestro::skia::textlayout::EditableText* editableText,
                                              uint64_t utf16Offset,
                                              uint64_t& utf8Offset);
MILESTRO_API int64_t MilestroSkiaTextlayoutEditableTextSnapUtf8(milestro::skia::textlayout::EditableText* editableText,
                                                                uint64_t utf8Offset,
                                                                int32_t mode,
                                                                uint64_t& snappedUtf8Offset);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextGetCaretRect(milestro::skia::textlayout::EditableText* editableText,
                                               float& left,
                                               float& top,
                                               float& right,
                                               float& bottom);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextGetCompositionRect(milestro::skia::textlayout::EditableText* editableText,
                                                     float& left,
                                                     float& top,
                                                     float& right,
                                                     float& bottom);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextGetMetrics(milestro::skia::textlayout::EditableText* editableText,
                                             float& height,
                                             float& longestLine,
                                             float& minIntrinsicWidth,
                                             float& maxIntrinsicWidth,
                                             float& contentWidth,
                                             float& scrollX,
                                             float& scrollY,
                                             float& viewportWidth,
                                             float& viewportHeight);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextGetLineCount(milestro::skia::textlayout::EditableText* editableText,
                                               uint64_t& lineCount);
MILESTRO_API int64_t
MilestroSkiaTextlayoutEditableTextGetLineMetrics(milestro::skia::textlayout::EditableText* editableText,
                                                 uint64_t lineNumber,
                                                 uint64_t& startUtf8,
                                                 uint64_t& endUtf8,
                                                 float& ascent,
                                                 float& descent,
                                                 float& unscaledAscent,
                                                 float& height,
                                                 float& width,
                                                 float& left,
                                                 float& baseline);

MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphBuilderCreate(milestro::skia::textlayout::ParagraphBuilder*& ret,
                                                                  milestro::skia::textlayout::ParagraphStyle* style);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphBuilderDestroy(milestro::skia::textlayout::ParagraphBuilder*& ret);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphBuilderPushStyle(milestro::skia::textlayout::ParagraphBuilder* b,
                                                                     milestro::skia::textlayout::TextStyle* style);

MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphBuilderPop(milestro::skia::textlayout::ParagraphBuilder* b);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphBuilderBuild(milestro::skia::textlayout::ParagraphBuilder* b,
                                                                 milestro::skia::textlayout::Paragraph*& paragraph);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphBuilderAddText(milestro::skia::textlayout::ParagraphBuilder* b,
                                                                   [[milize::CSharpType("byte*")]] uint8_t* text,
                                                                   size_t len);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphBuilderAddPlaceholder(milestro::skia::textlayout::ParagraphBuilder* b,
                                                     float width,
                                                     float height,
                                                     int32_t alignment,
                                                     int32_t baseline,
                                                     float baselineOffset);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphBuilderAddRuby(milestro::skia::textlayout::ParagraphBuilder* b,
                                                                   size_t startUtf8,
                                                                   size_t endUtf8,
                                                                   [[milize::CSharpType("byte*")]] const uint8_t* text,
                                                                   size_t len);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphBuilderAddTateChuYoko(milestro::skia::textlayout::ParagraphBuilder* b,
                                                     size_t startUtf8,
                                                     size_t endUtf8,
                                                     int32_t sizing);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphBuilderAddOrientationOverride(milestro::skia::textlayout::ParagraphBuilder* b,
                                                             size_t startUtf8,
                                                             size_t endUtf8,
                                                             int32_t orientation);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphBuilderAddNoWrap(milestro::skia::textlayout::ParagraphBuilder* b,
                                                                     size_t startUtf8,
                                                                     size_t endUtf8);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphBuilderAddRubyWithStyle(milestro::skia::textlayout::ParagraphBuilder* b,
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
                                                       int32_t overflow);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphBuilderAddRubyWithRuns(milestro::skia::textlayout::ParagraphBuilder* b,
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
                                                      int32_t overflow);

MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleCreate(milestro::skia::textlayout::ParagraphStyle*& ret);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleDestroy(milestro::skia::textlayout::ParagraphStyle*& ret);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleGetStrutStyle(milestro::skia::textlayout::ParagraphStyle* s,
                                                  milestro::skia::textlayout::StrutStyle*& strutStyle);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleSetStrutStyle(milestro::skia::textlayout::ParagraphStyle* s,
                                                  milestro::skia::textlayout::StrutStyle* strutStyle);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleGetTextStyle(milestro::skia::textlayout::ParagraphStyle* s,
                                                 milestro::skia::textlayout::TextStyle*& textStyle);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleSetTextStyle(milestro::skia::textlayout::ParagraphStyle* s,
                                                                      milestro::skia::textlayout::TextStyle* textStyle);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleGetWritingMode(milestro::skia::textlayout::ParagraphStyle* s,
                                                                        int32_t& writingMode);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleSetWritingMode(milestro::skia::textlayout::ParagraphStyle* s,
                                                                        int32_t writingMode);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleGetTextDirection(milestro::skia::textlayout::ParagraphStyle* s,
                                                                          int32_t& direction);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleSetTextDirection(milestro::skia::textlayout::ParagraphStyle* s,
                                                                          int32_t direction);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleGetTextAlign(milestro::skia::textlayout::ParagraphStyle* s,
                                                                      int32_t& align);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleSetTextAlign(milestro::skia::textlayout::ParagraphStyle* s,
                                                                      int32_t align);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleGetTextIndent(milestro::skia::textlayout::ParagraphStyle* s,
                                                                       float& value,
                                                                       int32_t& isPercentage);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleSetTextIndent(milestro::skia::textlayout::ParagraphStyle* s,
                                                                       float value,
                                                                       int32_t isPercentage);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleGetMaxLines(milestro::skia::textlayout::ParagraphStyle* s,
                                                                     uint64_t& maxLines);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleSetMaxLines(milestro::skia::textlayout::ParagraphStyle* s,
                                                                     uint64_t maxLines);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleClearMaxLines(milestro::skia::textlayout::ParagraphStyle* s);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleSetEllipsis(milestro::skia::textlayout::ParagraphStyle* s,
                                                                     [[milize::CSharpType("byte*")]] uint8_t* ellipsis);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleGetHeight(milestro::skia::textlayout::ParagraphStyle* s,
                                                                   float& height);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleSetHeight(milestro::skia::textlayout::ParagraphStyle* s,
                                                                   float height);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleGetTextHeightBehavior(milestro::skia::textlayout::ParagraphStyle* s,
                                                          int32_t& behavior);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleSetTextHeightBehavior(milestro::skia::textlayout::ParagraphStyle* s,
                                                          int32_t behavior);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleIsUnlimitedLines(milestro::skia::textlayout::ParagraphStyle* s,
                                                                          int32_t& unlimitedLines);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleIsEllipsized(milestro::skia::textlayout::ParagraphStyle* s,
                                                                      int32_t& isEllipsized);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleGetEffectiveAlign(milestro::skia::textlayout::ParagraphStyle* s,
                                                      int32_t& effectiveAlign);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleIsHintingOn(milestro::skia::textlayout::ParagraphStyle* s,
                                                                     int32_t& hintingIsOn);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleTurnHintingOff(milestro::skia::textlayout::ParagraphStyle* s);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleGetReplaceTabCharacters(milestro::skia::textlayout::ParagraphStyle* s, int32_t& v);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleSetReplaceTabCharacters(milestro::skia::textlayout::ParagraphStyle* s, int32_t v);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleGetApplyRoundingHack(milestro::skia::textlayout::ParagraphStyle* s, int32_t& v);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleSetApplyRoundingHack(milestro::skia::textlayout::ParagraphStyle* s, int32_t v);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleGetRenderSoftHyphens(milestro::skia::textlayout::ParagraphStyle* s, int32_t& v);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleSetRenderSoftHyphens(milestro::skia::textlayout::ParagraphStyle* s, int32_t v);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleGetTextAutospace(milestro::skia::textlayout::ParagraphStyle* s,
                                                                          int32_t& v);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleSetTextAutospace(milestro::skia::textlayout::ParagraphStyle* s,
                                                                          int32_t v);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleGetEllipsisPosition(milestro::skia::textlayout::ParagraphStyle* s, int32_t& v);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleSetEllipsisPosition(milestro::skia::textlayout::ParagraphStyle* s, int32_t v);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleGetEllipsisMiddleRatio(milestro::skia::textlayout::ParagraphStyle* s, float& v);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleSetEllipsisMiddleRatio(milestro::skia::textlayout::ParagraphStyle* s, float v);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleGetLeadingDistribution(milestro::skia::textlayout::ParagraphStyle* s, int32_t& v);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleSetLeadingDistribution(milestro::skia::textlayout::ParagraphStyle* s, int32_t v);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleGetTextBoxTrim(milestro::skia::textlayout::ParagraphStyle* s,
                                                                        int32_t& v);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleSetTextBoxTrim(milestro::skia::textlayout::ParagraphStyle* s,
                                                                        int32_t v);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleGetTextBoxEdge(milestro::skia::textlayout::ParagraphStyle* s,
                                                                        int32_t& overEdge,
                                                                        int32_t& underEdge);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleSetTextBoxEdge(milestro::skia::textlayout::ParagraphStyle* s,
                                                                        int32_t overEdge,
                                                                        int32_t underEdge);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleGetWordBreak(milestro::skia::textlayout::ParagraphStyle* s,
                                                                      int32_t& v);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleSetWordBreak(milestro::skia::textlayout::ParagraphStyle* s,
                                                                      int32_t v);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleGetLineBreakStrictness(milestro::skia::textlayout::ParagraphStyle* s, int32_t& v);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleSetLineBreakStrictness(milestro::skia::textlayout::ParagraphStyle* s, int32_t v);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleGetTextWrapMode(milestro::skia::textlayout::ParagraphStyle* s,
                                                                         int32_t& v);
MILESTRO_API int64_t MilestroSkiaTextlayoutParagraphStyleSetTextWrapMode(milestro::skia::textlayout::ParagraphStyle* s,
                                                                         int32_t v);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleGetHangingPunctuation(milestro::skia::textlayout::ParagraphStyle* s, int32_t& v);
MILESTRO_API int64_t
MilestroSkiaTextlayoutParagraphStyleSetHangingPunctuation(milestro::skia::textlayout::ParagraphStyle* s, int32_t v);

MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleCreate(milestro::skia::textlayout::StrutStyle*& ret);

MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleDestroy(milestro::skia::textlayout::StrutStyle*& ret);
MILESTRO_API int64_t
MilestroSkiaTextlayoutStrutStyleSetFontFamilies(milestro::skia::textlayout::StrutStyle* s,
                                                [[milize::CSharpType("void**")]] uint8_t** families,
                                                uint32_t size);
MILESTRO_API int64_t
MilestroSkiaTextlayoutStrutStyleSetFontFamilyTokens(milestro::skia::textlayout::StrutStyle* s,
                                                    [[milize::CSharpType("void**")]] uint8_t** families,
                                                    [[milize::CSharpType("int*")]] int32_t* familyKinds,
                                                    uint32_t size);
MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleSetFontStyle(milestro::skia::textlayout::StrutStyle* s,
                                                                  int32_t weight,
                                                                  int32_t width,
                                                                  int32_t slant);
MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleGetFontStyle(milestro::skia::textlayout::StrutStyle* s,
                                                                  int32_t& weight,
                                                                  int32_t& width,
                                                                  int32_t& slant);
MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleSetFontSize(milestro::skia::textlayout::StrutStyle* s, float size);
MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleGetFontSize(milestro::skia::textlayout::StrutStyle* s,
                                                                 float& size);
MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleSetHeight(milestro::skia::textlayout::StrutStyle* s, float height);
MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleGetHeight(milestro::skia::textlayout::StrutStyle* s,
                                                               float& height);
MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleSetLeading(milestro::skia::textlayout::StrutStyle* s,
                                                                float leading);
MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleGetLeading(milestro::skia::textlayout::StrutStyle* s,
                                                                float& leading);
MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleSetStrutEnabled(milestro::skia::textlayout::StrutStyle* s,
                                                                     int32_t v);
MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleGetStrutEnabled(milestro::skia::textlayout::StrutStyle* s,
                                                                     int32_t& v);
MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleSetForceStrutHeight(milestro::skia::textlayout::StrutStyle* s,
                                                                         int32_t v);
MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleGetForceStrutHeight(milestro::skia::textlayout::StrutStyle* s,
                                                                         int32_t& v);
MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleSetHeightOverride(milestro::skia::textlayout::StrutStyle* s,
                                                                       int32_t v);
MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleGetHeightOverride(milestro::skia::textlayout::StrutStyle* s,
                                                                       int32_t& v);
MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleSetHalfLeading(milestro::skia::textlayout::StrutStyle* s,
                                                                    int32_t halfLeading);
MILESTRO_API int64_t MilestroSkiaTextlayoutStrutStyleGetHalfLeading(milestro::skia::textlayout::StrutStyle* s,
                                                                    int32_t& halfLeading);

MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleCreate(milestro::skia::textlayout::TextStyle*& ret);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleCreateRichTextBase(milestro::skia::textlayout::TextStyle* source,
                                                                       milestro::skia::textlayout::TextStyle*& ret);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleDestroy(milestro::skia::textlayout::TextStyle*& ret);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetColor(milestro::skia::textlayout::TextStyle* s,
                                                             int32_t r,
                                                             int32_t g,
                                                             int32_t b,
                                                             int32_t a);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetColor(milestro::skia::textlayout::TextStyle* s,
                                                             int32_t& r,
                                                             int32_t& g,
                                                             int32_t& b,
                                                             int32_t& a);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleHasBackground(milestro::skia::textlayout::TextStyle* s,
                                                                  int32_t& ret);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetBackgroundColor(milestro::skia::textlayout::TextStyle* s,
                                                                       int32_t r,
                                                                       int32_t g,
                                                                       int32_t b,
                                                                       int32_t a);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetBackgroundColor(milestro::skia::textlayout::TextStyle* s,
                                                                       int32_t& r,
                                                                       int32_t& g,
                                                                       int32_t& b,
                                                                       int32_t& a);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleClearBackgroundColor(milestro::skia::textlayout::TextStyle* s);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetDecoration(milestro::skia::textlayout::TextStyle* s,
                                                                  int32_t& decoration);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetDecoration(milestro::skia::textlayout::TextStyle* s,
                                                                  int32_t decoration);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetDecorationMode(milestro::skia::textlayout::TextStyle* s,
                                                                      int32_t& decoration);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetDecorationMode(milestro::skia::textlayout::TextStyle* s,
                                                                      int32_t decorationMode);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetDecorationColor(milestro::skia::textlayout::TextStyle* s,
                                                                       int32_t& r,
                                                                       int32_t& g,
                                                                       int32_t& b,
                                                                       int32_t& a);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetDecorationColor(milestro::skia::textlayout::TextStyle* s,
                                                                       int32_t r,
                                                                       int32_t g,
                                                                       int32_t b,
                                                                       int32_t a);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetDecorationStyle(milestro::skia::textlayout::TextStyle* s,
                                                                       int32_t& decorationStyle);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetDecorationStyle(milestro::skia::textlayout::TextStyle* s,
                                                                       int32_t decorationStyle);
MILESTRO_API int64_t
MilestroSkiaTextlayoutTextStyleGetDecorationThicknessMultiplier(milestro::skia::textlayout::TextStyle* s,
                                                                float& multiplier);
MILESTRO_API int64_t
MilestroSkiaTextlayoutTextStyleSetDecorationThicknessMultiplier(milestro::skia::textlayout::TextStyle* s,
                                                                float multiplier);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetFontStyle(milestro::skia::textlayout::TextStyle* s,
                                                                 int32_t weight,
                                                                 int32_t width,
                                                                 int32_t slant);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetFontStyle(milestro::skia::textlayout::TextStyle* s,
                                                                 int32_t& weight,
                                                                 int32_t& width,
                                                                 int32_t& slant);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleAddShadow(milestro::skia::textlayout::TextStyle* s,
                                                              int32_t colorR,
                                                              int32_t colorG,
                                                              int32_t colorB,
                                                              int32_t colorA,
                                                              float offsetX,
                                                              float offsetY,
                                                              double blurSigma);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleResetShadow(milestro::skia::textlayout::TextStyle* s);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetFontFeatureNumber(milestro::skia::textlayout::TextStyle* s,
                                                                         uint64_t& num);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleAddFontFeature(milestro::skia::textlayout::TextStyle* s,
                                                                   [[milize::CSharpType("byte*")]] uint8_t* fontFeature,
                                                                   int32_t value);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetFontFeature(milestro::skia::textlayout::TextStyle* s,
                                                                   [[milize::CSharpType("byte*")]] uint8_t* fontFeature,
                                                                   int32_t value);
MILESTRO_API int64_t
MilestroSkiaTextlayoutTextStyleRemoveFontFeature(milestro::skia::textlayout::TextStyle* s,
                                                 [[milize::CSharpType("byte*")]] uint8_t* fontFeature);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleCopyFontFeaturesFrom(milestro::skia::textlayout::TextStyle* s,
                                                                         milestro::skia::textlayout::TextStyle* other);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleResetFontFeatures(milestro::skia::textlayout::TextStyle* s);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetFontSize(milestro::skia::textlayout::TextStyle* s, float size);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetFontSize(milestro::skia::textlayout::TextStyle* s, float& size);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetFontFamilies(milestro::skia::textlayout::TextStyle* s,
                                                                    [[milize::CSharpType("void**")]] uint8_t** families,
                                                                    uint32_t size);
MILESTRO_API int64_t
MilestroSkiaTextlayoutTextStyleSetFontFamilyTokens(milestro::skia::textlayout::TextStyle* s,
                                                   [[milize::CSharpType("void**")]] uint8_t** families,
                                                   [[milize::CSharpType("int*")]] int32_t* familyKinds,
                                                   uint32_t size);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetBaselineShift(milestro::skia::textlayout::TextStyle* s,
                                                                     float baselineShift);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetBaselineShift(milestro::skia::textlayout::TextStyle* s,
                                                                     float& baselineShift);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetHeight(milestro::skia::textlayout::TextStyle* s, float height);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetHeight(milestro::skia::textlayout::TextStyle* s, float& height);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetHeightOverride(milestro::skia::textlayout::TextStyle* s,
                                                                      int32_t v);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetHeightOverride(milestro::skia::textlayout::TextStyle* s,
                                                                      int32_t& v);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetHalfLeading(milestro::skia::textlayout::TextStyle* s,
                                                                   int32_t halfLeading);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetHalfLeading(milestro::skia::textlayout::TextStyle* s,
                                                                   int32_t& halfLeading);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetLetterSpacing(milestro::skia::textlayout::TextStyle* s,
                                                                     float letterSpacing);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetLetterSpacing(milestro::skia::textlayout::TextStyle* s,
                                                                     float& letterSpacing);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetWordSpacing(milestro::skia::textlayout::TextStyle* s,
                                                                   float wordSpacing);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetWordSpacing(milestro::skia::textlayout::TextStyle* s,
                                                                   float& wordSpacing);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetTypeface(milestro::skia::textlayout::TextStyle* s,
                                                                milestro::skia::Typeface* typeFace);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetLocale(milestro::skia::textlayout::TextStyle* s,
                                                              [[milize::CSharpType("byte*")]] uint8_t* locale);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetTextBaseline(milestro::skia::textlayout::TextStyle* s,
                                                                    int32_t textBaseline);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetTextBaseline(milestro::skia::textlayout::TextStyle* s,
                                                                    int32_t& textBaseline);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetPlaceholder(milestro::skia::textlayout::TextStyle* s);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleIsPlaceholder(milestro::skia::textlayout::TextStyle* s,
                                                                  int32_t& isPlaceholder);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetOutline(milestro::skia::textlayout::TextStyle* s,
                                                               int32_t colorR,
                                                               int32_t colorG,
                                                               int32_t colorB,
                                                               int32_t colorA,
                                                               float width);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetOutline(milestro::skia::textlayout::TextStyle* s,
                                                               int32_t& colorR,
                                                               int32_t& colorG,
                                                               int32_t& colorB,
                                                               int32_t& colorA,
                                                               float& width);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleClearOutline(milestro::skia::textlayout::TextStyle* s);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetFontVariationNumber(milestro::skia::textlayout::TextStyle* s,
                                                                           uint64_t& num);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleGetFontVariationAt(milestro::skia::textlayout::TextStyle* s,
                                                                       uint64_t index,
                                                                       uint32_t& tag,
                                                                       float& value);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleSetFontVariation(milestro::skia::textlayout::TextStyle* s,
                                                                     uint32_t tag,
                                                                     float value);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleRemoveFontVariation(milestro::skia::textlayout::TextStyle* s,
                                                                        uint32_t tag);
MILESTRO_API int64_t MilestroSkiaTextlayoutTextStyleResetFontVariations(milestro::skia::textlayout::TextStyle* s);
MILESTRO_API int64_t
MilestroSkiaTextlayoutTextStyleCopyFontVariationsFrom(milestro::skia::textlayout::TextStyle* s,
                                                      milestro::skia::textlayout::TextStyle* other);

MILESTRO_API int64_t MilestroStringComparatorCreate(milestro::unicode::StringComparator*& ret,
                                                    [[milize::CSharpType("byte*")]] uint8_t* collation);
MILESTRO_API int64_t
MilestroStringComparatorDestroy([[milize::RefType("ref")]] milestro::unicode::StringComparator*& ret);
MILESTRO_API int64_t MilestroStringComparatorCompare(milestro::unicode::StringComparator* cmp,
                                                     int32_t& result,
                                                     [[milize::CSharpType("byte*")]] uint8_t* a,
                                                     [[milize::CSharpType("byte*")]] uint8_t* b);

MILESTRO_API int64_t MilestroCopyAndLoadICU([[milize::CSharpType("byte*")]] uint8_t* ptr,
                                            uint64_t size,
                                            [[milize::CSharpType("byte*")]] uint8_t* dir);
MILESTRO_API int64_t MilestroLoadICU([[milize::CSharpType("byte*")]] uint8_t* ptr,
                                     [[milize::CSharpType("byte*")]] uint8_t* dir);
MILESTRO_API int64_t MilestroIsICULoaded(int32_t& loaded);

MILESTRO_API int64_t MilestroUnicodeNormalizerCreate(milestro::unicode::Normalizer*& ret,
                                                     [[milize::CSharpType("byte*")]] uint8_t* name,
                                                     int32_t mode);
MILESTRO_API int64_t MilestroUnicodeNormalizerDestroy([[milize::RefType("ref")]] milestro::unicode::Normalizer*& ret);
MILESTRO_API int64_t MilestroUnicodeNormalizerNormalize(milestro::unicode::Normalizer* seg,
                                                        milestro::game::model::BytesWrapper*& ret,
                                                        [[milize::CSharpType("byte*")]] uint8_t* text);


MILESTRO_API int64_t MilestroUnicodeSegmenterCreate(milestro::unicode::Segmenter*& ret,
                                                    [[milize::CSharpType("byte*")]] uint8_t* locale,
                                                    [[milize::CSharpType("byte*")]] uint8_t* text);
MILESTRO_API int64_t MilestroUnicodeSegmenterDestroy([[milize::RefType("ref")]] milestro::unicode::Segmenter*& ret);
MILESTRO_API int64_t MilestroUnicodeSegmenterFirst(milestro::unicode::Segmenter* seg, int32_t& ret);
MILESTRO_API int64_t MilestroUnicodeSegmenterNext(milestro::unicode::Segmenter* seg, int32_t& ret);
MILESTRO_API int64_t MilestroUnicodeSegmenterCurrent(milestro::unicode::Segmenter* seg, int32_t& ret);
MILESTRO_API int64_t MilestroUnicodeSegmenterPrevious(milestro::unicode::Segmenter* seg, int32_t& ret);
MILESTRO_API int64_t MilestroUnicodeSegmenterSubString(milestro::unicode::Segmenter* seg,
                                                       milestro::game::model::BytesWrapper*& ret,
                                                       int32_t start,
                                                       int32_t len);

MILESTRO_API int64_t MilestroUnicodeTransliteratorCreate(milestro::unicode::Transliterator*& ret,
                                                         [[milize::CSharpType("byte*")]] uint8_t* id,
                                                         int32_t direction);
MILESTRO_API int64_t
MilestroUnicodeTransliteratorDestroy([[milize::RefType("ref")]] milestro::unicode::Transliterator*& ret);
MILESTRO_API int64_t MilestroUnicodeTransliteratorTransliterate(milestro::unicode::Transliterator* t,
                                                                milestro::game::model::BytesWrapper*& output,
                                                                [[milize::CSharpType("byte*")]] uint8_t* input);

MILESTRO_API int64_t MilestroUnicodeCaseMapToUpper(milestro::game::model::BytesWrapper*& ret,
                                                   [[milize::CSharpType("byte*")]] uint8_t* locale,
                                                   [[milize::CSharpType("byte*")]] uint8_t* text);
MILESTRO_API int64_t MilestroUnicodeCaseMapToLower(milestro::game::model::BytesWrapper*& ret,
                                                   [[milize::CSharpType("byte*")]] uint8_t* locale,
                                                   [[milize::CSharpType("byte*")]] uint8_t* text);
}
#ifdef __clang__
#pragma clang diagnostic pop
#endif

#endif // MILESTRO_GAME_INTERFACE_H
