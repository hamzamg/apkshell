using Microsoft.UI.Xaml.Controls;

namespace ApkShell.App.Views;

public sealed partial class AboutPage : Page {
    public AboutPage() {
        InitializeComponent();
        VersionText.Text = Localization.Format("VersionLine", typeof(AboutPage).Assembly.GetName().Version?.ToString() ?? "");
    }
}
