# Using the interaction lab

The lab exists to find out which way of navigating feels best. It is a test tool, not the product.

## Start and stop

Needs Windows 11 and the .NET 10 SDK. From the repository folder:

```powershell
dotnet run --project PadShift.Lab -c Release
```

| To | Do this |
|---|---|
| Stop or resume PadShift | Hold **View + Menu** for one second, or press **Ctrl + Alt + F12** |
| Hide in the tray | Minimize or close the window. PadShift stays on, next to the clock |
| Bring it back | Click its icon, hold **View**, or start PadShift again |
| Quit | Right-click the icon and choose **Close**. With the controller, move the pointer to the icon and press **X**. `--quit` does the same from a script |
| Show or hide the window | Hold **View** |
| Use PadShift inside a game | Hold **View + Menu**. PadShift is silent there until you do. [What counts as a game](CONTROLS.md#when-padshift-steps-aside) |

The mouse and keyboard always keep working. Stopping, quitting, unplugging the controller, or a crash releases a held click.

If PadShift crashes after it ran for at least a minute, it starts again by itself, in the tray, and says so. `crash.txt` in its folder then holds where in the code it crashed, without messages, texts, or window titles. Nothing is sent. Quitting it, or ending it in the Task Manager, never starts it again.

**If you run Steam:** Steam can also turn the controller into a mouse on the desktop. PadShift says so when it notices, see [When everything happens twice](CONTROLS.md#when-everything-happens-twice).

## Suggested session

1. Turn abilities on or off in the **Movement** widget. To do it without leaving an app, put the action **Movement menu** on a button: up is the magnet, right is slow near items, down is D-pad jumps, left is calibration.
2. Do the same task with different mixes: play a video, change a Windows setting, open a Discord channel, switch windows, resize a window.
3. When something feels wrong, run the action **Mark this moment**, which any button can have. It saves the time, abilities, configuration and timings, so we can discuss it.
4. Change values in the **Pointer** widget. They apply at once and are saved to the current profile within a second. Double-click a slider, or press **X** on it, to reset it. The mark on its line is the default.
5. For every other value, choose **Settings**, **Every single value**. That panel does not take focus from the app you are testing.
6. Choose **New profile** in the list at the top right to try something without changing the current one. The movement menu switches between profiles.

Each controller type has its own profiles, and there is no limit on how many. PadShift recognizes the controller and returns to the profile you last used with that type. Controllers it does not recognize share one set. Create, rename, and delete them in the list at the top right.

All controls are in [CONTROLS.md](CONTROLS.md).

## The PadShift window

The front page is your controller, large, with what every button does beside it. It shows what you press. You can add widgets below it, and pieces and buttons of your own anywhere.

| Part | What it does |
|---|---|
| Controller | Drag an action, or its button, onto another button to swap the two. Buttons that can take it stay lit. Each arrow of the D-pad and each half of a PS4 or PS5 touchpad is a button with its own label. With the controller, drag with RT. The D-pad as a whole and stick directions are picked up with **A** and put down with **A** |
| The words below the controller | Every way of pressing the button you are on: tap, hold, double-tap and combos. A **+** means that nothing is there yet. Click one to change it, or press **A** on the button. They change once the pointer rests on another button, not when it only passes it |
| The eyes | Closed while PadShift is paused. Clicking them does nothing: hold View + Menu for one second, or press Ctrl+Alt+F12 |
| Controller name, top right | Shows another controller type, connected or not |
| Profile name, top right | All profiles of the shown controller type, and which apps use them |
| Movement, a widget | Three abilities to turn on or off, and **Make it yours** for calibration and habits |
| Pointer, a widget | Speed, curve, deadzone, snapping and smoothing. Drag a slider or click its line, or press **A** on it and use left and right. The dot on the curve follows your left stick |
| Profiles, a widget | The same list, always in sight |
| Top left | **Quick menu**, and **Settings** for everything that is not needed every day. L1 and R1 go from one to the next |
| Every menu | A page with the controller beside it. **Back**, at the bottom right, goes to the screen before, like B. From an editor opened while arranging, that is arranging, and from arranging it is where you started it |
| Settings | Everything at once, in groups. Press a row to change it. Color and the pointer values open a slider: change them with left and right, and press again when they are right |

Actions swap between buttons of the same kind: the four face buttons, the two bumpers, the two triggers, the two small middle buttons, or the sticks and D-pad. Drag one onto the other. Press a button to see what each way of pressing it and each of its combos does, next to the actions. Every action is in sight, in groups. **Clear**, or **Y**, takes away what you gave the chosen way of pressing, combo, or place on a wheel. What belongs to one part is set on that part: how hard a trigger is to pull, aiming by tilting on LT, and the touchpad. **Make your own**, among the actions, adds a shortcut, an app, a website, or a script. See [ACTIONS.md](ACTIONS.md). Paddles and other extra buttons, which you add by pressing them, are in one list under the drawing. They repeat a job instead of taking it away.

### Arrange the desk

**Settings**, **Front page** opens a list of front pages. **Default** is the one above. **New front page** makes a copy of the one in use, up to 40, and lets you arrange it at once: that is where you add widgets, buttons and blocks. Your own can be renamed and deleted there. The menus are the same on all of them.

Until beta 24 there was a second page, Classic. Pages made from it are made from Default now: they keep their name, their apps, their buttons, and their widgets, which stand in a row in the same order. The file from before is kept as `layout.classic.json`.

**Use it for some apps** shows a front page only when you come from certain apps, such as a music page after Spotify. Every other app gets the page you chose.

**Take this page apart** makes a copy of Default in which every label, line, switch, and slider is a piece of its own, to move, change, or delete as described below. The original stays as it is. It fits every controller. The description and the small animation of the Movement block are left out, and Profiles stays one block.

**Empty page** in the same list is a page with nothing on it, where you make everything yourself. **New block** while arranging makes a block the same way, which can then stand on any page. You can add text, pictures, moving GIFs, boxes, circles, icons, bars, the controller, sliders for the settings, and the curve of the pointer, up to 200 pieces that are seen at once.

- **By hand:** drag a piece, or drag its corner to resize it. With the controller, Cross picks it up, the D-pad moves it, and holding L1 or R1 resizes it. Triangle deletes it and L3 undoes the last change. Lines show when a piece lines up with another.
- **Several at once:** Square adds a piece to those that are selected. With the mouse, drag a box around them, or hold Shift and click. Shift also starts a box on top of a piece that covers the page. They can be lined up, given the same gaps, and grouped, so that they are selected together from then on. A second click on a group selects one piece in it.
- **Several pages:** **+ Page** adds a page, and **+ Panel** adds something that lies over the page while the rest is dimmed. **Live**, **Opens** makes a piece lead to one of them or back, and Circle always goes back. **Place**, **Seen on** keeps a piece on all pages, such as a menu. The first page is the one that is open at the start.
- **Fills the window:** a box or a picture can lie behind everything, up to the edges of the window in any shape.
- **Colors:** four colors that pieces can share, so that changing one changes all of them.
- **Try it** shows the page for real. **Keep drawing** or Circle goes back to the editor as it was.
- **Copy, Paste:** also from one page or block to another. The keyboard has Ctrl with C, V, D, A, G, Z, and Y, and Delete.
- **Place, Look:** position, size, angle, color, outline, corners, font, opacity, and what is in front.
- **Beside its button:** under **Place**, a text that belongs to a button goes beside that button on every controller. Drag it, and it stays where you put it. **Fit every controller** does the same for the height of the controller.
- **Stays at the edge:** under **Place**, keeps a piece at a side or corner of the window when the window is wider or higher than the page.
- **Ways to press, Button hints:** two pieces from the Default page. One lists the other ways of pressing the selected button, and the other says what the buttons do on the page.
- **Live:** what it does or opens when pressed, which button of the controller it belongs to, the stick it moves with, and what a bar or a slider is for. A piece looks pressed or selected together with its button. **The selected button** stands for whichever is selected on the page. Text can hold `{time}`, `{date}`, `{battery}`, `{controller}`, `{profile}`, `{status}`, `{extras}`, about its button `{symbol}`, `{button}`, `{does}`, `{click}`, `{hold}`, `{double}`, `{combo}`, and `{script:<action ID>}` for the first line of what one of your scripts prints. A script runs again 10 seconds after it ended, and only while its text is on the screen.
- **Effects:** a second color that the first fades to, and its direction. A shadow or glow around a box, circle, bar, or picture. **Visible** makes a piece only appear while something is so, such as the controller being connected. The editor shows it faintly meanwhile.
- **Motion:** how a piece comes in, whether it keeps moving, and what it does when something happens, such as being pressed or the magnet being turned on. It can also play a sound then: one of four from PadShift, or a WAV file of your own up to 3 seconds. What you choose is shown once. **Settings, Sounds** makes them quieter or turns them off, and **Animations** keeps everything still.
- **States:** how it looks while something is so (**On**), while it is selected, and while it is pressed, and how long the change takes.

### Design files

Each page and block is a folder in `designs` with a `design.json` and its pictures. **Open its folder** opens it. PadShift shows a change as soon as you save the file. With a mistake in it, PadShift keeps the last version that worked and names the line. Put a `.ttf` or `.otf` file in the folder to use it as a font. What a file can hold is in `Element`, and `DesignFormat` checks it:

```json
{ "version": 1, "name": "My page", "isPage": true, "width": 1280, "height": 720, "elements": [
  { "id": "clock", "kind": "text", "x": 60, "y": 130, "width": 700, "height": 170, "text": "{time}", "size": 140 },
  { "id": "card", "kind": "box", "x": 60, "y": 420, "width": 260, "height": 150, "round": 34, "color": "#FF5C8A",
    "action": "padshift:start_menu", "selected": { "scale": 106 }, "pressed": { "scale": 94 } }
] }
```

With several pages, the file also has `"sheets": [ { "id": "page-1", "name": "Home" }, { "id": "panel-1", "name": "Volume", "isPanel": true } ]`. A piece names its page in `sheet`, and leads to one with `"opens": "page:page-1"` or `"opens": "Back"`.

A design holds only data. It names actions, and never contains anything that runs. Settings and the pause shortcut are outside of it, so a page that went wrong cannot lock you out.

**Settings**, **Look** has three choices: **Glass** (dark, your wallpaper shines through), **Void** (plain black), and **Light**. **Color** goes with all of them. A page from someone else brings a look of its own. It belongs to that page: choosing another page puts yours back, and choosing the page again brings its look back.

**Front page**, **Share this page** saves the page in use with its skin, its buttons, and what you made on it as one `.padshift` file, and **Add from a file** adds one from someone else as a new page with its own look. Nothing you have is changed, and what your controller does is not in the file. You first see a picture of it, and in full what its buttons do outside PadShift. Those only come along with **Add with them**. A file can hold PadShift's own actions, key combinations, website addresses, and sequences of those. Programs, files, scripts, and font files never travel: they stay on your PC, and their button says that the action is missing until someone sets it up. The checks are in `SharedLookFormat`.

**Add your name** puts a name of your choice in the file. Without it, the file says nothing about who made it. The version counts up by itself each time you save the page to a file.

With PadShift installed, a double-click on a `.padshift` file opens the same screen. If you added an earlier version of that page, you can let the new one take its place: it keeps the name you gave it and the apps you chose it for, but what you changed on the page itself goes away. The switch **Replace the one I have** decides. Buttons and blocks that another page shows stay.

If you share a page you got from someone else, the file also says who made it first, if they gave a name.

A `.padshift` file is a zip with `manifest.json` (name, author, version, who made it first), `theme.json` (the page, its skin, buttons, and actions), a folder in `designs` for each thing you drew, `background.jpg`, and `preview.jpg`, which is only there to look at. Files from beta 13 still open. Beta 13 and older cannot open the new ones.

**Pages in other windows.** A page is drawn for 1280 by 720. **In other windows** says what happens in any other: **Enlarge** shows it as a whole, as large as it fits. **Adapt** lays it out again. Then each piece keeps its distance to the edge you chose for it, or to the middle, and **Grows with the window** lets a piece take what is left. In the file that is `"adapts": true` on the page and `"grows": "wide"`, `"high"` or `"both"` on a piece. Text also follows the text size of whoever uses the page, and headlines get smaller in a low window. A piece can be there only while the window is narrow (below 960 steps) or low (below 560), or only while it is not: that way a page can have two layouts. **See it in other windows** goes through seven shapes and sizes without changing anything. the Default page is made with exactly this.

The name of the profile at the top right opens the same kind of list for profiles.

Everything stays where it is until you choose **Settings**, **Move things around**. While you arrange, each widget is a plain card with its name, and the controller shows no labels.

- **With a mouse, or the left stick and RT:** drag the controller or a card. It snaps to the others. Drag its bottom right corner to resize it.
- **With the D-pad:** **A** picks up a widget and the D-pad moves it, **LB** and **RB** resize it, **Y** hides it, **X** puts it back, and **B** is done. Hidden widgets wait beside **Done**.
- **Nothing can cover anything else.** What you drop on something goes to the nearest free place. On a page made from Default, the widgets stand in a row at the bottom, and the controller gets smaller to make room.
- **Reset** puts everything back. It is there while you arrange.

The layout is the same for all controllers and profiles. **Undo** does not include it.

**How large everything is** is up to you: **Settings**, **Size**. **Everything** goes from 75 to 250 percent, **Text** from 80 to 200 percent on top of that, and **Spacing** has three steps. Compact, Comfortable and Couch are only starting points. Each change shows at once. **Back to normal** undoes all of it. At 100 percent PadShift follows the scaling of Windows and the size of its window. Larger never cuts anything off: there are fewer columns, lists scroll, and the controller gets smaller or goes away. In a small window the labels around the controller go first, since what the selected button does is always below it. Classic and pages that do not adapt are enlarged as a whole, and scroll. The wheel, the keyboard and the notices on the desktop follow Everything and Text together, each enlarged as a whole and never larger than the display. The wheel and the keyboard also have a size of their own on top of that.

PadShift keeps still when **Animations** is off here, or when **Animation effects** is off in the settings of Windows.

While this window is in front and the pointer is on it, the controller moves its focus instead of jumping between targets. The left stick still moves the pointer. Move the pointer off the window to use the desktop and other apps.

**Undo** takes back the last 50 changes made since PadShift started, including a deleted profile. Remapping always swaps two buttons, so no role is ever lost. The stop gesture stays on the real View and Menu buttons and cannot be remapped.

### Your own buttons

**Settings**, **Your buttons**, **New button**, or **New button** while you arrange. Choose what it does, then its shape, color, name and place. It can do everything a controller button can, also your own shortcuts, sequences and scripts.

- Pressing one that acts on an app, such as Copy, first brings the app behind PadShift to the front. Volume and similar work at once.
- They work without a controller too, except for several actions in a row, the wheels and the on-screen keyboard. None works while PadShift is paused.
- A new button appears only on the page you made it on. On the other pages it waits in the bar while you arrange.
- You can have up to 60. They are not part of a profile, so sharing a profile does not share them.

### Profiles for apps

The four squares in the **Profiles** widget choose apps for the current profile. PadShift switches to it when one of them comes to the front.

- A profile with apps is used only in those apps. Everywhere else the general profile is used, which is the last one you chose without apps.
- In PadShift's own window the chosen profile is active, so changes can be felt at once.
- Each controller type has its own choices. An app has one profile per type. **Default** cannot belong to an app.
- Apps are told apart by program file. Several apps that share one program count as one.
- Buttons that are held during a switch keep their meaning until all are let go.
- Shared profiles do not say which apps you use.

### Starting with Windows

**Settings**, **Start with Windows** adds one line to the startup apps of the user, without administrator rights. PadShift then starts next to the clock and does not open its window. The line belongs to the copy of PadShift that wrote it.

### Following Default

A new profile follows **Default**: a change to Default reaches it at once, except where it already has a value of its own. The four squares turn this off, and **See what it changes** lists every difference. Pressing one takes it from Default again.

- Profiles from before this, and profiles from other people, do not follow Default until you turn it on.
- Every profile is still saved complete, so an older build can use it. If an older build saves it, it stops following.
- Swapped buttons count as one thing. If a change does not fit together with the profile's own buttons, its buttons stay as they are.

### Sharing profiles

The arrow in the **Profiles** widget shares the current profile, or adds one, as a code or a file.

- The code is the whole profile. The same profile always gives the same code, and a code always gives that exact profile. Nothing is uploaded, and codes never expire.
- The name is part of the profile, so another name gives another code. The controller type is not: a profile is added to the controller you are looking at.
- Before a profile is added, PadShift lists what it does differently from a new PadShift.
- A profile you already have is not added twice. If only its name is taken, it gets a number.
- A wrong or cut-off code is refused. Values outside the allowed range are limited.
- PadShift tells you when an added profile stays on in games.
- Codes start with `PADSHIFT1`. They leave out default values, so changing a default needs a new prefix. See `ShareCode`.

## Reading the highlight

| Look | Meaning |
|---|---|
| Solid white ring (developer view only) | What the pointer is on, whether the D-pad, the stick or your mouse put it there. Not shown with no ability on, or for your mouse once the controller was unused for a few seconds |
| Dotted ring (developer view only) | The app changed since it was read, or the target is being checked |
| Message starting with **!** | Something was refused or is limited, with the reason |
| Message with closed eyes | PadShift is stopped, or no controller is connected |

Hold **LB** or **View** for a moment to see what the buttons do. Holding **View** also shows which abilities are on. A quick tap shows neither. Hints and messages appear on the display with the pointer.

A refused click means the target moved or changed, so PadShift did not click.

## Measuring the effect on an app

1. Jump to something in the app.
2. Open **Effect on the app being used** in the lab tools and choose **Start**.
3. Keep navigating for about 70 seconds. Discovery turns on and off by itself.

D-pad jumps only work in the rounds with discovery on. Keep moving the pointer and scrolling the same way in both, or the rounds are not comparable.

## Files

Everything is in `%APPDATA%\PadShift`. **Settings**, **Help**, **Your files** opens it. Nothing is sent anywhere. Before 2026-12-30 it was `Documents\PadShift Lab`: that folder is copied once and stays as it was. OneDrive copies Documents to other computers, scripts included, and the ransomware protection of Windows blocks unknown programs there.

| File | Contents |
|---|---|
| `configurations\<controller type>\*.json` | Saved profiles of that controller type |
| `last-used.json` | The general profile of each controller type |
| `apps.json` | Which app uses which profile |
| `rest.json` | The apps where you chose that PadShift rests or stays on |
| `report.txt` | The last report made with **Help**, **Report a problem**. Versions, controller type, timings, and changed settings. No names of apps, windows, files, or profiles |
| `app.json` | The theme, the language, the typing style, the speed of its sticks, and where the keyboard is |
| `view.json` | How large you want everything. Apart from pages and looks, so no page from someone else can change it |
| `languages\*.json` | Languages you added ([how to translate](TRANSLATING.md)) |
| `skins/*.json` | The looks that came with pages from others, one file each, with its picture beside it as a `.jpg` of the same name. Only data. A file that is damaged, or from a newer version, is reported and left as it is. `app.json` says which one is in use |
| `designs\*\design.json` | Pages and blocks you made, one folder each, with their pictures and fonts |
| `layout.json` | Which front page you use, and what you changed on each one: where a block is, its size, and whether it is hidden. Also your own front pages, with their names, and your own buttons. Blocks and pages from a newer version are kept |
| `layout.v1.json` | The file from before there were several front pages, kept as a backup |
| `actions.json`, `scripts` | Your own actions and their scripts |
| `controllers.json` | Controllers you set up: name, drawing, extra buttons, and a hash that recognizes the device. The serial number itself is not saved |
| `*.unreadable` | A profile PadShift could not read. It is kept, not deleted |
| `marks.jsonl` | Moments you marked |
| `habits.json` | What PadShift learned, without names. **Forget what it learned** in **Make it yours** clears it |
| `app-costs.json` | Which apps were slow to read. **Forget slow apps** clears it |

Window titles, typed text, and names of buttons and links are never saved.

## Controller pictures

PadShift knows six controllers: DualSense, DualShock 4, Xbox, Xbox 360, Switch Pro and a pair of Joy-Cons. A DualShock 3 counts as a DualShock 4, and everything else as an Xbox controller. You can set any controller up as your own.

The pictures come from 3D models by others ([credits](CREDITS.md)). In `design/controllers`, `prepare.py` and `polish.py` turn a downloaded model into clean, named parts without logos, `render.py` renders them with Blender, and `pack.py` makes the images and prints the positions for `ControllerArt.cs`. `outline.py` then traces the edge of every button into `outlines.txt`. The view is tilted by 30 degrees, so that the shoulder buttons can be seen. `PAD_TILT` changes the angle.
