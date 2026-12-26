using Microsoft.UI.Xaml.Controls;

namespace ApkShell.App.Views;

// A name with a short note: a year for people, a licence for libraries.
public sealed record Credit(string Name, string Note);

public sealed partial class AboutPage : Page {
    public AboutPage() {
        InitializeComponent();
        VersionText.Text = Localization.Format("VersionLine", UpdateChecker.Current.ToString(3));
        PrivacyButton.Content = Localization.Get("PrivacyTitle");
        TermsButton.Content = Localization.Get("TermsTitle");
        Credits.ItemsSource = new Credit[] {
            new("Copyright (c) Jingang Guo, KK", "2015"),
            new("Copyright (c) 1595901624", "2023"),
            new("Copyright (c) nkh0472", "2026"),
            new("Copyright (c) hamzamg", "2026"),
        };
        Libraries.ItemsSource = new Credit[] {
            new("Windows App SDK", "Microsoft"),
            new("CommunityToolkit.Mvvm", "MIT"),
            new("QRCoder", "MIT"),
            new("System.CommandLine", "MIT"),
            new("System.Drawing.Common", "MIT"),
            new("Svg.NET", "MS-PL"),
            new("libwebp", "BSD-3-Clause"),
            new("PNGDecrush", "MIT"),
            new("Readex Pro (Google Fonts)", "OFL-1.1"),
        };
    }

    private void OnLegal(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) => App.Main?.Navigate((string)((Button)sender).Tag);

    private async void OnCheckUpdates(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) {
        UpdateButton.IsEnabled = false;
        UpdateRing.IsActive = true;
        UpdateStatus.IsOpen = false;
        bool found = App.Main != null && await App.Main.ShowUpdateAsync(force: true);
        bool failed = !found && UpdateChecker.LastFailed;
        UpdateStatus.Severity = found ? InfoBarSeverity.Informational : failed ? InfoBarSeverity.Error : InfoBarSeverity.Success;
        UpdateStatus.Message = Localization.Get(found ? "UpdateFound" : failed ? "UpdateFailed" : "UpToDate");
        UpdateStatus.IsOpen = true;
        UpdateRing.IsActive = false;
        UpdateButton.IsEnabled = true;
    }
}
