using System.Diagnostics;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UbuntuDavinciInstaller.Infrastructure;
using UbuntuDavinciInstaller.Services;

namespace UbuntuDavinciInstaller.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly AppSettings _settings;

    public MainViewModel(AppSettings settings)
    {
        _settings = settings;
        _themeIndex = settings.Theme;
        _languageIndex = settings.Language == "ru" ? 1 : 0;
        _scaleIndex = Array.FindIndex(Scales, x => Math.Abs(x - settings.UiScale) < 0.01);
        if (_scaleIndex < 0) _scaleIndex = 1;
        _uiScale = Scales[_scaleIndex];
        _fastbootPath = settings.FastbootPath;
        Install = new InstallViewModel(() => FastbootPath);
        _ = Install.DetectDeviceCommand.ExecuteAsync(null);
        _ = CheckUpdatesCommand.ExecuteAsync(null);
    }

    public static readonly double[] Scales = { 0.9, 1.0, 1.1, 1.25, 1.5 };
    public InstallViewModel Install { get; }
    public string Version => AppInfo.Version;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsInstallPage), nameof(IsAboutPage), nameof(IsSettingsPage))]
    private int _page;

    public bool IsInstallPage => Page == 0;
    public bool IsAboutPage => Page == 1;
    public bool IsSettingsPage => Page == 2;

    [RelayCommand] private void Navigate(string page) => Page = int.Parse(page);

    [ObservableProperty] private int _themeIndex;
    [ObservableProperty] private int _languageIndex;
    [ObservableProperty] private double _uiScale;
    [ObservableProperty] private int _scaleIndex;
    [ObservableProperty] private bool _showRestartPrompt;
    [ObservableProperty] private string _fastbootPath;
    [ObservableProperty] private string _updateStatus = "";
    [ObservableProperty] private bool _updateAvailable;
    [ObservableProperty] private bool _isUpdating;

    partial void OnThemeIndexChanged(int value)
    {
        _settings.Theme = value;
        App.ApplyTheme(value);
        SettingsService.Save(_settings);
    }

    partial void OnLanguageIndexChanged(int value)
    {
        _settings.Language = value == 1 ? "ru" : "en";
        SettingsService.Save(_settings);
        ShowRestartPrompt = true;
    }

    partial void OnScaleIndexChanged(int value)
    {
        if (value < 0 || value >= Scales.Length) return;
        UiScale = Scales[value];
        _settings.UiScale = UiScale;
        SettingsService.Save(_settings);
    }

    [RelayCommand] private void RestartLater() => ShowRestartPrompt = false;

    [RelayCommand]
    private void RestartNow()
    {
        var exe = Environment.ProcessPath;
        if (exe is not null)
        {
            try { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true }); }
            catch { ShowRestartPrompt = false; return; }
        }
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
    }

    partial void OnFastbootPathChanged(string value)
    {
        _settings.FastbootPath = value;
        SettingsService.Save(_settings);
    }

    [RelayCommand]
    private async Task CheckUpdates()
    {
        UpdateStatus = "…";
        var result = await UpdateService.CheckAsync(CancellationToken.None);
        UpdateStatus = result.Message;
        UpdateAvailable = result.IsAvailable;
    }

    [RelayCommand]
    private async Task ApplyUpdate()
    {
        if (IsUpdating) return;
        IsUpdating = true;
        UpdateAvailable = false;
        UpdateStatus = Loc.Instance["upd_downloading"];
        try
        {
            var result = await UpdateService.DownloadAndApplyAsync(CancellationToken.None);
            UpdateStatus = result.Message;
            if (result.Restarting)
                (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
            else
            {
                var check = await UpdateService.CheckAsync(CancellationToken.None);
                UpdateAvailable = check.IsAvailable;
            }
        }
        finally
        {
            IsUpdating = false;
        }
    }
}
