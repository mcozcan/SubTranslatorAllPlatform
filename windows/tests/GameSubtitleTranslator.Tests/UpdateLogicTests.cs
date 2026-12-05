using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using GameSubtitleTranslator;
using Xunit;

namespace GameSubtitleTranslator.Tests;

public class VersionTests
{
    [Theory]
    [InlineData("v1.1.0", 1, 1, 0)]
    [InlineData("1.2.3", 1, 2, 3)]
    [InlineData("V2.0", 2, 0, 0)]
    [InlineData(" v10.20.30 ", 10, 20, 30)]
    [InlineData("v1.2.3.4", 1, 2, 3)]
    [InlineData("v1.2.3-beta.1", 1, 2, 3)]
    public void ParsesTags(string tag, int major, int minor, int patch)
    {
        Assert.Equal(new Version(major, minor, patch), UpdateLogic.ParseVersion(tag));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("latest")]
    [InlineData("v1")]
    [InlineData("release-1.2.0")]
    [InlineData("v1..2")]
    public void RejectsNonVersions(string? tag) => Assert.Null(UpdateLogic.ParseVersion(tag));

    [Theory]
    [InlineData("v1.1.1", true)]
    [InlineData("v1.2.0", true)]
    [InlineData("v2.0.0", true)]
    [InlineData("v1.10.0", true)]   // semantic, not string comparison
    [InlineData("v1.1.0", false)]
    [InlineData("v1.0.9", false)]
    [InlineData("v0.9.0", false)]
    [InlineData("garbage", false)]
    public void ComparesWithAssemblyVersion(string tag, bool newer)
    {
        // Assembly versions have four parts (1.1.0.0); only major.minor.patch counts.
        Assert.Equal(newer, UpdateLogic.IsNewer(tag, new Version(1, 1, 0, 0)));
    }

    [Fact]
    public void CompareIgnoresMissingPatch()
    {
        Assert.Equal(0, UpdateLogic.Compare(new Version(1, 1), new Version(1, 1, 0, 0)));
        Assert.True(UpdateLogic.Compare(new Version(1, 9, 0), new Version(1, 10, 0)) < 0);
    }

    [Fact]
    public void FormatsThreeParts() => Assert.Equal("1.1.0", UpdateLogic.Format(new Version(1, 1, 0, 0)));

    [Theory]
    [InlineData("v1.2.0-rc1", true)]
    [InlineData("v1.2.0+build5", true)]
    [InlineData("v1.2.0", false)]
    public void DetectsSuffix(string tag, bool suffix) => Assert.Equal(suffix, UpdateLogic.HasSuffix(tag));
}

public class ReleaseJsonTests
{
    // Shape of GET /repos/{owner}/{repo}/releases/latest (trimmed).
    const string Json = """
    {
      "url": "https://api.github.com/repos/mcozcan/game-subtitle-translator/releases/1",
      "html_url": "https://github.com/mcozcan/game-subtitle-translator/releases/tag/v1.2.0",
      "id": 1,
      "tag_name": "v1.2.0",
      "name": "v1.2.0",
      "draft": false,
      "prerelease": false,
      "body": "### Added\n- Something new",
      "assets": [
        {
          "name": "checksums.txt",
          "size": 120,
          "digest": "sha256:1111111111111111111111111111111111111111111111111111111111111111",
          "browser_download_url": "https://github.com/mcozcan/game-subtitle-translator/releases/download/v1.2.0/checksums.txt"
        },
        {
          "name": "GameSubtitleTranslator-v1.2.0-win-arm64.zip",
          "size": 100,
          "browser_download_url": "https://github.com/mcozcan/game-subtitle-translator/releases/download/v1.2.0/GameSubtitleTranslator-v1.2.0-win-arm64.zip"
        },
        {
          "name": "GameSubtitleTranslator-v1.2.0-win-x64.zip",
          "size": 6439496,
          "digest": "sha256:ABCDEF0123456789abcdef0123456789ABCDEF0123456789abcdef0123456789",
          "content_type": "application/zip",
          "browser_download_url": "https://github.com/mcozcan/game-subtitle-translator/releases/download/v1.2.0/GameSubtitleTranslator-v1.2.0-win-x64.zip"
        }
      ]
    }
    """;

    [Fact]
    public void ParsesRelease()
    {
        var r = UpdateLogic.ParseRelease(Json);
        Assert.NotNull(r);
        Assert.Equal("v1.2.0", r!.Tag);
        Assert.Equal(new Version(1, 2, 0), r.Version);
        Assert.Equal("1.2.0", r.VersionText);
        Assert.Equal("### Added\n- Something new", r.Notes);
        Assert.Equal("https://github.com/mcozcan/game-subtitle-translator/releases/tag/v1.2.0", r.HtmlUrl);
        Assert.False(r.Draft);
        Assert.False(r.Prerelease);
        Assert.Equal(3, r.Assets.Count);
        Assert.Null(r.Assets[1].Digest);
    }

    [Fact]
    public void SelectsTheWindowsX64Zip()
    {
        var r = UpdateLogic.ParseRelease(Json)!;
        var a = UpdateLogic.SelectAsset(r.Assets);
        Assert.NotNull(a);
        Assert.Equal("GameSubtitleTranslator-v1.2.0-win-x64.zip", a!.Name);
        Assert.Equal(6439496, a.Size);
        Assert.Equal("abcdef0123456789abcdef0123456789abcdef0123456789abcdef0123456789", UpdateLogic.Sha256FromDigest(a.Digest));
        Assert.True(UpdateLogic.IsUpdate(r, new Version(1, 1, 0, 0)));
        Assert.False(UpdateLogic.IsUpdate(r, new Version(1, 2, 0, 0)));
    }

    [Fact]
    public void AssetMustBeHttpsAndNamedRight()
    {
        Assert.Null(UpdateLogic.SelectAsset([new ReleaseAsset("GameSubtitleTranslator-v1.2.0-win-x64.zip", "http://example.com/a.zip", 1, null)]));
        Assert.Null(UpdateLogic.SelectAsset([new ReleaseAsset("GameSubtitleTranslator-win-x64.zip", "https://example.com/a.zip", 1, null)]));
        Assert.Null(UpdateLogic.SelectAsset([new ReleaseAsset("Other-v1.2.0-win-x64.zip", "https://example.com/a.zip", 1, null)]));
        Assert.Null(UpdateLogic.SelectAsset([new ReleaseAsset("GameSubtitleTranslator-v1.2.0-win-x64.zip.sig", "https://example.com/a", 1, null)]));
        Assert.NotNull(UpdateLogic.SelectAsset([new ReleaseAsset("gamesubtitletranslator-1.2.0-WIN-X64.ZIP", "https://example.com/a.zip", 1, null)]));
        Assert.Null(UpdateLogic.SelectAsset([]));
    }

    [Fact]
    public void ReleaseWithoutUsableAssetIsNotOffered()
    {
        var r = new ReleaseInfo("v9.0.0", "", "", "", false, false, [new ReleaseAsset("notes.txt", "https://example.com/n", 1, null)]);
        Assert.False(UpdateLogic.IsUpdate(r, new Version(1, 1, 0)));
    }

    [Theory]
    [InlineData(true, false, "v9.0.0")]
    [InlineData(false, true, "v9.0.0")]
    [InlineData(false, false, "v9.0.0-beta")]
    public void DraftsAndPrereleasesAreNotOffered(bool draft, bool pre, string tag)
    {
        var r = new ReleaseInfo(tag, "", "", "", draft, pre,
            [new ReleaseAsset("GameSubtitleTranslator-v9.0.0-win-x64.zip", "https://example.com/a.zip", 1, null)]);
        Assert.False(UpdateLogic.IsUpdate(r, new Version(1, 1, 0)));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"message\":\"Not Found\",\"documentation_url\":\"https://docs.github.com\"}")]
    [InlineData("{\"tag_name\": 5}")]
    public void InvalidResponsesGiveNull(string json) => Assert.Null(UpdateLogic.ParseRelease(json));

    [Fact]
    public void ToleratesMissingOptionalFields()
    {
        var r = UpdateLogic.ParseRelease("""{"tag_name":"v1.3.0","assets":[{"name":"x"},{"browser_download_url":"https://e/x"},5]}""");
        Assert.NotNull(r);
        Assert.Empty(r!.Assets);
        Assert.Equal("", r.Notes);
    }
}

public class DigestTests
{
    [Theory]
    [InlineData("sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    [InlineData(" sha256:0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF0123456789ABCDEF ", "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    [InlineData("sha1:0123456789abcdef0123456789abcdef01234567", null)]
    [InlineData("sha256:1234", null)]
    [InlineData("sha256:zz23456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ParsesSha256Digest(string? digest, string? expected) => Assert.Equal(expected, UpdateLogic.Sha256FromDigest(digest));

    [Fact]
    public void HashComparison()
    {
        var data = Encoding.UTF8.GetBytes("hello");
        var hash = SHA256.HashData(data);
        var hex = UpdateLogic.Sha256FromDigest("sha256:" + Convert.ToHexString(hash))!;
        Assert.True(UpdateLogic.HashMatches(hex, hash));
        Assert.True(UpdateLogic.HashMatches(hex.ToUpperInvariant(), hash));
        Assert.False(UpdateLogic.HashMatches(hex, SHA256.HashData(Encoding.UTF8.GetBytes("hellO"))));
    }
}

public class ScheduleTests
{
    static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact] public void NeverCheckedChecks() => Assert.True(UpdateLogic.ShouldAutoCheck(true, null, Now));
    [Fact] public void DisabledNeverChecks() => Assert.False(UpdateLogic.ShouldAutoCheck(false, null, Now));
    [Fact] public void OncePerDay() => Assert.False(UpdateLogic.ShouldAutoCheck(true, Now.AddHours(-23), Now));
    [Fact] public void AfterADay() => Assert.True(UpdateLogic.ShouldAutoCheck(true, Now.AddHours(-24), Now));
    [Fact] public void ClockMovedBack() => Assert.True(UpdateLogic.ShouldAutoCheck(true, Now.AddDays(3), Now));
}

public sealed class TempDir : IDisposable
{
    public string Path { get; }
    public TempDir(string name = "gst-test")
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"{name}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path);
    }
    public string Sub(params string[] parts) => System.IO.Path.Combine([Path, .. parts]);
    public void Dispose() { try { Directory.Delete(Path, true); } catch { } }
}

public class FileLayoutTests
{
    [Fact]
    public void FindsAppRootInZipFolder()
    {
        using var t = new TempDir();
        Assert.Null(UpdateLogic.FindAppRoot(t.Path));
        Directory.CreateDirectory(t.Sub("GameSubtitleTranslator"));
        File.WriteAllText(t.Sub("GameSubtitleTranslator", UpdateLogic.ExeName), "x");
        Assert.Equal(t.Sub("GameSubtitleTranslator"), UpdateLogic.FindAppRoot(t.Path));
        File.WriteAllText(t.Sub(UpdateLogic.ExeName), "x");
        Assert.Equal(t.Path, UpdateLogic.FindAppRoot(t.Path));
    }

    [Theory]
    [InlineData("C:\\a b", "'C:\\a b'")]
    [InlineData("C:\\it's", "'C:\\it''s'")]
    [InlineData("C:\\\u2018x\u2019", "'C:\\\u2018\u2018x\u2019\u2019'")]
    [InlineData("$env:x `n", "'$env:x `n'")]
    public void QuotesForPowerShell(string input, string expected) => Assert.Equal(expected, UpdateLogic.PsQuote(input));

    [Fact]
    public void ScriptKeepsUserFiles()
    {
        var script = UpdateLogic.BuildUpdaterScript(1234, @"C:\new", @"C:\app", UpdateLogic.ExeName, "1.2.0");
        Assert.Contains("$AppPid = 1234", script);
        foreach (var k in new[] { "settings.json", "translator-log.txt", "debug", "previous" })
            Assert.Contains($"'{k}'", script);
        Assert.Contains("$Restart = $true", script);
    }
}

// Runs the real updater script with a hidden powershell.exe (CreateNoWindow) on temporary folders.
// The app restart is switched off, so nothing is started and no window appears.
public class UpdaterScriptTests
{
    static int RunScript(string script, out string output)
    {
        var psi = new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand", UpdateLogic.EncodeCommand(script) })
            psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        Assert.True(p.WaitForExit(120_000), "updater script timed out");
        output = stdout.Result + stderr.Result;
        return p.ExitCode;
    }

    const int NoSuchPid = int.MaxValue;

    static (string Source, string Target) Setup(TempDir t)
    {
        var source = t.Sub("new", "GameSubtitleTranslator");
        var target = t.Sub("install it's ü");
        Directory.CreateDirectory(source);
        Directory.CreateDirectory(target);
        Directory.CreateDirectory(System.IO.Path.Combine(target, "debug"));
        File.WriteAllText(System.IO.Path.Combine(target, UpdateLogic.ExeName), "old exe");
        File.WriteAllText(System.IO.Path.Combine(target, "a.dll"), "old a");
        File.WriteAllText(System.IO.Path.Combine(target, "b.dll"), "old b");
        File.WriteAllText(System.IO.Path.Combine(target, "settings.json"), "user settings");
        File.WriteAllText(System.IO.Path.Combine(target, "translator-log.txt"), "old log\r\n");
        File.WriteAllText(System.IO.Path.Combine(target, "debug", "120000.png"), "png");
        File.WriteAllText(System.IO.Path.Combine(source, UpdateLogic.ExeName), "new exe");
        File.WriteAllText(System.IO.Path.Combine(source, "a.dll"), "new a");
        File.WriteAllText(System.IO.Path.Combine(source, "b.dll"), "new b");
        File.WriteAllText(System.IO.Path.Combine(source, "c.dll"), "new c");
        File.WriteAllText(System.IO.Path.Combine(source, "settings.json"), "shipped settings");
        return (source, target);
    }

    static string Read(string dir, params string[] parts) => File.ReadAllText(System.IO.Path.Combine([dir, .. parts]));

    [Fact]
    public void ReplacesFilesKeepsSettingsAndBacksUp()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var t = new TempDir();
        var (source, target) = Setup(t);
        var script = UpdateLogic.BuildUpdaterScript(NoSuchPid, source, target, UpdateLogic.ExeName, "1.2.0", restart: false, retries: 2);
        int code = RunScript(script, out var output);
        Assert.True(code == 0, $"exit {code}: {output}");
        Assert.Equal("new exe", Read(target, UpdateLogic.ExeName));
        Assert.Equal("new a", Read(target, "a.dll"));
        Assert.Equal("new c", Read(target, "c.dll"));
        Assert.Equal("user settings", Read(target, "settings.json"));
        Assert.Equal("png", Read(target, "debug", "120000.png"));
        Assert.Equal("old exe", Read(target, "previous", UpdateLogic.ExeName));
        Assert.Equal("old b", Read(target, "previous", "b.dll"));
        Assert.False(File.Exists(System.IO.Path.Combine(target, "previous", "settings.json")));
        Assert.False(Directory.Exists(System.IO.Path.Combine(target, "previous", "debug")));
        var log = Read(target, "translator-log.txt");
        Assert.StartsWith("old log", log);
        Assert.Contains("updated to 1.2.0", log);
        Assert.False(Directory.Exists(source));
    }

    [Fact]
    public void RollsBackWhenCopyFails()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var t = new TempDir();
        var (source, target) = Setup(t);
        var script = UpdateLogic.BuildUpdaterScript(NoSuchPid, source, target, UpdateLogic.ExeName, "1.2.0", restart: false, retries: 1);
        int code;
        string output;
        // b.dll can be read (so the backup works) but not overwritten: copying the new version fails
        // after a.dll was already replaced, so a.dll must be restored from the backup.
        using (new FileStream(System.IO.Path.Combine(target, "b.dll"), FileMode.Open, FileAccess.Read, FileShare.Read))
            code = RunScript(script, out output);
        Assert.True(code == 1, $"exit {code}: {output}");
        Assert.Equal("old a", Read(target, "a.dll"));
        Assert.Equal("old b", Read(target, "b.dll"));
        Assert.Equal("old exe", Read(target, UpdateLogic.ExeName));
        Assert.Equal("user settings", Read(target, "settings.json"));
        var log = Read(target, "translator-log.txt");
        Assert.Contains("restoring the previous one", log);
        Assert.True(Directory.Exists(source));
    }

    [Fact]
    public void CancelsWhenTheAppDoesNotExit()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var t = new TempDir();
        var (source, target) = Setup(t);
        // Our own (test) process never exits during the test: the script must give up without
        // touching anything. A 60 s wait is too long for a test, so use a 1 s variant of the script.
        var script = UpdateLogic.BuildUpdaterScript(Environment.ProcessId, source, target, UpdateLogic.ExeName, "1.2.0", restart: false, retries: 1)
            .Replace("-Timeout 60", "-Timeout 1");
        int code = RunScript(script, out var output);
        Assert.True(code == 3, $"exit {code}: {output}");
        Assert.Equal("old exe", Read(target, UpdateLogic.ExeName));
        Assert.False(Directory.Exists(System.IO.Path.Combine(target, "previous")));
    }
}
