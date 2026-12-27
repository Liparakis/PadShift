# Voice

Status: built, not tried with a real button and microphone together.

Two actions use it: `padshift:dictate` types what is said, `padshift:voice_command` runs the action with that name. No button has them from the start. English only for now.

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
| Listen | Listening: the microphone is really on |
| FinishAfterSilence: the button was only tapped, so stop once the user stops talking | Thinking: the microphone is off |
| Finish: stop the microphone and give the text | Final text |
| Cancel: stop and forget everything | Failed, with a reason from a fixed list |

They go through two anonymous pipes that the process inherits, which no other program can connect to. Not through its standard output, since the speech engines may print there. The mod used a named pipe, which another program of the same user could open first.

## Ownership

- PadShift decides when to listen. Letting go of the button sends Finish. Pausing, a lost controller and a full-screen game send Cancel.
- The voice process turns the microphone off by itself after 60 seconds, and ends when PadShift does.
- PadShift ends a process that does not answer within 30 seconds. The next press starts a new one.
- The process and its model start with the first press and end after 10 minutes without use. Five seconds after a sentence it rests: Windows gets nearly all of its physical memory back.
- `OutsideRequests` in Core tells whether the buttons that started an action are still held. Core does not know what for.

## Engine

NVIDIA Parakeet TDT 0.6b v3 (int8), on the processor. It was compared with Whisper large v3 turbo on 12 sentences of the owner. In English both had 1 wrong word of 49, but Whisper needs a graphics card. In Greek Parakeet had 24 wrong words of 41 and Whisper 7, so another language means another engine. `ISpeechEngine` is the place for it.

It was first used through sherpa-onnx. Now `ParakeetEngine` calls ONNX Runtime directly, since that alone gives control over these:

| What | Why |
|---|---|
| `OnnxModel.Prepare` writes the model again, once after the download, with its weights arranged for this processor | They are mapped from the disk instead of copied into memory |
| Threads do not spin while they wait, one for each core | They used more than half of the processor time |
| The model is read ahead while it opens, and tried once with silence | The first sentence is as fast as the others |
| One buffer each for sound and features, made once, cleared after use | Nothing is created while working out a sentence, except the text |
| The memory pool of ONNX Runtime is off | It kept 130 MB for later |

Measured on 2026-12-27 on a Ryzen 7 5700X, median of three runs in turns, with six English sentences of a computer voice:

| | sherpa-onnx | Directly |
|---|---|---|
| Time for a sentence, usual and slowest 5% | 212 and 285 ms | 151 and 199 ms |
| Processor time for a sentence | 916 ms | 626 ms |
| Opening the model, when Windows still has the file and when not | 1.6 and 2.0 s | 1.3 and 1.9 s |
| Reserved memory | 834 MB | 53 MB |
| Physical memory, just after a sentence and at rest | 835 and 835 MB | 670 and 6 MB, nearly all of it the mapped file |
| Created for each sentence | 2.1 KB | 0.3 KB |
| Voice program, download and installed | 22 and 65 MB with Whisper | 6.4 and 18 MB |
| Model on the disk | 671 MB | 1.2 GB |
| Wrong words, 40 sentences without and with noise | 3 and 4 of 273 | 0 and 1 of 273 |

**The language makes no difference.** The same benchmark in C++, in C# and in C# compiled ahead of time took the same time, since ONNX Runtime does nearly all the work (medians 183, 186 and 169 ms, less than the difference between runs of one). C++ saved 8 MB of memory and 20 ms at the start, which passes while the user talks.

Not done: a model with 4-bit weights would halve the download and the file. It has to be made from the original and put online by us, and its accuracy checked.

## Downloads

Nothing of this is in PadShift's own download. In Settings, Voice, the user downloads the voice program and the model, 677 MB together. Preparing the model takes a few seconds and 1.2 GB of memory for a moment. The download is deleted then. `release.ps1` packs the program and writes its address, size and SHA-256 into PadShift, so each version only starts the program it was built with. After an update of PadShift, someone who has voice gets the new program, 6 MB, without being asked again. All of it is in `%LOCALAPPDATA%\PadShift Voice`, and goes when PadShift is uninstalled.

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
