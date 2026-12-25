using System.Diagnostics;
using ApkShell.App.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Win32;
using Windows.ApplicationModel.DataTransfer;

namespace ApkShell.App.Views;

// Shows what Explorer knows about the handlers, and the error log with the newest entry first.
public sealed partial class DiagnosticsPage : Page {
    private const int MaxRows = 1000;

    // The menu has two classes: one from the package, one from the 4.x scripts.
    private static readonly (string Name, string Glyph, string[] Clsids)[] Handlers = [
        ("HandlerThumbnail", "\uE91B", ["D747C5A7-2F66-4B7D-8301-8531838E4ED3"]),
        ("HandlerPreview", "\uE8FF", ["3E468362-BB85-4A2C-8045-B7FE66954FDB"]),
        ("HandlerMenu", "\uE700", ["0B6C1F2A-7D34-4E5B-9A18-3C2D4E5F6071", "DCB629FC-F86F-456F-8E24-98B9B2643A9B"]),
        ("HandlerIcon", "\uE8B9", ["1F869CEE-4FDA-35D9-896F-43975A87D1F6"]),
        ("HandlerInfoTip", "\uE90A", ["946435A5-FE96-416D-99DB-E94EE9FB46C8"]),
    ];

    private List<LogRow> _rows = [];

    public DiagnosticsPage() {
        InitializeComponent();
        Refresh();
    }

    private void OnRefresh(object sender, RoutedEventArgs e) => Refresh();

    private void OnSearch(object sender, TextChangedEventArgs e) => ShowRows();

    private void OnFilter(SelectorBar sender, SelectorBarSelectionChangedEventArgs args) => ShowRows();

    private void OnRowClick(object sender, ItemClickEventArgs e) {
        if (e.ClickedItem is LogRow row) row.IsOpen = !row.IsOpen;
    }

    private void OnOpenLog(object sender, RoutedEventArgs e) {
        string? folder = Path.GetDirectoryName(SharedSettings.LogPath);
        if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder)) Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
    }

    // Copies the rows the filter shows, oldest last, ready to paste into a problem report.
    private void OnCopy(object sender, RoutedEventArgs e) {
        var data = new DataPackage();
        data.SetText(string.Join(Environment.NewLine + Environment.NewLine, Filtered().Select(r => r.ToText())));
        Clipboard.SetContent(data);
    }

    private async void OnClear(object sender, RoutedEventArgs e) {
        if (!await UiHelpers.Confirm(XamlRoot, Localization.Get("ClearLogTitle"), Localization.Get("ClearLogText"), Localization.Get("ClearLogAction"))) return;
        try {
            if (File.Exists(SharedSettings.LogPath)) File.Delete(SharedSettings.LogPath);
        } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
            App.Main?.ShowError(ex.Message);
        }
        Refresh();
    }

    private void Refresh() {
        string manifest = Path.Combine(AppContext.BaseDirectory, "AppxManifest.xml");
        string package = File.Exists(manifest) ? File.ReadAllText(manifest) : "";
        var states = Handlers.Select(h => State(h.Name, h.Glyph,
            h.Clsids.Any(c => package.Contains(c, StringComparison.OrdinalIgnoreCase)) ? "HandlerFromPackage"
            : h.Clsids.Any(IsRegistered) ? "HandlerForUser" : null)).ToList();
        states.Add(State("HandlerColumns", "\uE8A9", new ColumnHandlers().IsRegistered ? "HandlerForPc" : null));
        Registration.ItemsSource = states;

        try {
            _rows = ReadLog();
        } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
            _rows = [];
            App.Main?.ShowError(ex.Message);
        }
        AllItem.Text = Localization.Format("LogAll", _rows.Count);
        ErrorItem.Text = Localization.Format("LogErrors", _rows.Count(r => r.Entry.IsError));
        WarningItem.Text = Localization.Format("LogWarnings", _rows.Count(r => r.Entry.IsWarning));
        ShowRows();
    }

    private static HandlerState State(string name, string glyph, string? source) =>
        new(Localization.Get(name), glyph, source != null, Localization.Get(source ?? "HandlerOff"));

    private static List<LogRow> ReadLog() {
        string path = SharedSettings.LogPath;
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return [];
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n').Select(LogEntry.Parse).OfType<LogEntry>().Reverse().Take(MaxRows).Select(e => new LogRow(e)).ToList();
    }

    private IEnumerable<LogRow> Filtered() {
        string text = SearchBox.Text.Trim();
        return _rows.Where(r => (LevelBar.SelectedItem != ErrorItem || r.Entry.IsError)
            && (LevelBar.SelectedItem != WarningItem || r.Entry.IsWarning)
            && (text.Length == 0 || r.Matches(text)));
    }

    private void ShowRows() {
        List<LogRow> rows = Filtered().ToList();
        LogList.ItemsSource = rows;
        EmptyBar.IsOpen = rows.Count == 0;
        EmptyBar.Severity = _rows.Count == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Informational;
        EmptyBar.Message = Localization.Get(_rows.Count == 0 ? "NoLog" : "NoLogMatch");
    }

    private static bool IsRegistered(string clsid) {
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(@"Software\Classes\CLSID\{" + clsid + @"}\InprocServer32");
        return key?.GetValue(null) is string path && File.Exists(path);
    }
}
