# Actions

PadShift has actions of its own, such as volume, tabs and copy, with fixed IDs like `padshift:copy`. They are listed in `BuiltInActions`. A shared profile may use all of them, so none can start a program or harm anything. The rest of this page is about the ones the user makes.

# Custom actions

**Status: decided and built in the lab on 2026-12-24, at the owner's request.**

A button can run something the user made: press a key combination, open an app, file or link, or run a Cmd, Bash or C# script.

## Decision

1. **Scripts run outside PadShift,** each as its own process, with the same rights as PadShift and never more. PadShift loads no code into itself, so this is not a plugin runtime. A script cannot block the controller or crash PadShift.
2. **A profile stores only an action's ID,** such as `user:action/4f1c...`. Names, paths, links and scripts stay in `actions.json` and `scripts` on this computer. A shared file or code can therefore never carry or start anything new.
3. **IDs are random.** Someone else's profile cannot name your action by guessing. If a profile from outside does contain an ID you have, PadShift lists where they are, on buttons or in the quick menu, and asks before adding it.
4. **An action that is missing here is kept and named "Missing action".** Pressing it only shows a message.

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
- A script that ends with an error code shows a message. Its output is never logged. "Try it" runs it in a window that shows the output.
- Bash needs Git for Windows. C# needs the .NET 10 SDK. The first run of a C# script after a change is slow, because it is compiled first.
- Scripts still running when PadShift closes are left running.

## Files

| File | Content |
|---|---|
| `actions.json` | Version 1. ID, name, kind and target of each action. An unreadable file is reported and never replaced |
| `scripts/<id>.cmd`, `.sh`, `.cs` | The scripts. Removing an action keeps its script |
| Profiles | Format 8 adds `combos`: the action ID of each combo by its buttons in order, such as `left_bumper+left_trigger+x`. It replaces `together:a+b`, which is read as both `a+b` and `b+a`. Format 7 adds `gestures`: the action ID of each hold and double tap, such as `hold:x`. Format 6 adds `menu` and PadShift's own actions. Format 4 adds `actions`: the action ID of each button. A profile that has none is still written as format 3, so older builds can read it and share codes stay the same |
