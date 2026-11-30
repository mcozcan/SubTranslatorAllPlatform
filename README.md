# Game Subtitle Translator

**Live, on-screen subtitle translation for Windows.** The tool watches the subtitle area of a game
(or a video player), reads the text with the OCR engine that is built into Windows, translates it and
draws the translation right on top of the original subtitle, while you play.

It works with **any game or video player that shows subtitles as on-screen text in a windowed or
borderless window**. It does not inject into, patch or read the memory of the program you are
watching; it only looks at the screen, the same way a screenshot tool does.

> **[Türkçe açıklama aşağıda](#türkçe)**

- **Translate into any language.** Pick the target language from the tray menu (20 common languages
  built in, plus *Other...* for any Google Translate language code); the change applies instantly.
  The source language is detected automatically by default. Out of the box the target is Turkish.
- Small: a single ~50 KB program plus the Windows SDK interop libraries. No installer, no account,
  no API key.
- The overlay is click-through, never takes focus, and is hidden from screenshots and screen
  recordings.

---

## How it works

```mermaid
flowchart LR
    A[Target window<br/>foreground window or<br/>configured process] --> B[Capture subtitle region<br/>GDI screen copy<br/>every IntervalMs]
    B --> C[Keep only bright pixels<br/>TextBrightness]
    C --> D[Windows OCR<br/>Windows.Media.Ocr]
    D --> E{Same text read<br/>twice in a row?}
    E -- no --> B
    E -- yes --> F[Translate<br/>Google Translate<br/>+ in-memory cache]
    F --> G[Overlay on top of<br/>the original subtitle]
```

1. **Find the window.** By default the tool follows whatever window is in the foreground. You can
   pin it to one program instead with `WindowProcess`.
2. **Capture the subtitle region.** A rectangle of the window's client area, given as fractions of its
   width and height (`RegionLeft`, `RegionTop`, `RegionWidth`, `RegionHeight`), is copied from the
   screen every `IntervalMs` milliseconds.
3. **Isolate the text.** Pixels whose red, green and blue values are all at least `TextBrightness`
   become black, everything else becomes white. Most subtitles are white text with a dark outline or
   shadow, so this removes the busy game scene behind them. Frames with almost no bright pixels, or
   with too many (a white wall, a bright sky, a menu), are skipped without running OCR.
4. **OCR.** The cleaned image is read with Windows' built-in OCR (`Windows.Media.Ocr`).
5. **Debounce.** A line is only translated after the same text (allowing a few OCR differences) has
   been read twice in a row. This skips subtitles that are still fading or typing in.
6. **Translate.** The text is sent to Google Translate and the result is cached, so repeated lines
   are not sent again.
7. **Show.** The translation is drawn in a dark, semi-transparent box over the original subtitle. It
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
  still work (for example a Turkish OCR engine reads English text quite well), but installing the real
  subtitle language gives the best results. **For subtitles in a non-Latin script (Japanese, Russian,
  Arabic, ...) choose that language as the source language** so the matching OCR engine is used.

## Install and run

1. Download `GameSubtitleTranslator-v1.0.0-win-x64.zip` from the
   [Releases](../../releases) page and extract it to any folder you can write to (for example
   `Documents\GameSubtitleTranslator`). The tool keeps its settings and log next to the exe.
2. Set your game or player to **windowed** or **borderless (fullscreen windowed)** mode.
3. Start `GameSubtitleTranslator.exe`. An icon appears in the notification area (system tray).
   Windows SmartScreen may warn about an unknown publisher because the exe is not code-signed;
   choose *More info > Run anyway* if you trust it, or build it yourself from source.
4. Switch to the game. When a subtitle appears, its translation is shown on top of it.
5. Press **Ctrl+Alt+R** once to see the red frame of the area that is being read. If it does not
   cover the subtitles, adjust the region in `settings.json` (see below).
6. Right-click the tray icon > **Target language** to choose the language you want to read.

## Choosing languages

Right-click the tray icon:

- **Target language**: the language the subtitles are translated into. The list contains Türkçe (tr),
  English (en), Deutsch (de), Français (fr), Español (es), Italiano (it), Português (pt), Русский (ru),
  العربية (ar), 日本語 (ja), 한국어 (ko), 中文 (zh-CN), Polski (pl), Nederlands (nl), Українська (uk),
  Azərbaycanca (az), Ελληνικά (el), हिन्दी (hi), Bahasa Indonesia (id) and Tiếng Việt (vi).
  **Other... (enter code)** accepts any
  [Google Translate language code](https://cloud.google.com/translate/docs/languages), for example
  `sv`, `fi`, `th`, `he`, `fa` or `zh-TW`.
- **Source language**: the language of the subtitles. **Auto-detect** (default) lets Google detect it;
  or pick a language from the same list / *Other...*. Choosing a source language also switches the
  OCR engine to that language if it is installed.
- **Next favorite target (Ctrl+Alt+L)**: cycles through the `FavoriteTargets` list in `settings.json`
  (default `tr`, `en`, `de`).

The current choice is checked in the menu, and the active pair (for example `Auto → DE` or
`EN → TR`) is shown in the tray icon tooltip and in the on/off notification. A change applies
immediately: the translation cache is cleared, the subtitle currently on screen is translated again
in the new language, and the choice is saved to `settings.json`.

### Optional: start a game together with the translator

```
GameSubtitleTranslator.exe --game "D:\Games\SomeGame\Game.exe"
```

This starts the given program first and closes the translator automatically about 20 seconds after
its window disappears. (`--oyun` is accepted as an alias.) In this mode, if `WindowProcess` is empty,
the translator follows the process name of the exe you launched. If the game is started through a
launcher and runs under a different process name, set `WindowProcess` yourself.

### Self-test

```
GameSubtitleTranslator.exe --test
```

Draws three sample subtitles on a noisy background, runs them through OCR and translation and writes
the result to `selftest-result.txt` next to the exe. Exit code `0` means every sample was read and
translated. Use it to check that OCR and the internet connection work, without a game.
Add `--target <code>` and/or `--source <code>` to try another language pair for that run only, for
example `GameSubtitleTranslator.exe --test --target de`.

### Build from source

Requires the .NET 9 SDK.

```
git clone https://github.com/mcozcan/game-subtitle-translator.git
cd game-subtitle-translator
dotnet publish src -c Release -o out
out\GameSubtitleTranslator.exe --test
```

## Settings

`settings.json` is created next to the exe on first start. Edit it with any text editor (tray menu >
*Open settings*) and restart the tool to apply changes. (Language choices made in the tray menu are
saved here automatically and apply at once.)

| Setting | Default | Description |
|---|---|---|
| `RegionLeft` | `0.12` | Left edge of the subtitle area, as a fraction of the window width (0 = left, 1 = right). |
| `RegionTop` | `0.76` | Top edge of the subtitle area, as a fraction of the window height (0 = top, 1 = bottom). |
| `RegionWidth` | `0.76` | Width of the subtitle area, as a fraction of the window width. |
| `RegionHeight` | `0.20` | Height of the subtitle area, as a fraction of the window height. |
| `TextBrightness` | `200` | 0-255. A pixel counts as text only if its R, G and B are all at least this value. Lower it for greyish or dim subtitles, raise it if bright scenery gets read as text. |
| `IntervalMs` | `250` | How often the region is captured, in milliseconds (minimum 100). Higher values use less CPU but react more slowly. |
| `FontSize` | `24` | Font size of the translation overlay. |
| `WindowProcess` | `""` | Empty = translate the foreground window. Otherwise the process name (or its beginning) of the program to watch, without `.exe`, as shown in Task Manager > Details. |
| `SourceLanguage` | `"auto"` | Language of the subtitles (Google Translate code). `"auto"` lets Google detect it; OCR then prefers English, else your Windows profile languages. |
| `TargetLanguage` | `"tr"` | Language to translate into (Google Translate code), for example `"de"`, `"es"`, `"pt"`, `"ja"`, `"zh-CN"`. Can also be changed from the tray menu. |
| `FavoriteTargets` | `["tr","en","de"]` | Target languages that **Ctrl+Alt+L** cycles through. |
| `SaveDebugImages` | `false` | When `true`, saves a PNG of the captured area every 5 seconds into the `debug` folder (the newest 40 are kept) and logs what was read. Useful when tuning the region or brightness. |

Example for German → English on a program called `MyPlayer.exe`:

```json
{
  "RegionLeft": 0.1,
  "RegionTop": 0.8,
  "RegionWidth": 0.8,
  "RegionHeight": 0.15,
  "TextBrightness": 190,
  "IntervalMs": 250,
  "FontSize": 22,
  "WindowProcess": "MyPlayer",
  "SourceLanguage": "de",
  "TargetLanguage": "en",
  "FavoriteTargets": ["en", "tr"],
  "SaveDebugImages": false
}
```

## Hotkeys and tray menu

| Hotkey | Action |
|---|---|
| **Ctrl+Alt+T** | Turn translation on / off (the notification shows the active language pair). |
| **Ctrl+Alt+R** | Show / hide a red frame around the area that is being read. |
| **Ctrl+Alt+L** | Switch to the next language in `FavoriteTargets`. |

The tray icon menu offers the same actions plus *Target language*, *Source language*,
*Open settings*, *Open log* and *Exit*. If another program already uses one of the hotkeys, the tool
tells you and you can use the tray menu.

## Troubleshooting

**The translation never appears / appears behind the game.**
Exclusive fullscreen games draw directly to the display, and no normal window can be shown on top of
them (screen capture may also return a black image). Switch the game to **borderless** or
**windowed** mode.

**The red frame (Ctrl+Alt+R) is in the wrong place.**
Change `RegionLeft`, `RegionTop`, `RegionWidth` and `RegionHeight` in `settings.json` and restart.
The values are fractions of the window, so they keep working when you change the resolution. Keep
the area as small as possible: just the lines where subtitles appear.

**Nothing is read.**
- Check that an OCR language is installed (see Requirements) and run `--test`.
- If the subtitles are not pure white (light grey, yellow, dim), lower `TextBrightness`, for example
  to `170` or `150`. Yellow subtitles have a low blue value and may need `TextBrightness` around
  `120`-`150`.
- Turn on `SaveDebugImages` and look at the PNGs in the `debug` folder and the lines in
  `translator-log.txt` to see what the tool actually captures and reads.
- If `WindowProcess` is set, make sure the name matches the process in Task Manager > Details.

**Random words from the HUD, the minimap, button prompts or bright scenery get mixed in.**
Make the region smaller so it only covers the subtitle lines, and/or raise `TextBrightness`
(for example `220`-`235`) so only the brightest text survives.

**The translation flickers or changes while a line is still appearing.**
Increase `IntervalMs` (for example `400`) so a line has to stay on screen longer before it is
translated.

**Translations stopped working.**
See the log (`translator-log.txt`) for `translation error` lines. The free Google endpoints used by
the tool are unofficial and can be rate-limited or changed at any time (see Privacy and limitations).

## Privacy

- The **text read from the subtitle area is sent to Google** (`clients5.google.com` and, as a
  fallback, `translate.googleapis.com`) to be translated. Nothing else is sent: no images, no
  account, no identifier other than what any HTTP request contains.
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
  need to adjust the region and `TextBrightness` once per game.
- Exclusive fullscreen is not supported (use borderless or windowed).
- Only one subtitle area is read. Speaker names, choices or text elsewhere on screen are ignored
  unless they are inside the region.
- The overlay is excluded from screen capture, so it will not appear in your screenshots, recordings
  or streams. This is intentional (it also stops the tool from reading its own translation).
- Windows only.

## License

[MIT](LICENSE)

---

<a id="türkçe"></a>

# Türkçe

## Oyun Altyazı Çevirmeni

**Windows için canlı, ekran üstü altyazı çevirisi.** Araç bir oyunun (ya da video oynatıcının)
altyazı bölgesini izler, metni Windows'un içinde gelen OCR (metin tanıma) motoruyla okur, çevirir
ve çeviriyi siz oynarken orijinal altyazının tam üstünde gösterir.

**Altyazıları ekranda yazı olarak gösteren ve pencereli ya da kenarlıksız pencerede çalışan her oyun
veya video oynatıcıyla** çalışır. İzlediğiniz programa kod enjekte etmez, onu değiştirmez, belleğini
okumaz; ekran görüntüsü alan bir araç gibi yalnızca ekrana bakar.

- **İstediğiniz dile çevirir.** Hedef dili tepsi menüsünden seçersiniz (20 yaygın dil hazır, ayrıca
  Google Çeviri'nin desteklediği her dil kodu için *Other...*); değişiklik anında uygulanır. Kaynak dil
  varsayılan olarak otomatik algılanır. Hazır ayarda hedef dil Türkçedir, ama **Türkçe yalnızca
  varsayılandır**.
- Küçüktür: ~50 KB'lık tek bir program ve Windows SDK kütüphaneleri. Kurulum, hesap veya API anahtarı
  gerekmez.
- Çeviri kutusu tıklamaları geçirir, odağı hiçbir zaman almaz, ekran görüntülerinde ve kayıtlarda
  görünmez.

## Nasıl çalışır

```mermaid
flowchart LR
    A[Hedef pencere<br/>öndeki pencere ya da<br/>ayarlanan işlem] --> B[Altyazı bölgesini yakala<br/>GDI ekran kopyası<br/>her IntervalMs]
    B --> C[Sadece parlak pikseller<br/>TextBrightness]
    C --> D[Windows OCR<br/>Windows.Media.Ocr]
    D --> E{Aynı metin üst üste<br/>iki kez okundu mu?}
    E -- hayır --> B
    E -- evet --> F[Çeviri<br/>Google Çeviri<br/>+ bellek önbelleği]
    F --> G[Orijinal altyazının<br/>üstünde gösterim]
```

1. **Pencereyi bul.** Varsayılan olarak o an öndeki (etkin) pencere izlenir. İsterseniz
   `WindowProcess` ile tek bir programa sabitleyebilirsiniz.
2. **Altyazı bölgesini yakala.** Pencerenin iç alanında, genişlik ve yüksekliğin oranı olarak
   verilen bir dikdörtgen (`RegionLeft`, `RegionTop`, `RegionWidth`, `RegionHeight`) her
   `IntervalMs` milisaniyede bir ekrandan kopyalanır.
3. **Yazıyı ayıkla.** Kırmızı, yeşil ve mavi değerlerinin hepsi en az `TextBrightness` olan pikseller
   siyah, geri kalan her şey beyaz yapılır. Altyazıların çoğu koyu kenarlıklı ya da gölgeli beyaz yazı
   olduğundan, arkadaki karmaşık oyun sahnesi böylece temizlenir. Neredeyse hiç parlak piksel olmayan
   ya da çok fazla parlak piksel olan (beyaz duvar, parlak gökyüzü, menü) kareler OCR yapılmadan atlanır.
4. **OCR.** Temizlenen görüntü Windows'un yerleşik OCR'ı (`Windows.Media.Ocr`) ile okunur.
5. **Bekletme.** Bir satır, aynı metin (küçük OCR farklarına izin verilerek) üst üste iki kez
   okunduktan sonra çevrilir. Böylece henüz belirmekte olan altyazılar atlanır.
6. **Çeviri.** Metin Google Çeviri'ye gönderilir ve sonuç önbelleğe alınır; tekrar eden satırlar
   yeniden gönderilmez.
7. **Gösterim.** Çeviri, orijinal altyazının üstünde koyu, yarı saydam bir kutuda gösterilir ve
   altyazı kaybolduktan kısa süre sonra kaybolur.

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

  Araç kaynak dille eşleşen OCR dilini seçer. *Auto-detect* (otomatik, varsayılan) modunda yüklüyse
  İngilizce OCR'ı tercih eder. Eşleşen OCR dili yoksa Windows profilinizdeki dillere geri döner ve
  kayıt dosyasına not düşer. Aynı alfabeyi kullanan diller çoğu zaman yine çalışır (örneğin Türkçe OCR
  motoru İngilizce metni oldukça iyi okur), ama en iyi sonuç için altyazının dilini yükleyin. **Latin
  alfabesi dışındaki altyazılar için (Japonca, Rusça, Arapça, ...) kaynak dil olarak o dili seçin**;
  böylece uygun OCR motoru kullanılır.

## Kurulum ve çalıştırma

1. [Releases](../../releases) sayfasından `GameSubtitleTranslator-v1.0.0-win-x64.zip` dosyasını
   indirin ve yazma izniniz olan bir klasöre çıkarın (örneğin `Belgeler\GameSubtitleTranslator`).
   Araç ayarlarını ve kayıt dosyasını exe'nin yanında tutar.
2. Oyununuzu veya oynatıcınızı **pencereli** ya da **kenarlıksız (tam ekran pencereli)** moda alın.
3. `GameSubtitleTranslator.exe`'yi çalıştırın. Bildirim alanında (sistem tepsisi) bir simge belirir.
   Exe kod imzalı olmadığı için Windows SmartScreen bilinmeyen yayıncı uyarısı verebilir; güveniyorsanız
   *Ek bilgi > Yine de çalıştır*'ı seçin ya da kaynak koddan kendiniz derleyin.
4. Oyuna geçin. Bir altyazı belirdiğinde çevirisi üstünde gösterilir.
5. Okunan alanın kırmızı çerçevesini görmek için bir kez **Ctrl+Alt+R**'ye basın. Altyazıları
   kapsamıyorsa `settings.json`'daki bölgeyi ayarlayın (aşağıya bakın).
6. Okumak istediğiniz dili seçmek için tepsi simgesine sağ tıklayın > **Target language**.

## Dil seçimi

Tepsi simgesine sağ tıklayın:

- **Target language** (hedef dil): altyazıların çevrileceği dil. Listede Türkçe (tr), English (en),
  Deutsch (de), Français (fr), Español (es), Italiano (it), Português (pt), Русский (ru), العربية (ar),
  日本語 (ja), 한국어 (ko), 中文 (zh-CN), Polski (pl), Nederlands (nl), Українська (uk),
  Azərbaycanca (az), Ελληνικά (el), हिन्दी (hi), Bahasa Indonesia (id) ve Tiếng Việt (vi) bulunur.
  **Other... (enter code)** herhangi bir
  [Google Çeviri dil kodunu](https://cloud.google.com/translate/docs/languages) kabul eder; örneğin
  `sv`, `fi`, `th`, `he`, `fa` veya `zh-TW`.
- **Source language** (kaynak dil): altyazıların dili. **Auto-detect** (varsayılan) dili Google'ın
  algılamasını sağlar; ya da aynı listeden / *Other...* ile bir dil seçin. Kaynak dil seçmek, yüklüyse
  OCR motorunu da o dile geçirir.
- **Next favorite target (Ctrl+Alt+L)**: `settings.json`'daki `FavoriteTargets` listesinde sıradaki
  dile geçer (varsayılan `tr`, `en`, `de`).

Geçerli seçim menüde işaretli görünür; etkin dil çifti (örneğin `Auto → DE` ya da `EN → TR`) tepsi
simgesinin ipucunda ve aç/kapa bildiriminde gösterilir. Değişiklik hemen uygulanır: çeviri önbelleği
temizlenir, ekrandaki altyazı yeni dilde yeniden çevrilir ve seçim `settings.json`'a kaydedilir.

### İsteğe bağlı: oyunu çevirmenle birlikte başlatma

```
GameSubtitleTranslator.exe --game "D:\Oyunlar\BirOyun\Oyun.exe"
```

Önce verilen programı başlatır, penceresi kapandıktan yaklaşık 20 saniye sonra çevirmeni de kapatır.
(`--oyun` da aynı işi yapar.) Bu modda `WindowProcess` boşsa, başlattığınız exe'nin işlem adı izlenir.
Oyun bir başlatıcı (launcher) üzerinden açılıyor ve başka bir işlem adıyla çalışıyorsa
`WindowProcess`'i kendiniz ayarlayın.

### Kendi kendine test

```
GameSubtitleTranslator.exe --test
```

Gürültülü bir zemin üzerine üç örnek altyazı çizer, bunları OCR ve çeviriden geçirir ve sonucu exe'nin
yanındaki `selftest-result.txt` dosyasına yazar. Çıkış kodu `0` ise tüm örnekler okunup çevrilmiştir.
Oyun açmadan OCR'ın ve internet bağlantısının çalıştığını kontrol etmek için kullanın.
Yalnızca o çalıştırma için başka bir dil çifti denemek isterseniz `--target <kod>` ve/veya
`--source <kod>` ekleyin; örneğin `GameSubtitleTranslator.exe --test --target de`.

### Kaynak koddan derleme

.NET 9 SDK gerekir.

```
git clone https://github.com/mcozcan/game-subtitle-translator.git
cd game-subtitle-translator
dotnet publish src -c Release -o out
out\GameSubtitleTranslator.exe --test
```

## Ayarlar

`settings.json` ilk açılışta exe'nin yanında oluşturulur. Herhangi bir metin düzenleyiciyle açın
(tepsi menüsü > *Open settings*) ve değişikliklerin geçerli olması için aracı yeniden başlatın.
(Tepsi menüsünden yapılan dil seçimleri buraya otomatik kaydedilir ve hemen uygulanır.)

| Ayar | Varsayılan | Açıklama |
|---|---|---|
| `RegionLeft` | `0.12` | Altyazı alanının sol kenarı, pencere genişliğinin oranı olarak (0 = sol, 1 = sağ). |
| `RegionTop` | `0.76` | Altyazı alanının üst kenarı, pencere yüksekliğinin oranı olarak (0 = üst, 1 = alt). |
| `RegionWidth` | `0.76` | Altyazı alanının genişliği, pencere genişliğinin oranı olarak. |
| `RegionHeight` | `0.20` | Altyazı alanının yüksekliği, pencere yüksekliğinin oranı olarak. |
| `TextBrightness` | `200` | 0-255. Bir piksel ancak R, G ve B değerlerinin hepsi en az bu değer ise yazı sayılır. Gri veya soluk altyazılar için düşürün, parlak manzara yazı diye okunuyorsa yükseltin. |
| `IntervalMs` | `250` | Bölgenin kaç milisaniyede bir yakalanacağı (en az 100). Yüksek değer daha az işlemci kullanır ama daha geç tepki verir. |
| `FontSize` | `24` | Çeviri kutusunun yazı boyutu. |
| `WindowProcess` | `""` | Boş = öndeki pencereyi çevir. Değilse izlenecek programın işlem adı (ya da başı), `.exe` olmadan, Görev Yöneticisi > Ayrıntılar'da göründüğü gibi. |
| `SourceLanguage` | `"auto"` | Altyazıların dili (Google Çeviri kodu). `"auto"` dili Google'ın algılamasını sağlar; OCR bu durumda İngilizceyi, yoksa Windows profil dillerinizi kullanır. |
| `TargetLanguage` | `"tr"` | Çevrilecek dil (Google Çeviri kodu); örneğin `"de"`, `"es"`, `"pt"`, `"ja"`, `"zh-CN"`. Tepsi menüsünden de değiştirilebilir. **Türkçe yalnızca varsayılandır.** |
| `FavoriteTargets` | `["tr","en","de"]` | **Ctrl+Alt+L**'nin sırayla geçtiği hedef diller. |
| `SaveDebugImages` | `false` | `true` olursa yakalanan alanın PNG görüntüsünü 5 saniyede bir `debug` klasörüne kaydeder (en yeni 40 tanesi tutulur) ve okunanı kayda yazar. Bölge ve parlaklık ayarlarken işe yarar. |

## Kısayollar ve tepsi menüsü

| Kısayol | İşlev |
|---|---|
| **Ctrl+Alt+T** | Çeviriyi aç / kapat (bildirimde etkin dil çifti gösterilir). |
| **Ctrl+Alt+R** | Okunan alanın etrafındaki kırmızı çerçeveyi göster / gizle. |
| **Ctrl+Alt+L** | `FavoriteTargets` listesinde sıradaki dile geç. |

Tepsi simgesinin menüsünde aynı işlevler ile *Target language* (hedef dil), *Source language* (kaynak
dil), *Open settings* (ayarları aç), *Open log* (kayıt dosyasını aç) ve *Exit* (çıkış) bulunur. Kısayollardan biri başka bir program tarafından kullanılıyorsa araç
bunu bildirir; o zaman tepsi menüsünü kullanabilirsiniz.

## Sorun giderme

**Çeviri hiç görünmüyor / oyunun arkasında kalıyor.**
Özel (exclusive) tam ekran oyunlar doğrudan ekrana çizer ve normal bir pencere üstlerinde
gösterilemez (ekran yakalama da siyah görüntü döndürebilir). Oyunu **kenarlıksız** ya da
**pencereli** moda alın.

**Kırmızı çerçeve (Ctrl+Alt+R) yanlış yerde.**
`settings.json`'da `RegionLeft`, `RegionTop`, `RegionWidth` ve `RegionHeight` değerlerini değiştirip
aracı yeniden başlatın. Değerler pencerenin oranı olduğu için çözünürlüğü değiştirdiğinizde de
geçerli kalır. Alanı olabildiğince küçük tutun: yalnızca altyazı satırlarının çıktığı yer.

**Hiçbir şey okunmuyor.**
- Bir OCR dilinin yüklü olduğunu kontrol edin (Gereksinimler'e bakın) ve `--test` çalıştırın.
- Altyazılar saf beyaz değilse (açık gri, sarı, soluk) `TextBrightness`'ı örneğin `170` veya `150`'ye
  düşürün. Sarı altyazıların mavi değeri düşüktür; `TextBrightness` için `120`-`150` civarı gerekebilir.
- `SaveDebugImages`'ı açın; aracın gerçekte ne yakalayıp ne okuduğunu görmek için `debug` klasöründeki
  PNG'lere ve `translator-log.txt`'deki satırlara bakın.
- `WindowProcess` ayarlıysa adın Görev Yöneticisi > Ayrıntılar'daki işlemle eşleştiğinden emin olun.

**Arayüzden, mini haritadan, tuş ipuçlarından ya da parlak manzaradan rastgele kelimeler karışıyor.**
Bölgeyi yalnızca altyazı satırlarını kapsayacak kadar küçültün ve/veya yalnızca en parlak yazı kalsın
diye `TextBrightness`'ı yükseltin (örneğin `220`-`235`).

**Satır belirirken çeviri titriyor ya da değişiyor.**
`IntervalMs`'i artırın (örneğin `400`); böylece bir satırın çevrilmeden önce ekranda daha uzun
kalması gerekir.

**Çeviriler çalışmayı bıraktı.**
Kayıt dosyasında (`translator-log.txt`) `translation error` satırlarına bakın. Aracın kullandığı
ücretsiz Google adresleri resmi değildir; her an sınırlanabilir veya değişebilir (Gizlilik ve
sınırlamalar bölümüne bakın).

## Gizlilik

- **Altyazı alanından okunan metin çeviri için Google'a gönderilir** (`clients5.google.com`, yedek
  olarak `translate.googleapis.com`). Başka hiçbir şey gönderilmez: görüntü, hesap ya da her HTTP
  isteğinde bulunan bilgiler dışında bir tanımlayıcı yoktur.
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
- **Oyuna göre ayar gerekebilir.** Her oyun altyazıyı farklı yere ve farklı stilde koyar; bölgeyi ve
  `TextBrightness`'ı oyun başına bir kez ayarlamanız gerekebilir.
- Özel (exclusive) tam ekran desteklenmez (kenarlıksız ya da pencereli kullanın).
- Yalnızca tek bir altyazı alanı okunur. Bölgenin dışındaki konuşmacı adları, seçenekler veya diğer
  yazılar yok sayılır.
- Çeviri kutusu ekran yakalamanın dışında tutulur; ekran görüntülerinizde, kayıtlarınızda veya
  yayınlarınızda görünmez. Bu bilinçli bir tercihtir (aracın kendi çevirisini okumasını da engeller).
- Yalnızca Windows.

## Lisans

[MIT](LICENSE)
