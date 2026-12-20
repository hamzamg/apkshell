using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace ApkShell.App.ViewModels;

// One permission row: the name, a short risk label and the colour the label uses.
public sealed class PermissionItem {
    public PermissionItem(PackagePermission permission) {
        Name = permission.Name;
        Risk = permission.Risk;
        Label = permission.Risk == PermissionRisk.Normal ? "" : Localization.Get("Risk" + permission.Risk);
        string brush = permission.Risk == PermissionRisk.Dangerous ? "SystemFillColorCriticalBrush" : "SystemFillColorCautionBrush";
        LabelBrush = (Brush)Application.Current.Resources[brush];
    }

    public PermissionItem(string text) {
        Name = text;
        Label = "";
        LabelBrush = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"];
    }

    public string Name { get; }
    public PermissionRisk Risk { get; }
    public string Label { get; }
    public Brush LabelBrush { get; }
}
