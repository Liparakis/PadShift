# Themes

How people make whole interfaces for PadShift, what works today, and what comes next. Asked for by the owner on 2026-12-29.

**The test for all of it:** someone opens PadShift, starts with an empty page, makes a beautiful interface that works with a controller, saves it as one `.padshift` file, and someone else uses it within seconds.

## What works today

| Wish | Today | Missing |
|---|---|---|
| Our own pages made with our own editor | Modern and Classic can be taken apart into pieces that look almost the same | They are still written in code, because they adapt to each controller and pieces do not |
| Editor | Empty page or a copy of ours, dragging, resizing, turning, order, undo, blocks to use again, several pieces at once, groups, guides, copy and paste, several pages and panels | Sticking to an edge |
| Look | Colors, see-through, fonts, pictures, GIFs, corners, a look for selected, pressed and "on", gradients, shadows, shared colors | Motion, sounds, text styles to share |
| Function | Every action of PadShift, live texts, sliders for every setting, switches that show what is on, hiding a piece, going to another page | Pages for one app, own wheels |
| `.padshift` file | One packed file with page, skin, buttons, pictures, safe actions, author, version and a picture of it. Checked strictly | Sounds, credit for the page it was made from, updating one that was added |
| Safety | No scripts or programs in a file, new IDs for everything, limits for size and number, a broken file keeps the last good version | Nothing known |

## How it is built

- **One engine.** `DesignView` draws every piece, in the editor, on a page, in a preview and in a block. Nothing is drawn in a second way.
- **A theme is data.** It names actions, settings and live values from fixed lists. There is no formula language and no script in it. When something cannot be made, the list gets longer.
- **Four things stay apart.** A theme (how it looks and what is on it), a skin (colors and background), a controller profile (what the buttons do) and the user's actions. A shared theme brings the first two, and asks before it adds actions. It never touches a profile.
- **What a theme can never replace:** Settings, the editor, and Create + Options to pause. They are written in code and work without any theme. If a theme cannot be read, Classic is shown.
- **Cost.** A piece is only drawn again when what it shows changes. Hidden windows draw nothing. A page with 200 pieces has to stay below 100 MB of RAM.

## Steps

The format of drawn pages has not been published yet, so it can still change freely. Everything that changes it comes before the next beta that has it.

| # | Step | What it brings | State |
|---|---|---|---|
| 1 | An editor that feels right | Several pieces at once, groups, lining up, guides, copy and paste, redo, gradients, shadows, showing a piece only while something is so | Built, not tried |
| 2 | Whole interfaces | Several pages and panels, going between them, trying it and going on where you were, colors shared by the theme, backgrounds that fill the window | Built, not tried |
| 3 | The packed `.padshift` file | A zip with a manifest: name, author, version, a picture. Files from beta 13 still open | Built, not tried |
| 4 | Our own pages as themes | Sticking to edges, labels that adapt to each controller. Modern ships as a `.padshift` file. Classic stays in code as the way back | Next |
| 5 | Motion and sound | Appearing, reacting to events, short sounds | |
| 6 | Beyond the front page | Own wheels, pages for one app | |

Workshop comes after step 3 has settled.

## Left out on purpose

- **A timeline for animations, and formulas.** Both make the editor hard for most people. Looks that change into each other, and motions to choose from, cover nearly all of it.
- **Groups inside groups.** A block can be used again, and a group moves together. A tree of parents would need its own screen.
- **HTML and scripts in themes.** Both would run foreign code, and a browser needs more memory than all of PadShift.
- **Restyling Settings and the editor themselves.** They follow the skin. They have to work when everything else is broken.
