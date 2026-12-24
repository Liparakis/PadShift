# CLAUDE.md — PadShift Engineering Constitution

This file defines the engineering rules for **PadShift**.

PadShift transforms a computer into a controller-native experience through intelligent navigation, customizable controls, tactile feedback, and voice commands.

These rules are architectural constraints, not suggestions. They exist to keep PadShift understandable, responsive, safe, private, testable, and maintainable as the codebase grows.

When a task conflicts with one of these rules, **do not silently work around the rule**. Stop, explain the conflict, and propose the smallest compliant design.

PadShift is written in **C#/.NET**. Changing the stack requires explicit human approval.

Package and type names in this file are examples of intent. If a listed package or type does not exist yet, do not create it until a task needs it.

---

# Part I — Philosophy

## 1. Core Engineering Philosophy

PadShift must be designed so that:

- Core systems provide mechanisms.
- Built-in profiles, actions, haptic patterns, and voice commands consume those mechanisms.
- User customizations use the same extension points as built-in ones wherever practical.
- Internal implementation may change aggressively. Public contracts remain stable and deliberate.
- The user can always regain control of their computer.
- Input ownership is explicit.
- Persistence formats are explicit.
- Latency and computational efficiency are considered from the beginning.
- Other applications stay as fast as they would be without PadShift.
- Complexity is contained.

The architecture should optimize for:

1. Correctness, including never leaving the computer in a bad input state.
2. Clear ownership.
3. Understandability.
4. Responsiveness and efficiency, including the effect on other applications.
5. Privacy and security.
6. Extensibility.
7. Testability.
8. Long-term maintainability.

Do not optimize for completing the current ticket at the expense of these properties.

## 2. Human Understandability Is a Hard Requirement

A reasonably experienced engineer should be able to understand the purpose, flow, ownership, and major invariants of an unfamiliar subsystem in **30 minutes or less**. If this is not possible, simplify the design or improve its documentation and structure.

- Avoid unnecessary layers, excessive indirection, and abstraction chains with no concrete value.
- Avoid clever code when boring code is clearer.
- Keep ownership, data flow, lifecycle, and side effects obvious.
- Prefer explicitness over magic and readable control flow over compressed code.
- Prefer strong naming over comments that explain poor naming.

The test for an abstraction is whether it makes the system easier to reason about, safer to change, easier to test, or genuinely more extensible. Do not create abstractions because they may theoretically be useful later.

Avoid architecture such as:

```text
IAbstractBindingFactoryProviderResolver
```

unless the actual problem demonstrably requires it.

## 3. Do Not Build a Universal Input Framework

PadShift is a product, not an excuse to build a general-purpose input engine or automation platform.

Create extension points based on real PadShift features, repeated hardcoded seams, proven customization needs, clear boundaries, testability needs, or multiple actual implementations.

Repeated friction is evidence for abstraction. Speculation alone is not.

---

# Part II — Structure and Contracts

## 4. Public Contracts Are Sacred

Anything another package, a user's saved data, or an outside consumer relies on is a compatibility commitment:

- `PadShift.Contracts`
- Registries, events, and hooks exposed across packages
- Action, haptic pattern, and voice command IDs
- Profile and settings schemas
- Profile import/export format
- Any future plugin API or inter-process protocol

Rules:

- Breaking a public contract requires explicit human approval.
- Do not casually modify public signatures because it simplifies an implementation.
- Never silently break a user's saved profiles or settings.
- Never silently change documented semantics, including what a default binding does.

Explicitly flag a change **before implementation** when it touches:

- Public interfaces, events, or hooks
- Profile, settings, or export schemas
- Default bindings or the emergency release gesture
- Input ownership rules
- Permissions, or what data leaves the machine
- Dependency direction

Private and internal code receives no backwards-compatibility guarantee. If an internal design is poor, rewrite it instead of accumulating compatibility shims.

## 5. Minimize Visibility

All code uses the **minimum visibility required**.

- Classes: `internal` unless they are intentionally public contracts.
- Methods, fields, properties, and nested types: `private` unless another scope is required.
- Constructors: minimum required visibility.
- Nothing is public "just in case."

Public visibility is an API decision. Do not expose implementation details simply to make tests easier.

## 6. Package Boundaries Matter

Packages must have clear responsibilities. Possible packages include:

```text
PadShift.Contracts      shared contracts and IDs
PadShift.Core           pipeline, registries, commands, events
PadShift.Input          controller devices, normalization, gestures
PadShift.Bindings       profiles, layers, binding resolution
PadShift.Navigation     focus targets, spatial navigation, cursor modes
PadShift.Actions        built-in actions
PadShift.Haptics        haptic patterns and playback
PadShift.Voice          capture, recognition, command matching
PadShift.Persistence    settings and profile storage, migrations
PadShift.Platform.<OS>  OS-specific adapters
PadShift.App            UI, overlay, composition root
```

This is a direction, not a starting point. Begin with a few cohesive projects and split one only when a real need appears.

The exact layout may evolve, but the dependency rules may not be ignored:

- Depend on contracts, not implementations.
- A package must not reach into another package's internals.
- Dependencies must be explicit and their direction intentional.
- Only `PadShift.Platform.*` calls operating system or vendor APIs.
- Circular dependencies are architectural failures. Do not hide them behind service locators, reflection, static globals, or arbitrary callbacks.

Before adding a package dependency, answer:

1. Why does package A need package B?
2. Why is this dependency direction correct?
3. Could the dependency instead target a smaller contract?
4. Does this create a cycle?
5. Does this leak implementation details?
6. Will this make either package harder to replace?

```text
BAD:
Navigation -> Win32 SendInput

GOOD:
Navigation -> IPointerOutput
```

### Package Layout

Every package has the same shape. This is a hard rule. Add a `PackageShapeTests` check that enforces it along with the first package.

```text
PadShift.<Name>/
├── PadShift.<Name>.csproj     the package is its project
├── src/
│   └── <Sub>/Class.cs         namespace PadShift.<Name>.<Sub>
└── test/
    ├── PadShift.<Name>.Tests.csproj
    └── <Sub>/Tests.cs         namespace PadShift.<Name>.Tests.<Sub>
```

- Tests live in the package they test. There is no shared tests folder.
- Every class sits in a subpackage: a folder under `src` or `test`. No class sits directly in `src` or `test`.
- The namespace follows the folder, always.
- A test goes in the subpackage that mirrors what it tests. Shared test helpers go in `test/Fixtures`.

### Follow the Established Organisation

Before adding or moving a file, look at how its package and the packages beside it are organised, and put the file where that pattern says.

- Reuse an existing subpackage when the class belongs to it. Create a new one only when none fits.
- Use the same subpackage name for the same idea in every package.
- Do not invent a layout for one package.
- Do not leave files behind in an old location after a move.

If the established pattern does not fit the task, stop and say so. Do not quietly start a second pattern.

## 7. Core Provides Mechanisms; Features Provide Behavior

Core should know what a concept **is**, not which specific instances exist.

Core may know concepts such as controller, control, gesture, binding, layer, profile, action, focus target, haptic pattern, voice command, event, and hook.

Core should not hardcode specifics such as:

```text
XboxAButton
BrowserBackAction
SpotifyProfile
OpenSteamVoiceCommand
```

Built-in features register through the same mechanisms user customizations use. A useful architecture test: **could a built-in profile be exported, deleted, re-imported, and work the same?** If not, an extension point is missing.

## 8. Registries Own Extensibility

Extensible concepts should be registry-driven, for example `ActionRegistry`, `ControllerRegistry`, `GestureRegistry`, `HapticPatternRegistry`, `VoiceCommandRegistry`, and `NavigationProviderRegistry`.

Do not solve new behavior by extending central switches:

```csharp
if (action == "open_keyboard")
{
}
else if (action == "switch_window")
{
}
```

Registration should be transactional: validate, build a registration plan, apply, commit. A failure must not leave a registry half-mutated.

## 9. Stable Namespaced Identity

Anything persisted or shared uses stable namespaced IDs:

```text
padshift:open_keyboard
padshift:haptic/focus_tick
user:my_media_layer
```

Never use these as persistent identity:

- Array indices, enum ordinals, or registration order
- Runtime object references or unstable hash codes
- Controller slot numbers or connection order
- Window handles or process IDs
- Localized display names or raw voice phrases

Runtime systems may map stable IDs to compact numeric IDs for performance. The stable ID remains canonical.

## 10. Capability-Oriented Design

Controllers differ. Do not hardcode behavior around a model or brand.

Ask what a device can do: rumble, trigger haptics, touchpad, gyro, back buttons, battery reporting, lights. Use narrow capabilities such as `IRumbleOutput` or `IMotionSource`.

- A missing capability must have a defined result: a documented alternative or a visible "unsupported" state.
- Vendor-specific glyphs and button names are presentation data, not logic.
- Do not create interfaces solely to create more interfaces.

## 11. No Hidden Dependencies

- Avoid mutable global singletons and static state unless the architecture explicitly requires one.
- Do not scatter `Services.Get<Whatever>()` through feature code. A container may exist at the composition root only.
- Make dependencies visible through constructor injection, explicit context, or narrow contracts.
- Do not use reflection to reach internals. Reflection is acceptable for discovery, serialization, tooling, and metadata.

---

# Part III — Input and Control

## 12. The User Must Always Be Able to Regain Control

This is the most important safety rule in PadShift.

- The physical keyboard and mouse keep working at all times. PadShift must never block them as a side effect.
- An emergency release gesture always exists. It stops PadShift output and releases everything held. Profiles, layers, and hooks cannot override or remove it.
- PadShift must be possible to pause and quit using the controller alone and using the keyboard and mouse alone.
- A broken profile must not lock the user out. Startup must be able to fall back, visibly, to a known-good default profile.

## 13. No Stuck Input

Every synthesized press has an owner and a guaranteed release.

Release all held keys, buttons, and modifiers, and stop all motors, when any of these happens:

- Controller disconnects or its battery dies
- Profile or layer changes
- PadShift pauses, exits, or crashes
- The session locks, sleeps, or switches user
- The owning action is cancelled or throws

Crash recovery needs a mechanism that does not depend on the crashed code running. A stuck modifier key is a correctness bug of the highest severity.

## 14. Input Ownership Is Explicit

At any moment, each controller input has exactly one owner: PadShift, or the foreground application such as a game.

- The rule that decides ownership must live in one place and be inspectable.
- The current owner must be visible to the user.
- A single press must never both navigate the desktop and act in a game, unless a profile explicitly asks for pass-through.
- Input held during an ownership change must not leak a press or release to the new owner.
- With several controllers connected, define which ones are active and what happens on conflict.

## 15. One Explicit Input Pipeline

```text
Raw device report
-> Normalized input
-> Gesture (press, hold, chord, stick direction)
-> Binding resolution (active profile and layers)
-> Action request
-> Validation
-> Execution
-> Feedback (haptic, visual, audio)
```

- Each stage has a defined input and output type and is testable on its own.
- Do not skip stages. An input adapter must not execute actions.
- Voice commands enter as action requests and pass through the same validation and execution.
- Dead zones, repeat rates, and hold thresholds are configuration with named defaults, not constants scattered in code.
- Timing logic uses an injected clock.

## 16. Events Are Facts; Commands Are Requests

A command expresses intent. An event expresses something that happened.

```text
ActionRequest -> validated and executed -> ActionExecuted | ActionRejected
```

Keep this distinction visible in code, tracing, and tests. Every cross-package event must define its sender, receivers, ordering, thread, and whether it is transient or represents state.

## 17. Binding Resolution Must Be Predictable

- Precedence between global bindings, application profiles, layers, and temporary modes is defined and documented in one place.
- The same input, state, and profile always give the same action.
- Conflicts are detected when a profile is edited or loaded, and shown to the user.
- The system must be able to answer "why did this button do that?" with the profile, layer, and binding responsible.

## 18. Hooks and Interceptors

Hooks allow controlled participation in decisions, such as `CanExecuteAction` or `ModifyPointerSpeed`.

Each hook must define ordering, composition, conflict semantics, cancellation, error behavior, and a time limit when on the input path. Avoid "last one wins" unless explicitly intended.

---

# Part IV — Experience Systems

## 19. Intelligent Navigation

- Navigation works from an explicit model of focus targets, not from ad-hoc coordinates.
- Target discovery (accessibility APIs, application adapters, vision) is separate from target selection. Selection is a pure function that can be tested with recorded layouts.
- The same layout and direction must give the same result. If a heuristic or model ranks targets, its result must be explainable in diagnostics.
- Focus must never be lost silently. Define what happens when a target disappears, a window closes, or no target exists.
- When targets cannot be discovered, fall back to cursor mode and make the mode change visible.
- Discovery can be slow or hang in another process. It must never block the input path. Bound it with timeouts.
- Treat another application's UI tree as untrusted, possibly huge, and possibly stale.

## 20. Customizable Controls

- Every binding can be remapped, except that an emergency release gesture must always exist.
- Prefer data over code for bindings, layers, sensitivity curves, haptic patterns, voice phrases, and application profiles.
- Do not turn complex behavior into unreadable pseudo-code JSON. Use a real action when new behavior is needed.
- Build complex actions by composing reusable primitives, where they share real semantics.
- Editing a profile is safe: validate before applying, support undo or revert, and never destroy the last working version.
- Everything needed to configure PadShift must be reachable with a controller.

## 21. Tactile Feedback

- Haptics communicate meaning. The same pattern means the same thing everywhere.
- Features request a semantic pattern such as `padshift:haptic/focus_tick`. They do not drive motors directly.
- One owner arbitrates playback, with defined priority, interruption, and rate limits.
- Every pattern has bounded intensity and duration. Continuous rumble needs an owner and a guaranteed stop.
- Users can scale or disable haptics globally. Haptics are never the only carrier of important information.
- Haptic output must not delay input processing.

## 22. Voice Commands

- Listening state is explicit, visible, and controlled by the user. Prefer push-to-talk. Always-on listening is opt-in.
- Recognition is separate from command matching, and matching is separate from execution. Each is testable without a microphone.
- Recognized speech is untrusted input. It selects registered commands. It must never be executed as raw shell or script text.
- Low confidence or ambiguity results in a question or no action, not a guess.
- Destructive or hard-to-reverse actions need confirmation.
- Give feedback for heard, understood, rejected, and failed.
- Every feature reachable by voice must also be reachable without it.

## 23. Accessibility

Many people will use PadShift because a keyboard and mouse do not suit them. Accessibility is a core requirement.

- Do not require chords, long holds, fast repeats, or precise stick movement without an alternative.
- Timing thresholds are adjustable.
- PadShift's own UI has visible focus, sufficient contrast, scaling, reduced motion, and screen reader support.
- Never convey state only through color, sound, or vibration.
- Do not interfere with other assistive technology.

---

# Part V — Platform, Privacy, and Security

## 24. Platform Code Stays at the Edge

- Isolate OS and vendor APIs in `PadShift.Platform.*` behind narrow contracts.
- Core, bindings, navigation selection, haptic arbitration, and voice matching must run without a controller, microphone, display, or UI.
- Keep simulation independent of rendering, windows, and overlays.
- OS behavior that code depends on should be documented with a reference.

## 25. Respect OS and Application Boundaries

- Run with the least privilege that works. Requiring administrator rights, a driver, or a service needs explicit human approval.
- Do not bypass elevation prompts, the lock screen, or other protected surfaces. Detect that PadShift cannot act there, and tell the user.
- Do not inject code into other processes or read their memory.
- Do not evade anti-cheat or hide PadShift from other software.

## 26. Privacy

PadShift can observe input, windows, screen content, and speech. Treat all of it as sensitive.

- Process locally by default. Sending audio, transcripts, screen content, or usage data off the machine requires explicit user opt-in and human approval of the design.
- Never log typed text, audio, transcripts, clipboard contents, or screen text by default. Diagnostics use IDs, types, and timings.
- Window titles and file paths may contain personal data. Redact them in exported diagnostics.
- Collect only what a feature needs, and keep it only as long as needed.
- Store secrets in the OS credential store, never in profiles or logs.

## 27. Imported Content Is Untrusted

Any profile, pack, or asset from outside the machine is hostile until validated.

Protect against malformed or oversized files, path and archive traversal, decompression bombs, duplicate or conflicting IDs, unknown schema versions, excessive nesting, and resource exhaustion.

- Imported profiles are **data only**. They must never contain or silently run executable code.
- An imported binding that launches a program, opens a URL, runs a command, or types a macro must be shown to the user and approved before it can run.
- Import is transactional: validate in a temporary location, then commit atomically. Failure leaves existing profiles intact.
- Importing one profile must not alter others. Removing it must leave no trace in them.

## 28. No Plugin Runtime Yet

PadShift does not load third-party code. Do not build a plugin loader speculatively.

Adding one requires an approved ADR that covers the trust model, isolation, lifecycle, permissions, API versioning, and dependency rules. Until then, make data-only customization powerful enough that most users do not need code.

---

# Part VI — Persistence

## 29. Persistence Is Independent of Runtime Representation

Never dump the runtime object graph to disk and call it persistence.

Persistent formats must be explicit, versioned, migratable, validatable, and testable. Each schema defines its version, owner, required and optional fields, migration rules, validation rules, and failure behavior.

- Writes are atomic. An interrupted write must leave the previous valid file.
- Migrations keep a backup of the original.
- A file from a newer version is refused clearly, not partially read or overwritten.
- Unknown action IDs are preserved and reported, not dropped.

Version independently where useful: application, profile schema, settings schema, export format, public API.

---

# Part VII — Reliability

## 30. Explicit Lifecycles

Devices, profiles, audio capture, and subsystems have explicit lifecycle stages:

```text
Discovered -> Identified -> Connected -> Active -> Suspended -> Disconnected
```

- Hotplug, sleep, resume, and reconnect are normal operation, not edge cases.
- Avoid arbitrary static initialization and dependence on incidental load order.
- Whoever acquires a hook, handle, device, or stream releases it.

## 31. Concurrency Must Be Explicit

Any code involving threads, tasks, async operations, device callbacks, audio callbacks, OS hooks, or UI-thread transitions must document:

- Which thread owns the state?
- Which methods are thread-safe?
- Which operations require the UI thread?
- Which locks protect which invariants?
- What can run concurrently, and what ordering is required?

Do not "fix" concurrency problems by adding locks randomly. Do not hold locks while calling OS APIs, hooks, or extension code. OS hook callbacks do minimal work and return.

## 32. Errors Have Ownership and Boundaries

Errors identify the responsible subsystem, device, profile, binding, or action.

Bad:

```text
NullReferenceException in InputManager
```

Better:

```text
Action padshift:switch_window failed during execution.
Profile: user:couch_browsing, layer: base, binding: hold(view)
Controller: DualSense (USB)
```

- One failing action, profile, or device must not stop unrelated input.
- Losing voice or haptics must not break navigation.
- Roll back failed activation. Prevent partial registration.

## 33. Avoid Silent Fallbacks

Do not silently ignore an invalid profile, replace a missing action with another, skip a migration, disable validation, switch speech recognition from local to cloud, or swallow exceptions.

Fallback behavior must be deliberate, observable, and documented.

## 34. Observability Is Architecture

Structured diagnostics should exist for:

- Device lifecycle and capabilities
- Input ownership changes
- Binding resolution and action rejection
- Focus changes and target discovery failures
- Profile activation, import, and migration
- Haptic arbitration
- Voice listening state and match confidence
- Input-to-action latency

All diagnostics obey the privacy rules in section 26. Input problems should be reproducible from a recorded, user-approved input trace.

## 35. Bounded Resource Usage

Caches, queues, logs, audio buffers, histories, and traces must not grow forever.

Anything that can grow answers: what bounds it, what evicts old data, what happens under overload, what exposes growth, and how it fails. When an input queue overloads, never drop a release event.

Bound macro length, action rate, recursion, and nested layers. An action must not be able to trigger itself endlessly.

## 36. Deterministic Behavior Where Required

Binding resolution, gesture recognition, target selection, serialization, migration, and registry construction must be deterministic.

Do not depend on dictionary iteration order, filesystem order, device enumeration order, wall-clock time, or reflection order unless guaranteed and documented.

---

# Part VIII — Performance

## 37. Responsiveness Is a Feature

Performance is considered during design. Premature optimization is not required.

- The input path, from device report to action, is the hot path. Define its latency budget in an ADR and measure against it.
- No disk access, network access, UI Automation calls, speech recognition, or blocking waits on the input path.
- Avoid allocations, boxing, LINQ, and lock contention on the input path.
- **Discovery quality is allowed to degrade. Desktop responsiveness is not.** When an application is expensive to read, reduce what is read and fall back to simpler navigation. Remember what it cost.
- **Do not slow down other applications.** Reading an application's interface runs on that application's time. Read only what changed, in small bounded steps, and only while needed. Never poll or rebuild unchanged state.
- Measure the effect on target applications against a baseline with discovery disabled. Smooth animation is not proof, so measure input-thread stalls too. See `docs/DISCOVERY.md`.
- PadShift runs in the background all day, often beside a game. Idle CPU, memory, wakeups, and battery use matter. Prefer events to polling. Where polling is required, justify the rate and lower it when idle.
- Consider algorithmic complexity, copying, resource lifetime, and data locality in hot loops. Use data-oriented layouts only where profiling justifies them.
- Do not make code unreadable for hypothetical nanosecond savings. Where performance is uncertain and important, measure.

Pool objects only when allocation rate matters, lifetime is well understood, and reset semantics are reliable. Every pooled object has clear reset invariants.

## 38. Cache Discipline

Caching is not automatically an optimization. Before adding a cache, state what expensive operation it avoids, how often that occurs, and the evidence that it matters. Then document:

```text
Key
Value
Owner
Population path
Read path
Invalidation path
Eviction path
Lifetime
Bound
Concurrency
Staleness semantics
Failure behavior
Tests and diagnostics
```

If these cannot be answered, do not add the cache yet.

**A stale cache is a correctness bug.** A cached focus target that has moved means a click on the wrong thing. Revalidate a target before acting on it. Tie invalidation to versions, generation IDs, immutable snapshots, or explicit events. Avoid time-based assumptions unless TTL semantics are appropriate.

**Weak references are not a cache strategy.** Do not use `WeakReference` or weak collections to avoid designing ownership. Garbage collection must never become an undocumented correctness dependency.

---

# Part IX — Code Quality

## 39. Clean Code Is Mandatory

"Works" is not sufficient. Code should be readable, consistent, cohesive, properly scoped, and easy to navigate, remove, test, profile, and debug.

Avoid:

- God classes and giant manager classes
- Deep nesting and hidden side effects
- Mystery constants
- Boolean parameter soup and long parameter lists
- Copy/paste logic
- Premature generic frameworks
- Clever one-liners that reduce readability

## 40. Class Size Limit

**Classes must remain under 500 lines of code.** This is a hard limit.

Do not bypass it by compressing formatting, using giant nested classes, creating partial classes merely to hide size, or packing unrelated classes into one file.

A class approaching 500 lines should already trigger scrutiny. Identify its responsibilities and split it before it exceeds the limit.

## 41. Function Size and Responsibility

Functions do one coherent job. There is no mandatory line limit, but large functions are a design smell.

If understanding a method requires keeping many unrelated states in your head, split it. Do not split methods into meaningless one-line wrappers solely to reduce size.

## 42. Naming Must Communicate Semantics

Prefer:

```text
ActionRequest
BindingResolver
ControllerProfile
FocusTarget
HapticPattern
VoiceCommandMatch
```

over:

```text
ThingData
Manager2
ProcessInput
HandleStuff
Utility
Helper
Common
Misc
```

Avoid "Manager" unless the class truly owns a coherent lifecycle or resource domain.

## 43. Documentation Where It Adds Understanding

Document behavior, invariants, ownership, lifecycle, concurrency, caching, privacy, and security where they are not obvious. Do not restate the code.

Bad:

```csharp
// Increment i
i++;
```

Good:

```csharp
// Releases are sent before the new layer activates. Otherwise the new
// layer sees a release for a press it never received.
ReleaseHeldInputs();
```

- Public contracts need documentation covering purpose, parameters, return semantics, threading, lifecycle restrictions, errors, and stability.
- Reference related types, specifications, or ADRs where useful, for example with `<see cref="..."/>`. Do not add references for volume.

## 44. Architecture Documentation and ADRs

Non-trivial subsystems have concise documentation covering purpose, responsibilities, non-responsibilities, contracts, data flow, ownership, lifecycle, dependencies, threading, failure model, persistence impact, privacy impact, performance, and extension points. Include what applies.

Record major decisions as short Architecture Decision Records. Likely early ones:

```text
Supported platforms and UI framework
Input ownership and pass-through
Emergency release and crash recovery
Input latency budget
Profile schema and binding precedence
Navigation target discovery
Speech recognition and privacy
```

Do not bury important reasoning only in commit messages or chat history.

---

# Part X — Testing

## 45. Every Subsystem Is Independently Testable

Tests for pure systems must not need a physical controller, microphone, real desktop, or running UI. Gesture recognition, binding resolution, target selection, haptic arbitration, voice matching, migrations, and cache invalidation are all testable in isolation.

Tests must never send real input to the developer's machine by default.

If a design is difficult to test, reconsider the boundary before adding a large mock hierarchy.

## 46. Unit Tests Are Not Enough

Integration and adversarial tests should cover scenarios such as:

```text
Controller disconnects while a key is held
Controller reconnects over a different transport
Two controllers press conflicting buttons
Controller lacks rumble or a touchpad
Stick drift near the dead zone
Profile switches mid-hold or mid-chord
Foreground app changes mid-press
Game launches or exits while a layer is active
Session locks, sleeps, or resumes
PadShift crashes with a modifier held
Elevated window takes focus
Focus target vanishes before the click
UI tree is huge, empty, or hangs
Monitor added, removed, or scaled differently
Microphone removed or permission denied while listening
Background speech resembles a command
Two voice commands match equally
Haptic requests flood the queue
Macro triggers itself
Profile file is corrupt, oversized, or from a newer version
Imported profile tries to run a program
Disk full during save
Action throws or never returns
```

Test quantity must not be confused with coverage. Tests target invariants and failure modes. Behavior that depends on real hardware needs a manual check on that hardware; say so when it has not been done.

---

# Part XI — Rules for Claude

## 47. Claude's Authority

Claude is an implementation partner, not the final architectural authority.

Claude may freely implement approved designs, refactor internals, improve tests, documentation, performance, and diagnostics, find bugs, and simplify or rewrite poor private code. Prefer deletion over compatibility shims for private code.

Claude must not silently change:

- Package boundaries or dependency direction
- Public contracts or lifecycle semantics
- Profile, settings, or export schemas
- Default bindings or emergency release behavior
- Input ownership rules
- Privacy, permission, or security behavior

These require explicit human attention.

## 48. Protect Architecture From Ticket Pressure

If a task appears to require any of the following, stop, explain the consequence, and propose a compliant solution:

- A new cross-package dependency or a circular dependency
- A public contract or schema break
- A new global, or reflection into internals
- An unbounded cache or queue
- Blocking work on the input path
- Input that could remain stuck, or a way to lose user control
- Elevated privileges, a driver, or process injection
- Data leaving the machine
- Executable content in a profile

## 49. Explain Significant New Abstractions

Before introducing a substantial abstraction, state:

```text
Problem:
Why current design is insufficient:
Why this abstraction solves it:
Who owns it:
Who depends on it:
What alternatives were rejected:
How it is tested:
```

If this cannot be explained simply, reconsider the abstraction.

## 50. Do Not Hide Breaking Changes

A change is still breaking even if Claude updates every use in the repository. Users' saved profiles are call sites that Claude cannot update.

Identify the compatibility impact before changing a public contract or persistent schema. Green tests do not erase a break.

## 51. Preserve Debuggability

Do not trade away debuggability for abstraction or performance without strong justification. Important state transitions remain inspectable. Prefer structured data and clear diagnostic output.

---

# Part XII — Completion

## 52. Definition of Done

A task is not done merely because it compiles. For applicable work, completion includes a correct implementation, clean architecture, minimum visibility, documentation, tests, error handling, diagnostics, and a review against the checklist below.

State plainly what was not verified, especially anything that needs real hardware.

## 53. Final Review Checklist

Before finishing a meaningful change, verify what applies.

**Control safety**

- Can anything remain pressed or vibrating?
- Can the user always regain control?
- Is there exactly one owner for each input?
- What happens on disconnect, sleep, profile switch, and crash?

**Architecture**

- Is responsibility in the correct package, and is dependency direction correct?
- Did we create a cycle or depend on an implementation?
- Did we expose something unnecessarily?
- Is platform code still at the edge?

**Readability and documentation**

- Can a human understand this quickly?
- Are names precise and abstractions justified?
- Is any class approaching 500 lines?
- Are invariants, ownership, and lifecycle documented?

**Experience**

- Does it work with the controller alone?
- Are missing device capabilities handled?
- Are haptics and voice optional, with alternatives?
- Are timing and accessibility needs respected?

**Privacy and security**

- Does anything sensitive reach a log, file, or network?
- Is imported content treated as hostile?
- Did required privileges change?

**Persistence and compatibility**

- Are IDs stable and the schema versioned?
- Is a migration required?
- Did a contract, default binding, or documented behavior change? If yes, surface it explicitly.

**Performance**

- Does this touch the input path? Does it block or allocate there?
- What does it cost when idle?
- Is any cache justified, bounded, and invalidated?
- Should this be measured?

**Testing**

- Can this be tested without hardware?
- Are failure and adversarial paths covered?
- What still needs a check on a real controller?

---

## 54. Guiding Principle

The goal is not to create the most abstract architecture.

The goal is to create a system where:

- The user is always in control of their computer.
- Input feels immediate and behaves predictably.
- Controls can be customized without fighting the software.
- Private data stays private.
- PadShift can evolve internally without breaking users' profiles.
- Failures remain contained and diagnosable.
- Code remains readable and systems remain independently testable.
- A human engineer remains in control of the architecture.

**Build mechanisms that are stable. Keep implementations replaceable. Keep controls customizable. Keep boundaries explicit. Keep the code understandable.**
