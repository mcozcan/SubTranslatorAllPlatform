using System.Text.Json;
using Xunit;

namespace GameSubtitleTranslator;

// TranslationLogic.cs refers to Languages.IsAuto only through its own helper, so it compiles on its own.
public class TranslationLogicTests
{
    [Fact] public void UnknownServiceIsGoogle() => Assert.Equal("google", TranslationServices.Normalize("bogus"));
    [Fact] public void ServiceIsCaseInsensitive() => Assert.Equal("deepl", TranslationServices.Normalize(" DeepL "));

    [Theory]
    [InlineData("en", "EN-US")] [InlineData("pt", "PT-BR")] [InlineData("tr", "TR")] [InlineData("zh-CN", "ZH-HANS")] [InlineData("zh-TW", "ZH-HANT")]
    public void DeepLTargets(string code, string expected) => Assert.Equal(expected, TranslationServices.DeepLTarget(code));

    [Fact] public void DeepLAutoSourceIsOmitted() => Assert.False(JsonDocument.Parse(TranslationServices.DeepLBody("hi", "auto", "tr")).RootElement.TryGetProperty("source_lang", out _));
    [Fact] public void DeepLSourceLosesRegion() => Assert.Equal("EN", TranslationServices.DeepLSource("en-GB"));
    [Fact] public void DeepLFreeKeyUsesFreeHost() => Assert.Contains("api-free", TranslationServices.DeepLEndpoint("abc:fx"));
    [Fact] public void DeepLProKeyUsesProHost() => Assert.DoesNotContain("api-free", TranslationServices.DeepLEndpoint("abc"));
    [Fact] public void ParsesDeepL() => Assert.Equal("Merhaba", TranslationServices.ParseDeepL("{\"translations\":[{\"detected_source_language\":\"EN\",\"text\":\"Merhaba\"}]}"));
    [Fact] public void BadDeepLIsNull() => Assert.Null(TranslationServices.ParseDeepL("nope"));

    [Theory]
    [InlineData("http://localhost:11434", true, "http://localhost:11434/v1/chat/completions")]
    [InlineData("http://localhost:11434/v1/", true, "http://localhost:11434/v1/chat/completions")]
    [InlineData("https://api.deepseek.com", false, "https://api.deepseek.com/chat/completions")]
    [InlineData("https://api.openai.com/v1", false, "https://api.openai.com/v1/chat/completions")]
    [InlineData("https://x.test/v1/chat/completions", false, "https://x.test/v1/chat/completions")]
    public void ChatEndpoints(string baseUrl, bool addV1, string expected) => Assert.Equal(expected, TranslationServices.ChatEndpoint(baseUrl, addV1));

    [Fact]
    public void ChatBodyHasModelAndText()
    {
        var root = JsonDocument.Parse(TranslationServices.ChatBody("m1", "en", "tr", "Hello \"world\"")).RootElement;
        Assert.Equal("m1", root.GetProperty("model").GetString());
        Assert.Equal("Hello \"world\"", root.GetProperty("messages")[1].GetProperty("content").GetString());
        Assert.Contains("Turkish", root.GetProperty("messages")[0].GetProperty("content").GetString());
    }

    [Fact] public void ParsesChat() => Assert.Equal("Merhaba", TranslationServices.ParseChat("{\"choices\":[{\"message\":{\"content\":\"  \\\"Merhaba\\\" \"}}]}"));
    [Fact] public void StripsReasoning() => Assert.Equal("Selam", TranslationServices.CleanAiText("<think>hmm\nokay</think>\nSelam"));
    [Fact] public void EmptyChatIsNull() => Assert.Null(TranslationServices.ParseChat("{\"choices\":[{\"message\":{\"content\":\"\"}}]}"));
    [Fact] public void ParsesOllamaModels() => Assert.Equal(["qwen2.5:7b", "llama3"], TranslationServices.ParseOllamaModels("{\"models\":[{\"name\":\"qwen2.5:7b\"},{\"name\":\"llama3\"}]}"));
    [Fact] public void ErrorMessageNested() => Assert.Equal("bad key", TranslationServices.ErrorMessage("{\"error\":{\"message\":\"bad key\"}}"));
    [Fact] public void EnglishNames() { Assert.Equal("Turkish", TranslationServices.EnglishName("tr")); Assert.Equal("Chinese (Simplified)", TranslationServices.EnglishName("zh-CN")); }
}
