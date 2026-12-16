using UbuntuDavinciInstaller.Infrastructure;
using UbuntuDavinciInstaller.Models;

namespace UbuntuDavinciInstaller.Services;

public sealed class FastbootService
{
    private readonly Func<string> _customPath;
    public FastbootService(Func<string> customPath) => _customPath = customPath;

    public string? Locate()
    {
        var exe = OperatingSystem.IsWindows() ? "fastboot.exe" : "fastboot";
        var custom = _customPath();
        if (!string.IsNullOrWhiteSpace(custom))
        {
            if (File.Exists(custom)) return custom;
            var inDir = Path.Combine(custom, exe);
            if (File.Exists(inDir)) return inDir;
        }
        var bundled = Path.Combine(AppContext.BaseDirectory, "platform-tools", exe);
        if (File.Exists(bundled)) return bundled;
        var sep = OperatingSystem.IsWindows() ? ';' : ':';
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(sep, StringSplitOptions.RemoveEmptyEntries))
        {
            try { var p = Path.Combine(dir.Trim('"'), exe); if (File.Exists(p)) return p; } catch { }
        }
        return null;
    }

    public async Task<(int ExitCode, List<string> Lines)> RunAsync(
        IEnumerable<string> args, Action<string>? onLine, CancellationToken ct)
    {
        var fb = Locate() ?? throw new InstallException("fastboot not found");
        return await ProcessRunner.RunAsync(fb, args, onLine, ct);
    }

    public async Task<DeviceDetection> DetectAsync(CancellationToken ct)
    {
        if (Locate() is null) return new(DetectStatus.FastbootMissing, null);

        var (code, lines) = await RunAsync(new[] { "devices" }, null, ct);
        if (code != 0) return new(DetectStatus.Error, null, string.Join("\n", lines));

        var serials = lines
            .Select(l => l.Split('\t', ' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(p => p.Length >= 2 && p[1] == "fastboot")
            .Select(p => p[0]).ToList();
        if (serials.Count == 0) return new(DetectStatus.NoDevice, null);
        if (serials.Count > 1) return new(DetectStatus.Multiple, null);

        var serial = serials[0];
        var product = await GetVarAsync(serial, "product", ct);
        if (product is null) return new(DetectStatus.Error, null, "getvar product failed");

        bool? unlocked = null;
        var u = await GetVarAsync(serial, "unlocked", ct);
        if (u is not null) unlocked = u.Equals("yes", StringComparison.OrdinalIgnoreCase) ? true
                                    : u.Equals("no", StringComparison.OrdinalIgnoreCase) ? false : null;

        return new(DetectStatus.Found, new DeviceInfo(serial, product, unlocked));
    }

    private async Task<string?> GetVarAsync(string serial, string name, CancellationToken ct)
    {
        var (code, lines) = await RunAsync(new[] { "-s", serial, "getvar", name }, null, ct);
        // fastboot prints "name: value" (usually on stderr); exit code can be 0 even for unknown vars
        var prefix = name + ":";
        var line = lines.FirstOrDefault(l => l.TrimStart().StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        if (line is null) return null;
        var value = line[(line.IndexOf(':') + 1)..].Trim();
        return value.Length == 0 ? null : value;
    }
}
