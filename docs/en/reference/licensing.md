# License and third-party notices

[English](licensing.md) | [简体中文](../../zh/reference/licensing.md)

## Milestro

Milestro's own source code in this repository is licensed under the **MIT
License**. See the root [LICENSE](../../../LICENSE) file for the full text.

## Third-party components

Milestro builds on or interoperates with the following third-party components.
The exact set linked into a native binary depends on the target platform and
build configuration.

| Component | License | Where used |
| --- | --- | --- |
| Skia & bundled `third_party/externals` (such as FreeType, libpng, libjpeg-turbo, libwebp, zlib, expat, skcms) | BSD-3-Clause and component permissive licenses | Statically linked into the native `libMilestro` library |
| HarfBuzz | MIT | Text shaping in native `libMilestro` |
| ICU (`icudtl.dat` & native ICU libraries) | Unicode License | BiDi, line breaking, and case mapping |
| `libavif` / `dav1d` | BSD-2-Clause | AVIF decoding in native `libMilestro` |
| `libyuv` | BSD-3-Clause | YUV conversion for image decoding |
| `ext/skmodules` | See [`ext/skmodules/LICENSE`](../../../ext/skmodules/LICENSE) | Skia text-layout module support |
| Unity PluginAPI headers | Unity Companion License ([`ext/PluginAPI/LICENSE.md`](../../../ext/PluginAPI/LICENSE.md)) | Native Unity plugin interface / iOS binding headers |
| Markdig (`Markdig.dll`) | BSD-2-Clause | Optional `Milestro.RichText.Markdown` module (includes `license.txt`) |
| `spdlog`, `nlohmann/json` | MIT | Native logging / JSON utilities (source builds & tools) |
| `CLI11`, `googletest` | BSD-3-Clause | CLI & C++ test targets (source builds only) |
| Test fonts (`tests/data/font/`) | SIL Open Font License 1.1 (see [`LiberationSans-Bold.LICENSE.txt`](../../../tests/data/font/LiberationSans-Bold.LICENSE.txt)) | Repository tests only; not shipped in the Unity plugin package |

## Distribution note

When shipping an application built with Milestro, preserve the applicable
copyright notices and license texts for Milestro and the third-party components
included in your distribution. Currently, `Milestro.RichText.Markdown` bundles
Markdig's `license.txt`, while native plugins statically link Skia and its
configured dependencies; verify that your release archive includes all required
third-party license texts for the components you distribute.
