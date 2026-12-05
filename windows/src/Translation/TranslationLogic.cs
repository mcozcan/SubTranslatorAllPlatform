// Pure helpers for the translation services: request bodies, response parsing and language codes.
// No UI and no network, so they can be covered by the tests in tests\.

using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace GameSubtitleTranslator;

public static class TranslationServices
{
    public const string Google = "google", DeepL = "deepl", DeepSeek = "deepseek", Ollama = "ollama", OpenAi = "openai";
    public static readonly string[] All = [Google, DeepL, DeepSeek, Ollama, OpenAi];

    public const string DefaultDeepSeekModel = "deepseek-chat";
    public const string DefaultOllamaUrl = "http://localhost:11434";
    public const string DefaultAiUrl = "https://api.openai.com/v1";
    public const string DefaultAiModel = "gpt-4o-mini";

    public static string Normalize(string? id) =>
        All.FirstOrDefault(s => s.Equals(id?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? Google;

    public static bool IsLlm(string id) => id is DeepSeek or Ollama or OpenAi;

    public static bool IsAuto(string? code) => string.IsNullOrWhiteSpace(code) || code.Trim().Equals("auto", StringComparison.OrdinalIgnoreCase);

    // ---------------------------------------------------------------- languages

    // English name of a language code for the AI prompt ("tr" -> "Turkish", "zh-CN" -> "Chinese (Simplified)").
    public static string EnglishName(string code)
    {
        code = code.Trim();
        switch (code.ToLowerInvariant())
        {
            case "zh-cn": case "zh": return "Chinese (Simplified)";
            case "zh-tw": return "Chinese (Traditional)";
            case "iw": return "Hebrew";
            case "jw": return "Javanese";
        }
        try
        {
            var name = CultureInfo.GetCultureInfo(code).EnglishName;
            if (!string.IsNullOrWhiteSpace(name) && !name.StartsWith("Unknown", StringComparison.OrdinalIgnoreCase)) return name;
        }
        catch (CultureNotFoundException) { }
        return code;
    }

    // DeepL target codes: EN and PT need a variant, Chinese uses ZH-HANS / ZH-HANT.
    public static string DeepLTarget(string code)
    {
        var c = code.Trim().ToLowerInvariant();
        return c switch
        {
            "en" => "EN-US",
            "pt" => "PT-BR",
            "zh" or "zh-cn" => "ZH-HANS",
            "zh-tw" => "ZH-HANT",
            "iw" => "HE",
            _ => c.ToUpperInvariant(),
        };
    }

    // DeepL source codes have no variant; null = let DeepL detect it.
    public static string? DeepLSource(string code)
    {
        if (IsAuto(code)) return null;
        var c = code.Trim().ToLowerInvariant();
        if (c == "iw") return "HE";
        int dash = c.IndexOf('-');
        return (dash > 0 ? c[..dash] : c).ToUpperInvariant();
    }

    // Free DeepL API keys end with ":fx" and use their own host.
    public static string DeepLEndpoint(string key) =>
        key.Trim().EndsWith(":fx", StringComparison.OrdinalIgnoreCase)
            ? "https://api-free.deepl.com/v2/translate"
            : "https://api.deepl.com/v2/translate";

    public static string DeepLBody(string text, string from, string to)
    {
        var o = new JsonObject
        {
            ["text"] = new JsonArray(text),
            ["target_lang"] = DeepLTarget(to),
        };
        if (DeepLSource(from) is { } src) o["source_lang"] = src;
        return o.ToJsonString();
    }

    public static string? ParseDeepL(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("translations", out var t) && t.ValueKind == JsonValueKind.Array)
            {
                var sb = new StringBuilder();
                foreach (var e in t.EnumerateArray())
                    if (e.TryGetProperty("text", out var s) && s.ValueKind == JsonValueKind.String) sb.Append(s.GetString());
                var r = sb.ToString().Trim();
                return r.Length > 0 ? r : null;
            }
        }
        catch (JsonException) { }
        return null;
    }

    // ---------------------------------------------------------------- AI (OpenAI-compatible chat)

    public static string SystemPrompt(string from, string to)
    {
        var source = IsAuto(from) ? "the language it is written in" : EnglishName(from);
        return $"You translate video and game subtitles from {source} into {EnglishName(to)}. " +
               "The text was read from the screen with OCR and may contain small recognition errors; fix them silently. " +
               "Keep the meaning, tone and names. Reply with the translation only: no quotes, notes, explanations or alternatives. " +
               $"If the text is already in {EnglishName(to)}, reply with it unchanged.";
    }

    // Base URL ("http://localhost:11434", ".../v1", ".../v1/") -> ".../v1/chat/completions".
    public static string ChatEndpoint(string baseUrl, bool addV1)
    {
        var b = baseUrl.Trim().TrimEnd('/');
        if (b.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)) return b;
        if (addV1 && !b.EndsWith("/v1", StringComparison.OrdinalIgnoreCase)) b += "/v1";
        return b + "/chat/completions";
    }

    public static string ChatBody(string model, string from, string to, string text)
    {
        var o = new JsonObject
        {
            ["model"] = model,
            ["temperature"] = 0.2,
            ["stream"] = false,
            ["messages"] = new JsonArray(
                new JsonObject { ["role"] = "system", ["content"] = SystemPrompt(from, to) },
                new JsonObject { ["role"] = "user", ["content"] = text }),
        };
        return o.ToJsonString();
    }

    public static string? ParseChat(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("choices", out var ch) && ch.ValueKind == JsonValueKind.Array && ch.GetArrayLength() > 0
                && ch[0].TryGetProperty("message", out var m) && m.TryGetProperty("content", out var c) && c.ValueKind == JsonValueKind.String)
                return CleanAiText(c.GetString());
        }
        catch (JsonException) { }
        return null;
    }

    static readonly Regex Think = new(@"<think>.*?</think>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Removes reasoning blocks and wrapping quotes some models add.
    public static string? CleanAiText(string? s)
    {
        if (s == null) return null;
        s = Think.Replace(s, "");
        int open = s.IndexOf("<think>", StringComparison.OrdinalIgnoreCase);
        if (open >= 0) s = s[..open];
        s = s.Trim();
        if (s.Length >= 2 && (s[0] == '"' && s[^1] == '"' || s[0] == '“' && s[^1] == '”')) s = s[1..^1].Trim();
        return s.Length > 0 ? s : null;
    }

    // Names of the models installed in Ollama (GET /api/tags).
    public static List<string> ParseOllamaModels(string json)
    {
        var list = new List<string>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("models", out var m) && m.ValueKind == JsonValueKind.Array)
                foreach (var e in m.EnumerateArray())
                    if (e.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String && n.GetString() is { Length: > 0 } s)
                        list.Add(s);
        }
        catch (JsonException) { }
        return list;
    }

    // Short reason from an error response body ({"error":{"message":..}} / {"message":..} / {"error":".."}).
    public static string ErrorMessage(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var r = doc.RootElement;
            if (r.TryGetProperty("error", out var e))
            {
                if (e.ValueKind == JsonValueKind.String) return e.GetString() ?? "";
                if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String) return m.GetString() ?? "";
            }
            if (r.TryGetProperty("message", out var msg) && msg.ValueKind == JsonValueKind.String) return msg.GetString() ?? "";
        }
        catch (JsonException) { }
        return body.Length > 160 ? body[..160] : body;
    }
}
