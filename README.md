# SubTranslator

[![Latest release](https://img.shields.io/github/v/release/mcozcan/SubTranslatorAllPlatform)](https://github.com/mcozcan/SubTranslatorAllPlatform/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/mcozcan/SubTranslatorAllPlatform/total?label=downloads%20(all%20platforms))](https://github.com/mcozcan/SubTranslatorAllPlatform/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

**Live, on-screen subtitle translation for Windows, macOS and Linux: series, movies, videos and games.**
The app watches the subtitle area of a video player, a browser or a game, reads the text (OCR),
translates it and draws the translation on top of the original subtitle while you watch or play.
It only looks at the screen, like a screenshot tool: nothing is injected into or read from the program you watch.

| Platform | Folder | Download | OCR |
|---|---|---|---|
| Windows 10/11 | [`windows/`](windows) | `GameSubtitleTranslator-<version>-win-x64.zip` | Windows OCR |
| macOS 14+ | [`macos/`](macos) | `SubtitleTranslator-<version>.dmg` | Apple Vision |
| Linux (X11, Wayland with `grim`) | [`linux/`](linux) | `SubtitleTranslator-<version>-linux-x86_64.AppImage` | Tesseract |

All downloads are on the [Releases page](https://github.com/mcozcan/SubTranslatorAllPlatform/releases/latest).
The download badge above counts every platform together.

## Translation services

Pick one in the window; the change applies immediately.

| Service | Key needed | Notes |
|---|---|---|
| Google Translate | no | Free, fast, plain machine translation (default) |
| DeepL | API key | Free and Pro keys; free plan is 500,000 characters a month |
| DeepSeek (AI) | API key | `deepseek-chat`; the AI also fixes small OCR mistakes |
| Ollama (local AI) | no | Runs on your computer, offline and free: `ollama pull qwen2.5:7b` |
| OpenAI-compatible AI | API key (optional locally) | OpenAI, OpenRouter, Groq, LM Studio, any OpenAI-style server |

Each window has a *Test the service* button. Keys are stored only in your local settings file and are sent only to the service you chose.

## Updates

* Checks GitHub at start-up and every 6 hours; a newer version can install itself at start-up
  (switch in the *Updates* card), later checks only show an *Update* button so nothing restarts mid-video.
* *Check for updates* is in the window footer on every platform.

Made by [mcozcan.com](https://mcozcan.com) · [MIT license](LICENSE)

Details per platform: [Windows](windows/README.md) · [macOS](macos/README.md) · [Linux](linux/README.md)

---

## Türkçe

**Windows, macOS ve Linux için anlık ekran altyazı çevirisi: dizi, film, video ve oyunlar.**
Program oynatıcının, tarayıcının ya da oyunun altyazı alanını izler, yazıyı okur (OCR), çevirir ve
çeviriyi orijinal altyazının üstüne çizer. Yalnızca ekrana bakar; izlediğiniz programa dokunmaz.

İndirme sayısı rozeti üç platformun toplamını gösterir. Çeviri servisleri: **Google Çeviri** (ücretsiz),
**DeepL**, **DeepSeek**, **Ollama** (yerel, çevrimdışı yapay zekâ) ve **OpenAI uyumlu** yapay zekâ servisleri.
Güncellemeler açılışta ve 6 saatte bir denetlenir; istenirse açılışta kendiliğinden kurulur;
penceredeki *Güncellemeleri denetle* düğmesiyle elle de bakılabilir.

[mcozcan.com](https://mcozcan.com) tarafından yapılmıştır.
