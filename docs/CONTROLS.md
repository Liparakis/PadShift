# Interaction lab: controls

**Status: approved by the owner and built.** This is a starting point to change by feel. How to run it: [LAB.md](LAB.md).

Buttons use Xbox names. PlayStation: A = Cross, B = Circle, X = Square, Y = Triangle, LT/RT = L2/R2, View = Create/Share, Menu = Options.

## Three rules

1. **One pointer.** A jump moves the real pointer to the target. A click always acts on what is highlighted. There is never a separate cursor and selection.
2. **Same buttons with every mix of abilities.** Only movement changes, so nothing has to be learned again.
3. **A hold is not a tap, and one thumb is enough.** A button that was held never does what its tap does. Nothing needs a button held and a stick or button moved by the same thumb.

## Base layout

This is what a new profile and **Reset** give (`StarterProfile`), approved by the owner on 27 December 2026. It has the magnet, slow near items and D-pad jumps on. Profiles made before keep their own: there, the left stick click brings the pointer to the center of the active window, and holding View opens the movement menu. A controller whose Default profile was never changed gets the new one. Taking an action off a button also brings back what it did before.

| Control | Action |
|---|---|
| Left stick | Move the pointer |
| Right stick | Scroll |
| D-pad | With D-pad jumps: go to the next item. Without: arrow keys |
| **RT** | **Click. Hold to drag.** Both thumbs stay on the sticks |
| A | Also click, for use with D-pad jumps |
| B | Back. Hold for Escape |
| X | Right-click. Hold to copy |
| Y | Open PadShift's on-screen keyboard. Hold to paste |
| LB / RB (tap) | Previous or next tab. In browsers and VS Code in the order on screen, elsewhere whatever Control+Tab does there |
| RB (hold) | New tab |
| LT (hold) | Precision: slows the pointer |
| LB (hold) | Window controls |
| Left stick click | Nothing, since it is easily pressed by accident. Twice: select text. Hold to show the desktop, and again to bring the windows back |
| Right stick click | Middle-click, which opens a link in a new tab. Hold for full screen |
| View (tap) | Window wheel: up to eight open windows, the one used last at the top. Each shows the icon and name of its app. The one used last is chosen already, so View and then A goes back to it. Point with the left stick or D-pad for another, A goes there, B or View closes it. The pointer comes along when it is not over the chosen window. Until 26 December 2026 it opened the window overview of Windows, which is still an action, **Switch windows** |
| View (hold) | Show or hide PadShift |
| Menu (tap) | Start menu |
| **Menu (hold)** | **Quick menu** |

### RT as click

- The click starts partway through the pull and ends at a lighter point, so a trigger resting near the threshold cannot double-click. Both points are adjustable.
- Pulling a trigger can nudge the stick. The pointer holds still briefly as the click starts, unless the stick clearly moves. The hold time is adjustable, and zero turns it off completely.
- A light rumble tick marks the click point.
- While something is dragged, with RT or A, View and Menu open nothing.
- RT held with the left stick drags. LT and RT together give a slow, precise drag.
- If the controller disconnects or PadShift stops, a held click is released.

### LB acts at once

There is no hold time. The first other input after LB starts the window action immediately. LB released soon with nothing else used is "previous tab". Held for longer (0.45 s) and released, it does nothing.

- A stick or button already in use before LB keeps doing what it did until it is released. Then it can be used for windows.
- Stick drift does not count. A stick must pass an adjustable tilt to start a window action.

### Why LB for windows

Window controls need both sticks and the D-pad, so the modifier must be held by an index finger. LT is precision, and RT is now click. That leaves the bumpers. The cost: "previous tab" happens when LB is released, and only if nothing else was pressed meanwhile.

## Abilities

The left stick always moves the pointer freely. Three abilities can be added in any mix, and each profile keeps its own.

| Ability | What it does |
|---|---|
| Magnet | Nearby items pull the pointer in. Letting go of the stick puts it in the middle of the item. Pushing away pulls it on to the next one in that direction. Only near its middle does an item pull the pointer back |
| Slow near items | The pointer slows down as it reaches an item. With the magnet it only slows on the item itself, so the magnet stays quick |
| D-pad jumps | The D-pad goes from item to item. Without it, the D-pad sends arrow keys |

With none of them PadShift does not read other apps at all.

Until December 2026 there were four fixed models. Old profiles and share codes still open: Cursor is no ability, Magnetic is all three, Hybrid is D-pad jumps. Aim was removed, and its profiles now have D-pad jumps.

## Calibration

**Make it yours** in the Movement widget, or left in the movement menu. It takes about a minute and changes nothing until **Use these** is chosen. Undo takes it back.

1. Sticks at rest: how much they drift sets the deadzones.
2. Sticks around the edge: how far they reach sets full tilt.
3. Four ordinary pulls of the trigger set where a click starts and ends.
4. Twelve circles, six big and six small, with the abilities of the current profile. They are judged apart:
   - **Big** ones show how well the pointer travels. Shooting past makes it slower, arriving late but clean makes it faster.
   - **Small** ones show precision. Missing them, or fiddling on them, makes small stick movements finer and items hold more. The top speed stays. If neither the magnet nor slow near items is on, the latter is suggested.
5. Up to two more rounds try the changes. Each part keeps a change only if its own circles did not get harder, so a fix for precision never costs speed.

The advice is based on a general rule for pointing, not on data of many players. Six circles of each kind also leave some chance in it.

## Learning habits

On by default, and it can be turned off or forgotten in **Make it yours**. It is gradual, so nothing should feel different from one moment to the next.

- **Items.** Buttons and links start slightly stronger than pictures and empty areas, since most people click them more. Then the user's own clicks take over: items they click hold the pointer more, items they only pass hold it less (0.5 to 1.6 times). Old habits fade.
- **Order.** When one click has followed another at least twice, the second item gets stronger right after the first.
- **Hand.** After every 15 clicks made with the stick, large items may change the speed by 4 percent, and small ones how fine and firm the pointer is. A step that made the next clicks harder is taken back. It never goes beyond 0.75 to 1.35 times the speed of the profile. The profile's own numbers stay as they are.

This only changes how strongly an item holds the pointer. It never moves the pointer or clicks by itself. The item effects need the magnet or slow near items.

Stored in `habits.json` on this computer only: keyed hashes of app, kind and name, with counts. No names are stored. Someone with the file could still test whether a guessed name is in it. At most 2000 entries.

## Selecting text without the keyboard

The action **Select text**, on any button or wheel, makes the D-pad extend the selection from the text cursor: left and right by a word, or by a letter while LT is held, up and down by a line. In a text field, click into the text first. On text that cannot be typed in, such as a web page, point at a word: it is picked with a double-click, and the D-pad goes on from there. PadShift does not double-click on anything that can be used, such as a file, link, button or list row, on a title bar, or while it does not know what is there.

It ends with B, with the same action again, after copying, cutting, or another editing action, and when the keyboard opens or PadShift stops. Shift is never held down: every step presses and releases it.

## Quick menu (hold Menu)

It is a wheel of eight slices. Each lies exactly where the stick points, with a drawing and a name. The middle says what to do next: point, let go to run, or hold for more.

Hold Menu, point with a stick or the D-pad, and let go. Let go without pointing and it stays open: point, then A or RT runs the choice, and B closes it. The left hand points because the right thumb holds the button.

- **A flick is enough.** Pointing counts from the first moment. The menu is only drawn after 220 ms, so someone who knows the direction never sees it.
- **Changing one's mind:** back to the middle for a quarter of a second, or B, LB or View. Then nothing runs. A D-pad choice stays, so B cancels it.
- **Volume and zoom go on** while they stay chosen.
- **Size and place:** three sizes, and left, middle, right, or at the pointer. Set in the quick menu editor, saved in the profile, and used by every wheel. A wheel is always completely on the display.
- **Without holding:** the action "Quick menu" on any button opens it to stay. A or RT runs the choice, B or Menu closes it.
- **Second wheel:** eight more places. Put the action "Second wheel" on a slice, then flick there and let go: it opens and stays. It can also be on a button. It is edited next to the first. A stick that is still tilted from the flick chooses nothing until it was let go.
- A stick already in use keeps moving the pointer. After the menu closes, the stick does nothing until it is let go.

| Direction | Action |
|---|---|
| Up, down | Volume up, volume down |
| Left, right | Previous track, next track |
| Up right | Play or pause |
| Down right | Screenshot of the whole screen at once, saved in Pictures, Screenshots |
| Down left | Show desktop |
| Up left | Mute every microphone, for every app |

Each profile has its own menu, so an app with a profile can have one too. Share codes leave out an unchanged menu, so this default must never change without a new kind of code.

Before 24 December 2026, Menu opened Start however long it was held. Now only a tap does.

## While the on-screen keyboard is open

PadShift draws its own keyboard. It types into the app in front, never takes the focus, and never moves the pointer. It opens at the bottom of the display, or at the top when the pointer is in the lower half. The letters come from the Windows keyboard language of that app.

There are three styles. **View** opens the options while the keyboard is open. They start on **Paste**, so View and then A pastes. Nothing has to be held:

| Control | In the options |
|---|---|
| Left stick or D-pad | Up and down go between the rows: copy, cut, paste, select all, undo, delete; style; stick speed; size; opacity. Left and right change the row |
| A | In the first row, does what is chosen and goes back to typing |
| Right stick | Moves the keyboard |
| Right stick click | Puts it back to its automatic place, away from the pointer |
| View or B | Back to typing |

Style, speed, size, opacity, and place are remembered. They belong to the person and not to a profile, so they are the same in every app and are not part of share codes. The place is a share of the free room, so it fits every display.

| Control | Key by key | Two sticks | Radial |
|---|---|---|---|
| Choose | Left stick or D-pad | Each stick points at a key of its own half | Left stick picks one of eight groups of four |
| Type | A or RT | LT types the left key, RT the right one | X, Y, B, A: the letter that lies where the button does |
| Space | Y | RB, or Y | RB, or Y with the stick at rest |
| Backspace, hold to repeat | X | LB, or X | LB, or X with the stick at rest |
| Shift | LT held, or left stick click | Left stick click | LT held, or left stick click |
| Numbers and signs | On the keyboard | On the keyboard | RT held |
| Text cursor, hold to repeat | LB, RB | D-pad left, right | D-pad left, right |
| Select text | LB, RB with Shift | D-pad with Shift | D-pad with Shift |
| Suggested word | Up from the top row | D-pad up takes the first | D-pad up takes the first |
| Language | The Lang key | D-pad down | D-pad down |
| Close | B | B | B with the stick at rest |

In every style: Menu is Enter, right stick click talks (see [Voice](#voice)), and left stick click twice locks Shift. Until 27 December 2026 right stick click was Delete, which is among the options now. The right stick scrolls, except in Two sticks. LB is not the window button while typing, so a quick press can never move a window.

- **Two sticks:** a stick at rest is on D or K, like a finger. The keyboard splits between T and Y. The key is held while a trigger is pulled, since pulling shakes the stick. The selection goes over the keys one by one at a limited speed. The options change that speed, from 1 (5 keys a second) to 9 (29). It starts at 4 (14).
- **Radial:** letters are in the order of the alphabet. A letter pressed within 0.12 s after the stick springs back still counts, and does not close the keyboard. Greek has the order of its own alphabet, with the accent key after omega. In other languages the groups follow the Latin key each letter shares.

**Lang** switches the Windows keyboard language. Up to three words are suggested: first your own from `words.txt`, then from fixed English and Greek lists. **Settings**, **Language**, **Open the folder** makes that file, with one word on each line and the most useful first. **Look again** reads it. Word lists from the internet with a number after each word work as they are, up to 20,000 words. Greek words are found without their accents and written with them. What is typed is never saved or learned: only the current word is kept in memory, and it is dropped with the word.

In a password field nothing is kept or suggested. PadShift asks the focused app five times a second whether its field is for a password, only while the keyboard is open, and never reads the text. Until the app answers, the field counts as one for a password, so an app that never answers has no suggestions.

## Voice

Two actions that any button can have. No button has them from the start, and voice has to be downloaded first in **Settings > Voice**. English only for now. **Runs on**, in the same place, is the processor or any graphics card. A graphics card is usually faster, but 1.3 GB of its memory is used while voice is.

- **Type by voice** opens the on-screen keyboard and listens. What is said is typed where the text cursor is, and the keyboard stays open, so Enter and Backspace are at hand. A plain button that has this action keeps it while the keyboard is open. Closing the keyboard stops it. Speech is never typed in a password field, and never presses Enter.
- **On the keyboard**, right stick click or the microphone key does the same.
- **Voice command** opens nothing. It does the action whose name is said, such as "copy" or "close this window". It has to be the whole phrase. Closing a window, scripts and sequences ask: press the same button again within 8 seconds.
- Hold the button while talking. Or tap it, and it stops when you stop talking. Pressing it again also ends it.
- A sign on screen shows while the microphone is on. See [VOICE.md](VOICE.md).

## Custom actions

Any button except the sticks can run an action of the user's own instead of its usual job. See [ACTIONS.md](ACTIONS.md).

## Window controls (hold LB)

No need to find a thin window border with the pointer.

| Control | Action |
|---|---|
| Left stick, with the pointer on the title bar | Move the window. Elsewhere it does nothing and says so. Push it past the left, right, or top edge of the screen and let go to snap it. A preview shows where |
| Right stick, first push | Choose the edge or corner in that direction. It lights up |
| Right stick, after that | Move the chosen edge or corner, until LB is released |
| D-pad left, right | Left or right half. Again on the same side: the next display |
| D-pad up, down | On a half: top or bottom quarter. Otherwise up maximizes, and down restores a maximized window |
| Y | Maximize or restore |
| X | Minimize |
| B (hold half a second) | Close |

The developer view rings the free part of a title bar when the pointer is on it. The magnet does not pull the pointer off it. The pointer stays on the title bar while the window moves, and the title bar cannot leave the screen. The title bar counts as the top 40 pixels, adjustable, and zero allows moving from anywhere. A maximized window is restored first and comes to the pointer.

PadShift places windows itself and does not use Win + arrow. That shortcut opens the Windows snap picker, which takes the focus, so the next press no longer reached the window. The cost: Windows does not treat the result as a snap group, and the old size does not come back when the window is dragged away.

## Movement menu

The action **Movement menu**, on any button or wheel. Until 27 December 2026 holding View opened it in every profile.

The same wheel as the quick menu, with what changes PadShift itself. It stays open after View is let go, so the thumb that held View can point. While View is still held, the right stick points.

| Direction | Action |
|---|---|
| Up / right / down | Magnet / slow near items / D-pad jumps, on or off. A switch shows the state, and the wheel stays open for the next one |
| Left | Make it yours: calibration and habits |
| Up left / up right | Previous or next saved profile of this controller type. Profiles that belong to apps are skipped |
| Down right | Show or hide the PadShift window |
| Down left | Developer view on or off |

All of these are also actions for any button, gesture, or place of the quick menu. So is "Mark this moment".

**View + Menu, held for one second: stop or resume PadShift and release everything held.** This opens neither wheel. Holding them for five seconds, except in a game, gives the profile in use the original controls and settings, and PadShift runs again. **Undo** takes that back.

Moving the real mouse always takes priority over PadShift.

The keyboard stop shortcut is **Ctrl + Alt + F12**.

## Navigation rules to test

- Going up or down a list stops at its end. A second press leaves it for what lies beside it.
- When another program holds the pointer back, a message says so. PadShift does not try to get around it.
- A window that lies in the way is entered instead of jumped over, such as between icons on two sides of the desktop.
- Jumps stay inside the active window. At its edge the first press stops, and a second press crosses to the next window.
- A jump prefers targets that line up with the current one over closer diagonal ones.
- Pressing the opposite direction returns to the previous target.
- When no targets are found, the D-pad sends arrow keys and the highlight changes to show it.

## When PadShift steps aside

While a game is in front, PadShift is silent, and the game has the controller to itself. **View + Menu** for one second wakes PadShift for that game. What counts as a game, in this order:

1. Browsers, media players, chat apps and PowerPoint never do, also in full screen. Neither do Roblox Studio and the League of Legends launcher, which Windows takes for games.
2. Every game that Windows knows does, also in a window. Windows writes down the games it recognises for its Game Bar, and PadShift only reads that list.
3. Anything else does while it fills the screen.

Kodi, Plex HTPC and Steam's Big Picture count as games in full screen, since they use the controller themselves. A game in a window that Windows does not know is not recognised: pause PadShift there. **Settings**, **In games**, **Stay on** turns the silence off for a profile.

**Settings**, **Rest or stay on, by app** has the last word: for each open app, **Automatic**, **Rest** or **Stay on**. It is saved in `rest.json` on this computer and is never part of something shared.

## When everything happens twice

Steam can turn the controller into a mouse too. In its usual desktop layout the right stick moves the pointer and RT clicks, so both programs answer. PadShift notices when the pointer follows the stick that scrolls, in two different directions, and says so. **Settings**, **Help**, **If things happen twice** tells what to turn off and opens Steam's settings. PadShift never changes anything in Steam.

## Adjustable while running

| Group | Parameters |
|---|---|
| Pointer | Top speed, response curve, extra speed at full tilt and time to reach it, smoothing, speed with LT held |
| Sticks | Deadzone and full-tilt point, for each stick |
| Magnetism | Radius, speed on a target, snapping strength, tilt that breaks free, settle time |
| Jumps | Weights for distance, alignment and same row or column, search angle, repeat delay, interval, speed-up and fastest repeat |
| Click | RT press and release points, pointer stabilization time, stick change that overrides it |
| Buttons | Stick tilt that starts an LB action, hold times for Escape, Close, and the quick menu, the three times of gestures |
| Scroll | Top speed, response curve |
| Windows | Move speed, resize speed, title bar height, how far past an edge a window snaps |
| Feedback | Highlight thickness, glide time, hold time before button hints show, rumble strength, and whether clicks, steps on a wheel or keyboard, and the end of a list rumble. Warnings and stopping always do |
| Wheels | Size and place |
| Discovery | On or off, slow call limit, share of one core, burst allowance, wait after a change, idle time, click check timeout |
| Safety | Silence in games |

Pointer stabilization at zero is completely off. Configurations are saved as readable JSON files with a version number.

## Developer view

Shows detected targets with their boxes, visible window regions, candidates with scores, the chosen target, and why it won. Target names stay on screen and are never written to disk.

## Timing shown separately

Each line shows the median, the 95th percentile, and the longest.

| Line in the lab tools | Meaning |
|---|---|
| Input to output | From receiving controller input to having sent the result |
| Target decision | Choosing a target |
| Click check | Asking the app whether the target is still there |
| Highlight drawn | From the decision to the overlay drawing it |
| Scene age | How old the targets were when used |
| One app call | One request to the app being read |
| Whole app read | One complete read, including deliberate pauses |

Software cannot see delay in the controller's connection or the display. Measuring that needs a high-speed camera.

## Open

- Which controllers will be used, over USB or Bluetooth?
- Does A earn its place as a second click button? The lab tools count RT and A clicks.
- B as Back, with hold for Escape, is approved for now.

## In PadShift's own window

These replace the desktop actions while the window is in front and the pointer is on it. Move the pointer off it, and the controller works on what is there. Move it back to return. Buttons that were remapped follow their new role.

What the pointer is on is lit. Where there is nothing to press, nothing is lit. The D-pad goes on from the last place, and A first only lights it again, so nothing is pressed that was not shown.

| Control | Action |
|---|---|
| D-pad | Move the focus, or change a value you are holding |
| A / B | Select, pick up or hold / cancel, or return to the controller |
| X / Y | Reset a value / new profile, as a copy of the current one. Where an action is chosen, Y clears it |
| LB / RB | Previous / next widget, from left to right |
| Left stick click | Undo |
| Menu | Choose a controller type |

While arranging the widgets, A picks one up or puts it down, the D-pad moves it, LB and RB resize it, X puts it back, Y hides it, and B is done.

On a keyboard: arrows, Enter, Escape, X, Y, Q / E, and Ctrl + Z.

## Remapping

- Drag an action onto another button, or pick it up with A, move to another button, and press A again.
- A control can take the role of any control of the same kind. The two swap, so every role stays reachable.
- Each direction of a stick or the D-pad can swap with another direction of the same one, for example to invert scrolling. The middle stands for the whole stick. For the whole D-pad, press one of its arrows, then **Move the whole D-pad**.
- Paddles and other extra buttons do nothing at first. Each can repeat the role of any button, a trigger, a stick click, or a D-pad direction, without taking it away. A paddle that repeats a trigger pulls it fully.
- The stop gesture always uses the real View and Menu buttons. A paddle cannot trigger it.
- Remapping belongs to a profile. Files are written in the oldest format that can hold the profile, and older files still load. The formats are listed in `ConfigurationFormat`.

## Gestures

Every button can run an action on a **double-tap**, a **hold**, and in a **combo**, besides what it does when it is pressed. Pressing a button in PadShift's window opens one screen. On the left is each way of pressing it, with what it does now. On the right is every action, with the buttons that do it already. The quick menu has the same screen, with the wheel on the left. The top names what is being set, such as "Hold Circle" or "Quick menu, down right".

The basics are actions too: click, right-click, middle-click, back, Escape, previous and next tab, and minimizing, maximizing, or closing the window. The click action cannot drag. For that, A or RT switches places with the button. Choosing what a button does anyway takes its own action away.

| Gesture | What it costs the usual press |
|---|---|
| Double-tap | One press waits 0.25 s, in case a second follows. Holding the button still drags |
| Hold (0.45 s) | A short press acts on letting go. It takes the place of what holding did, such as Escape on B or the quick menu on Menu |
| Combo | The first button acts when it is let go or held for half a second. View, Menu, B, and LB already do |

- The dialog says what a gesture replaces or delays before it is chosen. All three times can be adjusted.
- LB only has the double tap, since holding it controls windows at once. An extra button that repeats it can have all of them.
- View, Menu, and B keep what holding them does when their tap gets another action.
- A combo is held and pressed in order: hold the first button, then press the others one after the other, such as LB, LT, left stick click, X. The order always matters, a button after the first can come more than once, and those between can be let go. It runs on its last button, and the first one stays ready for the next combo while it is held.
- A combo that a longer one starts with waits 0.4 s, or until the first button is let go. The pause is adjustable.
- A combo wins over what its buttons usually do together, such as LB + X. Any other button keeps working with the first one.
- A combo has up to 16 buttons and a profile up to 500 combos, since profiles can come from other people. **Clear its combos** removes all that start with a button.
- Combos do not run while the on-screen keyboard or a menu is open.
- A press that began before the buttons went to PadShift's window, the keyboard, or a layer is dropped and never runs later.
- Gestures move with the button when it is swapped. A profile can have 256. They are part of codes and files, and someone else's profile asks before it uses your own actions on them.
- X, Y, RB, and the stick clicks have a usual hold, so their tap acts on letting go. The user can give each hold another action. A, the triggers, and the D-pad act at once, since they click, drag, and repeat.
- In PadShift's window, a stick stands for its click.
- No button has a double tap by default, since every single tap would wait for it.

## Touchpad, motion and triggers

What only some controllers have is set on the part it belongs to: press the trigger or the touchpad in the picture. It belongs to the profile, and all of it is off until chosen. Only what the connected controller has is shown.

| Extra | What it does |
|---|---|
| Touchpad | A finger moves the pointer. Press a half of the touchpad in the picture and turn on **Slide to move the pointer**. Its speed is right below |
| Touchpad left / right | On PS4 and PS5 controllers the press is two buttons, by where the finger is: the left half does what A does, the right half what X does, like on a laptop. Each can get its own actions, gestures and combos. A finger that slides on keeps its half. A profile that already used the touchpad as one button keeps that |
| Motion | Turning the controller moves the pointer, only while LT is held. The gyro is off otherwise, since it costs battery |
| How hard to pull | A slider for each trigger, moved with left and right or the mouse. RT gets stiff just before the point where it clicks, LT along its whole way. DualSense only. While its screen is open, pulling RT to feel it presses nothing there. It goes away while PadShift is paused, rests for a game, or ends |

The battery level is shown under the controller's name. At 15 percent a message says so once.

The resistance of RT and LT was tried on a real DualSense and accepted on 2026-12-26. So was moving the pointer with a finger on the touchpad: the owner likes it but keeps it off, as it is by default. The rest was not. The layout of the DualSense's trigger report comes from SDL's test program. If PadShift crashes, a stiff trigger can stay until the controller is turned off.

## Custom controllers

For a controller with paddles, or any that should have a name and profiles of its own: **Menu**, then **Set up ... as your own**. Choose a name and which drawing stands for it. It starts with a copy of the profile in use, and PadShift recognizes it when it connects again.

- Extra buttons are added by pressing the real one: **Add extra buttons** under the drawing, then the paddle or any other button. The controller becomes one of your own with that. **Remove this button** takes it away again.
- Many paddles copy another button inside the controller. PadShift cannot tell those apart, so they do what that button does and cannot be added. One controller can have up to 128 extra buttons, as many as Windows reports.
- Two controllers of the same model without serial numbers share one setup.
- A controller that is not recognized as a gamepad at all does not work yet. It would need a step that asks for each button.
