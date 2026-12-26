# Roadmap

Living list of what PadShift has, what is missing, and what comes next. Last updated: 2026-12-26.

**Built** means it works in automated tests and simulated use. **Tried** means the owner used it with a real controller and accepted it. Built is not finished.

## Now

| # | Milestone | Why in this place | State |
|---|---|---|---|
| 1 | Actions of PadShift itself, and the quick menu | Gestures, sequences, menus and later voice all need one set of actions | Built, not tried |
| 2 | Gestures for every button: hold, double tap, recorded combos (built). Action sequences | Closes the largest gap in customization | Built, not tried |
| 3 | Profiles that inherit: factory, personal, category, app | Without it, one change must be repeated in every profile. Best before Workshop | Built, except categories. One profile can already belong to many apps |
| 4 | Keyboard: three typing styles and moving it (built), Greek suggestions, copy and paste, text selection, password fields, size | None | Built. The three styles are kept by the owner. The rest is not tried |
| 5 | First start: learn the controls while calibrating | Needs the controls of 1 to 4 to be settled | Removed by the owner on 2026-12-26. The calibration stays |
| 6 | Controller hardware: battery, touchpad, gyro, trigger effects | Optional extras. Every one needs a test on the real device | Built, none tried on a real controller. Vibration in the triggers is missing |
| 7 | Release: installer, removal, start with Windows, crash and long-session tests | Last, when formats have settled | Built: `release.ps1` makes a folder that needs no .NET and no installer, start with Windows, 8 simulated hours without growing memory. Missing: hours of real use, signing |

## By area

| Area | Has | Missing |
|---|---|---|
| Navigation | Free pointer, magnet, slow near items, D-pad jumps, hidden and covered items left out. Tried | Selecting text without the keyboard |
| Customization | Swapping roles, extra buttons, own actions and scripts, gestures, curves, deadzones, trigger points, a reset by holding View + Menu for 5 seconds | Rumble per event |
| Profiles | Per controller and per app, codes, files, undo, versions, approval of outside actions | Categories of apps |
| Keyboard | Own keyboard, Windows languages, three typing styles. Tried. English and Greek suggestions, copy and paste, selecting, size, opacity, private in password fields. Not tried | More languages for suggestions |
| Quick menu | Eight directions, flick, hold or stay open, an own menu for each profile and so for each app | Menus inside menus. Own size and place |
| Windows | Move, resize by edge or corner, snap, maximize, minimize, close, next display, a wheel of open windows | Checks with displays of different scaling |
| Desktop | Media, volume, microphone, screenshot, tabs, clipboard, volume of the app in front | Choosing the sound output |
| Hardware | Xbox and PlayStation, Switch, own controllers, symbols, hot plugging, rumble. Not tried: battery, touchpad, gyro, trigger resistance | Vibration in the triggers |
| Adapting | Calibration in one minute, habit learning in small steps, both can be undone or turned off, going back to an earlier calibration | None |
| Speed | Reading in small steps, cost memory, pauses when idle or in games | Memory over hours of real use, Chrome pages with very long flat lists, effect on the read app after the changes of December |
| Reliability | Releases on unplugging and crashes, one instance, tray | Checks of sleep, lock screen, Steam Input, two controllers, administrator windows |

## Not now

Voice (last, with the owner's transcription project), Linux and macOS adapters, publishing on Steam, Workshop.

## Waiting for the owner

- Whether the wheel of open windows gets a button by default.
- How the new parts feel on a real controller: sequences, following Default, and everything of milestone 6.
