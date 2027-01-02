# Troubleshoot a missing or blank result

[English](troubleshoot.md) | [简体中文](../../zh/getting-started/troubleshoot.md)

Find the symptom you see first, run the numbered checks in order, and only then
adjust layout or styling.

<a id="nothing-renders"></a>
## Nothing renders on screen

**Common cause:** The component is inactive, the box has zero size, the content
is empty, white text is sitting on a light background, or the native plugin
failed to load.

**Check in order:**

1. Confirm the GameObject has an active **Milestro → Text Block** component
   under an enabled Canvas.
2. Confirm `RectTransform` **Width** and **Height** are non-zero and not
   clipped by a parent `Mask` or `RectMask2D`.
3. Confirm the **Content** field on `TextBlockRenderTextureProducer` is not
   empty (`producer.content` in C#):

   ```csharp
   var producer = textBlock.GetComponent<TextBlockRenderTextureProducer>();
   Debug.Log(producer != null ? producer.content : "No producer");
   ```

4. Check contrast: the default text color is white. On a light background,
   change **Text Style → Text Color** on `TextBlockRenderTextureProducer` to a
   dark color (`producer.textStyle.textColor = Color.black`).
5. Check the Unity Console for `DllNotFoundException` or ICU startup errors
   before tuning style settings.

**Still stuck:** Re-check the minimal setup in [Render your first text](first-text.md).

## Console reports a missing native library (`DllNotFoundException: libMilestro`)

**Common cause:** Managed C# scripts imported, but the native library for your
current platform or CPU architecture could not be loaded.

**Check in order:**

1. Verify `Milestro/Plugins/<platform>/<library>` exists under `Assets/`
   (usually `Assets/unity-plugins/Milestro/Plugins/`).
2. Compare your build target against
   [Supported platforms](install.md#platforms) and inspect the native plugin's
   Unity Inspector platform import settings.
3. Make sure managed C# sources and native binaries come from the same build
   revision; do not mix builds.
4. On iOS, verify `FrameworkBinding.cpp` and `Milestro.framework` are included
   in the exported Xcode project.

**Still stuck:** See [Install](install.md) or [Build from source](../development/build.md).

## Text fails to initialize or Console reports an ICU startup error

**Common cause:** The ICU data file is missing or its `Resources/` directory
was renamed.

**Check in order:**

1. Confirm `Resources/Milestro/icudtl.dat.bytes` exists under `Assets/`
   (default path `Assets/unity-plugins/Resources/Milestro/icudtl.dat.bytes`;
   `Resources` can sit at any depth under `Assets/`, but its folder name must
   stay `Resources`).
2. Confirm the `.bytes` extension is intact so Unity imports it as a
   `TextAsset` loaded under key `Milestro/icudtl.dat`.
3. If the file is missing, re-extract the prebuilt package (or generate ICU
   data per [Build from source](../development/build.md) when building from
   source).
4. Define `MILESTRO_NO_ICU_INIT` only if your own bootstrap initializes ICU
   (see [Runtime configuration](../reference/configuration.md)).

**Still stuck:** See [Install](install.md) and [Runtime configuration](../reference/configuration.md).

<a id="textinput-focus"></a>
## `TextInput` cannot receive focus or typing

**Common cause:** The scene is not using Unity's new Input System UI module, or
`com.unity.inputsystem` is older than `1.16.0`.

**Check in order:**

1. Confirm the scene has exactly one active `EventSystem`.
2. Confirm the `EventSystem` uses `InputSystemUIInputModule` (if it still uses
   legacy `StandaloneInputModule`, click **Replace with
   InputSystemUIInputModule** in the Inspector).
3. Confirm `com.unity.inputsystem` is `1.16.0` or later and **Player Settings →
   Active Input Handling** is **Input System Package (New)** or **Both**.
4. For deeper diagnostics, inspect `HybridInputRuntime.Diagnostics`
   (`SelectionStatus`, `ProviderId`, and `LastDiagnostic`).

**Still stuck:** See [Add your first input field](first-input.md) and [Hybrid input](../development/hybrid-input.md).

## Focus works, but IME candidate UI or focus switching behaves differently

**Common cause:** At focus handoff, the platform IME may still hold the
uncommitted composition; Milestro invalidates the old session and filters its
callbacks, while the candidate window's dismissal timing stays with the
platform.

**Check in order:**

1. Reproduce on the target device: move focus out of the field, wait briefly,
   and see whether the system candidate window closes on its own.
2. Type into another field and confirm the old composition is not committed
   into the new focus.
3. If you need strict cancellation (discard uncommitted text on focus loss),
   check the platform boundary in the known limitations below.

**Still stuck:** See [Known limitations: IME composition and session control](../reference/limitations.md#hybridinput-ime-composition-and-session-control).

<a id="rich-text-tags"></a>
## Rich-text tags show literally, or `Render Error` appears

**Common cause:** Rich-text parsing is off by default (literal tags), or the
markup violates XML rules (`Render Error`).

**Check in order:**

1. If tags such as `<ruby>` or `<b>` show literally, open
   `TextBlockRenderTextureProducer` and set **Rich Text Parser** to **Milestro
   Rich Text** (`producer.richTextParserId = Milestro.RichTextParser.XmlRichTextParser.Id`).
   For Markdown or TMPro tags, choose **Markdown** (`"markdown"`) or **TMPro**
   (`Milestro.RichText.TMPro.TMProRichTextParser.Id`) and confirm the optional
   module is imported.
2. Passing an unknown non-empty `richTextParserId` produces an error rather
   than falling back to plain text.
3. If the Editor shows a parser error (or a Player build falls back to
   `Render Error`), inspect the Console for unescaped `&` (must be `&amp;`),
   unknown tags, nested `<a>`, nested `<ruby>`, more than two `<rt>` elements
   (or two `<rt>` on the same side), empty attributes, or mismatched XML tags.

**Still stuck:** See [Rich text and parsers](../guides/rich-text.md) and [Milestro Markup reference: XML parser rules](../reference/markup.md#xml-parser-rules).

## Text is clipped, unexpectedly small, or does not wrap

**Common cause:** Wrapping, single-line mode, overflow, margins, auto font
size, and layout sizing components interact.

**Check in order:**

1. On `TextBlockRenderTextureProducer`, expand **Paragraph Style** and confirm
   **Single Line** (`paragraphStyle.singleLine`) is off (it overrides
   wrapping), then check **Wrap Mode** (`wrapMode`) and **Text Overflow**
   (`textOverflow`).
2. Check **Margin** (`margin`) and `RectTransform` size to ensure the content
   box is not too small.
3. Expand **Auto Font Size** and inspect **Enabled** (`enableAutoFontSize`),
   **Font Size Min** (`fontSizeMin`), and **Font Size Max** (`fontSizeMax`); if
   `TextBlockLayoutElement` is attached, inspect its width/height modes and
   `ContentSizeFitter`.

**Still stuck:** See [Layout and sizing](../guides/layout.md) and [Layout engine parameters](../reference/layout-engine.md).

## Compile error: missing ParaParty assembly

**Common cause:** Required Git dependencies are missing from
`Packages/manifest.json` or Unity Package Manager has not finished resolving
them.

**Check in order:**

1. Follow [Install](install.md) to verify both `party.para.util.colors` and
   `party.para.util.unitynative` are present in `Packages/manifest.json`.
2. Confirm Git and network access are available, and wait for Unity Package
   Manager to finish resolving and compiling before entering Play Mode.

**Still stuck:** See [Install](install.md).

## Rendering works in the Editor but fails in a Player build

**Common cause:** The target architecture's native plugin was not packaged, the
active graphics API does not match an enabled backend, or the render target
uses an unsupported format.

**Check in order:**

1. Confirm the native plugin for the target platform and CPU architecture is
   included and comes from the same revision as the managed C# sources.
2. Confirm the active graphics API matches a supported render backend (desktop
   OpenGL and desktop Vulkan outside the Windows package are experimental
   build options).
3. Confirm render targets do not use unsupported MSAA, and OpenGL ES does not
   use `BGRA32`.

**Still stuck:** See [Rendering, batching, and backends](../reference/rendering.md) and [Known limitations](../reference/limitations.md).
