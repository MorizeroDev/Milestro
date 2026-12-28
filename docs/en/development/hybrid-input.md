# Hybrid Input provider contract

[English](hybrid-input.md) | [简体中文](../../zh/development/hybrid-input.md)

Milestro routes keyboard, committed text, IME composition, and IME ownership
through one process-wide dispatcher. `TextInput` instances register private
frame sinks and only the focused owner receives text events. Provider, device,
application-focus, and component-lifecycle resets clear pending state without
leaking input to another owner.

## Provider Selection

Automatic selection follows the active module on the single active Unity
`EventSystem`:

| Active module | Provider ID | Availability |
| --- | --- | --- |
| `StandaloneInputModule` | `legacy` | Unity build has `ENABLE_LEGACY_INPUT_MANAGER` |
| `InputSystemUIInputModule` | `input-system` | `com.unity.inputsystem` is `1.16.0` or later |
| `InputSystemUIInputModule` | `legacy` delta-only fallback | Active Input Handling is Both and the package is outside the supported range |

Selection fails closed when there is no matching provider, more than one active
event system, or a tie between equally ranked providers. Inspect the current
state with:

```csharp
HybridInputDiagnostics diagnostics = HybridInputRuntime.Diagnostics;
```

`SelectionStatus` distinguishes selected, no-match, conflict, missing-override,
and rejected-override states. `ProviderId`, `ProviderKind`, `Capabilities`,
`ScrollCapability`, `ActiveModuleType`, and `EventSystemCount` describe the
selected provider and environment. `ImeCancellationResult` reports the most
recent platform composition-cancellation result, and
`ImeCancellationFailureCount` counts results other than `Succeeded`.
`InputSystemPackageStatus` describes the optional package only (`NotApplicable`,
`Missing`, `BelowMinimum`, `Supported`, `Unsupported`) and is read separately
from the selection fields.
`LastDiagnostic` and `DiagnosticCount` expose bounded-dispatch failures such as
unsupported session isolation, ring overflow, work exhaustion, and listener
exceptions.

Applications can request a registered provider by ID:

```csharp
HybridInputRuntime.SetProviderOverride("legacy");
HybridInputRuntime.SetProviderOverride("input-system");
HybridInputRuntime.SetProviderOverride(null); // Return to automatic selection.
```

An override takes effect only after environment matching passes. For example, requesting
`input-system` while the active module is `StandaloneInputModule` is rejected.
Custom integrations implement `IHybridInputProvider` and register through
`HybridInputRuntime.RegisterProvider`; dispose the returned registration to
remove the provider.

## Strict Focus Sessions

Providers that publish focused key, committed-text, or composition events must
also implement `IHybridInputFocusSessionProvider`. The dispatcher supplies a
new immutable `IHybridInputEventSink` to every `BeginFocusSession` call. A
provider callback captures that sink when the source callback is bound and uses
only the captured one.

The dispatcher seals the old sink before flushing the accepted tail of a focus
session. Calls through that sink after sealing are dropped before event
sequence, input-ring, or pressed-key state changes. Provider changes,
dispatcher reset, sink disposal, and device-session replacement also invalidate
old sinks. Provider callbacks are main-thread-only in this contract.

The Input System adapter implements strict focus sessions by binding fresh text,
composition, and key-edge callback closures for each session. Edges are
attributed when captured from the source after-update callback; `Collect()`
only snapshots held state. The legacy provider and the Both-mode
compatibility fallback remain available for provider selection and direct custom
use. Unity's polled `Input.inputString` API does not expose capture-time
ownership, so text from that route is reported without a focus session and
`TextInput` focus requests are rejected with
`HybridInputDiagnosticCode.SessionIsolationUnsupported`.

## Bounded Dispatch

Focus intents, input delivery, and lifecycle callbacks run through one
non-recursive transaction pump. It uses a fixed 128-record input ring, a fixed
64-record notification ring, and a 256-step outer transaction limit. The 129th
input event drops the complete undelivered batch, seals and releases that
session, and reports `InputEventBufferOverflow`. Listener loops, notification
overflow, and listener exceptions stop the remaining callbacks in the current
outer transaction; the guard is restored for the next ordinary update.

## Capabilities

Both built-in providers describe key state, key edges, committed text,
composition, and IME control capabilities; strict focus-session support follows
the `IHybridInputFocusSessionProvider` contract above. The optional Input System
provider also reports `ScrollDelta` with `HybridScrollCapability.DeltaOnly`,
supplying scroll deltas only (without device classification, gesture or momentum
phases, gesture IDs, or scroll capture). Existing uGUI scroll target, bubbling,
and axis-lock behavior handles scroll delivery. Decide scroll behavior from
`HybridInputCapabilities` and `HybridScrollCapability`.

See [known limitations](../reference/limitations.md#hybridinput-scroll-deltaonly) for the
user-visible release-timing and axis-lock limitations of delta-only scroll.

Scroll owners continue to receive one uGUI `PointerEventData`. An optional
`IHybridScrollInputProvider` may enrich that same event with capability and
phase metadata; the delta keeps a single source, and a mismatched delta or
unusable phased metadata is rejected as a whole. Delta-only Elastic uses the
owner-local unscaled release delay, while phased providers hold until the last
real gesture and momentum phase ends. `Unsupported` disables and settles
presentation-only Elastic while normal clamped scrolling keeps working.

## Optional Input System Assembly

The base `Milestro` assembly stays independent of `Unity.InputSystem`. The
`Milestro.InputSystem` assembly contains the optional adapter under a Unity
version define for `com.unity.inputsystem` `1.16.0` or later. A project without
that package imports and compiles the core runtime, the optional assembly stays
disabled, and automatic selection can use the legacy provider when the Legacy
Input Manager is available; strict `TextInput` focus requires the Input System
provider.

When Active Input Handling is Both and the package is missing, below `1.16.0`
(including `1.16.0` prereleases), or unparseable, an exact
`InputSystemUIInputModule` match uses the core legacy provider only as a
delta-only scroll route, enriching the existing uGUI
`PointerEventData.scrollDelta`. Strict `TextInput` focus remains unavailable on
that fallback. The Editor reports a warning. With Input System Package (New)
only, the same unsupported states are Editor errors and fail the player build.
Diagnostics name the current version, the `1.16.0` minimum, and three remedies:
upgrade to a compatible package, change Active Input Handling to Both, or change
it to Input Manager (Old). The latter two provide delta-only scrolling; a strict
editing session requires a compatible Input System package. Legacy-only projects
keep `StandaloneInputModule` behavior, and this check applies to Both and
New-only configurations.

The version range follows Unity's package-version comparison, so a valid
prerelease above the `1.16.0` floor compiles and selects the optional provider.
See [the build guide](build.md#package-the-unity-plugin) for the packaged
assembly roots and release output.

## Text And Composition Ordering

Committed text and composition are independent ordered events: a committed-text
event ends the preceding preedit, and a later composition event in the same
frame establishes the remaining or next preedit, so partial IME commits apply
without a frame delay. Treat each event on its own; an empty composition
callback is an optional signal rather than a required pair.

## Platform IME Cancellation

Losing text focus ends the managed composition ownership session. Milestro
invalidates the old ownership token before any required native cancellation
request, and callbacks from that session are filtered once the token is invalid. On
platforms that require strict native cancellation, a failed or unavailable
request is visible through diagnostics and boundary completion remains
fail-closed until a real empty-composition acknowledgement arrives.

Windows supports native cancellation of the focused composition during
handoff. See [known limitations](../reference/limitations.md#hybridinput-ime-composition-and-session-control)
for platform-specific IME composition and session-control limitations.
