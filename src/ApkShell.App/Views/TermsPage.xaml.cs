using ApkShell.App.Controls;
using Microsoft.UI.Xaml.Controls;

namespace ApkShell.App.Views;

// The text describes what the app does: change it with the code (docs/legal.md).
public sealed partial class TermsPage : Page {
    public TermsPage() {
        InitializeComponent();
        Content = new LegalDocument("Terms", "Privacy", "\uE8A5", [
            new("TermsShort", "\uE73E", "Green"),
            new("TermsLicense", "\uE8D7", "Teal"),
            new("TermsUse", "\uE77B", "Purple"),
            new("TermsDevices", "\uE8EA", "Orange"),
            new("TermsResults", "\uE946", "Blue"),
            new("TermsOthers", "\uE71B", "Gray"),
            new("TermsUpdates", "\uE895", "Green"),
            new("TermsWarranty", "\uE7BA", "Orange"),
            new("TermsChanges", "\uE897", "Teal"),
        ]);
    }
}
