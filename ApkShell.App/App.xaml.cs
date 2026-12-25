using Microsoft.UI.Xaml;

namespace ApkShell.App;

public partial class App : Application {
    private Window? _window;

    public App() {
        LegacySettings.Migrate();
        Localization.ApplyLanguageSetting();
        InitializeComponent();
        UnhandledException += OnUnhandled;
    }

    // One failed click must not close the app: log it and show the reason.
    private static void OnUnhandled(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e) {
        SharedSettings.LogError("App", "Unhandled error", e.Exception);
        if (Main == null) return;
        e.Handled = true;
        Main.ShowError(e.Message);
    }

    public static MainWindow? Main { get; private set; }

    protected override void OnLaunched(LaunchActivatedEventArgs args) {
        Main = new MainWindow(Environment.GetCommandLineArgs().Skip(1).Where(File.Exists).ToArray());
        _window = Main;
        _window.Activate();
        Task.Run(SharedSettings.RemoveSharedLogs);
        Task.Run(RefreshPerFileHandlers);
    }

    // A package update moves the install folder, so the per-user registration follows the DLL.
    private static void RefreshPerFileHandlers() {
        try {
            string dll = Views.SettingsPage.ShellDll;
            bool changed = new PerFileHandlers().Refresh(dll);
            var columns = PerFileHandlers.ForColumns();
            if (columns.IsRegistered) {
                changed |= columns.Refresh(dll);
            } else if (new ColumnHandlers().IsRegistered) {
                // 5.1.3 and older turned the columns on without the per-user class
                columns.Register(dll);
                changed = true;
            }
            if (changed) ShellNotify.AssociationsChanged();
        } catch (Exception) {
            // Settings shows the real state and lets the user turn the option off and on again.
        }
    }
}
