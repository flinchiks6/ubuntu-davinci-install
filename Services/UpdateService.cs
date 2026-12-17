using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using UbuntuDavinciInstaller.Infrastructure;

namespace UbuntuDavinciInstaller.Services;

public sealed record UpdateCheckResult(string Message, bool IsAvailable);
public sealed record UpdateApplyResult(string Message, bool Restarting);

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

    public static async Task<UpdateApplyResult> DownloadAndApplyAsync(CancellationToken ct)
    {
        string? stageDirectory = null;
        string? archivePath = null;
        var helperStarted = false;

        try
        {
            var release = await GetLatestReleaseAsync(ct)
                ?? throw new InvalidOperationException(Loc.Instance["upd_asset_missing"]);
            if (release.Version <= Version.Parse(AppInfo.Version))
                return new UpdateApplyResult(Loc.Instance["upd_latest"], false);

            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows) &&
                !RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                throw new PlatformNotSupportedException(Loc.Instance["upd_platform_unsupported"]);

            var processPath = Environment.ProcessPath
                ?? throw new InvalidOperationException(Loc.Instance["upd_process_path"]);
            var appDirectory = Path.GetDirectoryName(Path.GetFullPath(processPath))
                ?? throw new InvalidOperationException(Loc.Instance["upd_process_path"]);
            var parentDirectory = Directory.GetParent(appDirectory)?.FullName
                ?? throw new InvalidOperationException(Loc.Instance["upd_folder_error"]);

            var downloadDirectory = Path.Combine(Path.GetTempPath(),
                "UbuntuDavinciInstaller-update-" + Guid.NewGuid().ToString("N"));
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
                if (!actual.Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException(Loc.Instance["upd_hash_failed"]);
            }

            ZipFile.ExtractToDirectory(archivePath, extractedDirectory);
            var expectedExecutable = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
                ? "UbuntuDavinciInstaller.exe"
                : "UbuntuDavinciInstaller";
            if (!File.Exists(Path.Combine(extractedDirectory, expectedExecutable)))
                throw new InvalidDataException(Loc.Instance["upd_archive_invalid"]);

            stageDirectory = Path.Combine(parentDirectory,
                ".UbuntuDavinciInstaller-stage-" + Guid.NewGuid().ToString("N"));
            CopyDirectory(extractedDirectory, stageDirectory);

            var helperPath = Path.Combine(downloadDirectory,
                RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "apply-update.ps1" : "apply-update.sh");
            var backupDirectory = appDirectory + ".backup-" + Guid.NewGuid().ToString("N");
            var pid = Environment.ProcessId;

            ProcessStartInfo start;
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                await File.WriteAllTextAsync(helperPath,
                    BuildPowerShellScript(pid, appDirectory, stageDirectory, backupDirectory, expectedExecutable), ct);
                start = new ProcessStartInfo("powershell.exe")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetTempPath()
                };
                start.ArgumentList.Add("-NoProfile");
                start.ArgumentList.Add("-ExecutionPolicy");
                start.ArgumentList.Add("Bypass");
                start.ArgumentList.Add("-File");
                start.ArgumentList.Add(helperPath);
            }
            else
            {
                await File.WriteAllTextAsync(helperPath,
                    BuildShellScript(pid, appDirectory, stageDirectory, backupDirectory, expectedExecutable), ct);
                start = new ProcessStartInfo("sh")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetTempPath()
                };
                start.ArgumentList.Add(helperPath);
            }

            var helperProcess = Process.Start(start);\n            if (helperProcess is null) throw new InvalidOperationException(Loc.Instance["upd_helper_failed"]);
            helperStarted = true;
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
            if (!helperStarted && archivePath is not null)
            {
                try
                {
                    var directory = Path.GetDirectoryName(archivePath);
                    if (directory is not null && Directory.Exists(directory))
                        Directory.Delete(directory, true);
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
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var version))
            throw new InvalidDataException(Loc.Instance["upd_version_invalid"]);

        var assetName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? WindowsAsset
            : RuntimeInformation.IsOSPlatform(OSPlatform.Linux) ? LinuxAsset : null;
        if (assetName is null)
            throw new PlatformNotSupportedException(Loc.Instance["upd_platform_unsupported"]);

        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (!string.Equals(asset.GetProperty("name").GetString(), assetName, StringComparison.Ordinal))
                continue;
            var url = asset.GetProperty("browser_download_url").GetString();
            if (string.IsNullOrWhiteSpace(url)) return null;

            var digest = asset.TryGetProperty("digest", out var digestElement)
                ? digestElement.GetString()
                : null;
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
    private static string Sh(string value) => "'" + value.Replace("'", "'\\''") + "'";

    private static string BuildPowerShellScript(int pid, string target, string stage, string backup, string executable) =>
        string.Join(Environment.NewLine, new[]
        {
            "$ErrorActionPreference = 'Stop'",
            $"$processId = {pid}",
            "while (Get-Process -Id $processId -ErrorAction SilentlyContinue) { Start-Sleep -Milliseconds 400 }",
            $"$target = {Ps(target)}",
            $"$stage = {Ps(stage)}",
            $"$backup = {Ps(backup)}",
            "try {",
            "  Move-Item -LiteralPath $target -Destination $backup",
            "  Move-Item -LiteralPath $stage -Destination $target",
            $"  Start-Process -FilePath (Join-Path $target {Ps(executable)})",
            "  Start-Sleep -Seconds 2",
            "  Remove-Item -LiteralPath $backup -Recurse -Force",
            "} catch {",
            "  if (Test-Path -LiteralPath $backup) {",
            "    if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Recurse -Force }",
            "    Move-Item -LiteralPath $backup -Destination $target",
            "  }",
            "  exit 1",
            "}"
        });

    private static string BuildShellScript(int pid, string target, string stage, string backup, string executable) =>
        string.Join("\n", new[]
        {
            "#!/bin/sh",
            $"while kill -0 {pid} 2>/dev/null; do sleep 0.4; done",
            $"target={Sh(target)}",
            $"stage={Sh(stage)}",
            $"backup={Sh(backup)}",
            "if ! mv \"$target\" \"$backup\"; then exit 1; fi",
            "if ! mv \"$stage\" \"$target\"; then mv \"$backup\" \"$target\"; exit 1; fi",
            "chmod +x \"$target/" + executable + "\" 2>/dev/null || true",
            "find \"$target/platform-tools\" -maxdepth 1 -type f -exec chmod +x {} \\; 2>/dev/null || true",
            "nohup \"$target/" + executable + "\" >/dev/null 2>&1 &",
            "sleep 2",
            "rm -rf \"$backup\"",
            "rm -rf \"$(dirname \"$0\")\""
        });
}
