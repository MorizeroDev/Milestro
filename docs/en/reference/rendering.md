# Rendering, batching, and backends

[English](rendering.md) | [简体中文](../../zh/reference/rendering.md)

By default, Milestro renders text into a `RenderTexture` and displays it in uGUI
or a world-space mesh. Some Canvas text can also use the glyph mesh option below.
This page covers rendering modes, batching, and their configuration.

## Experimental glyph meshes

Texture rendering remains the default. To try shared glyph meshes for Canvas
`TextBlock` and string-based `TextLabel`, set this before creating text:

```csharp
Milestro.Configuration.MilestroConfiguration.Configuration.RenderSurface
    .EnableTextGlyphMesh = true;
```

The current path requires Gamma color space and white source text. You can
color that output with a Graphic RGB tint, but setting a nonwhite source text
color uses texture rendering instead.

### When does it use textures instead?

When the option is off, or when using world-space text, `TextInput`, or
`TextLabel`'s UTF-8 update path, Milestro keeps texture rendering.

When the option is enabled on a supported component, fallback applies to the
whole component — even if only one text run needs an unsupported feature, the
entire component falls back to texture rendering:

- Linear color space, nonwhite source text, or a color font such as color emoji.
- Vertical text, inline placeholders, backgrounds, shadows, underline, or
  strikethrough.
- A vertex gradient or custom presentation material.
- Graphic alpha, CanvasRenderer alpha, or inherited CanvasGroup alpha is below
  one.
- An ancestor `RectMask2D` masks the text and has nonzero softness.
- `TextLabel` has Raycast Target enabled, or has a `Mask` or `RectMask2D` on
  its own object.
- The output exceeds the glyph limit, cannot fit one glyph atlas page, or the
  device lacks the required shader or Alpha8 support.

A hard-edged ancestor `RectMask2D` works with glyph meshes. Source text opacity
and Graphic opacity are different: white source text can have alpha, while
fading the whole Graphic or CanvasGroup selects texture rendering.

An output must fit one page. By default, the atlas allows two 2048 × 2048 pages
and up to 2048 glyphs per component. Capacity limits also select texture rendering.
See [configuration](configuration.md#render-surface) for the settings. Keep this
option experimental and check appearance and performance on your target platform.
Implementation details are in the [developer documentation](../development/text-pipeline.md).

### Does fallback create a separate texture?

Compatible components continue to share the render-texture atlas whenever
`EnableAtlas` is enabled and allocation succeeds; they use separate textures
only when that atlas is disabled, the requested region is too large, or atlas
allocation is rejected. After falling back from glyph meshes to textures,
multiple labels still share one atlas texture and Canvas.

## Draw call batching

`TextBlock`, `TextInput`, and ordinary TextLabel render targets share render-texture
atlas pages by default. Their public output is a texture plus a UV rectangle;
custom presenters must use both rather than sampling the whole texture.
Explicit `UnityAutoRenderTextureSurface` / `UnitySkiaRenderTextureSurface`
instances and TextLabel's zero-allocation submission path remain standalone.

Configure the atlas before creating text:

```csharp
var surfaces = Milestro.Configuration.MilestroConfiguration.Configuration.RenderSurface;
surfaces.EnableAtlas = true;
surfaces.AtlasPageSize = 2048;
```

Each RGBA page costs approximately `AtlasPageSize * AtlasPageSize * 4` bytes
(16 MiB at the default size, 4 MiB at 1024). Smaller pages reduce the minimum
allocation for sparse interfaces; larger pages fit more labels into a shared
texture. Padding and fragmentation consume additional space.

Oversized regions, invalid page sizes, or rejected allocations fall back to
standalone textures under the existing raster policy. Set `EnableAtlas = false`
to disable sharing.

Compatible uGUI graphics can batch because they sample the same texture. The
atlas also combines page updates and skips unchanged regions to reduce
submission overhead; the final draw-call count depends on Canvas boundaries,
materials, masks, clipping, and transparent ordering. World-space mesh
presenters are not GPU-instanced.

When many standalone textures update in one frame, some updates can take later
frames to complete.

<a id="backends"></a>
## Render texture backends and prebuilt plugin paths

`UnityAutoRenderTextureSurface` selects a backend from Unity's active graphics
device: Metal, Direct3D 12, Direct3D 11, Vulkan, OpenGLES3, or OpenGLCore. It
does not change Unity's graphics API and does not fall back from Vulkan to GLES
when a native backend is unavailable.

Native plugin paths and configured render backends inside `milestro-unity-plugins.tar.gz`:

| Platform | Architecture | Native plugin path inside package | Configured render backends |
| --- | --- | --- | --- |
| Windows | x86-64 | `Milestro/Plugins/Win64/libMilestro.dll` | Direct3D 12 / Direct3D 11 and Vulkan, following Unity's graphics device (desktop OpenGL is an experimental build option) |
| Linux | x86-64 | `Milestro/Plugins/Linux/x86_64/libMilestro.so` | Experimental desktop OpenGL / Vulkan (built on Ubuntu 24.04) |
| macOS | arm64 (Apple Silicon) | `Milestro/Plugins/MacOS/Aarch64/libMilestro.dylib` | Metal |
| Android | arm64-v8a | `Milestro/Plugins/Android/arm64-v8a/libMilestro.so` | OpenGL ES 3; Vulkan requires Android API 24+ |
| iOS | arm64 | `Milestro/Plugins/iOS/Milestro.framework` + `FrameworkBinding.cpp` | Metal (exported Xcode project must include both files) |

### Direct3D 11

The Direct3D 11 backend rasterizes text on the CPU, then uploads the full texture
to the GPU.

### Vulkan

Vulkan has two per-target implementations:

- `UnitySkiaVulkanBackend.Direct` (default): Skia Vulkan draws directly into the
  Unity target.
- `UnitySkiaVulkanBackend.StagingCopy`: Skia rasterizes on the CPU, then copies
  and uploads the full texture to the GPU.

Set `RenderSurface.VulkanBackend` before creating component render surfaces, or
set `VulkanBackend` on an explicit `UnitySkiaRenderTextureDescriptor`. The
selection is fixed for each target's lifetime; changing the configuration is not
a live switch for existing surfaces.

Android Vulkan requires API 24 or newer. The Windows package includes Vulkan
alongside Direct3D and does not need a Vulkan loader unless Unity runs on
Vulkan. Desktop Vulkan on other platforms and desktop OpenGL are experimental
build options; see the [build guide](../development/build.md).

## Compatibility checks

- MSAA render textures are not supported.
- The GLES backend rejects BGRA32; use Auto/RGBA32.
- Update managed code and the native plugin together from the same revision.
  See the [build guide](../development/build.md) for source builds.

## Surface budgets

`RenderSurface` configuration controls raster scale, texture edge limits, and
per-surface/global byte budgets. The defaults are listed in
[Runtime configuration](configuration.md#render-surface). The producer keeps
standalone surfaces within those budgets and uses the shared atlas budget rather
than a second texture pool.

## Choosing a performance strategy

| Situation | Recommendation |
| --- | --- |
| Many UI labels sharing a material | Enable the render atlas |
| Static text | Leave it unchanged; atlas pages skip redundant submissions |
| Frequently changing single-line labels | Use `TextLabel` or `WorldSpaceTextLabel` |
| Many world-space labels | Combine `WorldSpaceTextBlock` with `WorldSpaceTextBatch` |
| Memory-constrained UI | Lower `AtlasPageSize` or disable the atlas |
| Custom rendering path | Use the low-level `UnitySkia*` surfaces and dispose them explicitly |

<a id="scaling-and-sdf"></a>
## RenderTexture vs. TMP SDF: scaling, Canvas Scaler, and world space

TMP typically samples SDF glyph atlases in the pixel shader, whereas Milestro
rasterizes formatted paragraphs into shared `RenderTexture` atlas pages by
default. Based on Milestro's screen-space metrics and surface policy, scaling
behaves in four concrete ways:

- **Magnification sharpness and `CanvasScaler`:** For Canvas `TextBlock` and
  `TextLabel`, `ScreenSpaceRasterMetrics` projects the `RectTransform`'s four
  world corners into screen pixels to measure pixel density (`desiredScale`),
  so **both `CanvasScaler` scale factors and ancestor `Transform` scales count
  toward `desiredScale`**. That scale is quantized in `ScaleQuantum` steps
  (default `0.25`) with a `ScaleHysteresis` deadband (default `0.05`), and
  clamped by `MaxScreenSpaceRasterScale` (default `2.0`) plus per-surface
  pixel/byte budgets (default 16M pixels / 64 MiB):
  - **Within the cap:** When raising `CanvasScaler` or UI scale changes the
    quantized scale, Milestro re-evaluates the surface and redraws when the
    actual raster resolution changes.
  - **Above the cap:** Once `MaxScreenSpaceRasterScale` or a surface budget
    clamps the scale, further magnification stretches the baked texture and
    edges may look softer (prefer increasing font size, or tune
    `MaxScreenSpaceRasterScale` against your VRAM budget in
    [Runtime configuration: Render surface](configuration.md#render-surface)).
- **When scale animations redraw:** Small scale changes inside the
  `ScaleHysteresis` band skip redraws. When the quantized scale changes,
  Milestro re-evaluates the required surface (reusing a matching atlas region
  when available) and redraws when the actual resolution changes; measure exact
  reallocation and upload counts on your target device.
- **World Space Canvas vs. `WorldSpaceTextBlock`:**
  - A `TextBlock` inside a **`World Space Canvas`** still uses screen-space
    corner projection (via the Canvas `worldCamera` or `Camera.main`), so
    camera distance changes that shift the quantized scale re-evaluate the
    surface and redraw when the actual resolution changes, up to
    `MaxScreenSpaceRasterScale`.
  - Standalone **`WorldSpaceTextBlock` / `WorldSpaceTextLabel`** (no Canvas)
    rasterize at fixed `textureSizePixels` and `pixelsPerUnit`, so clarity is
    determined directly by those two settings without distance-driven redraws.

<a id="evaluation-checklist"></a>
## Evaluating performance and budgets on your target device

Before deciding which screens to migrate, check the three expectations below
and measure on your target device; use the
[Windows x64 desktop baseline](#desktop-baseline) only as an order-of-magnitude
reference:

- **Scaling sharpness:** Canvas text re-evaluates quantized screen-space
  density up to `MaxScreenSpaceRasterScale` (default `2.0`) and surface budgets
  and redraws when actual resolution changes; magnification past that cap may
  look softer (see
  [RenderTexture vs. TMP SDF: scaling, Canvas Scaler, and world space](#scaling-and-sdf)
  above).
- **Update cost:** Static text skips redundant uploads, while every-frame text
  edits trigger re-layout and texture upload — test `TextLabel` for rapid
  single-line counters.
- **VRAM and package size:** Each shared RGBA atlas page uses roughly
  `AtlasPageSize² × 4` bytes (16 MiB at 2048, 4 MiB at 1024). When measuring
  build-size delta, track the **plugin's native binary + `icudtl.dat.bytes`**
  separately from **the font files your project ships**.

**Minimal on-device evaluation checklist (compare against existing TMP on the
same device, resolution, font, and font size):**

1. **Test three representative screens:** a static menu (cold start & steady
   batching), typewriter dialogue (`TextBlockTypewriter` or moderate updates),
   and a per-frame scoreboard/timer (`TextLabel` vs. `TextBlock`).
2. **Split two phases:** measure **cold startup** (ICU init, font registration,
   first rasterization) separately from **steady-state updates**.
3. **Inspect four metrics:**
   - **Unity Profiler:** main/render-thread frame time and managed GC
     allocations;
   - **Memory Profiler:** `RenderTexture` atlas pages and resident font memory;
   - **Frame Debugger:** actual draw-call batches and unexpected splits from
     Canvases, materials, masks, or transparency ordering;
   - **Build size delta:** package increase with and without your bundled fonts.

<a id="desktop-baseline"></a>
## Windows x64 desktop baseline (reference)

> The numbers below were measured on a single Windows x64 desktop development
> machine in a Standalone Development build, for order-of-magnitude comparison;
> profile Release, IL2CPP, mobile, and other graphics backends on your own
> target device. Full environment details are listed below.

### Environment and measurement method

- **Versions and backends:** Standalone Windows x86-64 Development build
  (`Mono2x`, `Linear` color space, `VSync = 0`), Unity `6000.3.27f2`,
  `com.unity.ugui 2.0.0`, Milestro `fa06a3a9` (Win64 `RelWithDebInfo`,
  `MILESTRO_ENABLE_CLI=OFF`, `MILESTRO_ENABLE_AVIF=OFF`); tested separately
  on `Direct3D 11` (CPU rasterization + full-texture `UpdateSubresource`
  upload) and `Direct3D 12` (Skia Ganesh direct GPU drawing), with all other
  backends unmeasured.
- **Font and atlas setup:** `LXGW WenKai Regular 1.530` (OFL 1.1). Milestro
  used default settings (`EnableAtlas = true`, `AtlasPageSize = 2048`,
  `EnableTextGlyphMesh = false`, quantized raster scale `1.0×`). TMP used a
  `1024×1024` `SDFAA` multi-atlas built from the same TTF
  (`samplingPointSize = 90`, `padding = 9`).
- **Sampling method:** Separate cold-start process per scene (isolating ICU and
  atlas initialization), 60 warmup frames followed by 300 sampled frames (30
  repetitions for single-frame peaks), with internal diagnostics disabled during
  timing and an extra 60-frame diagnostic pass counting rebuilds, layouts, and
  submissions. CPU, Batches, GC, and memory came from `ProfilerRecorder`; GPU
  frame times came from `FrameTimingManager`.
- **Metric definitions and empty-scene baseline:** **CPU frame times are
  whole-frame times** (including engine and Development watermark overhead),
  **GC Alloc values are net deltas above the empty-scene `64 B` median
  baseline**, and Canvas Batches / Draw Calls show net deltas above the empty
  scene. Empty-scene baseline:
  - `Direct3D 11`: whole-frame CPU `0.181 ms` (P95 `0.249 ms`), GPU P50
    `0.042 ms` (mean `0.154 ms`), Batches / Draw Calls `3`, median GC `64 B`.
  - `Direct3D 12`: whole-frame CPU `0.238 ms` (P95 `0.312 ms`), GPU `0.050 ms`,
    Batches / Draw Calls `2`, median GC `64 B`.

### Scenario 1: Static text and batching

1× dialogue box: `880×180`, `28px`, 74 chars / 3 lines; 100× static items:
10×10 grid, `172×48` each, `16px`, 1,481 chars total.

| Setup | Backend | First display / incl. cold start (ms) | Steady whole-frame CPU mean / P95 (ms) | Steady GPU mean / P50 (ms) | Atlas and VRAM | Net Batches / Draw Calls |
| --- | --- | --- | --- | --- | --- | --- |
| 1× `TextBlock` dialogue box | D3D11 | `82.95` (`124.67`) | `0.206 / 0.301` | `0.049 / 0.043` | 1× `2048×2048` RGBA page, `16.00 MiB` | `+1 / +1` |
| 1× `TextBlock` dialogue box | D3D12 | `154.88` (`195.61`) | `0.236 / 0.332` | `0.056 / 0.055` | 1× `2048×2048` RGBA page, `16.00 MiB` | `+1 / +1` |
| 100× static `TextBlock` | D3D11 | `106.28` (`147.06`) | `0.348 / 0.440` | `0.050 / 0.047` | 1× `2048×2048` RGBA page, `16.00 MiB` | `+1 / +1` |
| 100× static `TextBlock` | D3D12 | `119.31` (`159.78`) | `0.332 / 0.414` | `0.060 / 0.059` | 1× `2048×2048` RGBA page, `16.00 MiB` | `+1 / +1` |
| 100× static `TextLabel` | D3D11 | `67.84` (`110.24`) | `0.325 / 0.407` | `0.128 / 0.048` | 1× `2048×2048` RGBA page, `16.00 MiB` | `+1 / +1` |
| 100× static `TextLabel` | D3D12 | `79.38` (`120.99`) | `0.301 / 0.380` | `0.060 / 0.060` | 1× `2048×2048` RGBA page, `16.00 MiB` | `+1 / +1` |
| 100× static TMP (Dynamic SDF)\* | D3D11 | `151.05` (`165.28`) | `0.214 / 0.282` | `0.047 / 0.046` | 2× `1024×1024` Alpha8 pages, `2.00 MiB` GPU (`4.00 MiB` w/ CPU copy) | `+2 / +2` |
| 100× static TMP (Dynamic SDF)\* | D3D12 | `143.89` (`156.53`) | `0.252 / 0.503` | `0.082 / 0.082` | 2× `1024×1024` Alpha8 pages, `2.00 MiB` GPU (`4.00 MiB` w/ CPU copy) | `+2 / +2` |
| 100× static TMP (Static SDF)\* | D3D11 | `98.82` (`105.81`) | `0.237 / 0.386` | `0.140 / 0.047` | 2× `1024×1024` Alpha8 pages, `2.00 MiB` GPU (`4.00 MiB` w/ CPU copy) | `+2 / +2` |
| 100× static TMP (Static SDF)\* | D3D12 | `90.29` (`95.93`) | `0.230 / 0.282` | `0.085 / 0.084` | 2× `1024×1024` Alpha8 pages, `2.00 MiB` GPU (`4.00 MiB` w/ CPU copy) | `+2 / +2` |

- **First-display column parentheses:** The outer value is first-display time;
  the value in parentheses includes cold-start initialization (ICU + font
  registration for Milestro; font asset loading for TMP).
- **\*Static TMP truncation caveat:** The 100 static items total `1,481` input
  characters; inside the `172×48` cells, both Dynamic and Static TMP truncated
  20 characters (`1,461 / 1,481` rendered). Dynamic SDF started from an empty
  atlas and populated 100 unique glyphs across 2 pages; Static SDF prebaked 207
  glyphs across 2 pages, giving `+2` Canvas batches in both cases.
- All 100 Milestro items batched into a single shared atlas page (`+1` batch),
  with ~`41 ms` for initial ICU + font registration and zero rebuilds or uploads
  at steady state. On D3D11, `100× TextLabel` and `TMP Static` GPU means reflect
  a single outlier frame each (`1.80 ms` and `2.65 ms`; medians `0.048 ms` and
  `0.047 ms`).

### Scenario 2: Multiline typewriter dialogue (`TextBlockTypewriter`)

1× dialogue box: `960×220`, `28px`, 83 grapheme clusters with 3 `<ruby>` runs,
`30 chars/s`, `fadeGraphemes = 2` (punctuation pauses disabled so all 300 frames
actively reveal; single-frame peaks ③a and ③b repeated 30×).

| Phase | D3D11 whole-frame CPU mean / P95 (ms) | D3D12 whole-frame CPU mean / P95 (ms) | Paragraph re-layout | Texture update (D3D11 vs. D3D12) | Net GC / frame (D3D11 / D3D12) |
| --- | --- | --- | --- | --- | --- |
| ① Fully revealed (steady) | `0.211 / 0.305` | `0.240 / 0.343` | No (`0`) | None (`0 / frame`) | `0 B` / `0 B` |
| ② Actively revealing (sustained) | `1.083 / 1.633` | `0.534 / 0.704` | No (`0`) | `1 / frame` (D3D11 full `2048×2048` upload; D3D12 direct GPU draw) | `3,576 B` / `3,472 B` |
| ③a `SkipToEnd()` (single-frame peak) | `1.009 / 1.539` | `0.492 / 0.563` | No (`0`) | Single 1-frame submit (D3D11 full-page upload; D3D12 direct GPU draw) | `3,576 B` / `3,472 B` |
| ③b Next line `content` + `Play()` (single-frame peak) | `1.168 / 2.224` | `0.675 / 1.017` | Yes (build `1` / layout `1`) | Single 1-frame submit (includes XML rich-text parse) | `36,909 B` / `36,909 B` (~`36 KiB`) |

### Scenario 3: Per-frame updating timer

Format `MM:SS.ff` (8 chars, `240×64`, `36px`), updated every frame using
preallocated `string[]` (string paths) or `byte[8]` (UTF-8 path) to avoid
formatting allocations.

| Component and update path | D3D11 whole-frame CPU mean / P95 (ms) | D3D12 whole-frame CPU mean / P95 (ms) | Surface allocation and per-frame update | Net GC / frame (D3D11 / D3D12) |
| --- | --- | --- | --- | --- |
| `TMP_Text` (Dynamic SDF, `SetCharArray` / preallocated `string`) | `0.213 / 0.284` (`string` `0.216 / 0.276`) | `0.246 / 0.304` (`string` `0.247 / 0.330`) | `0 / 0 px` (vertex mesh update only once warmed) | `0 B` / `0 B` |
| `TextLabel` UTF-8 (`SetTextUtf8NoAlloc`) | `0.234 / 0.314` | `0.511 / 0.706` | `1 / frame`, **standalone `240×64` texture** (~`60 KiB`; D3D11 uploads standalone texture, D3D12 direct GPU draw) | `320 B` / `216 B` |
| `TextLabel` string (`Text`) | `1.012 / 1.437` | `0.490 / 0.722` | `1 / frame`, **shared `2048×2048` atlas page** (D3D11 uploads full `16 MiB` page; D3D12 direct GPU draw of `240×64` region) | `2,104 B` / `2,000 B` |
| `TextBlock` string (`content`) | `1.062 / 1.329` | `0.559 / 0.759` | `1 / frame`, shared `2048×2048` atlas page, plus `1` paragraph build and `2` layouts per frame | `6,348 B` / `6,244 B` |

- **Attribution caveat:** `TextLabel`'s `SetTextUtf8NoAlloc` (with
  `PrepareTextUtf8NoAlloc`) and its regular `Text` string property **also change
  surface allocation** (a standalone `240×64` texture vs. a shared `2048×2048`
  atlas page). On D3D11, the gap between `0.234 ms` and `1.012 ms` is driven
  primarily by uploading a `60 KiB` standalone texture instead of an entire
  `16 MiB` atlas page — **do not attribute the difference solely to UTF-8
  encoding** (under D3D12 direct GPU drawing, both paths are close at
  `0.511 ms` vs. `0.490 ms`). TMP Static SDF matched Dynamic SDF closely
  (D3D11 `0.217 / 0.280 ms`, D3D12 `0.269 / 0.380 ms`, `0 B` net GC).

### Scenario 4: Long text and scrolling list

Both use a `960×600` viewport with Elastic enabled, scrolled continuously for
300 frames.

| Scenario | D3D11 scroll whole-frame CPU mean / P95 (ms) | D3D12 scroll whole-frame CPU mean / P95 (ms) | RenderSurface VRAM and memory peak (D3D11 / D3D12) | Update scope and net GC / frame |
| --- | --- | --- | --- | --- |
| Single long `TextBlock` (4,798 chars / 50 paragraphs, `22px`, content height `5,174 px`) | `1.233 / 1.886` | `0.564 / 0.838` | `16.00 MiB` (1× `2048×2048` page; Unity peak `80.72` / `81.32 MiB`, Total Used `164.00` / `229.45 MiB`) | 0 re-layouts; redraws the `960×600` viewport and submits the atlas page each frame (D3D11 full-page upload, D3D12 direct GPU); `3,472 B` net GC |
| 50-item `TextBlock` scroll list (2,250 chars total, `920×84` each, `20px`, content height `4,616 px`, `MilestroScrollRect` + `RectMask2D`) | `0.333 / 0.411` | `0.326 / 0.456` | `32.00 MiB` (2× `2048×2048` pages; Unity peak `80.91` / `81.47 MiB`, Total Used `181.01` / `230.41 MiB`) | 0 re-layouts, 0 redraws, 0 texture uploads (moves `content` under `RectMask2D`); `0 B` net GC |

### Practical takeaways from the desktop baseline

- **Static UI batches well, with higher atlas VRAM:** 100 static `TextBlock` or
  `TextLabel` items collapse into one shared atlas page (`+1` batch, zero steady
  uploads), while a default `2048×2048` RGBA atlas page uses `16 MiB` of VRAM
  vs. `2 MiB` for TMP's Alpha8 atlases (`4 MiB` including the CPU copy) — lower
  `AtlasPageSize` on memory-constrained screens.
- **Typewriter playback does not re-layout:** Continuous `TextBlockTypewriter`
  reveal and `SkipToEnd()` skip paragraph rebuilds. During sustained character
  reveal, the surface still redraws each frame, with a whole-frame CPU mean of
  ~`0.53 ms` on D3D12 and ~`1.08 ms` on D3D11 (full-page upload), and net
  whole-frame managed GC allocations above the empty-scene baseline of
  `3,576 B`/frame (D3D11) or `3,472 B`/frame (D3D12); switching to a new
  rich-text line produces a ~`36 KiB` single-frame net GC peak.
- **Avoid `TextBlock` for per-frame counters:** Keep plain numeric counters on
  TMP when possible; if you use Milestro on a full-page upload backend such as
  D3D11, prefer `TextLabel`'s standalone `SetTextUtf8NoAlloc` path over the
  atlas-backed `Text` property.
- **Prefer multi-item lists for smooth scrolling:** Splitting scrollable feeds
  into separate `TextBlock` items under `MilestroScrollRect` + `RectMask2D`
  achieves **zero redraws, zero uploads, and `0 B` net GC** during scroll (at
  the cost of 2 atlas pages / `32 MiB` for 50 items), whereas one long
  `TextBlock` stays in 1 page (`16 MiB`) but redraws the viewport each frame.
