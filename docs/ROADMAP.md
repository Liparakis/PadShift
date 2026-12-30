# Roadmap

Living list of what PadShift has, what is missing, and what comes next. Last updated: 2026-12-29.

**Built** means it works in automated tests and simulated use. **Tried** means the owner used it with a real controller and accepted it. Built is not finished.

## Now

| # | Milestone | Why in this place | State |
|---|---|---|---|
| 1 | Actions of PadShift itself, and the quick menu | Gestures, sequences, menus and later voice all need one set of actions | Built, not tried |
| 2 | Gestures for every button: hold, double tap, recorded combos (built). Action sequences | Closes the largest gap in customization | Built, not tried |
| 3 | Profiles that inherit: factory, personal, category, app | Without it, one change must be repeated in every profile. Best before Workshop | Built, categories not tried |
| 4 | Keyboard: three typing styles and moving it (built), Greek suggestions, copy and paste, text selection, password fields, size | None | Built. The three styles are kept by the owner. The rest is not tried |
| 5 | First start: learn the controls while calibrating | Needs the controls of 1 to 4 to be settled | Removed by the owner on 2026-12-26. Since 2026-12-30 new users get one short line at a time instead, which goes away when ignored |
| 6 | Controller hardware: battery, touchpad, gyro, trigger effects | Optional extras. Every one needs a test on the real device | Built. Trigger resistance, the touchpad and tilt aiming are tried, the rest is not |
| 7 | Release: installer, removal, start with Windows, crash and long-session tests | Last, when formats have settled | Built: an installer without administrator rights, publishing betas and releases from GitHub, optional updates in the app ([RELEASING.md](RELEASING.md)), start with Windows, 8 simulated hours without growing memory. Installing and updating from beta 1 to 3 was tried by the owner, and so was updating to beta 5 across the new package name. The app names everyone whose work is in it and ships their licences. Missing: hours of real use, signing |

Everything in the window can be made larger or smaller, and the Default page adapts to every window and text size: built on 2026-12-29. Looked at in pictures from 800 x 900 to 4K, from 75 to 250 percent, with long translated texts, and with the D-pad reaching everything. The wheel, the keyboard and the notices follow the same size and always fit the display. Not tried: a real television, two displays with different scaling, a real controller.

There is one front page now, Default. Classic was removed by the owner on 2026-12-30, and pages made from it are kept, see [LAB.md](LAB.md). The window was tried with about 20,000 random presses, clicks and keys in all its screens that same day: no crash, and Back always led to the front page. It found that the D-pad could go to something hidden, and that A could then press something else than what was selected. Both are fixed.

What PadShift does to the desktop is tried the same way with every build, on a pretend desktop: random presses, profiles, windows, full-screen apps, sleep and unplugging. Nothing may stay pressed, nothing may go on by itself, and pausing always has to work. Action sequences and typed speech are part of it. It found that the mouse button stayed pressed when a drag with A ended while the quick menu or the window wheel was open. Fixed on 2026-12-30, and 10,000 more runs found nothing else. Sound, listening and scripts are not part of it.

What PadShift draws on the desktop was tried with random use too: on eight display sizes, up to 2.5 times as large, and with words 40 percent longer than in English. Nothing was cut off or outside the display. Words that ran out of their key on the keyboard, or out of the sign for closing a window, get smaller now.

Whole interfaces made by the user have their own plan: [THEMES.md](THEMES.md). All 6 steps are built, and so are opening a file with a double-click, credit for the first maker, and updating an added page. Not tried.

**Feature freeze since 2026-12-30.** Only stability, clarity and what selling needs. What is open for people to test is in [TESTING.md](TESTING.md). Built that day and not tried with real hardware: the warning about double input, the choice to rest by app, the first steps for new users, the report, stopping scripts, and the folder for Steam. A page by a user that costs too much to draw is slowed down by itself. An update that is cut off was tried for real with a small stand-in program, 38 times at different moments: the old or the new version was always whole, and trying again always worked. Damaged packages were refused. A screen reader gets a name for everything that can be pressed in about 30 screens, with the value of switches and sliders. That was read through Windows for the front page, and inside PadShift for the rest. It was not tried with Narrator or by someone who needs it. The wheel and the keyboard on the desktop are drawings and say nothing.

## By area

| Area | Has | Missing |
|---|---|---|
| Navigation | Free pointer, magnet, slow near items, D-pad jumps, hidden and covered items left out. Tried. Selecting text with the D-pad. Not tried | None |
| Customization | Swapping roles, extra buttons, own actions and scripts, gestures, curves, deadzones, trigger points, a reset by holding View + Menu for 5 seconds, choosing what vibrates | None |
| Profiles | Per controller, per app and per kind of app, codes, files, undo, versions, approval of outside actions | None |
| Keyboard | Own keyboard, Windows languages, three typing styles. Tried. English and Greek suggestions, copy and paste, selecting, size, opacity, private in password fields, own words from a file. Not tried | Ready-made lists for more languages |
| Languages | All texts come from one English file. Anyone can add a language as a file, switched in Settings ([TRANSLATING.md](TRANSLATING.md)). Not tried | Translations, right to left |
| Quick menu | Eight directions, flick, hold or stay open, an own menu for each profile and so for each app, a second wheel and any number of own wheels that open from a slice or a button, own size and place | None |
| Windows | Move, resize by edge or corner, snap, maximize, minimize, close, next display, a wheel of open windows | Checks with displays of different scaling |
| Desktop | Media, volume, microphone, screenshot, tabs, clipboard, volume of the app in front, next sound output | None |
| Hardware | Xbox and PlayStation, Switch, own controllers, symbols, hot plugging, rumble, trigger resistance. Tilt aiming is tried (2026-12-27): it feels nice, the owner prefers the stick, so it stays an option that is off. Not tried: battery, vibration in the clicking trigger | None |
| Adapting | Calibration in one minute, habit learning in small steps, both can be undone or turned off, going back to an earlier calibration | None |
| Speed | Reading in small steps, cost memory, pauses when idle or in games, no garbage from readings that change nothing | The developer view goes slightly over 100 MB, and a window that fills a 4K display takes 100 to 108 MB and up to 134. Memory over hours of real use. Chrome, Discord, File Explorer and Windows Settings are measured |
| Reliability | Releases on unplugging, locking and crashes, comes back after a crash (tried with a stand-in program that crashed, not with PadShift itself), one instance, tray. Steam's copy of a controller never takes over from the real one. Says so when an app runs as administrator | Real checks of sleep, the lock screen, Steam Input with a game, an administrator window, and of games and players in front (built on 2026-12-30: games that Windows knows count in a window too, and Plex and other players do not). Two controllers were only tried with virtual ones |

Voice is built, see [VOICE.md](VOICE.md): typing by voice and voice commands, in English. Still to do: start it with a real controller button and type into a real field. The microphone with the installed program was tried on 2026-12-29.

**Custom voice commands**: a phrase of the user's own runs any action, also a script. Built, not tried with a microphone. Running plugins stays out, since PadShift loads no foreign code.

## Not now

Linux and macOS adapters, publishing on Steam, Workshop.

## Waiting for the owner

- Every built-in action was run on the real desktop on 2026-12-27 with a simulated controller, plus CMD, Bash and C# scripts. They work in a text field, Chrome, the desktop, Discord (pointer, volume and mute only) and for windows and sound. It found that no window could be switched to while the Start menu was open, now fixed. Not finished: playback in Spotify and Chrome, and the D-pad on files in a folder.
- Tried on a real DualSense on 2026-12-27: recording and using a combo. Clear, and it works. The second wheel: too many steps for the owner, so it stays an option that nothing opens by default. Selecting text worked in a text field, but not on the text of a page. That is changed, and to be tried again.
- Selecting text, a combo, a double tap, a second wheel and a sequence worked on 2026-12-27 with a simulated controller in a real text window. How they feel is open.
- How the new parts feel on a real controller: sequences, following Default, and everything of milestone 6.
