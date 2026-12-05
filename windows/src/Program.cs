// SubTranslator
// Reads the subtitle area of a game / video window from the screen (Windows OCR),
// translates it with Google Translate and shows the translation in an overlay on top.
// It never touches the target program's memory or files; it only looks at the screen.

using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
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
    // Opacity of the whole translation box (text and background), 0.2..1.
    public double OverlayOpacity { get; set; } = 1.0;
    // Background of the translation box: colour (#RRGGBB) and opacity (0..1).
    public string BoxColor { get; set; } = "#000000";
    public double BoxOpacity { get; set; } = 0.80;
    // "Over" = on top of the original subtitle, "Above" = just above the subtitle region.
    public string OverlayPosition { get; set; } = "Over";
    // Empty = use whatever window is in the foreground.
    // Otherwise the first visible window of a process whose name starts with this text.
    public string WindowProcess { get; set; } = "";
    // Google Translate language codes. "auto" = let Google detect the subtitle language.
    public string SourceLanguage { get; set; } = "auto";
    public string TargetLanguage { get; set; } = "tr";
    // Target languages that Ctrl+Alt+L cycles through.
    public string[] FavoriteTargets { get; set; } = ["tr", "en", "de"];
    // Language of the settings window and tray menu: "" = follow Windows, "en" or "tr".
    public string UiLanguage { get; set; } = "";
    // Colour theme of the settings window: "Dark", "Light" or "System".
    public string Theme { get; set; } = "Dark";
    // The settings window is opened automatically once (first start).
    public bool WelcomeShown { get; set; } = false;
    // Save a PNG of the captured region every 5 seconds into the "debug" folder (max 40 files).
    public bool SaveDebugImages { get; set; } = false;
    // Look for a new version on GitHub at start-up and every 6 hours.
    public bool CheckForUpdates { get; set; } = true;
    // Time (UTC) of the last automatic update check.
    public DateTime? LastUpdateCheck { get; set; }
    // Install a new version found at start-up by itself. Later checks only offer it (no restart while playing).
    public bool AutoInstallUpdates { get; set; } = true;

    // Translation service: "google" (free, no key), "deepl", "deepseek", "ollama" (local AI) or "openai"
    // (any OpenAI-compatible AI service: OpenAI, OpenRouter, Groq, LM Studio, ...).
    public string TranslationService { get; set; } = TranslationServices.Google;
    public string DeepLKey { get; set; } = "";
    public string DeepSeekKey { get; set; } = "";
    public string DeepSeekModel { get; set; } = TranslationServices.DefaultDeepSeekModel;
    public string OllamaUrl { get; set; } = TranslationServices.DefaultOllamaUrl;
    public string OllamaModel { get; set; } = "";
    public string AiUrl { get; set; } = TranslationServices.DefaultAiUrl;
    public string AiKey { get; set; } = "";
    public string AiModel { get; set; } = TranslationServices.DefaultAiModel;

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
    [JsonIgnore] public bool IsReadOnly => readOnly;
    // In-memory settings (screenshot rendering): never written to disk.
    [JsonIgnore] public bool MemoryOnly { get; init; }

    public static string PathOf() => Path.Combine(AppContext.BaseDirectory, "settings.json");

    public static Settings Load()
    {
        try
        {
            if (File.Exists(PathOf()))
            {
                var loaded = JsonSerializer.Deserialize<Settings>(File.ReadAllText(PathOf()), ReadOptions) ?? new Settings();
                loaded.Normalize();
                return loaded;
            }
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

    // Keeps hand-edited values in a range the program can work with.
    public void Normalize()
    {
        static double Clamp(double v, double lo, double hi) => double.IsNaN(v) ? lo : Math.Clamp(v, lo, hi);
        RegionLeft = Clamp(RegionLeft, 0, 0.99);
        RegionTop = Clamp(RegionTop, 0, 0.99);
        RegionWidth = Clamp(RegionWidth, 0.01, 1 - RegionLeft);
        RegionHeight = Clamp(RegionHeight, 0.01, 1 - RegionTop);
        TextBrightness = Math.Clamp(TextBrightness, 0, 255);
        IntervalMs = Math.Max(100, IntervalMs);
        FontSize = float.IsNaN(FontSize) ? 24f : Math.Clamp(FontSize, 6f, 96f);
        OverlayOpacity = Clamp(OverlayOpacity, 0.2, 1);
        BoxOpacity = Clamp(BoxOpacity, 0, 1);
        BoxColor ??= "#000000";
        OverlayPosition = string.Equals(OverlayPosition, "Above", StringComparison.OrdinalIgnoreCase) ? "Above" : "Over";
        WindowProcess ??= "";
        SourceLanguage = string.IsNullOrWhiteSpace(SourceLanguage) ? "auto" : SourceLanguage;
        TargetLanguage = string.IsNullOrWhiteSpace(TargetLanguage) ? "tr" : TargetLanguage;
        FavoriteTargets ??= [];
        UiLanguage ??= "";
        Theme ??= "Dark";
        TranslationService = TranslationServices.Normalize(TranslationService);
        DeepLKey = (DeepLKey ?? "").Trim();
        DeepSeekKey = (DeepSeekKey ?? "").Trim();
        DeepSeekModel = string.IsNullOrWhiteSpace(DeepSeekModel) ? TranslationServices.DefaultDeepSeekModel : DeepSeekModel.Trim();
        OllamaUrl = string.IsNullOrWhiteSpace(OllamaUrl) ? TranslationServices.DefaultOllamaUrl : OllamaUrl.Trim();
        OllamaModel = (OllamaModel ?? "").Trim();
        AiUrl = string.IsNullOrWhiteSpace(AiUrl) ? TranslationServices.DefaultAiUrl : AiUrl.Trim();
        AiKey = (AiKey ?? "").Trim();
        AiModel = string.IsNullOrWhiteSpace(AiModel) ? TranslationServices.DefaultAiModel : AiModel.Trim();
    }

    // Puts the tuning values (brightness, interval, overlay look) back to their defaults.
    public void ResetTuning()
    {
        var d = new Settings();
        TextBrightness = d.TextBrightness;
        IntervalMs = d.IntervalMs;
        FontSize = d.FontSize;
        OverlayOpacity = d.OverlayOpacity;
        BoxColor = d.BoxColor;
        BoxOpacity = d.BoxOpacity;
        OverlayPosition = d.OverlayPosition;
    }

    public Color BoxColorValue()
    {
        try
        {
            var c = ColorTranslator.FromHtml(BoxColor.Trim());
            return Color.FromArgb(255, c);
        }
        catch { return Color.Black; }
    }

    public void Save()
    {
        if (MemoryOnly) return;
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

    // Native name of a known code, or the code itself.
    public static string NameOf(string code)
    {
        foreach (var (c, n) in Common)
            if (c.Equals(code, StringComparison.OrdinalIgnoreCase)) return n;
        return code;
    }
}

static class Native
{
    [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint affinity);
    public const uint WDA_EXCLUDEFROMCAPTURE = 0x11;
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hWnd, int attr, out RECT r, int size);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hWnd, out RECT r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hWnd, ref POINT p);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);
    [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int index);
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc proc, IntPtr lParam);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] public static extern int SetWindowTheme(IntPtr hwnd, string? app, string? idList);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
    [DllImport("user32.dll")]
    public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
        IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int CX, CY; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLENDFUNCTION { public byte Op, Flags, Alpha, Format; }
    public const uint MOD_ALT = 1, MOD_CONTROL = 2;
    public const uint GW_OWNER = 4;
    public const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80;
    public const int DWMWA_CLOAKED = 14;

    public static void EnableDarkTitleBar(IntPtr hwnd, bool dark, Color? caption = null)
    {
        try
        {
            int v = dark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, 20, ref v, 4); // DWMWA_USE_IMMERSIVE_DARK_MODE
            if (caption is Color c)
            {
                int bgr = c.R | (c.G << 8) | (c.B << 16);
                DwmSetWindowAttribute(hwnd, 35, ref bgr, 4); // DWMWA_CAPTION_COLOR (Windows 11)
            }
        }
        catch { }
    }

    public static void RoundCorners(IntPtr hwnd, bool small, Color? border = null)
    {
        try
        {
            int pref = small ? 3 : 2;
            DwmSetWindowAttribute(hwnd, 33, ref pref, 4); // DWMWA_WINDOW_CORNER_PREFERENCE
            if (border is Color c)
            {
                int bgr = c.R | (c.G << 8) | (c.B << 16);
                DwmSetWindowAttribute(hwnd, 34, ref bgr, 4); // DWMWA_BORDER_COLOR
            }
        }
        catch { }
    }

    public static Rectangle ClientRectOnScreen(IntPtr h)
    {
        if (h == IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h)) return Rectangle.Empty;
        if (!GetClientRect(h, out var r)) return Rectangle.Empty;
        var pt = new POINT();
        ClientToScreen(h, ref pt);
        if (r.Right - r.Left < 320 || r.Bottom - r.Top < 200) return Rectangle.Empty;
        return new Rectangle(pt.X, pt.Y, r.Right - r.Left, r.Bottom - r.Top);
    }

    public static string ProcessNameOf(IntPtr h)
    {
        try
        {
            GetWindowThreadProcessId(h, out var pid);
            using var p = Process.GetProcessById((int)pid);
            return p.ProcessName;
        }
        catch { return ""; }
    }

    // Visible, titled top-level windows of other programs (what a user would call "open windows").
    public static List<(IntPtr Handle, string Title, string Process)> OpenWindows()
    {
        var list = new List<(IntPtr, string, string)>();
        EnumWindows((h, _) =>
        {
            try
            {
                if (!IsWindowVisible(h) || GetWindow(h, GW_OWNER) != IntPtr.Zero) return true;
                if ((GetWindowLong(h, GWL_EXSTYLE) & WS_EX_TOOLWINDOW) != 0) return true;
                if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, 4) == 0 && cloaked != 0) return true;
                int len = GetWindowTextLength(h);
                if (len == 0) return true;
                var sb = new StringBuilder(len + 1);
                GetWindowText(h, sb, sb.Capacity);
                GetWindowThreadProcessId(h, out var pid);
                if (pid == Environment.ProcessId) return true;
                var name = ProcessNameOf(h);
                if (name.Length == 0 || name.Equals("explorer", StringComparison.OrdinalIgnoreCase) && sb.ToString() == "Program Manager") return true;
                list.Add((h, sb.ToString(), name));
            }
            catch { }
            return true;
        }, IntPtr.Zero);
        return list;
    }
}

static class Log
{
    public static readonly string FilePath = Path.Combine(AppContext.BaseDirectory, "translator-log.txt");
    static readonly object Gate = new();
    // Set while rendering screenshots so no log file is written.
    public static bool Disabled;
    public static void Write(string line)
    {
        if (Disabled) return;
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
    // Local AI models can take a while, especially for the first line after loading the model.
    static readonly HttpClient AiHttp = new() { Timeout = TimeSpan.FromSeconds(60) };
    readonly Dictionary<string, string> cache = new();
    readonly Settings settings;
    string from = "auto", to = "tr";
    // Why the last translation failed (shown in the window), empty after a success.
    public string LastError { get; private set; } = "";

    public Translator(Settings settings)
    {
        this.settings = settings;
        SetLanguages(settings.SourceLanguage, settings.TargetLanguage);
    }

    // Switching languages clears the cache, so nothing from the previous pair is reused.
    public void SetLanguages(string from, string to)
    {
        this.from = Languages.IsAuto(from) ? "auto" : from.Trim();
        this.to = to.Trim();
        cache.Clear();
    }

    // The translation service or its settings changed.
    public void ServiceChanged() { cache.Clear(); LastError = ""; }

    // A fingerprint of the service settings: a reply that arrives after they changed is dropped.
    string ServiceKey() => settings.TranslationService switch
    {
        TranslationServices.DeepL => "deepl|" + settings.DeepLKey,
        TranslationServices.DeepSeek => "deepseek|" + settings.DeepSeekKey + "|" + settings.DeepSeekModel,
        TranslationServices.Ollama => "ollama|" + settings.OllamaUrl + "|" + settings.OllamaModel,
        TranslationServices.OpenAi => "openai|" + settings.AiUrl + "|" + settings.AiKey + "|" + settings.AiModel,
        _ => "google",
    };

    public async Task<string?> TranslateAsync(string text)
    {
        if (cache.TryGetValue(text, out var hit)) return hit;
        string pairFrom = from, pairTo = to, service = ServiceKey();
        string? result;
        try
        {
            result = settings.TranslationService switch
            {
                TranslationServices.DeepL => await DeepLAsync(text, pairFrom, pairTo),
                TranslationServices.DeepSeek => await ChatAsync(text, pairFrom, pairTo, "https://api.deepseek.com", addV1: false, settings.DeepSeekKey, settings.DeepSeekModel, "DeepSeek"),
                TranslationServices.Ollama => await ChatAsync(text, pairFrom, pairTo, settings.OllamaUrl, addV1: true, "", settings.OllamaModel, "Ollama"),
                TranslationServices.OpenAi => await ChatAsync(text, pairFrom, pairTo, settings.AiUrl, addV1: false, settings.AiKey, settings.AiModel, "AI"),
                _ => await GoogleAsync(text, pairFrom, pairTo),
            };
        }
        catch (ServiceException e)
        {
            LastError = e.Message;
            Log.Write($"translation error ({settings.TranslationService}): {e.Message}");
            return null;
        }
        catch (Exception e)
        {
            LastError = e is TaskCanceledException ? L.S("The translation service did not answer in time.", "Çeviri servisi zamanında yanıt vermedi.") : e.Message;
            Log.Write($"translation error ({settings.TranslationService}): {e.Message}");
            return null;
        }
        // The language pair or the service may have been changed while the request was running.
        if (result == null || pairFrom != from || pairTo != to || service != ServiceKey()) return null;
        LastError = "";
        if (cache.Count > 5000) cache.Clear();
        cache[text] = result;
        return result;
    }

    sealed class ServiceException(string message) : Exception(message);

    async Task<string?> DeepLAsync(string text, string pairFrom, string pairTo)
    {
        var key = settings.DeepLKey;
        if (key.Length == 0) throw new ServiceException(L.S("Enter your DeepL API key.", "DeepL API anahtarınızı girin."));
        using var req = new HttpRequestMessage(HttpMethod.Post, TranslationServices.DeepLEndpoint(key))
        {
            Content = new StringContent(TranslationServices.DeepLBody(text, pairFrom, pairTo), Encoding.UTF8, "application/json"),
        };
        req.Headers.TryAddWithoutValidation("Authorization", "DeepL-Auth-Key " + key);
        using var res = await Http.SendAsync(req);
        var body = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode)
            throw new ServiceException((int)res.StatusCode switch
            {
                401 or 403 => L.S("DeepL rejected the API key.", "DeepL API anahtarını kabul etmedi."),
                456 => L.S("The DeepL character quota is used up for this month.", "DeepL aylık karakter kotası doldu."),
                _ => $"DeepL: HTTP {(int)res.StatusCode} {TranslationServices.ErrorMessage(body)}",
            });
        return TranslationServices.ParseDeepL(body) ?? throw new ServiceException(L.S("DeepL sent an empty answer.", "DeepL boş yanıt verdi."));
    }

    async Task<string?> ChatAsync(string text, string pairFrom, string pairTo, string baseUrl, bool addV1, string key, string model, string name)
    {
        if (name != "Ollama" && key.Length == 0) throw new ServiceException(L.S($"Enter your {name} API key.", $"{name} API anahtarınızı girin."));
        if (model.Length == 0) throw new ServiceException(L.S($"Choose a {name} model.", $"Bir {name} modeli seçin."));
        using var req = new HttpRequestMessage(HttpMethod.Post, TranslationServices.ChatEndpoint(baseUrl, addV1))
        {
            Content = new StringContent(TranslationServices.ChatBody(model, pairFrom, pairTo, text), Encoding.UTF8, "application/json"),
        };
        if (key.Length > 0) req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key);
        HttpResponseMessage res;
        try { res = await AiHttp.SendAsync(req); }
        catch (HttpRequestException) when (name == "Ollama")
        {
            throw new ServiceException(L.S("Ollama is not running. Start Ollama and try again.", "Ollama çalışmıyor. Ollama'yı başlatıp yeniden deneyin."));
        }
        using (res)
        {
            var body = await res.Content.ReadAsStringAsync();
            if (!res.IsSuccessStatusCode)
                throw new ServiceException((int)res.StatusCode switch
                {
                    401 or 403 => L.S($"{name} rejected the API key.", $"{name} API anahtarını kabul etmedi."),
                    402 => L.S($"{name}: the account has no balance left.", $"{name}: hesapta bakiye kalmadı."),
                    404 when name == "Ollama" => L.S($"Ollama has no model named \"{model}\". Install it with: ollama pull {model}", $"Ollama'da \"{model}\" adlı model yok. Kurmak için: ollama pull {model}"),
                    429 => L.S($"{name}: too many requests, slow down or check your plan.", $"{name}: çok fazla istek; biraz bekleyin ya da planınızı kontrol edin."),
                    _ => $"{name}: HTTP {(int)res.StatusCode} {TranslationServices.ErrorMessage(body)}",
                });
            return TranslationServices.ParseChat(body) ?? throw new ServiceException(L.S($"{name} sent an empty answer.", $"{name} boş yanıt verdi."));
        }
    }

    // Models installed in Ollama, for the model list in the window. Empty when Ollama is not running.
    public static async Task<List<string>> OllamaModelsAsync(string baseUrl)
    {
        try
        {
            var json = await Http.GetStringAsync(baseUrl.Trim().TrimEnd('/') + "/api/tags");
            return TranslationServices.ParseOllamaModels(json);
        }
        catch { return []; }
    }

    async Task<string?> GoogleAsync(string text, string pairFrom, string pairTo)
    {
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
                return result;
            }
            catch (Exception e)
            {
                Log.Write($"translation error ({new Uri(url).Host}): {e.Message}");
            }
        }
        throw new ServiceException(L.S("Google Translate could not be reached. Check your internet connection.", "Google Çeviri'ye ulaşılamadı. İnternet bağlantınızı kontrol edin."));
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
    readonly Settings settings;
    public int LastBrightPixels { get; private set; }
    public string? LanguageTag => engine?.RecognizerLanguage.LanguageTag;
    // When true, ReadAsync keeps the black-and-white image it passed to OCR in LastMask.
    public bool KeepMask { get; set; }
    public Bitmap? LastMask { get; private set; }

    public SubtitleReader(Settings settings)
    {
        this.settings = settings;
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

    // Hands over the last mask image (the caller disposes it).
    public Bitmap? TakeMask()
    {
        var m = LastMask;
        LastMask = null;
        return m;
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
        int limit = settings.TextBrightness, bright = 0;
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
        if (KeepMask)
        {
            LastMask?.Dispose();
            var mask = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var md = mask.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            for (int y = 0; y < h; y++) Marshal.Copy(dst, y * w * 4, md.Scan0 + y * md.Stride, w * 4);
            mask.UnlockBits(md);
            LastMask = mask;
        }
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

// Draws the translation box (rounded background + outlined text) into a bitmap with per-pixel alpha.
// Used by the overlay itself and by the sample in the settings window.
static class OverlayRenderer
{
    static FontFamily? family;
    static FontFamily Family()
    {
        if (family != null) return family;
        try { family = new FontFamily("Segoe UI Semibold"); }
        catch { family = new FontFamily("Segoe UI"); }
        return family;
    }

    public static Bitmap Render(Settings s, string text, int maxWidth, float dpi)
    {
        float scale = dpi / 96f;
        float em = s.FontSize * dpi / 72f;
        float padX = Math.Max(14 * scale, em * 0.6f), padY = Math.Max(8 * scale, em * 0.38f);
        float textMax = Math.Max(40, maxWidth - 2 * padX);
        using var fmt = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center };
        fmt.FormatFlags &= ~StringFormatFlags.NoWrap;
        using var path = new GraphicsPath();
        path.AddString(text, Family(), (int)FontStyle.Regular, em, new RectangleF(0, 0, textMax, 100000), fmt);
        var b = path.GetBounds();
        if (b.Width <= 0 || b.Height <= 0) b = new RectangleF(0, 0, 1, em);
        int w = (int)Math.Ceiling(b.Width + 2 * padX), h = (int)Math.Ceiling(b.Height + 2 * padY);
        var bmp = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);
        var box = s.BoxColorValue();
        int boxAlpha = (int)Math.Round(Math.Clamp(s.BoxOpacity, 0, 1) * 255);
        if (boxAlpha > 0)
        {
            float radius = Math.Min(10 * scale, h / 2f);
            using var bg = RoundRect(new RectangleF(0, 0, w, h), radius);
            using var brush = new SolidBrush(Color.FromArgb(boxAlpha, box));
            g.FillPath(brush, bg);
        }
        using (var m = new Matrix())
        {
            m.Translate(padX - b.X, padY - b.Y);
            path.Transform(m);
        }
        // A dark outline keeps the text readable even when the background is transparent.
        using (var pen = new Pen(Color.FromArgb(boxAlpha > 200 ? 120 : 220, 0, 0, 0), Math.Max(2f, em / 8f)) { LineJoin = LineJoin.Round })
            g.DrawPath(pen, path);
        g.FillPath(Brushes.White, path);
        return bmp;
    }

    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d < 1) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

enum PreviewState { Off, Paused, NoTarget, NoOcr, NoText, Reading, Text, Failed }

// What the overlay saw on its last tick; sent to the settings window for the live preview.
sealed record PreviewFrame(PreviewState State, Bitmap? Image, string Ocr, string Translation, string Target);

sealed class Overlay : Form
{
    readonly Settings settings;
    SubtitleReader reader;
    readonly Translator translator;
    int languageGeneration;
    public string LanguagePair => Languages.Pair(settings.SourceLanguage, settings.TargetLanguage);
    public string SourceLanguage => settings.SourceLanguage;
    public string TargetLanguage => settings.TargetLanguage;
    public Settings Settings => settings;
    readonly System.Windows.Forms.Timer timer = new();
    string boxText = "";
    bool enabled = true, showRegion, busy, seenTarget;
    IntPtr loggedWindow, lastExternal;
    DateTime lastTarget = DateTime.MinValue;
    public static bool ExitWithTarget;
    DateTime lastProbe = DateTime.MinValue, lastScan = DateTime.MinValue;
    string lastRaw = "", stableCandidate = "", shownSource = "";
    int stableCount;
    DateTime lastSeen = DateTime.MinValue;
    Rectangle targetRect, lastRegion;
    WgcCapture? wgc;
    bool wgcDisabled, affinityOn;
    IntPtr targetName;
    string targetNameText = "";
    static readonly string[] ShellClasses = ["Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Progman", "WorkerW", "NotifyIconOverflowWindow"];

    // Raised when the on/off state, the frame or the languages change (hotkeys, tray, window).
    public event Action? StateChanged;
    // Raised after every capture while PreviewWanted is true (the settings window is visible).
    public event Action<PreviewFrame>? Preview;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool PreviewWanted { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool PreviewMask { get; set; }
    // While true (region picker open) nothing is captured or shown.
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Paused { get; set; }
    public bool IsOn => enabled;
    public bool FrameShown => showRegion;

    public Overlay(Settings settings)
    {
        this.settings = settings;
        reader = new SubtitleReader(settings);
        translator = new Translator(settings);
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.Black;
        timer.Interval = Math.Max(100, settings.IntervalMs);
        timer.Tick += async (_, _) => await TickAsync();
        Load += (_, _) =>
        {
            var failed = new List<string>();
            foreach (var (id, key) in new[] { (1, Keys.T), (2, Keys.R), (3, Keys.L) })
                if (!Native.RegisterHotKey(Handle, id, Native.MOD_CONTROL | Native.MOD_ALT, (uint)key))
                    failed.Add($"Ctrl+Alt+{key}");
            if (failed.Count > 0)
            {
                Log.Write($"could not register {string.Join(", ", failed)} (already used by another program?)");
                Tray.Notify(L.S($"{string.Join(", ", failed)} could not be registered; use the tray menu instead.",
                                $"{string.Join(", ", failed)} kaydedilemedi; bunun yerine tepsi menüsünü kullanın."));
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
    public void SetLanguages(string source, string target, bool notify = true)
    {
        source = Languages.IsAuto(source) ? "auto" : source.Trim();
        target = target.Trim();
        bool sourceChanged = !source.Equals(settings.SourceLanguage, StringComparison.OrdinalIgnoreCase);
        settings.SourceLanguage = source;
        settings.TargetLanguage = target;
        settings.Save();
        if (sourceChanged)
        {
            bool keep = reader.KeepMask;
            reader = new SubtitleReader(settings) { KeepMask = keep };
            stableCandidate = ""; stableCount = 0;
        }
        translator.SetLanguages(source, target);
        languageGeneration++;
        // Forget what is shown so the next stable read is translated again in the new language.
        shownSource = "";
        boxText = "";
        Hide();
        Log.Write($"language changed: {LanguagePair}; OCR language: {reader.LanguageTag ?? "NONE"}");
        Tray.UpdateText(LanguagePair);
        if (notify) Tray.Notify(L.S($"Translating {LanguagePair}", $"Çeviri: {LanguagePair}"));
        StateChanged?.Invoke();
    }

    // The translation service or its settings changed: forget cached lines and what is on screen.
    public void ServiceChanged()
    {
        translator.ServiceChanged();
        languageGeneration++;
        shownSource = "";
        boxText = "";
        Hide();
        StateChanged?.Invoke();
    }

    public string TranslationError => translator.LastError;

    public void SetTarget(string target, bool notify = true) => SetLanguages(settings.SourceLanguage, target, notify);
    public void SetSource(string source, bool notify = true) => SetLanguages(source, settings.TargetLanguage, notify);

    public void CycleFavorite()
    {
        var favs = (settings.FavoriteTargets ?? []).Where(Languages.IsValidCode).ToArray();
        if (favs.Length == 0) { Tray.Notify(L.S("No favourite languages yet (add them in the window).", "Henüz favori dil yok (pencereden ekleyin).")); return; }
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

    public void ToggleEnabled() => SetEnabled(!enabled, notify: true);

    public void SetEnabled(bool on, bool notify)
    {
        if (enabled == on) return;
        enabled = on;
        if (!enabled) { Hide(); RegionFrame.HideFrame(); }
        if (notify)
            Tray.Notify(enabled ? L.S($"Subtitle translation ON ({LanguagePair})", $"Altyazı çevirisi AÇIK ({LanguagePair})")
                                : L.S($"Subtitle translation OFF ({LanguagePair})", $"Altyazı çevirisi KAPALI ({LanguagePair})"));
        StateChanged?.Invoke();
    }

    public void ToggleRegion() => SetRegionFrame(!showRegion, notify: true);

    public void SetRegionFrame(bool on, bool notify)
    {
        showRegion = on;
        if (!showRegion) RegionFrame.HideFrame();
        if (notify)
            Tray.Notify(showRegion ? L.S("Showing the capture region (red frame)", "Okunan alan gösteriliyor (kırmızı çerçeve)")
                                   : L.S("Capture region hidden", "Okunan alan gizlendi"));
        StateChanged?.Invoke();
    }

    // Applies changed tuning values (interval, overlay look, region) right away.
    public void ApplyTuning()
    {
        timer.Interval = Math.Max(100, settings.IntervalMs);
        if (Visible && boxText.Length > 0 && !lastRegion.IsEmpty)
            ShowOver(SubRegion(targetRect.IsEmpty ? lastRegion : targetRect));
        if (showRegion && !targetRect.IsEmpty && RegionFrame.Visible) RegionFrame.ShowAt(SubRegion(targetRect));
    }

    // Hides the translation box and the frame (for example while the region picker is open).
    public void HideAll()
    {
        Hide();
        RegionFrame.HideFrame();
    }

    // The window the translator currently works on (used by the region picker).
    public (IntPtr Handle, Rectangle Client) CurrentTarget() => FindTarget();

    (IntPtr, Rectangle) FindTarget()
    {
        if (string.IsNullOrWhiteSpace(settings.WindowProcess))
        {
            var h = Native.GetForegroundWindow();
            if (h == IntPtr.Zero) return (IntPtr.Zero, Rectangle.Empty);
            Native.GetWindowThreadProcessId(h, out var pid);
            if (pid == Environment.ProcessId)
            {
                // Our own window (settings window, one of its menus or dialogs) is in front: keep
                // working on the program window that was active before it. If there is none (the
                // settings window opened at start-up, or that window was closed), use the topmost
                // program window below ours, so the live preview has something to show.
                if (lastExternal != IntPtr.Zero && Native.IsWindow(lastExternal) && Native.IsWindowVisible(lastExternal))
                    return (lastExternal, Native.ClientRectOnScreen(lastExternal));
                if ((DateTime.Now - lastScan).TotalSeconds >= 2)
                {
                    lastScan = DateTime.Now;
                    var below = TopmostOtherWindow();
                    if (below != IntPtr.Zero) { lastExternal = below; return (below, Native.ClientRectOnScreen(below)); }
                }
                return (IntPtr.Zero, Rectangle.Empty);
            }
            if (IsShellWindow(h)) return (IntPtr.Zero, Rectangle.Empty);
            var rect = Native.ClientRectOnScreen(h);
            // Only remember windows that can actually be read (not small pop-ups).
            if (!rect.IsEmpty) lastExternal = h;
            return (h, rect);
        }
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                if (!p.ProcessName.StartsWith(settings.WindowProcess, StringComparison.OrdinalIgnoreCase)) continue;
                var h = p.MainWindowHandle;
                var rect = Native.ClientRectOnScreen(h);
                if (!rect.IsEmpty) return (h, rect);
            }
            catch { }
            finally { p.Dispose(); }
        }
        return (IntPtr.Zero, Rectangle.Empty);
    }

    static bool IsShellWindow(IntPtr h)
    {
        var cls = new StringBuilder(256);
        Native.GetClassName(h, cls, cls.Capacity);
        return ShellClasses.Contains(cls.ToString());
    }

    // Top-level windows are enumerated from the top of the Z-order down: the first readable window
    // of another program is the one that was most recently in front.
    static IntPtr TopmostOtherWindow()
    {
        foreach (var (h, _, _) in Native.OpenWindows())
            if (!IsShellWindow(h) && !Native.ClientRectOnScreen(h).IsEmpty) return h;
        return IntPtr.Zero;
    }

    // Reads the target window with Windows.Graphics.Capture, so our own overlay is never in the
    // image and no capture-exclusion flag is needed (that flag and GDI screen copies make NVIDIA
    // Instant Replay switch itself off). true: read; false: waiting for the first frame;
    // null: unavailable (use the screen-copy fallback).
    bool? GrabWgc(IntPtr window, Rectangle region, Bitmap shot)
    {
        if (wgcDisabled || window == IntPtr.Zero) return null;
        try
        {
            if (wgc == null || wgc.Hwnd != window || wgc.Closed)
            {
                wgc?.Dispose();
                wgc = new WgcCapture(window);
                Log.Write("capture: Windows.Graphics.Capture");
            }
            if (Native.DwmGetWindowAttribute(window, 9, out Native.RECT fb, 16) != 0) return null;
            return wgc.Grab(new Rectangle(region.X - fb.Left, region.Y - fb.Top, region.Width, region.Height), shot);
        }
        catch (Exception e)
        {
            Log.Write($"Windows.Graphics.Capture unavailable, using screen copy: {e}");
            wgcDisabled = true;
            try { wgc?.Dispose(); } catch { }
            wgc = null;
            return null;
        }
    }

    Rectangle SubRegion(Rectangle g) => new(
        g.X + (int)(g.Width * settings.RegionLeft),
        g.Y + (int)(g.Height * settings.RegionTop),
        Math.Max(1, (int)(g.Width * settings.RegionWidth)),
        Math.Max(1, (int)(g.Height * settings.RegionHeight)));

    string NameOfTarget(IntPtr h)
    {
        if (h != targetName) { targetName = h; targetNameText = Native.ProcessNameOf(h); }
        return targetNameText;
    }

    void Emit(PreviewState state, Bitmap? image = null, string ocr = "")
    {
        if (!PreviewWanted || Preview == null) { image?.Dispose(); return; }
        var target = targetRect.IsEmpty ? "" : $"{targetNameText} · {targetRect.Width}×{targetRect.Height}";
        Preview.Invoke(new PreviewFrame(state, image, ocr, boxText, target));
    }

    async Task TickAsync()
    {
        if (busy) return;
        busy = true;
        try
        {
            if (Paused) { Emit(PreviewState.Paused); return; }
            var (window, rect) = FindTarget();
            targetRect = rect;
            if (!targetRect.IsEmpty) { seenTarget = true; lastTarget = DateTime.Now; NameOfTarget(window); }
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
                Emit(!enabled ? PreviewState.Off : reader.LanguageTag == null ? PreviewState.NoOcr : PreviewState.NoTarget);
                return;
            }
            var region = SubRegion(targetRect);
            if (showRegion) RegionFrame.ShowAt(region); else RegionFrame.HideFrame();

            using var shot = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppArgb);
            var got = GrabWgc(window, region, shot);
            if (got == false) return;               // first frame not here yet
            if (got == null)
            {
                // Fallback: read the screen, and hide our own windows from that capture.
                if (!affinityOn)
                {
                    affinityOn = true;
                    Native.SetWindowDisplayAffinity(Handle, Native.WDA_EXCLUDEFROMCAPTURE);
                    RegionFrame.UseAffinity = true;
                }
                using var g = Graphics.FromImage(shot);
                g.CopyFromScreen(region.Location, Point.Empty, region.Size);
            }
            reader.KeepMask = PreviewWanted && PreviewMask;
            var text = await reader.ReadAsync(shot);
            if (settings.SaveDebugImages) SaveProbe(shot, region, text);
            Bitmap? PreviewImage() => !PreviewWanted ? null : reader.KeepMask ? reader.TakeMask() : new Bitmap(shot);

            if (text.Length < 3)
            {
                if (Visible && (DateTime.Now - lastSeen).TotalMilliseconds > 700) Hide();
                stableCandidate = ""; stableCount = 0;
                Emit(PreviewState.NoText, PreviewImage());
                return;
            }
            lastSeen = DateTime.Now;
            // Translate only after the same text was read twice in a row (skips half-drawn lines).
            if (Similar(text, stableCandidate)) stableCount++; else { stableCandidate = text; stableCount = 1; }
            if (stableCount < 2 || Similar(text, shownSource))
            {
                if (!Visible && boxText.Length > 0 && Similar(text, shownSource)) ShowOver(region);
                Emit(Similar(text, shownSource) ? PreviewState.Text : PreviewState.Reading, PreviewImage(), text);
                return;
            }

            if (text != lastRaw) Log.Write($"OCR: {text}");
            lastRaw = text;
            int generation = languageGeneration;
            var image = PreviewImage();
            var translated = await translator.TranslateAsync(text);
            if (string.IsNullOrWhiteSpace(translated) || generation != languageGeneration)
            {
                Emit(generation == languageGeneration && translator.LastError.Length > 0 ? PreviewState.Failed : PreviewState.Reading, image, text);
                return;
            }
            Log.Write($"-> : {translated}");
            shownSource = text;
            boxText = translated;
            ShowOver(region);
            Emit(PreviewState.Text, image, text);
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
        lastRegion = region;
        if (boxText.Length == 0) return;
        using var bmp = OverlayRenderer.Render(settings, boxText, region.Width, DeviceDpi);
        int w = bmp.Width, h = bmp.Height;
        int x = region.X + (region.Width - w) / 2;
        int y = settings.OverlayPosition == "Above"
            // Just above the subtitle area, so the original stays visible.
            ? region.Y - h - (int)(6 * DeviceDpi / 96f)
            // Right on top of the original subtitle.
            : Math.Min(region.Bottom - h, region.Y + region.Height / 2 - h / 2);
        y = Math.Max(targetRect.IsEmpty ? y : targetRect.Y, y);
        SetBounds(x, y, w, h);
        Push(bmp, x, y);
        if (!Visible) Show();
        TopMost = true;
    }

    // Shows a bitmap with per-pixel alpha (UpdateLayeredWindow); the box opacity setting is the constant alpha.
    void Push(Bitmap bmp, int x, int y)
    {
        IntPtr screen = Native.GetDC(IntPtr.Zero), mem = Native.CreateCompatibleDC(screen), hbmp = IntPtr.Zero, old = IntPtr.Zero;
        try
        {
            hbmp = bmp.GetHbitmap(Color.FromArgb(0));
            old = Native.SelectObject(mem, hbmp);
            var size = new Native.SIZE { CX = bmp.Width, CY = bmp.Height };
            var src = new Native.POINT();
            var dst = new Native.POINT { X = x, Y = y };
            var blend = new Native.BLENDFUNCTION { Op = 0, Flags = 0, Alpha = (byte)Math.Round(Math.Clamp(settings.OverlayOpacity, 0.2, 1) * 255), Format = 1 };
            Native.UpdateLayeredWindow(Handle, screen, ref dst, ref size, mem, ref src, 0, ref blend, 2 /* ULW_ALPHA */);
        }
        finally
        {
            Native.ReleaseDC(IntPtr.Zero, screen);
            if (hbmp != IntPtr.Zero) { Native.SelectObject(mem, old); Native.DeleteObject(hbmp); }
            Native.DeleteDC(mem);
        }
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
    public static bool UseAffinity;
    public static bool Visible => frame is { Visible: true };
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
            frame.Load += (_, _) => { if (UseAffinity) Native.SetWindowDisplayAffinity(frame.Handle, Native.WDA_EXCLUDEFROMCAPTURE); };
        }
        frame.SetBounds(r.X, r.Y, r.Width, r.Height);
        if (!frame.Visible) frame.Show();
        if (UseAffinity) Native.SetWindowDisplayAffinity(frame.Handle, Native.WDA_EXCLUDEFROMCAPTURE);
        frame.Invalidate();
    }
    public static void HideFrame() { if (frame is { Visible: true }) frame.Hide(); }
}

static class Tray
{
    public const string AppName = "SubTranslator";
    public const string AuthorUrl = "https://mcozcan.com";
    public static NotifyIcon? Icon;
    public enum NoticeKind { Info, Update }
    // What the last balloon was about (clicking an update balloon opens the window).
    public static NoticeKind LastNotice { get; private set; }
    public static void Notify(string text, NoticeKind kind = NoticeKind.Info)
    {
        if (Icon == null) return;
        LastNotice = kind;
        Icon.BalloonTipTitle = AppName;
        Icon.BalloonTipText = text;
        Icon.ShowBalloonTip(kind == NoticeKind.Update ? 8000 : 1500);
    }
    public static void UpdateText(string pair)
    {
        if (Icon != null) Icon.Text = $"{AppName} ({pair})";
    }
}

static class SelfTest
{
    // Offline-ish self test (needs internet for translation): draws outlined white subtitles on a
    // noisy colored background, runs them through OCR and translation.
    public static (string Report, bool Ok) Run(Settings settings)
    {
        var sb = new StringBuilder();
        var reader = new SubtitleReader(settings);
        var translator = new Translator(settings);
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
        return (sb.ToString(), ok == samples.Length);
    }
}

static class Program
{
    public static Overlay? OverlayInstance;
    static MainWindow? window;
    static Settings? appSettings;

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Contains("--test", StringComparer.OrdinalIgnoreCase))
        {
            // Runs on the thread pool: no WinForms SynchronizationContext, so blocking on
            // the async OCR / HTTP calls cannot deadlock.
            return Task.Run(() => RunSelfTest(args)).GetAwaiter().GetResult();
        }

        // --render-screenshots <folder>: draws the windows into PNG files without showing anything
        // (no window, no tray icon, no settings file, no log, no network) and exits.
        int shotsAt = Array.FindIndex(args, a => a.Equals("--render-screenshots", StringComparison.OrdinalIgnoreCase));
        if (shotsAt >= 0)
        {
            if (shotsAt + 1 >= args.Length) return 2;
            ApplicationConfiguration.Initialize();
            return Screenshots.Render(args[shotsAt + 1]);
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
        L.Init(settings);
        Theme.Apply(settings.Theme);
        if (OcrEngine.AvailableRecognizerLanguages.Count == 0)
        {
            MessageBox.Show(
                L.S("No Windows OCR (text recognition) language is installed.\n\n" +
                    "Open Settings > Time & language > Language & region, add the language of the subtitles " +
                    "(for example English) and make sure its optional features are installed, then start this tool again.",
                    "Yüklü bir Windows OCR (metin tanıma) dili yok.\n\n" +
                    "Ayarlar > Saat ve dil > Dil ve bölge'yi açın, altyazıların dilini (örneğin İngilizce) ekleyin " +
                    "ve isteğe bağlı özelliklerinin yüklü olduğundan emin olun; sonra aracı yeniden başlatın."),
                Tray.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 1;
        }
        bool Has(string a) => args.Contains(a, StringComparer.OrdinalIgnoreCase);
        string? startNotice = Has("--updated")
            ? L.S($"Updated to version {Updater.CurrentText}.", $"Sürüm {Updater.CurrentText} sürümüne güncellendi.")
            : Has("--update-failed")
                ? L.S("The update could not be installed; the previous version was kept. See the log for details.",
                      "Güncelleme kurulamadı; önceki sürüm korundu. Ayrıntılar kayıt dosyasında.")
                : null;
        if (startNotice != null) Log.Write(Has("--updated") ? $"running version {Updater.CurrentText} after update" : "started after a failed update");
        RunOverlay(settings, openWindow: !settings.WelcomeShown && game == null || Has("--settings"), startNotice);
        return 0;
    }

    // Writes selftest-result.txt next to the exe. Exit code 0 = every sample was read and translated.
    // "--source xx" / "--target yy" override the languages for this run only (settings are not changed).
    static int RunSelfTest(string[] args)
    {
        var outPath = Path.Combine(AppContext.BaseDirectory, "selftest-result.txt");
        var settings = Settings.Load();
        string? Arg(string name)
        {
            int i = Array.FindIndex(args, a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
        settings.SourceLanguage = Arg("--source") ?? settings.SourceLanguage;
        settings.TargetLanguage = Arg("--target") ?? settings.TargetLanguage;
        var (report, ok) = SelfTest.Run(settings);
        File.WriteAllText(outPath, report, new UTF8Encoding(true));
        return ok ? 0 : 1;
    }

    static void RunOverlay(Settings settings, bool openWindow, string? startNotice)
    {
        appSettings = settings;
        using var overlay = new Overlay(settings);
        OverlayInstance = overlay;
        using var icon = AppIcon.Create(32);
        Tray.Icon = new NotifyIcon { Icon = icon, Visible = true };
        Tray.Icon.MouseDoubleClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowWindow(); };
        Tray.Icon.BalloonTipClicked += (_, _) => { if (Tray.LastNotice == Tray.NoticeKind.Update) ShowWindow(); };
        BuildTrayMenu();
        Tray.UpdateText(overlay.LanguagePair);
        overlay.StateChanged += () => Tray.UpdateText(overlay.LanguagePair);
        // The tray menu shows "Update to version X" while an update is available.
        var lastAvailable = Updater.Available;
        Updater.Changed += () =>
        {
            if (Updater.Available == lastAvailable) return;
            lastAvailable = Updater.Available;
            BuildTrayMenu();
        };
        overlay.Load += (_, _) => _ = Updater.AutoCheckAsync(settings);
        if (openWindow)
        {
            overlay.Load += (_, _) => BeginShowWindow();
        }
        else if (startNotice != null)
        {
            Tray.Notify(startNotice);
        }
        else
        {
            Tray.Notify(L.S($"Running ({overlay.LanguagePair}). Double-click the tray icon for settings. Ctrl+Alt+T: on/off, Ctrl+Alt+R: capture region, Ctrl+Alt+L: next language",
                            $"Çalışıyor ({overlay.LanguagePair}). Ayarlar için tepsi simgesine çift tıklayın. Ctrl+Alt+T: aç/kapa, Ctrl+Alt+R: okunan alan, Ctrl+Alt+L: sonraki dil"));
        }
        Application.Run(overlay);
        Tray.Icon.Visible = false;
    }

    static void BeginShowWindow()
    {
        var o = OverlayInstance;
        if (o == null) return;
        o.BeginInvoke(() =>
        {
            ShowWindow();
            if (appSettings is { WelcomeShown: false } s) { s.WelcomeShown = true; s.Save(); }
        });
    }

    public static void ShowWindow()
    {
        if (OverlayInstance == null || appSettings == null) return;
        if (window == null || window.IsDisposed) window = new MainWindow(OverlayInstance, appSettings);
        window.ShowAndActivate();
    }

    // Opens the window (so the download progress is visible) and installs the available update.
    public static void StartUpdate()
    {
        ShowWindow();
        _ = Updater.UpdateAsync(window);
    }

    static async Task CheckForUpdatesFromTray()
    {
        var outcome = await Updater.CheckAsync();
        switch (outcome)
        {
            case Updater.CheckOutcome.UpdateAvailable when Updater.Available is { } r:
                Tray.Notify(L.S($"Version {r.VersionText} is available. Click here or open the window to update.",
                                $"Sürüm {r.VersionText} yayınlandı. Güncellemek için buraya tıklayın ya da pencereyi açın."), Tray.NoticeKind.Update);
                break;
            case Updater.CheckOutcome.UpToDate:
                Tray.Notify(L.S($"You have the latest version ({Updater.CurrentText}).", $"En son sürümü kullanıyorsunuz ({Updater.CurrentText})."));
                break;
            default:
                Tray.Notify(L.S("Could not check for updates (no connection to GitHub?).", "Güncellemeler denetlenemedi (GitHub'a bağlantı yok mu?)."));
                break;
        }
    }

    // Tray menu (rebuilt when the interface language changes).
    public static void BuildTrayMenu()
    {
        var overlay = OverlayInstance;
        if (overlay == null || Tray.Icon == null) return;
        var old = Tray.Icon.ContextMenuStrip;
        var menu = ThemedMenu.Create(Theme.SystemScale());
        if (Updater.Available is { } release)
        {
            var upd = new ToolStripMenuItem(L.S($"Version {release.VersionText} available — Update", $"Sürüm {release.VersionText} yayınlandı — Güncelle"), null, (_, _) => StartUpdate());
            upd.Font = new Font(menu.Font, FontStyle.Bold);
            menu.Items.Add(upd);
            menu.Items.Add(new ToolStripSeparator());
        }
        var open = new ToolStripMenuItem(L.S("Open SubTranslator", "SubTranslator'ı aç"), null, (_, _) => ShowWindow());
        open.Font = new Font(menu.Font, FontStyle.Bold);
        menu.Items.Add(open);
        menu.Items.Add(new ToolStripSeparator());
        var onOff = new ToolStripMenuItem(L.S("Translation on/off", "Çeviri aç/kapa"), null, (_, _) => overlay.ToggleEnabled()) { ShortcutKeyDisplayString = "Ctrl+Alt+T" };
        var frame = new ToolStripMenuItem(L.S("Show capture region", "Okunan alanı göster"), null, (_, _) => overlay.ToggleRegion()) { ShortcutKeyDisplayString = "Ctrl+Alt+R" };
        menu.Items.Add(onOff);
        menu.Items.Add(frame);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(LanguageMenu(L.S("Target language", "Hedef dil"), overlay, isSource: false));
        menu.Items.Add(LanguageMenu(L.S("Source language", "Kaynak dil"), overlay, isSource: true));
        menu.Items.Add(new ToolStripMenuItem(L.S("Next favourite language", "Sonraki favori dil"), null, (_, _) => overlay.CycleFavorite()) { ShortcutKeyDisplayString = "Ctrl+Alt+L" });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(L.S("Settings…", "Ayarlar…"), null, (_, _) => ShowWindow());
        menu.Items.Add(L.S("Open log", "Kayıt dosyasını aç"), null, (_, _) => OpenFile(Log.FilePath));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(L.S("Check for updates", "Güncellemeleri denetle"), null, async (_, _) => await CheckForUpdatesFromTray());
        var auto = new ToolStripMenuItem(L.S("Check for updates at start-up", "Açılışta güncellemeleri denetle"), null, (_, _) =>
        {
            if (appSettings == null) return;
            appSettings.CheckForUpdates = !appSettings.CheckForUpdates;
            appSettings.Save();
        });
        menu.Items.Add(auto);
        menu.Items.Add(new ToolStripMenuItem(
            L.S($"Version {Updater.CurrentText} · Made by mcozcan.com", $"Sürüm {Updater.CurrentText} · mcozcan.com tarafından yapılmıştır"),
            null, (_, _) => OpenUrl(Tray.AuthorUrl)) { ToolTipText = Tray.AuthorUrl });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(L.S("Exit", "Çıkış"), null, (_, _) => Application.Exit());
        menu.Opening += (_, _) =>
        {
            onOff.Checked = overlay.IsOn;
            frame.Checked = overlay.FrameShown;
            auto.Checked = appSettings?.CheckForUpdates ?? true;
        };
        Tray.Icon.ContextMenuStrip = menu;
        old?.Dispose();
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
        string otherText = L.S("Other… (enter code)", "Diğer… (kod girin)");
        if (isSource)
        {
            root.DropDownItems.Add(new ToolStripMenuItem(L.S("Auto-detect", "Otomatik algıla")) { Tag = "auto" });
            root.DropDownItems.Add(new ToolStripSeparator());
        }
        foreach (var (code, name) in Languages.Common)
            root.DropDownItems.Add(new ToolStripMenuItem(name) { Tag = code, ShortcutKeyDisplayString = code });
        root.DropDownItems.Add(new ToolStripSeparator());
        var other = new ToolStripMenuItem(otherText) { Tag = "" };
        root.DropDownItems.Add(other);
        foreach (ToolStripItem item in root.DropDownItems)
            if (item is ToolStripMenuItem mi && mi.Tag is string code)
                mi.Click += (_, _) =>
                {
                    if (code.Length > 0) { Apply(code); return; }
                    var current = isSource ? overlay.SourceLanguage : overlay.TargetLanguage;
                    var entered = CodePrompt.Ask(title, Languages.IsAuto(current) ? "" : current);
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
            other.Text = any ? otherText : L.S($"Other: {current} (enter code)", $"Diğer: {current} (kod girin)");
        };
        return root;
    }

    public static void OpenFile(string path)
    {
        try
        {
            if (!File.Exists(path)) File.WriteAllText(path, "");
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception e) { Log.Write($"could not open {Path.GetFileName(path)}: {e.Message}"); }
    }

    public static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception e) { Log.Write($"could not open {url}: {e.Message}"); }
    }
}
