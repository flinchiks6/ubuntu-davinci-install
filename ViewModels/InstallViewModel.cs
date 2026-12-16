using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UbuntuDavinciInstaller.Infrastructure;
using UbuntuDavinciInstaller.Models;
using UbuntuDavinciInstaller.Services;

namespace UbuntuDavinciInstaller.ViewModels;

public partial class InstallViewModel : ObservableObject
{
    private readonly ArchiveService _archive = new();
    private readonly FastbootService _fastboot;
    private readonly InstallerService _installer;
    private CancellationTokenSource? _cts;

    public InstallViewModel(Func<string> fastbootPath)
    {
        _fastboot = new FastbootService(fastbootPath);
        _installer = new InstallerService(_archive, _fastboot);
        Steps = new ObservableCollection<StepItem>
        {
            new(1, "step_firmware"), new(2, "step_verify"), new(3, "step_device"),
            new(4, "step_review"), new(5, "step_install")
        };
        Operations = FlashPlan.Default.Select(o => $"fastboot flash {o.Partition}  ←  {o.Image}").ToList();
        UpdateSteps();
        Loc.Instance.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(DeviceText)); OnPropertyChanged(nameof(ResultText));
            OnPropertyChanged(nameof(ChecksSummary));
            OnPropertyChanged(nameof(DeviceCardTitle)); OnPropertyChanged(nameof(DeviceCardSub));
        };
    }

    public ObservableCollection<StepItem> Steps { get; }
    public IReadOnlyList<string> Operations { get; }
    public ObservableCollection<CheckItem> Checks { get; } = new();

    [ObservableProperty] private int _currentStep;
    [ObservableProperty] private string? _archivePath;
    [ObservableProperty] private string _archiveName = "";
    [ObservableProperty] private string _archiveSize = "";
    [ObservableProperty] private string _message = "";
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private double _busyProgress;
    [ObservableProperty] private bool _busyIndeterminate;
    [ObservableProperty] private VerificationResult? _verification;
    [ObservableProperty] private DeviceInfo? _device;
    [ObservableProperty] private string _deviceKey = "";      // localization key of device status line
    [ObservableProperty] private string _deviceDetail = "";
    [ObservableProperty] private bool _deviceOk;
    [ObservableProperty] private bool _warningAck;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string _stage = "";
    [ObservableProperty] private string _logText = "";
    [ObservableProperty] private bool _installRunning;
    [ObservableProperty] private bool _installFinished;
    [ObservableProperty] private bool _installSucceeded;
    [ObservableProperty] private string _resultKey = "";

    public string DeviceText => DeviceKey.Length == 0 ? "" : Loc.Instance[DeviceKey];
    public string ResultText => ResultKey.Length == 0 ? "" : Loc.Instance[ResultKey];
    public bool HasDeviceText => DeviceKey.Length > 0;
    public bool HasDeviceDetail => DeviceDetail.Length > 0;
    public bool HasMessage => Message.Length > 0;

    partial void OnDeviceKeyChanged(string value) { DeviceCardChanged(); OnPropertyChanged(nameof(DeviceText)); OnPropertyChanged(nameof(HasDeviceText)); }
    partial void OnDeviceDetailChanged(string value) => OnPropertyChanged(nameof(HasDeviceDetail));
    partial void OnResultKeyChanged(string value) => OnPropertyChanged(nameof(ResultText));
    partial void OnMessageChanged(string value) => OnPropertyChanged(nameof(HasMessage));

    public string DeviceCardTitle => Loc.Instance[DeviceOk ? "dev_connected" : "dev_notconnected"];
    public string DeviceCardSub => DeviceOk ? Loc.Instance["dev_summary"]
        : DeviceKey.Length == 0 ? Loc.Instance["dev_hint"] : DeviceText;
    public bool CanContinueFirmware => HasArchive && DeviceOk && !IsBusy && !InstallRunning;
    public string ArchiveMeta => $"{ArchiveSize} • {Loc.Instance["fw_ready"]}";

    private void DeviceCardChanged()
    {
        OnPropertyChanged(nameof(DeviceCardTitle)); OnPropertyChanged(nameof(DeviceCardSub));
        OnPropertyChanged(nameof(CanContinueFirmware));
    }

    public bool IsStep0 => CurrentStep == 0;
    public bool IsStep1 => CurrentStep == 1;
    public bool IsStep2 => CurrentStep == 2;
    public bool IsStep3 => CurrentStep == 3;
    public bool IsStep4 => CurrentStep == 4;
    public bool HasArchive => ArchivePath is not null;
    public bool NoArchive => ArchivePath is null;
    public bool CanVerifyNext => Verification?.CanInstall == true;
    public bool VerifyFailed => Verification is { CanInstall: false };
    public bool VerifyPassed => Verification?.CanInstall == true;
    public bool HasDeviceInfo => Device is not null;
    public bool ShowInstructions => !IsBusy && Device is null;
    public bool CanStart => WarningAck && DeviceOk && CanVerifyNext && !InstallRunning;
    public bool ChecksSummaryOk => Verification is not null;
    public string ChecksSummary => Loc.Instance.Format("rev_checks_ok", Verification?.Images.Count ?? 0);
    public string DeviceSummary => Device is null ? "" : $"{Device.Product} · {Device.Serial}";

    partial void OnCurrentStepChanged(int value)
    {
        OnPropertyChanged(nameof(IsStep0)); OnPropertyChanged(nameof(IsStep1)); OnPropertyChanged(nameof(IsStep2));
        OnPropertyChanged(nameof(IsStep3)); OnPropertyChanged(nameof(IsStep4));
        UpdateSteps();
    }

    partial void OnArchivePathChanged(string? value) { DeviceCardChanged(); OnPropertyChanged(nameof(ArchiveMeta)); OnPropertyChanged(nameof(HasArchive)); OnPropertyChanged(nameof(NoArchive)); }

    partial void OnVerificationChanged(VerificationResult? value)
    {
        OnPropertyChanged(nameof(CanVerifyNext)); OnPropertyChanged(nameof(VerifyFailed));
        OnPropertyChanged(nameof(VerifyPassed)); OnPropertyChanged(nameof(ChecksSummary));
        OnPropertyChanged(nameof(ChecksSummaryOk)); OnPropertyChanged(nameof(CanStart));
    }

    partial void OnDeviceChanged(DeviceInfo? value)
    {
        OnPropertyChanged(nameof(HasDeviceInfo)); OnPropertyChanged(nameof(ShowInstructions));
        OnPropertyChanged(nameof(DeviceSummary));
    }

    partial void OnIsBusyChanged(bool value) { OnPropertyChanged(nameof(ShowInstructions)); DeviceCardChanged(); }
    partial void OnWarningAckChanged(bool value) => OnPropertyChanged(nameof(CanStart));
    partial void OnDeviceOkChanged(bool value) { OnPropertyChanged(nameof(CanStart)); DeviceCardChanged(); }
    partial void OnInstallRunningChanged(bool value) { OnPropertyChanged(nameof(CanStart)); DeviceCardChanged(); }

    private void UpdateSteps()
    {
        foreach (var s in Steps)
        {
            s.IsCurrent = s.Number - 1 == CurrentStep;
            s.IsDone = s.Number - 1 < CurrentStep;
        }
    }

    public bool SetArchive(string path)
    {
        if (IsBusy || InstallRunning) return false;
        if (!path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
        {
            Message = Loc.Instance["fw_notzip"];
            return false;
        }
        Message = "";
        ArchivePath = path;
        ArchiveName = Path.GetFileName(path);
        ArchiveSize = FormatSize(new FileInfo(path).Length); OnPropertyChanged(nameof(ArchiveMeta));
        Verification = null; Checks.Clear(); ResetDevice();
        return true;
    }

    public static string FormatSize(long b)
    {
        string[] u = { "B", "KB", "MB", "GB", "TB" };
        double v = b; int i = 0;
        while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
        return $"{v:0.#} {u[i]}";
    }

    private void ResetDevice() { Device = null; DeviceKey = ""; DeviceDetail = ""; DeviceOk = false; WarningAck = false; }

    [RelayCommand]
    private void ClearArchive()
    {
        if (IsBusy || InstallRunning) return;
        ArchivePath = null; ArchiveName = ""; ArchiveSize = ""; Message = "";
        Verification = null; Checks.Clear(); ResetDevice(); CurrentStep = 0;
    }

    [RelayCommand]
    private async Task VerifyArchive()
    {
        if (ArchivePath is null || IsBusy) return;
        IsBusy = true; BusyProgress = 0; BusyIndeterminate = false; Message = "";
        try
        {
            var result = await _archive.VerifyAsync(ArchivePath,
                new Progress<double>(f => BusyProgress = f * 100), CancellationToken.None);
            Checks.Clear();
            foreach (var c in result.Checks) Checks.Add(c);
            Verification = result;
            CurrentStep = 1;
        }
        catch (Exception ex) { Message = ex.Message; }
        finally { IsBusy = false; }
    }

    [RelayCommand] private void Back() { if (!IsBusy && !InstallRunning && CurrentStep > 0) CurrentStep--; }

    [RelayCommand]
    private void Next()
    {
        if (IsBusy || InstallRunning) return;
        if (CurrentStep == 1 && CanVerifyNext) CurrentStep = 2;
        else if (CurrentStep == 2 && DeviceOk) { WarningAck = false; CurrentStep = 3; }
    }

    [RelayCommand]
    private async Task DetectDevice()
    {
        if (IsBusy) return;
        IsBusy = true; BusyIndeterminate = true; ResetDevice();
        try
        {
            var d = await _fastboot.DetectAsync(CancellationToken.None);
            DeviceDetail = d.Detail;
            switch (d.Status)
            {
                case DetectStatus.FastbootMissing: DeviceKey = "dev_fb_missing"; break;
                case DetectStatus.NoDevice: DeviceKey = "dev_none"; break;
                case DetectStatus.Multiple: DeviceKey = "dev_multiple"; break;
                case DetectStatus.Error: DeviceKey = "dev_error"; break;
                case DetectStatus.Found:
                    Device = d.Device;
                    DeviceKey = !d.Device!.IsSupported ? "dev_unsupported"
                              : d.Device.Unlocked == false ? "dev_islocked" : "dev_ok";
                    DeviceOk = d.Device.CanFlash;
                    break;
            }
        }
        catch (Exception ex) { DeviceKey = "dev_error"; DeviceDetail = ex.Message; }
        finally { IsBusy = false; BusyIndeterminate = false; }
    }

    private void Log(string line) => Dispatcher.UIThread.Post(() =>
    {
        var text = LogText + $"[{DateTime.Now:HH:mm:ss}] {line}\n";
        LogText = text.Length > 200_000 ? text[^150_000..] : text;
    });

    [RelayCommand]
    private async Task StartInstall()
    {
        if (!CanStart || Device is null || Verification is null || ArchivePath is null) return;
        _cts = new CancellationTokenSource();
        InstallRunning = true; InstallFinished = false; InstallSucceeded = false;
        Progress = 0; LogText = ""; Stage = ""; ResultKey = "";
        CurrentStep = 4;
        var work = Path.Combine(Path.GetTempPath(), "ubuntu-davinci-" + Guid.NewGuid().ToString("N"));
        try
        {
            await _installer.RunAsync(ArchivePath, Verification, work, FlashPlan.Default, Device,
                new Progress<InstallProgress>(p => { Progress = p.Fraction * 100; Stage = p.Stage; }),
                Log, _cts.Token);
            Progress = 100; InstallSucceeded = true; ResultKey = "ins_done";
        }
        catch (OperationCanceledException) { Log("Cancelled."); ResultKey = "ins_cancelled"; }
        catch (Exception ex) { Log("ERROR: " + ex.Message); ResultKey = "ins_failed"; }
        finally
        {
            try { if (Directory.Exists(work)) Directory.Delete(work, true); } catch { }
            InstallRunning = false; InstallFinished = true;
            _cts?.Dispose(); _cts = null;
        }
    }

    [RelayCommand] private void CancelInstall() => _cts?.Cancel();

    [RelayCommand]
    private async Task Reboot()
    {
        if (Device is null) return;
        Log($"> fastboot -s {Device.Serial} reboot");
        try
        {
            var (code, _) = await _fastboot.RunAsync(new[] { "-s", Device.Serial, "reboot" }, Log, CancellationToken.None);
            if (code != 0) Log($"reboot failed (exit code {code})");
        }
        catch (Exception ex) { Log("ERROR: " + ex.Message); }
    }

    [RelayCommand]
    private void StartOver() { if (!InstallRunning) { ClearArchive(); LogText = ""; InstallFinished = false; } }
}
