using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using UbuntuDavinciInstaller.Models;

namespace UbuntuDavinciInstaller.Services;

public sealed class ArchiveService
{
    public static readonly string[] RequiredImages = { "uboot.img", "esp.img", "rootfs.img" };
    private const string SumsName = "SHA256SUMS";
    private const string ScriptName = "scripts/flash/flash.py";

    private static string Norm(string n) => n.Replace('\\', '/');

    private static bool IsSafe(string name)
    {
        var n = Norm(name);
        if (n.StartsWith('/') || n.Contains(':')) return false;
        return !n.Split('/').Any(s => s == "..");
    }

    private static ZipArchiveEntry? Find(ZipArchive zip, string file) =>
        zip.Entries
           .Where(e => e.Name.Length > 0)
           .Where(e => { var f = Norm(e.FullName); return !f.StartsWith("__MACOSX/") && (f == file || f.EndsWith("/" + file)); })
           .OrderBy(e => e.FullName.Length)
           .FirstOrDefault();

    public Task<VerificationResult> VerifyAsync(string path, IProgress<double>? progress, CancellationToken ct) =>
        Task.Run(() => Verify(path, progress, ct), ct);

    private static VerificationResult Verify(string path, IProgress<double>? progress, CancellationToken ct)
    {
        var res = new VerificationResult();
        ZipArchive zip;
        try { zip = ZipFile.OpenRead(path); }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            res.Checks.Add(new CheckItem("ver_zip", CheckState.Failed, ex.Message));
            return res;
        }

        using (zip)
        {
            res.Checks.Add(new CheckItem("ver_zip", CheckState.Ok, $"{zip.Entries.Count}"));

            var unsafeNames = zip.Entries.Where(e => !IsSafe(e.FullName)).Select(e => e.FullName).Take(3).ToList();
            res.Checks.Add(unsafeNames.Count == 0
                ? new CheckItem("ver_paths", CheckState.Ok)
                : new CheckItem("ver_paths", CheckState.Failed, string.Join(", ", unsafeNames)));

            // Required images
            var found = new Dictionary<string, ZipArchiveEntry>();
            foreach (var name in RequiredImages)
            {
                var e = Find(zip, name);
                if (e is null) res.Checks.Add(new CheckItem("ver_found", CheckState.Failed, "missing", name));
                else { found[name] = e; res.Checks.Add(new CheckItem("ver_found", CheckState.Ok, e.FullName, name)); }
            }

            // SHA256SUMS
            Dictionary<string, string>? sums = null;
            var sumsEntry = Find(zip, SumsName);
            if (sumsEntry is null) res.Checks.Add(new CheckItem("ver_sums", CheckState.Failed, "missing"));
            else
            {
                using var sr = new StreamReader(sumsEntry.Open(), Encoding.UTF8);
                sums = ParseSums(sr.ReadToEnd());
                res.Checks.Add(new CheckItem("ver_sums", CheckState.Ok, $"{sums.Count}"));
            }

            // Optional script: never executed
            var script = Find(zip, ScriptName);
            res.Checks.Add(new CheckItem("ver_script", CheckState.Ok,
                script is null ? "not present" : "present — will NOT be executed"));

            // One pass: read everything (detects corrupt data) and hash the images
            long total = Math.Max(1, zip.Entries.Sum(e => e.Length)), done = 0;
            var hashes = new Dictionary<string, string>();
            string? integrityError = null;
            var buf = new byte[1 << 20];
            foreach (var entry in zip.Entries)
            {
                if (entry.Name.Length == 0) continue;
                ct.ThrowIfCancellationRequested();
                var imgName = found.FirstOrDefault(kv => ReferenceEquals(kv.Value, entry)).Key;
                using var hasher = imgName is null ? null : IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                try
                {
                    using var s = entry.Open();
                    int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0)
                    {
                        hasher?.AppendData(buf, 0, n);
                        done += n;
                        progress?.Report((double)done / total);
                        ct.ThrowIfCancellationRequested();
                    }
                }
                catch (Exception ex) when (ex is InvalidDataException or IOException)
                {
                    integrityError = $"{entry.FullName}: {ex.Message}";
                    break;
                }
                if (imgName is not null && hasher is not null)
                    hashes[imgName] = Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant();
            }
            res.Checks.Add(integrityError is null
                ? new CheckItem("ver_integrity", CheckState.Ok)
                : new CheckItem("ver_integrity", CheckState.Failed, integrityError));

            foreach (var name in RequiredImages)
            {
                if (!found.TryGetValue(name, out var e) || !hashes.TryGetValue(name, out var actual)) continue;
                if (sums is null || !sums.TryGetValue(name, out var expected))
                {
                    res.Checks.Add(new CheckItem("ver_sha", CheckState.Failed, "not listed in SHA256SUMS", name));
                    continue;
                }
                if (string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                {
                    res.Checks.Add(new CheckItem("ver_sha", CheckState.Ok, actual, name));
                    res.Images.Add(new ImageInfo(name, e.FullName, e.Length, actual));
                }
                else
                    res.Checks.Add(new CheckItem("ver_sha", CheckState.Failed, $"expected {expected}\nactual   {actual}", name));
            }
        }
        return res;
    }

    private static Dictionary<string, string> ParseSums(string text)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var i = line.IndexOfAny(new[] { ' ', '\t' });
            if (i != 64) continue; // SHA-256 hex is 64 chars
            var hash = line[..64];
            var name = line[64..].Trim().TrimStart('*');
            d[Path.GetFileName(Norm(name))] = hash.ToLowerInvariant();
        }
        return d;
    }

    /// <summary>Extracts only the verified images to fixed file names (never archive paths) and re-verifies SHA256.</summary>
    public Task ExtractImagesAsync(string zipPath, VerificationResult v, string destDir,
        IProgress<double>? progress, CancellationToken ct) => Task.Run(() =>
    {
        Directory.CreateDirectory(destDir);
        var root = Path.GetFullPath(destDir);
        using var zip = ZipFile.OpenRead(zipPath);
        long total = Math.Max(1, v.Images.Sum(i => i.Length)), done = 0;
        var buf = new byte[1 << 20];
        foreach (var img in v.Images)
        {
            if (!RequiredImages.Contains(img.Name)) throw new InstallException($"Unexpected image {img.Name}");
            var target = Path.GetFullPath(Path.Combine(root, img.Name));
            if (!target.StartsWith(root, StringComparison.Ordinal)) throw new InstallException("Unsafe target path");
            var entry = zip.GetEntry(img.EntryName) ?? throw new InstallException($"{img.EntryName} vanished from archive");
            using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using (var src = entry.Open())
            using (var dst = File.Create(target))
            {
                int n;
                while ((n = src.Read(buf, 0, buf.Length)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    dst.Write(buf, 0, n);
                    hasher.AppendData(buf, 0, n);
                    done += n;
                    progress?.Report((double)done / total);
                }
            }
            var actual = Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant();
            if (!string.Equals(actual, img.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InstallException($"{img.Name}: SHA256 changed during extraction (archive modified?)");
        }
    }, ct);
}
