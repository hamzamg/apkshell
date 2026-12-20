using Microsoft.UI.Xaml;

namespace ApkShell.App;

public partial class App : Application {
    private Window? _window;

    public App() {
        LegacySettings.Migrate();
        Localization.ApplyLanguageSetting();
        InitializeComponent();
    }

    public static MainWindow? Main { get; private set; }

    protected override void OnLaunched(LaunchActivatedEventArgs args) {
        Main = new MainWindow(Environment.GetCommandLineArgs().Skip(1).Where(File.Exists).ToArray());
        _window = Main;
        _window.Activate();
        Task.Run(RefreshPerFileHandlers);
    }

    // A package update moves the install folder, so the per-user registration follows the DLL.
    private static void RefreshPerFileHandlers() {
        try {
            if (new PerFileHandlers().Refresh(Views.SettingsPage.ShellDll)) ShellNotify.AssociationsChanged();
        } catch (Exception) {
            // Settings shows the real state and lets the user turn the option off and on again.
        }
    }
}
