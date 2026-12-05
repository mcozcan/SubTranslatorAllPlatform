using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;

namespace GameSubtitleTranslator;

// Update check against GitHub Releases and the download / hand-over to the updater script.
// Nothing is installed unless the user presses "Update". All members are used on the UI thread
// (awaits continue there); heavy file work runs on the thread pool.
static class Updater
{
    public enum Phase { Idle, Checking, Available, Downloading, Installing, Error }

    public static Phase State { get; private set; } = Phase.Idle;
    public static ReleaseInfo? Available { get; private set; }
    public static int Progress { get; private set; }
    public static string Error { get; private set; } = "";
    // Raised (on the UI thread) whenever State, Available or Progress changes.
    public static event Action? Changed;

    public static Version Current => Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
    public static string CurrentText => UpdateLogic.Format(Current);

    static HttpClient NewClient(TimeSpan timeout)
    {
        var http = new HttpClient { Timeout = timeout };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("GameSubtitleTranslator", CurrentText));
        return http;
    }

    static void Set(Phase p)
    {
        State = p;
        Changed?.Invoke();
    }

    public enum CheckOutcome { UpToDate, UpdateAvailable, Failed }

    // Asks GitHub for the latest release. Short timeout; failures are only logged.
    public static async Task<CheckOutcome> CheckAsync()
    {
        if (State is Phase.Checking or Phase.Downloading or Phase.Installing)
            return Available != null ? CheckOutcome.UpdateAvailable : CheckOutcome.Failed;
        var before = State;
        Set(Phase.Checking);
        try
        {
            using var http = NewClient(TimeSpan.FromSeconds(8));
            using var req = new HttpRequestMessage(HttpMethod.Get, UpdateLogic.LatestReleaseApi);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            req.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
            using var res = await http.SendAsync(req);
            if (!res.IsSuccessStatusCode)
            {
                Log.Write($"update check: HTTP {(int)res.StatusCode}");
                Set(Available != null ? Phase.Available : Phase.Idle);
                return CheckOutcome.Failed;
            }
            var release = UpdateLogic.ParseRelease(await res.Content.ReadAsStringAsync());
            if (release == null)
            {
                Log.Write("update check: unexpected response");
                Set(Available != null ? Phase.Available : Phase.Idle);
                return CheckOutcome.Failed;
            }
            if (UpdateLogic.IsUpdate(release, Current))
            {
                Available = release;
                Log.Write($"update check: version {release.VersionText} is available (current {CurrentText})");
                Set(Phase.Available);
                return CheckOutcome.UpdateAvailable;
            }
            Available = null;
            Log.Write($"update check: up to date ({CurrentText}, latest {release.Tag})");
            Set(Phase.Idle);
            return CheckOutcome.UpToDate;
        }
        catch (Exception e)
        {
            Log.Write($"update check failed: {e.Message}");
            Set(before == Phase.Checking ? Phase.Idle : Available != null ? Phase.Available : Phase.Idle);
            return CheckOutcome.Failed;
        }
    }

    // Start-up check (a few seconds after launch), then every 6 hours. Silent on failure.
    // At start-up a newer version is installed by itself when AutoInstallUpdates is on (nothing is
    // playing yet); later checks only offer it, so the program never restarts in the middle of a video.
    public static async Task AutoCheckAsync(Settings settings)
    {
        if (!settings.CheckForUpdates) return;
        await Task.Delay(TimeSpan.FromSeconds(8));
        bool first = true;
        while (settings.CheckForUpdates)
        {
            settings.LastUpdateCheck = DateTime.UtcNow;
            settings.Save();
            if (await CheckAsync() == CheckOutcome.UpdateAvailable && Available is { } r)
            {
                if (first && settings.AutoInstallUpdates && CanWrite(InstallDir))
                {
                    Log.Write($"update: installing {r.VersionText} automatically");
                    await UpdateAsync(null);
                }
                else
                    Tray.Notify(L.S($"Version {r.VersionText} is available. Click here or open the window to update.",
                                    $"Sürüm {r.VersionText} yayınlandı. Güncellemek için buraya tıklayın ya da pencereyi açın."), Tray.NoticeKind.Update);
            }
            first = false;
            await Task.Delay(TimeSpan.FromHours(6));
        }
    }

    public static string InstallDir => AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    static bool CanWrite(string dir)
    {
        try
        {
            var probe = Path.Combine(dir, $".update-test-{Guid.NewGuid():N}.tmp");
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { }
            return true;
        }
        catch { return false; }
    }

    static string WorkDir => Path.Combine(Path.GetTempPath(), "GameSubtitleTranslator-update");

    // Downloads, verifies and unpacks the release, starts the hidden updater step and exits the app.
    // Returns normally (without exiting) when something went wrong; Error then has the reason.
    public static async Task UpdateAsync(IWin32Window? owner)
    {
        var release = Available;
        if (release == null || State is Phase.Downloading or Phase.Installing) return;
        var asset = UpdateLogic.SelectAsset(release.Assets);
        if (asset == null) { Fail(L.S("The release has no Windows download.", "Sürümde Windows indirmesi yok.")); return; }

        if (!CanWrite(InstallDir))
        {
            Log.Write($"update: install folder is not writable: {InstallDir}");
            Error = L.S("The program folder is read-only.", "Program klasörü salt okunur.");
            Set(Phase.Available);
            InfoDialog.Show(owner, L.S("Update", "Güncelleme"), L.S(
                $"The program cannot replace its own files because this folder is read-only:\n{InstallDir}\n\n" +
                "Download the new version from the release page and extract it to a folder you can write to " +
                "(for example Documents\\GameSubtitleTranslator), or move the program to such a folder and update again. " +
                "Copy settings.json along to keep your settings.\n\nThe release page opens when you close this message.",
                $"Bu klasör salt okunur olduğu için program kendi dosyalarını değiştiremiyor:\n{InstallDir}\n\n" +
                "Yeni sürümü sürüm sayfasından indirip yazma izniniz olan bir klasöre çıkarın (örneğin Belgeler\\GameSubtitleTranslator) " +
                "ya da programı böyle bir klasöre taşıyıp yeniden güncelleyin. Ayarlarınızı korumak için settings.json dosyasını da kopyalayın.\n\n" +
                "Bu mesajı kapattığınızda sürüm sayfası açılır."));
            Program.OpenUrl(release.HtmlUrl.Length > 0 ? release.HtmlUrl : MainWindow.RepoUrl + "/releases/latest");
            return;
        }

        Error = "";
        Progress = 0;
        Set(Phase.Downloading);
        try
        {
            var dir = Path.Combine(WorkDir, release.VersionText);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            var zip = Path.Combine(dir, Path.GetFileName(asset.Name));
            using (var http = NewClient(TimeSpan.FromMinutes(5)))
            using (var res = await http.GetAsync(asset.DownloadUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                res.EnsureSuccessStatusCode();
                long total = res.Content.Headers.ContentLength ?? asset.Size;
                await using var input = await res.Content.ReadAsStreamAsync();
                await using var output = new FileStream(zip, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);
                var buffer = new byte[81920];
                long done = 0;
                int read;
                while ((read = await input.ReadAsync(buffer)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read));
                    done += read;
                    int pct = total > 0 ? (int)Math.Min(100, done * 100 / total) : 0;
                    if (pct != Progress) { Progress = pct; Changed?.Invoke(); }
                }
            }
            Log.Write($"update: downloaded {asset.Name}");

            Set(Phase.Installing);
            var expected = UpdateLogic.Sha256FromDigest(asset.Digest);
            var root = await Task.Run(() =>
            {
                if (asset.Size > 0 && new FileInfo(zip).Length != asset.Size)
                    throw new InvalidDataException(L.S("The download is incomplete.", "İndirme eksik."));
                if (expected != null)
                {
                    using var fs = File.OpenRead(zip);
                    if (!UpdateLogic.HashMatches(expected, SHA256.HashData(fs)))
                        throw new InvalidDataException(L.S("The download does not match its SHA-256 checksum.", "İndirilen dosya SHA-256 özetiyle eşleşmiyor."));
                    Log.Write("update: SHA-256 verified");
                }
                else Log.Write("update: the release has no digest; SHA-256 not verified");
                var extract = Path.Combine(dir, "files");
                ZipFile.ExtractToDirectory(zip, extract);
                return UpdateLogic.FindAppRoot(extract)
                    ?? throw new InvalidDataException(L.S($"{UpdateLogic.ExeName} was not found in the download.", $"İndirilen dosyada {UpdateLogic.ExeName} bulunamadı."));
            });

            var script = UpdateLogic.BuildUpdaterScript(Environment.ProcessId, root, InstallDir, UpdateLogic.ExeName, release.VersionText);
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = dir,
            };
            foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand", UpdateLogic.EncodeCommand(script) })
                psi.ArgumentList.Add(a);
            using (Process.Start(psi) ?? throw new InvalidOperationException("powershell.exe did not start")) { }
            Log.Write($"update: installing {release.VersionText}; the app exits and restarts");
            Application.Exit();
        }
        catch (Exception e)
        {
            Log.Write($"update failed: {e}");
            Fail(e is InvalidDataException ? e.Message : L.S($"The update failed: {e.Message}", $"Güncelleme başarısız: {e.Message}"));
        }
    }

    // Screenshot rendering only: pretend that this release is available (nothing is downloaded).
    public static void SimulateAvailable(ReleaseInfo r)
    {
        Available = r;
        Set(Phase.Available);
    }

    static void Fail(string message)
    {
        Error = message;
        Set(Phase.Error);
    }
}
