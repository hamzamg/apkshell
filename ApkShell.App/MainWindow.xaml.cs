using ApkShell.App.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ApkShell.App;

public sealed partial class MainWindow : Window {
    private readonly string[] _startFiles;
    private readonly WindowPlacement _placement;

    public MainWindow(string[] startFiles) {
        _startFiles = startFiles;
        InitializeComponent();
        Title = Localization.Get("AppTitle");
        TitleText.Text = Title;
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBarArea);
        Root.FlowDirection = Localization.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        _placement = new WindowPlacement(AppWindow, WinRT.Interop.WindowNative.GetWindowHandle(this));
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "AppIcon.ico"));
        Nav.SelectedItem = Nav.MenuItems[0];
        _ = ShowUpdateAsync(force: false);
    }

    // Shows the update bar when GitHub has a newer release; returns whether one was found.
    public async Task<bool> ShowUpdateAsync(bool force) {
        UpdateChecker.Update? update = await UpdateChecker.CheckAsync(force);
        if (update == null) return false;
        UpdateBar.Title = Localization.Format("UpdateTitle", update.Version.ToString(3));
        UpdateLink.NavigateUri = new Uri(update.Url);
        UpdateBar.IsOpen = true;
        return true;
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
        if (args.SelectedItem is not NavigationViewItem item) return;
        Type page = PageType((string)item.Tag);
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
        _ => typeof(InspectorPage),
    };
}
