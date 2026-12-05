// Pure helpers for the GitHub Releases update check: version comparison, release JSON parsing,
// asset / digest selection and the text of the updater script. No UI, no network, so they can be
// covered by the tests in tests\ without opening any window.

using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GameSubtitleTranslator;

public sealed record ReleaseAsset(string Name, string DownloadUrl, long Size, string? Digest);

public sealed record ReleaseInfo(string Tag, string Name, string Notes, string HtmlUrl, bool Draft, bool Prerelease,
    IReadOnlyList<ReleaseAsset> Assets)
{
    public Version? Version => UpdateLogic.ParseVersion(Tag);
    public string VersionText => Version is { } v ? UpdateLogic.Format(v) : Tag;
}

public static class UpdateLogic
{
    public const string Owner = "mcozcan", Repo = "SubTranslatorAllPlatform";
    public const string LatestReleaseApi = "https://api.github.com/repos/" + Owner + "/" + Repo + "/releases/latest";
    public const string ExeName = "GameSubtitleTranslator.exe";

    // Release asset: GameSubtitleTranslator-<anything>-win-x64.zip (for example GameSubtitleTranslator-v1.1.0-win-x64.zip).
    static readonly Regex AssetName = new(@"^GameSubtitleTranslator-.+-win-x64\.zip$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex Tag = new(@"^\s*[vV]?(\d{1,9})\.(\d{1,9})(?:\.(\d{1,9}))?(?:\.(\d{1,9}))?(?<suffix>[-+][0-9A-Za-z.\-+]*)?\s*$", RegexOptions.CultureInvariant);

    // Top-level names in the install folder that the updater never replaces, backs up or deletes:
    // the user's settings, logs and debug output (including names used by older versions).
    public static readonly string[] KeptNames =
    [
        "settings.json", "translator-log.txt", "*.log", "selftest-result.txt", "debug", "previous",
        "ayarlar.json", "tani", "altyazi-*.txt",
    ];

    // "v1.2.3" / "1.2" / "V1.2.3-beta" -> 1.2.3 (missing parts are 0). Null when it is not a version.
    public static Version? ParseVersion(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        var m = Tag.Match(tag);
        if (!m.Success) return null;
        int Part(int i) => m.Groups[i].Success ? int.Parse(m.Groups[i].Value) : 0;
        return new Version(Part(1), Part(2), Part(3));
    }

    // True when the tag carries a pre-release / build suffix ("1.2.0-beta", "1.2.0+abc").
    public static bool HasSuffix(string? tag) => tag != null && Tag.Match(tag) is { Success: true } m && m.Groups["suffix"].Success;

    // Compares major.minor.patch only (assembly versions have a 4th part that is always 0 here).
    public static int Compare(Version a, Version b)
    {
        int c = a.Major.CompareTo(b.Major);
        if (c != 0) return c;
        c = a.Minor.CompareTo(b.Minor);
        if (c != 0) return c;
        return Math.Max(a.Build, 0).CompareTo(Math.Max(b.Build, 0));
    }

    public static string Format(Version v) => $"{v.Major}.{v.Minor}.{Math.Max(v.Build, 0)}";

    public static bool IsNewer(string? tag, Version current) => ParseVersion(tag) is { } v && Compare(v, current) > 0;

    // A release is offered only when it is a normal (not draft / pre-release) newer version that has
    // a usable asset.
    public static bool IsUpdate(ReleaseInfo r, Version current) =>
        !r.Draft && !r.Prerelease && !HasSuffix(r.Tag) && IsNewer(r.Tag, current) && SelectAsset(r.Assets) != null;

    // Parses the JSON of GET /repos/{owner}/{repo}/releases/latest. Null when it is not a release.
    public static ReleaseInfo? ParseRelease(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            string Str(JsonElement e, string name) =>
                e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";
            bool Bool(JsonElement e, string name) =>
                e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.True;
            var tag = Str(root, "tag_name");
            if (tag.Length == 0) return null;
            var assets = new List<ReleaseAsset>();
            if (root.TryGetProperty("assets", out var arr) && arr.ValueKind == JsonValueKind.Array)
                foreach (var a in arr.EnumerateArray())
                {
                    if (a.ValueKind != JsonValueKind.Object) continue;
                    var name = Str(a, "name");
                    var url = Str(a, "browser_download_url");
                    if (name.Length == 0 || url.Length == 0) continue;
                    long size = a.TryGetProperty("size", out var s) && s.ValueKind == JsonValueKind.Number && s.TryGetInt64(out var n) ? n : -1;
                    var digest = Str(a, "digest");
                    assets.Add(new ReleaseAsset(name, url, size, digest.Length > 0 ? digest : null));
                }
            return new ReleaseInfo(tag, Str(root, "name"), Str(root, "body"), Str(root, "html_url"), Bool(root, "draft"), Bool(root, "prerelease"), assets);
        }
        catch (JsonException) { return null; }
    }

    // The Windows x64 zip of the release; it must be an https download.
    public static ReleaseAsset? SelectAsset(IEnumerable<ReleaseAsset> assets) =>
        assets.FirstOrDefault(a => AssetName.IsMatch(a.Name) &&
                                   Uri.TryCreate(a.DownloadUrl, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps);

    // "sha256:<64 hex>" (GitHub's asset digest) -> lower-case hex, or null for anything else.
    public static string? Sha256FromDigest(string? digest)
    {
        if (digest == null) return null;
        var m = Regex.Match(digest.Trim(), "^sha256:([0-9a-fA-F]{64})$", RegexOptions.CultureInvariant);
        return m.Success ? m.Groups[1].Value.ToLowerInvariant() : null;
    }

    public static bool HashMatches(string expectedHex, byte[] actual) =>
        string.Equals(expectedHex, Convert.ToHexString(actual), StringComparison.OrdinalIgnoreCase);

    // At most one automatic check per day. A "last check" in the future (clock changed) allows a check.
    public static bool ShouldAutoCheck(bool enabled, DateTime? lastUtc, DateTime nowUtc)
    {
        if (!enabled) return false;
        if (lastUtc is not { } last) return true;
        if (last > nowUtc + TimeSpan.FromHours(1)) return true;
        return nowUtc - last >= TimeSpan.FromDays(1);
    }

    // The folder in an extracted release that holds the exe: the folder itself or one sub-folder.
    public static string? FindAppRoot(string dir, string exeName = ExeName)
    {
        if (File.Exists(Path.Combine(dir, exeName))) return dir;
        foreach (var sub in Directory.GetDirectories(dir))
            if (File.Exists(Path.Combine(sub, exeName))) return sub;
        return null;
    }

    // PowerShell single-quoted string. PowerShell also treats the typographic quotes as quote marks.
    public static string PsQuote(string s)
    {
        var sb = new StringBuilder("'");
        foreach (var ch in s)
        {
            sb.Append(ch);
            if (ch is '\'' or '‘' or '’' or '‚' or '‛') sb.Append(ch);
        }
        return sb.Append('\'').ToString();
    }

    public static string EncodeCommand(string script) => Convert.ToBase64String(Encoding.Unicode.GetBytes(script));

    // The updater step, run by a hidden powershell.exe (-EncodedCommand, so no script file and no
    // execution policy prompt): wait until the app (appPid) has exited, back up the install folder to
    // "previous\", copy the new files over it except KeptNames, roll back from the backup if copying
    // fails, then start the app again. Everything is logged to translator-log.txt.
    public static string BuildUpdaterScript(int appPid, string source, string target, string exeName, string version,
        bool restart = true, int retries = 20)
    {
        var keep = string.Join(", ", KeptNames.Select(PsQuote));
        var sb = new StringBuilder();
        sb.AppendLine("$ErrorActionPreference = 'Stop'");
        sb.AppendLine($"$AppPid = {appPid}");
        sb.AppendLine($"$Source = {PsQuote(source)}");
        sb.AppendLine($"$Target = {PsQuote(target)}");
        sb.AppendLine($"$ExeName = {PsQuote(exeName)}");
        sb.AppendLine($"$Version = {PsQuote(version)}");
        sb.AppendLine($"$Restart = ${(restart ? "true" : "false")}");
        sb.AppendLine($"$Retries = {Math.Max(1, retries)}");
        sb.AppendLine($"$Keep = @({keep})");
        sb.Append("""
            $LogFile = Join-Path $Target 'translator-log.txt'
            $Backup = Join-Path $Target 'previous'
            function Write-Log([string]$m) {
              try { Add-Content -LiteralPath $LogFile -Value ((Get-Date -Format 'HH:mm:ss.fff') + ' updater: ' + $m) -Encoding UTF8 } catch { }
            }
            function Test-Kept([string]$name) {
              foreach ($k in $Keep) { if ($name -like $k) { return $true } }
              return $false
            }
            function Copy-WithRetry([string]$from, [string]$toDir) {
              for ($i = 1; $i -le $Retries; $i++) {
                try { Copy-Item -LiteralPath $from -Destination $toDir -Recurse -Force; return }
                catch { if ($i -ge $Retries) { throw } ; Start-Sleep -Milliseconds 500 }
              }
            }
            function Start-App([string]$arg) {
              if (-not $Restart) { return }
              try { Start-Process -FilePath (Join-Path $Target $ExeName) -WorkingDirectory $Target -ArgumentList $arg }
              catch { Write-Log ('could not restart the app: ' + $_.Exception.Message) }
            }
            if (Get-Process -Id $AppPid -ErrorAction SilentlyContinue) {
              Wait-Process -Id $AppPid -Timeout 60 -ErrorAction SilentlyContinue
              if (Get-Process -Id $AppPid -ErrorAction SilentlyContinue) { Write-Log 'the app did not exit within 60 s; update cancelled'; exit 3 }
            }
            Start-Sleep -Milliseconds 300
            try {
              if (Test-Path -LiteralPath $Backup) { Remove-Item -LiteralPath $Backup -Recurse -Force }
              New-Item -ItemType Directory -Path $Backup | Out-Null
              foreach ($item in Get-ChildItem -LiteralPath $Target -Force) {
                if (-not (Test-Kept $item.Name)) { Copy-WithRetry $item.FullName $Backup }
              }
              Write-Log ('backup of the current version written to ' + $Backup)
            } catch {
              Write-Log ('backup failed, nothing was changed: ' + $_.Exception.Message)
              Start-App '--update-failed'
              exit 2
            }
            try {
              foreach ($item in Get-ChildItem -LiteralPath $Source -Force) {
                if (-not (Test-Kept $item.Name)) { Copy-WithRetry $item.FullName $Target }
              }
              Write-Log ('updated to ' + $Version)
            } catch {
              Write-Log ('copying the new version failed, restoring the previous one: ' + $_.Exception.Message)
              $failed = 0
              foreach ($item in Get-ChildItem -LiteralPath $Backup -Force) {
                try { Copy-WithRetry $item.FullName $Target } catch { $failed++ ; Write-Log ('could not restore ' + $item.Name + ': ' + $_.Exception.Message) }
              }
              if ($failed -eq 0) { Write-Log 'previous version restored' } else { Write-Log ('restore incomplete; copy the files from ' + $Backup + ' back by hand') }
              Start-App '--update-failed'
              exit 1
            }
            try { Remove-Item -LiteralPath $Source -Recurse -Force } catch { }
            Start-App '--updated'
            exit 0

            """);
        return sb.ToString();
    }
}
