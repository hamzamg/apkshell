using ApkShell.App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace ApkShell.App.Views;

public sealed partial class DevicesPage : Page {
    public DevicesViewModel Model { get; } = new();

    public DevicesPage() {
        InitializeComponent();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e) {
        await Model.RefreshAsync();
        if (e.Parameter is string path && File.Exists(path)) await Model.InstallAsync(path);
    }

    private async void OnRefresh(object sender, RoutedEventArgs e) => await Model.RefreshAsync();

    private void OnDragOver(object sender, DragEventArgs e) => UiHelpers.AcceptFiles(e);

    public Visibility HasTargets(int count) => count > 0 ? Visibility.Visible : Visibility.Collapsed;

    private async void OnDeviceDrop(object sender, DragEventArgs e) {
        if (sender is not FrameworkElement { Tag: string serial }) return;
        foreach (string file in await UiHelpers.DroppedFiles(e)) await Model.InstallAsync(file, serial);
    }

    private async void OnInstallDrop(object sender, DragEventArgs e) {
        foreach (string file in await UiHelpers.DroppedFiles(e)) await Model.InstallAsync(file);
    }

    private async void OnInstallBrowse(object sender, RoutedEventArgs e) {
        if (await UiHelpers.PickFile([".apk", ".xapk", ".apks", ".apkm"]) is { } path) await Model.InstallAsync(path);
    }

    private async void OnUninstallDrop(object sender, DragEventArgs e) {
        string[] files = await UiHelpers.DroppedFiles(e);
        if (files.Length == 0) return;
        try {
            Model.PackageName = await Task.Run(() => DevicesViewModel.PackageOf(files[0]));
        } catch (Exception ex) {
            Model.Log += ex.Message + Environment.NewLine;
            return;
        }
        await Uninstall();
    }

    private async void OnUninstall(object sender, RoutedEventArgs e) => await Uninstall();

    private async Task Uninstall() {
        string package = Model.PackageName.Trim();
        if (package.Length == 0) return;
        bool ok = await UiHelpers.Confirm(XamlRoot, Localization.Get("UninstallTitle"),
            Localization.Format("UninstallText", package), Localization.Get("UninstallAction"));
        if (ok) await Model.UninstallAsync(package);
    }
}
