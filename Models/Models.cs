using CommunityToolkit.Mvvm.ComponentModel;
using UbuntuDavinciInstaller.Infrastructure;

namespace UbuntuDavinciInstaller.Models;

public enum CheckState { Pending, Ok, Warning, Failed }

public sealed class CheckItem : ObservableObject
{
    private readonly object[] _args;

    public CheckItem(string key, CheckState state, string detail = "", params object[] args)
    {
        Key = key; State = state; Detail = detail; _args = args;
        Loc.Instance.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Title));
    }

    public string Key { get; }
    public CheckState State { get; }
    public string Detail { get; }
    public string Title => Loc.Instance.Format(Key, _args);
    public bool HasDetail => !string.IsNullOrWhiteSpace(Detail);
    public bool IsOk => State == CheckState.Ok;
    public bool IsWarning => State == CheckState.Warning;
    public bool IsFailed => State == CheckState.Failed;
    public string Glyph => State switch
    {
        CheckState.Ok => "✓", CheckState.Failed => "✕", CheckState.Warning => "!", _ => "…"
    };
}

public sealed record ImageInfo(string Name, string EntryName, long Length, string Sha256);

public sealed class VerificationResult
{
    public List<CheckItem> Checks { get; } = new();
    public List<ImageInfo> Images { get; } = new();
    public bool CanInstall => Images.Count == 3 && Checks.All(c => c.State != CheckState.Failed);
}

public sealed record DeviceInfo(string Serial, string Product, bool? Unlocked)
{
    public const string SupportedProduct = "davinci";
    public bool IsSupported => string.Equals(Product, SupportedProduct, StringComparison.Ordinal);
    public bool CanFlash => IsSupported && Unlocked != false;
}

public enum DetectStatus { FastbootMissing, NoDevice, Multiple, Error, Found }

public sealed record DeviceDetection(DetectStatus Status, DeviceInfo? Device, string Detail = "");

public sealed record FlashOperation(string Image, string Partition);

public sealed record InstallProgress(double Fraction, string Stage);

public sealed class InstallException : Exception
{
    public InstallException(string message) : base(message) { }
}

public sealed class StepItem : ObservableObject
{
    private bool _isCurrent, _isDone;
    public StepItem(int number, string key)
    {
        Number = number; Key = key;
        Loc.Instance.PropertyChanged += (_, _) => OnPropertyChanged(nameof(Title));
    }
    public int Number { get; }
    public bool IsFirst => Number == 1;
    public bool IsLast => Number == 5;
    public bool NotFirst => Number != 1;
    public bool NotLast => Number != 5;
    public string Key { get; }
    public string Title => Loc.Instance[Key];
    public bool IsCurrent { get => _isCurrent; set => SetProperty(ref _isCurrent, value); }
    public bool IsDone { get => _isDone; set => SetProperty(ref _isDone, value); }
}
