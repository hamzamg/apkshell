using Microsoft.UI.Xaml.Controls;

namespace ApkShellext2.App.Views;

public sealed partial class AboutPage : Page {
    public AboutPage() {
        InitializeComponent();
        VersionText.Text = Localization.Format("VersionLine", typeof(AboutPage).Assembly.GetName().Version?.ToString() ?? "");
    }
}
