using ApkShell.App.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace ApkShell.App.Views;

// The text describes what the app does: change it with the code (docs/legal.md).
public sealed partial class PrivacyPage : Page {
    public PrivacyPage() {
        InitializeComponent();
        Content = new LegalDocument("Privacy", "Terms", "\uE72E", [
            new("PrivacyShort", "\uE73E", "Green"),
            new("PrivacyLocal", "\uE7F8", "Teal"),
            new("PrivacyOnline", "\uE774", "Blue"),
            new("PrivacyLinks", "\uE71B", "Purple"),
            new("PrivacyShare", "", "Blue", QrIcon()),
            new("PrivacyDevices", "\uE8EA", "Green"),
            new("PrivacyControl", "\uE713", "Orange"),
            new("PrivacyOthers", "\uE716", "Gray"),
            new("PrivacyChanges", "\uE897", "Teal"),
        ]);
    }

    private static PathIcon QrIcon() => new() {
        FlowDirection = FlowDirection.LeftToRight,
        Data = (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), Application.Current.Resources["QrShape"]),
    };
}
