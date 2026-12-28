<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/hero-typewriter-en-dark.webp">
  <source media="(prefers-color-scheme: light)" srcset="docs/assets/hero-typewriter-en-light.webp">
  <img alt="Milestro — Better-looking text for Unity." src="docs/assets/hero-typewriter-en-light.webp" width="610">
</picture>

[English](readme.md) | [简体中文](readme.zh-CN.md) · [Get started](docs/en/getting-started/install.md) · [Documentation](docs/en/README.md) · [Coming from TMP](docs/en/guides/coming-from-tmpro.md)

Add Furigana to Japanese dialogue, flip horizontal pages into vertical columns, or tighten Chinese punctuation automatically — Milestro is a text component for multilingual games and reading interfaces in Unity 6 (uGUI).

- **Natural mixed-script layout:** Automatically tightens adjacent full-width CJK punctuation (like `？」`), with color emoji and BiDi / RTL text.
- **Ruby, vertical writing, and per-span control:** Keeps readings anchored to base text (`<ruby>`) without manual child labels, lays out native CJK vertical columns with upright short numbers (tate-chu-yoko), and toggles tabular digits or diagonal fractions per span.
- **Direct font registration and typewriter reveal:** Registers project fonts at runtime (no `TMP_FontAsset` atlases to maintain), with built-in strokes, glows, wavy underlines, and reflow-free dialogue reveal ([`TextBlockTypewriter` guide](docs/en/guides/typewriter-dialogue.md)).

![Milestro multilingual chat interface preview showing English with glow, Chinese punctuation compression and Pinyin Ruby, Japanese Furigana and wavy underline, Hebrew RTL/BiDi, Korean input, and color emoji](docs/assets/preview-chat-scene.png)

> Look for the Pinyin above 罗密欧, the wavy underline beneath 愛しい人 in the Japanese line, and Romeo reading left-to-right inside the Hebrew dialogue; see [Ruby annotations](docs/en/guides/ruby.md), [vertical writing](docs/en/guides/vertical-writing.md), and the [typewriter guide](docs/en/guides/typewriter-dialogue.md).

## Coexisting with TextMesh Pro

Milestro runs alongside TextMesh Pro in the same scene for dialogue, reading pages, Ruby, or vertical text boxes; see [Coming from TextMesh Pro](docs/en/guides/coming-from-tmpro.md) for coexistence, component boundaries, the compatibility parser, and migration steps.

## At a glance

- **Requirements & dependencies:** Unity 6 + uGUI with bundled native Skia and ICU plugins; existing projects add `party.para.util.colors` and `party.para.util.unitynative` via UPM.
- **Fonts & rendering:** Register `.ttf`/`.otf`/`.ttc`/`.woff2` files as `.bytes` `TextAsset`s at runtime (not Unity `Font` assets); renders to shared `RenderTexture` atlases by default (see [Rendering & evaluation](docs/en/reference/rendering.md#evaluation-checklist)).
- **Prebuilt platforms:** Windows / Linux x64, macOS arm64, Android arm64, and iOS arm64 — see [Supported platforms](docs/en/getting-started/install.md#platforms) and [Known limitations](docs/en/reference/limitations.md).

## Try it

- **Try the Demo:** Download `milestro-unity-demo.zip` from [GitHub Releases](https://github.com/MorizeroDev/Milestro/releases) or [Formal Build](https://github.com/MorizeroDev/Milestro/actions/workflows/workflow-formal.yml) and open it in Unity 6 following [Opening the standalone Demo](docs/en/getting-started/install.md#try-demo) (first open requires Git and network access to fetch two ParaParty packages).
- **Add to a project:** Download `milestro-unity-plugins.tar.gz` and follow [Install into an existing project](docs/en/getting-started/install.md#install-existing) and [Render your first text](docs/en/getting-started/first-text.md).
- **Full documentation:** [English manual](docs/en/README.md) · [Coming from TMP](docs/en/guides/coming-from-tmpro.md) · [Rich text showcases](docs/en/examples/README.md) · [Build from source](docs/en/development/build.md)

## License

Milestro's own source code is licensed under the [MIT License](LICENSE); third-party components bundled in the prebuilt package (such as Skia, ICU, and Markdig) are subject to their respective licenses — see [License and third-party notices](docs/en/reference/licensing.md).
