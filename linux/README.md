# SubTranslator for Linux

Live, on-screen subtitle translation: series, movies, videos and games. The program copies the subtitle area of
a window, reads the text with Tesseract OCR, translates it and shows the translation in a box next to the original.
It never touches the other program; it only looks at the screen.

> **Status: written without access to a Linux machine, so it has not been run yet.** The pure logic has unit tests
> (see below); the window, capture and overlay code needs a first real run. Please report problems on GitHub.

## Install (Debian / Ubuntu)

```bash
sudo apt install python3 python3-tk python3-pil python3-pil.imagetk python3-pip \
                 tesseract-ocr tesseract-ocr-eng xdotool          # X11
sudo apt install grim                                              # Wayland (wlroots: Sway, Hyprland, ...)
pip install --user mss                                             # screen copies on X11
pip install --user python-xlib pynput                              # optional: click-through box, global hotkeys
```

Add Tesseract language data for your subtitles, for example `sudo apt install tesseract-ocr-deu tesseract-ocr-tur`.

## Run

```bash
cd linux
python3 -m subtitle_translator
python3 -m subtitle_translator --selftest     # translates one sample line with the chosen service, no window
```

Or use the AppImage from the [releases](https://github.com/mcozcan/SubTranslatorAllPlatform/releases/latest)
(`SubtitleTranslator-<version>-linux-x86_64.AppImage`). It bundles Python and Tk, **not** tesseract, xdotool or grim.

## Translation services

Pick one in the window (same set as the Windows and macOS versions):

| Service | Needs |
|---|---|
| Google Translate (free) | nothing |
| DeepL | API key (free keys end in `:fx`) |
| DeepSeek | API key from platform.deepseek.com, model `deepseek-chat` |
| Ollama (local AI) | Ollama running on `localhost:11434` and a pulled model, e.g. `ollama pull qwen2.5:7b` |
| OpenAI-compatible AI | server address, key and model (OpenAI, OpenRouter, Groq, LM Studio, ...) |

*Test the service* sends one sample line and shows the result or the reason it failed.

## Session types

- **X11:** windows are found with `xdotool` (follow the foreground window or pick a program), pixels come from `mss`.
- **Wayland:** the whole screen is read with `grim`; there is no window list, so draw the subtitle region on the screen.
  GNOME and KDE Wayland need the screenshot portal, which is **not supported** yet (`grim` works on wlroots compositors).
  Force a backend with `"CaptureBackend": "x11"` or `"grim"` in settings.json.

## Translation box

Tk draws one transparent box (needs a compositing window manager for transparency). On X11 with `python-xlib`
installed, mouse clicks pass through it. Position **Above** (default) keeps the box out of the area that is read.
Position **Over** hides the box for a moment around every screen copy so it is not read back; this flickers, so prefer
*Above*. Wayland cannot place always-on-top windows reliably, so the box may sit behind a fullscreen player: use a
borderless/windowed player.

## Updates

*Check for updates* in the footer, a check at start-up and every 6 hours. When running as an AppImage the program can
download the new file, verify its SHA-256 digest, replace itself and restart (switch: *Install new versions
automatically*, applied at start-up only, never while you watch). Other installs show an *Open release page* button.
Settings are kept in `~/.config/subtitle-translator/settings.json` (it may hold API keys; mode 600).

## Hotkeys (optional, needs `pynput`, X11)

Ctrl+Alt+T on/off, Ctrl+Alt+L next favourite language.

## Tests

```bash
cd linux
python3 -m unittest discover -s tests -t .
```

Covers translation request building and response parsing, language mapping, `similar()`, binarising (skipped without
Pillow), window geometry parsing, settings, version comparison and release / asset selection.

## Build the AppImage

`./build-appimage.sh` (best effort, uses python-appimage and appimagetool; see the comments in the script).
Release files must be named `SubtitleTranslator-<version>-linux-x86_64.AppImage` and
`SubtitleTranslator-<version>-linux.tar.gz`.

Made by [mcozcan.com](https://mcozcan.com)
