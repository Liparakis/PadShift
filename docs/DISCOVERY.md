# Discovery: finding targets without slowing other apps

**Status: built in the lab.** Budgets are starting values and can be changed while it runs.

## Principle

**Discovery quality is allowed to degrade. Desktop responsiveness is not.**

## Goal

Navigation always reads a local snapshot. Discovery keeps it current while the apps being read stay as fast as if PadShift were not running.

## What was measured before building

Chrome 156 on a Ryzen 7 5700X, 2026-12-22, with throwaway tools. Chrome only. Other apps are not measured yet.

### Processor cost over 8 seconds

Test page with about 3,500 nodes. Five runs per strategy in rotating order. Median, with range.

| Strategy | Chrome, idle page | Chrome, busy page | Probe, busy page |
|---|---|---|---|
| **Baseline, discovery disabled** | 438 ms (391 to 562) | 2,016 ms (1,203 to 3,344) | n/a |
| Queried once, then left alone | 359 ms (281 to 547) | 1,656 ms (1,438 to 5,438) | 31 ms |
| Full scan, 10 times a second requested | 8,031 ms (7,859 to 8,156) | 10,734 ms (9,141 to 13,453) | 391 ms |
| Full scan every second | 1,281 ms (1,234 to 1,312) | 4,609 ms (2,672 to 7,016) | 94 ms |
| Scan only after a change event | 484 ms (78 to 516) | 3,531 ms (3,109 to 9,281) | 594 ms |

- **Constant scanning is ruled out.** It used almost one full processor core inside Chrome, even on a page where nothing changed.
- **Event-driven discovery showed no measurable cost on an idle page.**
- On the busy page event-driven cost was higher in the median, but ranges overlap. The page sent about 1,200 events a second.
- Being queried once cost about 18 MB of Chrome memory. No processor difference was measurable.
- Page animation stayed at 240 frames a second in every case. That result alone would have been misleading, as the next test shows.

### Freezing the app's input thread

Measured by repeatedly sending Chrome's window a harmless empty message and timing the reply. Fifteen runs per strategy. Median of the longest stall in each scan.

| Page | No scan | One full scan | Split scan, visible parts only |
|---|---|---|---|
| Wikipedia article | 0.1 ms | 49.8 ms | 0.3 ms |
| GitHub repository | 0.4 ms | 26.3 ms | 1.3 ms |
| Test page, 700 items in one flat list | 0.1 ms | 90.7 ms | **65.2 ms** |

- **One bulk query is the wrong unit of work.** Chrome cannot handle input until it finishes.
- Splitting gave the same 87 targets on Wikipedia. On GitHub it missed one or two of 111, not explained.
- Splitting does not reduce total work. On GitHub it used about twice the processor time. It must be combined with fewer scans.
- **Solved in the lab:** a container with hundreds of direct children stalled Chrome when read at once: 629 ms for one request, with a 72 ms stall. Reading one child at a time takes about 0.33 ms each, with stalls of 0.3 ms or less. Long lists are read only around the visible part.
- YouTube did not load correctly in this run and is excluded.

### Reported elsewhere, not verified here

- Chromium's own documentation says detailed accessibility modes are expensive. ([Chromium](https://chromium.googlesource.com/chromium/src/+/main/third_party/blink/renderer/modules/accessibility/))
- A browser reportedly stayed slow after an automation tool closed, because accessibility stayed active. ([issue report](https://github.com/CursorTouch/Windows-MCP/issues/660)) Large, long sessions and page loading need their own test.

## What was measured in the lab

Chrome 156, debug build, temporary profiles, single runs. A feasibility signal and not a benchmark.

| Page | Targets | First targets ready | Longest Chrome stall on a later full reread |
|---|---|---|---|
| GitHub repository | 128 | 0.33 s | 0.3 to 2 ms across all pages |
| Wikipedia article | 96 | 0.28 s | as above |
| List of 3,500 items | 64 | 0.70 s | as above |

- Nothing was read while a page did not change.
- Click checks were right 60 out of 60 times on four pages. Median 1.4 ms, longest about 10 ms.
- **First contact still causes one stall.** Chrome prepares its accessibility data when it is first asked. That froze its input for about 5 to 15 ms on normal pages and 70 ms on the 3,500-item list. PadShift can only avoid it by not reading the app.
- On a page changing its content more than 90 times per frame, discovery turned itself off, as intended.

### Comparison with discovery off

Chrome only, 26 December 2026, a page with 3,500 buttons in one flat list, debug build, one run each. Phases of 2 seconds, off and on in turns. Median of the longest stall in a phase, with range.

| Page | Off | On |
|---|---|---|
| Scrolling all the time, 10 pairs | 0.4 ms (0.3 to 3.5) | 2.3 ms (1.8 to 2.5) |
| Items changing 5 times a second, 3 pairs | 3.4 ms (3.3 to 3.6) | 4.1 ms (4.0 to 4.2) |

- **A bug was found this way.** A long list with few visible items was remembered as a small container, so all 3,500 items were asked for at once. That took 600 to 800 ms for one request, froze Chrome for about 50 ms, and lowered its discovery level. A list that was only read in part is now marked as such.
- Chrome used more processor time while scrolling with discovery on: 22% of a core (16 to 38) against 3% (1 to 29). The ranges overlap.
- Asking for the children of small containers in one request stays. Without it, 20 rereads of a nested page did not finish in the time that was enough with it.

**Discord**, 26 December 2026, the owner's own window with 187 targets, release build, one run. Phases of 1.5 seconds, 6 pairs. The window was reported as changed twice a second, so it kept being read.

| | Off | On |
|---|---|---|
| Longest stall in a phase | 9.8 ms (9.1 to 13.9) | 10.8 ms (9.2 to 12.4) |
| 99 of 100 answers within | 4.0 ms (3.3 to 7.7) | 3.8 ms (3.4 to 5.3) |
| Discord's processor time, share of a core | 23% (20 to 29) | 31% (15 to 38) |

- No longer stalls were measurable. The first read stalled it for 11.6 ms, which is within what Discord does by itself.
- The processor time was higher in the median, but the ranges overlap.
- PadShift may already have been reading this Discord before, so this says nothing about the very first contact.

**File Explorer and Windows Settings**, 27 December 2026, windows opened by the test and kept visible, release build, one run each. Same method: 6 pairs of 1.5 seconds, the window reported as changed about twice a second. Median and range.

| | File Explorer off | on | Settings off | on |
|---|---|---|---|---|
| Longest stall in a phase | 0.3 ms (0.2 to 2.6) | 0.4 ms (0.2 to 0.7) | 0.3 ms (0.2 to 0.3) | 2.4 ms (1.7 to 3.1) |
| 99 of 100 answers within | 0.2 ms | 0.2 ms | 0.2 ms | 0.3 ms |
| The app's processor time, share of a core | 2.1% (0.0 to 7.3) | 2.1% (1.0 to 9.3) | 2.1% (0.0 to 3.1) | 8.3% (6.2 to 12.4) |

- File Explorer (141 targets): no measurable difference. The first read stalled it for 8.9 ms.
- Settings (30 targets): a real but small cost. The longest stall stays far below one frame of 16.7 ms. The first read stalled it for 2.5 ms.
- PadShift also heard events from a Chrome window during the File Explorer run, so not every read in it was File Explorer.
- An app that does not change is not read again, so this is more than it costs in ordinary use.

A covered window is not read, so windows in a test must stay visible. The panel can also run a comparison: see [LAB.md](LAB.md#measuring-the-effect-on-an-app).

### PadShift at rest

Controller connected, nobody using it, 20 seconds each, three runs. Debug build. Share of one processor core.

| State | Median | Range |
|---|---|---|
| Settings panel open | 2.3% | 2.1 to 4.6% |
| Settings panel hidden | 0.5% | 0.3 to 0.7% |
| Panel hidden, no controller | 0.5% | 0.1 to 0.6% |

The open panel costs most, because it redraws its numbers twice a second. Memory was about 145 to 165 MB.

### One controller reading

A reading comes up to 250 times a second. Measured on 2026-12-27 with a made-up desktop, 20,000 readings, median of five runs, release build. It covers PadShift's own decisions, without Windows calls or drawing.

| Use | Memory created before | After | Time before | After | 99 of 100 within, before | After |
|---|---|---|---|---|---|---|
| Moving, 300 items in the window | 8771 bytes | 27 bytes | 11.8 us | 6.4 us | 19 us | 10 us |
| Moving, 2000 items | 33429 bytes | 70 bytes | 68.9 us | 40.4 us | 120 us | 63 us |
| Keyboard open | 216 bytes | 0 | 0.5 us | 0.8 us | 1.0 us | 1.0 us |
| D-pad held | 1116 bytes | 728 bytes | 0.4 us | 0.6 us | 73 us | 110 us |

- What is left while moving is the new view for the screen, made only when something shown changes. The D-pad still makes lists for each jump, a few times a second.
- The D-pad is not slower. Five more runs of each version in turns gave 83 to 129 us before and 84 to 137 us after for 99 of 100. The times below 1 us are too small to compare.
- `AllocationTests` fails when a reading that changes nothing creates anything.
- Without a controller, the input loop costs a third of before: 6.7 instead of 19 million cycles a second, three runs each, taken in turns. SDL's own wait woke up about a thousand times a second.
- With a controller it reads every 4 ms in use, 8 ms after 2 seconds of rest, and about 16 ms after a minute. The first press after that can come up to 8 ms later than before.
- The 1 ms Windows timer is only on while reading every 4 or 8 ms, so never during a game.
- Not measured yet: the whole app with a controller after these changes.

### Size, start, memory, and wake-ups

Measured on 2026-12-27 on a Ryzen 7 5700X with a Radeon RX 6700 XT. Release builds, before and after in turns, three runs each, median. Memory and start are of the app window with a made-up desktop, placed outside every display.

| | Before | After |
|---|---|---|
| Installed files | 110 MB | 40 MB, and .NET 10 from the PC |
| Installer | 51 MB zipped | 23 MB |
| Time until the window shows | 1.15 s | 0.56 s |
| Private memory, window open | 223 MB | 39 to 47 MB |
| Private memory, in the tray | 205 MB | 34 to 36 MB, 10 seconds after closing the window |
| Private memory while the wheel or keyboard is shown | 471 MB, and 228 MB after it | 59 to 64 MB, and 39 to 43 MB after it |
| Private memory in the largest case: developer view over a whole 2560x1440 display, and PadShift's window | 226 to 243 MB with the graphics card | 83 to 95 MB |
| Wake-ups without a controller | 673 a second | 12 a second |

- **PadShift stays below 100 MB, always.** This is a hard limit. Measure the largest case again after any change to drawing.
- On 2026-12-29 the installed beta 18 was found at 76 MB, after a highest value of 113. What caused that was not recorded. The line around a window was the largest use found: it took a picture of the whole display. In a test with PadShift's window open, without a controller or other apps read, it reached 95 to 97 MB, and 63 with small windows. The developer view still needs the whole display and reached 103.
- The overlay figures before are with the pictures and package already made smaller. The figures after leave out reading the controller and other apps.
- PadShift draws without the graphics card. Every way to use it was tried with the same lighter version: its driver, loaded into PadShift, brings it to 131 to 152 MB with nothing but the window or the tray, 168 to 190 MB with the keyboard or wheel. Direct3D alone takes 19 MB before anything is drawn. OpenGL took 268 MB and Vulkan 197 MB for a nearly empty window.
- What that costs, as a share of one core, while something is drawn again without a break, with the graphics card in brackets: keyboard 14 to 16% (13 to 15%), wheel 14 to 16% (11 to 13%), both sticks 11% (7 to 9%), sticks and a trigger 36 to 38%, a whole display 27 to 28% (8 to 11%). A still window costs 1%.
- Windows darkens the display behind the wheel, on the graphics card and in its own memory (`TintWindow`). So the overlay window is only as large as what it shows, except for the developer view. The line around a window that is resized, snapped or closed is made of small windows, one for each side, and messages have their own. It is closed after 10 seconds without anything to show, and memory is collected then. That stops the program for 5 ms.
- Garbage while drawn without a break: keyboard 28.7 MB a second before, 4.7 after. Wheel 9.9 before, 1.7 after. Nearly all of it was text laid out again for every frame, so `OverlayPalette` keeps up to 256 finished labels. The rest is Avalonia's own. One controller reading makes 27 bytes.
- .NET collects after 2 MB of new objects (`System.GC.Gen0MaxBudget`, found by trying, so check it after a .NET update). By itself it waited for about 16 MB. One collection stops the program for 1 to 2 ms.
- Measure processor use only after a few seconds of the same work, and in processor cycles. .NET compiles busy code again at first, which made one tiny moving square look like 20% of a core instead of 1.6%. Windows' own count of processor time also showed up to four times too much, since it counts in steps of 15.6 ms.
- The controller pictures are cut to what they show. In the tray nothing drawn is kept.
- Calls into another app, tried on the Claude app: one read of about 220 to 450 calls when PadShift starts being used, then none while the app does not change. 99 of 100 answers of the app within 0.16 to 0.25 ms with reading off, 0.21 to 0.32 ms on, five times each. Longest 0.63 and 0.88 ms. The first read of all stalled it once for 9.3 ms.
- The whole app, used with a DualSense for about a minute after opening: 49 to 53 MB, at most 57 MB, and 7 MB for the helper that releases held buttons. The user found it smooth. Not measured: hours of use, and other PCs.

## Design

### When discovery runs

- **Never** with no ability on, when PadShift is stopped, when a game has focus, or when the controller has been idle for a few seconds.
- Only for visible windows, and first for the active one.
- Only after something changed: an event from the app, a window moving, or PadShift's own scrolling.
- An app is not contacted at all until the user navigates in it by target. This avoids switching on accessibility for no reason.

### How changes are handled

```text
App event -> mark region dirty -> wait for quiet -> read region in small steps -> publish new snapshot
```

- **Coalescing:** an event only sets a mark on a region. A thousand events on one region are one mark.
- **Incremental:** only dirty regions are read again. Unchanged regions are reused in the next snapshot.
- **Bounded:** at most 64 dirty regions for each window. Beyond that they merge into one whole-window mark. Marks are state, not a queue of work, so nothing important is lost.
- **Backpressure:** one read at a time for each app. If an app answers slowly, PadShift waits longer before the next step. If events flood in, it unsubscribes for a while and refreshes on demand.
- Bulk caching is used inside each small step, so one call returns everything needed for that step.

### Budgets to test

| Budget | Starting value |
|---|---|
| Longest single call to an app | 8 ms |
| Share of time spent reading an app while navigating | 10%, after a first allowance of 400 ms |
| Reads while nothing changes | Zero |
| Reads while the controller is idle | Zero |

Steps shrink when calls run long and grow when they are quick. A call cannot be interrupted once sent, so the size of the next step is the control. When a budget is exceeded, discovery slows down. If an app stays too expensive, its discovery level goes down.

**A budget is not a guarantee.** One call can take longer than 8 ms, and PadShift cannot stop it. What it can do is ask for little at a time, notice slow answers, and ask for less from then on. Calls run on a background thread with a 300 ms timeout, so a slow app never delays the controller.

### Discovery levels

| Level | What is read |
|---|---|
| Full | Everything visible in the window |
| Near | Only the area around the pointer |
| Points | A sparse grid of single points, and the 6 rows on each side of the one under the pointer. Other small targets are missed |
| Off | Nothing. The D-pad sends arrow keys, and PadShift says so |

The level drops by one after three strikes on one page within 10 seconds, or after a complete read that keeps the app busy for 1.2 s. A strike is a call of 50 ms or more, or a run in which at least five calls and one in ten are over the slow call limit. A call of 200 ms counts as two strikes and drops it by two. A timeout drops it by two at once. Every strike ends the read, and the app gets 250 ms of rest before the next.

Until 24 December 2026 one call of 50 ms was enough. Opening folders in File Explorer caused calls of 58 to 84 ms, because Explorer was busy loading. After a few folders the whole app was at a lower level, and the D-pad skipped rows. The first read of a window only counts at 200 ms or a timeout, because of the one-time preparation described above.

### Remembering what apps cost

- Costs are remembered for each page during the session, and for each app between sessions.
- One heavy page does not limit a whole browser. The app itself drops only after three of its pages did.
- Each lowered level is tried again later, one step up. The wait starts at 2 minutes, doubles after each failure, and ends at one day.
- Apps are saved by program and window type. Page titles are never saved.

### Windows that move or change size

Before this rule, moving a window for one second caused 837 requests into Chrome, and its targets were gone afterwards.

- While the active window changes place or size, nothing is read. Reading starts 150 ms after it stands still.
- A window that only moved keeps its targets. They are shifted along, without asking the app.
- A window that changed size is read again, since its contents were laid out anew.
- A read ends early when its window moves.
- After an idle pause, a jump waits until the window list was checked again.
- Windows does not list its Start menu, window overview and quick settings. While one of them is in front, it is added to the list by its window class. Seen on the real window overview on two displays: every preview was found and could be reached with the D-pad. Once it stayed empty for four seconds, so an empty one is now read again four times a second until it has content or closes. Tried by hand with a real controller on 2026-12-29, and it works. The Start menu and quick settings were not tried.

### Stale snapshots must not cause wrong clicks

| State | Meaning | Behavior |
|---|---|---|
| Fresh | No change reported since it was read | Jump and click normally |
| Suspect | Something changed, or the page is scrolling | Highlight turns dashed. A click needs the check below |
| Expired | Window closed, moved, or covered | Targets removed |

Every click on a jumped-to target is checked first, whatever its state, since apps can miss reporting changes:

1. Ask the app what is at that point now. This took about 1.5 ms in Chrome.
2. Compare identity, type, and position with the snapshot.
3. If they match, click. If not, or if there is no answer within 30 ms, **do not click**. Give a distinct signal and refresh.

Once the user moves the pointer freely, a click is an ordinary click on what they see and needs no check.

A tiny gap remains between the check and the click. It cannot be removed completely, since the app can change at any moment.

## Measuring in the lab

- **Discovery off** is always available as a baseline, and having no ability on is the same.
- PadShift: processor time, memory, reads, events, and dirty regions.
- Target app: processor time, memory, and longest input-thread stall.
- The stall probe is itself a small load. It runs only during a measurement.
- Comparisons alternate discovery on and off, at least five times each, and report the range.
- Apps still to cover: File Explorer, Windows Settings, and one heavy web app. Include page loading and an hour-long session.

A discovery change that makes an app measurably slower than the baseline during ordinary use does not ship.

## The desktop

Only the icon list is read, not the whole desktop window. Wallpaper programs put their own window inside it. With Wallpaper Engine, one call that touches that window took 400 to 650 ms on the owner's PC, so the desktop was rated as too slow and only the 4 or 5 icons nearest the pointer were known. Reading the 40 icons takes about 18 ms.

Its icons are read one by one. All 40 in one request usually took about 30 ms, but one of 50 took 353 ms, and two such requests turn reading off. In single requests the longest was 4.5 ms, for about the same total. So only containers with at most 16 children are read in one request.

## The on-screen keyboard

PadShift draws its own, so it is neither a window nor a target, and nothing about it is read. While it is open the magnet, the ring and jumps are off.

## Dialogs and moving content

A dialog inside an app is no window of its own. Its change event comes from an element PadShift does not know yet, so the parents are asked until a known one is found, and that part is read again. With more than 8 new elements the whole window is read. When an app marks a dialog as modal, everything its page lists before the dialog is behind it and is no target. An overlay that is not marked as modal does not hide what is behind it.

While an app is changing, the 6 targets nearest to the pointer are located again every 40 ms, within the same budget. A full read waits up to 1.2 s for movement to end. On a test page scrolling at about 190 px/s, the box nearest to the middle was off by a median of 93 px before the read waited and 0 px after (90th percentile 54, about 220 samples each, one run each). A moving window is followed every 16 ms.

## Hover bars

Some apps report buttons all the time but show them only while the pointer is over a list row, such as Discord's message actions. Nothing in UI Automation tells that they are hidden. They stick out above their row, which no other row button in Discord did (21 of 21 against 0 of 43). A button like that is a target only while the pointer is over its row or on the button. A hover bar that lies fully inside its row is not recognised.

## The window at other sizes

Measured on 2026-12-29 on the same computer: the Default page (Modern then) in a real window outside every display, release builds, beta 19 and the version with adjustable sizes in turns. Two runs each in the ordinary window, one or two in the others. The time is what one page takes to build and lay out, median of 20.

| Window, size | Version | Memory open | Highest | CPU of one core at rest | Stick moving | Quick menu | Settings | Front page |
|---|---|---|---|---|---|---|---|---|
| 1280 x 752 | Beta 19 | 71 to 73 MB | 84 to 86 MB | 0 to 0.4 % | 33 to 37 % | 15 to 16 ms | 9 ms | 17 ms |
| 1280 x 752 | New | 72 MB | 87 to 89 MB | 0.2 to 0.6 % | 36 to 37 % | 17 to 18 ms | 12 ms | 19 to 22 ms |
| 1280 x 752, 200 % | New | 69 MB | 83 MB | 0.4 % | 36 % | 17 ms | 13 ms | 22 ms |
| 3840 x 2192 | Beta 19 | 115 to 116 MB | 149 MB | 0 % | 70 to 76 % | 19 ms | 12 ms | 17 ms |
| 3840 x 2192 | New | 115 MB | 153 MB | 0.2 % | 69 % | 22 ms | 15 ms | 19 ms |

**Changed on 2026-12-30.** Everything between two moving parts was drawn again, and the picture of the controller was made smaller anew for each frame. Now only what moves is drawn, from a picture that is kept. A window with over 5 million pixels follows the controller 30 times a second instead of 60. Same computer, a made-up controller, release build, one or two runs each:

| CPU of one core | 1280 x 752 before | after | 3840 x 2160 before | after |
|---|---|---|---|---|
| At rest | 0.6 % | 0.6 % | not measured | 0.6 % |
| Left stick | 9 % | 7 % | not measured | 20 % |
| Both sticks | 13 % | 8 % | not measured | not measured |
| Sticks, triggers and buttons at once | 60 % | 20 % | 99 % | 50 % |

Memory was 58 to 62 MB at 1280 x 752. At 3840 x 2160 it was 100 to 108 MB, and 134 at most. This table first said 95 MB, which does not repeat. The input side alone, with the window closed: 0.36 % while the pointer moves all the time, 0.2 % with a controller lying still, 0.01 ms from reading to action.

**Pages made by users**, 200 pieces, which is the most that can be seen at once. Measured on 2026-12-30, one run each, share of one core:

| Page | Window | Before | With the brake |
|---|---|---|---|
| Nothing moves | 1280 x 752 | 2 % | same |
| Bars, numbers, and circles that follow the sticks | 1280 x 752 | 31 % | 24 % |
| Pieces that float and glow | 1280 x 752 | 72 % | 27 % |
| Bars, numbers, and circles that follow the sticks | 3840 x 2160 | 91 % | 48 % |
| Pieces that float and glow | 3840 x 2160 | 51 % | 51 % |

The brake is `DrawingPace`: when PadShift needs more than 40 % of a core, the window draws fewer pictures a second, down to 15 for the controller and 10 for floating pieces. It follows the cost, so it also works on a slower computer. The pointer, the buttons and the overlay do not wait for it. Moving pictures (GIF) keep their own speed. Memory was 39 to 48 MB, and 82 to 117 at 4K.

With PadShift held to about a third of one core, a click in the window waited 3 to 11 ms as a rule, and 0.5 s at worst with 200 glowing pieces. Windows enforces such a limit in bursts, which adds to the worst case. It is a hint about weak computers and no replacement for one.

Adjustable sizes cost 2 to 5 ms when a page opens, and nothing at rest or while a stick moves. One of three runs at 3840 x 2192 with 200 % showed 29 % at rest, and the two repeats 0.2 and 0.6 %. What caused it is not known.

A window that fills a 4K display goes over 100 MB, before and after, because each picture of it takes 27 to 33 MB, and Avalonia and Windows each keep one. The owner accepts that at 4K (2026-12-30). The limit of 100 MB stays for smaller windows. A window of that size with nothing but one letter in it already takes 106 MB. Transparency, title bar and page make no difference. Drawing with the graphics card takes 490 MB there, and 186 MB at 1280 x 752.

The keyboard and the wheel at a larger size, on 2560 x 1440 with the window open, drawn again without a break: highest memory 74 and 73 MB at 100 %, 90 and 84 MB at 150 %, 102 and 90 MB at 250 %. With the window in the tray it stays at or below 91 MB. One run each.
