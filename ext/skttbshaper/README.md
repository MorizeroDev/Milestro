# skttbshaper

`ext/skttbshaper` is a project-maintained Milestro extension for shaping one
already segmented and font-resolved UTF-8 run as upright TTB or sideways text.
It is not a copy of Skia upstream source and is separate from the pinned
`ext/skia` checkout, so Skia vendor updates do not overwrite it.

The module builds the static target `milestro_skttbshaper`, also available as
`Milestro::SkTtbShaper`. Its public header is `skttbshaper/TtbShaper.h` in the
`skia::textlayout` namespace. The module has no Milestro, SkParagraph, ICU, or
Unity dependency. It reuses the HarfBuzz library already built for the `skia`
target and does not compile a second HarfBuzz or SkShaper.

The module is integrated into SkParagraph's vertical layout in
`ext/skmodules/modules/skparagraph/src/VerticalLayout.cpp`. See
[the vertical writing guide](../../docs/en/guides/vertical-writing.md) for the
Unity feature scope and [the layout reference](../../docs/en/reference/layout-engine.md)
for vertical layout behavior.
