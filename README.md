# SubTranslator

[![Latest release](https://img.shields.io/github/v/release/mcozcan/SubTranslatorAllPlatform)](https://github.com/mcozcan/SubTranslatorAllPlatform/releases/latest)
[![Total downloads](https://img.shields.io/endpoint?url=https://raw.githubusercontent.com/mcozcan/SubTranslatorAllPlatform/badges/total.json)](https://github.com/mcozcan/SubTranslatorAllPlatform/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

**Live, on-screen subtitle translation for Windows, macOS and Linux: series, movies, videos and games.**
The app watches the subtitle area of a video player, a browser or a game, reads the text (OCR),
translates it and draws the translation on top of the original subtitle while you watch or play.
It only looks at the screen, like a screenshot tool: nothing is injected into or read from the program you watch.

## Download

| | Windows | macOS | Linux |
|---|---|---|---|
| **Download** | [![Download for Windows](https://img.shields.io/badge/Download-Windows-0078D6?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/mcozcan/SubTranslatorAllPlatform/releases/latest) | [![Download for macOS](https://img.shields.io/badge/Download-macOS-000000?style=for-the-badge&logo=apple&logoColor=white)](https://github.com/mcozcan/SubTranslatorAllPlatform/releases/latest) | [![Download for Linux](https://img.shields.io/badge/Download-Linux-E95420?style=for-the-badge&logo=linux&logoColor=white)](https://github.com/mcozcan/SubTranslatorAllPlatform/releases/latest) |
| **Downloads** | ![Windows downloads](https://img.shields.io/endpoint?url=https://raw.githubusercontent.com/mcozcan/SubTranslatorAllPlatform/badges/windows.json) | ![macOS downloads](https://img.shields.io/endpoint?url=https://raw.githubusercontent.com/mcozcan/SubTranslatorAllPlatform/badges/macos.json) | ![Linux downloads](https://img.shields.io/endpoint?url=https://raw.githubusercontent.com/mcozcan/SubTranslatorAllPlatform/badges/linux.json) |
| **File** | `GameSubtitleTranslator-<version>-win-x64.zip` | `SubtitleTranslator-<version>.dmg` | `SubtitleTranslator-<version>-linux-x86_64.AppImage` |
| **Needs** | Windows 10/11, [.NET 9 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0) | macOS 14+ | X11, or Wayland with `grim`; Tesseract |
| **Details** | [`windows/`](windows) | [`macos/`](macos) | [`linux/`](linux) |

**macOS with Homebrew:**

```sh
brew install --cask mcozcan/tap/subtranslator
```

The counters are updated every 6 hours. The macOS counter also includes the downloads of the old
`subtitle-translator-mac` repository, so the total badge at the top is the sum of everything.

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
