# Milestro Documentation Preview Captures (Unity)

Unity 6 batchmode capture script and helper runner that produce real Unity Game-view screenshots for Milestro's documentation.

This directory sits outside `apps/unity-plugins/` and `apps/unity-demo/` (no Unity `.meta` files), so it is excluded from both the Unity plugin package (`build.gradle.kts`) and the standalone Demo archive (`scripts/package_unity_demo.py`).

## Files

- `Editor/MilestroDocsPreviewUnityCapture.cs` — Unity Editor batchmode capture entry point (`MilestroDocsPreviewUnityCapture.Run`). Builds clean `Screen Space - Camera` canvases on a real graphics device, renders both Dynamic TextMesh Pro and Milestro `TextBlock`, and strips all PNG chunks other than `IHDR`, `IDAT`, and `IEND`.
- `capture_unity_previews.py` — Python 3 helper (standard library only) that stages the editor script and a temporary `.ttf` copy of the repository's bundled OFL font into a Unity 6 project, imports `TMP Essential Resources` temporarily if not already present, runs Unity batchmode, verifies the output PNG chunks and dimensions, and cleans up all staged temporary files afterwards.

## Prerequisites

- **Unity 6** Editor with a real graphics device (do **not** pass `-nographics`; `MilestroDocsPreviewUnityCapture.Run` aborts if `SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null`).
- **A complete Milestro Unity 6 project** (such as the prebuilt standalone Demo package or a project staged per `docs/en/development/build.md`) containing:
  - the host native `libMilestro` library matching the C# bindings,
  - `icudtl.dat.bytes`,
  - `Markdig.dll` (when using the Markdown module), and
  - `com.unity.ugui` (`2.0.0` in Unity 6, which bundles TextMesh Pro).
- **Python 3** (standard library only) when using `capture_unity_previews.py`.

## Run

```bash
# Capture all 4 Unity Game-view PNGs into a staging directory
python3 apps/docs-preview-unity/capture_unity_previews.py \
  --unity <path-to-unity-editor> \
  --project <path-to-milestro-unity-project> \
  --out build/docs-preview-unity-out

# Capture only one group (all | compare | first-text)
python3 apps/docs-preview-unity/capture_unity_previews.py \
  --unity <path-to-unity-editor> \
  --project <path-to-milestro-unity-project> \
  --only compare \
  --out build/docs-preview-unity-out
```

You can also set `UNITY_EDITOR_PATH` instead of passing `--unity`. Inspect the rendered PNGs and `capture-metadata.txt` in `<output-dir>` before copying updated images into `docs/assets/`.

## Generated Assets & Fairness Settings

All captures use **only** the repository's bundled OFL 1.1 test font `tests/data/font/霞鹜文楷-Regular.ttf.bytes` (`LXGW WenKai` v1.530) on both sides:

- **TMP side:** stages a byte-identical temporary `.ttf` copy inside `Assets/__MilestroDocsPreviewCapture/` and creates a Dynamic `TMP_FontAsset` (`Atlas Population Mode = Dynamic`, `Multi Atlas Textures = true`, `1024 × 1024`, `90 pt`, `9 px` padding, `GlyphRenderMode.SDFAA`, `getFontFeatures = true`, using Unity's default `TMP Settings` and `linebreakingRules`).
- **Milestro side:** registers `tests/data/font/霞鹜文楷-Regular.ttf.bytes` directly via `FontRegistry.RegisterFontFromPath` and selects `fontFamilies = new[] { "LXGW WenKai" }`.

| `--only` target | Output files | Resolution | Notes |
| --- | --- | --- | --- |
| `compare` | `compare-tmp-vs-milestro.png`, `compare-tmp-vs-milestro-zh.png` | `1200 × 620` | Side-by-side TextMesh Pro (Dynamic) vs Milestro `TextBlock` in equal `520 px` columns (`60 + 520 + 40 + 520 + 60`). Rows 1–2 compare plain text (`richText = false` / `richTextParserId = ""`); Row 3 explicitly separates the plain-text baseline from Milestro Rich Text (`<ruby style="ruby-align: center">` + per-span `'frac' 1`). |
| `first-text` | `preview-unity-game-first-text.png`, `preview-unity-game-first-text-zh.png` | `1000 × 380` | Centered `920 × 300` panel containing `Hello Text` (`800 × 200`) running the horizontal styling and punctuation example from `docs/{en,zh}/getting-started/first-text.md` (`Milestro Rich Text` parser). |

These 4 PNGs are intentionally excluded from the standalone C# native preview generator (`apps/docs-preview-csharp/`). Every output PNG is stripped to contain strictly `IHDR`, `IDAT`, and `IEND` chunks (zero metadata chunks).
