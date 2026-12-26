using ApkShell.App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace ApkShell.App.Views;

public sealed partial class InspectorPage : Page {
    public InspectorViewModel Model { get; } = new();

    public InspectorPage() {
        InitializeComponent();
    }

    public bool HasText(string value) => !string.IsNullOrEmpty(value);

    protected override async void OnNavigatedTo(NavigationEventArgs e) {
        if (e.Parameter is string[] { Length: > 0 } files) await Model.LoadAsync(files[0]);
        else if (e.Parameter is string file) await Model.LoadAsync(file);
    }

    private void OnDragOver(object sender, DragEventArgs e) => UiHelpers.AcceptFiles(e);

    private async void OnDrop(object sender, DragEventArgs e) {
        string[] files = await UiHelpers.DroppedFiles(e);
        if (files.Length > 0) await Model.LoadAsync(files[0]);
    }

    private async void OnBrowse(object sender, RoutedEventArgs e) {
        if (await UiHelpers.PickFile() is { } path) await Model.LoadAsync(path);
    }

    private async void OnSaveIcon(object sender, RoutedEventArgs e) {
        if (Model.Path == null) return;
        string? target = await UiHelpers.PickSaveFile(Path.GetFileNameWithoutExtension(Model.Path), "PNG", ".png");
        if (target == null) return;
        await Task.Run(() => {
            using IPackageReader reader = PackageReaderFactory.Create(Model.Path);
            using System.Drawing.Bitmap? icon = reader.getIcon(new System.Drawing.Size(256, 256));
            icon?.Save(target, System.Drawing.Imaging.ImageFormat.Png);
        });
    }

    private async void OnSaveManifest(object sender, RoutedEventArgs e) {
        if (Model.Path == null) return;
        string? target = await UiHelpers.PickSaveFile(Path.GetFileNameWithoutExtension(Model.Path) + ".AndroidManifest", "XML", ".xml");
        if (target != null) await File.WriteAllTextAsync(target, Model.Manifest);
    }

    private void OnInstall(object sender, RoutedEventArgs e) => App.Main?.Navigate("Devices", Model.Path);

    private void OnShare(object sender, RoutedEventArgs e) => App.Main?.Navigate("Share", Model.Path);

    private void OnCompare(object sender, RoutedEventArgs e) => App.Main?.Navigate("Compare", Model.Path);
}
