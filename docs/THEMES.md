# Themes

How people make whole interfaces for PadShift, what works today, and what comes next. Asked for by the owner on 2026-12-29.

**The test for all of it:** someone opens PadShift, starts with an empty page, makes a beautiful interface that works with a controller, saves it as one `.padshift` file, and someone else uses it within seconds.

## What works today

| Wish | Today | Missing |
|---|---|---|
| Our own page made with our own editor | The Default page is a `.padshift` file made of the same pieces anyone can use, and fits every controller. It can be taken apart | Its widgets are written in code |
| Editor | Empty page or a copy of ours, dragging, resizing, turning, order, undo, blocks to use again, several pieces at once, groups, guides, copy and paste, several pages and panels, staying at an edge of the window, words that go beside their button on every controller, pages that adapt to the window, and a look at them in seven windows | Rows that wrap by themselves |
| Look | Colors, see-through, fonts, pictures, GIFs, corners, a look for selected, pressed and "on", gradients, shadows, shared colors, motions, short sounds | Text styles to share |
| Function | Every action of PadShift, live texts, sliders for every setting, switches that show what is on, hiding a piece, going to another page, own wheels, a page for some apps | Nothing known |
| `.padshift` file | One packed file with page, skin, buttons, pictures, safe actions, author, version and a picture of it. Sounds too. Checked strictly. Opens with a double-click, names who made it first, and a later version can take the place of the one that was added | Only the first maker is named, not everyone in between |
| Safety | No scripts or programs in a file, new IDs for everything, limits for size and number, a broken file keeps the last good version | Nothing known |

## How it is built

- **One engine.** `DesignView` draws every piece, in the editor, on a page, in a preview and in a block. Nothing is drawn in a second way.
- **A theme is data.** It names actions, settings and live values from fixed lists. There is no formula language and no script in it. When something cannot be made, the list gets longer.
- **The Default page is a theme.** `PadShift.Lab/themes/modern` holds readable files, and building PadShift packs them to `modern.padshift`. It is read like a file from outside. To change the page, change those files.
- **Fitting.** A piece with `fits` gets its place from the drawing of the controller that is shown, see `Fitting`. A piece with `edge` stays at an edge of the window when that has another shape than the page.
- **Adapting.** A page with `adapts` is laid out in the room there is, see `Adapting`: `edge`, `grows`, and the states `Narrow` and `Short`. Then `Fitting` makes the controller smaller until its words fit, and leaves the words out when it would get too small. One step of a page is 1/1280 of an ordinary window, times what the user chose under Size. That choice is in `view.json` and never in a theme. A page with `adapts` or `grows` cannot be opened by beta 19 and older, which say so.
- **Four things stay apart.** A theme (how it looks and what is on it), a skin (colors and background), a controller profile (what the buttons do) and the user's actions. A shared theme brings the first two, and asks before it adds actions. It never touches a profile.
- **What a theme can never replace:** Settings, the editor, and Create + Options to pause. They are written in code and work without any theme. A page that someone made and that cannot be read is not shown, the Default page is shown instead. That one is part of the program, not a file that can go missing, and the tests read it with every build.
- **Motion.** Each motion only depends on the time since it began, see `Motions`. A page is built again after small changes, so `MotionMemory` keeps when each piece came in and reacted, and the motion goes on. Nothing runs while nothing moves, what moves all the time rests while another window is in front, and with animations off nothing moves.
- **Sound.** WAV files up to 3 seconds. A file is never played as it came: `SoundFile` reads the samples, limits how loud they are, and writes them again. Four sounds are made by PadShift itself. Sounds only play while PadShift is in front.
- **Updating a shared page.** Every file of a page has the same `id` and a higher `edition`. `layout.json` remembers both for a page that was added, and which buttons and blocks came with it. When a file has an ID that is there already, the user is asked. Anyone can write any ID, so nothing is ever replaced without that. The new page is added completely before the old one goes. A changed page that is shared again gets an ID of its own.
- **Opening with a double-click.** The installer writes the file type to `HKCU\Software\Classes`, for this user only and without administrator rights, and removes it again. PadShift that is running gets the path through a pipe that only the same user can open. It only leads to the screen that asks.
- **Own wheels.** A wheel is an action of the user, of the kind `wheel`, with the IDs of eight actions or empty places. So every button, page, slice, or phrase can open it, and it is shared like other actions. A wheel holds single actions and sequences, never another wheel, so none can hold itself.
- **Pages for apps.** `layout.json` holds which app or kind of apps has which page. `AppPages` shows it when someone comes from that app, never while a menu is open. It is never part of a shared page, since it tells which apps someone uses.
- **Cost.** A piece is only drawn again when what it shows changes. Hidden windows draw nothing. A page with 200 pieces has to stay below 100 MB of RAM.

## Steps

The format of drawn pages has not been published yet, so it can still change freely. Everything that changes it comes before the next beta that has it.

| # | Step | What it brings | State |
|---|---|---|---|
| 1 | An editor that feels right | Several pieces at once, groups, lining up, guides, copy and paste, redo, gradients, shadows, showing a piece only while something is so | Built, not tried |
| 2 | Whole interfaces | Several pages and panels, going between them, trying it and going on where you were, colors shared by the theme, backgrounds that fill the window | Built, not tried |
| 3 | The packed `.padshift` file | A zip with a manifest: name, author, version, a picture. Files from beta 13 still open | Built, not tried |
| 4 | Our own pages as themes | Sticking to edges, labels that adapt to each controller. The Default page ships as a `.padshift` file. The older page in code, Classic, is gone since 2026-12-30 | Built, not tried |
| 5 | Motion and sound | Appearing, moving, reacting to events, short sounds | Built, not tried |
| 6 | Beyond the front page | Own wheels, pages for one app | Built, not tried |

Workshop comes after step 3 has settled.

## Left out on purpose

- **A timeline for animations, and formulas.** Both make the editor hard for most people. Looks that change into each other, and motions to choose from, cover nearly all of it.
- **Groups inside groups.** A block can be used again, and a group moves together. A tree of parents would need its own screen.
- **HTML and scripts in themes.** Both would run foreign code, and a browser needs more memory than all of PadShift.
- **Restyling Settings and the editor themselves.** They follow the skin. They have to work when everything else is broken.
