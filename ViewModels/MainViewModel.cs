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
        _uiScale = Math.Clamp(settings.UiScale, 0.8, 1.6);
        _fastbootPath = settings.FastbootPath;
        Install = new InstallViewModel(() => FastbootPath);
    }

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
    [ObservableProperty] private string _fastbootPath;
    [ObservableProperty] private string _updateStatus = "";

    partial void OnThemeIndexChanged(int value)
    {
        _settings.Theme = value; App.ApplyTheme(value); SettingsService.Save(_settings);
    }

    partial void OnLanguageIndexChanged(int value)
    {
        _settings.Language = value == 1 ? "ru" : "en";
        Loc.Instance.SetLanguage(_settings.Language);
        SettingsService.Save(_settings);
    }

    partial void OnUiScaleChanged(double value) { _settings.UiScale = value; SettingsService.Save(_settings); }
    partial void OnFastbootPathChanged(string value) { _settings.FastbootPath = value; SettingsService.Save(_settings); }

    [RelayCommand]
    private async Task CheckUpdates()
    {
        UpdateStatus = "…";
        UpdateStatus = await UpdateService.CheckAsync(CancellationToken.None);
    }
}
