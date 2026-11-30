// Game Subtitle Translator
// Reads the subtitle area of a game / video window from the screen (Windows OCR),
// translates it with Google Translate and shows the translation in an overlay on top.
// It never touches the target program's memory or files; it only looks at the screen.

using System.Diagnostics;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Text.Json;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace GameSubtitleTranslator;

public sealed class Settings
{
    // Subtitle area as a fraction (0..1) of the target window's client area.
    public double RegionLeft { get; set; } = 0.12;
    public double RegionTop { get; set; } = 0.76;
    public double RegionWidth { get; set; } = 0.76;
    public double RegionHeight { get; set; } = 0.20;
    // Minimum brightness (0..255, per R/G/B channel) for a pixel to count as subtitle text.
    public int TextBrightness { get; set; } = 200;
    // How often the region is captured, in milliseconds (minimum 100).
    public int IntervalMs { get; set; } = 250;
    public float FontSize { get; set; } = 24f;
    // Empty = use whatever window is in the foreground.
    // Otherwise the first visible window of a process whose name starts with this text.
    public string WindowProcess { get; set; } = "";
    // Google Translate language codes. "auto" = let Google detect the subtitle language.
    public string SourceLanguage { get; set; } = "auto";
    public string TargetLanguage { get; set; } = "tr";
    // Target languages that Ctrl+Alt+L cycles through.
    public string[] FavoriteTargets { get; set; } = ["tr", "en", "de"];
    // Save a PNG of the captured region every 5 seconds into the "debug" folder (max 40 files).
    public bool SaveDebugImages { get; set; } = false;

    static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };
    static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // True when settings.json exists but could not be parsed: never overwrite the user's file then.
    bool readOnly;

    public static string PathOf() => Path.Combine(AppContext.BaseDirectory, "settings.json");

    public static Settings Load()
    {
        try
        {
            if (File.Exists(PathOf()))
                return JsonSerializer.Deserialize<Settings>(File.ReadAllText(PathOf()), ReadOptions) ?? new Settings();
        }
        catch (Exception e)
        {
            Log.Write($"could not read settings.json, using defaults (the file will not be overwritten): {e.Message}");
            return new Settings { readOnly = true };
        }
        var s = new Settings();
        s.Save();
        return s;
    }

    public void Save()
    {
        if (readOnly) { Log.Write("settings.json has an error; change not saved"); return; }
        try { File.WriteAllText(PathOf(), JsonSerializer.Serialize(this, WriteOptions)); }
        catch (Exception e) { Log.Write($"could not save settings.json: {e.Message}"); }
    }
}

static class Languages
{
    // Shown in the tray menu. Any other Google Translate code can be entered with "Other...".
    public static readonly (string Code, string Name)[] Common =
    [
        ("tr", "Türkçe"), ("en", "English"), ("de", "Deutsch"), ("fr", "Français"), ("es", "Español"),
        ("it", "Italiano"), ("pt", "Português"), ("ru", "Русский"), ("ar", "العربية"), ("ja", "日本語"),
        ("ko", "한국어"), ("zh-CN", "中文 (简体)"), ("pl", "Polski"), ("nl", "Nederlands"), ("uk", "Українська"),
        ("az", "Azərbaycanca"), ("el", "Ελληνικά"), ("hi", "हिन्दी"), ("id", "Bahasa Indonesia"), ("vi", "Tiếng Việt"),
    ];

    // Google codes look like "de", "haw", "zh-CN", "zh-TW", "mni-Mtei", "iw".
    public static bool IsValidCode(string code) =>
        System.Text.RegularExpressions.Regex.IsMatch(code, "^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,4})?$");

    public static bool IsAuto(string code) => string.IsNullOrWhiteSpace(code) || code.Equals("auto", StringComparison.OrdinalIgnoreCase);

    public static string Short(string code) => IsAuto(code) ? "Auto" : code.ToUpperInvariant();

    public static string Pair(string source, string target) => $"{Short(source)} → {Short(target)}";
}

static class Native
{
    [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint affinity);
    public const uint WDA_EXCLUDEFROMCAPTURE = 0x11;
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hWnd, ref POINT p);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    public const uint MOD_ALT = 1, MOD_CONTROL = 2;
}

static class Log
{
    public static readonly string FilePath = Path.Combine(AppContext.BaseDirectory, "translator-log.txt");
    static readonly object Gate = new();
    public static void Write(string line)
    {
        lock (Gate)
        {
            try
            {
                var fi = new FileInfo(FilePath);
                if (fi.Exists && fi.Length > 2_000_000) fi.Delete();
                File.AppendAllText(FilePath, $"{DateTime.Now:HH:mm:ss.fff} {line}{Environment.NewLine}");
            }
            catch { }
        }
    }
}

sealed class Translator
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(6) };
    readonly Dictionary<string, string> cache = new();
    string from = "auto", to = "tr";
    public Translator(string from, string to) => SetLanguages(from, to);

    // Switching languages clears the cache, so nothing from the previous pair is reused.
    public void SetLanguages(string from, string to)
    {
        this.from = Languages.IsAuto(from) ? "auto" : from.Trim();
        this.to = to.Trim();
        cache.Clear();
    }

    public async Task<string?> TranslateAsync(string text)
    {
        if (cache.TryGetValue(text, out var hit)) return hit;
        string pairFrom = from, pairTo = to;
        var q = Uri.EscapeDataString(text);
        var sl = Uri.EscapeDataString(pairFrom);
        var tl = Uri.EscapeDataString(pairTo);
        string[] urls =
        [
            $"https://clients5.google.com/translate_a/t?client=dict-chrome-ex&sl={sl}&tl={tl}&q={q}",
            $"https://translate.googleapis.com/translate_a/single?client=gtx&sl={sl}&tl={tl}&dt=t&q={q}",
        ];
        foreach (var url in urls)
        {
            try
            {
                var json = await Http.GetStringAsync(url);
                var (result, detected) = Parse(json);
                if (string.IsNullOrWhiteSpace(result)) continue;
                if (detected != null && pairFrom == "auto") Log.Write($"detected language: {detected}");
                // The language pair may have been changed while the request was running.
                if (pairFrom != from || pairTo != to) return null;
                if (cache.Count > 5000) cache.Clear();
                cache[text] = result;
                return result;
            }
            catch (Exception e)
            {
                Log.Write($"translation error ({new Uri(url).Host}): {e.Message}");
            }
        }
        return null;
    }

    // Known response shapes:
    //   clients5, fixed source : ["text", ...]
    //   clients5, sl=auto      : [["text","detected-lang"], ...]
    //   clients5, older form   : {"sentences":[{"trans":"text"},...],"src":"detected-lang"}
    //   gtx                    : [[["text","source",..],..], null, "detected-lang", ...]
    internal static (string Text, string? Detected) Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var sb = new StringBuilder();
        string? detected = null;
        if (root.ValueKind == JsonValueKind.Object)
        {
            if (root.TryGetProperty("sentences", out var sentences) && sentences.ValueKind == JsonValueKind.Array)
                foreach (var s in sentences.EnumerateArray())
                    if (s.ValueKind == JsonValueKind.Object && s.TryGetProperty("trans", out var t) && t.ValueKind == JsonValueKind.String)
                        sb.Append(t.GetString());
            if (root.TryGetProperty("src", out var src) && src.ValueKind == JsonValueKind.String) detected = src.GetString();
            return (sb.ToString().Trim(), detected);
        }
        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0) return ("", null);
        var first = root[0];
        if (first.ValueKind == JsonValueKind.String)
        {
            foreach (var e in root.EnumerateArray())
                if (e.ValueKind == JsonValueKind.String) sb.Append(e.GetString());
        }
        else if (first.ValueKind == JsonValueKind.Array && first.GetArrayLength() > 0 && first[0].ValueKind == JsonValueKind.String)
        {
            foreach (var e in root.EnumerateArray())
            {
                if (e.ValueKind != JsonValueKind.Array || e.GetArrayLength() == 0 || e[0].ValueKind != JsonValueKind.String) continue;
                sb.Append(e[0].GetString());
                if (e.GetArrayLength() > 1 && e[1].ValueKind == JsonValueKind.String) detected ??= e[1].GetString();
            }
        }
        else if (first.ValueKind == JsonValueKind.Array)
        {
            foreach (var part in first.EnumerateArray())
                if (part.ValueKind == JsonValueKind.Array && part.GetArrayLength() > 0 && part[0].ValueKind == JsonValueKind.String)
                    sb.Append(part[0].GetString());
            if (root.GetArrayLength() > 2 && root[2].ValueKind == JsonValueKind.String) detected = root[2].GetString();
        }
        return (sb.ToString().Trim(), detected);
    }
}

// Turns a captured image into text: keeps only bright pixels, then runs Windows OCR.
sealed class SubtitleReader
{
    readonly OcrEngine? engine;
    readonly int brightness;
    public int LastBrightPixels { get; private set; }
    public string? LanguageTag => engine?.RecognizerLanguage.LanguageTag;

    public SubtitleReader(Settings settings)
    {
        brightness = settings.TextBrightness;
        engine = PickEngine(settings.SourceLanguage);
    }

    // OCR follows the source language. With "auto" an English engine is preferred (most subtitles
    // use the Latin alphabet), otherwise the Windows profile languages are used.
    static OcrEngine? PickEngine(string source)
    {
        bool auto = Languages.IsAuto(source);
        var wanted = auto ? "en" : source.Trim().Split('-')[0];
        foreach (var lang in OcrEngine.AvailableRecognizerLanguages)
            if (lang.LanguageTag.Split('-')[0].Equals(wanted, StringComparison.OrdinalIgnoreCase))
                return OcrEngine.TryCreateFromLanguage(lang);
        if (!auto) Log.Write($"no Windows OCR language installed for \"{source}\"; falling back to the user profile languages");
        return OcrEngine.TryCreateFromUserProfileLanguages();
    }

    public async Task<string> ReadAsync(Bitmap shot)
    {
        if (engine == null) return "";
        // Subtitles are bright: bright pixels become black text on a white background.
        int w = shot.Width, h = shot.Height;
        var data = shot.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var src = new byte[data.Stride * h];
        Marshal.Copy(data.Scan0, src, 0, src.Length);
        shot.UnlockBits(data);
        int limit = brightness, bright = 0;
        var dst = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int s = y * data.Stride + x * 4, d = (y * w + x) * 4;
                byte b = src[s], g = src[s + 1], r = src[s + 2];
                bool lit = r >= limit && g >= limit && b >= limit;
                byte v = lit ? (byte)0 : (byte)255;
                if (lit) bright++;
                dst[d] = v; dst[d + 1] = v; dst[d + 2] = v; dst[d + 3] = 255;
            }
        LastBrightPixels = bright;
        // Almost no bright pixels: no subtitle, skip OCR.
        if (bright < w * h / 2000) return "";
        // Most of the area is bright (sky, white wall, menu): not a subtitle.
        if (bright > w * h / 3) return "";
        using var sb = SoftwareBitmap.CreateCopyFromBuffer(dst.AsBuffer(), BitmapPixelFormat.Bgra8, w, h, BitmapAlphaMode.Premultiplied);
        var result = await engine.RecognizeAsync(sb);
        var lines = result.Lines.Select(l => l.Text.Trim()).Where(t => t.Length > 0);
        return Clean(string.Join(" ", lines));
    }

    static string Clean(string s)
    {
        s = s.Replace("|", "I").Replace("  ", " ").Trim();
        // Drop noise made only of punctuation or stray letters.
        int letters = s.Count(char.IsLetter);
        return letters < 3 ? "" : s;
    }
}

sealed class Overlay : Form
{
    readonly Settings settings;
    SubtitleReader reader;
    readonly Translator translator;
    int languageGeneration;
    public string LanguagePair => Languages.Pair(settings.SourceLanguage, settings.TargetLanguage);
    public string SourceLanguage => settings.SourceLanguage;
    public string TargetLanguage => settings.TargetLanguage;
    readonly System.Windows.Forms.Timer timer = new();
    readonly Label label = new();
    bool enabled = true, showRegion, busy, seenTarget;
    IntPtr loggedWindow;
    DateTime lastTarget = DateTime.MinValue;
    public static bool ExitWithTarget;
    DateTime lastProbe = DateTime.MinValue;
    string lastRaw = "", stableCandidate = "", shownSource = "";
    int stableCount;
    DateTime lastSeen = DateTime.MinValue;
    Rectangle targetRect;
    static readonly string[] ShellClasses = ["Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Progman", "WorkerW", "NotifyIconOverflowWindow"];

    public Overlay(Settings settings)
    {
        this.settings = settings;
        reader = new SubtitleReader(settings);
        translator = new Translator(settings.SourceLanguage, settings.TargetLanguage);
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.Black;
        Opacity = 0.82;
        label.Dock = DockStyle.Fill;
        label.ForeColor = Color.White;
        label.BackColor = Color.Black;
        label.TextAlign = ContentAlignment.MiddleCenter;
        label.Font = new Font("Segoe UI Semibold", settings.FontSize, FontStyle.Bold);
        Controls.Add(label);
        timer.Interval = Math.Max(100, settings.IntervalMs);
        timer.Tick += async (_, _) => await TickAsync();
        Load += (_, _) =>
        {
            Native.SetWindowDisplayAffinity(Handle, Native.WDA_EXCLUDEFROMCAPTURE);
            var failed = new List<string>();
            foreach (var (id, key) in new[] { (1, Keys.T), (2, Keys.R), (3, Keys.L) })
                if (!Native.RegisterHotKey(Handle, id, Native.MOD_CONTROL | Native.MOD_ALT, (uint)key))
                    failed.Add($"Ctrl+Alt+{key}");
            if (failed.Count > 0)
            {
                Log.Write($"could not register {string.Join(", ", failed)} (already used by another program?)");
                Tray.Notify($"{string.Join(", ", failed)} could not be registered; use the tray menu instead.");
            }
            Hide();
            timer.Start();
        };
        FormClosed += (_, _) => { for (int id = 1; id <= 3; id++) Native.UnregisterHotKey(Handle, id); };
        var target = string.IsNullOrWhiteSpace(settings.WindowProcess) ? "foreground window" : $"process \"{settings.WindowProcess}*\"";
        Log.Write($"started; target: {target}; OCR language: {reader.LanguageTag ?? "NONE"}; {LanguagePair}");
    }

    // Applies a new language pair immediately: clears the cache, re-translates the subtitle
    // that is currently on screen and saves the choice to settings.json.
    public void SetLanguages(string source, string target)
    {
        source = Languages.IsAuto(source) ? "auto" : source.Trim();
        target = target.Trim();
        bool sourceChanged = !source.Equals(settings.SourceLanguage, StringComparison.OrdinalIgnoreCase);
        settings.SourceLanguage = source;
        settings.TargetLanguage = target;
        settings.Save();
        if (sourceChanged)
        {
            reader = new SubtitleReader(settings);
            stableCandidate = ""; stableCount = 0;
        }
        translator.SetLanguages(source, target);
        languageGeneration++;
        // Forget what is shown so the next stable read is translated again in the new language.
        shownSource = "";
        label.Text = "";
        Hide();
        Log.Write($"language changed: {LanguagePair}; OCR language: {reader.LanguageTag ?? "NONE"}");
        Tray.UpdateText(LanguagePair);
        Tray.Notify($"Translating {LanguagePair}");
    }

    public void SetTarget(string target) => SetLanguages(settings.SourceLanguage, target);
    public void SetSource(string source) => SetLanguages(source, settings.TargetLanguage);

    public void CycleFavorite()
    {
        var favs = (settings.FavoriteTargets ?? []).Where(Languages.IsValidCode).ToArray();
        if (favs.Length == 0) { Tray.Notify("No FavoriteTargets in settings.json"); return; }
        int i = Array.FindIndex(favs, f => f.Equals(settings.TargetLanguage, StringComparison.OrdinalIgnoreCase));
        SetTarget(favs[(i + 1) % favs.Length]);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            // layered, click-through, never activated, hidden from the taskbar / Alt+Tab
            cp.ExStyle |= 0x80000 | 0x20 | 0x8000000 | 0x80;
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => true;

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312)
        {
            if (m.WParam == 1) ToggleEnabled();
            else if (m.WParam == 2) ToggleRegion();
            else if (m.WParam == 3) CycleFavorite();
        }
        base.WndProc(ref m);
    }

    public void ToggleEnabled()
    {
        enabled = !enabled;
        if (!enabled) { Hide(); RegionFrame.HideFrame(); }
        Tray.Notify(enabled ? $"Subtitle translation ON ({LanguagePair})" : $"Subtitle translation OFF ({LanguagePair})");
    }

    public void ToggleRegion()
    {
        showRegion = !showRegion;
        if (!showRegion) RegionFrame.HideFrame();
        Tray.Notify(showRegion ? "Showing the capture region (red frame)" : "Capture region hidden");
    }

    static Rectangle ClientRect(IntPtr h)
    {
        if (h == IntPtr.Zero || !Native.IsWindowVisible(h) || Native.IsIconic(h)) return Rectangle.Empty;
        if (!Native.GetClientRect(h, out var r)) return Rectangle.Empty;
        var pt = new Native.POINT();
        Native.ClientToScreen(h, ref pt);
        if (r.Right - r.Left < 320 || r.Bottom - r.Top < 200) return Rectangle.Empty;
        return new Rectangle(pt.X, pt.Y, r.Right - r.Left, r.Bottom - r.Top);
    }

    (IntPtr, Rectangle) FindTarget()
    {
        if (string.IsNullOrWhiteSpace(settings.WindowProcess))
        {
            var h = Native.GetForegroundWindow();
            if (h == IntPtr.Zero) return (IntPtr.Zero, Rectangle.Empty);
            Native.GetWindowThreadProcessId(h, out var pid);
            if (pid == Environment.ProcessId) return (IntPtr.Zero, Rectangle.Empty);
            var cls = new StringBuilder(256);
            Native.GetClassName(h, cls, cls.Capacity);
            if (ShellClasses.Contains(cls.ToString())) return (IntPtr.Zero, Rectangle.Empty);
            return (h, ClientRect(h));
        }
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (!p.ProcessName.StartsWith(settings.WindowProcess, StringComparison.OrdinalIgnoreCase)) continue;
                var h = p.MainWindowHandle;
                var rect = ClientRect(h);
                if (!rect.IsEmpty) return (h, rect);
            }
            catch { }
            finally { p.Dispose(); }
        }
        return (IntPtr.Zero, Rectangle.Empty);
    }

    Rectangle SubRegion(Rectangle g) => new(
        g.X + (int)(g.Width * settings.RegionLeft),
        g.Y + (int)(g.Height * settings.RegionTop),
        Math.Max(1, (int)(g.Width * settings.RegionWidth)),
        Math.Max(1, (int)(g.Height * settings.RegionHeight)));

    async Task TickAsync()
    {
        if (busy) return;
        busy = true;
        try
        {
            var (window, rect) = FindTarget();
            targetRect = rect;
            if (!targetRect.IsEmpty) { seenTarget = true; lastTarget = DateTime.Now; }
            else if (ExitWithTarget && seenTarget && (DateTime.Now - lastTarget).TotalSeconds > 20)
            {
                Log.Write("target window closed; exiting");
                Application.Exit();
                return;
            }
            if (!targetRect.IsEmpty && window != loggedWindow) { loggedWindow = window; Log.Write($"target window: {targetRect}"); }
            if (targetRect.IsEmpty || !enabled || reader.LanguageTag == null)
            {
                if (Visible) Hide();
                RegionFrame.HideFrame();
                return;
            }
            var region = SubRegion(targetRect);
            if (showRegion) RegionFrame.ShowAt(region); else RegionFrame.HideFrame();

            using var shot = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(shot))
                g.CopyFromScreen(region.Location, Point.Empty, region.Size);
            var text = await reader.ReadAsync(shot);
            if (settings.SaveDebugImages) SaveProbe(shot, region, text);

            if (text.Length < 3)
            {
                if (Visible && (DateTime.Now - lastSeen).TotalMilliseconds > 700) Hide();
                stableCandidate = ""; stableCount = 0;
                return;
            }
            lastSeen = DateTime.Now;
            // Translate only after the same text was read twice in a row (skips half-drawn lines).
            if (Similar(text, stableCandidate)) stableCount++; else { stableCandidate = text; stableCount = 1; }
            if (stableCount < 2 || Similar(text, shownSource))
            {
                if (!Visible && label.Text.Length > 0 && Similar(text, shownSource)) ShowOver(region);
                return;
            }

            if (text != lastRaw) Log.Write($"OCR: {text}");
            lastRaw = text;
            int generation = languageGeneration;
            var translated = await translator.TranslateAsync(text);
            if (string.IsNullOrWhiteSpace(translated) || generation != languageGeneration) return;
            Log.Write($"-> : {translated}");
            shownSource = text;
            label.Text = translated;
            ShowOver(region);
        }
        catch (Exception e)
        {
            Log.Write($"error: {e}");
        }
        finally { busy = false; }
    }

    // Debug aid (opt-in): every 5 s, save the captured region and what was read from it.
    void SaveProbe(Bitmap shot, Rectangle region, string text)
    {
        if ((DateTime.Now - lastProbe).TotalSeconds < 5) return;
        lastProbe = DateTime.Now;
        try
        {
            var dir = Path.Combine(AppContext.BaseDirectory, "debug");
            Directory.CreateDirectory(dir);
            var name = $"{DateTime.Now:HHmmss}";
            shot.Save(Path.Combine(dir, name + ".png"), ImageFormat.Png);
            Log.Write($"probe {name}: region={region} read=\"{text}\" bright={reader.LastBrightPixels}");
            foreach (var old in new DirectoryInfo(dir).GetFiles("*.png").OrderByDescending(f => f.LastWriteTimeUtc).Skip(40))
                old.Delete();
        }
        catch (Exception e) { Log.Write($"probe error: {e.Message}"); }
    }

    void ShowOver(Rectangle region)
    {
        // The translation sits right on top of the original subtitle, sized to the text.
        var size = TextRenderer.MeasureText(label.Text, label.Font, new Size(region.Width, int.MaxValue), TextFormatFlags.WordBreak);
        int w = Math.Min(region.Width, size.Width + 40), h = size.Height + 20;
        int x = region.X + (region.Width - w) / 2;
        int y = Math.Min(region.Bottom - h, region.Y + region.Height / 2 - h / 2);
        SetBounds(x, Math.Max(targetRect.Y, y), w, h);
        if (!Visible) Show();
        TopMost = true;
    }

    static bool Similar(string a, string b)
    {
        if (a.Length == 0 || b.Length == 0) return false;
        if (a == b) return true;
        int d = Levenshtein(a, b);
        return d <= Math.Max(2, Math.Max(a.Length, b.Length) / 10);
    }

    static int Levenshtein(string a, string b)
    {
        if (Math.Abs(a.Length - b.Length) > 40) return 999;
        var prev = new int[b.Length + 1];
        var cur = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++) prev[j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            for (int j = 1; j <= b.Length; j++)
                cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (prev, cur) = (cur, prev);
        }
        return prev[b.Length];
    }
}

// A window that never takes focus and lets clicks through (so the game keeps the foreground).
sealed class PassiveForm : Form
{
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80000 | 0x20 | 0x8000000 | 0x80;
            return cp;
        }
    }
    protected override bool ShowWithoutActivation => true;
}

static class RegionFrame
{
    static Form? frame;
    public static void ShowAt(Rectangle r)
    {
        if (frame == null)
        {
            frame = new PassiveForm
            {
                FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, TopMost = true,
                BackColor = Color.Magenta, TransparencyKey = Color.Magenta, StartPosition = FormStartPosition.Manual,
            };
            frame.Paint += (_, e) => { using var pen = new Pen(Color.Red, 4); e.Graphics.DrawRectangle(pen, 2, 2, frame.Width - 4, frame.Height - 4); };
            // Excluded from capture so the red frame is never read by the OCR itself.
            frame.Load += (_, _) => Native.SetWindowDisplayAffinity(frame.Handle, Native.WDA_EXCLUDEFROMCAPTURE);
        }
        frame.SetBounds(r.X, r.Y, r.Width, r.Height);
        if (!frame.Visible) frame.Show();
        frame.Invalidate();
    }
    public static void HideFrame() { if (frame is { Visible: true }) frame.Hide(); }
}

static class Tray
{
    public const string AppName = "Game Subtitle Translator";
    public static NotifyIcon? Icon;
    public static void Notify(string text)
    {
        if (Icon == null) return;
        Icon.BalloonTipTitle = AppName;
        Icon.BalloonTipText = text;
        Icon.ShowBalloonTip(1500);
    }
    public static void UpdateText(string pair)
    {
        if (Icon != null) Icon.Text = $"{AppName} ({pair})";
    }
}

// Small dialog for entering any Google Translate language code.
static class CodePrompt
{
    public static string? Ask(string title, string current)
    {
        using var form = new Form
        {
            Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterScreen,
            MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = true, TopMost = true,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(12),
        };
        var layout = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        var info = new Label
        {
            AutoSize = true, MaximumSize = new Size(360, 0),
            Text = "Google Translate language code, for example: de, fr, pt, sv, fi, th, he, fa, zh-TW.",
        };
        var box = new TextBox { Text = current, Width = 200 };
        var error = new Label { AutoSize = true, ForeColor = Color.Firebrick };
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true };
        var ok = new Button { Text = "OK" };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel };
        ok.Click += (_, _) =>
        {
            if (Languages.IsValidCode(box.Text.Trim())) { form.DialogResult = DialogResult.OK; form.Close(); }
            else error.Text = "That does not look like a language code.";
        };
        buttons.Controls.AddRange([ok, cancel]);
        layout.Controls.AddRange([info, box, error, buttons]);
        form.Controls.Add(layout);
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        return form.ShowDialog() == DialogResult.OK ? box.Text.Trim() : null;
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--test", StringComparer.OrdinalIgnoreCase))
        {
            // Runs on the thread pool: no WinForms SynchronizationContext, so blocking on
            // the async OCR / HTTP calls cannot deadlock.
            return Task.Run(() => SelfTest(args)).GetAwaiter().GetResult();
        }

        var settings = Settings.Load();

        // --game <exe> (alias: --oyun): start the program first, exit when its window is gone.
        int at = Array.FindIndex(args, a => a.Equals("--game", StringComparison.OrdinalIgnoreCase) || a.Equals("--oyun", StringComparison.OrdinalIgnoreCase));
        string? game = at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        if (game != null)
        {
            if (!File.Exists(game))
            {
                Log.Write($"--game: file not found: {game}");
            }
            else
            {
                try
                {
                    Process.Start(new ProcessStartInfo(game)
                    {
                        WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(game))!,
                        UseShellExecute = true,
                    });
                    Log.Write($"started: {Path.GetFileName(game)}");
                    // Watching "the foreground window" cannot tell when the program closed,
                    // so follow the launched executable's process name unless one is configured.
                    if (string.IsNullOrWhiteSpace(settings.WindowProcess))
                        settings.WindowProcess = Path.GetFileNameWithoutExtension(game);
                    Overlay.ExitWithTarget = true;
                }
                catch (Exception e) { Log.Write($"could not start {Path.GetFileName(game)}: {e.Message}"); }
            }
        }

        using var single = new Mutex(true, "GameSubtitleTranslator-single-instance", out bool first);
        if (!first) return 0;
        ApplicationConfiguration.Initialize();
        if (OcrEngine.AvailableRecognizerLanguages.Count == 0)
        {
            MessageBox.Show(
                "No Windows OCR (text recognition) language is installed.\n\n" +
                "Open Settings > Time & language > Language & region, add the language of the subtitles " +
                "(for example English) and make sure its optional features are installed, then start this tool again.",
                Tray.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
        RunOverlay(settings);
        return 0;
    }

    // Offline-ish self test (needs internet for translation): draws outlined white subtitles on a
    // noisy colored background, runs them through OCR and translation and writes selftest-result.txt.
    // Exit code 0 = every sample was read and translated.
    // "--source xx" / "--target yy" override the languages for this run only (settings are not changed).
    static int SelfTest(string[] args)
    {
        var outPath = Path.Combine(AppContext.BaseDirectory, "selftest-result.txt");
        var sb = new StringBuilder();
        var settings = Settings.Load();
        string? Arg(string name)
        {
            int i = Array.FindIndex(args, a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
        settings.SourceLanguage = Arg("--source") ?? settings.SourceLanguage;
        settings.TargetLanguage = Arg("--target") ?? settings.TargetLanguage;
        var reader = new SubtitleReader(settings);
        var translator = new Translator(settings.SourceLanguage, settings.TargetLanguage);
        sb.AppendLine($"OCR language : {reader.LanguageTag ?? "NONE (install a Windows OCR language)"}");
        sb.AppendLine($"Translation  : {Languages.Pair(settings.SourceLanguage, settings.TargetLanguage)}");
        sb.AppendLine();
        string[] samples =
        [
            "We need to leave before the storm reaches the harbor.",
            "Keep your head down and follow my lead.",
            "Meet me at the old train station at midnight.",
        ];
        var rnd = new Random(7);
        int ok = 0;
        foreach (var sample in samples)
        {
            using var bmp = new Bitmap(1460, 216);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(70, 110, 140));
                for (int i = 0; i < 400; i++)
                {
                    using var br = new SolidBrush(Color.FromArgb(rnd.Next(30, 190), rnd.Next(30, 190), rnd.Next(30, 190)));
                    g.FillRectangle(br, rnd.Next(1460), rnd.Next(216), rnd.Next(10, 80), rnd.Next(5, 40));
                }
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                using var font = new Font("Arial", 30, FontStyle.Bold);
                var size = g.MeasureString(sample, font);
                float x = (1460 - size.Width) / 2, y = 90;
                using var shadow = new SolidBrush(Color.Black);
                foreach (var (dx, dy) in new[] { (-2, 0), (2, 0), (0, -2), (0, 2) })
                    g.DrawString(sample, font, shadow, x + dx, y + dy);
                g.DrawString(sample, font, Brushes.White, x, y);
            }
            var read = reader.ReadAsync(bmp).GetAwaiter().GetResult();
            var translated = read.Length > 0 ? translator.TranslateAsync(read).GetAwaiter().GetResult() : null;
            if (read.Length > 0 && !string.IsNullOrWhiteSpace(translated)) ok++;
            sb.AppendLine($"DRAWN      : {sample}");
            sb.AppendLine($"READ (OCR) : {read}");
            sb.AppendLine($"TRANSLATED : {translated}");
            sb.AppendLine();
        }
        sb.AppendLine($"RESULT: {ok}/{samples.Length} samples read and translated");
        File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(true));
        return ok == samples.Length ? 0 : 1;
    }

    static void RunOverlay(Settings settings)
    {
        using var overlay = new Overlay(settings);
        var menu = new ContextMenuStrip();
        menu.Items.Add("Translation on/off (Ctrl+Alt+T)", null, (_, _) => overlay.ToggleEnabled());
        menu.Items.Add("Show capture region (Ctrl+Alt+R)", null, (_, _) => overlay.ToggleRegion());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(LanguageMenu("Target language", overlay, isSource: false));
        menu.Items.Add(LanguageMenu("Source language", overlay, isSource: true));
        menu.Items.Add("Next favorite target (Ctrl+Alt+L)", null, (_, _) => overlay.CycleFavorite());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Open settings (restart to apply)", null, (_, _) => OpenFile(Settings.PathOf()));
        menu.Items.Add("Open log", null, (_, _) => OpenFile(Log.FilePath));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Application.Exit());
        Tray.Icon = new NotifyIcon { Icon = SystemIcons.Information, Visible = true, ContextMenuStrip = menu };
        Tray.UpdateText(overlay.LanguagePair);
        Tray.Notify($"Running ({overlay.LanguagePair}). Ctrl+Alt+T: on/off, Ctrl+Alt+R: capture region, Ctrl+Alt+L: next language");
        Application.Run(overlay);
        Tray.Icon.Visible = false;
    }

    // "Target language" / "Source language" submenu: common languages, "Other..." for any code,
    // and (source only) "Auto-detect". The current choice is checked each time the menu opens.
    static ToolStripMenuItem LanguageMenu(string title, Overlay overlay, bool isSource)
    {
        var root = new ToolStripMenuItem(title);
        void Apply(string code)
        {
            if (isSource) overlay.SetSource(code); else overlay.SetTarget(code);
        }
        if (isSource)
        {
            root.DropDownItems.Add(new ToolStripMenuItem("Auto-detect") { Tag = "auto" });
            root.DropDownItems.Add(new ToolStripSeparator());
        }
        foreach (var (code, name) in Languages.Common)
            root.DropDownItems.Add(new ToolStripMenuItem($"{name} ({code})") { Tag = code });
        root.DropDownItems.Add(new ToolStripSeparator());
        var other = new ToolStripMenuItem("Other... (enter code)") { Tag = "" };
        root.DropDownItems.Add(other);
        foreach (ToolStripItem item in root.DropDownItems)
            if (item is ToolStripMenuItem mi && mi.Tag is string code)
                mi.Click += (_, _) =>
                {
                    if (code.Length > 0) { Apply(code); return; }
                    var current = isSource ? overlay.SourceLanguage : overlay.TargetLanguage;
                    var entered = CodePrompt.Ask(isSource ? "Source language" : "Target language", Languages.IsAuto(current) ? "" : current);
                    if (entered != null) Apply(entered);
                };
        root.DropDownOpening += (_, _) =>
        {
            var current = isSource ? overlay.SourceLanguage : overlay.TargetLanguage;
            bool any = false;
            foreach (ToolStripItem item in root.DropDownItems)
            {
                if (item is not ToolStripMenuItem mi || mi.Tag is not string code || code.Length == 0) continue;
                mi.Checked = code.Equals(current, StringComparison.OrdinalIgnoreCase) || (code == "auto" && Languages.IsAuto(current));
                any |= mi.Checked;
            }
            other.Checked = !any;
            other.Text = any ? "Other... (enter code)" : $"Other: {current} (enter code)";
        };
        return root;
    }

    static void OpenFile(string path)
    {
        try
        {
            if (!File.Exists(path)) File.WriteAllText(path, "");
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception e) { Log.Write($"could not open {Path.GetFileName(path)}: {e.Message}"); }
    }
}
