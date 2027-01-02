# Install into a Unity project

[English](install.md) | [简体中文](../../zh/getting-started/install.md)

The prebuilt Unity archives include managed C# sources, native binaries, and
ICU data, so you do not need to compile from source. Choose your path first:

- **Just want to explore working examples** → jump to [Path A: Open the standalone Demo](#try-demo) (no `manifest.json` edits or manual plugin import).
- **Add Milestro to an existing Unity project** → check platform and version requirements below, then follow [Path B: Install into an existing project](#install-existing).

<a id="platforms"></a>
## Check platform and version fit first

The matrix below lists **prebuilt binary coverage**, **CI build & checks**, and
**on-device validation status** separately so you can see which targets still
require testing on physical hardware. For exact native library paths, iOS Xcode
files, and configured render backends, see
[Rendering, batching, and backends](../reference/rendering.md#backends). For
IME, safe-area, and component boundaries, see
[Known limitations](../reference/limitations.md).

| Platform | Prebuilt binary | CI build & checks | On-device verified | Current guidance |
| --- | --- | --- | --- | --- |
| Windows | `x86-64` (D3D12 / D3D11 and Vulkan built in; no arm64) | CI prebuilt build; CI checks that Vulkan is built in and `vulkan-1.dll` is not required | Verify on target machine; Vulkan awaits Windows device validation | Profile VRAM and frame cost with [Rendering & evaluation](../reference/rendering.md#evaluation-checklist) |
| Linux | `x86-64` (experimental desktop OpenGL / Vulkan, built on Ubuntu 24.04) | CI prebuilt build and runtime compatibility check | Verify on target machine | Desktop OpenGL / Vulkan backends are experimental; verify visuals and performance on your target machine before enabling |
| macOS | **arm64 (Apple Silicon)** (no Intel x86-64) | CI prebuilt build | Verify on target machine (see [Known limitations](../reference/limitations.md) for IME candidate UI) | Test system IME focus handoff when using `TextInput` |
| Android | **arm64-v8a** (no armeabi-v7a; Vulkan requires API 24+) | CI prebuilt build | Pending device validation | Before shipping, validate rendering, IME, touch, safe area, package size, and performance on physical devices (see [Known limitations](../reference/limitations.md)) |
| iOS | **arm64** (exported Xcode project must include `Milestro.framework` and `FrameworkBinding.cpp`) | CI prebuilt build | Pending device validation (including Xcode export) | Before shipping, validate Xcode export, IME, touch, safe area, package size, and performance on physical devices (see [Known limitations](../reference/limitations.md)) |

If you need an architecture or backend option not included above, see
[Build from source](../development/build.md).

**Unity version and feature requirements:**

- **Validated version:** Unity `6000.3.27f2` (matches the Demo project). The
  plugin targets Unity 6 (with built-in `com.unity.ugui`); on other Unity 6
  minor versions, run your scenes once after upgrading.
- **Display-only text (`TextBlock` / `TextLabel`):** Needs only Unity 6 and the
  two ParaParty dependencies below — Input System is **not** required.
- **Editable input (`TextInput`):** Additionally requires
  `com.unity.inputsystem >= 1.16.0` and `InputSystemUIInputModule`.
- **Optional screen readers:** Only screen-reader support in
  `TextBlockAccessibility` / `TextInputAccessibility` requires Unity `6000.3+`
  and built-in `com.unity.modules.accessibility`.
- **Optional Markdown module:** Enabled under **.NET Standard 2.1** (**API
  Compatibility Level**) only and skipped automatically under other profiles;
  remove `Milestro.RichText.Markdown/` and its sibling `.meta` file when
  Markdown is unused.

<a id="try-demo"></a>
## Path A: Try the standalone Demo

1. **Check prerequisites:** Unity (recommended `6000.3.27f2`), Git, and network
   access to GitHub (the Demo already bundles the plugin and `manifest.json`
   entries, and only needs Git + network on first open to fetch the two
   ParaParty packages).
2. **Download the Demo:** Get `milestro-unity-demo.zip` from
   [Download channels and revision checks](#download).
3. **Extract the project:** Unzip until you see `milestro-unity-demo/`
   containing `Assets/`, `Packages/`, and `ProjectSettings/` (GitHub Actions
   downloads wrap a `.zip` inside another `.zip`).
4. **Run the scene:** In Unity Hub, choose **Add → Add project from disk** and
   select that folder. Open `Assets/Scenes/Demo.unity` and press **Play** (the
   showcase pages are created when Play Mode starts).

**Three pages to try in order right after pressing Play:**

1. **Vertical Writing & Ruby:** Switch between **Japanese** / **Traditional
   Chinese** and **VerticalRl (R→L)** / **VerticalLr (L→R)**, then drag
   **Container Height** in the right **◧ Inspector** to watch automatic column
   wrapping and readings staying anchored to base characters (guides:
   [Vertical writing and tate-chu-yoko](../guides/vertical-writing.md) ·
   [Ruby annotations](../guides/ruby.md)).
2. **Typewriter & Pagination:** Click **▶ Play / Replay**, **⏸ Pause**, and
   **⏭ Skip** to inspect reflow-free dialogue reveal, and adjust **Speed
   (chars/s)**, **Fade Window (graphemes)**, and **Punctuation Pauses** in the
   Inspector; below it, switch between **Paginated Book** and **Linked
   Two-Column Flow** (guide:
   [Build a visual-novel dialogue box (typewriter)](../guides/typewriter-dialogue.md)).
3. **Typography Overview:** Open the right **◧ Inspector**. Watch `，「` and `」、`
   inside `中，「中文」、English` in the first paragraph, then toggle **Punctuation
   Compression** to compare the spacing (see
   [Text and basic styling: OpenType effects](../guides/text.md#opentype-comparison)
   for before/after previews). You can also drag the **Font
   Weight** slider (`100–1000`) (guide:
   [Text and basic styling](../guides/text.md)).

**Done with the Demo path:** You do not need to edit `manifest.json` or import
the plugin package again. The Demo is meant for evaluation and reference rather
than as a production project template. Check `milestro-unity-demo/build-info.json`
to see the commit revision baked into the Demo build.

**Next step — put that same line into your own Canvas:** When you are ready to
try Milestro inside an existing project, install the plugin via
[Path B: Install into an existing project](#install-existing) below, then run
the [Inspector-only mini-experiments](first-text.md#mini-experiments) to
reproduce Ruby and vertical layout in your own scene.

<a id="install-existing"></a>
## Path B: Install into an existing Unity project

### 1. Add required ParaParty dependencies

`Milestro.asmdef` directly references two ParaParty Git packages. Before
importing the plugin, merge these two entries into `dependencies` in
`Packages/manifest.json` (do not overwrite existing entries):

```json
{
  "dependencies": {
    "party.para.util.colors": "https://github.com/ParaParty/ParaPartyUtil.git?path=Colors#v3.2.0",
    "party.para.util.unitynative": "https://github.com/ParaParty/ParaPartyUtil.git?path=UnityNative#v3.2.0"
  }
}
```

Unity Package Manager needs Git and network access to GitHub. Wait for Unity to
resolve both packages before extracting the plugin.

### 2. Download and extract into `Assets/`

Download `milestro-unity-plugins.tar.gz` from
[Download channels and revision checks](#download) (if downloaded from Actions,
unzip the outer `.zip` first), then extract it into `Assets/`:

- **Graphical tools:**
  - **Windows:** Extract `milestro-unity-plugins.tar.gz` with 7-Zip or Windows
    11 File Explorer (two-pass tools extract `.gz` to `.tar`, then `.tar`), and
    copy the `unity-plugins` folder with its `.meta` files into `Assets/`.
  - **macOS:** Double-click `milestro-unity-plugins.tar.gz` in Finder and drag
    the extracted `unity-plugins/` folder into `Assets/`.
- **Command line** (Windows PowerShell, macOS, or Linux from your Unity project
  root):

```sh
tar -xzf milestro-unity-plugins.tar.gz -C Assets
```

After extraction, the final layout under your project should look like this
(you may move `unity-plugins/` into another subfolder under `Assets/` as long
as its internal folders and `.meta` files stay intact):

```text
<unity-project>/
└── Assets/
    └── unity-plugins/
        ├── Milestro/                      # [Required] Core C# sources and native plugins (Plugins/)
        ├── Milestro.meta
        ├── Resources/                     # [Required — do NOT rename]
        │   └── Milestro/
        │       └── icudtl.dat.bytes       # ICU data asset (loaded as Milestro/icudtl.dat)
        ├── Milestro.Editor/               # [Recommended] Custom Inspectors and component menus
        ├── Milestro.Editor.meta
        ├── Milestro.InputSystem/          # [Optional] Input System integration for TextInput
        ├── Milestro.InputSystem.meta
        ├── Milestro.RichText.TMPro/       # [Optional] TMPro rich-text compatibility parser
        ├── Milestro.RichText.TMPro.meta
        ├── Milestro.RichText.Markdown/    # [Optional] Markdown rich-text parser (includes Markdig.dll)
        ├── Milestro.RichText.Markdown.meta
        ├── Milestro.Experimental/         # [Optional] Experimental modules
        └── Milestro.Experimental.meta
```

**Avoid double-nesting:** Some Windows archive tools (such as 7-Zip's "Extract
to `milestro-unity-plugins\`") create an extra wrapper folder, producing
`Assets/milestro-unity-plugins/unity-plugins/Milestro/`. Place the inner
`unity-plugins/` folder directly inside `Assets/` instead, and make sure you do
not leave a duplicate copy of the plugin in the project.

**Keep or omit optional modules** (when removing any optional folder, delete
both the folder and its sibling `.meta` file):

| Directory | Purpose | Dependencies and notes |
| --- | --- | --- |
| `Milestro/` + `Resources/` | Core rendering and ICU startup | **Required**; do not rename `Resources/` or drop `.meta` files |
| `Milestro.Editor/` | Inspector drawers and menus | Recommended; removing it still compiles, but drops conveniences such as the parser dropdown |
| `Milestro.RichText.Markdown/` | Markdown rich-text parser (`Plugins/Markdig.dll` and `license.txt`) | Enabled under **.NET Standard 2.1** (**API Compatibility Level**) only and skipped automatically under other profiles; remove the folder and its sibling `.meta` file when Markdown is unused |
| `Milestro.RichText.TMPro/` | TMPro rich-text compatibility layer | No TextMesh Pro dependency (references only `Milestro` and `party.para.util.colors`); omit if unused |
| `Milestro.InputSystem/` | Editable `TextInput` and input prompt integration | Compiles automatically only when `com.unity.inputsystem >= 1.16.0` is installed; safe to leave in place when unused |
| `Milestro.Experimental/` | Experimental modules | Omit or delete with `.meta` if unused |

### 3. Verify installation

Return to the Unity Editor and wait for script compilation, then confirm:

1. **No Console errors:** No missing ParaParty assembly errors,
   `DllNotFoundException`, or ICU startup errors.
2. **Menu appears:** Select any GameObject under a Canvas and verify **Add
   Component → Milestro** lists **Text Block**.
3. **Render text:** Continue to [Render your first text](first-text.md).
   Display-only projects are done with setup there; if you need editable fields,
   continue to [Add your first input field](first-input.md).

If compilation fails or Unity cannot load the native library or ICU data, jump
to [Troubleshooting](troubleshoot.md).

<a id="download"></a>
## Download channels and revision checks

- **Primary channel (GitHub Releases, if a release is published):** Download from
  [GitHub Releases](https://github.com/MorizeroDev/Milestro/releases):
  - Standalone Demo: `milestro-unity-demo.zip`
  - Existing Unity project: `milestro-unity-plugins.tar.gz`
- **Fallback channel (no formal Release yet, or latest `master` build):** Sign
  in to GitHub, open the latest successful `master` run of
  [Formal Build and Release](https://github.com/MorizeroDev/Milestro/actions/workflows/workflow-formal.yml),
  and download from **Artifacts** at the bottom:
  - `milestro-unity-demo`: outer `.zip` wrapping inner `milestro-unity-demo.zip`
    (extract twice).
  - `milestro-unity-plugins`: outer `.zip` wrapping inner
    `milestro-unity-plugins.tar.gz` (unzip first, then extract the `.tar.gz`).
- **Checking the build revision:** The Demo archive includes
  `milestro-unity-demo/build-info.json` with the commit hash and Unity version.
  **`milestro-unity-plugins.tar.gz` does not contain `build-info.json`**; plugin
  users should track the Release tag or Actions workflow run they downloaded.

## Installation methods, upgrading, and uninstalling

- **Package Manager vs. Milestro itself:** Unity Package Manager fetches the
  two ParaParty dependencies, while `apps/unity-plugins/` does not currently
  provide a `package.json`, so **Milestro itself cannot be installed directly
  via a UPM Git URL**.
- **Cloning the repository or copying C# files:** Cloning the repository or
  copying C# files alone does not complete installation. Download the prebuilt
  archive or [build from source](../development/build.md) to get the matching
  native libraries and Unity's ICU asset (`Resources/Milestro/icudtl.dat.bytes`).
- **Upgrading:** Keep your own fonts, scripts, scenes, and prefabs outside
  `Assets/unity-plugins/`. Delete the previous plugin folders (and their `.meta`
  files) and extract the new `milestro-unity-plugins.tar.gz` as a unit so
  managed sources and native binaries always match the same build revision.
- **Uninstalling:** Confirm no project assets live inside the plugin folder,
  delete `Assets/unity-plugins/` and `unity-plugins.meta`, and remove the two
  `party.para.util.*` entries from `Packages/manifest.json` if nothing else
  depends on them.
