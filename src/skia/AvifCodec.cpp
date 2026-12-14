#include "Milestro/skia/AvifCodec.h"

#include <avif/avif.h>

#include "include/codec/SkCodec.h"
#include "include/codec/SkCodecAnimation.h"
#include "include/codec/SkEncodedImageFormat.h"
#include "include/codec/SkEncodedOrigin.h"
#include "include/core/SkColorType.h"
#include "include/core/SkData.h"
#include "include/core/SkImageInfo.h"
#include "include/core/SkRect.h"
#include "include/core/SkRefCnt.h"
#include "include/core/SkStream.h"
#include "include/private/SkEncodedInfo.h"
#include "modules/skcms/skcms.h"
#include "src/codec/SkCodecPriv.h"
#include "src/codec/SkFrameHolder.h"
#include "src/codec/SkScalingCodec.h"
#include "src/core/SkStreamPriv.h"

#include <cstddef>
#include <cstdint>
#include <cstring>
#include <memory>
#include <mutex>
#include <utility>
#include <vector>

namespace milestro::skia {
namespace {

struct AvifDecoderDeleter {
    void operator()(avifDecoder* decoder) const {
        if (decoder != nullptr) {
            avifDecoderDestroy(decoder);
        }
    }
};
using AvifDecoderPtr = std::unique_ptr<avifDecoder, AvifDecoderDeleter>;

struct AvifImageDeleter {
    void operator()(avifImage* image) const {
        if (image != nullptr) {
            avifImageDestroy(image);
        }
    }
};
using AvifImagePtr = std::unique_ptr<avifImage, AvifImageDeleter>;

struct AvifRgbPixelsGuard {
    explicit AvifRgbPixelsGuard(avifRGBImage* img) : rgb(img) {}
    ~AvifRgbPixelsGuard() {
        if (rgb != nullptr && rgb->pixels != nullptr) {
            avifRGBImageFreePixels(rgb);
        }
    }
    AvifRgbPixelsGuard(const AvifRgbPixelsGuard&) = delete;
    AvifRgbPixelsGuard& operator=(const AvifRgbPixelsGuard&) = delete;
    avifRGBImage* rgb;
};

SkEncodedOrigin ComputeSkEncodedOrigin(const avifImage& image) {
    const int angle = ((image.transformFlags & AVIF_TRANSFORM_IROT) && image.irot.angle <= 3)
                              ? static_cast<int>(image.irot.angle)
                              : 0;
    const int axis = ((image.transformFlags & AVIF_TRANSFORM_IMIR) && image.imir.axis <= 1)
                             ? static_cast<int>(image.imir.axis)
                             : -1;
    static constexpr SkEncodedOrigin kAxisAngleToSkEncodedOrigin[3][4] = {
            {kTopLeft_SkEncodedOrigin,
             kLeftBottom_SkEncodedOrigin,
             kBottomRight_SkEncodedOrigin,
             kRightTop_SkEncodedOrigin},
            {kBottomLeft_SkEncodedOrigin,
             kLeftTop_SkEncodedOrigin,
             kTopRight_SkEncodedOrigin,
             kRightBottom_SkEncodedOrigin},
            {kTopRight_SkEncodedOrigin,
             kRightBottom_SkEncodedOrigin,
             kBottomLeft_SkEncodedOrigin,
             kLeftTop_SkEncodedOrigin},
    };
    return kAxisAngleToSkEncodedOrigin[axis + 1][angle];
}

class MilestroAvifCodec final : public SkScalingCodec {
public:
    static bool IsAvif(const void* buffer, size_t bytesRead) {
        if (buffer == nullptr || bytesRead == 0) {
            return false;
        }
        avifROData avifData = {static_cast<const uint8_t*>(buffer), bytesRead};
        return avifPeekCompatibleFileType(&avifData) == AVIF_TRUE;
    }

    static std::unique_ptr<SkCodec> Decode(std::unique_ptr<SkStream> stream,
                                           SkCodec::Result* outResult,
                                           SkCodecs::DecodeContext) {
        SkCodec::Result resultStorage = kInvalidInput;
        if (!outResult) {
            outResult = &resultStorage;
        }
        if (!stream) {
            *outResult = kInvalidInput;
            return nullptr;
        }

        sk_sp<const SkData> data;
        if (stream->getMemoryBase()) {
            data = SkData::MakeWithoutCopy(stream->getMemoryBase(), stream->getLength());
        } else {
            data = SkStreamPriv::CopyStreamToData(stream.get());
            stream.reset();
        }
        if (!data || data->empty()) {
            *outResult = kInvalidInput;
            return nullptr;
        }
        return MakeFromData(std::move(stream), std::move(data), outResult);
    }

protected:
    SkEncodedImageFormat onGetEncodedFormat() const override {
        return SkEncodedImageFormat::kAVIF;
    }

    int onGetFrameCount() override {
        if (!fUseAnimation) {
            return 1;
        }
        if (fFrameHolder.size() == 0) {
            if (fAvifDecoder->imageCount <= 1) {
                fUseAnimation = false;
                return 1;
            }
            const bool hasAlpha = (fAvifDecoder->alphaPresent == AVIF_TRUE);
            fFrameHolder.reserve(fAvifDecoder->imageCount);
            for (int i = 0; i < fAvifDecoder->imageCount; ++i) {
                Frame* frame = fFrameHolder.appendNewFrame(hasAlpha);
                frame->setXYWH(0, 0, this->dimensions().width(), this->dimensions().height());
                frame->setDisposalMethod(SkCodecAnimation::DisposalMethod::kKeep);
                avifImageTiming timing{};
                if (avifDecoderNthImageTiming(fAvifDecoder.get(), static_cast<uint32_t>(i), &timing) == AVIF_RESULT_OK) {
                    frame->setDuration(static_cast<int>(timing.duration * 1000.0));
                }
                frame->setRequiredFrame(SkCodec::kNoFrame);
                frame->setHasAlpha(hasAlpha);
            }
        }
        return fFrameHolder.size();
    }

    bool onGetFrameInfo(int i, FrameInfo* frameInfo) const override {
        const Frame* frame = fFrameHolder.frame(i);
        if (!frame) {
            return false;
        }
        if (frameInfo) {
            frame->fillIn(frameInfo, true);
        }
        return true;
    }

    int onGetRepetitionCount() override {
        if (!fUseAnimation || fAvifDecoder->imageCount <= 1) {
            return 0;
        }
        if (fAvifDecoder->repetitionCount == AVIF_REPETITION_COUNT_INFINITE ||
            fAvifDecoder->repetitionCount < 0) {
            return kRepetitionCountInfinite;
        }
        return fAvifDecoder->repetitionCount;
    }

    IsAnimated onIsAnimated() override {
        return (fUseAnimation && fAvifDecoder->imageCount > 1) ? IsAnimated::kYes : IsAnimated::kNo;
    }

    const SkFrameHolder* getFrameHolder() const override { return &fFrameHolder; }

    bool conversionSupported(const SkImageInfo& dstInfo,
                             bool /*srcIsOpaque*/,
                             bool /*needsColorXform*/) override {
        switch (dstInfo.colorType()) {
            case kRGBA_8888_SkColorType:
            case kBGRA_8888_SkColorType:
            case kRGBA_F16_SkColorType:
            case kRGB_565_SkColorType:
                return true;
            case kRGBA_1010102_SkColorType:
                return this->colorXform();
            case kGray_8_SkColorType:
                return this->getEncodedInfo().color() == SkEncodedInfo::kGray_Color && !this->colorXform();
            default:
                return false;
        }
    }

    Result onGetPixels(const SkImageInfo& dstInfo,
                       void* dst,
                       size_t dstRowBytes,
                       const Options& options,
                       int* rowsDecoded) override {
        if (options.fSubset) {
            return kUnimplemented;
        }
        if (options.fFrameIndex < 0 ||
            (fAvifDecoder->imageCount > 0 && options.fFrameIndex >= fAvifDecoder->imageCount)) {
            return kInvalidParameters;
        }

        avifResult res = avifDecoderNthImage(fAvifDecoder.get(), static_cast<uint32_t>(options.fFrameIndex));
        if (res != AVIF_RESULT_OK || fAvifDecoder->image == nullptr) {
            return kInvalidInput;
        }

        avifImage* image = fAvifDecoder->image;
        AvifImagePtr croppedView;
        avifCropRect pendingRgbCrop{};
        bool needsRgbCrop = false;

        if (image->transformFlags & AVIF_TRANSFORM_CLAP) {
            avifCropRect rect{};
            if (avifCropRectFromCleanApertureBox(
                        &rect, &image->clap, image->width, image->height, &fAvifDecoder->diag) == AVIF_TRUE &&
                rect.width > 0 && rect.height > 0) {
                if (!avifCropRectRequiresUpsampling(&rect, image->yuvFormat)) {
                    croppedView.reset(avifImageCreateEmpty());
                    if (!croppedView ||
                        avifImageSetViewRect(croppedView.get(), image, &rect) != AVIF_RESULT_OK) {
                        return kInvalidInput;
                    }
                    image = croppedView.get();
                } else {
                    pendingRgbCrop = rect;
                    needsRgbCrop = true;
                }
            }
        }

        AvifImagePtr scaledImage;
        if (!needsRgbCrop &&
            (static_cast<uint32_t>(dstInfo.width()) != image->width ||
             static_cast<uint32_t>(dstInfo.height()) != image->height)) {
            scaledImage.reset(avifImageCreateEmpty());
            if (!scaledImage ||
                avifImageCopy(scaledImage.get(), image, AVIF_PLANES_ALL) != AVIF_RESULT_OK ||
                avifImageScale(scaledImage.get(),
                               static_cast<uint32_t>(dstInfo.width()),
                               static_cast<uint32_t>(dstInfo.height()),
                               &fAvifDecoder->diag) != AVIF_RESULT_OK) {
                return kInvalidInput;
            }
            image = scaledImage.get();
        }

        if (!this->colorXform() && !needsRgbCrop) {
            avifRGBImage rgbImage{};
            avifRGBImageSetDefaults(&rgbImage, image);
            switch (dstInfo.colorType()) {
                case kRGBA_8888_SkColorType:
                    rgbImage.depth = 8;
                    rgbImage.format = AVIF_RGB_FORMAT_RGBA;
                    break;
                case kBGRA_8888_SkColorType:
                    rgbImage.depth = 8;
                    rgbImage.format = AVIF_RGB_FORMAT_BGRA;
                    break;
                case kRGBA_F16_SkColorType:
                    rgbImage.depth = 16;
                    rgbImage.format = AVIF_RGB_FORMAT_RGBA;
                    rgbImage.isFloat = AVIF_TRUE;
                    break;
                case kRGB_565_SkColorType:
                    rgbImage.depth = 8;
                    rgbImage.format = AVIF_RGB_FORMAT_RGB_565;
                    break;
                case kGray_8_SkColorType:
                    rgbImage.depth = 8;
                    rgbImage.format = AVIF_RGB_FORMAT_GRAY;
                    break;
                default:
                    return kUnimplemented;
            }
            rgbImage.pixels = static_cast<uint8_t*>(dst);
            rgbImage.rowBytes = static_cast<uint32_t>(dstRowBytes);
            rgbImage.chromaUpsampling = AVIF_CHROMA_UPSAMPLING_AUTOMATIC;
            rgbImage.alphaPremultiplied =
                    (dstInfo.alphaType() == kPremul_SkAlphaType) ? AVIF_TRUE : AVIF_FALSE;

            if (avifImageYUVToRGB(image, &rgbImage) != AVIF_RESULT_OK) {
                return kInvalidInput;
            }
            if (rowsDecoded) {
                *rowsDecoded = dstInfo.height();
            }
            return kSuccess;
        }

        // Scratch path for color-space transform and/or odd-offset 4:2:0/4:2:2 clean-aperture crop.
        avifRGBImage scratch{};
        avifRGBImageSetDefaults(&scratch, image);
        if (this->colorXform()) {
            scratch.depth = fHighBitDepthSource ? 16 : 8;
            scratch.format = AVIF_RGB_FORMAT_RGBA;
            scratch.isFloat = AVIF_FALSE;
            scratch.alphaPremultiplied = AVIF_FALSE; // skcms colorXform expects unpremul input
        } else {
            // needsRgbCrop without colorXform: match dst format directly
            switch (dstInfo.colorType()) {
                case kRGBA_8888_SkColorType:
                    scratch.depth = 8;
                    scratch.format = AVIF_RGB_FORMAT_RGBA;
                    break;
                case kBGRA_8888_SkColorType:
                    scratch.depth = 8;
                    scratch.format = AVIF_RGB_FORMAT_BGRA;
                    break;
                case kRGBA_F16_SkColorType:
                    scratch.depth = 16;
                    scratch.format = AVIF_RGB_FORMAT_RGBA;
                    scratch.isFloat = AVIF_TRUE;
                    break;
                case kRGB_565_SkColorType:
                    scratch.depth = 8;
                    scratch.format = AVIF_RGB_FORMAT_RGB_565;
                    break;
                case kGray_8_SkColorType:
                    scratch.depth = 8;
                    scratch.format = AVIF_RGB_FORMAT_GRAY;
                    break;
                default:
                    return kUnimplemented;
            }
            scratch.alphaPremultiplied =
                    (dstInfo.alphaType() == kPremul_SkAlphaType) ? AVIF_TRUE : AVIF_FALSE;
        }
        scratch.chromaUpsampling = AVIF_CHROMA_UPSAMPLING_AUTOMATIC;

        if (avifRGBImageAllocatePixels(&scratch) != AVIF_RESULT_OK) {
            return kOutOfMemory;
        }
        AvifRgbPixelsGuard scratchGuard(&scratch);

        if (avifImageYUVToRGB(image, &scratch) != AVIF_RESULT_OK) {
            return kInvalidInput;
        }

        const uint32_t pixelBytes = avifRGBImagePixelSize(&scratch);
        const uint32_t cropX = needsRgbCrop ? pendingRgbCrop.x : 0;
        const uint32_t cropY = needsRgbCrop ? pendingRgbCrop.y : 0;
        const uint32_t cropW = needsRgbCrop ? pendingRgbCrop.width : scratch.width;
        const uint32_t cropH = needsRgbCrop ? pendingRgbCrop.height : scratch.height;

        if (cropX + cropW > scratch.width || cropY + cropH > scratch.height) {
            return kInvalidInput;
        }

        const int outW = dstInfo.width();
        const int outH = dstInfo.height();
        std::vector<uint8_t> scaledRow;
        const bool scaleInRgb = (static_cast<uint32_t>(outW) != cropW ||
                                 static_cast<uint32_t>(outH) != cropH);
        if (scaleInRgb) {
            scaledRow.resize(static_cast<size_t>(outW) * pixelBytes);
        }

        for (int y = 0; y < outH; ++y) {
            const uint32_t srcY = cropY + (scaleInRgb
                                                   ? static_cast<uint32_t>((static_cast<uint64_t>(y) * cropH) / outH)
                                                   : static_cast<uint32_t>(y));
            const uint8_t* srcRow = scratch.pixels + static_cast<size_t>(srcY) * scratch.rowBytes +
                                    static_cast<size_t>(cropX) * pixelBytes;
            if (scaleInRgb) {
                for (int x = 0; x < outW; ++x) {
                    const uint32_t sx = static_cast<uint32_t>((static_cast<uint64_t>(x) * cropW) / outW);
                    std::memcpy(scaledRow.data() + static_cast<size_t>(x) * pixelBytes,
                                srcRow + static_cast<size_t>(sx) * pixelBytes,
                                pixelBytes);
                }
                srcRow = scaledRow.data();
            }

            uint8_t* dstRow = static_cast<uint8_t*>(dst) + static_cast<size_t>(y) * dstRowBytes;
            if (this->colorXform()) {
                this->applyColorXform(dstRow, srcRow, outW);
            } else {
                std::memcpy(dstRow, srcRow, static_cast<size_t>(outW) * pixelBytes);
            }
        }

        if (rowsDecoded) {
            *rowsDecoded = outH;
        }
        return kSuccess;
    }

private:
    class Frame final : public SkFrame {
    public:
        Frame(int i, SkEncodedInfo::Alpha alpha) : SkFrame(i), fReportedAlpha(alpha) {}

    protected:
        SkEncodedInfo::Alpha onReportedAlpha() const override { return fReportedAlpha; }

    private:
        const SkEncodedInfo::Alpha fReportedAlpha;
    };

    class FrameHolder final : public SkFrameHolder {
    public:
        ~FrameHolder() override = default;
        void setScreenSize(int w, int h) {
            fScreenWidth = w;
            fScreenHeight = h;
        }
        Frame* appendNewFrame(bool hasAlpha) {
            const int i = this->size();
            fFrames.emplace_back(
                    i, hasAlpha ? SkEncodedInfo::kUnpremul_Alpha : SkEncodedInfo::kOpaque_Alpha);
            return &fFrames[i];
        }
        const Frame* frame(int i) const {
            return (i >= 0 && i < this->size()) ? &fFrames[i] : nullptr;
        }
        int size() const { return static_cast<int>(fFrames.size()); }
        void reserve(int size) { fFrames.reserve(static_cast<size_t>(size)); }

    protected:
        const SkFrame* onGetFrame(int i) const override { return this->frame(i); }

    private:
        std::vector<Frame> fFrames;
    };

    MilestroAvifCodec(SkEncodedInfo&& info,
                      XformFormat srcFormat,
                      std::unique_ptr<SkStream> stream,
                      sk_sp<const SkData> data,
                      AvifDecoderPtr decoder,
                      SkEncodedOrigin origin,
                      bool useAnimation,
                      bool highBitDepthSource)
            : SkScalingCodec(std::move(info), srcFormat, std::move(stream), origin)
            , fData(std::move(data))
            , fAvifDecoder(std::move(decoder))
            , fUseAnimation(useAnimation)
            , fHighBitDepthSource(highBitDepthSource) {
        fFrameHolder.setScreenSize(this->dimensions().width(), this->dimensions().height());
    }

    static std::unique_ptr<SkCodec> MakeFromData(std::unique_ptr<SkStream> stream,
                                                 sk_sp<const SkData> data,
                                                 Result* result) {
        AvifDecoderPtr decoder(avifDecoderCreate());
        if (!decoder) {
            *result = kInternalError;
            return nullptr;
        }

        decoder->codecChoice = AVIF_CODEC_CHOICE_DAV1D;
        decoder->ignoreXMP = AVIF_TRUE;
        decoder->ignoreExif = AVIF_TRUE;
        decoder->strictFlags = AVIF_STRICT_DISABLED;
        decoder->imageContentToDecode = AVIF_IMAGE_CONTENT_COLOR_AND_ALPHA;

        if (avifDecoderSetIOMemory(decoder.get(), data->bytes(), data->size()) != AVIF_RESULT_OK) {
            *result = kInternalError;
            return nullptr;
        }

        if (avifDecoderParse(decoder.get()) != AVIF_RESULT_OK || decoder->image == nullptr) {
            *result = kInvalidInput;
            return nullptr;
        }

        const avifImage* image = decoder->image;
        uint32_t width = image->width;
        uint32_t height = image->height;
        if (width == 0 || height == 0) {
            *result = kInvalidInput;
            return nullptr;
        }

        if (image->transformFlags & AVIF_TRANSFORM_CLAP) {
            avifCropRect rect{};
            if (avifCropRectFromCleanApertureBox(
                        &rect, &image->clap, width, height, &decoder->diag) == AVIF_TRUE &&
                rect.width > 0 && rect.height > 0) {
                width = rect.width;
                height = rect.height;
            }
        }

        const bool highBitDepth = image->depth > 8;
        const int bitsPerComponent = highBitDepth ? 16 : 8;
        const XformFormat srcFormat =
                highBitDepth ? skcms_PixelFormat_RGBA_16161616LE : skcms_PixelFormat_RGBA_8888;

        SkEncodedInfo::Color color;
        SkEncodedInfo::Alpha alpha;
        if (decoder->alphaPresent == AVIF_TRUE) {
            color = SkEncodedInfo::kRGBA_Color;
            alpha = SkEncodedInfo::kUnpremul_Alpha;
        } else if (image->yuvFormat == AVIF_PIXEL_FORMAT_YUV400 && !highBitDepth) {
            color = SkEncodedInfo::kGray_Color;
            alpha = SkEncodedInfo::kOpaque_Alpha;
        } else {
            color = SkEncodedInfo::kRGB_Color;
            alpha = SkEncodedInfo::kOpaque_Alpha;
        }

        std::unique_ptr<SkCodecs::ColorProfile> profile;
        if (image->icc.size > 0 && image->icc.data != nullptr) {
            auto icc = SkData::MakeWithCopy(image->icc.data, image->icc.size);
            profile = SkCodecs::ColorProfile::MakeICCProfile(std::move(icc));
        } else if (image->colorPrimaries != AVIF_COLOR_PRIMARIES_UNSPECIFIED &&
                   image->transferCharacteristics != AVIF_TRANSFER_CHARACTERISTICS_UNSPECIFIED &&
                   image->colorPrimaries != AVIF_COLOR_PRIMARIES_UNKNOWN &&
                   image->transferCharacteristics != AVIF_TRANSFER_CHARACTERISTICS_UNKNOWN) {
            profile = SkCodecs::ColorProfile::MakeCICP(
                    image->colorPrimaries,
                    image->transferCharacteristics,
                    /*matrix_coefficients=*/0,
                    /*full_range_flag=*/1);
        }
        if (profile && profile->dataSpace() != SkCodecs::ColorProfile::DataSpace::kRGB) {
            profile = nullptr;
        }

        SkEncodedInfo info = SkEncodedInfo::Make(static_cast<int>(width),
                                                 static_cast<int>(height),
                                                 color,
                                                 alpha,
                                                 bitsPerComponent,
                                                 std::move(profile),
                                                 static_cast<int>(image->depth));
        const SkEncodedOrigin origin = ComputeSkEncodedOrigin(*image);
        const bool useAnimation = decoder->imageCount > 1;
        *result = kSuccess;
        return std::unique_ptr<SkCodec>(new MilestroAvifCodec(std::move(info),
                                                              srcFormat,
                                                              std::move(stream),
                                                              std::move(data),
                                                              std::move(decoder),
                                                              origin,
                                                              useAnimation,
                                                              highBitDepth));
    }

    // Must outlive fAvifDecoder because avifDecoderSetIOMemory references fData's buffer.
    sk_sp<const SkData> fData;
    AvifDecoderPtr fAvifDecoder;
    bool fUseAnimation;
    bool fHighBitDepthSource;
    FrameHolder fFrameHolder;
};

} // namespace

void EnsureAvifCodecRegistered() {
    static std::once_flag once;
    std::call_once(once, [] {
        SkCodecs::Register(SkCodecs::Decoder{
                "avif",
                MilestroAvifCodec::IsAvif,
                MilestroAvifCodec::Decode,
        });
    });
}

} // namespace milestro::skia
