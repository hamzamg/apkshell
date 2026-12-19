using Microsoft.UI.Xaml;

namespace ApkShellext2.App;

public partial class App : Application {
    private Window? _window;

    public App() {
        Localization.ApplyLanguageSetting();
        InitializeComponent();
    }

    public static MainWindow? Main { get; private set; }

    protected override void OnLaunched(LaunchActivatedEventArgs args) {
        Main = new MainWindow(Environment.GetCommandLineArgs().Skip(1).Where(File.Exists).ToArray());
        _window = Main;
        _window.Activate();
    }
}
