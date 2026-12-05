# SubTranslator

[![Latest release](https://img.shields.io/github/v/release/mcozcan/SubTranslatorAllPlatform)](https://github.com/mcozcan/SubTranslatorAllPlatform/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/mcozcan/SubTranslatorAllPlatform/total?label=downloads)](https://github.com/mcozcan/SubTranslatorAllPlatform/releases)
[![Latest downloads](https://img.shields.io/github/downloads/mcozcan/SubTranslatorAllPlatform/latest/total?label=latest%20downloads)](https://github.com/mcozcan/SubTranslatorAllPlatform/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](../LICENSE)

**Live, on-screen subtitle translation for Windows: series, movies, videos and games.** The tool
watches the subtitle area of a video player, a browser or a game, reads the text with the OCR engine
that is built into Windows, translates it and draws the translation right on top of the original
subtitle, while you watch or play.

It works with **any video player, browser or game that shows subtitles as on-screen text in a windowed
or borderless window**: a series in VLC or MPC-HC, a YouTube video, a game. It does not inject into, patch or read the memory of the program you are
watching; it only looks at the screen, the same way a screenshot tool does.

> 🍎 **On a Mac?** Use [SubTranslator for Mac](https://github.com/mcozcan/SubTranslatorAllPlatform).

> **🇹🇷 Türkçe altyazı çevirici:** İngilizce (ya da başka dilde) dizi, film, video ve oyun altyazılarını
> izlerken ya da oynarken anında **Türkçeye çevirir**. Ücretsiz ekran çevirisi; Türkçe altyazısı olmayan
> diziler ve Türkçe yaması olmayan oyunlar için. **[Türkçe açıklama aşağıda](#türkçe)**

![The main window (dark theme)](../docs/screenshots/windows/main-window-dark-en.png)

- **Translate into any language.** Pick the target language in the window or the tray menu (20 common
  languages built in, plus any Google Translate language code); the change applies instantly. The
  source language is detected automatically by default. Out of the box the target is Turkish.
- **One window for everything:** languages, target window, a live preview of what is read and
  translated, the subtitle region (drawn directly on the game), the look of the translation box and
  the reading speed. Every change applies immediately and is saved. English and Turkish interface,
  dark, light or follow-Windows theme.
- **Updates from GitHub:** *Check for updates* in the window or the tray menu, plus an optional check
  at start-up (at most once a day). Nothing is installed until you press *Update*.
- No installer, no account, no API key.
- The overlay is click-through, never takes focus, and is hidden from screenshots and screen
  recordings.

Made by [mcozcan.com](https://mcozcan.com)

---

## How it works

```mermaid
flowchart LR
    A[Target window<br/>foreground window or<br/>chosen program] --> B[Capture subtitle region<br/>GDI screen copy<br/>every IntervalMs]
    B --> C[Keep only bright pixels<br/>TextBrightness]
    C --> D[Windows OCR<br/>Windows.Media.Ocr]
    D --> E{Same text read<br/>twice in a row?}
    E -- no --> B
    E -- yes --> F[Translate<br/>Google Translate<br/>+ in-memory cache]
    F --> G[Overlay on top of<br/>the original subtitle]
```

1. **Find the window.** By default the tool follows whatever window is in the foreground (while the
   tool's own window is in front, it keeps using the window that was active before it). You can pin
   it to one program instead.
2. **Capture the subtitle region.** A rectangle of the window's client area, stored as fractions of
   its width and height, is copied from the screen every `IntervalMs` milliseconds.
3. **Isolate the text.** Pixels whose red, green and blue values are all at least `TextBrightness`
   become black, everything else becomes white. Most subtitles are white text with a dark outline or
   shadow, so this removes the busy game scene behind them. Frames with almost no bright pixels, or
   with too many (a white wall, a bright sky, a menu), are skipped without running OCR.
4. **OCR.** The cleaned image is read with Windows' built-in OCR (`Windows.Media.Ocr`).
5. **Debounce.** A line is only translated after the same text (allowing a few OCR differences) has
   been read twice in a row. This skips subtitles that are still fading or typing in.
6. **Translate.** The text is sent to Google Translate and the result is cached, so repeated lines
   are not sent again.
7. **Show.** The translation is drawn in a box over (or just above) the original subtitle. It
   disappears shortly after the subtitle does.

## Requirements

- **Windows 10 version 2004 (May 2020 Update) or later, or Windows 11**, 64-bit.
- **[.NET 9 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0)** (x64). If it is
  missing, Windows shows a message with a download link when you start the tool.
- **An internet connection** (for the translation step).
- **A Windows OCR language** that matches the subtitle language. Windows only ships OCR for the
  languages you have installed. To add one:
  1. Open **Settings > Time & language > Language & region** (Windows 10: **Settings > Time &
     Language > Language**).
  2. Click **Add a language**, choose the subtitle language (for example *English (United States)*)
     and install it. You do not have to make it your display language.
  3. Make sure its optional language features are installed (the basic typing / optical character
     recognition component is installed together with the language by default).

  The tool picks the OCR language that matches the source language. With *Auto-detect* (the default)
  it prefers English OCR if installed. If no matching OCR language is installed it falls back to your
  Windows profile languages and writes a note to the log. Languages that use the same alphabet often
  still work, but installing the real subtitle language gives the best results. **For subtitles in a
  non-Latin script (Japanese, Russian, Arabic, ...) choose that language as the source language** so
  the matching OCR engine is used.

## Install and run

1. Download `GameSubtitleTranslator-vX.Y.Z-win-x64.zip` from the
   [latest release](../../releases/latest) and extract it to any folder you can write to (for example
   `Documents\GameSubtitleTranslator`). The tool keeps its settings and log next to the exe, and the
   built-in updater needs to be able to replace its own files there.
2. Set your game or player to **windowed** or **borderless (fullscreen windowed)** mode.
3. Start `GameSubtitleTranslator.exe`. On the first start the main window opens; afterwards the tool
   starts in the notification area (system tray). Double-click the tray icon to open the window.
   Windows SmartScreen may warn about an unknown publisher because the exe is not code-signed;
   choose *More info > Run anyway* if you trust it, or build it yourself from source.
4. Choose the target language in the **Languages** card.
5. Switch to the game once, come back to the window and press **Pick region**: the game window is
   frozen and dimmed, and you draw the rectangle where the subtitles appear (drag the handles to
   resize, Enter saves, Esc cancels). The **Live preview** card then shows what is captured, what OCR
   reads and the translation.
6. Play. When a subtitle appears, its translation is shown on top of it. You can close the window; the
   tool keeps running in the tray.

![Picking the subtitle region](../docs/screenshots/windows/region-picker-en.png)

## The main window

| Card | What it does |
|---|---|
| **Languages** | Source language (*Auto-detect* or a language) and target language. *Other code…* accepts any [Google Translate language code](https://cloud.google.com/translate/docs/languages), for example `sv`, `fi`, `th`, `he`, `fa` or `zh-TW`. **Favourites** are the target languages that **Ctrl+Alt+L** cycles through. |
| **Target window** | *Follow the foreground window* (default) or one program from the list of open windows. A chosen program is read even when it is in the background and is picked up as soon as it starts. |
| **Hotkeys** | The global hotkeys (see below). |
| **Live preview** | While the window is open: the captured region (or the black-and-white *OCR view*), the text read by OCR, the translation and the status. The **text brightness threshold** slider is here so you can see its effect at once. |
| **Subtitle region** | The current region, **Pick region** (draw it on the game window), **Default**, and a switch for the red frame (**Ctrl+Alt+R**). |
| **Translation box** | A sample of the box with the current settings, font size, overlay opacity, background colour and opacity, and position (*over* the original subtitle or *above* it). |
| **Reading speed** | How often the region is read, and *Reset tuning to defaults*. |

The header has the interface language (English / Türkçe), the theme (dark, light, follow Windows),
the active language pair and the on/off switch. The footer shows the version, the credit
(*Made by mcozcan.com*), a link to this repository, **Check for updates**, the log, `settings.json`
and the self-test.

<details>
<summary>Turkish interface and light theme</summary>

![Turkish interface](../docs/screenshots/windows/main-window-dark-tr.png)

![Light theme](../docs/screenshots/windows/main-window-light-en.png)

</details>

## Hotkeys and tray menu

| Hotkey | Action |
|---|---|
| **Ctrl+Alt+T** | Turn translation on / off (the notification shows the active language pair). |
| **Ctrl+Alt+R** | Show / hide a red frame around the area that is being read. |
| **Ctrl+Alt+L** | Switch to the next favourite target language. |

The tray icon menu offers the same actions plus *Target language*, *Source language*, *Settings…*
(opens the window), *Open log*, *Check for updates*, *Check for updates at start-up*, the version and
credit (opens mcozcan.com) and *Exit*. When a new version is available, *Update* appears at the top.
If another program already uses one of the hotkeys, the tool tells you and you can use the tray menu.

## Updates

- **Check for updates** (window footer or tray menu) asks GitHub for the latest release of this
  repository (`api.github.com/repos/mcozcan/SubTranslatorAllPlatform/releases/latest`).
- At start-up the same check runs in the background at most once a day, with a short timeout. If it
  fails (no internet, GitHub unavailable) nothing is shown. Turn it off with *Check for updates at
  start-up* in the tray menu or `"CheckForUpdates": false`.
- When a newer version exists, a bar appears at the top of the window (*What's new* shows the release
  notes) and the tray shows a notification and an *Update* item. **Nothing is downloaded or installed
  until you press Update.**
- **Update** downloads the release zip to your temp folder, checks it against the SHA-256 checksum
  that GitHub publishes for the file (when available), unpacks it, and closes the tool. A hidden
  helper then copies the new files into the program folder, keeping `settings.json`, the log and the
  `debug` folder, and starts the tool again. The previous version is kept in the `previous` folder; if
  copying fails, the previous files are restored automatically.
- If the program folder is read-only (for example inside `Program Files`), the tool explains this and
  opens the release page instead, so you can download and extract the new version yourself.

## More options

### Start a game together with the translator

```
GameSubtitleTranslator.exe --game "D:\Games\SomeGame\Game.exe"
```

This starts the given program first and closes the translator automatically about 20 seconds after
its window disappears. (`--oyun` is accepted as an alias.) In this mode, if no target program is
chosen, the translator follows the process name of the exe you launched. If the game is started
through a launcher and runs under a different process name, choose the program in the *Target
window* card.

### Self-test

```
GameSubtitleTranslator.exe --test
```

Draws three sample subtitles on a noisy background, runs them through OCR and translation and writes
the result to `selftest-result.txt` next to the exe. Exit code `0` means every sample was read and
translated. Use it to check that OCR and the internet connection work, without a game.
Add `--target <code>` and/or `--source <code>` to try another language pair for that run only, for
example `GameSubtitleTranslator.exe --test --target de`. The same test runs from the window footer
(*Run self-test*).

### Build from source

Requires the .NET 9 SDK.

```
git clone https://github.com/mcozcan/SubTranslatorAllPlatform.git
cd SubTranslatorAllPlatform/windows
dotnet publish src -c Release -o out
dotnet test tests\GameSubtitleTranslator.Tests
```

The tests cover the update logic (version comparison, release parsing, asset and checksum selection,
and the file replacement / rollback step on temporary folders); they do not open any window.

## Settings

Everything in the window is saved to `settings.json` next to the exe as you change it. You can also
edit the file with any text editor (window footer > *settings.json*); edit it while the tool is closed,
because the tool reads it at start-up and writes it when you change something in the window.

| Setting | Default | Description |
|---|---|---|
| `RegionLeft`, `RegionTop` | `0.12`, `0.76` | Top-left corner of the subtitle area, as fractions of the window width and height (0 = left / top, 1 = right / bottom). Set with *Pick region*. |
| `RegionWidth`, `RegionHeight` | `0.76`, `0.20` | Size of the subtitle area, as fractions of the window. |
| `TextBrightness` | `200` | 0-255. A pixel counts as text only if its R, G and B are all at least this value. Lower it for greyish or dim subtitles, raise it if bright scenery gets read as text. |
| `IntervalMs` | `250` | How often the region is captured, in milliseconds (minimum 100). |
| `FontSize` | `24` | Font size of the translation box, in points. |
| `OverlayOpacity` | `1.0` | Opacity of the whole translation box, 0.2-1. |
| `BoxColor`, `BoxOpacity` | `"#000000"`, `0.8` | Background colour and its opacity (0-1) of the translation box. |
| `OverlayPosition` | `"Over"` | `"Over"` = on top of the original subtitle, `"Above"` = just above the subtitle area. |
| `WindowProcess` | `""` | Empty = follow the foreground window. Otherwise the process name (or its beginning) of the program to watch, without `.exe`. |
| `SourceLanguage` | `"auto"` | Language of the subtitles (Google Translate code). `"auto"` lets Google detect it; OCR then prefers English, else your Windows profile languages. |
| `TargetLanguage` | `"tr"` | Language to translate into (Google Translate code), for example `"de"`, `"es"`, `"pt"`, `"ja"`, `"zh-CN"`. |
| `FavoriteTargets` | `["tr","en","de"]` | Target languages that **Ctrl+Alt+L** cycles through. |
| `UiLanguage` | `""` | Interface language: `""` = follow Windows, `"en"` or `"tr"`. |
| `Theme` | `"Dark"` | `"Dark"`, `"Light"` or `"System"`. |
| `CheckForUpdates` | `true` | Check GitHub for a new version at start-up (at most once a day). |
| `LastUpdateCheck` | `null` | Time (UTC) of the last automatic check; written by the tool. |
| `SaveDebugImages` | `false` | When `true`, saves a PNG of the captured area every 5 seconds into the `debug` folder (the newest 40 are kept) and logs what was read. |

## Troubleshooting

**The translation never appears / appears behind the game.**
Exclusive fullscreen games draw directly to the display, and no normal window can be shown on top of
them (screen capture may also return a black image). Switch the game to **borderless** or
**windowed** mode.

**The live preview says "No target window".**
In *Follow the foreground window* mode the tool reads the window that was active before its own
window. Click your game once (it must not be minimised), then come back, or choose the game in the
*Target window* card.

**The red frame (Ctrl+Alt+R) is in the wrong place.**
Press *Pick region* and draw the area again. The values are fractions of the window, so they keep
working when you change the resolution. Keep the area as small as possible: just the lines where
subtitles appear.

**Nothing is read.**
- Check that an OCR language is installed (see Requirements) and run the self-test.
- Watch the *OCR view* in the live preview. If the subtitles are not pure white (light grey, yellow,
  dim), lower the text brightness threshold, for example to `170` or `150`. Yellow subtitles have a low
  blue value and may need `120`-`150`.
- Turn on `SaveDebugImages` and look at the PNGs in the `debug` folder and the lines in
  `translator-log.txt`.
- If a target program is chosen, make sure it is running and not minimised.

**Random words from the HUD, the minimap, button prompts or bright scenery get mixed in.**
Make the region smaller so it only covers the subtitle lines, and/or raise the brightness threshold
(for example `220`-`235`) so only the brightest text survives.

**The translation flickers or changes while a line is still appearing.**
Increase the read interval (for example `400` ms) so a line has to stay on screen longer before it is
translated.

**Translations stopped working.**
See the log (`translator-log.txt`) for `translation error` lines. The free Google endpoints used by
the tool are unofficial and can be rate-limited or changed at any time (see Limitations).

**The update failed.**
The tool starts the previous version again and says so. Details are in `translator-log.txt` (lines
starting with `updater:`). The files of the version before the update are in the `previous` folder.

## Privacy

- The **text read from the subtitle area is sent to Google** (`clients5.google.com` and, as a
  fallback, `translate.googleapis.com`) to be translated. Nothing else is sent: no images, no
  account, no identifier other than what any HTTP request contains.
- The **update check** sends an anonymous request to `api.github.com` (with the tool's name and
  version as the User-Agent); an update download comes from GitHub. You can turn off the automatic
  check.
- Screen images are only processed in memory. They are written to disk only if you enable
  `SaveDebugImages`.
- `translator-log.txt` contains the recognised and translated lines and stays on your computer.
  It is deleted and restarted when it grows beyond about 2 MB.

## Limitations

- **The Google Translate endpoints are unofficial** (the same free endpoints used by browser
  extensions). They are not a documented API, may be rate-limited, and may stop working at any
  time. Translation quality is machine translation quality.
- **Accuracy depends on the subtitle style.** Bright (white) text with a dark outline or shadow works
  best. Thin fonts, coloured or semi-transparent text, subtitles on a bright background, or very small
  text at low resolutions are read less reliably.
- **Per-game tuning may be needed.** Every game places and styles subtitles differently, so you may
  need to pick the region and adjust the brightness threshold once per game.
- Exclusive fullscreen is not supported (use borderless or windowed).
- Only one subtitle area is read. Speaker names, choices or text elsewhere on screen are ignored
  unless they are inside the region.
- The overlay is excluded from screen capture, so it will not appear in your screenshots, recordings
  or streams. This is intentional (it also stops the tool from reading its own translation).
- The exe is not code-signed.
- Windows only. For macOS, see [SubTranslator for Mac](https://github.com/mcozcan/SubTranslatorAllPlatform).

## License

[MIT](../LICENSE) · Made by [mcozcan.com](https://mcozcan.com)

---

<a id="türkçe"></a>

# Türkçe

## SubTranslator: dizi, film, video ve oyunlar için Türkçe çeviri programı

Türkçe altyazısı olmayan **dizi ve filmleri**, YouTube videolarını ve Türkçe yaması olmayan **oyunları**
Türkçe altyazıyla izlemek ya da oynamak için ücretsiz bir **altyazı çeviri programı**. Ekrandaki
İngilizce altyazıları otomatik olarak Türkçeye çevirir; kurulum, yama ya da dosyalara dokunma
gerektirmez. Türkçe dışında istediğiniz dile de çevirir.

🍎 **Mac kullanıyorsanız:** [SubTranslator for Mac](https://github.com/mcozcan/SubTranslatorAllPlatform)

**Windows için canlı, ekran üstü altyazı çevirisi.** Araç bir video oynatıcının, tarayıcının ya da
oyunun altyazı bölgesini izler, metni Windows'un içinde gelen OCR (metin tanıma) motoruyla okur,
çevirir ve çeviriyi siz izlerken ya da oynarken orijinal altyazının tam üstünde gösterir.

**Altyazıları ekranda yazı olarak gösteren ve pencereli ya da kenarlıksız pencerede çalışan her oyun
veya video oynatıcıyla** çalışır. İzlediğiniz programa kod enjekte etmez, onu değiştirmez, belleğini
okumaz; ekran görüntüsü alan bir araç gibi yalnızca ekrana bakar.

![Ana pencere (Türkçe arayüz)](../docs/screenshots/windows/main-window-dark-tr.png)

- **İstediğiniz dile çevirir.** Hedef dili pencereden ya da tepsi menüsünden seçersiniz (20 yaygın dil
  hazır, ayrıca Google Çeviri'nin desteklediği her dil kodu); değişiklik anında uygulanır. Kaynak dil
  varsayılan olarak otomatik algılanır. Hazır ayarda hedef dil Türkçedir, ama **Türkçe yalnızca
  varsayılandır**.
- **Her şey tek pencerede:** diller, hedef pencere, okunan ve çevrilen metnin canlı önizlemesi,
  altyazı alanı (doğrudan oyunun üstünde çizilir), çeviri kutusunun görünümü ve okuma hızı. Her
  değişiklik anında uygulanır ve kaydedilir. Türkçe ve İngilizce arayüz; koyu, açık ya da Windows'a
  uyan tema.
- **GitHub'dan güncelleme:** pencerede ve tepsi menüsünde *Güncellemeleri denetle*, ayrıca isteğe bağlı
  olarak açılışta (günde en fazla bir kez) denetim. Siz *Güncelle*'ye basmadan hiçbir şey kurulmaz.
- Kurulum, hesap veya API anahtarı gerekmez.
- Çeviri kutusu tıklamaları geçirir, odağı hiçbir zaman almaz, ekran görüntülerinde ve kayıtlarda
  görünmez.

[mcozcan.com](https://mcozcan.com) tarafından yapılmıştır

## Nasıl çalışır

```mermaid
flowchart LR
    A[Hedef pencere<br/>öndeki pencere ya da<br/>seçilen program] --> B[Altyazı bölgesini yakala<br/>GDI ekran kopyası<br/>her IntervalMs]
    B --> C[Sadece parlak pikseller<br/>TextBrightness]
    C --> D[Windows OCR<br/>Windows.Media.Ocr]
    D --> E{Aynı metin üst üste<br/>iki kez okundu mu?}
    E -- hayır --> B
    E -- evet --> F[Çeviri<br/>Google Çeviri<br/>+ bellek önbelleği]
    F --> G[Orijinal altyazının<br/>üstünde gösterim]
```

1. **Pencereyi bul.** Varsayılan olarak o an öndeki (etkin) pencere izlenir (aracın kendi penceresi
   öndeyken ondan önce etkin olan pencere kullanılmaya devam eder). İsterseniz tek bir programa
   sabitleyebilirsiniz.
2. **Altyazı bölgesini yakala.** Pencerenin iç alanında, genişlik ve yüksekliğin oranı olarak
   saklanan bir dikdörtgen her `IntervalMs` milisaniyede bir ekrandan kopyalanır.
3. **Yazıyı ayıkla.** Kırmızı, yeşil ve mavi değerlerinin hepsi en az `TextBrightness` olan pikseller
   siyah, geri kalan her şey beyaz yapılır. Altyazıların çoğu koyu kenarlıklı ya da gölgeli beyaz yazı
   olduğundan, arkadaki karmaşık oyun sahnesi böylece temizlenir. Neredeyse hiç parlak piksel olmayan
   ya da çok fazla parlak piksel olan (beyaz duvar, parlak gökyüzü, menü) kareler OCR yapılmadan atlanır.
4. **OCR.** Temizlenen görüntü Windows'un yerleşik OCR'ı (`Windows.Media.Ocr`) ile okunur.
5. **Bekletme.** Bir satır, aynı metin (küçük OCR farklarına izin verilerek) üst üste iki kez
   okunduktan sonra çevrilir. Böylece henüz belirmekte olan altyazılar atlanır.
6. **Çeviri.** Metin Google Çeviri'ye gönderilir ve sonuç önbelleğe alınır; tekrar eden satırlar
   yeniden gönderilmez.
7. **Gösterim.** Çeviri, orijinal altyazının üstünde (ya da hemen yukarısında) bir kutuda gösterilir
   ve altyazı kaybolduktan kısa süre sonra kaybolur.

## Gereksinimler

- **Windows 10 sürüm 2004 (Mayıs 2020 Güncelleştirmesi) veya üstü ya da Windows 11**, 64 bit.
- **[.NET 9 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0)** (x64). Yüklü değilse
  araç açılırken Windows indirme bağlantısı içeren bir mesaj gösterir.
- **İnternet bağlantısı** (çeviri için).
- **Altyazı diline uygun bir Windows OCR dili.** Windows yalnızca yüklü dilleriniz için OCR sunar.
  Dil eklemek için:
  1. **Ayarlar > Saat ve dil > Dil ve bölge**'yi açın (Windows 10: **Ayarlar > Zaman ve Dil > Dil**).
  2. **Dil ekle**'ye tıklayın, altyazının dilini seçin (örneğin *English (United States)*) ve yükleyin.
     Görüntüleme diliniz yapmanız gerekmez.
  3. Dilin isteğe bağlı özelliklerinin yüklendiğinden emin olun (temel yazma / optik karakter tanıma
     bileşeni varsayılan olarak dille birlikte yüklenir).

  Araç kaynak dille eşleşen OCR dilini seçer. *Otomatik algıla* (varsayılan) modunda yüklüyse
  İngilizce OCR'ı tercih eder. Eşleşen OCR dili yoksa Windows profilinizdeki dillere geri döner ve
  kayıt dosyasına not düşer. Aynı alfabeyi kullanan diller çoğu zaman yine çalışır, ama en iyi sonuç
  için altyazının dilini yükleyin. **Latin alfabesi dışındaki altyazılar için (Japonca, Rusça,
  Arapça, ...) kaynak dil olarak o dili seçin**; böylece uygun OCR motoru kullanılır.

## Kurulum ve çalıştırma

1. [Son sürüm](../../releases/latest) sayfasından `GameSubtitleTranslator-vX.Y.Z-win-x64.zip`
   dosyasını indirin ve yazma izniniz olan bir klasöre çıkarın (örneğin
   `Belgeler\GameSubtitleTranslator`). Araç ayarlarını ve kayıt dosyasını exe'nin yanında tutar;
   yerleşik güncelleyicinin de oradaki dosyaları değiştirebilmesi gerekir.
2. Oyununuzu veya oynatıcınızı **pencereli** ya da **kenarlıksız (tam ekran pencereli)** moda alın.
3. `GameSubtitleTranslator.exe`'yi çalıştırın. İlk açılışta ana pencere açılır; sonraki açılışlarda
   araç bildirim alanında (sistem tepsisi) başlar. Pencereyi açmak için tepsi simgesine çift tıklayın.
   Exe kod imzalı olmadığı için Windows SmartScreen bilinmeyen yayıncı uyarısı verebilir; güveniyorsanız
   *Ek bilgi > Yine de çalıştır*'ı seçin ya da kaynak koddan kendiniz derleyin.
4. **Diller** kartında hedef dili seçin.
5. Bir kez oyuna geçip pencereye dönün ve **Alanı seç**'e basın: oyun penceresi dondurulup
   karartılır, altyazıların çıktığı dikdörtgeni çizersiniz (tutamaçlarla boyutlandırın, Enter kaydeder,
   Esc iptal eder). **Canlı önizleme** kartı yakalanan görüntüyü, OCR'ın okuduğu metni ve çeviriyi
   gösterir.
6. Oynayın. Bir altyazı belirdiğinde çevirisi üstünde gösterilir. Pencereyi kapatabilirsiniz; araç
   tepside çalışmaya devam eder.

## Ana pencere

| Kart | İşlevi |
|---|---|
| **Diller** | Kaynak dil (*Otomatik algıla* ya da bir dil) ve hedef dil. *Başka bir kod…* herhangi bir [Google Çeviri dil kodunu](https://cloud.google.com/translate/docs/languages) kabul eder; örneğin `sv`, `fi`, `th`, `he`, `fa` veya `zh-TW`. **Favoriler**, **Ctrl+Alt+L**'nin sırayla geçtiği hedef dillerdir. |
| **Hedef pencere** | *Öndeki pencereyi izle* (varsayılan) ya da açık pencereler listesinden bir program. Seçilen program arka planda olsa bile okunur ve başladığı anda kullanılır. |
| **Kısayollar** | Genel kısayol tuşları (aşağıya bakın). |
| **Canlı önizleme** | Pencere açıkken: yakalanan alan (ya da siyah-beyaz *OCR görünümü*), OCR'ın okuduğu metin, çeviri ve durum. **Yazı parlaklık eşiği** kaydırıcısı, etkisini hemen görebilmeniz için buradadır. |
| **Altyazı alanı** | Geçerli alan, **Alanı seç** (oyun penceresinin üstünde çizin), **Varsayılan** ve kırmızı çerçeve anahtarı (**Ctrl+Alt+R**). |
| **Çeviri kutusu** | Geçerli ayarlarla kutunun bir örneği, yazı boyutu, kutunun opaklığı, arka plan rengi ve opaklığı, konum (orijinal altyazının *üstüne* ya da *yukarısına*). |
| **Okuma hızı** | Alanın ne sıklıkla okunacağı ve *Ayarları varsayılana döndür*. |

Üst çubukta arayüz dili (English / Türkçe), tema (koyu, açık, Windows'a uy), etkin dil çifti ve
aç/kapa anahtarı bulunur. Alt çubukta sürüm, emeği geçen (*mcozcan.com tarafından yapılmıştır*), bu
depoya bağlantı, **Güncellemeleri denetle**, kayıt dosyası, `settings.json` ve kendi kendine test yer
alır.

## Kısayollar ve tepsi menüsü

| Kısayol | İşlev |
|---|---|
| **Ctrl+Alt+T** | Çeviriyi aç / kapat (bildirimde etkin dil çifti gösterilir). |
| **Ctrl+Alt+R** | Okunan alanın etrafındaki kırmızı çerçeveyi göster / gizle. |
| **Ctrl+Alt+L** | Sıradaki favori hedef dile geç. |

Tepsi simgesinin menüsünde aynı işlevler ile *Hedef dil*, *Kaynak dil*, *Ayarlar…* (pencereyi açar),
*Kayıt dosyasını aç*, *Güncellemeleri denetle*, *Açılışta güncellemeleri denetle*, sürüm ve emeği geçen
(mcozcan.com'u açar) ve *Çıkış* bulunur. Yeni sürüm varsa en üstte *Güncelle* görünür. Kısayollardan
biri başka bir program tarafından kullanılıyorsa araç bunu bildirir; o zaman tepsi menüsünü
kullanabilirsiniz.

## Güncellemeler

- **Güncellemeleri denetle** (pencerenin alt çubuğu ya da tepsi menüsü) GitHub'a bu deponun son
  sürümünü sorar (`api.github.com/repos/mcozcan/SubTranslatorAllPlatform/releases/latest`).
- Açılışta aynı denetim arka planda, kısa bir zaman aşımıyla, günde en fazla bir kez yapılır.
  Başarısız olursa (internet yok, GitHub erişilemiyor) hiçbir şey gösterilmez. Tepsi menüsündeki
  *Açılışta güncellemeleri denetle* ile ya da `"CheckForUpdates": false` ile kapatabilirsiniz.
- Daha yeni bir sürüm varsa pencerenin üstünde bir şerit belirir (*Yenilikler* sürüm notlarını
  gösterir), tepside de bir bildirim ve *Güncelle* öğesi çıkar. **Siz Güncelle'ye basmadan hiçbir şey
  indirilmez ya da kurulmaz.**
- **Güncelle**, sürümün zip dosyasını geçici klasöre indirir, GitHub'ın dosya için yayınladığı SHA-256
  özetiyle (varsa) doğrular, açar ve aracı kapatır. Gizli bir yardımcı yeni dosyaları program klasörüne
  kopyalar; `settings.json`, kayıt dosyası ve `debug` klasörü korunur; ardından araç yeniden başlar.
  Önceki sürüm `previous` klasöründe saklanır; kopyalama başarısız olursa önceki dosyalar otomatik
  olarak geri yüklenir.
- Program klasörü salt okunursa (örneğin `Program Files` içinde) araç bunu açıklar ve yeni sürümü
  kendiniz indirip çıkarabilmeniz için sürüm sayfasını açar.

## Diğer seçenekler

### Oyunu çevirmenle birlikte başlatma

```
GameSubtitleTranslator.exe --game "D:\Oyunlar\BirOyun\Oyun.exe"
```

Önce verilen programı başlatır, penceresi kapandıktan yaklaşık 20 saniye sonra çevirmeni de kapatır.
(`--oyun` da aynı işi yapar.) Bu modda hedef program seçilmemişse başlattığınız exe'nin işlem adı
izlenir. Oyun bir başlatıcı (launcher) üzerinden açılıyor ve başka bir işlem adıyla çalışıyorsa
programı *Hedef pencere* kartında seçin.

### Kendi kendine test

```
GameSubtitleTranslator.exe --test
```

Gürültülü bir zemin üzerine üç örnek altyazı çizer, bunları OCR ve çeviriden geçirir ve sonucu exe'nin
yanındaki `selftest-result.txt` dosyasına yazar. Çıkış kodu `0` ise tüm örnekler okunup çevrilmiştir.
Oyun açmadan OCR'ın ve internet bağlantısının çalıştığını kontrol etmek için kullanın.
Yalnızca o çalıştırma için başka bir dil çifti denemek isterseniz `--target <kod>` ve/veya
`--source <kod>` ekleyin; örneğin `GameSubtitleTranslator.exe --test --target de`. Aynı test
pencerenin alt çubuğundan da (*Kendi kendine test*) çalışır.

### Kaynak koddan derleme

.NET 9 SDK gerekir.

```
git clone https://github.com/mcozcan/SubTranslatorAllPlatform.git
cd SubTranslatorAllPlatform/windows
dotnet publish src -c Release -o out
dotnet test tests\GameSubtitleTranslator.Tests
```

Testler güncelleme mantığını (sürüm karşılaştırma, sürüm bilgisinin okunması, dosya ve özet seçimi,
geçici klasörlerde dosya değiştirme / geri alma adımı) kapsar; hiçbir pencere açmazlar.

## Ayarlar

Penceredeki her değişiklik anında exe'nin yanındaki `settings.json` dosyasına kaydedilir. Dosyayı
herhangi bir metin düzenleyiciyle de değiştirebilirsiniz (pencerenin alt çubuğu > *settings.json*);
bunu araç kapalıyken yapın, çünkü araç dosyayı açılışta okur ve pencerede bir şey değiştirdiğinizde
yazar.

| Ayar | Varsayılan | Açıklama |
|---|---|---|
| `RegionLeft`, `RegionTop` | `0.12`, `0.76` | Altyazı alanının sol üst köşesi, pencere genişliği ve yüksekliğinin oranı olarak (0 = sol / üst, 1 = sağ / alt). *Alanı seç* ile ayarlanır. |
| `RegionWidth`, `RegionHeight` | `0.76`, `0.20` | Altyazı alanının boyutu, pencerenin oranı olarak. |
| `TextBrightness` | `200` | 0-255. Bir piksel ancak R, G ve B değerlerinin hepsi en az bu değer ise yazı sayılır. Gri veya soluk altyazılar için düşürün, parlak manzara yazı diye okunuyorsa yükseltin. |
| `IntervalMs` | `250` | Bölgenin kaç milisaniyede bir yakalanacağı (en az 100). |
| `FontSize` | `24` | Çeviri kutusunun yazı boyutu (punto). |
| `OverlayOpacity` | `1.0` | Tüm çeviri kutusunun opaklığı, 0.2-1. |
| `BoxColor`, `BoxOpacity` | `"#000000"`, `0.8` | Çeviri kutusunun arka plan rengi ve opaklığı (0-1). |
| `OverlayPosition` | `"Over"` | `"Over"` = orijinal altyazının üstüne, `"Above"` = altyazı alanının hemen yukarısına. |
| `WindowProcess` | `""` | Boş = öndeki pencereyi izle. Değilse izlenecek programın işlem adı (ya da başı), `.exe` olmadan. |
| `SourceLanguage` | `"auto"` | Altyazıların dili (Google Çeviri kodu). `"auto"` dili Google'ın algılamasını sağlar; OCR bu durumda İngilizceyi, yoksa Windows profil dillerinizi kullanır. |
| `TargetLanguage` | `"tr"` | Çevrilecek dil (Google Çeviri kodu); örneğin `"de"`, `"es"`, `"pt"`, `"ja"`, `"zh-CN"`. **Türkçe yalnızca varsayılandır.** |
| `FavoriteTargets` | `["tr","en","de"]` | **Ctrl+Alt+L**'nin sırayla geçtiği hedef diller. |
| `UiLanguage` | `""` | Arayüz dili: `""` = Windows'a uy, `"en"` ya da `"tr"`. |
| `Theme` | `"Dark"` | `"Dark"`, `"Light"` ya da `"System"`. |
| `CheckForUpdates` | `true` | Açılışta GitHub'da yeni sürüm olup olmadığına bak (günde en fazla bir kez). |
| `LastUpdateCheck` | `null` | Son otomatik denetimin zamanı (UTC); araç yazar. |
| `SaveDebugImages` | `false` | `true` olursa yakalanan alanın PNG görüntüsünü 5 saniyede bir `debug` klasörüne kaydeder (en yeni 40 tanesi tutulur) ve okunanı kayda yazar. |

## Sorun giderme

**Çeviri hiç görünmüyor / oyunun arkasında kalıyor.**
Özel (exclusive) tam ekran oyunlar doğrudan ekrana çizer ve normal bir pencere üstlerinde
gösterilemez (ekran yakalama da siyah görüntü döndürebilir). Oyunu **kenarlıksız** ya da
**pencereli** moda alın.

**Canlı önizleme "Hedef pencere yok" diyor.**
*Öndeki pencereyi izle* modunda araç, kendi penceresinden önce etkin olan pencereyi okur. Oyununuza
bir kez tıklayın (simge durumunda olmamalı) ve geri dönün ya da oyunu *Hedef pencere* kartında seçin.

**Kırmızı çerçeve (Ctrl+Alt+R) yanlış yerde.**
*Alanı seç*'e basıp alanı yeniden çizin. Değerler pencerenin oranı olduğu için çözünürlüğü
değiştirdiğinizde de geçerli kalır. Alanı olabildiğince küçük tutun: yalnızca altyazı satırlarının
çıktığı yer.

**Hiçbir şey okunmuyor.**
- Bir OCR dilinin yüklü olduğunu kontrol edin (Gereksinimler'e bakın) ve kendi kendine testi çalıştırın.
- Canlı önizlemedeki *OCR görünümü*'ne bakın. Altyazılar saf beyaz değilse (açık gri, sarı, soluk)
  yazı parlaklık eşiğini örneğin `170` veya `150`'ye düşürün. Sarı altyazıların mavi değeri düşüktür;
  `120`-`150` civarı gerekebilir.
- `SaveDebugImages`'ı açın; `debug` klasöründeki PNG'lere ve `translator-log.txt`'deki satırlara bakın.
- Bir hedef program seçtiyseniz çalıştığından ve simge durumunda olmadığından emin olun.

**Arayüzden, mini haritadan, tuş ipuçlarından ya da parlak manzaradan rastgele kelimeler karışıyor.**
Bölgeyi yalnızca altyazı satırlarını kapsayacak kadar küçültün ve/veya yalnızca en parlak yazı kalsın
diye parlaklık eşiğini yükseltin (örneğin `220`-`235`).

**Satır belirirken çeviri titriyor ya da değişiyor.**
Okuma aralığını artırın (örneğin `400` ms); böylece bir satırın çevrilmeden önce ekranda daha uzun
kalması gerekir.

**Çeviriler çalışmayı bıraktı.**
Kayıt dosyasında (`translator-log.txt`) `translation error` satırlarına bakın. Aracın kullandığı
ücretsiz Google adresleri resmi değildir; her an sınırlanabilir veya değişebilir (Sınırlamalar
bölümüne bakın).

**Güncelleme başarısız oldu.**
Araç önceki sürümü yeniden başlatır ve bunu bildirir. Ayrıntılar `translator-log.txt` dosyasındadır
(`updater:` ile başlayan satırlar). Güncellemeden önceki sürümün dosyaları `previous` klasöründedir.

## Gizlilik

- **Altyazı alanından okunan metin çeviri için Google'a gönderilir** (`clients5.google.com`, yedek
  olarak `translate.googleapis.com`). Başka hiçbir şey gönderilmez: görüntü, hesap ya da her HTTP
  isteğinde bulunan bilgiler dışında bir tanımlayıcı yoktur.
- **Güncelleme denetimi** `api.github.com` adresine anonim bir istek gönderir (User-Agent olarak aracın
  adı ve sürümü); güncelleme indirmesi GitHub'dan yapılır. Otomatik denetimi kapatabilirsiniz.
- Ekran görüntüleri yalnızca bellekte işlenir. Diske ancak `SaveDebugImages`'ı açarsanız yazılır.
- `translator-log.txt` tanınan ve çevrilen satırları içerir ve bilgisayarınızda kalır. Yaklaşık 2 MB'ı
  geçince silinip yeniden başlatılır.

## Sınırlamalar

- **Google Çeviri adresleri resmi değildir** (tarayıcı eklentilerinin kullandığı ücretsiz adreslerin
  aynısı). Belgelenmiş bir API değildir; sınırlanabilir ve her an çalışmayı bırakabilir. Çeviri kalitesi
  makine çevirisi kalitesindedir.
- **Doğruluk altyazının stiline bağlıdır.** Koyu kenarlıklı ya da gölgeli parlak (beyaz) yazı en iyi
  sonucu verir. İnce yazı tipleri, renkli veya yarı saydam yazılar, parlak zemin üzerindeki altyazılar
  ya da düşük çözünürlükte çok küçük yazılar daha az güvenilir okunur.
- **Oyuna göre ayar gerekebilir.** Her oyun altyazıyı farklı yere ve farklı stilde koyar; alanı ve
  parlaklık eşiğini oyun başına bir kez ayarlamanız gerekebilir.
- Özel (exclusive) tam ekran desteklenmez (kenarlıksız ya da pencereli kullanın).
- Yalnızca tek bir altyazı alanı okunur. Bölgenin dışındaki konuşmacı adları, seçenekler veya diğer
  yazılar yok sayılır.
- Çeviri kutusu ekran yakalamanın dışında tutulur; ekran görüntülerinizde, kayıtlarınızda veya
  yayınlarınızda görünmez. Bu bilinçli bir tercihtir (aracın kendi çevirisini okumasını da engeller).
- Exe kod imzalı değildir.
- Yalnızca Windows. Mac için [SubTranslator for Mac](https://github.com/mcozcan/SubTranslatorAllPlatform).

## Lisans

[MIT](../LICENSE) · [mcozcan.com](https://mcozcan.com) tarafından yapılmıştır
