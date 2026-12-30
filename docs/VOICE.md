# Voice

Status: built. On 2026-12-29 the installed program of beta 20 heard two short recordings from a real microphone: one gave a text, the silent one "nothing heard". Not tried: started with a real controller button, typing into a real field.

Two actions use it: `padshift:dictate` types what is said, `padshift:voice_command` runs the action with that name. No button has them from the start. English only for now.

Voice comes from the owner's VoiceTranscription project, a mod for Hollow Knight: Silksong. The owner wrote all of it and allows its use in PadShift. That repository stays separate. PadShift never references it, and code taken from it is adapted here once.

## Commands of the user's own

**Settings, Voice, Your voice commands** gives a phrase of the user's own to any action: one of PadShift, a key combination, an app, a website, a sequence, a wheel, or a CMD, Bash, or C# script.

- What is said only chooses an action. It is never run as text, and only a whole phrase counts.
- They come before what PadShift understands by itself, so "copy" can mean something else. Two that sound the same are refused.
- A command does nothing when another window came to the front while it was spoken.
- Closing a window, a script, and a sequence ask first: the voice button has to be pressed again within 8 seconds.
- They lie in `phrases.json`, version 1, as the phrase and the ID of its action. They are never part of a shared page or profile. A file that cannot be read is reported and kept as it is.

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

They go through two anonymous pipes that the process inherits, which no other program can connect to. 

## Ownership

- PadShift decides when to listen. Letting go of the button sends Finish. Pausing, a lost controller and a full-screen game send Cancel.
- The voice process turns the microphone off by itself after 60 seconds, and ends when PadShift does.
- Silence is told from talking by comparing with the quietest moment so far, since microphones differ a lot in how loud they are. Only synthetic speech was tried: made 20 times quieter, all 20 sentences are heard, where fixed levels heard none.
- The user chooses the microphone in Settings, Voice. PadShift writes what Windows calls it to `microphone.txt` beside the model, and the voice process reads that each time it starts to listen. Without a choice it is the default of Windows. A chosen one that is not connected is an error with its own message, never replaced by another silently. The microphone of a DualSense is only there with a cable, since Windows does not get it over Bluetooth.
- PadShift ends a process that does not answer within 30 seconds. The next press starts a new one.
- The process and its model start with the first press and end after 10 minutes without use, or after 1 when it uses the graphics card, whose memory games need. Five seconds after a sentence it rests: Windows gets nearly all of its physical memory back.
- `OutsideRequests` in Core tells whether the buttons that started an action are still held. Core does not know what for.

## Engine

NVIDIA Parakeet TDT 0.6b v3 (int8), on the processor. It was compared with Whisper large v3 turbo on 12 sentences of the owner. In English both had 1 wrong word of 49, but Whisper needs a graphics card. In Greek Parakeet had 24 wrong words of 41 and Whisper 7, so another language means another engine. `ISpeechEngine` is the place for it.

`ParakeetEngine` calls ONNX Runtime directly. The usual library for this, sherpa-onnx, needed 834 MB and 212 ms for a sentence. Direct calls give control over these:

| What | Why |
|---|---|
| `OnnxModel.Prepare` writes the model again, once after the download, with its weights arranged for this processor | They are mapped from the disk instead of copied into memory. It takes 1.2 GB instead of 671 MB on the disk |
| Threads do not spin while they wait, one for each core | They used more than half of the processor time |
| The model is read ahead while it opens, and tried once with silence | The first sentence is as fast as the others |
| One buffer each for sound and features, made once, cleared after use | Nothing is created while working out a sentence, except the text |
| The memory pool of ONNX Runtime is off | It kept 130 MB for later |

`onnxruntime.dll` comes from the package `org.k2fsa.sherpa.onnx.runtime.win-x64`, which has the smallest build of it. Nothing else of that package is shipped.

**The language makes no difference.** The same benchmark in C++, in C# and in C# compiled ahead of time took the same time, since ONNX Runtime, itself C++, does nearly all the work.

**Working ahead.** At each pause of 0.4 seconds, `VoiceSession` works out what was said so far while the user goes on. If that was at least 5 seconds and ends with a full stop, question or exclamation mark, it is kept. Otherwise it is worked out again together with what follows, since the engine understands more with more context. At the end only the last bit is left. A dictation of 32 seconds with pauses made the user wait 1.7 seconds before, and none afterwards, since it was ready already.

### On the graphics card

Voice runs on the processor unless the user picks a graphics card in Settings, Voice. Every card Windows knows is offered by name, built in or not. Measured on 2026-12-27 on a Ryzen 7 5700X and a Radeon RX 6700 XT, with six English sentences of a computer voice:

| | Processor | Graphics card |
|---|---|---|
| Time for a sentence, usual and slowest 5% | 146 and 193 ms | 72 and 78 ms |
| Processor time for a sentence | 684 ms | 23 ms |
| Opening the model | 2.4 s | 3.0 s |
| Reserved memory of the process | 53 MB | 1.4 GB |
| Physical memory just after a sentence, and at rest | 670 and 6 MB, nearly all of it the mapped file | 190 MB just after, at rest not measured |
| Memory of the graphics card | none | 1.3 GB |
| More on the disk | | 1.2 GB |
| Wrong words, 40 sentences without and with noise | 0 and 1 of 273 | 0 and 1 of 273 |

- Only the encoder runs there. The rest takes a few milliseconds on the processor.
- The 8-bit model is slower on a graphics card than on the processor (341 ms). `GraphicsModel` writes its weights as 16-bit floating point numbers, out of the prepared model, so nothing more is downloaded. It takes about 6 seconds.
- A graphics card sets itself up again for each new length of sound, which took 200 ms. So sound is filled up to 10, 20 or 60 seconds.
- **It uses the ONNX Runtime and DirectML of Windows**, which work with every maker of graphics cards and add nothing to the download. Windows has them for its own API for models and does not promise that apps can call them directly. So it is tried before it is switched on, and when it stops working later, the user is told to choose another. It is never replaced by the processor silently. If an update of Windows breaks it, the package `Microsoft.ML.OnnxRuntime.DirectML` does the same for a larger download.
- The chosen card is remembered by its maker and model (`graphics/card.txt`), since its place in the list of Windows changes with the main screen. Two cards of the same model count as one. A card that is gone counts as one that stopped working.
- Not tried: graphics cards of Intel and NVIDIA, built-in ones, computers with two, and the effect on a running game.

### Not done

A model with 4-bit weights would halve the download and the file. It has to be made from the original and put online by us, and its accuracy checked.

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
