<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/hero-typewriter-en-dark.webp">
  <source media="(prefers-color-scheme: light)" srcset="docs/assets/hero-typewriter-en-light.webp">
  <img alt="Milestro — Better-looking text for Unity." src="docs/assets/hero-typewriter-en-light.webp" width="610">
</picture>

[English](readme.md) | [简体中文](readme.zh-CN.md) · [Get started](docs/en/getting-started/install.md) · [Documentation](docs/en/README.md) · [Examples](docs/en/examples/README.md) · [Coexist / Migrate from TMP](docs/en/guides/coming-from-tmpro.md)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/assets/preview-chat-scene-en-dark.png">
  <source media="(prefers-color-scheme: light)" srcset="docs/assets/preview-chat-scene-en-light.png">
  <img alt="Milestro multilingual chat interface preview showing per-span glow, Chinese punctuation compression and Pinyin Ruby, Japanese Furigana and wavy underline, Hebrew RTL/BiDi, Korean input, and color emoji" src="docs/assets/preview-chat-scene-en-light.png">
</picture>

A multilingual text component for Unity 6 (uGUI), powered by native Skia and ICU, that runs alongside TextMesh Pro.

## Highlights

- **Typography:** [Ruby annotations](docs/en/guides/ruby.md), [vertical writing & tate-chu-yoko](docs/en/guides/vertical-writing.md), CJK punctuation compression, BiDi / RTL, color emoji, and [OpenType features](docs/en/guides/text.md#opentype-comparison)
- **Fonts & effects:** [Runtime font loading](docs/en/guides/fonts.md) & variable weights, [XML/Markdown rich text](docs/en/guides/rich-text.md), per-span stroke, glow, and wavy underline
- **Platforms:** Prebuilt for Windows, Linux, macOS, Android, and iOS ([platforms](docs/en/getting-started/install.md#platforms) · [limitations](docs/en/reference/limitations.md))

## Try it

- **Demo:** Download `milestro-unity-demo.zip` from [GitHub Releases](https://github.com/MorizeroDev/Milestro/releases) or [Formal Build](https://github.com/MorizeroDev/Milestro/actions/workflows/workflow-formal.yml) ([opening the Demo](docs/en/getting-started/install.md#try-demo); first open requires Git and network access for two ParaParty packages).
- **Existing project:** Download `milestro-unity-plugins.tar.gz` and follow [install](docs/en/getting-started/install.md#install-existing) and [first text](docs/en/getting-started/first-text.md) (or [build from source](docs/en/development/build.md)).

## License

Milestro's own source code is licensed under the [MIT License](LICENSE); third-party components bundled in the prebuilt package (such as Skia, ICU, and Markdig) are subject to their respective licenses — see [License and third-party notices](docs/en/reference/licensing.md).
