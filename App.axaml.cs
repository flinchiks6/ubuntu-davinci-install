using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using UbuntuDavinciInstaller.Infrastructure;
using UbuntuDavinciInstaller.ViewModels;
using UbuntuDavinciInstaller.Views;

namespace UbuntuDavinciInstaller;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var settings = Services.SettingsService.Load();
            Loc.Instance.SetLanguage(settings.Language);
            ApplyTheme(settings.Theme);
            desktop.MainWindow = new MainWindow { DataContext = new MainViewModel(settings) };
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>0 = follow OS, 1 = light, 2 = dark.</summary>
    public static void ApplyTheme(int theme)
    {
        if (Current is null) return;
        Current.RequestedThemeVariant = theme switch
        {
            1 => ThemeVariant.Light,
            2 => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
    }
}
