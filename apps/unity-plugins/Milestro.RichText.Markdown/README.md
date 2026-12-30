# Milestro.RichText.Markdown

Markdown support for Milestro rich text, registered as `markdown`.

## Requirements

The Unity project must use the **.NET Standard 2.1** API compatibility level.
The vendored `Markdig.dll` targets `netstandard2.1`; .NET Standard 2.0 and .NET
Framework API compatibility levels are not supported.

Both `Milestro.RichText.Markdown.asmdef` and `Plugins/Markdig.dll.meta` declare
`NET_STANDARD_2_1` in `defineConstraints`, so Unity automatically skips
compiling and importing this module when the active API compatibility level is
not `.NET Standard 2.1`.
