# Changelog

All notable changes to this project are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [2.0.0] - 2026-12-06

### Added
- Translation services: besides Google Translate you can now pick DeepL, DeepSeek, Ollama (local AI) or any
  OpenAI-compatible AI service, with a "Test the service" button and clear error messages.
- Automatic updates: the program checks at start-up and every 6 hours and can install a new version by
  itself when it starts (switch in the new Updates card). Later checks only show the Update button.
- The project is now one repository for Windows, macOS and Linux.

## [1.1.3] - 2026-12-03

### Fixed
- Subtitles were missed or shown late in games. The capture pool filled up between reads and the
  tool read an old frame; it now always keeps and reads the newest frame, and no longer blocks while
  waiting for the first frame of a newly followed window.

## [1.1.2] - 2026-12-03

### Fixed
- Windows.Graphics.Capture could not start in 1.1.1 (wrong COM interface layout), so the tool fell
  back to screen copies and could crash. Capture now starts and the window is read correctly.

## [1.1.1] - 2026-12-03

### Fixed
- NVIDIA Instant Replay (ShadowPlay) switched itself off while the tool ran. The game window is now
  read with Windows.Graphics.Capture instead of GDI screen copies plus the capture-exclusion window
  flag. The old method is only used as a fallback when Windows.Graphics.Capture is unavailable.

## [1.1.0] - 2026-12-01

### Added
- Main window with every setting in one place: languages and favourites, target window (follow the
  foreground window or pick an open program), hotkeys, live preview (captured region or OCR view,
  text read, translation, status), subtitle region, translation box look (font size, opacity,
  background colour and opacity, position over / above the subtitle) and reading speed. Changes apply
  immediately and are saved. Opens on the first start and from the tray icon.
- Region picker: draw the subtitle area directly on a frozen image of the game window.
- English and Turkish interface (follows Windows by default), dark, light and follow-Windows themes.
- Updates from GitHub Releases: *Check for updates* in the window footer and the tray menu, and an
  automatic background check at start-up at most once a day (`CheckForUpdates`, `LastUpdateCheck`;
  silent on failure). A newer version is offered in a bar in the window and in the tray; nothing is
  installed until *Update* is pressed. The update is downloaded, checked against GitHub's SHA-256
  digest when present, and installed by a hidden helper that keeps `settings.json`, logs and
  `debug`, backs up the previous version to `previous\`, rolls back if copying fails and restarts the
  tool. A read-only program folder is reported with instructions.
- Credit in the window footer and the tray menu: "Made by mcozcan.com" / "mcozcan.com tarafından
  yapılmıştır" (opens https://mcozcan.com).
- New settings: `OverlayOpacity`, `BoxColor`, `BoxOpacity`, `OverlayPosition`, `UiLanguage`,
  `Theme`, `CheckForUpdates`, `LastUpdateCheck`.
- Headless tests for the update logic (`dotnet test tests\GameSubtitleTranslator.Tests`).
- `--render-screenshots <folder>` renders the README screenshots without showing any window.

### Fixed
- In *follow the foreground window* mode the live preview showed "No target window" while the
  tool's own window was in front and no other window had been active since start-up (or that window
  had been closed). The topmost other program window is used in that case, and small pop-up windows
  are no longer remembered as the target.
- The sample in the translation box card no longer wraps to two lines; it is scaled down to fit on
  one line.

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
