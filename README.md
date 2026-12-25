# Toneko, a Kawaii Music Player

A Windows music player that shows the beat, key, loudness and spectrogram of what you are playing, on one screen.

[Download](https://github.com/szszszszsen/toneko/releases/latest) • [한국어](README.ko.md) • [Manual (Korean)](설명서.txt)

![Toneko Pink](docs/pink.png)

## Install

1. Download `Toneko-Setup.exe` from the [latest release](https://github.com/szszszszsen/toneko/releases/latest).
2. Run it and press **Install**. No administrator rights needed.
3. Drop music files or folders on the window and double-click a track.

If Windows shows "Windows protected your PC", choose **More info > Run anyway**. It appears because the program is not signed.

Requirements: 64-bit Windows 10 or later, about 400 MB of free space, and [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) (already on most PCs).

## Features

- **Playback:** plays the original file directly, with no gap between consecutive tracks. Output to the Windows default device, a device in exclusive mode, or ASIO.
- **Formats:** mp3, wav, flac, ogg, opus, m4a, aac, aiff, wma, ape, wv, tta, mka, and m3u/m3u8 playlists.
- **Meter:** waveform, scope, spectrum, stereo vector, VU, LUFS, true peak and RMS max.
- **Spectrogram:** with bar numbers, and the note name of the loudest bass.
- **Beat:** tempo, first beat of the bar and key are detected automatically. Correct them by hand when they are wrong; corrections are kept per track.
- **Playlists:** as many as you like. Drag to reorder, or drag out of the window to copy the original files.
- **Themes:** ten Basic themes, plus six Special ones. The layout adapts to the shape of the window.

Tempo and key are estimates and can be wrong.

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

You need [uv](https://docs.astral.sh/uv/).

```powershell
uv run app.py
```

- `build.ps1` builds `output.dll` and `Toneko\Toneko.exe`
- `build-setup.ps1` builds the installer `Toneko-Setup.exe` (run `build.ps1` first)
- `install.ps1` installs your build on this PC

| File | What it does |
|---|---|
| `app.py`, `splash.py` | Program window, loading screen |
| `server.py` | Internal server the window talks to (reachable from this PC only) |
| `engine.py` | Playback engine |
| `output.cs`, `controls.cs` | WASAPI and ASIO output, media keys |
| `analyze.py`, `beats.py`, `worker.py` | Loudness and key analysis, tempo and first beat, analysis process |
| `web/` | The interface |

Code comments are in Korean.

## License

Toneko is licensed under [GPL-3.0](LICENSE). The open-source components it uses, and their licenses, are listed in [THIRD-PARTY.txt](THIRD-PARTY.txt). ASIO is a trademark of Steinberg Media Technologies GmbH.

Made by [senjou](https://x.com/senjou_sz)
