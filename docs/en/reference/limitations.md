# Known limitations and feature boundaries

[English](limitations.md) | [简体中文](../../zh/reference/limitations.md)

This page starts with the component capability matrix and user-visible
behaviors so you can evaluate fit quickly. Platform and provider internals are
in the collapsible technical notes at the bottom. For prebuilt platforms and
architectures, see
[Supported platforms in the install guide](../getting-started/install.md#platforms).

## Component capability matrix

The table below reflects current source capabilities; additional dependencies
and constraints are listed below.

| Capability | `TextBlock` | `TextLabel` | `TextInput` | `WorldSpaceTextBlock` | `WorldSpaceTextLabel` | `MilestroDropdown` |
| --- | --- | --- | --- | --- | --- | --- |
| Horizontal text | Supported | Supported | Supported | Supported | Supported | Supported (via inner text components) |
| Vertical writing (`VerticalRl` / `VerticalLr`) | Supported (no strong RTL) | Not supported | Not supported | Supported (no strong RTL) | Not supported | Not supported |
| Rich text and Ruby | Supported | Not supported | Not supported (plain text) | Supported | Not supported | — |
| IME text editing | — | — | Supported (requires Input System `1.16.0+`) | — | — | — |
| World Space Canvas | Supported | Supported | Supported (pending device testing) | 3D mesh (no Canvas required) | 3D mesh (no Canvas required) | Not supported |
| Dedicated gamepad editing / navigation | Optional link navigation via `TextBlockAccessibility` | — | Not yet implemented | — | — | Not yet implemented |

- **Additional Unity packages:** Editable `TextInput` requires
  `com.unity.inputsystem` `1.16.0+` and `InputSystemUIInputModule`. Screen-reader
  support requires Unity `6000.3+` and `com.unity.modules.accessibility`.
- **Rendering and packaging constraints:** Managed sources and native plugins
  must come from the same revision; MSAA render targets are not supported;
  OpenGL ES does not accept `BGRA32`; desktop OpenGL and desktop Vulkan outside the
  Windows package remain experimental (see [Rendering, batching, and backends](rendering.md)).
- **Markdown tables:** The optional Markdown module does not include 2D table
  layout; table syntax remains plain text (see
  [Rich text and parsers](../guides/rich-text.md)).
- **Screen-reader editing:** Structured caret, selection, and assistive
  technology direct edits are constrained by Unity's accessibility module (see
  [TextInput accessibility design](../development/accessibility-design.md)).

## What you may notice

| Scenario | What you may see | Current recommendation |
| --- | --- | --- |
| Trackpad or wheel overscroll | Stretched content pauses briefly (default 80 ms idle delay) before springing back | Tune Elastic release delay, max offset, and duration, or disable Elastic on that component |
| Switching scroll direction quickly | Momentum from the previous scroll can delay or block a perpendicular scroll until momentum stops | Wait for momentum to stop, then pause briefly before switching direction |
| Switching input fields on macOS | The system IME candidate window can stay visible briefly after focus moves | The managed layer filters stale session callbacks; verify candidate UI and commit behavior on the target device |
| Switching focus during active IME on iOS / Android | Active platform composition cannot be strictly cancelled on focus handoff | Same as above |

## Why this happens (technical causes and platform contracts)

These notes explain the underlying platform and input-provider contracts for
developers evaluating custom integrations.

<a id="hybridinput-scroll-deltaonly"></a>
<details>
<summary>Expand: Delta-only scrolling (DeltaOnly) — delayed Elastic release and momentum interference</summary>

When the active input provider reports only scroll deltas
(`HybridScrollCapability.DeltaOnly`) without input metadata indicating gesture
start, gesture end, momentum phase, or gesture ID, the two behaviors above
occur. Unity Input System and uGUI remain the sole scroll-delta source;
Milestro does not read a second scroll-delta stream from the OS.

- **Delayed Elastic release:** Zero-delta Input Action callbacks can interleave
  with later non-zero callbacks and cannot signal gesture end, so Elastic waits
  for a local idle delay (80 ms default) after the last non-zero delta. Tuning
  release delay or offset is an experience tradeoff rather than a true
  gesture-end signal.
- **Perpendicular momentum interference:** Without gesture identity, the axis
  lock cannot distinguish a new perpendicular gesture from residual momentum on
  the previous axis, so ongoing momentum keeps refreshing the timeout. Axis
  locking runs before Elastic is checked, so disabling Elastic or shortening
  the release delay does not clear an active axis lock, and Milestro does not
  guess axis switches from single-frame ratios or timing proximity.
- **Resolution requirement:** Deterministic release and axis switching require
  real gesture IDs or gesture/momentum phase metadata reliably associated with
  uGUI scroll events.

</details>

<a id="hybridinput-ime-composition-and-session-control"></a>
<details>
<summary>Expand: macOS, iOS, and Android strict IME composition cancellation boundaries</summary>

These limitations apply only to strict native cancellation and ownership
transfer of an active composition; ordinary platform IME input works as usual,
so verify actual behavior on target devices. On mobile, `TouchScreenKeyboard`
opens/closes the soft keyboard and mirrors text and selection, while Unity
keeps ownership of the native text input view.

- **macOS candidate UI residue:** Milestro can discard marked text through
  `NSTextInputContext`, but does not own Unity's actual `NSTextInputClient`
  context controlling the candidate popup. The old managed ownership token is
  invalidated before cancellation so the managed layer filters stale callbacks;
  dismissing the candidate UI requires a verified integration with Unity's
  actual `NSTextInputClient` owner context.
- **iOS strict cancellation:** Unity's native `UITextInput` first responder is
  not integrated yet, so Milestro cannot command UIKit to discard marked text
  directly; a strict cancellation request returns `Unsupported` until Unity
  reports an empty composition.
- **Android strict cancellation:** Milestro lacks a bridge to Unity's active
  text-receiving view (served `View`) and live `InputConnection`. The current
  path does not send a native cancellation request (`IsRequired=false`);
  managed session tracking (session generations) filters stale callbacks while
  composition completion and cancellation otherwise follow Unity and Android
  behavior.

</details>
