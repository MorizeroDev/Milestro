using System;
using System.Runtime.InteropServices;

namespace Milestro.Binding
{
    public class BindingC
    {
#if UNITY_IOS && !UNITY_EDITOR
        private const string dllName = "__Internal";
        private const string EntryPointPrefix = "FrameworkBinding";
#else
        private const string dllName = "libMilestro";
        private const string EntryPointPrefix = "";
#endif


        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroGetVersion")]
        internal static extern unsafe long GetVersion(out int major,
out int minor,
out int patch);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroImeCancelComposition")]
        internal static extern unsafe long ImeCancelComposition(out int result);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderGetRenderEventAndDataFunc")]
        internal static extern unsafe IntPtr UnityRenderGetRenderEventAndDataFunc();



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderGetMetalRenderEventId")]
        internal static extern unsafe long UnityRenderGetMetalRenderEventId(out int eventId);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderGetRenderTextureEventId")]
        internal static extern unsafe long UnityRenderGetRenderTextureEventId(int graphicsBackend,
out int eventId);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderGetVulkanRenderEventIds")]
        internal static extern unsafe long UnityRenderGetVulkanRenderEventIds(int vulkanBackend,
out int firstEventId,
out int secondEventId);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderEnqueueSubmission")]
        internal static extern unsafe long UnityRenderEnqueueSubmission(int graphicsBackend,
IntPtr submission);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderCreateDrain")]
        internal static extern unsafe long UnityRenderCreateDrain(int graphicsBackend,
int vulkanBackend,
ulong batchToken,
out IntPtr drain);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderGetDrainState")]
        internal static extern unsafe long UnityRenderGetDrainState(IntPtr drain,
out int queuePopped,
out int completed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderReleaseDrain")]
        internal static extern unsafe long UnityRenderReleaseDrain(ref IntPtr drain);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderCancelUnissuedDrain")]
        internal static extern unsafe long UnityRenderCancelUnissuedDrain(ref IntPtr drain);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderRecordDrawCommands")]
        internal static extern unsafe long UnityRenderRecordDrawCommands(out IntPtr ret,
IntPtr commands,
int commandCount);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderCreateVulkanTarget")]
        internal static extern unsafe long UnityRenderCreateVulkanTarget(IntPtr nativeTexture,
int width,
int height,
int vulkanBackend,
ulong deviceEpoch,
out IntPtr target,
out ulong generation);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderDestroyVulkanTarget")]
        internal static extern unsafe long UnityRenderDestroyVulkanTarget(ref IntPtr target,
ulong generation,
ulong deviceEpoch,
out int retirementPending);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderGetPayloadAbiInfo")]
        internal static extern unsafe long UnityRenderGetPayloadAbiInfo(out uint abiVersion,
out ulong layoutFingerprint,
out uint targetSize,
out uint submissionSize,
out uint targetEffectiveScaleOffset,
out uint targetDeviceEpochOffset,
out uint submissionTargetOffset,
out uint submissionCompletedOffset);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderGetDeviceEpoch")]
        internal static extern unsafe long UnityRenderGetDeviceEpoch(out ulong deviceEpoch);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderGetDiagnosticsSnapshot")]
        internal static extern unsafe long UnityRenderGetDiagnosticsSnapshot(out uint abiVersion,
out uint structSize,
out ulong acceptedSubmissionCount,
out ulong rejectedSubmissionCount,
out int hasLastAcceptedSubmission,
out int lastAcceptedGraphicsBackend,
out int lastAcceptedRasterWidth,
out int lastAcceptedRasterHeight,
out float lastAcceptedEffectiveScale,
out ulong lastAcceptedDeviceEpoch,
out ulong currentDeviceEpoch);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderCreateD3D12ExternalTexture")]
        internal static extern unsafe long UnityRenderCreateD3D12ExternalTexture(int width,
int height,
int storageSrgb,
int preferredFormat,
out IntPtr texture);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderDestroyD3D12ExternalTexture")]
        internal static extern unsafe long UnityRenderDestroyD3D12ExternalTexture(ref IntPtr texture);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnityRenderDestroyD3D11Target")]
        internal static extern unsafe long UnityRenderDestroyD3D11Target(IntPtr nativeTexture);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroGameModelDataEnvelopDestroy")]
        internal static extern unsafe long GameModelDataEnvelopDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroGameModelBytesWrapperCreate")]
        internal static extern unsafe long GameModelBytesWrapperCreate(out IntPtr ret,
byte* ptr,
ulong size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroGameModelBytesWrapperCStr")]
        internal static extern unsafe long GameModelBytesWrapperCStr(IntPtr ret,
out IntPtr ptr,
out ulong size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroGameModelNumberWrapperCreate")]
        internal static extern unsafe long GameModelNumberWrapperCreate(out IntPtr ret,
double number);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroGameModelNumberWrapperValue")]
        internal static extern unsafe long GameModelNumberWrapperValue(IntPtr ret,
out double value);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontRegistryRegisterFontFromFile")]
        internal static extern unsafe long SkiaFontRegistryRegisterFontFromFile(byte* path,
ulong pathSize);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontRegistryRegisterFontFromMemory")]
        internal static extern unsafe long SkiaFontRegistryRegisterFontFromMemory(byte* data,
ulong dataSize,
byte* alias,
ulong aliasSize);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontRegistryGetRegisteredFontFamilyList")]
        internal static extern unsafe long SkiaFontRegistryGetRegisteredFontFamilyList(out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontRegistryResolveTypeface")]
        internal static extern unsafe long SkiaFontRegistryResolveTypeface(out IntPtr ret,
byte* family,
ulong familySize,
int weight,
float size,
int fallbackToSystem);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontRegistryResolveTypefaceFromFamilies")]
        internal static extern unsafe long SkiaFontRegistryResolveTypefaceFromFamilies(out IntPtr ret,
void** families,
uint familyCount,
int weight,
float size,
int fallbackToSystem);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontRegistryResolveTypefaceFromFamilyTokens")]
        internal static extern unsafe long SkiaFontRegistryResolveTypefaceFromFamilyTokens(out IntPtr ret,
void** families,
int* familyKinds,
uint familyCount,
int weight,
float size,
int fallbackToSystem);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontRegistryResetFontFamilyKeywordMappings")]
        internal static extern unsafe long SkiaFontRegistryResetFontFamilyKeywordMappings();



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontRegistryReplaceFontFamilyKeywordMappings")]
        internal static extern unsafe long SkiaFontRegistryReplaceFontFamilyKeywordMappings(void** keywords,
ulong* keywordSizes,
void** families,
int* familyKinds,
uint* familyCounts,
uint mappingCount);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontRegistrySetFontFamilyKeywordMapping")]
        internal static extern unsafe long SkiaFontRegistrySetFontFamilyKeywordMapping(byte* keyword,
ulong keywordSize,
void** families,
int* familyKinds,
uint familyCount);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFamilyListDestroy")]
        internal static extern unsafe long SkiaFontFamilyListDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFamilyListGetSize")]
        internal static extern unsafe long SkiaFontFamilyListGetSize(IntPtr list,
out ulong size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFamilyListRefElementAt")]
        internal static extern unsafe long SkiaFontFamilyListRefElementAt(IntPtr list,
out IntPtr ret,
ulong index);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFamilyListGetElementAt")]
        internal static extern unsafe long SkiaFontFamilyListGetElementAt(IntPtr list,
out IntPtr ret,
ulong index);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFamilyInfoDestroy")]
        internal static extern unsafe long SkiaFontFamilyInfoDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFamilyInfoGetName")]
        internal static extern unsafe long SkiaFontFamilyInfoGetName(IntPtr ret,
out IntPtr ptr,
out ulong size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontRegistryGetRegisteredFontFaceList")]
        internal static extern unsafe long SkiaFontRegistryGetRegisteredFontFaceList(out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFaceListDestroy")]
        internal static extern unsafe long SkiaFontFaceListDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFaceListGetSize")]
        internal static extern unsafe long SkiaFontFaceListGetSize(IntPtr list,
out ulong size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFaceListRefElementAt")]
        internal static extern unsafe long SkiaFontFaceListRefElementAt(IntPtr list,
out IntPtr ret,
ulong index);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFaceListGetElementAt")]
        internal static extern unsafe long SkiaFontFaceListGetElementAt(IntPtr list,
out IntPtr ret,
ulong index);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFaceInfoDestroy")]
        internal static extern unsafe long SkiaFontFaceInfoDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFaceInfoGetSourcePath")]
        internal static extern unsafe long SkiaFontFaceInfoGetSourcePath(IntPtr ret,
out IntPtr ptr,
out ulong size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFaceInfoGetFamilyName")]
        internal static extern unsafe long SkiaFontFaceInfoGetFamilyName(IntPtr ret,
out IntPtr ptr,
out ulong size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFaceInfoGetFaceIndex")]
        internal static extern unsafe long SkiaFontFaceInfoGetFaceIndex(IntPtr ret,
out int value);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFaceInfoGetInstanceIndex")]
        internal static extern unsafe long SkiaFontFaceInfoGetInstanceIndex(IntPtr ret,
out int value);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFaceInfoGetPackedIndex")]
        internal static extern unsafe long SkiaFontFaceInfoGetPackedIndex(IntPtr ret,
out int value);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFaceInfoGetWeight")]
        internal static extern unsafe long SkiaFontFaceInfoGetWeight(IntPtr ret,
out int value);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFaceInfoGetWidth")]
        internal static extern unsafe long SkiaFontFaceInfoGetWidth(IntPtr ret,
out int value);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFaceInfoGetSlant")]
        internal static extern unsafe long SkiaFontFaceInfoGetSlant(IntPtr ret,
out int value);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontFaceInfoGetFixedPitch")]
        internal static extern unsafe long SkiaFontFaceInfoGetFixedPitch(IntPtr ret,
out int value);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTypefaceDestroy")]
        internal static extern unsafe long SkiaTypefaceDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTypefaceGetFamilyNameList")]
        internal static extern unsafe long SkiaTypefaceGetFamilyNameList(IntPtr typeFace,
out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTypefaceFamilyNameListDestroy")]
        internal static extern unsafe long SkiaTypefaceFamilyNameListDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTypefaceFamilyNameListGetSize")]
        internal static extern unsafe long SkiaTypefaceFamilyNameListGetSize(IntPtr list,
out ulong size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTypefaceFamilyNameListRefElementAt")]
        internal static extern unsafe long SkiaTypefaceFamilyNameListRefElementAt(IntPtr list,
out IntPtr ret,
ulong index);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTypefaceFamilyNameListGetElementAt")]
        internal static extern unsafe long SkiaTypefaceFamilyNameListGetElementAt(IntPtr list,
out IntPtr ret,
ulong index);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTypefaceFamilyNameDestroy")]
        internal static extern unsafe long SkiaTypefaceFamilyNameDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTypefaceFamilyNameGetName")]
        internal static extern unsafe long SkiaTypefaceFamilyNameGetName(IntPtr ret,
out IntPtr ptr,
out ulong size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTypefaceFamilyNameGetLanguage")]
        internal static extern unsafe long SkiaTypefaceFamilyNameGetLanguage(IntPtr ret,
out IntPtr ptr,
out ulong size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontDestroy")]
        internal static extern unsafe long SkiaFontDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontGetPath")]
        internal static extern unsafe long SkiaFontGetPath(IntPtr font,
out IntPtr path,
ushort glyphId);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontGetMetrics")]
        internal static extern unsafe long SkiaFontGetMetrics(IntPtr font,
out float ascent,
out float descent,
out float leading);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontMeasureText")]
        internal static extern unsafe long SkiaFontMeasureText(IntPtr font,
byte* text,
ulong textSize,
out float boundsLeft,
out float boundsTop,
out float boundsRight,
out float boundsBottom,
out float advanceX);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextDrawSnapshotCreate")]
        internal static extern unsafe long SkiaTextDrawSnapshotCreate(out IntPtr ret,
IntPtr font,
byte* text,
ulong textSize,
int r,
int g,
int b,
int a);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextDrawSnapshotDestroy")]
        internal static extern unsafe long SkiaTextDrawSnapshotDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaReusableTextDrawSnapshotCreate")]
        internal static extern unsafe long SkiaReusableTextDrawSnapshotCreate(out IntPtr ret,
IntPtr font,
ulong capacity,
int r,
int g,
int b,
int a);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaReusableTextDrawSnapshotUpdateText")]
        internal static extern unsafe long SkiaReusableTextDrawSnapshotUpdateText(IntPtr ret,
byte* text,
ulong textSize);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaReusableTextDrawSnapshotCopyTextFrom")]
        internal static extern unsafe long SkiaReusableTextDrawSnapshotCopyTextFrom(IntPtr ret,
IntPtr source);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaReusableTextDrawSnapshotMeasureText")]
        internal static extern unsafe long SkiaReusableTextDrawSnapshotMeasureText(IntPtr ret,
out float boundsLeft,
out float boundsTop,
out float boundsRight,
out float boundsBottom,
out float advanceX);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaReusableTextDrawSnapshotDestroy")]
        internal static extern unsafe long SkiaReusableTextDrawSnapshotDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaPictureDrawSnapshotRetain")]
        internal static extern unsafe long SkiaPictureDrawSnapshotRetain(IntPtr snapshot);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaPictureDrawSnapshotDestroy")]
        internal static extern unsafe long SkiaPictureDrawSnapshotDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaGlyphLayoutSnapshotCreateFromText")]
        internal static extern unsafe long SkiaGlyphLayoutSnapshotCreateFromText(IntPtr source,
out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaReusableTextDrawSnapshotCopyGlyphs")]
        internal static extern unsafe long SkiaReusableTextDrawSnapshotCopyGlyphs(IntPtr source,
byte* fontData,
byte* glyphData,
ulong capacityBytes,
out ulong count);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaReusableTextDrawSnapshotCopyLayoutGlyphs")]
        internal static extern unsafe long SkiaReusableTextDrawSnapshotCopyLayoutGlyphs(IntPtr source,
byte* glyphData,
ulong capacityBytes,
out ulong count);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaReusableTextDrawSnapshotGetRasterBounds")]
        internal static extern unsafe long SkiaReusableTextDrawSnapshotGetRasterBounds(IntPtr source,
ulong index,
float scale,
float phaseX,
float phaseY,
out int left,
out int top,
out int width,
out int height);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaReusableTextDrawSnapshotRasterize")]
        internal static extern unsafe long SkiaReusableTextDrawSnapshotRasterize(IntPtr source,
ulong index,
float scale,
float phaseX,
float phaseY,
byte* pixels,
ulong capacity);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaGlyphLayoutSnapshotCreateFromParagraph")]
        internal static extern unsafe long SkiaGlyphLayoutSnapshotCreateFromParagraph(IntPtr source,
out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaGlyphLayoutSnapshotDestroy")]
        internal static extern unsafe long SkiaGlyphLayoutSnapshotDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaGlyphLayoutSnapshotGetGlyphCount")]
        internal static extern unsafe long SkiaGlyphLayoutSnapshotGetGlyphCount(IntPtr snapshot,
out ulong count);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaGlyphLayoutSnapshotCopyGlyphs")]
        internal static extern unsafe long SkiaGlyphLayoutSnapshotCopyGlyphs(IntPtr snapshot,
byte* data,
ulong capacityBytes);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaGlyphLayoutSnapshotGetRasterBounds")]
        internal static extern unsafe long SkiaGlyphLayoutSnapshotGetRasterBounds(IntPtr snapshot,
ulong index,
float scale,
float phaseX,
float phaseY,
out int left,
out int top,
out int width,
out int height);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaGlyphLayoutSnapshotRasterize")]
        internal static extern unsafe long SkiaGlyphLayoutSnapshotRasterize(IntPtr snapshot,
ulong index,
float scale,
float phaseX,
float phaseY,
byte* pixels,
ulong capacity);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaPathDestroy")]
        internal static extern unsafe long SkiaPathDestroy(out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaPathToAATriangles")]
        internal static extern unsafe long SkiaPathToAATriangles(IntPtr p,
out IntPtr vertexData,
float tolerance);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaSvgCreate")]
        internal static extern unsafe long SkiaSvgCreate(out IntPtr ret,
void* data,
ulong size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaSvgDestroy")]
        internal static extern unsafe long SkiaSvgDestroy(out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaSvgRender")]
        internal static extern unsafe long SkiaSvgRender(IntPtr svg,
IntPtr canvas);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaSvgRasterize")]
        internal static extern unsafe long SkiaSvgRasterize(IntPtr svg,
out IntPtr image);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaVertexDataDestroy")]
        internal static extern unsafe long SkiaVertexDataDestroy(out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaVertexDataGetVertexCount")]
        internal static extern unsafe long SkiaVertexDataGetVertexCount(IntPtr d,
out ulong numVertices);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaVertexDataGetVertexSize")]
        internal static extern unsafe long SkiaVertexDataGetVertexSize(IntPtr d,
out ulong vertexSize);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaVertexDataFillData")]
        internal static extern unsafe long SkiaVertexDataFillData(IntPtr d,
void* dst);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontCollectionClearCaches")]
        internal static extern unsafe long SkiaFontCollectionClearCaches();



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontCollectionIsFontFallbackEnabled")]
        internal static extern unsafe long SkiaFontCollectionIsFontFallbackEnabled(out int enabled);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaFontCollectionSetFontFallbackEnabled")]
        internal static extern unsafe long SkiaFontCollectionSetFontFallbackEnabled(int enabled);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaCanvasCreate")]
        internal static extern unsafe long SkiaCanvasCreate(out IntPtr ret,
int width,
int height);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaCanvasCreateWithMemory")]
        internal static extern unsafe long SkiaCanvasCreateWithMemory(out IntPtr ret,
int width,
int height,
void* pixels,
long verticalFlip,
long clearPixels);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaCanvasDestroy")]
        internal static extern unsafe long SkiaCanvasDestroy(out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaCanvasGetTexture")]
        internal static extern unsafe long SkiaCanvasGetTexture(IntPtr ret,
void* targetSpace);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaCanvasDrawImageSimple")]
        internal static extern unsafe long SkiaCanvasDrawImageSimple(IntPtr ret,
IntPtr image,
float x,
float y);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaCanvasDrawImage")]
        internal static extern unsafe long SkiaCanvasDrawImage(IntPtr ret,
IntPtr image,
float srcLeft,
float srcTop,
float srcRight,
float srcBottom,
float dstLeft,
float dstTop,
float dstRight,
float dstBottom);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaImageCreate")]
        internal static extern unsafe long SkiaImageCreate(out IntPtr ret,
void* data,
ulong size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaImageSetColorType")]
        internal static extern unsafe long SkiaImageSetColorType(IntPtr img,
int targetColorType);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaImageGetWidth")]
        internal static extern unsafe long SkiaImageGetWidth(IntPtr img,
out int width);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaImageGetHeight")]
        internal static extern unsafe long SkiaImageGetHeight(IntPtr img,
out int height);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaImageReadRgba")]
        internal static extern unsafe long SkiaImageReadRgba(IntPtr img,
byte[] pixels,
ulong size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaImageDestroy")]
        internal static extern unsafe long SkiaImageDestroy(out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphDestroy")]
        internal static extern unsafe long SkiaTextlayoutParagraphDestroy(out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphRetain")]
        internal static extern unsafe long SkiaTextlayoutParagraphRetain(IntPtr p);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphLayout")]
        internal static extern unsafe long SkiaTextlayoutParagraphLayout(IntPtr p,
float width);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutContainsStrongRtl")]
        internal static extern unsafe long SkiaTextlayoutContainsStrongRtl(byte* text,
ulong size,
out int containsStrongRtl);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphLayoutWithInlineExtent")]
        internal static extern unsafe long SkiaTextlayoutParagraphLayoutWithInlineExtent(IntPtr p,
float inlineExtent);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetWritingMode")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetWritingMode(IntPtr p,
out int writingMode);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetLayoutMetrics")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetLayoutMetrics(IntPtr p,
out float physicalWidth,
out float physicalHeight,
out float contentLeft,
out float contentTop,
out float contentRight,
out float contentBottom,
out float inkLeft,
out float inkTop,
out float inkRight,
out float inkBottom,
out float longestInlineExtent,
out float minIntrinsicInlineExtent,
out float maxIntrinsicInlineExtent,
out ulong columnCount);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetColumnMetrics")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetColumnMetrics(IntPtr p,
ulong columnIndex,
out ulong lineNumber,
out int hardBreak,
out float left,
out float top,
out float right,
out float bottom,
out float inlineExtent,
out float blockThickness,
out float physicalBaseline,
out ulong utf16Start,
out ulong utf16End,
out ulong utf16EndExcludingWhitespace,
out ulong utf16EndIncludingNewline);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetHeight")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetHeight(IntPtr p,
out float height);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetLongestLine")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetLongestLine(IntPtr p,
out float longestLine);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetMinIntrinsicWidth")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetMinIntrinsicWidth(IntPtr p,
out float minIntrinsicWidth);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetMaxIntrinsicWidth")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetMaxIntrinsicWidth(IntPtr p,
out float maxIntrinsicWidth);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphResolveNoWrapContentWidth")]
        internal static extern unsafe long SkiaTextlayoutParagraphResolveNoWrapContentWidth(IntPtr p,
ulong utf16Length,
out float width);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphHitTestRange")]
        internal static extern unsafe long SkiaTextlayoutParagraphHitTestRange(IntPtr p,
ulong startUtf16,
ulong endUtf16,
float x,
float y,
out int hit);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetPositionAtUtf16")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetPositionAtUtf16(IntPtr p,
ulong utf16,
out float x,
out float y,
out int found);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphForEachRectInRange")]
        internal static extern unsafe long SkiaTextlayoutParagraphForEachRectInRange(IntPtr p,
ulong startUtf16,
ulong endUtf16,
IntPtr context,
MilestroCTypes.SkiaTextlayoutParagraphRectCallback callback);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphForEachInlineRectInRange")]
        internal static extern unsafe long SkiaTextlayoutParagraphForEachInlineRectInRange(IntPtr p,
ulong startUtf16,
ulong endUtf16,
int excludePlaceholders,
IntPtr context,
MilestroCTypes.SkiaTextlayoutParagraphRectCallback callback);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetRectsForPlaceholders")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetRectsForPlaceholders(IntPtr p,
IntPtr context,
MilestroCTypes.SkiaTextlayoutParagraphRectCallback callback);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphForEachTextBoxInRange")]
        internal static extern unsafe long SkiaTextlayoutParagraphForEachTextBoxInRange(IntPtr p,
ulong startUtf16,
ulong endUtf16,
int heightStyle,
int widthStyle,
IntPtr context,
MilestroCTypes.SkiaTextlayoutParagraphTextBoxCallback callback);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetGlyphInfoAtUtf16")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetGlyphInfoAtUtf16(IntPtr p,
ulong utf16,
out float left,
out float top,
out float right,
out float bottom,
out ulong clusterStartUtf16,
out ulong clusterEndUtf16,
out int direction,
out int isEllipsis,
out int found);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetClosestGlyphInfoAt")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetClosestGlyphInfoAt(IntPtr p,
float x,
float y,
out float left,
out float top,
out float right,
out float bottom,
out ulong clusterStartUtf16,
out ulong clusterEndUtf16,
out int direction,
out int isEllipsis,
out int exact,
out int found);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetGlyphPositionAtCoordinate")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetGlyphPositionAtCoordinate(IntPtr p,
float x,
float y,
out int position,
out int affinity);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetWordBoundary")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetWordBoundary(IntPtr p,
ulong utf16,
out ulong startUtf16,
out ulong endUtf16);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetLineCount")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetLineCount(IntPtr p,
out ulong count);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetLineMetricsAt")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetLineMetricsAt(IntPtr p,
ulong lineIndex,
out ulong startUtf16,
out ulong endUtf16,
out ulong endExcludingWhitespaceUtf16,
out ulong endIncludingNewlineUtf16,
out int hardBreak,
out float left,
out float baseline,
out float ascent,
out float descent,
out float width,
out float height);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetLineNumberAtUtf16")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetLineNumberAtUtf16(IntPtr p,
ulong utf16,
out int lineNumber);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutResolveNoWrapProbeLayoutWidth")]
        internal static extern unsafe long SkiaTextlayoutResolveNoWrapProbeLayoutWidth(ulong textSize,
float fontSize,
float viewportWidth,
out float width);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutResolveNoWrapLayoutWidth")]
        internal static extern unsafe long SkiaTextlayoutResolveNoWrapLayoutWidth(float viewportWidth,
float contentWidth,
out float width);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphPaint")]
        internal static extern unsafe long SkiaTextlayoutParagraphPaint(IntPtr p,
IntPtr canvas,
float x,
float y);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetGraphemeCount")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetGraphemeCount(IntPtr p,
out ulong count);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetGraphemeUtf16Range")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetGraphemeUtf16Range(IntPtr p,
ulong graphemeIndex,
out ulong startUtf16,
out ulong endUtf16,
out int found);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphGetGraphemeIndexAtUtf16")]
        internal static extern unsafe long SkiaTextlayoutParagraphGetGraphemeIndexAtUtf16(IntPtr p,
ulong utf16Offset,
out ulong graphemeIndex);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphPaintRevealed")]
        internal static extern unsafe long SkiaTextlayoutParagraphPaintRevealed(IntPtr p,
IntPtr canvas,
float x,
float y,
float revealedGraphemes,
float fadeGraphemes,
float fadeOffsetY);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphSplitGlyph")]
        internal static extern unsafe long SkiaTextlayoutParagraphSplitGlyph(IntPtr p,
IntPtr context,
float x,
float y,
MilestroCTypes.SkiaTextlayoutParagraphSplitGlyphCallback callback);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphToSDF")]
        internal static extern unsafe long SkiaTextlayoutParagraphToSDF(IntPtr p,
int sdfWidth,
int sdfHeight,
float sdfScale,
float x,
float y,
void* distanceField);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphToPath")]
        internal static extern unsafe long SkiaTextlayoutParagraphToPath(IntPtr p,
out IntPtr path,
float x,
float y);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextCreate")]
        internal static extern unsafe long SkiaTextlayoutEditableTextCreate(out IntPtr ret,
IntPtr paragraphStyle,
IntPtr textStyle);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextDestroy")]
        internal static extern unsafe long SkiaTextlayoutEditableTextDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextCreateDrawSnapshot")]
        internal static extern unsafe long SkiaTextlayoutEditableTextCreateDrawSnapshot(IntPtr editableText,
out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextDrawSnapshotDestroy")]
        internal static extern unsafe long SkiaTextlayoutEditableTextDrawSnapshotDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSetText")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSetText(IntPtr editableText,
void* text,
ulong size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextGetText")]
        internal static extern unsafe long SkiaTextlayoutEditableTextGetText(IntPtr editableText,
out IntPtr value);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSetViewport")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSetViewport(IntPtr editableText,
float width,
float height);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSetSoftWrap")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSetSoftWrap(IntPtr editableText,
int softWrap);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextGetSoftWrap")]
        internal static extern unsafe long SkiaTextlayoutEditableTextGetSoftWrap(IntPtr editableText,
out int softWrap);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSetFocused")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSetFocused(IntPtr editableText,
int focused);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextGetFocused")]
        internal static extern unsafe long SkiaTextlayoutEditableTextGetFocused(IntPtr editableText,
out int focused);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSetTextOverflow")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSetTextOverflow(IntPtr editableText,
int textOverflow);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextGetTextOverflow")]
        internal static extern unsafe long SkiaTextlayoutEditableTextGetTextOverflow(IntPtr editableText,
out int textOverflow);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSetEllipsis")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSetEllipsis(IntPtr editableText,
void* text,
ulong size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSetMaskInput")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSetMaskInput(IntPtr editableText,
int maskInput);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextGetMaskInput")]
        internal static extern unsafe long SkiaTextlayoutEditableTextGetMaskInput(IntPtr editableText,
out int maskInput);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSetMaskChar")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSetMaskChar(IntPtr editableText,
void* text,
ulong size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSetCaretColor")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSetCaretColor(IntPtr editableText,
int r,
int g,
int b,
int a);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSetSelectionColor")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSetSelectionColor(IntPtr editableText,
int r,
int g,
int b,
int a);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSetCaretWidth")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSetCaretWidth(IntPtr editableText,
float width);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSetCaretVisible")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSetCaretVisible(IntPtr editableText,
int visible);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSetAutoMargin")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSetAutoMargin(IntPtr editableText,
int left,
int top,
int right,
int bottom);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextGetAutoMargin")]
        internal static extern unsafe long SkiaTextlayoutEditableTextGetAutoMargin(IntPtr editableText,
out int left,
out int top,
out int right,
out int bottom);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextInsertText")]
        internal static extern unsafe long SkiaTextlayoutEditableTextInsertText(IntPtr editableText,
void* text,
ulong size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSetComposition")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSetComposition(IntPtr editableText,
void* text,
ulong size,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextCommitComposition")]
        internal static extern unsafe long SkiaTextlayoutEditableTextCommitComposition(IntPtr editableText,
void* text,
ulong size,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextClearComposition")]
        internal static extern unsafe long SkiaTextlayoutEditableTextClearComposition(IntPtr editableText,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextDeleteBackward")]
        internal static extern unsafe long SkiaTextlayoutEditableTextDeleteBackward(IntPtr editableText,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextDeleteForward")]
        internal static extern unsafe long SkiaTextlayoutEditableTextDeleteForward(IntPtr editableText,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextUndo")]
        internal static extern unsafe long SkiaTextlayoutEditableTextUndo(IntPtr editableText,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextRedo")]
        internal static extern unsafe long SkiaTextlayoutEditableTextRedo(IntPtr editableText,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextBreakUndoGroup")]
        internal static extern unsafe long SkiaTextlayoutEditableTextBreakUndoGroup(IntPtr editableText);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextMovePrevious")]
        internal static extern unsafe long SkiaTextlayoutEditableTextMovePrevious(IntPtr editableText,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextMoveNext")]
        internal static extern unsafe long SkiaTextlayoutEditableTextMoveNext(IntPtr editableText,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextMovePreviousExtendingSelection")]
        internal static extern unsafe long SkiaTextlayoutEditableTextMovePreviousExtendingSelection(IntPtr editableText,
int extendSelection,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextMoveNextExtendingSelection")]
        internal static extern unsafe long SkiaTextlayoutEditableTextMoveNextExtendingSelection(IntPtr editableText,
int extendSelection,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextMoveUpExtendingSelection")]
        internal static extern unsafe long SkiaTextlayoutEditableTextMoveUpExtendingSelection(IntPtr editableText,
int extendSelection,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextMoveDownExtendingSelection")]
        internal static extern unsafe long SkiaTextlayoutEditableTextMoveDownExtendingSelection(IntPtr editableText,
int extendSelection,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextMoveLineStartExtendingSelection")]
        internal static extern unsafe long SkiaTextlayoutEditableTextMoveLineStartExtendingSelection(IntPtr editableText,
int extendSelection,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextMoveLineEndExtendingSelection")]
        internal static extern unsafe long SkiaTextlayoutEditableTextMoveLineEndExtendingSelection(IntPtr editableText,
int extendSelection,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextMoveDocumentStartExtendingSelection")]
        internal static extern unsafe long SkiaTextlayoutEditableTextMoveDocumentStartExtendingSelection(IntPtr editableText,
int extendSelection,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextMoveDocumentEndExtendingSelection")]
        internal static extern unsafe long SkiaTextlayoutEditableTextMoveDocumentEndExtendingSelection(IntPtr editableText,
int extendSelection,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextHitTest")]
        internal static extern unsafe long SkiaTextlayoutEditableTextHitTest(IntPtr editableText,
float x,
float y,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextHitTestExtendingSelection")]
        internal static extern unsafe long SkiaTextlayoutEditableTextHitTestExtendingSelection(IntPtr editableText,
float x,
float y,
int extendSelection,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextEnsureCaretVisible")]
        internal static extern unsafe long SkiaTextlayoutEditableTextEnsureCaretVisible(IntPtr editableText);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextScrollByX")]
        internal static extern unsafe long SkiaTextlayoutEditableTextScrollByX(IntPtr editableText,
float delta,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextScrollByY")]
        internal static extern unsafe long SkiaTextlayoutEditableTextScrollByY(IntPtr editableText,
float delta,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextGetCursor")]
        internal static extern unsafe long SkiaTextlayoutEditableTextGetCursor(IntPtr editableText,
out ulong utf8Offset,
out ulong utf16Offset,
out int affinity);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSetCursorUtf8")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSetCursorUtf8(IntPtr editableText,
ulong utf8Offset,
int affinity);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextGetSelection")]
        internal static extern unsafe long SkiaTextlayoutEditableTextGetSelection(IntPtr editableText,
out ulong anchorUtf8,
out ulong focusUtf8,
out ulong startUtf8,
out ulong endUtf8,
out int anchorAffinity,
out int focusAffinity,
out int hasSelection);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextGetSelectedText")]
        internal static extern unsafe long SkiaTextlayoutEditableTextGetSelectedText(IntPtr editableText,
out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSetSelectionUtf8")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSetSelectionUtf8(IntPtr editableText,
ulong anchorUtf8,
ulong focusUtf8,
int anchorAffinity,
int focusAffinity,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextClearSelection")]
        internal static extern unsafe long SkiaTextlayoutEditableTextClearSelection(IntPtr editableText,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextDeleteWordBackward")]
        internal static extern unsafe long SkiaTextlayoutEditableTextDeleteWordBackward(IntPtr editableText,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextDeleteWordForward")]
        internal static extern unsafe long SkiaTextlayoutEditableTextDeleteWordForward(IntPtr editableText,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextMovePreviousWordExtendingSelection")]
        internal static extern unsafe long SkiaTextlayoutEditableTextMovePreviousWordExtendingSelection(IntPtr editableText,
int extendSelection,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextMoveNextWordExtendingSelection")]
        internal static extern unsafe long SkiaTextlayoutEditableTextMoveNextWordExtendingSelection(IntPtr editableText,
int extendSelection,
int stopAtWordEnd,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextMovePageUpExtendingSelection")]
        internal static extern unsafe long SkiaTextlayoutEditableTextMovePageUpExtendingSelection(IntPtr editableText,
int extendSelection,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextMovePageDownExtendingSelection")]
        internal static extern unsafe long SkiaTextlayoutEditableTextMovePageDownExtendingSelection(IntPtr editableText,
int extendSelection,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSelectWordAt")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSelectWordAt(IntPtr editableText,
float x,
float y,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSelectParagraphAt")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSelectParagraphAt(IntPtr editableText,
float x,
float y,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSetParagraphDirection")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSetParagraphDirection(IntPtr editableText,
int direction);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSelectAll")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSelectAll(IntPtr editableText,
out int changed);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextUtf8ToUtf16")]
        internal static extern unsafe long SkiaTextlayoutEditableTextUtf8ToUtf16(IntPtr editableText,
ulong utf8Offset,
out ulong utf16Offset);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextUtf16ToUtf8")]
        internal static extern unsafe long SkiaTextlayoutEditableTextUtf16ToUtf8(IntPtr editableText,
ulong utf16Offset,
out ulong utf8Offset);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextSnapUtf8")]
        internal static extern unsafe long SkiaTextlayoutEditableTextSnapUtf8(IntPtr editableText,
ulong utf8Offset,
int mode,
out ulong snappedUtf8Offset);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextGetCaretRect")]
        internal static extern unsafe long SkiaTextlayoutEditableTextGetCaretRect(IntPtr editableText,
out float left,
out float top,
out float right,
out float bottom);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextGetCompositionRect")]
        internal static extern unsafe long SkiaTextlayoutEditableTextGetCompositionRect(IntPtr editableText,
out float left,
out float top,
out float right,
out float bottom);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextGetMetrics")]
        internal static extern unsafe long SkiaTextlayoutEditableTextGetMetrics(IntPtr editableText,
out float height,
out float longestLine,
out float minIntrinsicWidth,
out float maxIntrinsicWidth,
out float contentWidth,
out float scrollX,
out float scrollY,
out float viewportWidth,
out float viewportHeight);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextGetLineCount")]
        internal static extern unsafe long SkiaTextlayoutEditableTextGetLineCount(IntPtr editableText,
out ulong lineCount);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutEditableTextGetLineMetrics")]
        internal static extern unsafe long SkiaTextlayoutEditableTextGetLineMetrics(IntPtr editableText,
ulong lineNumber,
out ulong startUtf8,
out ulong endUtf8,
out float ascent,
out float descent,
out float unscaledAscent,
out float height,
out float width,
out float left,
out float baseline);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphBuilderCreate")]
        internal static extern unsafe long SkiaTextlayoutParagraphBuilderCreate(out IntPtr ret,
IntPtr style);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphBuilderDestroy")]
        internal static extern unsafe long SkiaTextlayoutParagraphBuilderDestroy(out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphBuilderPushStyle")]
        internal static extern unsafe long SkiaTextlayoutParagraphBuilderPushStyle(IntPtr b,
IntPtr style);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphBuilderPop")]
        internal static extern unsafe long SkiaTextlayoutParagraphBuilderPop(IntPtr b);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphBuilderBuild")]
        internal static extern unsafe long SkiaTextlayoutParagraphBuilderBuild(IntPtr b,
out IntPtr paragraph);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphBuilderAddText")]
        internal static extern unsafe long SkiaTextlayoutParagraphBuilderAddText(IntPtr b,
byte* text,
ulong len);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphBuilderAddPlaceholder")]
        internal static extern unsafe long SkiaTextlayoutParagraphBuilderAddPlaceholder(IntPtr b,
float width,
float height,
int alignment,
int baseline,
float baselineOffset);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphBuilderAddRuby")]
        internal static extern unsafe long SkiaTextlayoutParagraphBuilderAddRuby(IntPtr b,
ulong startUtf8,
ulong endUtf8,
byte* text,
ulong len);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphBuilderAddTateChuYoko")]
        internal static extern unsafe long SkiaTextlayoutParagraphBuilderAddTateChuYoko(IntPtr b,
ulong startUtf8,
ulong endUtf8,
int sizing);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphBuilderAddOrientationOverride")]
        internal static extern unsafe long SkiaTextlayoutParagraphBuilderAddOrientationOverride(IntPtr b,
ulong startUtf8,
ulong endUtf8,
int orientation);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphBuilderAddNoWrap")]
        internal static extern unsafe long SkiaTextlayoutParagraphBuilderAddNoWrap(IntPtr b,
ulong startUtf8,
ulong endUtf8);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphBuilderAddRubyWithStyle")]
        internal static extern unsafe long SkiaTextlayoutParagraphBuilderAddRubyWithStyle(IntPtr b,
ulong startUtf8,
ulong endUtf8,
byte* text,
ulong len,
IntPtr rubyTextStyle,
float fontSizeMultiplier,
float gap,
int position,
int alignment,
int overhang,
int overflow);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphBuilderAddRubyWithRuns")]
        internal static extern unsafe long SkiaTextlayoutParagraphBuilderAddRubyWithRuns(IntPtr b,
ulong startUtf8,
ulong endUtf8,
void** runTexts,
ulong* runLengths,
int* hasColors,
uint* colorsArgb,
int* fontWeights,
int* fontSlants,
uint runCount,
IntPtr rubyTextStyle,
float fontSizeMultiplier,
float gap,
int position,
int alignment,
int overhang,
int overflow);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleCreate")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleCreate(out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleDestroy")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleDestroy(out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetStrutStyle")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetStrutStyle(IntPtr s,
out IntPtr strutStyle);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetStrutStyle")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetStrutStyle(IntPtr s,
IntPtr strutStyle);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetTextStyle")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetTextStyle(IntPtr s,
out IntPtr textStyle);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetTextStyle")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetTextStyle(IntPtr s,
IntPtr textStyle);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetWritingMode")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetWritingMode(IntPtr s,
out int writingMode);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetWritingMode")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetWritingMode(IntPtr s,
int writingMode);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetTextDirection")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetTextDirection(IntPtr s,
out int direction);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetTextDirection")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetTextDirection(IntPtr s,
int direction);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetTextAlign")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetTextAlign(IntPtr s,
out int align);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetTextAlign")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetTextAlign(IntPtr s,
int align);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetTextIndent")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetTextIndent(IntPtr s,
out float value,
out int isPercentage);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetTextIndent")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetTextIndent(IntPtr s,
float value,
int isPercentage);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetMaxLines")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetMaxLines(IntPtr s,
out ulong maxLines);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetMaxLines")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetMaxLines(IntPtr s,
ulong maxLines);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleClearMaxLines")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleClearMaxLines(IntPtr s);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetEllipsis")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetEllipsis(IntPtr s,
byte* ellipsis);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetHeight")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetHeight(IntPtr s,
out float height);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetHeight")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetHeight(IntPtr s,
float height);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetTextHeightBehavior")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetTextHeightBehavior(IntPtr s,
out int behavior);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetTextHeightBehavior")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetTextHeightBehavior(IntPtr s,
int behavior);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleIsUnlimitedLines")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleIsUnlimitedLines(IntPtr s,
out int unlimitedLines);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleIsEllipsized")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleIsEllipsized(IntPtr s,
out int isEllipsized);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetEffectiveAlign")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetEffectiveAlign(IntPtr s,
out int effectiveAlign);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleIsHintingOn")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleIsHintingOn(IntPtr s,
out int hintingIsOn);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleTurnHintingOff")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleTurnHintingOff(IntPtr s);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetReplaceTabCharacters")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetReplaceTabCharacters(IntPtr s,
out int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetReplaceTabCharacters")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetReplaceTabCharacters(IntPtr s,
int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetApplyRoundingHack")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetApplyRoundingHack(IntPtr s,
out int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetApplyRoundingHack")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetApplyRoundingHack(IntPtr s,
int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetRenderSoftHyphens")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetRenderSoftHyphens(IntPtr s,
out int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetRenderSoftHyphens")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetRenderSoftHyphens(IntPtr s,
int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetTextAutospace")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetTextAutospace(IntPtr s,
out int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetTextAutospace")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetTextAutospace(IntPtr s,
int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetEllipsisPosition")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetEllipsisPosition(IntPtr s,
out int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetEllipsisPosition")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetEllipsisPosition(IntPtr s,
int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetEllipsisMiddleRatio")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetEllipsisMiddleRatio(IntPtr s,
out float v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetEllipsisMiddleRatio")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetEllipsisMiddleRatio(IntPtr s,
float v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetLeadingDistribution")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetLeadingDistribution(IntPtr s,
out int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetLeadingDistribution")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetLeadingDistribution(IntPtr s,
int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetTextBoxTrim")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetTextBoxTrim(IntPtr s,
out int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetTextBoxTrim")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetTextBoxTrim(IntPtr s,
int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetTextBoxEdge")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetTextBoxEdge(IntPtr s,
out int overEdge,
out int underEdge);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetTextBoxEdge")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetTextBoxEdge(IntPtr s,
int overEdge,
int underEdge);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetWordBreak")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetWordBreak(IntPtr s,
out int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetWordBreak")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetWordBreak(IntPtr s,
int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetLineBreakStrictness")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetLineBreakStrictness(IntPtr s,
out int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetLineBreakStrictness")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetLineBreakStrictness(IntPtr s,
int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetTextWrapMode")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetTextWrapMode(IntPtr s,
out int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetTextWrapMode")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetTextWrapMode(IntPtr s,
int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleGetHangingPunctuation")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleGetHangingPunctuation(IntPtr s,
out int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutParagraphStyleSetHangingPunctuation")]
        internal static extern unsafe long SkiaTextlayoutParagraphStyleSetHangingPunctuation(IntPtr s,
int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleCreate")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleCreate(out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleDestroy")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleDestroy(out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleSetFontFamilies")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleSetFontFamilies(IntPtr s,
void** families,
uint size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleSetFontFamilyTokens")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleSetFontFamilyTokens(IntPtr s,
void** families,
int* familyKinds,
uint size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleSetFontStyle")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleSetFontStyle(IntPtr s,
int weight,
int width,
int slant);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleGetFontStyle")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleGetFontStyle(IntPtr s,
out int weight,
out int width,
out int slant);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleSetFontSize")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleSetFontSize(IntPtr s,
float size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleGetFontSize")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleGetFontSize(IntPtr s,
out float size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleSetHeight")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleSetHeight(IntPtr s,
float height);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleGetHeight")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleGetHeight(IntPtr s,
out float height);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleSetLeading")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleSetLeading(IntPtr s,
float leading);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleGetLeading")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleGetLeading(IntPtr s,
out float leading);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleSetStrutEnabled")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleSetStrutEnabled(IntPtr s,
int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleGetStrutEnabled")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleGetStrutEnabled(IntPtr s,
out int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleSetForceStrutHeight")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleSetForceStrutHeight(IntPtr s,
int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleGetForceStrutHeight")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleGetForceStrutHeight(IntPtr s,
out int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleSetHeightOverride")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleSetHeightOverride(IntPtr s,
int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleGetHeightOverride")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleGetHeightOverride(IntPtr s,
out int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleSetHalfLeading")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleSetHalfLeading(IntPtr s,
int halfLeading);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutStrutStyleGetHalfLeading")]
        internal static extern unsafe long SkiaTextlayoutStrutStyleGetHalfLeading(IntPtr s,
out int halfLeading);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleCreate")]
        internal static extern unsafe long SkiaTextlayoutTextStyleCreate(out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleCreateRichTextBase")]
        internal static extern unsafe long SkiaTextlayoutTextStyleCreateRichTextBase(IntPtr source,
out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleDestroy")]
        internal static extern unsafe long SkiaTextlayoutTextStyleDestroy(out IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetColor")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetColor(IntPtr s,
int r,
int g,
int b,
int a);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetColor")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetColor(IntPtr s,
out int r,
out int g,
out int b,
out int a);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleHasBackground")]
        internal static extern unsafe long SkiaTextlayoutTextStyleHasBackground(IntPtr s,
out int ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetBackgroundColor")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetBackgroundColor(IntPtr s,
int r,
int g,
int b,
int a);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetBackgroundColor")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetBackgroundColor(IntPtr s,
out int r,
out int g,
out int b,
out int a);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleClearBackgroundColor")]
        internal static extern unsafe long SkiaTextlayoutTextStyleClearBackgroundColor(IntPtr s);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetDecoration")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetDecoration(IntPtr s,
out int decoration);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetDecoration")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetDecoration(IntPtr s,
int decoration);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetDecorationMode")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetDecorationMode(IntPtr s,
out int decoration);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetDecorationMode")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetDecorationMode(IntPtr s,
int decorationMode);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetDecorationColor")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetDecorationColor(IntPtr s,
out int r,
out int g,
out int b,
out int a);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetDecorationColor")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetDecorationColor(IntPtr s,
int r,
int g,
int b,
int a);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetDecorationStyle")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetDecorationStyle(IntPtr s,
out int decorationStyle);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetDecorationStyle")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetDecorationStyle(IntPtr s,
int decorationStyle);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetDecorationThicknessMultiplier")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetDecorationThicknessMultiplier(IntPtr s,
out float multiplier);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetDecorationThicknessMultiplier")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetDecorationThicknessMultiplier(IntPtr s,
float multiplier);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetFontStyle")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetFontStyle(IntPtr s,
int weight,
int width,
int slant);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetFontStyle")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetFontStyle(IntPtr s,
out int weight,
out int width,
out int slant);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleAddShadow")]
        internal static extern unsafe long SkiaTextlayoutTextStyleAddShadow(IntPtr s,
int colorR,
int colorG,
int colorB,
int colorA,
float offsetX,
float offsetY,
double blurSigma);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleResetShadow")]
        internal static extern unsafe long SkiaTextlayoutTextStyleResetShadow(IntPtr s);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetFontFeatureNumber")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetFontFeatureNumber(IntPtr s,
out ulong num);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleAddFontFeature")]
        internal static extern unsafe long SkiaTextlayoutTextStyleAddFontFeature(IntPtr s,
byte* fontFeature,
int value);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetFontFeature")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetFontFeature(IntPtr s,
byte* fontFeature,
int value);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleRemoveFontFeature")]
        internal static extern unsafe long SkiaTextlayoutTextStyleRemoveFontFeature(IntPtr s,
byte* fontFeature);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleCopyFontFeaturesFrom")]
        internal static extern unsafe long SkiaTextlayoutTextStyleCopyFontFeaturesFrom(IntPtr s,
IntPtr other);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleResetFontFeatures")]
        internal static extern unsafe long SkiaTextlayoutTextStyleResetFontFeatures(IntPtr s);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetFontSize")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetFontSize(IntPtr s,
float size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetFontSize")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetFontSize(IntPtr s,
out float size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetFontFamilies")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetFontFamilies(IntPtr s,
void** families,
uint size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetFontFamilyTokens")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetFontFamilyTokens(IntPtr s,
void** families,
int* familyKinds,
uint size);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetBaselineShift")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetBaselineShift(IntPtr s,
float baselineShift);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetBaselineShift")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetBaselineShift(IntPtr s,
out float baselineShift);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetHeight")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetHeight(IntPtr s,
float height);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetHeight")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetHeight(IntPtr s,
out float height);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetHeightOverride")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetHeightOverride(IntPtr s,
int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetHeightOverride")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetHeightOverride(IntPtr s,
out int v);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetHalfLeading")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetHalfLeading(IntPtr s,
int halfLeading);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetHalfLeading")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetHalfLeading(IntPtr s,
out int halfLeading);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetLetterSpacing")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetLetterSpacing(IntPtr s,
float letterSpacing);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetLetterSpacing")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetLetterSpacing(IntPtr s,
out float letterSpacing);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetWordSpacing")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetWordSpacing(IntPtr s,
float wordSpacing);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetWordSpacing")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetWordSpacing(IntPtr s,
out float wordSpacing);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetTypeface")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetTypeface(IntPtr s,
IntPtr typeFace);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetLocale")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetLocale(IntPtr s,
byte* locale);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetTextBaseline")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetTextBaseline(IntPtr s,
int textBaseline);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetTextBaseline")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetTextBaseline(IntPtr s,
out int textBaseline);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetPlaceholder")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetPlaceholder(IntPtr s);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleIsPlaceholder")]
        internal static extern unsafe long SkiaTextlayoutTextStyleIsPlaceholder(IntPtr s,
out int isPlaceholder);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetOutline")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetOutline(IntPtr s,
int colorR,
int colorG,
int colorB,
int colorA,
float width);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetOutline")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetOutline(IntPtr s,
out int colorR,
out int colorG,
out int colorB,
out int colorA,
out float width);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleClearOutline")]
        internal static extern unsafe long SkiaTextlayoutTextStyleClearOutline(IntPtr s);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetFontVariationNumber")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetFontVariationNumber(IntPtr s,
out ulong num);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleGetFontVariationAt")]
        internal static extern unsafe long SkiaTextlayoutTextStyleGetFontVariationAt(IntPtr s,
ulong index,
out uint tag,
out float value);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleSetFontVariation")]
        internal static extern unsafe long SkiaTextlayoutTextStyleSetFontVariation(IntPtr s,
uint tag,
float value);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleRemoveFontVariation")]
        internal static extern unsafe long SkiaTextlayoutTextStyleRemoveFontVariation(IntPtr s,
uint tag);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleResetFontVariations")]
        internal static extern unsafe long SkiaTextlayoutTextStyleResetFontVariations(IntPtr s);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroSkiaTextlayoutTextStyleCopyFontVariationsFrom")]
        internal static extern unsafe long SkiaTextlayoutTextStyleCopyFontVariationsFrom(IntPtr s,
IntPtr other);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroStringComparatorCreate")]
        internal static extern unsafe long StringComparatorCreate(out IntPtr ret,
byte* collation);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroStringComparatorDestroy")]
        internal static extern unsafe long StringComparatorDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroStringComparatorCompare")]
        internal static extern unsafe long StringComparatorCompare(IntPtr cmp,
out int result,
byte* a,
byte* b);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroCopyAndLoadICU")]
        internal static extern unsafe long CopyAndLoadICU(byte* ptr,
ulong size,
byte* dir);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroLoadICU")]
        internal static extern unsafe long LoadICU(byte* ptr,
byte* dir);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroIsICULoaded")]
        internal static extern unsafe long IsICULoaded(out int loaded);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnicodeNormalizerCreate")]
        internal static extern unsafe long UnicodeNormalizerCreate(out IntPtr ret,
byte* name,
int mode);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnicodeNormalizerDestroy")]
        internal static extern unsafe long UnicodeNormalizerDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnicodeNormalizerNormalize")]
        internal static extern unsafe long UnicodeNormalizerNormalize(IntPtr seg,
out IntPtr ret,
byte* text);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnicodeSegmenterCreate")]
        internal static extern unsafe long UnicodeSegmenterCreate(out IntPtr ret,
byte* locale,
byte* text);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnicodeSegmenterDestroy")]
        internal static extern unsafe long UnicodeSegmenterDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnicodeSegmenterFirst")]
        internal static extern unsafe long UnicodeSegmenterFirst(IntPtr seg,
out int ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnicodeSegmenterNext")]
        internal static extern unsafe long UnicodeSegmenterNext(IntPtr seg,
out int ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnicodeSegmenterCurrent")]
        internal static extern unsafe long UnicodeSegmenterCurrent(IntPtr seg,
out int ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnicodeSegmenterPrevious")]
        internal static extern unsafe long UnicodeSegmenterPrevious(IntPtr seg,
out int ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnicodeSegmenterSubString")]
        internal static extern unsafe long UnicodeSegmenterSubString(IntPtr seg,
out IntPtr ret,
int start,
int len);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnicodeTransliteratorCreate")]
        internal static extern unsafe long UnicodeTransliteratorCreate(out IntPtr ret,
byte* id,
int direction);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnicodeTransliteratorDestroy")]
        internal static extern unsafe long UnicodeTransliteratorDestroy(ref IntPtr ret);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnicodeTransliteratorTransliterate")]
        internal static extern unsafe long UnicodeTransliteratorTransliterate(IntPtr t,
out IntPtr output,
byte* input);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnicodeCaseMapToUpper")]
        internal static extern unsafe long UnicodeCaseMapToUpper(out IntPtr ret,
byte* locale,
byte* text);



        [DllImport(dllName, EntryPoint = EntryPointPrefix + "MilestroUnicodeCaseMapToLower")]
        internal static extern unsafe long UnicodeCaseMapToLower(out IntPtr ret,
byte* locale,
byte* text);


    }
}
