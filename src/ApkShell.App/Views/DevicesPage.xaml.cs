using ApkShell.App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.ApplicationModel.DataTransfer;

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

    protected override void OnNavigatedFrom(NavigationEventArgs e) => Model.StopLoading();

    private async void OnRefresh(object sender, RoutedEventArgs e) => await Model.RefreshAsync();

    private void OnDragOver(object sender, DragEventArgs e) => UiHelpers.AcceptFiles(e);

    public Visibility HasTargets(int count) => count > 0 ? Visibility.Visible : Visibility.Collapsed;

    // The rows belong to the first tab; the other tabs show only what is in the list's header.
    public IEnumerable<DeviceApp> Rows(IEnumerable<DeviceApp> apps, int tab) => tab == 0 ? apps : [];

    public Visibility IsTab(int tab, int expected) => tab == expected ? Visibility.Visible : Visibility.Collapsed;

    private void OnTab(SelectorBar sender, SelectorBarSelectionChangedEventArgs args) => Model.Tab = sender.Items.IndexOf(sender.SelectedItem);

    private async void OnDeviceDrop(object sender, DragEventArgs e) {
        // The card around the device accepts drops too, and must not install the same files again.
        e.Handled = true;
        if (sender is not FrameworkElement { Tag: string serial }) return;
        foreach (string file in await UiHelpers.DroppedFiles(e)) await Model.InstallAsync(file, serial);
    }

    private async void OnInstallDrop(object sender, DragEventArgs e) {
        foreach (string file in await UiHelpers.DroppedFiles(e)) await Model.InstallAsync(file);
    }

    private async void OnInstallBrowse(object sender, RoutedEventArgs e) {
        if (await UiHelpers.PickFile([".apk", .. PackageTypes.SplitContainers]) is { } path) await Model.InstallAsync(path);
    }

    private async void OnUninstallDrop(object sender, DragEventArgs e) {
        string[] files = await UiHelpers.DroppedFiles(e);
        if (files.Length == 0) return;
        try {
            Model.PackageName = await Task.Run(() => DevicesViewModel.PackageOf(files[0]));
        } catch (Exception ex) {
            Model.ShowError(ex.Message);
            return;
        }
        await Uninstall(Model.PackageName);
    }

    private async void OnUninstall(object sender, RoutedEventArgs e) => await Uninstall(Model.PackageName.Trim());

    private async Task Uninstall(string package, string? name = null) {
        if (package.Length == 0) return;
        if (await Confirm("Uninstall", package, name)) await Model.UninstallAsync(package, name);
    }

    private Task<bool> Confirm(string action, string package, string? name) {
        string label = name == null || name == package ? package : $"{name} ({package})";
        return UiHelpers.Confirm(XamlRoot, Localization.Get(action + "Title"),
            Localization.Format(action + "Text", Localization.Isolate(label)), Localization.Get(action + "Action"));
    }

    private void OnAppMenu(object sender, RoutedEventArgs e) {
        if (sender is not Button { Tag: DeviceApp app } button) return;
        var menu = new MenuFlyout();
        var font = (FontFamily)Application.Current.Resources["AppFontFamily"];
        void Add(string key, string glyph, string tint, Func<Task> action) {
            var brush = (Brush)Application.Current.Resources["Tint" + tint + "Brush"];
            var item = new MenuFlyoutItem {
                Text = Localization.Get(key), Icon = new FontIcon { Glyph = glyph, Foreground = brush }, FontFamily = font,
            };
            if (tint == "Red") item.Foreground = brush;
            item.Click += async (_, _) => await action();
            menu.Items.Add(item);
        }
        Add("AppOpen", "\uE768", "Green", () => Model.LaunchAsync(app));
        Add("AppInfo", "\uE946", "Blue", () => ShowInfo(app));
        Add("AppSave", "\uE74E", "Teal", () => Save(app));
        menu.Items.Add(new MenuFlyoutSeparator());
        Add("AppCopyName", "\uE8C8", "Gray", () => Copy(app));
        Add("AppPlayPage", "\uE774", "Gray", () => Windows.System.Launcher.LaunchUriAsync(
            new Uri("https://play.google.com/store/apps/details?id=" + app.Package)).AsTask());
        Add("AppSettings", "\uE713", "Gray", () => Model.OpenSettingsAsync(app));
        // Stopping or wiping a system app can leave the phone unusable.
        if (!app.IsSystem) {
            Add("AppForceStop", "\uE71A", "Orange", () => Model.ForceStopAsync(app));
            menu.Items.Add(new MenuFlyoutSeparator());
            Add("AppClearData", "\uE894", "Red", () => ClearData(app));
            Add("AppUninstall", "\uE74D", "Red", () => Uninstall(app.Package, app.Name));
        }
        menu.ShowAt(button);
    }

    private static Task Copy(DeviceApp app) {
        var data = new DataPackage();
        data.SetText(app.Package);
        Clipboard.SetContent(data);
        return Task.CompletedTask;
    }

    private async Task ClearData(DeviceApp app) {
        if (await Confirm("ClearData", app.Package, app.Name)) await Model.ClearDataAsync(app);
    }

    private async Task Save(DeviceApp app) {
        List<string> files = await Model.FilesAsync(app);
        if (files.Count == 0) return;
        string name = string.Concat(app.Name.Split(Path.GetInvalidFileNameChars())).Trim(' ', '.');
        string extension = files.Count == 1 ? ".apk" : ".apks";
        string? target = await UiHelpers.PickSaveFile(name.Length == 0 ? app.Package : name, extension.ToUpperInvariant()[1..], extension);
        if (target != null) await Model.SaveAsync(app, files, target);
    }

    private async Task ShowInfo(DeviceApp app) {
        List<KeyValuePair<string, string>> facts = await Model.InfoAsync(app);
        if (facts.Count == 0) return;
        var grid = new Grid { ColumnSpacing = 16, RowSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        foreach (var (label, value) in facts) {
            int row = grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var name = new TextBlock { Text = label, Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"] };
            var text = new TextBlock { Text = value, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
            Grid.SetRow(name, row);
            Grid.SetRow(text, row);
            Grid.SetColumn(text, 1);
            grid.Children.Add(name);
            grid.Children.Add(text);
        }
        await UiHelpers.ShowDialog(XamlRoot, app.Name, new ScrollViewer { Content = grid });
    }
}
