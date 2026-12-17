using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using UbuntuDavinciInstaller.ViewModels;

namespace UbuntuDavinciInstaller.Views;

public partial class InstallView : UserControl
{
    public InstallView()
    {
        InitializeComponent();

        // Avalonia ignores file drops unless the target explicitly allows them.
        DragDrop.SetAllowDrop(DropZone, true);
        DropZone.AddHandler(DragDrop.DropEvent, OnDrop);
        DropZone.AddHandler(DragDrop.DragOverEvent, OnDragOver);
    }

    private InstallViewModel? Vm => DataContext as InstallViewModel;

    private static string? GetArchivePath(DragEventArgs e)
    {
        return e.Data.GetFiles()?
            .Select(file => file.TryGetLocalPath())
            .FirstOrDefault(path =>
                !string.IsNullOrWhiteSpace(path) &&
                path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
                File.Exists(path));
    }

    private static void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = GetArchivePath(e) is not null
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        var path = GetArchivePath(e);
        if (path is not null)
            Vm?.SetArchive(path);

        e.Handled = true;
    }

    private async void OnBrowse(object? sender, RoutedEventArgs e)
    {
        var top = TopLevel.GetTopLevel(this);
        if (top is null || Vm is null) return;
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = new[] { new FilePickerFileType("ZIP") { Patterns = new[] { "*.zip" } } }
        });
        var path = files.FirstOrDefault()?.TryGetLocalPath();
        if (path is not null) Vm.SetArchive(path);
    }

    private async void OnCopyLog(object? sender, RoutedEventArgs e)
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is not null && Vm is not null) await clipboard.SetTextAsync(Vm.LogText);
    }
}
