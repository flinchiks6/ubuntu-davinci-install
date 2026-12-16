using System.Text.RegularExpressions;
using UbuntuDavinciInstaller.Infrastructure;
using UbuntuDavinciInstaller.Models;

namespace UbuntuDavinciInstaller.Services;

public static class FlashPlan
{
    // !!! VERIFY BEFORE RELEASE !!!
    // This is the image → partition mapping the app will flash. It MUST be checked against the
    // documentation of the Ubuntu Davinci firmware you ship. The values below are an assumption.
    // The installer only ever flashes exactly these operations; nothing is read from the ZIP.
    public static readonly IReadOnlyList<FlashOperation> Default = new[]
    {
        new FlashOperation("uboot.img",  "boot"),
        new FlashOperation("esp.img",    "esp"),
        new FlashOperation("rootfs.img", "userdata"),
    };
}

public sealed class InstallerService
{
    private static readonly Regex PartitionRx = new("^[a-z0-9_]{1,32}$", RegexOptions.Compiled);

    // Bootloader / radio / calibration partitions that this tool must never touch.
    private static readonly HashSet<string> Denied = new()
    {
        "persist", "modem", "xbl", "xbl_config", "abl", "aop", "tz", "hyp", "devcfg", "keymaster",
        "cmnlib", "cmnlib64", "dsp", "bluetooth", "imagefv", "qupfw", "uefisecapp", "splash", "fsg", "fsc"
    };

    private readonly ArchiveService _archive;
    private readonly FastbootService _fastboot;

    public InstallerService(ArchiveService archive, FastbootService fastboot)
    { _archive = archive; _fastboot = fastboot; }

    public async Task RunAsync(string zipPath, VerificationResult verification, string workDir,
        IReadOnlyList<FlashOperation> ops, DeviceInfo expected,
        IProgress<InstallProgress> progress, Action<string> log, CancellationToken ct)
    {
        if (!verification.CanInstall) throw new InstallException("Archive is not verified.");

        foreach (var op in ops)
        {
            if (!PartitionRx.IsMatch(op.Partition) || Denied.Contains(op.Partition))
                throw new InstallException($"Partition '{op.Partition}' is not allowed.");
            if (!ArchiveService.RequiredImages.Contains(op.Image))
                throw new InstallException($"Image '{op.Image}' is not allowed.");
        }

        progress.Report(new(0, Loc.Instance["ins_checking"]));
        log("Re-checking device…");
        var det = await _fastboot.DetectAsync(ct);
        if (det.Status != DetectStatus.Found || det.Device is null)
            throw new InstallException($"Device check failed: {det.Status} {det.Detail}");
        if (det.Device.Serial != expected.Serial || !det.Device.CanFlash)
            throw new InstallException("Connected device changed or is not a flashable davinci.");
        log($"Device OK: {det.Device.Product} ({det.Device.Serial})");

        int total = 1 + ops.Count;
        progress.Report(new(0, Loc.Instance["ins_extract"]));
        log("Extracting and verifying images…");
        await _archive.ExtractImagesAsync(zipPath, verification, workDir,
            new Progress<double>(f => progress.Report(new(f / total, Loc.Instance["ins_extract"]))), ct);
        log("Images extracted, SHA256 re-verified.");

        for (int i = 0; i < ops.Count; i++)
        {
            ct.ThrowIfCancellationRequested(); // cancellation only between steps
            var op = ops[i];
            var stage = Loc.Instance.Format("ins_flash", op.Image, op.Partition);
            progress.Report(new((1.0 + i) / total, stage));
            var file = Path.Combine(workDir, op.Image);
            log($"> fastboot -s {expected.Serial} flash {op.Partition} {op.Image}");

            // Never kill fastboot mid-flash: it could leave a partition half-written.
            var (code, _) = await _fastboot.RunAsync(
                new[] { "-s", expected.Serial, "flash", op.Partition, file }, log, CancellationToken.None);
            if (code != 0) throw new InstallException($"fastboot flash {op.Partition} failed (exit code {code}). Stopped.");
            progress.Report(new((2.0 + i) / total, stage));
        }
        log("All operations completed.");
    }
}
