# Changelog

All notable changes to this project are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [1.0.0] - 2026-12-01

First public release.

### Added
- Live subtitle translation overlay: captures a configurable subtitle region of a window, reads it
  with Windows OCR, translates it with Google Translate and shows the result on top of the original.
- Works with any game or video player in windowed / borderless mode. Follows the foreground window
  by default; `WindowProcess` pins it to one program.
- Language picker in the tray menu: target language (20 common languages plus any Google Translate
  code via *Other...*) and source language (*Auto-detect* by default). Changes apply immediately and
  are saved to `settings.json`.
- `Ctrl+Alt+L` cycles through `FavoriteTargets`; the active pair (for example `Auto → DE`) is shown in
  the tray tooltip and notifications.
- Click-through, non-activating overlay that is excluded from screen capture.
- Hotkeys `Ctrl+Alt+T` (on/off) and `Ctrl+Alt+R` (show capture region).
- Debounce (a line is translated after it is read twice) and translation cache.
- `--test` self-test (with optional `--source` / `--target`) and `--game <exe>` launcher mode
  (`--oyun` alias).
- Opt-in debug images (`SaveDebugImages`).
