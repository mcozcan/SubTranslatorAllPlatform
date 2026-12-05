<p align="center">
  <img src="assets/icon_256.png" alt="Subtitle Translator for Mac" width="128">
</p>

<h1 align="center">Subtitle Translator for Mac</h1>

<p align="center">
  <b>Live on-screen subtitle translation for macOS: series, movies, YouTube, games.</b><br>
  Reads the subtitles on your screen, translates them into your language and shows the translation right on top, while you watch or play.
</p>

<p align="center">
  <a href="https://github.com/mcozcan/subtitle-translator-mac/releases/latest/download/SubtitleTranslator.dmg"><img src="https://img.shields.io/badge/Download-SubtitleTranslator.dmg-7C83FF?style=for-the-badge&logo=apple&logoColor=white" alt="Download Subtitle Translator for Mac"></a>
</p>

<p align="center">
  <a href="https://github.com/mcozcan/subtitle-translator-mac/releases"><img src="https://img.shields.io/github/downloads/mcozcan/subtitle-translator-mac/total?label=downloads&color=7C83FF" alt="Downloads"></a>
  <a href="https://github.com/mcozcan/subtitle-translator-mac/releases/latest"><img src="https://img.shields.io/github/v/release/mcozcan/subtitle-translator-mac?label=version" alt="Latest version"></a>
  <img src="https://img.shields.io/badge/macOS-14%2B-0b1020?logo=apple&logoColor=white" alt="macOS 14 or later">
  <img src="https://img.shields.io/badge/Apple%20Silicon%20%2B%20Intel-universal-7C83FF" alt="Universal">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue" alt="MIT"></a>
</p>

<p align="center">
  🪟 <b>On Windows?</b> Use <a href="https://github.com/mcozcan/game-subtitle-translator">Subtitle Translator for Windows (Game Subtitle Translator)</a>.<br>
  🇹🇷 <a href="#türkçe">Türkçe açıklama aşağıda</a>
</p>

![Main window](docs/screenshots/main-window-en.png)

## What it does

- **Translates any subtitles shown as text on screen:** a series in IINA or VLC, a movie in QuickTime, a YouTube video in Safari or Chrome, a game in a window.
- **Any language.** 20 common languages in the menu, plus any Google Translate language code. The source language is detected automatically. Out of the box it translates into Turkish.
- **Reads with Apple's own text recognition** (Vision), on your Mac. Only the text is sent to be translated, never an image.
- **Shows the translation on top of the original subtitle**, in a box you style yourself: font size, colour, opacity, over or above the subtitle. The box is click-through and never takes focus.
- **One window for everything,** like the Windows version: languages, target window, live preview of what is read and translated, subtitle region, translation box and reading speed. English and Turkish interface.
- **Menu bar icon and hotkeys** so you never have to leave the video.
- **Updates itself** from GitHub releases. An **Update** button appears at the top right when a new version is out.

Made by [mcozcan.com](https://mcozcan.com)

## Install

1. [Download SubtitleTranslator.dmg](https://github.com/mcozcan/subtitle-translator-mac/releases/latest/download/SubtitleTranslator.dmg), open it and drag **Subtitle Translator** into **Applications**.
2. Open it from Applications. The first time, macOS says it cannot verify the app, because it is not notarized by Apple yet. Click **Done**, then open **System Settings → Privacy & Security**, scroll down and click **Open Anyway**. You only do this once.
3. Allow **Screen Recording** when asked (or in **System Settings → Privacy & Security → Screen & System Audio Recording**), then reopen the app. It needs this to read the subtitle area.

Prefer Terminal? This replaces step 2: `xattr -dr com.apple.quarantine "/Applications/Subtitle Translator.app"`

Seeing **“Apple could not verify…”** or **“is damaged”**? See [the fix below](#apple-could-not-verify-warning).

Requires macOS 14 Sonoma or later. Works on Apple Silicon and Intel Macs.

## “Apple could not verify…” warning

The first time you open Subtitle Translator, macOS may say:

> **“Subtitle Translator” Not Opened.** Apple could not verify “Subtitle Translator” is free of malware that may harm your Mac or compromise your privacy.

or, on some Macs, that **“Subtitle Translator” is damaged and can't be opened**.

This does **not** mean the app is harmful. macOS shows it for every app that is not notarized by Apple (notarization needs a paid Apple Developer account). Subtitle Translator is open source: you can read every line here, or build it yourself (see *Build from source*).

**Fix it once, either way:**

1. Click **Done** (not *Move to Trash*).
2. Open **System Settings → Privacy & Security**, scroll down to **Security** and click **Open Anyway** next to Subtitle Translator. The button shows up for about an hour after you tried to open the app.
3. Enter your password and click **Open Anyway** again.

**Or in Terminal** (also fixes the *damaged* message):

```sh
xattr -dr com.apple.quarantine "/Applications/Subtitle Translator.app"
```

After that the app opens normally, and updates keep working without the warning.

## How to use it

1. Start the video (or game) with subtitles turned on.
2. Pick the target language in the **Languages** card.
3. Click the video window once, come back and press **Pick region**: the window is frozen and dimmed, and you draw the rectangle where the subtitles appear. Drag to move it, drag a corner to resize, **Enter** saves, **Esc** cancels.
4. Watch. When a subtitle appears, its translation is shown on top of it. You can close the window; the translator keeps running from the menu bar.

The **Live preview** card shows what is captured, what is read and the translation. If nothing is read, switch to the **OCR** view and lower the **text brightness threshold** (yellow or grey subtitles need a lower value; 0 turns the filter off).

| Hotkey | Action |
|---|---|
| **⌃⌥T** | Translation on / off |
| **⌃⌥R** | Show / hide a red frame around the area being read |
| **⌃⌥L** | Next favourite target language |

The menu bar icon has the same actions, plus the language menus, **Pick region**, **Check for updates** and **Quit**.

## What works and what doesn't

- ✅ Video players (IINA, VLC, QuickTime, Infuse…), YouTube and other sites in any browser, games in a window or full screen, any app that draws subtitles as text.
- ❌ **Netflix, Disney+, Prime Video, Apple TV+ and other copy-protected streams** block screen recording, so the picture (and the subtitles) come out black. This is a macOS protection, not something the app can get around.
- Accuracy depends on the subtitle style: white text with a dark outline works best. Make the region as small as possible (just the subtitle lines).

## Privacy

- The **text read from the subtitle area is sent to Google Translate** (the same free endpoints the Windows version uses) to be translated. Nothing else is sent: no images, no account.
- The update check asks GitHub for the latest release at launch and every 6 hours.
- Screen images are processed in memory and never saved.

## Build from source

```sh
git clone https://github.com/mcozcan/subtitle-translator-mac.git
cd subtitle-translator-mac
./build.sh --dmg
```

Plain `swiftc`, no Xcode project. `SELFTEST=1 "build/Subtitle Translator.app/Contents/MacOS/SubtitleTranslator"` draws three sample subtitles, reads and translates them, and exits with 0 when all pass.

Releases are signed with one fixed certificate (see `scripts/signing-keychain.sh`), so macOS keeps the Screen Recording permission across updates.

## License

[MIT](LICENSE) · Made by [mcozcan.com](https://mcozcan.com)

---

<a id="türkçe"></a>

# Türkçe

**Mac için canlı altyazı çevirmeni: dizi, film, YouTube, oyun.** Ekrandaki altyazıyı okur, kendi dilinize çevirir ve çeviriyi izlerken ya da oynarken altyazının üzerinde gösterir.

🪟 **Windows kullanıyorsanız:** [Windows sürümü (Game Subtitle Translator)](https://github.com/mcozcan/game-subtitle-translator)

![Türkçe arayüz](docs/screenshots/main-window-tr.png)

## Neler yapar

- **Ekranda yazı olarak görünen her altyazıyı çevirir:** IINA veya VLC'de dizi, QuickTime'da film, Safari veya Chrome'da YouTube videosu, pencerede açık oyun.
- **Her dile çevirir.** Menüde 20 yaygın dil, ayrıca her Google Translate dil kodu. Kaynak dil otomatik algılanır; varsayılan hedef Türkçe.
- **Apple'ın kendi metin tanımasıyla (Vision) Mac'inizde okur.** Çeviri için yalnızca yazı gönderilir, görüntü asla gönderilmez.
- **Çeviriyi asıl altyazının üzerinde gösterir;** yazı boyutu, renk, opaklık ve konum sizin seçiminiz. Kutu tıklamaları geçirir, odağı çalmaz.
- **Her şey tek pencerede,** Windows sürümündeki gibi. İngilizce ve Türkçe arayüz.
- **Menü çubuğu simgesi ve kısayollar** ile videodan çıkmadan kontrol.
- **Kendini günceller.** Yeni sürüm çıkınca sağ üstte **Güncelle** düğmesi görünür.

[mcozcan.com](https://mcozcan.com) tarafından yapılmıştır.

## Kurulum

1. [SubtitleTranslator.dmg dosyasını indirin](https://github.com/mcozcan/subtitle-translator-mac/releases/latest/download/SubtitleTranslator.dmg), açın ve **Subtitle Translator**'ı **Applications** klasörüne sürükleyin.
2. Applications'tan açın. İlk açılışta macOS uygulamayı doğrulayamadığını söyler, çünkü henüz Apple tarafından onaylanmadı. **Bitti**'ye tıklayın, **Sistem Ayarları → Gizlilik ve Güvenlik**'i açın, aşağı kaydırın ve **Yine de Aç**'a tıklayın. Bunu bir kez yaparsınız.
3. Sorulduğunda **Ekran Kaydı** iznini verin (ya da **Sistem Ayarları → Gizlilik ve Güvenlik → Ekran ve Sistem Sesi Kaydı**), sonra uygulamayı yeniden açın. Altyazı alanını okumak için bu izin gerekir.

**“Apple doğrulayamadı…”** ya da **“hasarlı”** uyarısı mı çıktı? [Çözümü aşağıda](#apple-doğrulayamadı-uyarısı).

macOS 14 Sonoma veya sonrası gerekir. Apple Silicon ve Intel Mac'lerde çalışır.

## “Apple doğrulayamadı…” uyarısı

Subtitle Translator'ı ilk açtığınızda macOS şuna benzer bir uyarı gösterebilir:

> **“Subtitle Translator” açılmadı.** Apple, “Subtitle Translator” uygulamasının Mac'inize zarar verebilecek veya gizliliğinizi tehlikeye atabilecek kötü amaçlı yazılım içermediğini doğrulayamadı.

ya da bazı Mac'lerde **“Subtitle Translator” hasarlı ve açılamıyor** der.

Bu, uygulamanın zararlı olduğu anlamına **gelmez**. macOS bu uyarıyı Apple tarafından onaylanmamış (notarize edilmemiş) her uygulamada gösterir; onay ücretli Apple Developer hesabı ister. Subtitle Translator açık kaynaklıdır: kodun her satırını burada okuyabilir ya da kendiniz derleyebilirsiniz.

**Bir kez çözmeniz yeterli:**

1. **Bitti**'ye tıklayın (*Çöp Kutusu'na Taşı*'ya değil).
2. **Sistem Ayarları → Gizlilik ve Güvenlik**'i açın, **Güvenlik** bölümüne kaydırın ve Subtitle Translator'ın yanındaki **Yine de Aç**'a tıklayın. Düğme, uygulamayı açmayı denedikten sonra yaklaşık bir saat görünür.
3. Parolanızı girin ve yeniden **Yine de Aç**'a tıklayın.

**Ya da Terminal'de** (*hasarlı* uyarısını da çözer):

```sh
xattr -dr com.apple.quarantine "/Applications/Subtitle Translator.app"
```

Bundan sonra uygulama normal açılır; güncellemeler de uyarı çıkmadan çalışır.

## Nasıl kullanılır

1. Videoyu (ya da oyunu) altyazı açık şekilde başlatın.
2. **Diller** kartında hedef dili seçin.
3. Video penceresine bir kez tıklayın, geri gelip **Bölge seç**'e basın: pencere dondurulur, altyazının çıktığı alanı çizersiniz. Sürükleyerek taşıyın, köşeden boyutlandırın, **Enter** kaydeder, **Esc** vazgeçer.
4. İzleyin. Altyazı çıktığında çevirisi üzerinde görünür. Pencereyi kapatabilirsiniz; çevirmen menü çubuğunda çalışmaya devam eder.

Kısayollar: **⌃⌥T** çeviriyi aç/kapat, **⌃⌥R** okunan alanı göster, **⌃⌥L** sonraki favori dil.

## Neler çalışır, neler çalışmaz

- ✅ Video oynatıcılar (IINA, VLC, QuickTime, Infuse…), tarayıcıda YouTube ve diğer siteler, oyunlar, altyazıyı yazı olarak gösteren her uygulama.
- ❌ **Netflix, Disney+, Prime Video, Apple TV+** gibi kopya korumalı yayınlar ekran kaydını engeller; görüntü (ve altyazı) siyah gelir. Bu macOS'un korumasıdır, uygulamanın aşabileceği bir şey değildir.

## Gizlilik

Okunan altyazı metni çeviri için Google Translate'e gönderilir; başka hiçbir şey gönderilmez. Güncelleme kontrolü açılışta ve 6 saatte bir GitHub'a sorulur. Ekran görüntüleri yalnızca bellekte işlenir, kaydedilmez.

[MIT](LICENSE) · [mcozcan.com](https://mcozcan.com) tarafından yapılmıştır
