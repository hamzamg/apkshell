using System.Collections.ObjectModel;
using ApkShell.Cli;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ApkShell.App.ViewModels;

public sealed partial class DevicesViewModel : ObservableObject {
    [ObservableProperty] public partial string Log { get; set; } = "";
    [ObservableProperty] public partial bool IsBusy { get; set; }
    [ObservableProperty] public partial bool AdbMissing { get; set; }
    [ObservableProperty] public partial int SelectedIndex { get; set; } = -1;
    [ObservableProperty] public partial string PackageName { get; set; } = "";
    [ObservableProperty] public partial bool Replace { get; set; } = true;

    public ObservableCollection<string> Devices { get; } = [];

    // Ready devices as drop targets: a package dropped on one installs on that device only.
    public ObservableCollection<DeviceTarget> Targets { get; } = [];
    private readonly List<AdbDevice> _devices = [];

    private string? Serial => SelectedIndex >= 0 && SelectedIndex < _devices.Count ? _devices[SelectedIndex].Serial : null;

    private AdbRunner? Runner() {
        string? path = AdbLocator.Find(SharedSettings.Get("AdbPath", ""));
        AdbMissing = path == null;
        return path == null ? null : new AdbRunner(path);
    }

    private void Append(string text) {
        if (!string.IsNullOrWhiteSpace(text)) Log = (Log + text.TrimEnd() + Environment.NewLine).TrimStart();
    }

    public async Task RefreshAsync() {
        AdbRunner? runner = Runner();
        if (runner == null) return;
        IsBusy = true;
        try {
            var (exit, output, error) = await Task.Run(() => runner.Run(["devices", "-l"], echo: false));
            _devices.Clear();
            Devices.Clear();
            Targets.Clear();
            if (exit != 0) {
                Append(error);
                return;
            }
            foreach (AdbDevice d in AdbPlan.ParseDevices(output)) {
                _devices.Add(d);
                Devices.Add($"{d.Serial}  ·  {d.State}  ·  {d.Description}");
                if (d.State == "device") Targets.Add(new DeviceTarget(d.Serial, string.IsNullOrEmpty(d.Description) ? d.Serial : d.Description));
            }
            SelectedIndex = _devices.FindIndex(d => d.State == "device");
            if (_devices.Count == 0) Append(Localization.Get("NoDevices"));
        } catch (Exception ex) {
            Append(ex.Message);
        } finally {
            IsBusy = false;
        }
    }

    public Task InstallAsync(string path) => InstallAsync(path, Serial);

    public async Task InstallAsync(string path, string? serial) {
        AdbRunner? runner = Runner();
        if (runner == null) return;
        IsBusy = true;
        string? temp = null;
        try {
            Append(Localization.Format("Installing", Path.GetFileName(path)) + (serial == null ? "" : " → " + serial));
            bool replace = Replace;
            var (exit, output, error) = await Task.Run(() => {
                List<string> apks;
                if (AdbPlan.SplitContainers.Contains(Path.GetExtension(path).ToLowerInvariant())) {
                    temp = Directory.CreateTempSubdirectory("apkshellext-").FullName;
                    apks = AdbPlan.ExtractSplits(path, temp);
                } else {
                    apks = [path];
                }
                return runner.Run(AdbPlan.Install(serial, apks, replace, downgrade: false), echo: false);
            });
            Append(output + error);
            Append(Localization.Get(exit == 0 ? "Done" : "Failed"));
        } catch (Exception ex) {
            Append(ex.Message);
        } finally {
            if (temp != null) Directory.Delete(temp, true);
            IsBusy = false;
        }
    }

    public static string PackageOf(string path) {
        using IPackageReader reader = PackageReaderFactory.Create(path);
        return reader.PackageName ?? "";
    }

    public async Task UninstallAsync(string package) {
        AdbRunner? runner = Runner();
        if (runner == null || !AdbPlan.IsPackageName(package)) {
            Append(Localization.Format("NotAPackage", package));
            return;
        }
        IsBusy = true;
        try {
            string? serial = Serial;
            var (exit, output, error) = await Task.Run(() => runner.Run(AdbPlan.Uninstall(serial, package), echo: false));
            Append(output + error);
            Append(Localization.Get(exit == 0 ? "Done" : "Failed"));
        } catch (Exception ex) {
            Append(ex.Message);
        } finally {
            IsBusy = false;
        }
    }
}

// A connected device shown as a drop target.
public sealed record DeviceTarget(string Serial, string Label);
