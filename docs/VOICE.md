# Voice

Status: planned. Nothing here is built yet.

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

Each has a version, a kind and a size limit. Anything else ends the process.

| To voice | From voice |
|---|---|
| Listen, with a language | Ready, with the version |
| Finish: stop the microphone and give the text | Listening: the microphone is really on |
| Cancel: stop and forget everything | Partial text |
| Close | Final text |
| | Failed, with a reason from a fixed list |

They go through the standard input and output of the process, which no other program can connect to. The mod used a named pipe, which another program of the same user could open first.

## Ownership

- PadShift decides when to listen. Releasing the button, pausing, locking, sleep, a lost controller and a full-screen game all send Cancel or Finish.
- The voice process turns the microphone off by itself after 60 seconds, and ends when PadShift does.
- PadShift ends a process that does not answer in time. The next press starts a new one.
- The model is loaded with the first press and let go after a few minutes without use. Its memory is not part of PadShift's 100 MB, and the user is told how much it takes.

## Privacy and safety

- Listening only while a button is held, with a sign on screen that follows Listening, not the button.
- Sound stays in the memory of the voice process and is cleared after use. Neither sound nor text is saved or logged.
- Speech picks one of the actions that exist, by its whole phrase. It is never run as a command. Two equal matches do nothing. Closing a window and scripts ask first.
- Dictation is not typed into a password field, never presses Enter, and is dropped when another window came to the front.
- Models are downloaded only after the user agrees, from a fixed address, and used only if their SHA-256 is the one in the code.

## Taken from the mod

| Part | Here |
|---|---|
| Own process for speech | Kept |
| Exchangeable speech engine, partial and final text | Kept, adapted |
| Text clean-up | Kept |
| Phrase matching | Whole phrases only. No regular expressions, no "contains" |
| Named pipe, C++ worker, BepInEx settings, Unity screens, voice chat input | Not taken |
