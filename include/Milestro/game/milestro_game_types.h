#ifndef MILESTRO_GAME_TYPES_H
#define MILESTRO_GAME_TYPES_H

#include <stdint.h>

#ifdef MILESTRO_BUILDING_ENV

#include <Milestro/common/milestro_export_macros.h>

#else

#include "milestro_export_macros.h"

#endif

namespace milestro {

namespace game {
namespace model {
class DataEnvelop;
class NumberWrapper;
class BytesWrapper;
} // namespace model
} // namespace game

namespace skia {
class Canvas;

class Image;

class FontFamilyName;

class MilestroTypefaceFamilyNameList;

class Typeface;

class Font;

class TextLineDrawSnapshot;

class TextDrawSnapshot;

class ReusableTextDrawSnapshot;

class PictureDrawSnapshot;

class GlyphLayoutSnapshot;

class Path;

class Svg;

class VertexData;

class MilestroFontFamilyInfo;

class MilestroFontFamilyList;

class MilestroFontFaceInfo;

class MilestroFontFaceList;

namespace textlayout {
class Paragraph;

class EditableText;

class EditableTextDrawSnapshot;

class ParagraphBuilder;

class ParagraphStyle;

class TextStyle;

class StrutStyle;
} // namespace textlayout
} // namespace skia

namespace icu {
class IcuUCollator;
}

namespace cdt {
class MilestroTriangulation;
}

namespace unicode {
class StringComparator;

class Normalizer;

class Segmenter;

class Transliterator;
} // namespace unicode
} // namespace milestro


typedef uint64_t (*MilestroSkiaTextlayoutParagraphSplitGlyphCallback)(const void* handler,
                                                                      uint16_t glyphId,
                                                                      milestro::skia::Font* font,

                                                                      float boundLeft,
                                                                      float boundTop,
                                                                      float boundRight,
                                                                      float boundBottom,

                                                                      float advanceWidth,
                                                                      float advanceHeight);
typedef uint64_t (*MilestroSkiaTextlayoutParagraphRectCallback)(const void* handler,
                                                                float left,
                                                                float top,
                                                                float right,
                                                                float bottom);
// direction: 0 = right-to-left, 1 = left-to-right (matches skia::textlayout::TextDirection).
typedef uint64_t (*MilestroSkiaTextlayoutParagraphTextBoxCallback)(const void* handler,
                                                                   float left,
                                                                   float top,
                                                                   float right,
                                                                   float bottom,
                                                                   int32_t direction);

#endif
