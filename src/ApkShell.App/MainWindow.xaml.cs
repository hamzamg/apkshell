using ApkShell.App.Views;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ApkShell.App;

public sealed partial class MainWindow : Window {
    private readonly string[] _startFiles;
    private readonly WindowPlacement _placement;
    private UpdateChecker.Update? _update;

    public MainWindow(string[] startFiles) {
        _startFiles = startFiles;
        InitializeComponent();
        Title = Localization.Get("AppTitle");
        TitleText.Text = Title;
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarArea);
        Root.Language = Localization.LayoutLanguage;
        Root.FlowDirection = Localization.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        _placement = new WindowPlacement(AppWindow, WinRT.Interop.WindowNative.GetWindowHandle(this));
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "AppIcon.ico"));
        Nav.SelectedItem = Nav.MenuItems[0];
        ShowUpdateFailure();
        _ = ShowUpdateAsync(force: false);
    }

    // Shows the update bar when GitHub has a newer release; returns whether one was found.
    public async Task<bool> ShowUpdateAsync(bool force) {
        UpdateChecker.Update? update = await UpdateChecker.CheckAsync(force);
        if (update == null) return false;
        UpdateBar.Title = Localization.Format("UpdateTitle", update.Version.ToString(3));
        UpdateBar.Severity = InfoBarSeverity.Informational;
        UpdateBar.Message = "";
        UpdateButton.Content = Localization.Get(UpdateInstaller.Supported ? "UpdateInstall" : "UpdateDownload");
        UpdateBar.IsOpen = true;
        _update = update;
        return true;
    }

    private async void OnUpdate(object sender, RoutedEventArgs e) {
        UpdateButton.IsEnabled = false;
        UpdateBar.Severity = InfoBarSeverity.Informational;
        UpdateBar.IsClosable = false;
        try {
            if (UpdateInstaller.Supported) {
                UpdateBar.Message = Localization.Format("UpdateDownloading", 0);
                // An update found on an earlier day has no file information yet.
                ReleasePackage? package = _update?.Package ?? (await UpdateChecker.CheckAsync(force: true))?.Package;
                if (package != null) {
                    var progress = new Progress<double>(p => UpdateBar.Message = p < 1
                        ? Localization.Format("UpdateDownloading", (int)(p * 100)) : Localization.Get("UpdateInstalling"));
                    await UpdateInstaller.InstallAsync(package, progress, CancellationToken.None);
                    // Windows closes the app in a moment, so the button stays off.
                    return;
                }
            }
            UpdateBar.Message = "";
            await Windows.System.Launcher.LaunchUriAsync(new Uri(UpdateChecker.ReleasesPage));
        } catch (Exception ex) {
            SharedSettings.LogError("App", "Update failed", ex);
            // The release may have changed since, so the next click asks GitHub again.
            _update = _update is { } failed ? failed with { Package = null } : null;
            UpdateBar.Severity = InfoBarSeverity.Error;
            UpdateBar.Message = Localization.Get("Failed") + " " + ex.Message;
        }
        UpdateBar.IsClosable = true;
        UpdateButton.IsEnabled = true;
    }

    private void ShowUpdateFailure() {
        if (UpdateInstaller.TakeFailure() is not { } reason) return;
        // The bar stays, so the person can try again; the next try asks GitHub again.
        if (_update is { } failed) _update = failed with { Package = null };
        UpdateBar.Message = "";
        UpdateBar.IsClosable = UpdateButton.IsEnabled = true;
        ShowError(Localization.Get("UpdateNotInstalled") + " " + reason);
    }

    // Another start of the app shows this window, with the package it was given.
    public void Reopen(string[] files) {
        if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter) presenter.Restore(true);
        AppWindow.Show(true);
        Activate();
        SetForegroundWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));
        if (files.Length > 0) Navigate("Inspector", files);
        ShowUpdateFailure();
    }

    public void ShowError(string message) {
        ErrorBar.Title = Localization.Get("UnexpectedError");
        ErrorBar.Message = message;
        ErrorBar.IsOpen = true;
    }

    public void Navigate(string tag, object? parameter = null) {
        foreach (object item in Nav.MenuItems.Concat(Nav.FooterMenuItems)) {
            if (item is NavigationViewItem nav && (string)nav.Tag == tag) Nav.SelectedItem = nav;
        }
        ContentFrame.Navigate(PageType(tag), parameter);
    }

    private void OnNavigationChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args) {
        if (args.SelectedItem is NavigationViewItem item) OnNavigate((string)item.Tag);
    }

    private void OnNavigate(string tag) {
        Type page = PageType(tag);
        if (ContentFrame.CurrentSourcePageType == page) return;
        object? parameter = page == typeof(InspectorPage) && ContentFrame.Content == null ? _startFiles : null;
        ContentFrame.Navigate(page, parameter);
    }

    private static Type PageType(string tag) => tag switch {
        "Compare" => typeof(ComparePage),
        "Devices" => typeof(DevicesPage),
        "Share" => typeof(SharePage),
        "Diagnostics" => typeof(DiagnosticsPage),
        "Settings" => typeof(SettingsPage),
        "About" => typeof(AboutPage),
        "Privacy" => typeof(PrivacyPage),
        "Terms" => typeof(TermsPage),
        _ => typeof(InspectorPage),
    };

    // The legal pages open from About, so About stays selected and a click on it must go back.
    private void OnItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args) {
        if (ReferenceEquals(args.InvokedItemContainer, sender.SelectedItem)) OnNavigate((string)args.InvokedItemContainer.Tag);
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);
}
