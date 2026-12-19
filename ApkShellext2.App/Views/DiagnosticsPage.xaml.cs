using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Win32;

namespace ApkShellext2.App.Views;

// Read-only view of what the shell registration and the log say; repair comes with phase 8.
public sealed partial class DiagnosticsPage : Page {
    private static readonly (string Name, string Clsid)[] Handlers = [
        ("HandlerIcon", "{1F869CEE-4FDA-35D9-896F-43975A87D1F6}"),
        ("HandlerThumbnail", "{D747C5A7-2F66-4B7D-8301-8531838E4ED3}"),
        ("HandlerInfoTip", "{946435A5-FE96-416D-99DB-E94EE9FB46C8}"),
        ("HandlerPreview", "{3E468362-BB85-4A2C-8045-B7FE66954FDB}"),
        ("HandlerMenu", "{DCB629FC-F86F-456F-8E24-98B9B2643A9B}"),
    ];

    public DiagnosticsPage() {
        InitializeComponent();
        Refresh();
    }

    private void OnRefresh(object sender, RoutedEventArgs e) => Refresh();

    private void OnOpenLog(object sender, RoutedEventArgs e) {
        string? folder = Path.GetDirectoryName(SharedSettings.LogPath);
        if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder)) Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }

    private void Refresh() {
        Registration.Items.Clear();
        foreach (var (name, clsid) in Handlers) {
            bool registered = IsRegistered(clsid);
            Registration.Items.Add(new TextBlock {
                Text = $"{Localization.Get(name)}: {Localization.Get(registered ? "Registered" : "NotRegistered")}",
            });
        }
        try {
            string path = SharedSettings.LogPath;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) {
                LogText.Text = Localization.Get("NoLog");
                return;
            }
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            string[] lines = reader.ReadToEnd().Split('\n');
            LogText.Text = string.Join('\n', lines.Skip(Math.Max(0, lines.Length - 400)));
        } catch (IOException ex) {
            LogText.Text = ex.Message;
        }
    }

    private static bool IsRegistered(string clsid) {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Classes\CLSID\" + clsid + @"\InprocServer32");
        return key?.GetValue(null) is string path && File.Exists(path);
    }
}
