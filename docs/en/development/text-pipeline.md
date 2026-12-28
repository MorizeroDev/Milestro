# Text pipeline implementation

[English](text-pipeline.md) | [简体中文](../../zh/development/text-pipeline.md)

This page describes text preparation, caches, and glyph output.
For component settings and fallback conditions, use the
[rendering reference](../reference/rendering.md#experimental-glyph-meshes).

## Preparation and layout

`TextPreparationScheduler` collects dirty Canvas producers and processes them
at uGUI `PostLayout`. Repeated setters share one pending preparation. Explicit
refreshes consume pending work, while changes during preparation stay queued.
Disabling or destroying a producer cancels its pending work. World-space and
standalone producers retain their synchronous update paths.

TextLabel retains native glyph positions and metrics so measurement and texture
drawing can consume the same layout. Its compact atlas view is owner-versioned
and consumed synchronously; published mesh outputs own their buffers.
Paragraph retains an owned export captured from actual paragraph painting.
Export does not perform an additional shaping or layout pass.

Dynamic Paragraph content builds and lays out. During a full NoWrap rebuild,
each paragraph is laid out at the probe width and then at the final width.
Width queries use a UTF-16 range extent; native UTF-8 inputs count with the same
SkUnicode conversion semantics as editing.

Base text-style projection copies only the fields the rich-text path preserves.
Block and payload overrides then apply in their original order, including
indentation, ellipsis, and vertical settings.

## Font configuration and invalidation

Managed synchronization reads the actual font configuration on each call.
An empty configuration resets user mappings. A nonempty configuration is sent
through `MilestroSkiaFontRegistryReplaceFontFamilyKeywordMappings` as a complete
table; native code compares it with the current table before replacing it.

Normalized keyword insertion order does not matter. Token kind, value, and
sequence do matter, and an empty override differs from a missing entry.
Equivalent tables preserve caches. Changed tables, individual native setters,
explicit cache clears, and successful font registration invalidate them.
Resetting an already empty table preserves caches too.

Native owns the effective table, so the next managed synchronization reapplies
the configuration over direct native changes and a new font collection; the
managed side only stores the configuration and keeps no mirror. The mutable
dictionary and returned lists are read only during the synchronization call, so
mutate them outside it.

Retaining caches trades memory for CPU work. The Paragraph cache is bounded by
entry count; the FontCollection face and variation caches have no entry bound.
Measure the native cache footprint separately; an entry limit does not bound
total bytes.

## Glyph meshes and texture presentation

`TextGlyphAtlas` shares Alpha8 pages between supported TextLabel and TextBlock
outputs. SkParagraph remains responsible for shaping, fallback, and line breaks.
Glyph keys include font identity, raster settings, scale, and quantized subpixel
phase. Depending on the font flags, phases use quarter-pixel steps; baseline
snapping is retained. Warming therefore happens per glyph/phase pair; the remaining phases of a
character warm on their first appearance.

Pages keep stable UVs while referenced and stay alive until the last output
reference is released; an output must fit on one page. Mesh buffers are reused
where possible; dynamic layout and Canvas updates allocate as needed.

Default Canvas texture presentation uses `Resources/Milestro/TextPremultiplied.shader`
to avoid applying edge coverage twice; custom materials keep their own behavior.
The glyph shader is `Resources/Milestro/TextGlyphMesh.shader`. Glyph meshes are off by default.
