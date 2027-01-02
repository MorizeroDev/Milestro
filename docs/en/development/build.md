# Build and package from source

[English](build.md) | [简体中文](../../zh/development/build.md)

Most Unity users should install the prebuilt package described in
[Install into a Unity project](../getting-started/install.md). This page is for
contributors who need to change the native library, bindings, or Unity package.

## Where the build definition lives

The build scripts are the source of truth.

- Root build definitions: `CMakeLists.txt`, `cmake/`, `build.gradle.kts`.
- Release packaging: [`workflow-formal.yml`](../../../.github/workflows/workflow-formal.yml).

The platform workflows show the compiler, SDK/NDK, CMake arguments, install
layout, and symbol packaging used for releases. Start there when a local build
differs from CI.

## Quick local build

Requirements are CMake 3.26 or newer, a C++20 compiler, Ninja, Python 3, Git,
and a Java/Gradle toolchain for binding generation and Unity packaging. Release
CI uses Java 25. Apple targets also need Swift 5.9 or newer.

Initialize submodules before configuring:

```sh
git submodule update --init --recursive
```

The Markdown rich text parser module requires Unity projects to use the .NET
Standard 2.1 API compatibility level. Building its dependency requires the .NET
SDK version declared in `ext/markdig/src/global.json` (10.0.100, with
latest-minor roll-forward). After the first clone and whenever the Markdig
submodule changes, build and vendor its managed dependency:

```sh
./tools/build-markdig.sh
```

This builds Markdig for `netstandard2.1` and copies `Markdig.dll` to
`apps/unity-plugins/Milestro.RichText.Markdown/Plugins/`. The DLL is ignored;
its Unity `.meta` file is tracked. After this step, the Markdown module compiles
in Unity.

The normal CMake flow downloads the native dependencies it needs; a separate
Skia build step is not required.

```sh
cmake -S . -B cmake-build-debug -G Ninja \
  -DCMAKE_BUILD_TYPE=Debug \
  -DMILESTRO_ENABLE_CLI=OFF

cmake --build cmake-build-debug --target Milestro
```

On Windows, run this from a Visual Studio x64 developer environment with
`clang-cl`, `lld-link`, CMake, Ninja, and the Windows SDK available. The
[Windows workflow](../../../.github/workflows/build-windows.yml) is the reference
configuration.

Linux release binaries are built directly on Ubuntu 24.04 with LLVM 23, with the
desktop OpenGL (`MILESTRO_ENABLE_DESKTOP_OPENGL_RENDER`) and Vulkan
(`MILESTRO_ENABLE_DESKTOP_VULKAN_RENDER`) render backends enabled. System fonts
are discovered through Fontconfig (`libfontconfig1-dev`) and fall back to scanning
`/usr/share/fonts`, `/usr/local/share/fonts`, `~/.local/share/fonts`, and
`~/.fonts` when Fontconfig is unavailable.

Useful targets:

- `Milestro`: native library used by Unity.
- `MilestroCli`: command-line tool when `MILESTRO_ENABLE_CLI=ON`.
- `H2CS`: regenerate C# and iOS bridge bindings.
- `milestro_unity_plugin`: run Unity package assembly.
- Native tests when `MILESTRO_ENABLE_TESTS=ON`.

The available CMake options and defaults are declared in `CMakeLists.txt`.

## Tests

```sh
cmake --build cmake-build-debug
ctest --test-dir cmake-build-debug --output-on-failure
```

Android device validation is separate from the host test run. See
[`tests/android_unity/README.md`](../../../tests/android_unity/README.md).

Lightweight platform contract checks that need no Unity:

```sh
cmake -S tests/platform_contracts -B build_contracts -G Ninja -DCMAKE_BUILD_TYPE=Release
cmake --build build_contracts
ctest --test-dir build_contracts --output-on-failure
```

## Binding generation

Do not edit the generated binding files by hand. After changing
`include/Milestro/game/milestro_game_interface.h`, run:

```sh
./gradlew h2cs
```

or:

```sh
cmake --build <build-dir> --target H2CS
```

This updates:

- `apps/unity-plugins/Milestro/Binding/BindingC.cs`
- `apps/unity-plugins/Milestro/Plugins/iOS/FrameworkBinding.cpp`

Format Unity C# sources with `./gradlew format`.

## Package the Unity plugin

```sh
./gradlew packageUnityPlugin
```

The default output is `build/unity-plugin/`. Override it with:

```sh
./gradlew packageUnityPlugin -PmilestroUnityPluginOutputDir=<output-dir>
```

The package task rebuilds a dedicated output directory, copies the allowlisted
Unity asset roots, generates `Resources/Milestro/icudtl.dat.bytes`, and verifies
the file set and `.meta` GUIDs. Prepare two inputs before packaging: place the
native binaries under the matching `apps/unity-plugins/Milestro/Plugins/` paths,
and run `./tools/build-markdig.sh` so the package includes the managed DLL. When
distributing Markdig, include its `ext/markdig/license.txt` as
`Milestro.RichText.Markdown/license.txt` in the package output.

The complete cross-platform archive is assembled by
[`.github/workflows/workflow-formal.yml`](../../../.github/workflows/workflow-formal.yml):
it collects each platform artifact and the `markdig-netstandard2.1` artifact,
stages `Markdig.dll` and its license in `Milestro.RichText.Markdown/`,
writes the iOS bridge, packages
`milestro-unity-plugins.tar.gz`, and publishes it from tag builds.

## Platform matrix

Instead of repeating per-platform commands here, use the workflow that matches
your target:

| Target | Reference |
| --- | --- |
| Windows x86-64 | [`build-windows.yml`](../../../.github/workflows/build-windows.yml) |
| Linux x86-64 | [`build-linux.yml`](../../../.github/workflows/build-linux.yml) |
| macOS arm64 | [`build-macos.yml`](../../../.github/workflows/build-macos.yml) |
| iOS arm64 | [`build-ios.yml`](../../../.github/workflows/build-ios.yml) |
| Android arm64-v8a | [`build-android.yml`](../../../.github/workflows/build-android.yml) |
| Markdig netstandard2.1 | [`build-markdig.yml`](../../../.github/workflows/build-markdig.yml) |

Do not set CMake's global `BUILD_SHARED_LIBS`; the project controls shared and
static libraries explicitly.

## Android and experimental backends

Android builds enable both OpenGL ES and Vulkan by default; Vulkan requires
Android API 24+ and the NDK Vulkan library. For an API 23 GLES-only build, pass
`-DMILESTRO_ENABLE_ANDROID_VULKAN_RENDER=OFF`.
Desktop OpenGL and desktop Vulkan are controlled by
`MILESTRO_ENABLE_DESKTOP_OPENGL_RENDER` and
`MILESTRO_ENABLE_DESKTOP_VULKAN_RENDER`, both off by default.
When desktop Vulkan is requested, CMake stops with an error if the Vulkan headers
are missing instead of building without it. Windows release builds use the
Vulkan headers only: set `VULKAN_SDK` (or pass `-DMILESTRO_VULKAN_INCLUDE_DIR=`)
so `vulkan/vulkan.h` can be found, and the plugin never links `vulkan-1.lib`, so
machines without a Vulkan loader can still load it for Direct3D.
Before enabling an experimental backend, check appearance and performance on the
target device; see the [rendering reference](../reference/rendering.md) for
runtime boundaries.
