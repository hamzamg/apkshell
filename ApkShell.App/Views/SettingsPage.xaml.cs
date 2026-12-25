using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace ApkShell.App.Views;

// Edits the settings the shell DLL reads; the DLL picks them up on its next call.
public sealed partial class SettingsPage : Page {
    private static readonly string[] Masks = ["None", "Circle", "RoundedSquare", "Squircle"];
    private static readonly (string Key, bool Default)[] Toggles = [
        ("EnableThumbnail", true), ("ShowIpaIcon", true), ("ShowAppxIcon", false), ("ShowOverLayIcon", false),
        ("SupportAdaptiveIcon", false), ("ShowMenuIcon", true), ("ShowGooglePlay", true), ("ShowAmazonStore", true),
        ("ShowApkMirror", false), ("ShowAppleStore", true), ("ShowMSStore", true), ("CheckForUpdates", true), ("DebugLog", false),
    ];
    private const int ErrorCancelled = 1223;
    private bool _loading = true;

    public SettingsPage() {
        InitializeComponent();
        LanguageBox.Items.Add(Localization.Get("LanguageSystem"));
        foreach (string tag in Localization.Supported) LanguageBox.Items.Add(System.Globalization.CultureInfo.GetCultureInfo(tag).NativeName);
        string current = SharedSettings.Get("Language", "");
        LanguageBox.SelectedIndex = Array.IndexOf(Localization.Supported, current) + 1;
        foreach (string mask in Masks) MaskBox.Items.Add(Localization.Get("Mask" + mask));
        MaskBox.SelectedIndex = Math.Max(0, Array.IndexOf(Masks, SharedSettings.Get(AdaptiveIconMask.SettingName, "None")));
        InfoTipBox.Text = SharedSettings.InfoTipPattern;
        RenameBox.Text = SharedSettings.RenamePattern;
        foreach (var (key, fallback) in Toggles) {
            // Each switch on the page is named after the setting it changes.
            var toggle = (ToggleSwitch)FindName(key);
            toggle.IsOn = SharedSettings.Get(key, fallback);
            toggle.Toggled += (_, _) => SharedSettings.Set(key, toggle.IsOn);
        }
        PerFileToggle.IsOn = new PerFileHandlers().IsRegistered;
        PerFileToggle.IsEnabled = File.Exists(ShellDll);
        if (!PerFileToggle.IsEnabled) PerFileRow.Description = Localization.Get("PerFileMissing");
        ColumnsToggle.IsOn = new ColumnHandlers().IsRegistered;
        ColumnsToggle.IsEnabled = PerFileToggle.IsEnabled;
        _loading = false;
    }

    // The NativeAOT DLL ships next to the app inside the package.
    internal static string ShellDll => Path.Combine(AppContext.BaseDirectory, "ApkShell.Native.dll");

    private async void OnPerFile(object sender, RoutedEventArgs e) {
        if (_loading) return;
        var handlers = new PerFileHandlers();
        if (PerFileToggle.IsOn == handlers.IsRegistered) return;
        try {
            if (PerFileToggle.IsOn) {
                if (!await UiHelpers.Confirm(XamlRoot, Localization.Get("PerFileTitle"), Localization.Get("PerFileText"), Localization.Get("PerFileAction"))) {
                    SetToggle(false);
                    return;
                }
                handlers.Register(ShellDll);
            } else {
                handlers.Unregister();
            }
            ShellNotify.AssociationsChanged();
        } catch (Exception ex) {
            Show(Localization.Format("PerFileFailed", ex.Message), InfoBarSeverity.Error);
        }
        SetToggle(handlers.IsRegistered);
    }

    // The message is at the top of the page, which may be scrolled out of view.
    private void Show(string text, InfoBarSeverity severity) {
        ToolStatus.Message = text;
        ToolStatus.Severity = severity;
        ToolStatus.IsOpen = true;
        ToolStatus.StartBringIntoView();
    }

    // The list is under HKLM, so Windows asks for administrator approval once per change.
    private async void OnColumns(object sender, RoutedEventArgs e) {
        if (_loading) return;
        var handlers = new ColumnHandlers();
        bool on = ColumnsToggle.IsOn;
        if (on == handlers.IsRegistered) return;
        ColumnsToggle.IsEnabled = false;
        try {
            string command = handlers.Command(on);
            if (command.Length > 0) await RunElevated(command);
            if (handlers.IsRegistered) PerFileHandlers.ForColumns().Register(ShellDll);
            else PerFileHandlers.ForColumns().Unregister();
            ShellNotify.AssociationsChanged();
        } catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled) {
            // The user declined the administrator prompt; the switch goes back below.
        } catch (Exception ex) {
            Show(Localization.Format("PerFileFailed", ex.Message), InfoBarSeverity.Error);
        }
        _loading = true;
        ColumnsToggle.IsOn = handlers.IsRegistered;
        ColumnsToggle.IsEnabled = true;
        _loading = false;
    }

    private static async Task RunElevated(string arguments) {
        var start = new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), arguments) {
            UseShellExecute = true, Verb = "runas", WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden,
        };
        using System.Diagnostics.Process? process = System.Diagnostics.Process.Start(start);
        if (process != null) await process.WaitForExitAsync();
    }

    private void SetToggle(bool on) {
        _loading = true;
        PerFileToggle.IsOn = on;
        _loading = false;
    }

    private void OnLanguage(object sender, SelectionChangedEventArgs e) {
        if (_loading) return;
        SharedSettings.Set("Language", LanguageBox.SelectedIndex <= 0 ? "" : Localization.Supported[LanguageBox.SelectedIndex - 1]);
        RestartHint.IsOpen = true;
    }

    private void OnMask(object sender, SelectionChangedEventArgs e) {
        if (!_loading && MaskBox.SelectedIndex >= 0) SharedSettings.Set(AdaptiveIconMask.SettingName, Masks[MaskBox.SelectedIndex]);
    }

    private void OnPatterns(object sender, RoutedEventArgs e) {
        if (InfoTipBox.Text.Length > 0) SharedSettings.InfoTipPattern = InfoTipBox.Text;
        if (RenameBox.Text.Length > 0) SharedSettings.RenamePattern = RenameBox.Text;
    }

    private async void OnExportCsv(object sender, RoutedEventArgs e) {
        var folderPicker = new FolderPicker();
        folderPicker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(folderPicker, WinRT.Interop.WindowNative.GetWindowHandle(App.Main!));
        StorageFolder? folder = await folderPicker.PickSingleFolderAsync();
        if (folder == null) return;
        string? target = await UiHelpers.PickSaveFile(folder.Name, "CSV", ".csv");
        if (target == null) return;
        PackageCsvResult result = await Task.Run(() => {
            var files = Directory.EnumerateFiles(folder.Path).Where(f => UiHelpers.PackageTypes.Contains(Path.GetExtension(f).ToLowerInvariant()));
            using FileStream stream = File.Create(target);
            return PackageCsvWriter.Write(stream, files);
        });
        Show(Localization.Format("CsvDone", result.Rows, result.Errors), result.Errors == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Warning);
    }
}
