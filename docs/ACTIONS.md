# Actions

PadShift has actions of its own, such as volume, tabs and copy, with fixed IDs like `padshift:copy`. They are listed in `BuiltInActions`. A shared profile may use all of them, so none can start a program or harm anything. The rest of this page is about the ones the user makes.

# Custom actions

**Status: decided and built in the lab on 2026-12-24, at the owner's request.**

A button can run something the user made: press a key combination, open an app, file or link, run a Cmd, Bash or C# script, or do several of these in a row.

## Decision

1. **Scripts run outside PadShift,** each as its own process, with the same rights as PadShift and never more. PadShift loads no code into itself, so this is not a plugin runtime. A script cannot block the controller or crash PadShift.
2. **A profile stores only an action's ID,** such as `user:action/4f1c...`. Names, paths, links and scripts stay in `actions.json` and `scripts` on this computer. A shared file or code can therefore never carry or start anything new.
3. **IDs are random.** Someone else's profile cannot name your action by guessing. If a profile from outside does contain an ID you have, PadShift lists where they are, on buttons or in the quick menu, and asks before adding it.
4. **An action that is missing here is kept and named "Missing action".** Pressing it only shows a message.

## Wheels

- A wheel holds up to eight actions. It opens from wherever it is put: a button, a slice of the quick menu, a page, or a voice command.
- A slice can be any action, also a script or a sequence, but not another wheel of the user's own, so none can hold itself.
- `actions.json` saves it as the kind `wheel` with eight places, clockwise from the top, and a dash for an empty one. A PadShift from before it does not know that kind, reports the file, and leaves it as it is.

## Sequences

**Do several things in a row** runs up to 32 actions one after the other, with 0.12 s between them and up to 10 s more before any step.

- A step can be any action except the quick menu and another sequence, so none can start itself.
- It goes on when the profile changes, since a step can switch to another app. It stops when PadShift pauses, the controller goes, PadShift's own window takes over, a step is missing on this computer, or its button is pressed again.
- A step that starts a program or a script does not wait until that has finished. Give the next step a wait.
- `actions.json` keeps the steps as IDs, such as `padshift:copy padshift:paste@500`. An older build does not know this kind, so it reports the file and leaves it alone.

## How a press becomes an action

`ControlRemapper` takes the button out of the reading, so its usual job does not happen, and reports the action. `LabSession` raises `ActionRequested`. `LabHost` finds the action, and `ActionRunner` carries it out. Keys are sent at once on the input thread. Everything else starts on another thread.

- The button keeps its role underneath, so removing the action brings it back.
- Actions do not run in PadShift's own window, while PadShift is paused or silent, or while LB or View gives the button another job. The button then does its usual thing. Whether a press runs the action is decided once, when it goes down.
- LB and View run their action on a tap. Holding them still opens their controls.
- While the on-screen keyboard is open, only extra buttons run actions.
- Sticks, and the D-pad as a whole, cannot have an action.
- The stop gesture reads the real buttons, so no action can take it away.

## Limits

- At most 8 scripts run at the same time. There is no time limit, since a script may be meant to keep running.
- **Settings**, **Help**, **Stop running scripts** ends them, with every program they started.
- A script that ends with an error code shows a message. Its output is never logged. "Try it" runs it in a window that shows the output.
- Bash needs Git for Windows. C# needs the .NET 10 SDK, and PadShift says so when there is only the runtime. The first run of a C# script after a change is slow, because it is compiled first.
- Scripts still running when PadShift closes are left running.

## Files

| File | Content |
|---|---|
| `actions.json` | Version 1. ID, name, kind and target of each action. An unreadable file is reported and never replaced |
| `scripts/<id>.cmd`, `.sh`, `.cs` | The scripts. Removing an action keeps its script |
| Profiles | Format 9 adds `secondMenu`, the places of the second wheel. Format 8 adds `combos`: the action ID of each combo by its buttons in order, such as `left_bumper+left_trigger+x`. It replaces `together:a+b`, which is read as both `a+b` and `b+a`. Format 7 adds `gestures`: the action ID of each hold and double tap, such as `hold:x`. Format 6 adds `menu` and PadShift's own actions. Format 4 adds `actions`: the action ID of each button. A profile that has none is still written as format 3, so older builds can read it and share codes stay the same |
