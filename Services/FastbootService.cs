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

        // Prefer the copy shipped beside the application, then fall back to PATH.
        var bundled = Path.Combine(AppContext.BaseDirectory, "platform-tools", exe);
        if (File.Exists(bundled)) return bundled;

        var sep = OperatingSystem.IsWindows() ? ';' : ':';
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(sep, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var p = Path.Combine(dir.Trim().Trim('"'), exe);
                if (File.Exists(p)) return p;
            }
            catch { }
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

        // fastboot devices normally prints: "<serial>\tfastboot".
        // Accept spaces as well as tabs because output formatting differs by platform/version.
        var serials = lines
            .Select(l => l.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .Where(p => p.Length >= 2 &&
                        (p[1].Equals("fastboot", StringComparison.OrdinalIgnoreCase) ||
                         p[1].Equals("fastbootd", StringComparison.OrdinalIgnoreCase)))
            .Select(p => p[0])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (serials.Count == 0) return new(DetectStatus.NoDevice, null);
        if (serials.Count > 1) return new(DetectStatus.Multiple, null);

        var serial = serials[0];
        var product = await GetVarAsync(serial, "product", ct);
        if (product is null)
        {
            var (_, productLines) = await RunAsync(new[] { "-s", serial, "getvar", "product" }, null, ct);
            var detail = productLines.Count == 0
                ? "fastboot did not return a readable product value."
                : "Could not parse fastboot getvar product output:\n" + string.Join("\n", productLines.TakeLast(12));
            return new(DetectStatus.Error, null, detail);
        }

        var unlockedValue = await GetVarAsync(serial, "unlocked", ct);
        bool? unlocked = unlockedValue?.ToLowerInvariant() switch
        {
            "yes" or "true" => true,
            "no" or "false" => false,
            _ => null
        };

        return new(DetectStatus.Found, new DeviceInfo(serial, product, unlocked));
    }

    private async Task<string?> GetVarAsync(string serial, string name, CancellationToken ct)
    {
        var (_, lines) = await RunAsync(new[] { "-s", serial, "getvar", name }, null, ct);

        // Recent Android Platform Tools prepend "(bootloader)" to getvar output,
        // which made the previous "starts with product:" parser reject valid output.
        // The text may arrive on stderr, but ProcessRunner captures both streams.
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            while (line.StartsWith('('))
            {
                var closing = line.IndexOf(')');
                if (closing < 0) break;
                line = line[(closing + 1)..].TrimStart();
            }

            var colon = line.IndexOf(':');
            if (colon <= 0) continue;

            var key = line[..colon].Trim();
            if (!key.Equals(name, StringComparison.OrdinalIgnoreCase)) continue;

            var value = line[(colon + 1)..].Trim();
            if (value.Length > 0) return value;
        }

        return null;
    }
}
