# Fonts and fallback

[English](fonts.md) | [简体中文](../../zh/guides/fonts.md)

Milestro registers raw font files at runtime through `FontRegistry` (by
importing a `.bytes` copy as a `TextAsset`) and takes an ordered list of
**internal font family names** in `fontFamilies`, so you do not drag a Unity
`Font` or `TMP_FontAsset` onto components. If the first font lacks a
character, Milestro tries the remaining families in order and then OS system
fallback.

- **System fallback vs. bundled fonts:** System fallback is convenient for
  quick trials, but preinstalled fonts differ across Windows, macOS, Android,
  and iOS. Ship and register your own font files whenever you need consistent
  cross-platform appearance or guaranteed coverage for CJK, rare characters, or
  color emoji.
- **Runtime atlas and update cost:** Milestro removes the need to maintain
  static or dynamic `TMP_FontAsset` assets, but it still rasterizes
  paragraphs into shared `RenderTexture` atlases by default, which carries
  VRAM and update cost (see
  [Rendering & performance evaluation](../reference/rendering.md)).

## End-to-end setup: register once at startup, pick families per text box

Splitting font setup into two steps keeps projects clean: **register font files
once at startup**, then reference their internal family names on any
`TextBlock` or `TextLabel` across scenes (works identically on desktop and
mobile):

### Step 1: Import and register once at startup

This example uses the open-source font
[LXGW WenKai](https://github.com/lxgw/LxgwWenKai/releases) (substitute any
`.ttf`, `.otf`, `.ttc`, or `.woff2` file your project owns; the prebuilt plugin
archive does not bundle third-party fonts):

1. **Import as a `.bytes` copy:** Place the font under `Assets/Fonts/` with a
   `.bytes` suffix (for example `Assets/Fonts/LXGWWenKai-Regular.ttf.bytes`) so
   Unity imports it as a `TextAsset`.
2. **Attach a startup bootstrap script (once per app):** Create
   `FontBootstrap.cs`, attach it to an active GameObject in your startup scene,
   and assign your `.bytes` `TextAsset` files to **Project Fonts**. Fonts
   remain registered across scene loads:

```csharp
using Milestro.Skia;
using UnityEngine;

public sealed class FontBootstrap : MonoBehaviour
{
    [SerializeField] private TextAsset[] projectFonts;

    private void Awake()
    {
        if (projectFonts == null)
        {
            return;
        }

        foreach (var fontAsset in projectFonts)
        {
            if (fontAsset != null)
            {
                // Repeated calls with the same registration key are deduplicated;
                // different aliases for identical bytes register separately.
                FontRegistry.RegisterFont(fontAsset);
            }
        }

        // Check the Console on first run for exact internal family names (e.g., "LXGW WenKai")
        Debug.Log("Registered font families: " +
            string.Join(", ", FontRegistry.GetRegisteredFontFamilyNames()));
    }
}
```

### Step 2: Select families on each text component

Follow these steps in order so Inspector edits are not lost when Play Mode ends:

1. **Enter Play Mode to copy the real family name:** Read the exact internal
   name from the Console (`Registered font families: LXGW WenKai`) or
   **Milestro → Font Registry → List Registered Font Families**.
2. **Exit Play Mode first:** Return to Edit Mode before changing Inspector
   fields (Inspector edits made during Play Mode are discarded when Play stops).
3. **Fill in Font Families:** On `TextBlockRenderTextureProducer`,
   add family names in priority order under **Text Style → Font Families** —
   **enter plain names without quotes in Inspector fields** (for example
   `LXGW WenKai` as item 1 and `sans-serif` as item 2).
4. **Save the scene or apply Prefab overrides** (`Ctrl/Cmd + S` or
   **Overrides → Apply All**).
5. **Enter Play Mode again to verify:** Registration inside `Awake()`/`Start()`
   runs in Play Mode and built Players only, so Edit Mode previews use system
   fallback fonts; the registration runs once you enter Play Mode.
   `Font Families` falls back in order: a missing glyph moves on to later
   entries or system fonts.

- **From C# for `TextBlock`** (C# string arrays require quotes):

```csharp
using Milestro.Components;
using UnityEngine;

var producer = textBlock.GetComponent<TextBlockRenderTextureProducer>();
producer.textStyle.fontFamilies = new[] { "LXGW WenKai", "sans-serif" };
textBlock.Text = "Custom font active.";
```

- **For `TextLabel`:** Single-line `TextLabel` uses
  `TextLabelRenderTextureProducer.fontFamily` (see [TextLabel](text-label.md)).

### Verifying cold startup and confirming custom font hits

- **Leftover Editor state across Play runs:** In the Unity Editor, the native
  plugin stays loaded between Play Mode sessions, so fonts registered during an
  earlier run can remain in the singleton. Verify cold-start registration in a
  **standalone Player build** or on the **first Play run after restarting the
  Editor**.
- **Confirming custom fonts are used instead of system fallback:**
  `FontRegistry` does not currently expose a per-glyph query reporting whether a
  character came from a registered font or system fallback. Verify with three
  checks: (1) confirm the target family name appears in
  `FontRegistry.GetRegisteredFontFamilyNames()` (or **Milestro → Font Registry →
  List Registered Font Families**); (2) confirm the spelling (including spaces
  and case) in `fontFamilies` matches that exact string and sits ahead of
  generic keywords like `sans-serif`/`system-ui` (file name ≠ internal family
  name — `LXGWWenKai-Regular.ttf.bytes` registers as `"LXGW WenKai"`); (3) if
  glyphs still look identical to OS defaults, re-check the family name,
  fallback order, and whether Play Mode has run your bootstrap script.

## Registration timing, scope, and lifecycle

- **Process-wide global singleton:** Native C++ `FontRegistry` is a
  process-wide singleton. Calling `RegisterFont*` once makes the font available
  to every `TextBlock`, `TextLabel`, `TextInput`, and world-space text
  component across the application.
- **Timing and scene changes:** Register your project fonts once during startup
  or bootstrap before rendering text. **You do not need to re-register fonts
  after changing scenes.** A successful registration immediately clears the
  native `FontCollection` caches so subsequent layouts pick up the new font.
- **Repeated registration and deduplication keys:** Calling
  `FontRegistry.RegisterFont` or `RegisterFontFromMemory` again with the same
  `alias` (or identical bytes when `alias` is omitted, keyed by byte hash) does
  not add a new font entry for that registration key; passing different aliases
  for the same bytes registers separate entries.

## Alternative registration methods (choose one based on your source)

If your font does not live in a Unity `TextAsset`, use one of these instead (do
not call all of them together):

- **From a file path** (desktop or a local file you already extracted):

  ```csharp
  FontRegistry.RegisterFontFromPath(fontPath);
  ```

- **From raw bytes in memory** (Android `StreamingAssets`, Addressables, or an
  encrypted AssetBundle; the bytes are copied so you can release your buffer
  immediately):

  ```csharp
  FontRegistry.RegisterFontFromMemory(fontBytes, "my-font"); // byte[] / ReadOnlySpan<byte>
  // Or pass a created NativeArray<byte>:
  // FontRegistry.RegisterFontFromMemory(nativeArray);
  ```

## Family keywords and fallback order

The built-in family keywords are `serif`, `sans-serif`, `monospace`, and
`system-ui` (the default). You can add or override custom keywords such as
`heading`, `body`, or `code` via
`MilestroConfiguration.Configuration.FontFamily`.

- Keywords expand when a paragraph is built; if the first font is missing a
  character, Milestro tries the next font in the list and then system fallback.
- Quoted family names in rich text (for example
  `face="&quot;My Font&quot;, sans-serif"`) match literal family names.

<a id="common-font-mistakes"></a>
## Common font mistakes

| Symptom | Likely cause | What to check |
| --- | --- | --- |
| Custom font does not appear in Edit Mode | Registration only runs in `Start()` during Play Mode | Enter Play Mode to verify; register early in your app bootstrap for runtime startup |
| Registered font has no effect | Passed the file name instead of the font's internal family name | Call `FontRegistry.GetRegisteredFontFamilyNames()` or use **Milestro → Font Registry → List Registered Font Families** to read the exact registered name |
| Missing CJK, accented Pinyin, Japanese, or emoji glyphs appear as boxes | None of the listed families include those glyphs and no system fallback provides them | Register a fallback font covering those scripts and append its family name to `fontFamilies` |
| Mobile build cannot read the font file | Used a desktop file path or tried to read directly from a compressed Android package | Import the font as a `.bytes` `TextAsset` or load its bytes and call `FontRegistry.RegisterFontFromMemory` |

Continue with: [Text and basic styling](text.md) · [Rich text and parsers](rich-text.md) · [Troubleshooting](../getting-started/troubleshoot.md).
