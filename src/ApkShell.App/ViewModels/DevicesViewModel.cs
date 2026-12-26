using System.Collections.ObjectModel;
using System.IO.Compression;
using ApkShell.Cli;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Controls;

namespace ApkShell.App.ViewModels;

public sealed partial class DevicesViewModel : ObservableObject {
    private const int AppReaders = 6;

    [ObservableProperty] public partial string Log { get; set; } = "";
    [ObservableProperty] public partial bool IsBusy { get; set; }
    [ObservableProperty] public partial bool AdbMissing { get; set; }
    [ObservableProperty] public partial int SelectedIndex { get; set; } = -1;
    [ObservableProperty] public partial string PackageName { get; set; } = "";
    [ObservableProperty] public partial bool Replace { get; set; } = true;

    [ObservableProperty] public partial string Status { get; set; } = "";
    [ObservableProperty] public partial InfoBarSeverity StatusSeverity { get; set; }
    [ObservableProperty] public partial bool HasStatus { get; set; }

    [ObservableProperty] public partial ObservableCollection<DeviceApp> Apps { get; set; } = [];
    [ObservableProperty] public partial string AppsSummary { get; set; } = "";
    [ObservableProperty] public partial string Search { get; set; } = "";
    [ObservableProperty] public partial int Tab { get; set; }
    [ObservableProperty] public partial int Kind { get; set; }

    public ObservableCollection<DeviceItem> Devices { get; } = [];

    // Shown only with several ready devices: a package dropped on one installs on that device.
    public ObservableCollection<DeviceItem> Targets { get; } = [];

    private List<DeviceApp> _allApps = [];
    private CancellationTokenSource _loading = new();
    private int _running;

    private DeviceItem? Selected => SelectedIndex >= 0 && SelectedIndex < Devices.Count ? Devices[SelectedIndex] : null;

    private string? Serial => Selected?.Serial;

    private AdbRunner? Runner() {
        string? path = AdbLocator.Find(SharedSettings.Get("AdbPath", ""));
        AdbMissing = path == null;
        return path == null ? null : new AdbRunner(path);
    }

    private void Append(string text) {
        if (!string.IsNullOrWhiteSpace(text)) Log = (Log + text.TrimEnd() + Environment.NewLine).TrimStart();
    }

    private void Show(string text, InfoBarSeverity severity) {
        Append(text);
        Status = text;
        StatusSeverity = severity;
        HasStatus = true;
    }

    public void ShowError(string text) => Show(text, InfoBarSeverity.Error);

    // Operations can overlap, so the ring stops only after the last one.
    private async Task Busy(Func<AdbRunner, Task> work) {
        if (Runner() is not { } runner) return;
        _running++;
        IsBusy = true;
        try {
            await work(runner);
        } catch (Exception ex) {
            ShowError(ex.Message);
        } finally {
            IsBusy = --_running > 0;
        }
    }

    private static Task<(int Exit, string Output, string Error)> Run(AdbRunner runner, List<string> args) =>
        Task.Run(() => runner.Run(args, echo: false));

    public Task RefreshAsync() => Busy(async runner => {
        var (exit, output, error) = await Run(runner, ["devices", "-l"]);
        string? before = Serial;
        SelectedIndex = -1;
        Devices.Clear();
        Targets.Clear();
        if (exit != 0) {
            ShowError(error);
            return;
        }
        foreach (AdbDevice device in AdbPlan.ParseDevices(output)) Devices.Add(new DeviceItem(device));
        List<DeviceItem> ready = Devices.Where(d => d.IsReady).ToList();
        if (ready.Count > 1) ready.ForEach(Targets.Add);
        DeviceItem? choice = ready.Find(d => d.Serial == before) ?? ready.FirstOrDefault() ?? Devices.FirstOrDefault();
        SelectedIndex = choice == null ? -1 : Devices.IndexOf(choice);
        if (choice == null) AppsSummary = Localization.Get("NoDevices");
        else if (!choice.IsReady) AppsSummary = Localization.Format("DeviceNotReady", choice.Detail);
    });

    partial void OnSelectedIndexChanged(int value) => _ = LoadAppsAsync();

    partial void OnKindChanged(int value) => _ = LoadAppsAsync();

    partial void OnSearchChanged(string value) => ApplyFilter();

    public void StopLoading() {
        _loading.Cancel();
        AppNames.Save();
    }

    public async Task LoadAppsAsync() {
        StopLoading();
        var current = _loading = new CancellationTokenSource();
        _allApps = [];
        ApplyFilter();
        if (Selected is not { IsReady: true } device) return;
        bool system = Kind == 1;
        AppsSummary = Localization.Get("AppsLoading");
        await Busy(async runner => {
            var (_, output, error) = await Run(runner, AdbPlan.ListPackages(device.Serial, system));
            List<AdbApp> found = AdbPlan.ParsePackages(output);
            if (found.Count == 0) {
                (_, output, error) = await Run(runner, AdbPlan.ListPackages(device.Serial, system, versions: false));
                found = AdbPlan.ParsePackages(output);
            }
            if (current.IsCancellationRequested) return;
            if (found.Count == 0) Append(error);
            _allApps = Sorted(found.Select(a => new DeviceApp(a, system)));
            ApplyFilter();
        });
        if (!current.IsCancellationRequested && Runner() is { } reader) await ReadAppsAsync(reader, device.Serial, current.Token);
    }

    private static List<DeviceApp> Sorted(IEnumerable<DeviceApp> apps) =>
        apps.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    // Runs on the UI thread between reads, so the rows change where the list can see it.
    private async Task ReadAppsAsync(AdbRunner runner, string serial, CancellationToken cancel) {
        var waiting = new Queue<DeviceApp>(_allApps.Where(a => !AppNames.IsComplete(a.App)));
        bool changed = false;
        SynchronizationContext? ui = SynchronizationContext.Current;
        async Task Worker() {
            while (!cancel.IsCancellationRequested && waiting.Count > 0) {
                var batch = new List<DeviceApp>();
                while (batch.Count < AppNames.BatchSize && waiting.TryDequeue(out DeviceApp? next)) batch.Add(next);
                AdbApp[] apps = [.. batch.Select(a => a.App)];
                AppNames.Entry?[] entries = await Task.Run(() => AppNames.ReadAsync(runner, serial, apps, ShowNames, cancel));
                if (cancel.IsCancellationRequested) return;
                void ShowNames(AppNames.Entry?[] known) {
                    AppNames.Entry?[] copy = [.. known];
                    ui?.Post(_ => {
                        for (int i = 0; i < copy.Length; i++) if (copy[i] is { } entry) batch[i].Show(entry);
                    }, null);
                }
                for (int i = 0; i < apps.Length; i++) {
                    if (entries[i] is not { } entry) continue;
                    AppNames.Remember(apps[i], entry);
                    batch[i].Show(entry);
                    changed = true;
                }
            }
        }
        await Task.WhenAll(Enumerable.Range(0, AppReaders).Select(_ => Worker()));
        if (cancel.IsCancellationRequested || !changed) return;
        AppNames.Save();
        _allApps = Sorted(_allApps);
        ApplyFilter();
    }

    private void ApplyFilter() {
        string text = Search.Trim();
        Apps = new ObservableCollection<DeviceApp>(text.Length == 0 ? _allApps : _allApps.Where(a => a.Matches(text)));
        UpdateSummary();
    }

    private void UpdateSummary() => AppsSummary = _allApps.Count == 0 ? "" : Localization.Format("AppsCount", Apps.Count, _allApps.Count);

    private void Forget(string package) {
        _allApps.RemoveAll(a => a.Package == package);
        if (Apps.FirstOrDefault(a => a.Package == package) is { } row) Apps.Remove(row);
        UpdateSummary();
    }

    public Task InstallAsync(string path) => InstallAsync(path, Serial);

    public Task InstallAsync(string path, string? serial) => Busy(async runner => {
        string? temp = null;
        try {
            string file = Path.GetFileName(path);
            Show(Localization.Format("Installing", Localization.Isolate(file)), InfoBarSeverity.Informational);
            bool replace = Replace;
            var (exit, output, error) = await Task.Run(() => {
                List<string> apks;
                if (PackageTypes.SplitContainers.Contains(Path.GetExtension(path).ToLowerInvariant())) {
                    temp = Directory.CreateTempSubdirectory("apkshellext-").FullName;
                    apks = AdbPlan.ExtractSplits(path, temp);
                } else {
                    apks = [path];
                }
                return runner.Run(AdbPlan.Install(serial, apks, replace, downgrade: false), echo: false);
            });
            Report(exit == 0, output + error, Localization.Format("InstallDone", Localization.Isolate(file)));
            if (exit == 0 && serial == Serial) _ = LoadAppsAsync();
        } finally {
            if (temp != null) AdbPlan.DeleteFolder(temp);
        }
    });

    private void Report(bool ok, string output, string done) {
        if (ok) Append(output);
        Show(ok ? done : Localization.Get("Failed") + " " + output.Trim(), ok ? InfoBarSeverity.Success : InfoBarSeverity.Error);
    }

    public static string PackageOf(string path) {
        using IPackageReader reader = PackageReaderFactory.Create(path);
        return reader.PackageName ?? "";
    }

    public async Task UninstallAsync(string package, string? label = null) {
        if (!AdbPlan.IsPackageName(package)) {
            ShowError(Localization.Format("NotAPackage", package));
            return;
        }
        string? serial = Serial;
        await Busy(async runner => {
            var (exit, output, error) = await Run(runner, AdbPlan.Uninstall(serial, package));
            bool ok = AdbPlan.Succeeded(exit, output);
            Report(ok, output + error, Localization.Format("UninstallDone", Localization.Isolate(label ?? package)));
            if (ok && serial == Serial) Forget(package);
        });
    }

    // For the short commands of the app menu.
    private Task Command(Func<string?, List<string>> plan, string done) => Busy(async runner => {
        var (exit, output, error) = await Run(runner, plan(Serial));
        Report(AdbPlan.Succeeded(exit, output + error), output + error, done);
    });

    public Task LaunchAsync(DeviceApp app) =>
        Command(s => AdbPlan.Launch(s, app.Package), Localization.Format("LaunchDone", Localization.Isolate(app.Name)));

    public Task OpenSettingsAsync(DeviceApp app) =>
        Command(s => AdbPlan.OpenSettings(s, app.Package), Localization.Format("LaunchDone", Localization.Isolate(app.Name)));

    public Task ForceStopAsync(DeviceApp app) =>
        Command(s => AdbPlan.ForceStop(s, app.Package), Localization.Format("ForceStopDone", Localization.Isolate(app.Name)));

    public Task ClearDataAsync(DeviceApp app) =>
        Command(s => AdbPlan.ClearData(s, app.Package), Localization.Format("ClearDataDone", Localization.Isolate(app.Name)));

    // The files of the app on the device: one APK, or a base and its splits.
    public async Task<List<string>> FilesAsync(DeviceApp app) {
        List<string> files = [];
        string? serial = Serial;
        await Busy(async runner => {
            var (_, output, error) = await Run(runner, AdbPlan.PackagePaths(serial, app.Package));
            files = AdbPlan.ParsePackagePaths(output);
            if (files.Count == 0) ShowError(Localization.Get("Failed") + " " + (output + error).Trim());
        });
        return files;
    }

    // One APK is copied as it is; several go into an .apks file, which this app can install again.
    public async Task SaveAsync(DeviceApp app, List<string> files, string target) {
        string? serial = Serial;
        await Busy(async runner => {
            Show(Localization.Format("Saving", Localization.Isolate(app.Name)), InfoBarSeverity.Informational);
            string temp = Directory.CreateTempSubdirectory("apkshellext-").FullName;
            try {
                await Task.Run(() => {
                    var local = new List<string>();
                    foreach (string file in files) {
                        string copy = Path.Combine(temp, Path.GetFileName(file));
                        var (exit, output, error) = runner.Run(AdbPlan.Pull(serial, file, copy), echo: false);
                        if (exit != 0) throw new IOException((output + error).Trim());
                        local.Add(copy);
                    }
                    if (local.Count == 1) {
                        File.Move(local[0], target, overwrite: true);
                        return;
                    }
                    string bundle = Path.Combine(temp, "bundle.zip");
                    using (ZipArchive zip = ZipFile.Open(bundle, ZipArchiveMode.Create)) {
                        // APK files are compressed already
                        foreach (string file in local) zip.CreateEntryFromFile(file, Path.GetFileName(file), CompressionLevel.NoCompression);
                    }
                    File.Move(bundle, target, overwrite: true);
                });
                Show(Localization.Format("SaveDone", Localization.Isolate(target)), InfoBarSeverity.Success);
            } catch (Exception) {
                // The save dialog creates an empty file, which must not look like a copy of the app.
                if (File.Exists(target) && new FileInfo(target).Length == 0) File.Delete(target);
                throw;
            } finally {
                AdbPlan.DeleteFolder(temp);
            }
        });
    }

    public async Task<List<KeyValuePair<string, string>>> InfoAsync(DeviceApp app) {
        var facts = new List<KeyValuePair<string, string>>();
        void Add(string key, string value) {
            if (value.Length > 0) facts.Add(new(Localization.Get("Fact" + key), Localization.Isolate(value)));
        }
        string? serial = Serial;
        await Busy(async runner => {
            var dump = await Run(runner, AdbPlan.Dump(serial, app.Package));
            var paths = await Run(runner, AdbPlan.PackagePaths(serial, app.Package));
            List<string> files = AdbPlan.ParsePackagePaths(paths.Output);
            long size = files.Count == 0 ? 0 : AdbPlan.SumSizes((await Run(runner, AdbPlan.FileSizes(serial, files))).Output);
            AdbAppInfo info = AdbPlan.ParseInfo(dump.Output, app.Package);
            Add("Name", app.Name);
            Add("Package", app.Package);
            Add("Version", info.VersionCode.Length == 0 ? info.VersionName : $"{info.VersionName} ({info.VersionCode})");
            if (size > 0) Add("Size", $"{size / 1048576.0:0.0} MB");
            Add("Files", files.Count.ToString());
            Add("Installed", info.Installed);
            Add("Updated", info.Updated);
            Add("Installer", info.Installer);
            Add("MinSdk", info.MinSdk);
            Add("TargetSdk", info.TargetSdk);
        });
        return facts;
    }
}
