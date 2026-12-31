# Toneko, a Kawaii Music Player

A Windows music player that shows the beat, key, loudness and spectrogram of what you are playing, on one screen.

[Download](https://github.com/szszszszsen/toneko/releases/latest) • [한국어](README.ko.md) • [Manual (Korean)](설명서.txt)

![Toneko Pink](docs/pink.png)

## Install

1. Download `Toneko-Setup.exe` from the [latest release](https://github.com/szszszszsen/toneko/releases/latest).
2. Run it and press **Install**. No administrator rights needed.
3. Drop music files or folders on the window and double-click a track.

If Windows shows "Windows protected your PC", choose **More info > Run anyway**. It appears because the program is not signed.

Requirements: 64-bit Windows 10 or later, about 250 MB of free space.

## Features

- **Playback:** plays the original file directly, with no gap between consecutive tracks. Output to the Windows default device, a device in exclusive mode, or ASIO. ASIO follows the sample rate the device is running at.
- **Formats:** mp3, wav, flac, ogg, opus, m4a, aac, aiff, wma, ape, wv, tta, mka, and m3u/m3u8 playlists.
- **Meter:** waveform, scope, spectrum, stereo vector, VU, LUFS, true peak and RMS max.
- **Spectrogram:** with bar numbers, and the note name of the loudest bass.
- **Beat:** tempo, first beat of the bar and key are detected automatically, and tempo changes within a track are followed. Correct them by hand when they are wrong; corrections are kept per track.
- **DSP:** 7-band equalizer with presets, crossfeed, stereo width, a five-slot rack for your own 64-bit VST and VST3 effects, and a limiter (with true peak limiting) or a clipper (soft to hard), with a meter that shows the reduction. All off by default, and the sound is untouched while they are off.
- **Playlists:** as many as you like. Drag to reorder, or drag out of the window to copy the original files.
- **Themes:** ten Basic themes, plus eleven Special ones. The layout adapts to the shape of the window, and you can drag the gaps between sections to resize them.

Tempo and key are estimates and can be wrong.

When a new version is out, Toneko tells you once inside its window. It asks GitHub only for the latest version number and never downloads anything by itself. Turn it off in **Settings > General > New version alerts**.

| Mint Black | Teal Night |
|---|---|
| ![Mint Black](docs/mint.png) | ![Teal Night](docs/teal.png) |

## Controls

| Input | Action |
|---|---|
| Double-click, Enter | Play |
| Space | Play / pause |
| Z / X / C / V / Shift+V | Stop / pause / play / next / previous |
| ← → | Move 5 s |
| Numpad 4 / 6 | Move 10 s (Ctrl: 1 min) |
| + −, wheel over the volume slider | Volume |
| Ctrl+F, F3 | Search |
| Ctrl+O | Open (replaces the playlist and plays) |
| Ctrl+N / Ctrl+S | New playlist / save as m3u8 |
| Ctrl+Tab / Ctrl+Shift+Tab | Next / previous playlist |
| Ctrl+Z / Ctrl+Y | Undo / redo |
| Delete | Remove from the playlist (the file stays) |
| [ / ] | Move the first beat of the bar one beat earlier / later (Shift: 1/16 bar) |
| F11 / Alt+A | Full screen / always on top |
| Ctrl+P | Settings |

Shortcuts can be changed in **Settings > Shortcuts**.

Your music files are never copied into the library or changed; Toneko only remembers where they are. Playlists, analysis results and settings are kept in `%LOCALAPPDATA%\Programs\Toneko`.

## Run and build from source

You need [Rust](https://rustup.rs/) and Visual Studio Build Tools (C++).

```powershell
.\build-rust.ps1
.\Toneko-rust\Toneko.exe
```

- `build-rust.ps1` builds the window and the engine into `Toneko-rust\`
- `build-setup.ps1` builds the installer `Toneko-Setup.exe` (run `build-rust.ps1` first)
- `install.ps1` installs your build on this PC

The Mac version is a beta ([releases](https://github.com/szszszszsen/toneko/releases)). To build it, you need an Apple silicon Mac with Xcode Command Line Tools, Rust, the .NET 10 SDK and nasm:

```bash
bash mac/build.sh arm64
bash mac/build.sh x86_64
bash mac/app.sh
```

This makes `mac/out/Toneko.app` for both Apple silicon and Intel. `.github/workflows/mac.yml` does the same on GitHub, and also runs the tests.
| File | What it does |
|---|---|
| `ui/` | The window and everything drawn in it (Direct2D) |
| `engine-rs/src/` | The engine: `server.rs` (internal server the window talks to, reachable from this PC only), `engine.rs` (playback), `av.rs` (reading files and tags), `analyze.rs` (loudness, key), `beats.rs`, `turns.rs` (tempo, first beat, tempo changes), `kicks.rs` (kick drums), `store.rs`, `rack.rs` |
| `engine-rs/csrc/` | The C code between the engine, FFmpeg and .NET, and the soxr source |
| `engine-rs/av/` | FFmpeg libraries for reading music files, without the video encoders (`slim.py`) |
| `bridge.cs`, `output.cs`, `controls.cs` | Calls from the engine, WASAPI and ASIO output, media keys |
| `dsp.cs` | Equalizer, crossfeed, stereo width, limiter and clipper |
| `rack.cs`, `vst.cs` | Effect rack: audio hand-over, and the separate program that runs the plug-ins |
| `mac/` | The Mac version: its window and drawing (`ui/`, with Skia), build and test scripts |
| `web/` | Fonts |
| `*.py`, `build.ps1` | The Python engine used up to 1.7.2, kept for reference |

Code comments are in Korean.

## License

Toneko is licensed under [GPL-3.0](LICENSE). The open-source components it uses, and their licenses, are listed in [THIRD-PARTY.txt](THIRD-PARTY.txt). ASIO and VST are trademarks of Steinberg Media Technologies GmbH.

Made by [senjou](https://x.com/senjou_sz)
