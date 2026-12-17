using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using UbuntuDavinciInstaller.Infrastructure;

namespace UbuntuDavinciInstaller.Services;

public sealed record UpdateCheckResult(string Message, bool IsAvailable);\npublic sealed record UpdateApplyResult(string Message, bool Restarting);

public static class UpdateService
{
    private const string UserAgent = "UbuntuDavinciInstaller";
    private const string WindowsAsset = "UbuntuDavinciInstaller-win-x64.zip";
    private const string LinuxAsset = "UbuntuDavinciInstaller-linux-x64.zip";

    private sealed record ReleaseInfo(Version Version, string Tag, string DownloadUrl, string? Sha256);

    public static async Task<UpdateCheckResult> CheckAsync(CancellationToken ct)
    {
        try
        {
            var release = await GetLatestReleaseAsync(ct);
            if (release is null) return new(Loc.Instance["upd_asset_missing"], false);

            if (release.Version > Version.Parse(AppInfo.Version))
                return new(Loc.Instance.Format("upd_new", release.Tag), true);

            return new(Loc.Instance["upd_latest"], false);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return new(Loc.Instance["upd_failed"], false);
        }
    }

    public static async Task<string> DownloadAndApplyAsync(CancellationToken ct)
    {
        string? stageDirectory = null;
        string? archivePath = null;
        try
        {
            var release = await GetLatestReleaseAsync(ct)
                ?? throw new InvalidOperationException(Loc.Instance["upd_asset_missing"]);

            if (release.Version <= Version.Parse(AppInfo.Version))
                return Loc.Instance["upd_latest"];

            var processPath = Environment.ProcessPath
                ?? throw new InvalidOperationException(Loc.Instance["upd_process_path"]);
            var executableName = Path.GetFileName(processPath);
            var appDirectory = Path.GetDirectoryName(Path.GetFullPath(processPath))
                ?? throw new InvalidOperationException(Loc.Instance["upd_process_path"]);
            var parentDirectory = Directory.GetParent(appDirectory)?.FullName
                ?? throw new InvalidOperationException(Loc.Instance["upd_folder_error"]);

            var downloadDirectory = Path.Combine(Path.GetTempPath(), "UbuntuDavinciInstaller-update-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(downloadDirectory);
            archivePath = Path.Combine(downloadDirectory, "update.zip");
            var extractedDirectory = Path.Combine(downloadDirectory, "extracted");
            Directory.CreateDirectory(extractedDirectory);

            using (var http = CreateHttpClient())
            using (var response = await http.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                response.EnsureSuccessStatusCode();
                await using var input = await response.Content.ReadAsStreamAsync(ct);
                await using var output = File.Create(archivePath);
                await input.CopyToAsync(output, ct);
            }

            if (!string.IsNullOrWhiteSpace(release.Sha256))
            {
                await using var file = File.OpenRead(archivePath);
                var actual = Convert.ToHexString(await SHA256.HashDataAsync(file, ct)).ToLowerInvariant();
                var expected = release.Sha256.Trim();
                if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(Loc.Instance["upd_hash_failed"]);
            }

            ZipFile.ExtractToDirectory(archivePath, extractedDirectory);

            var expectedExecutable = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? "UbuntuDavinciInstaller.exe"
                : "UbuntuDavinciInstaller";
            if (!File.Exists(Path.Combine(extractedDirectory, expectedExecutable)))
                throw new InvalidDataException(Loc.Instance["upd_archive_invalid"]);

            if (!string.Equals(Path.GetFileName(appDirectory), "UbuntuDavinciInstaller", StringComparison.OrdinalIgnoreCase)
                && string.IsNullOrWhiteSpace(executableName))
                throw new InvalidOperationException(Loc.Instance["upd_folder_error"]);

            stageDirectory = Path.Combine(parentDirectory, ".UbuntuDavinciInstaller-stage-" + Guid.NewGuid().ToString("N"));
            CopyDirectory(extractedDirectory, stageDirectory);

            var helperPath = Path.Combine(downloadDirectory,
                RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "apply-update.ps1" : "apply-update.sh");
            var processId = Environment.ProcessId;
            var backupDirectory = appDirectory + ".backup-" + Guid.NewGuid().ToString("N");

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                var script = BuildPowerShellScript(processId, appDirectory, stageDirectory, backupDirectory, expectedExecutable);
                await File.WriteAllTextAsync(helperPath, script, ct);
                var start = new ProcessStartInfo("powershell.exe")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                start.ArgumentList.Add("-NoProfile");
                start.ArgumentList.Add("-ExecutionPolicy");
                start.ArgumentList.Add("Bypass");
                start.ArgumentList.Add("-File");
                start.ArgumentList.Add(helperPath);
                Process.Start(start) ?? throw new InvalidOperationException(Loc.Instance["upd_helper_failed"]);
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                var script = BuildShellScript(processId, appDirectory, stageDirectory, backupDirectory, expectedExecutable);
                await File.WriteAllTextAsync(helperPath, script, ct);
                var start = new ProcessStartInfo("sh") { UseShellExecute = false, CreateNoWindow = true };
                start.ArgumentList.Add(helperPath);
                Process.Start(start) ?? throw new InvalidOperationException(Loc.Instance["upd_helper_failed"]);
            }
            else
            {
                throw new PlatformNotSupportedException(Loc.Instance["upd_platform_unsupported"]);
            }

            return new UpdateApplyResult(Loc.Instance.Format("upd_preparing", release.Tag), true);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            if (stageDirectory is not null)
            {
                try { if (Directory.Exists(stageDirectory)) Directory.Delete(stageDirectory, true); } catch { }
            }
            return new UpdateApplyResult(Loc.Instance.Format("upd_install_failed", ex.Message), false);
        }
        finally
        {
            if (archivePath is not null)
            {
                try
                {
                    var dir = Path.GetDirectoryName(archivePath);
                    if (dir is not null && Directory.Exists(dir)) Directory.Delete(dir, true);
                }
                catch { }
            }
        }
    }

    private static async Task<ReleaseInfo?> GetLatestReleaseAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(AppInfo.Repository))
            throw new InvalidOperationException(Loc.Instance["upd_unconfigured"]);

        using var http = CreateHttpClient();
        var json = await http.GetStringAsync(
            $"https://api.github.com/repos/{AppInfo.Repository}/releases/latest", ct);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var tag = root.GetProperty("tag_name").GetString() ?? "";
        var versionText = tag.TrimStart('v', 'V');
        if (!Version.TryParse(versionText, out var version))
            throw new InvalidDataException(Loc.Instance["upd_version_invalid"]);

        var assetName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? WindowsAsset
            : RuntimeInformation.IsOSPlatform(OSPlatform.Linux) ? LinuxAsset : null;
        if (assetName is null) throw new PlatformNotSupportedException(Loc.Instance["upd_platform_unsupported"]);

        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (!string.Equals(asset.GetProperty("name").GetString(), assetName, StringComparison.Ordinal))
                continue;
            var url = asset.GetProperty("browser_download_url").GetString();
            if (string.IsNullOrWhiteSpace(url)) break;
            var digest = asset.TryGetProperty("digest", out var digestElement) ? digestElement.GetString() : null;
            if (digest?.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) == true)
                digest = digest["sha256:".Length..];
            else
                digest = null;
            return new ReleaseInfo(version, tag, url, digest);
        }

        return null;
    }

    private static HttpClient CreateHttpClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return http;
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, directory)));
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, true);
        }
    }

    private static string Ps(string value) => "'" + value.Replace("'", "''") + "'";

    private static string BuildPowerShellScript(int pid, string target, string stage, string backup, string executable) =>
        "$ErrorActionPreference = 'Stop'\n" +
        $"$processId = {pid}\n" +
        "while (Get-Process -Id $processId -ErrorAction SilentlyContinue) { Start-Sleep -Milliseconds 400 }\n" +
        $"$target = {Ps(target)}\n$stage = {Ps(stage)}\n$backup = {Ps(backup)}\n" +
        "try {\n" +
        "  Move-Item -LiteralPath $target -Destination $backup\n" +
        "  Move-Item -LiteralPath $stage -Destination $target\n" +
        $"  Start-Process -FilePath (Join-Path $target {Ps(executable)})\n" +
        "  Start-Sleep -Seconds 2\n  Remove-Item -LiteralPath $backup -Recurse -Force\n" +
        "} catch {\n" +
        "  if (-not (Test-Path -LiteralPath $target) -and (Test-Path -LiteralPath $backup)) { Move-Item -LiteralPath $backup -Destination $target }\n" +
        "  exit 1\n}\n";

    private static string Sh(string value) => "'" + value.Replace("'", "'\\''") + "'";

    private static string BuildShellScript(int pid, string target, string stage, string backup, string executable) =>
        "#!/bin/sh\n" +
        $"while kill -0 {pid} 2>/dev/null; do sleep 0.4; done\n" +
        $"target={Sh(target)}\nstage={Sh(stage)}\nbackup={Sh(backup)}\n" +
        "if ! mv \"$target\" \"$backup\"; then exit 1; fi\n" +
        "if ! mv \"$stage\" \"$target\"; then mv \"$backup\" \"$target\"; exit 1; fi\n" +
        $"chmod +x \"$target/{executable}\" \"$target/platform-tools/fastboot\" 2>/dev/null || true\n" +
        $"nohup \"$target/{executable}\" >/dev/null 2>&1 &\n" +
        "sleep 2\nrm -rf \"$backup\"\n";
}
