using System.ComponentModel;
using System.Diagnostics;

namespace UbuntuDavinciInstaller.Infrastructure;

public static class ProcessRunner
{
    /// <summary>Runs a process with an argument list (no shell). Returns exit code and all output lines.</summary>
    public static async Task<(int ExitCode, List<string> Lines)> RunAsync(
        string file, IEnumerable<string> args, Action<string>? onLine, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(file)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var a in args) psi.ArgumentList.Add(a);

        var lines = new List<string>();
        var gate = new object();
        using var p = new Process { StartInfo = psi };
        DataReceivedEventHandler handler = (_, e) =>
        {
            if (e.Data is null) return;
            lock (gate) lines.Add(e.Data);
            onLine?.Invoke(e.Data);
        };
        p.OutputDataReceived += handler;
        p.ErrorDataReceived += handler;

        try { p.Start(); }
        catch (Win32Exception ex)
        {
            lines.Add(ex.Message);
            return (-1, lines);
        }
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();

        using var reg = ct.Register(() => { try { if (!p.HasExited) p.Kill(true); } catch { } });
        await p.WaitForExitAsync(ct);
        p.WaitForExit(); // flush async output
        return (p.ExitCode, lines);
    }
}
