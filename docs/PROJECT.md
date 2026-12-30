# PadShift: project state

Living record of direction, decisions, and evidence. Engineering rules live in [CLAUDE.md](../CLAUDE.md).

Last updated: 2026-12-30. **Phase: beta. What is done and what is next: [ROADMAP.md](ROADMAP.md).**

Using the lab: [LAB.md](LAB.md). Controls: [CONTROLS.md](CONTROLS.md). Discovery design and measurements: [DISCOVERY.md](DISCOVERY.md)

## Confirmed by the owner

- PadShift lets someone comfortably operate their computer from a controller during ordinary use. It is a layer over the existing desktop and does not replace it.
- Consumer product, sold mainly on Steam. The publisher is named PadShift, since there is no registered company. Affordable one-time purchase, local-first, no mandatory account or subscription.
- C# on modern .NET. Windows first, with a platform-independent core so Linux and macOS stay possible.
- The controls are the product. Excellent defaults come before customization.
- Control schemes, visual direction, major dependencies, and scope are decided together with the owner.
- Early playable prototypes come before infrastructure.
- The first prototype is an interaction laboratory: abilities that can be mixed (four fixed models at first), parameters adjustable while running, saved configurations, a developer view, and timing instrumentation.
- The scene model must cover spatial hierarchy, visibility, and occlusion. A literal Z-buffer is not required.
- Window manipulation, including easy edge and corner selection, resizing, and snapping, is part of the product vision.
- The control layout is agreed with the owner before the lab is built.
- No custom driver.
- Computational efficiency is a first-class requirement. Discovery must not measurably slow the applications it reads. Results are compared with discovery disabled.
- Navigation reads local snapshots and never waits for discovery. Stale snapshots must not cause unintended clicks.
- **Discovery quality is allowed to degrade. Desktop responsiveness is not.** Costs are remembered for each app.
- Look (2026-12-26, after the user's favorite taskbar app, Smooth): warm near-black panels with a hairline edge. One accent only marks what is on, chosen, or focused. The user picks its hue, or none, in Settings; its lightness is adjusted so it stays readable. The default is blue. On the desktop, button hints, messages and the text below a wheel are islands. Hints have one for each group, and they come up one after another. **Glass** puts the wallpaper behind the window and makes the wheels and the keyboard see-through. Behind the window it is the wallpaper of that display, blurred once by PadShift: Windows only blurs with its transparency effects on, and unblurred shapes made the window hard to read. Other apps behind the window do not show. PadShift also blurs its own front page behind an open screen itself. Color and glass belong to this PC, not to profiles. One outline slides to the focused button, and screens grow out of the button that opened them. Turning **Animations** off makes all of it instant, except short color fades. Smooth is GPL software, so only its look was studied and none of its code or assets may be used.
- A new profile must be good enough to leave alone (2026-12-27). `StarterProfile` holds it: magnet, slow near items and D-pad jumps on, left stick click does nothing and twice selects text, holding View shows PadShift. The numbers that share codes rely on stay as they were.
- Texts come from a language file (2026-12-27). English is the first one, and others can be made by anyone. The language in use is the one deliberate static state, like the culture of a .NET process.
- RT is click and drag. Pointer stabilization during the pull is adjustable and can be turned off.
- LB is window manipulation and acts at once with the first other input. Released alone, it is "previous tab".
- B is Back, with hold for Escape, for now.
- Start with a simple project structure and a portable core.

## Proposed, awaiting the owner

| Topic | Recommendation |
|---|---|
| Differentiator | Directional navigation that lands on the right thing in ordinary apps, combined with a free pointer |
| First audience | PC gamers using a TV from the couch |
| Behavior in games | PadShift goes silent when a game has focus, except for one summon gesture |
| Elevated windows | Do not request `uiAccess` or administrator rights at first. Detect the limit and tell the user |
| Voice | Push-to-talk dictation and commands. Built as a process of its own, see `VOICE.md` |
| Adaptive triggers, gyro, touchpad | Optional enhancements, after the basic scheme works on any controller |
| Workshop | Data-only profiles, after the profile format has settled |
| Linux and macOS | Keep the core clean. Write no adapters until Windows has shipped |
| Project structure | Start with three or four projects, not the full package list in CLAUDE.md |
| Price | About $5 to $8, to be tested later. A judgment, not research |

## Proposed technology

| Need | Choice | Confidence |
|---|---|---|
| Runtime | .NET 10, from the PC and not shipped (2026-12-27) | High |
| Controllers | SDL3 | High, pending a hardware test with Steam running |
| Element discovery | Windows UI Automation through its native COM interface, on worker threads | High for native apps and visible Chrome pages |
| Pointer and keyboard output | `SendInput` | High |
| Settings UI | Avalonia | Medium |
| Overlay | Avalonia with native window styles, drawn without the graphics card (2026-12-27). See [DISCOVERY.md](DISCOVERY.md) | High |
| Speech | Parakeet with ONNX Runtime, in a process of its own. See [VOICE.md](VOICE.md) | Medium, not tried with a real button |

### Desktop scene model

Not a literal Z-buffer. Use an immutable snapshot of windows in z-order, each with its visible region and its targets.

- Subtract the rectangles of higher windows to find what is visible.
- Score targets by direction, distance, and alignment. A linear scan is enough: the largest window measured had 348 targets.
- Workers refresh the snapshot. Input handling reads the latest one and never waits.
- Before activating a target, check that it is still there.

## Evidence

### Measured on the development PC, 2026-12-22

Throwaway probe using the managed UI Automation API. One run, whatever windows were open. Treat as a feasibility signal, not a benchmark.

| Window | Targets | Time per full query (warm median) |
|---|---|---|
| Discord | 348 | 42 ms |
| Spotify | 292 | 76 ms |
| Claude | 178 | 120 ms |
| Chrome | 29 | 13 ms |
| Desktop (Explorer) | 40 | 1,351 ms |

- Finding the element under a point: median 1.8 ms, worst 5.3 ms, over 77 points.
- The desktop took about 11 ms when its icon list was read directly without property filters. Query strategy appears to matter by about 100 times. The exact cause is not isolated. Wallpaper Engine windows were also present in that tree.
- Chrome exposed its toolbar but no page document. Explained in the next section.

Conclusion: full queries are too slow for the input path. Later measurements showed they also freeze the target app, so background discovery must work in small steps. See [DISCOVERY.md](DISCOVERY.md).

### Browser investigation, 2026-12-22

Chrome 156, temporary clean profiles, native UI Automation API.

| Page | Interface nodes | Visible targets | Time per query (median) |
|---|---|---|---|
| Local test page | 261 | 60 of 60 expected | 15 to 25 ms |
| Wikipedia article | 1,604 | 104 | 67 ms |
| YouTube search results | 639 | 130 | 40 ms |
| GitHub repository | 439 | 150 | 33 ms |

- **Visible pages work.** No special Chrome flag is needed. The first query came back empty and page content appeared within about 0.1 s.
- **Fully covered windows do not.** A new Chrome window hidden behind another exposed no page content for 8 s, twice. This probably explains the first probe, when Chrome was behind another window. It does not hurt PadShift, which only needs visible targets.
- Off-screen links were correctly left out. In five of six foreground runs, looking up the point at each target's center returned that target for all 60. In one run it was 45 of 60, not explained.
- Reddit exposed only 14 nodes, probably a bot check in the clean profile. Inconclusive.
- **Not tested:** Edge and Firefox (not found on this PC), signed-in pages, video player controls, canvas apps, and target accuracy while scrolling.

### From research

- Windows 11 has a basic built-in Gamepad Cursor: left stick moves, right stick scrolls, A clicks. Sources conflict on availability and on whether it is limited to Xbox mode. ([VideoCardz](https://videocardz.com/newz/xbox-app-adds-gamepad-cursor-for-xbox-insiders-on-windows), [Geek Rewind](https://geekrewind.com/how-to-use-the-gamepad-cursor-in-xbox-mode-on-windows-11/), [user report of lag and basic features](https://techcommunity.microsoft.com/discussions/windows11/windows-11-finally-lets-you-use-a-game-controller-as-a-mouse/4541464))
- Xbox mode, a full-screen controller interface, is rolling out to ordinary Windows 11 PCs. ([Pureinfotech](https://pureinfotech.com/xbox-mode-windows-11-pc-rollout/))
- Controller Companion costs $2.99 and is about 90% positive. Its last update appears to be from December 2020. ([Steam](https://store.steampowered.com/app/367670/Controller_Companion/), [SteamPeaks](https://steampeaks.com/app/367670/controller-companion/reviews))
- Compared on 2026-12-24 from their own pages, not by using them:
  - [PadPointer](https://github.com/Syenar/PadPointer) (free, closed source, first published September 2026, 2.5.1 on 17 December) also jumps between controls with the D-pad through UI Automation, across apps. Jumping alone is therefore not unique. It has its own keyboard, macros, turbo, media controls and a profile per controller, and runs on Linux in part. No magnet, calibration or window control is mentioned.
  - [PersonalConsole](https://github.com/pcpersonalconsole/PC-PersonalConsole) (free, prerelease 0.9.1) replaces the desktop with a full-screen launcher. App profiles, radial menus, two keyboards with word suggestions, speech to text. Needs administrator rights, and a bridge for PlayStation and Switch controllers.
  - [JoyXoff](https://joyxoff.com/) (free, 3.65 in June 2026) is a mature mapper with app profiles and a keyboard. Xbox controllers only without extra software.
- `uiAccess` needs a signed program in a protected folder such as Program Files. Microsoft reserves it for assistive technology. ([Microsoft](https://learn.microsoft.com/windows/win32/winauto/uiauto-securityoverview))
- Hiding a controller from other programs reliably takes a kernel driver such as HidHide. ([HidHide](https://github.com/nefarius/HidHide))
- SDL3 can read controllers in the background. ([SDL](https://wiki.libsdl.org/SDL3/SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS)) Its enhanced PlayStation mode over Bluetooth breaks DirectInput for other programs. ([SDL](https://wiki.libsdl.org/SDL3/SDL_HINT_JOYSTICK_ENHANCED_REPORTS))
- Adaptive triggers have no generic SDL3 call. They need device-specific packets. ([SDL](https://wiki.libsdl.org/SDL3/SDL_SendGamepadEffect))
- Chromium 138 and later support UI Automation natively. ([Chrome](https://developer.chrome.com/blog/windows-uia-support-update))
- Avalonia has no built-in click-through window. It needs native window styles. ([Avalonia](https://docs.avaloniaui.net/docs/how-to/window-how-to))
- On Wayland, emulated input goes through a portal that asks the user for consent. ([libei](https://sources.debian.org/src/libei/1.5.0-2/README.md))

## First prototype: interaction lab

Question: **is hybrid navigation clearly better than moving a cursor with a stick?**

The prototype began with four models on the real desktop. In December 2026 the owner replaced them with abilities that can be mixed, removed Aim, and asked for calibration and gradual learning of habits. Details are in [CONTROLS.md](CONTROLS.md).

1. **Cursor.** The baseline: stick moves the pointer, one button clicks.
2. **Magnetic cursor.** The same, with slowdown and pull near targets.
3. **Hybrid.** The stick moves freely. The D-pad jumps between targets.
4. **Aim.** Hybrid, plus analog targeting while a trigger is held.

Included for safety: emergency release, release of held input on disconnect, and silence when a game has focus.

Tasks to compare: play a video in a browser, change a Windows setting, open a Discord channel, switch windows, close a window. Record time, button presses, and mistakes, without recording content.

Continue if the owner prefers a target-based model (2, 3, or 4) and it needs clearly less effort. If not, rethink the differentiator before building more. The code is disposable.

Not included: production settings UI, application profiles, voice, haptics beyond a simple tick, packaging.

## Lab: what had been checked by 24 December 2026

What was tried since then is in [ROADMAP.md](ROADMAP.md).

| Checked with a simulated controller in Chrome | Not checked |
|---|---|
| Jumps, RT and A clicks, dragging | A real controller, and rumble |
| Held click released on unplugging and on a crash | Sleep, lock screen, switching user |
| LB window resize, and snapping with the D-pad | Close, minimize, moving by the title bar |
| Stopping with View + Menu | The Ctrl + Alt + F12 shortcut |
| Window outline, developer view (before the new look) | On-screen keyboard, full-screen games, Steam Input |
| Random stick and D-pad patterns in Magnetic, Hybrid and Aim across a page, PadShift, and the desktop: the drawn ring rests on what is under the pointer | Apps other than Chrome and the desktop, and administrator windows |

Structure: `PadShift.Core` holds all interaction rules and has no Windows code. `PadShift.Platform.Windows` holds discovery, input, and output. `PadShift.Lab` holds the overlay, the app window (`Shell`, `Widgets`, `Dialogs`), the profile library, and the lab tools.

Look: the overlay follows `design/overlay.html`, in black, white, and gray only, so states differ by shape. The two dots show whether PadShift is ready. Button symbols follow the connected controller. Profiles belong to a controller type, never to one device, and their number is not limited. `ControllerType` holds the stable IDs.

`design/app.html` and `design/first-run.html` are prototypes that are not built yet.

## Open questions

- How well do targets keep up while a web page scrolls or changes?
- Do Edge and Firefox behave like Chrome?
- How does Steam Input behave when PadShift is launched from Steam, and when it is not?
- Which summon gesture is free? Steam and Game Bar both use the Guide button.
- Which controllers does the owner have for testing?
- What does an always-ready overlay cost beside a running game?
- Speech engine: decided, see `VOICE.md`. The owner wrote all of the Silksong voice mod and allows its use here.
- Does the name PadShift stay? Searched on 2026-12-30: nothing on Steam, but a free Windows program for controllers and a Chrome extension use it already, and padshift.com is for sale. The trademark registers were not searched.
