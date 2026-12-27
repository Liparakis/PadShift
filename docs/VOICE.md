# Voice

Status: built, not tried with a real button and microphone together.

Two actions use it: `padshift:dictate` types what is said, `padshift:voice_command` runs the action with that name. No button has them from the start.

Voice comes from the owner's VoiceTranscription project, a mod for Hollow Knight: Silksong. The owner wrote all of it and allows its use in PadShift. That repository stays separate. PadShift never references it, and code taken from it is adapted here once.

## The boundary

Voice runs in a process of its own. Only messages cross between it and PadShift, never sound, objects or callbacks.

| Package | What it does | May use |
|---|---|---|
| `PadShift.Voice` | The messages, and finding the action for a spoken phrase. No Windows, microphone or speech engine | Nothing of PadShift |
| `PadShift.Platform.Windows.Voice` | The voice process: microphone, speech engine, model | `PadShift.Voice` only |
| `PadShift.Platform.Windows` | Starts and stops that process, and passes messages on | `PadShift.Core`, `PadShift.Voice` |
| `PadShift.Lab` | Joins both sides | All but the voice process |

- `PadShift.Core` knows nothing of voice. It gets an action request or text to type, as from a button.
- The speech engine is a dependency of the voice process only. Without that process PadShift works the same.
- An architecture test holds these directions.

## Messages

Length first, then JSON, at most 64 KB. Anything else ends the process.

| To voice | From voice |
|---|---|
| Listen, with a language and names it may hear | Listening: the microphone is really on |
| FinishAfterSilence: the button was only tapped, so stop once the user stops talking | Thinking: the microphone is off |
| Finish: stop the microphone and give the text | Final text |
| Cancel: stop and forget everything | Failed, with a reason from a fixed list |

They go through two anonymous pipes that the process inherits, which no other program can connect to. Not through its standard output, since the speech engines may print there. The mod used a named pipe, which another program of the same user could open first.

## Ownership

- PadShift decides when to listen. Letting go of the button sends Finish. Pausing, a lost controller and a full-screen game send Cancel.
- The voice process turns the microphone off by itself after 60 seconds, and ends when PadShift does.
- PadShift ends a process that does not answer within 30 seconds. The next press starts a new one.
- The process and its model start with the first press and end after 3 minutes without use. Their memory is not part of PadShift's 100 MB, and the user is told how much it takes.
- `OutsideRequests` in Core tells whether the buttons that started an action are still held. Core does not know what for.

## Engines

Chosen by comparing both on 12 sentences that the owner recorded, on a Ryzen 7 5700X with an RX 6700 XT. One speaker and few sentences, so this is a choice and not a benchmark.

| | Wrong words, English | Wrong words, Greek | Time for a sentence | Memory |
|---|---|---|---|---|
| Parakeet v3, int8, processor | 1 of 49 | 24 of 41 | 0.15 s | 835 MB |
| Whisper large v3 turbo, q5, graphics card | 1 of 49 | 7 of 41, or 3 with the names of actions as hints | 0.4 s | 885 MB, up to 1.7 GB for a moment |

So English uses Parakeet and Greek uses Whisper. Without a graphics card Whisper needed 11 seconds for a short sentence, so Greek is not usable there.

## Downloads

Nothing of this is in PadShift's own download. In Settings, Voice, the user downloads a language: the voice program once, and the model of that language. `release.ps1` packs the program and writes its address, size and SHA-256 into PadShift, so each version only starts the program it was built with. It goes to `%LOCALAPPDATA%\PadShift Voice`, and goes when PadShift is uninstalled.

## Privacy and safety

- Listening only from a press of the button: while it is held, or after a tap until the user stops talking, for those who cannot hold it. A sign on screen follows Listening, not the button.
- Sound stays in the memory of the voice process and is cleared after use. Neither sound nor text is saved or logged.
- Speech picks one of the actions that exist, by its whole phrase. It is never run as a command. Two equal matches do nothing. Closing a window, scripts and sequences ask first: the same button has to be pressed again within 8 seconds.
- Dictation is not typed into a password field, never presses Enter, and is dropped when another window came to the front.
- Models are downloaded only after the user agrees, from a fixed address, and used only if their SHA-256 is the one in the code.

## Taken from the mod

| Part | Here |
|---|---|
| Own process for speech | Kept |
| Exchangeable speech engine | Kept, adapted |
| Text clean-up | Kept |
| Phrase matching | Whole phrases only. No regular expressions, no "contains" |
| Named pipe, C++ worker, BepInEx settings, Unity screens, voice chat input | Not taken |
