# Toneko, a Kawaii Music Player

**English** • [한국어](README.ko.md) • [日本語](README.ja.md)

Toneko is a music player for Windows and Mac that shows you what you are hearing. The beat, key, loudness, waveform and spectrogram of the current track are all on one screen, moving with the music.

**[Download the latest version](https://github.com/szszszszsen/toneko/releases/latest)** • [Manual (Korean)](설명서.txt) • [Report a bug](#found-a-bug)

![Toneko Pink](docs/pink.png)

## What it does

**Plays your files as they are**
- Plays the original file directly, with no gap between consecutive tracks.
- On Windows: the default device, a device in exclusive mode, or ASIO. On a Mac: the system default or a device you choose.
- mp3, wav, flac, ogg, opus, m4a, aac, aiff, wma, ape, wv, tta, mka, and m3u/m3u8 playlists.
- Missing or broken files are marked in the playlist and skipped.

**Shows the music**
- **Beat:** finds the tempo, the first beat of the bar and the key, and follows tempo changes inside a track. If it gets one wrong, fix it with a button; the fix is remembered for that track.
- **Meters:** waveform, scope, spectrum, stereo vector, VU, LUFS, true peak and RMS max.
- **Spectrogram:** with bar numbers and the note name of the loudest bass.
- **Playlist columns** for the key and BPM of each track.

**Shapes the sound, only if you want it to**
- 7-band equalizer with presets, crossfeed for headphones, and stereo width.
- An effect rack with five slots for your own 64-bit VST and VST3 effects. Plug-ins run in a separate program, so if one crashes the music goes on.
- A limiter with true peak limiting, or a clipper from soft to hard, with a meter that shows the reduction.
- Everything is off at first, and the sound is untouched while it is off.

**Fits your screen**
- 18 themes: seven Basic and eleven Special ones.
- The layout follows the shape of the window. Drag the gap between two sections to resize them.
- Settings and the effect rack float above the player, so you can leave them open while you use it.

Tempo, key and kick detection are estimates and can be wrong.

## Themes

| Mint Black | Studio Blue |
|---|---|
| ![Mint Black](docs/mint.png) | ![Studio Blue](docs/blue.png) |

Three of the Special themes:

| Respect | Unattended |
|---|---|
| ![Respect](docs/respect.jpg) | ![Unattended](docs/unattended.jpg) |

| Umbra |
|---|
| ![Umbra](docs/umbra.jpg) |

## Install

### Windows

Requires 64-bit Windows 10 or later and about 250 MB of free space.

1. Download `Toneko-Setup.exe` from the [latest release](https://github.com/szszszszsen/toneko/releases/latest).
2. Run it and press **Install**. No administrator rights needed.
3. If Windows shows "Windows protected your PC", choose **More info > Run anyway**. It appears because the program is not signed.

### Mac

Requires macOS 12 or later. The same file works on Apple silicon and Intel.

1. Download `Toneko-Mac.zip` from the [latest release](https://github.com/szszszszsen/toneko/releases/latest) and unzip it.
2. Move `Toneko.app` to the Applications folder, then open it from there.
3. macOS blocks it the first time because it is not signed by a registered Apple developer. Press **Done**, then choose **Open Anyway** next to Toneko in **System Settings > Privacy & Security**.

Then drop music files or folders on the window and double-click a track.

## Shortcuts

The defaults are close to foobar2000 and can be changed in **Settings > Shortcuts**. On a Mac, press Cmd instead of Ctrl.

| Input | Action |
|---|---|
| Double-click, Enter | Play |
| Space | Play / pause |
| Z / X / C / V / Shift+V | Stop / pause / play / next / previous |
| ← → | Move 5 s |
| Numpad 4 / 6 | Move 10 s (Ctrl: 1 min) |
| + −, wheel over the volume slider | Volume |
| Ctrl+F, F3 | Search |
| Ctrl+O | Open (replaces the playlist) |
| Ctrl+N / Ctrl+S | New playlist / save playlist |
| Ctrl+Tab / Ctrl+Shift+Tab | Next / previous playlist |
| Ctrl+Z / Ctrl+Y | Undo / redo |
| Delete | Remove from the playlist (the file stays) |
| [ / ] | Move the first beat of the bar one beat earlier / later (Shift: 1/16 bar) |
| F11 / Alt+A | Full screen / always on top |
| Ctrl+E | Effect rack |
| Ctrl+P | Settings |

## Your files and privacy

- Toneko never copies or changes your music files. It only remembers where they are.
- Playlists, analysis results and settings are kept in `%LOCALAPPDATA%\Programs\Toneko` on Windows and `~/Library/Application Support/Toneko` on a Mac.
- The only thing it asks the internet for is the latest version number on GitHub, to tell you once when a new version is out. It never downloads anything by itself. Turn it off in **Settings > General > New version alerts**.

## Found a bug?

Please tell me on Twitter (X): **[@senjou_sz](https://x.com/senjou_sz)**

It helps to include your Toneko version, Windows or Mac, what you were doing, and a screenshot if you have one.

## How the engine is built

Toneko is several small programs instead of one. The window only draws. Sound and analysis run behind it, so a slow analysis or a crashing plug-in does not take the player down with it.

```mermaid
flowchart LR
    W["Window<br/>ui/ (C#)"] <-->|"HTTP, this computer only"| E["Engine<br/>engine-rs/ (Rust)"]
    E <-->|"one line of JSON at a time"| A["Analysis worker<br/>closes when idle"]
    E <-->|"shared memory"| R["Toneko Rack<br/>your plug-ins"]
    E --> D["Audio device"]
```

| Program | What it does |
|---|---|
| **Window** | Draws everything and handles the mouse, keyboard and playlists. It starts the engine, and the engine ends when the window closes. |
| **Engine** | Plays music and keeps the library. It runs a small server that only this computer can reach, and the window talks to it there. |
| **Analysis worker** | A second copy of the engine that reads and analyses tracks. It closes when there is nothing to do and gives its memory back. If a broken file crashes it, playback goes on. |
| **Toneko Rack** | Runs the plug-ins. It starts only when the effect rack is on and has something in it. If a plug-in crashes it, the music goes on without the plug-ins while the engine starts it again and leaves the one that crashed out. |

**From file to speaker**

```
file → decode (FFmpeg) → resample if needed (soxr) → about 2 s of buffer
     → equalizer → crossfeed → stereo width → effect rack → limiter or clipper → device
```

- One thread decodes ahead while another hands the sound to the output. When the next track is known, it is decoded straight after the current one, so there is no gap.
- The equalizer, the effect rack and the limiter all work on sound read ahead of time, so turning them on does not put the picture out of step with the sound.
- Anything that is off is skipped. With the volume at 100% and everything off, the output stage does not change the samples.

**From file to screen**

1. The track starts playing right away. Meanwhile the worker measures loudness, key, tempo, beats and the spectrogram.
2. Tempo is estimated from the whole track, then the beat positions and the first beat of the bar are found. A separate step corrects them only when there is a clear tempo change.
3. Kick drums are found by a few small neural networks that are part of the program.
4. Results are compressed and saved, so the next time the track opens with everything filled in.

**Windows and Mac share most of the code**

| | Windows | Mac |
|---|---|---|
| Screen code | `ui/` | the same `ui/` |
| Drawing | Direct2D, DirectWrite | Skia on Metal (`mac/ui/skia.cs`) |
| Playback, analysis, library | `engine-rs/src/` | the same `engine-rs/src/` |
| Sound output | WASAPI, ASIO (`output.cs`) | Core Audio (`native_mac.rs`) |
| Sound processing | `dsp.cs` | `sound.rs` (the same calculations in Rust) |
| Effect rack program | `vst.cs` | `engine-rs/src/host/` |

<details>
<summary>Files in <code>engine-rs/src/</code></summary>

| File | What it does |
|---|---|
| `main.rs`, `server.rs`, `http.rs` | Start-up, the library and settings, and the server the window talks to |
| `engine.rs` | Playback: decoding ahead, buffering, moving on to the next track |
| `av.rs` | Opening and decoding files with FFmpeg |
| `worker.rs`, `analyze.rs`, `num.rs` | The analysis worker, loudness, key and spectrogram |
| `beats.rs`, `turns.rs` | Tempo, beats and first beat; tempo changes inside a track |
| `kicks.rs` | Kick drums |
| `store.rs` | Saving and reading analysis results |
| `rack.rs`, `ahead.rs`, `link.rs` | Managing the rack, its sound path, and the shared memory |
| `native.rs`, `native_mac.rs`, `sound.rs` | Sound output |

</details>

## Build from source

**Windows:** you need [Rust](https://rustup.rs/) and Visual Studio Build Tools (C++).

```powershell
.\build-rust.ps1
.\Toneko-rust\Toneko.exe
```

`build-setup.ps1` then makes the installer, and `install.ps1` installs your build on this PC.

**Mac:** you need an Apple silicon Mac with Xcode Command Line Tools, Rust, the .NET 10 SDK and nasm.

```bash
bash mac/build.sh arm64
bash mac/build.sh x86_64
bash mac/app.sh
```

This makes `mac/out/Toneko.app`. `.github/workflows/mac.yml` does the same on GitHub and also runs the tests.

Code comments are in Korean. The `*.py` files and `build.ps1` are the Python engine used up to 1.7.2, kept for reference.

## License

Toneko is licensed under [GPL-3.0](LICENSE). The open-source components it uses, and their licenses, are listed in [THIRD-PARTY.txt](THIRD-PARTY.txt). ASIO and VST are trademarks of Steinberg Media Technologies GmbH.

Made by [senjou](https://x.com/senjou_sz)
