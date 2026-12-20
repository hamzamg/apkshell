using Microsoft.UI.Xaml.Controls;

namespace ApkShell.App.Views;

public sealed partial class AboutPage : Page {
    public AboutPage() {
        InitializeComponent();
        VersionText.Text = Localization.Format("VersionLine", UpdateChecker.Current.ToString());
    }

    private async void OnCheckUpdates(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) {
        UpdateStatus.Text = "";
        bool found = App.Main != null && await App.Main.ShowUpdateAsync(force: true);
        UpdateStatus.Text = Localization.Get(found ? "UpdateFound" : UpdateChecker.LastFailed ? "UpdateFailed" : "UpToDate");
    }
}
