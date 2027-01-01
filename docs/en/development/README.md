# Developer documentation

[English](README.md) | [简体中文](../../zh/development/README.md)

These pages cover extending Milestro and working on its source. For installing
the plugin and using its components, see the [user manual](../README.md).

- [Build and package from source](build.md): from fetching dependencies to a packaged Unity plugin (generated bindings and CI).
- [Text pipeline](text-pipeline.md): how text is updated, laid out, cached, and turned into glyph meshes.
- [Custom rich-text parsers](rich-text-parsers.md): extending rich text with your own markup (registering a parser, building paragraph payloads).
- [Inline images and placeholders](inline-images-design.md): laying out images and placeholders inline with text (sources, lifecycle, and styling).
- [Ruby layout internals and low-level API](ruby-layout.md): how readings stay aligned with base text across line breaks (low-level C++ API).
- [Hybrid Input](hybrid-input.md): which provider takes key events, committed text, and IME composition, and how dispatch and ownership work.
- [TextInput accessibility design](accessibility-design.md): how TextInput exposes value, editing state, and caret or selection changes to screen readers.

Managed code and native plugins must come from the same revision. When the C API
changes, regenerate bindings with `./gradlew h2cs` rather than editing the outputs.
