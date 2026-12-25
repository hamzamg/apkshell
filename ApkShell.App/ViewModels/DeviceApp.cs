using ApkShell.Cli;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace ApkShell.App.ViewModels;

// One installed app in the list; the name arrives later than the package.
public sealed partial class DeviceApp : ObservableObject {
    private static readonly string[] Tints = ["Teal", "Blue", "Green", "Orange", "Red", "Purple"];

    [ObservableProperty] public partial string Name { get; set; }
    [ObservableProperty] public partial string Initial { get; set; }

    internal DeviceApp(AdbApp app, bool isSystem) {
        App = app;
        IsSystem = isSystem;
        Initial = "";
        Name = AppNames.Known(app) ?? app.Package;
        // The same app keeps its colour between runs, which string.GetHashCode does not promise.
        int sum = app.Package.Sum(c => c);
        Tint = (Brush)Application.Current.Resources["Tint" + Tints[sum % Tints.Length] + "Brush"];
    }

    internal AdbApp App { get; }
    public string Package => App.Package;
    public bool IsSystem { get; }
    public Brush Tint { get; }

    public bool Matches(string text) =>
        Name.Contains(text, StringComparison.CurrentCultureIgnoreCase) || Package.Contains(text, StringComparison.OrdinalIgnoreCase);

    partial void OnNameChanged(string value) =>
        Initial = value == Package
            ? char.ToUpperInvariant(value[value.LastIndexOf('.') + 1]).ToString()
            : System.Globalization.StringInfo.GetNextTextElement(value).ToUpper(Localization.Culture);
}

// One attached device in the drop-down.
public sealed class DeviceItem {
    internal DeviceItem(AdbDevice device) {
        Serial = device.Serial;
        IsReady = device.State == "device";
        string model = device.Description.Split(' ').FirstOrDefault(p => p.StartsWith("model:", StringComparison.Ordinal)) ?? "";
        Name = model.Length > 6 ? model[6..].Replace('_', ' ') : device.Serial;
        Detail = IsReady ? device.Serial : device.Serial + " · " + device.State;
        Tint = (Brush)Application.Current.Resources[IsReady ? "TintGreenBrush" : "TintOrangeBrush"];
    }

    public string Serial { get; }
    public string Name { get; }
    public string Detail { get; }
    public bool IsReady { get; }
    public Brush Tint { get; }

    // Read by screen readers and by the keyboard search of the drop-down.
    public override string ToString() => Name;
}
