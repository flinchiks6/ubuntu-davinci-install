using Avalonia.Data;
using Avalonia.Markup.Xaml;

namespace UbuntuDavinciInstaller.Infrastructure;

/// <summary>XAML: Text="{i:Tr some_key}" — live-updating localized string.</summary>
public sealed class TrExtension : MarkupExtension
{
    public TrExtension(string key) => Key = key;
    public string Key { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]") { Source = Loc.Instance, Mode = BindingMode.OneWay };
}
