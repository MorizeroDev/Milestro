# Milestro Documentation Preview Generator (C# / .NET 8)

Standalone `.NET 8` console tool that renders Milestro's native Skia + ICU documentation previews using the repository's own C# `XmlRichTextParser`, `TextBlockBlockStack`, and `TextBlockVerticalBlockLayout` (`apps/unity-plugins/Milestro/`) together with the native `libMilestro` library.

This tool sits outside `apps/unity-plugins/` and `apps/unity-demo/` (no Unity `.meta` files) and does not modify `CMakeLists.txt`, CI, or Unity plugin/Demo packaging.

## Dependencies

- **PNG & animation frame rendering (`MilestroDocsPreview`):**
  - `.NET 8` SDK (`dotnet`)
  - A built native `libMilestro` shared library (`libMilestro.so` / `libMilestro.dylib` / `libMilestro.dll`, passed via `--lib` or `MILESTRO_NATIVE_LIB`, or auto-detected under `build/` / `apps/unity-plugins/Milestro/Plugins/`)
  - Local `ParaPartyUtil` checkout containing `Colors/Colors`, `UnityNative/UnityNative`, and `UnityPolyfill/UnityPolyfill` (passed via `-p:ParaPartyUtilDir=<path>` or `PARAPARTY_UTIL_DIR`)
  - Repository-local `ext/icu-cmake/common/icudtl.dat` and `tests/data/font/` (auto-detected by walking up from the working directory, or overridden with `--repo-root` / `--icu` / `--fonts`)
- **Animated WebP assembly (`assemble_webp.py`):** Python 3 script using the **standard library only**; assembling Animated WebPs additionally requires `ffmpeg` with the `libwebp_anim` WebP encoder on `PATH`. The FFmpeg check runs only inside `assemble_webp.py`, so PNG-only runs do not require FFmpeg.

## Run

```bash
# 1. Render all native previews into a staging directory (default: build/docs-preview-out)
dotnet run --project apps/docs-preview-csharp \
  -p:ParaPartyUtilDir=/path/to/ParaPartyUtil -- \
  --lib /path/to/libMilestro.so \
  --out build/docs-preview-out

# Render a single group (chat | hero | opentype | ruby | horizontal | vertical | all)
dotnet run --project apps/docs-preview-csharp \
  -p:ParaPartyUtilDir=/path/to/ParaPartyUtil -- \
  --lib /path/to/libMilestro.so \
  --only chat \
  --out build/docs-preview-out

# Render any standalone Milestro XML showcase file directly
dotnet run --project apps/docs-preview-csharp \
  -p:ParaPartyUtilDir=/path/to/ParaPartyUtil -- \
  --lib /path/to/libMilestro.so \
  --only xml --xml docs/examples/horizontal-example.xml \
  --mode horizontal --locale en-US --width 1080 \
  --out-file build/docs-preview-out/custom-horizontal.png

# 2. (Optional) Assemble the 4 transparent Animated WebP README headers
python3 apps/docs-preview-csharp/assemble_webp.py \
  --frames-root build/docs-preview-out/hero-frames \
  --out build/docs-preview-out
```

Inspect generated images in `build/docs-preview-out/` before copying updated assets into `docs/assets/`. The generator creates output directories without recursively deleting pre-existing files.

> **WebP check:** `assemble_webp.py` automatically patches the RIFF `ANIM` background color to `0x00000000` (transparent) and clamps the trailing `ANMF` frame duration, printing the verified frame count plus first-frame and last-frame durations for each output.

## Generated Assets & Repository Fonts

All native renders use **only** the OFL 1.1 test fonts already committed in `tests/data/font/` (no extra fonts are downloaded or committed):

- `tests/data/font/SourceHanSans-VF.otf.woff2.bytes` (Source Han Sans VF)
- `tests/data/font/霞鹜文楷-Regular.ttf.bytes` (LXGW WenKai)
- `tests/data/font/LiberationSans-Bold.ttf.bytes` (Liberation Sans, covering Latin + Hebrew RTL)
- `tests/data/font/NotoColorEmoji.ttf.bytes` (Noto Color Emoji)
- `tests/data/font/FiraCode-VF.ttf.bytes` (Fira Code)

| `--only` target | Output files | Notes |
| --- | --- | --- |
| `chat` | `preview-chat-scene-{en,zh}-{light,dark}.png` | Transparent-background light/dark Unity Demo–styled multilingual chat scenes with hairline callouts for per-span glow, Pinyin Ruby, Furigana + wavy underline, and Hebrew RTL/BiDi (localized EN/ZH topbar title, callouts, and `Send` / `发送` button) |
| `hero` | `hero-frames/{zh,en}-{light,dark}/` → `hero-typewriter-{zh,en}-{light,dark}.webp` | Transparent RGBA README headers assembled via `assemble_webp.py` (both single-line continuous reveals with no vertical float: Chinese fixes `「Milestro` and enables `chws=1` without pause as `，` follows `」`; English fixes `Milestro — ` and softly reveals the tagline in a matching cadence loop) |
| `opentype` | `preview-opentype-diff.png`, `preview-opentype-diff-zh.png` | `chws` and `frac` before/after comparison cards |
| `ruby` | `preview-ruby.png`, `preview-ruby-zh.png` | Single-, dual-side, and styled Ruby specimens |
| `horizontal` | `preview-horizontal.png`, `preview-horizontal-zh.png` | Horizontal rich text showcase via `XmlRichTextParser` |
| `vertical` | `preview-vertical-rl-ja.png`, `preview-vertical-rl-zh-hant.png` | Vertical-RL showcase via `XmlRichTextParser` + `TextBlockVerticalBlockLayout` |

All PNGs are written with strictly `IHDR`, `IDAT`, and `IEND` chunks (zero metadata chunks).

## Unity Runtime Captures (Do Not Overwrite)

The following 4 screenshots in `docs/assets/` are real Unity 6 Game-view captures and are **never generated or overwritten** by `MilestroDocsPreview` (including `--only xml --out-file`, which refuses these 4 reserved filenames with exit code `2`; see `apps/docs-preview-unity/README.md`):

- `docs/assets/compare-tmp-vs-milestro.png`
- `docs/assets/compare-tmp-vs-milestro-zh.png`
- `docs/assets/preview-unity-game-first-text.png`
- `docs/assets/preview-unity-game-first-text-zh.png`

## Literary Text Provenance

### `preview-chat-scene-{en,zh}-{light,dark}.png`

- **Source work:** William Shakespeare, *Romeo and Juliet*, Act II, Scene II (1597 Q1 / 1623 First Folio, public domain).
- **English line:** Uses the public-domain original text directly (no modern copyrighted edition notes or modernizations).
- **Chinese, Japanese, Hebrew, and Korean lines:** Newly translated directly from the public-domain English text for this project (no modern copyrighted translations are copied or adapted).

### `preview-vertical-rl-ja.png`

- **Source work:** Kenji Miyazawa (宮沢賢治, 1896–1933), *Night on the Galactic Railroad* (*銀河鉄道の夜*, Chapter 9, public domain; Aozora Bunko shinjitai/shin-kanazukai text).

### `preview-vertical-rl-zh-hant.png`

- **Source work:** Zhang Dai (張岱, 1597–c. 1689), *Dream Reminiscences of Tao-an* (*陶庵夢憶*, Vol. 3, *湖心亭看雪*, Ming Dynasty, public domain).

### Maintenance rule

If any literary excerpt is replaced or edited, update this section, the header comment in the corresponding renderer (`ChatSceneRenderer.cs` or `ShowcaseRenderer.cs`), and the commit message; any non-public-domain text must pass copyright review before entering the repository.
