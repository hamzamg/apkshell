using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ApkShell.Cli;

namespace ApkShell.App;

// Names and icons are inside the APK, which is slow to reach, so those already read stay on disk.
internal static class AppNames {
    // How many apps one adb call reads: starting adb costs more than a small app does.
    public const int BatchSize = 4;

    // The list draws 36 units; this stays sharp on a display at 200%.
    private const int IconPixels = 72;
    private const int IconRounds = 4;
    private const int MaxFilesPerRound = 8;
    private const int MaxDownload = 64 * 1024 * 1024;
    private const int MaxUnpacked = 256 * 1024 * 1024;

    // Icon is a file name, empty for an app without one; null comes from versions before icons.
    public sealed record Entry(string Version, string Name, string? Icon = null);

    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ApkShell");
    private static readonly string CachePath = Path.Combine(Folder, "app-names.json");
    private static readonly string IconFolder = Path.Combine(Folder, "app-icons");
    private static Dictionary<string, Entry>? _cache;
    private static bool _changed;

    // Used from the UI thread only, like Remember and Save.
    public static Entry? Known(AdbApp app) =>
        Cache().TryGetValue(Key(app), out Entry? entry) && entry.Version == app.Version ? entry : null;

    public static bool IsComplete(AdbApp app) => Known(app) is { Icon: { } icon } && (icon.Length == 0 || File.Exists(IconPath(icon)));

    public static string IconPath(string icon) => Path.Combine(IconFolder, Path.GetFileName(icon));

    public static void Remember(AdbApp app, Entry entry) {
        Cache()[Key(app)] = entry;
        _changed = true;
    }

    public static void Save() {
        if (!_changed) return;
        _changed = false;
        try {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(CachePath, JsonSerializer.Serialize(Cache()));
        } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
            // The names are read from the device again next time.
        }
    }

    // One result for each app, null when unreadable now; "named" gets the names before the icons.
    public static async Task<Entry?[]> ReadAsync(
        AdbRunner runner, string? serial, AdbApp[] apps, Action<Entry?[]> named, CancellationToken cancel) {
        var results = new Entry?[apps.Length];
        try {
            int[] readable = [.. Enumerable.Range(0, apps.Length).Where(i => AdbPlan.IsDevicePath(apps[i].ApkPath))];
            if (readable.Length == 0) return results;
            byte[]? data = await runner.RunBinaryAsync(AdbPlan.ReadAppParts(serial, readable.Select(i => apps[i].ApkPath)), MaxDownload, cancel);
            if (data == null) return results;
            var parts = AdbPlan.SplitAppParts(data, readable.Length, MaxUnpacked);
            var open = new List<(AdbApp App, PartialApk Apk)>();
            for (int i = 0; i < readable.Length; i++) {
                if (parts[i] is not { } files) continue;
                AdbApp app = apps[readable[i]];
                var apk = new PartialApk(files.Manifest, files.Table);
                results[readable[i]] = new Entry(app.Version, NameOf(apk) ?? "", "");
                open.Add((app, apk));
            }
            named(results);
            await ReadIconsAsync(runner, serial, open, Found, cancel);
            var left = open.Where(o => results[Array.IndexOf(apps, o.App)]!.Icon!.Length == 0).Select(o => o.App).ToList();
            if (left.Count == 0) return results;
            data = await runner.RunBinaryAsync(AdbPlan.ReadSplitParts(serial, left.Select(a => a.ApkPath)), MaxDownload, cancel);
            if (data == null) return results;
            parts = AdbPlan.SplitAppParts(data, left.Count, MaxUnpacked);
            open = [.. left.Zip(parts).Where(p => p.Second != null)
                .Select(p => (p.First, new PartialApk(p.Second!.Value.Manifest, p.Second.Value.Table)))];
            await ReadIconsAsync(runner, serial, open, Found, cancel);
        } catch (Exception ex) when (ex is not OutOfMemoryException) {
            // The rows keep their package names.
        }
        return results;

        void Found(AdbApp app, byte[] icon) {
            int at = Array.IndexOf(apps, app);
            results[at] = results[at]! with { Icon = SaveIcon(app, icon) };
        }
    }

    private static string? NameOf(PartialApk apk) {
        try {
            return apk.Name();
        } catch (Exception) {
            return null;
        }
    }

    // Each round fetches the files the last one missed: the icon, then its layers, then what those use.
    private static async Task ReadIconsAsync(
        AdbRunner runner, string? serial, List<(AdbApp App, PartialApk Apk)> open, Action<AdbApp, byte[]> found, CancellationToken cancel) {
        for (int round = 0; open.Count > 0; round++) {
            var wanted = new List<(AdbApp App, PartialApk Apk, string File)>();
            foreach (var (app, apk) in open) {
                if (apk.Icon(IconPixels) is { } icon) found(app, icon);
                else wanted.AddRange(apk.Missing.Where(AdbPlan.IsEntryName).Take(MaxFilesPerRound).Select(f => (app, apk, f)));
            }
            if (round == IconRounds || wanted.Count == 0) break;
            byte[]? data = await runner.RunBinaryAsync(AdbPlan.ReadEntries(serial, wanted.Select(w => (w.App.ApkPath, w.File))), MaxDownload, cancel);
            if (data == null) break;
            List<byte[]?> files = AdbPlan.ParseEntries(Encoding.ASCII.GetString(data), wanted.Count);
            open = [];
            for (int i = 0; i < wanted.Count; i++) {
                if (files[i] is not { } file) continue;
                wanted[i].Apk.Add(wanted[i].File, file);
                if (!open.Contains((wanted[i].App, wanted[i].Apk))) open.Add((wanted[i].App, wanted[i].Apk));
            }
        }
    }

    // The name of the file is a hash, because a package name is not always a valid file name.
    private static string SaveIcon(AdbApp app, byte[] png) {
        string name = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(app.Package)))[..32] + "-" + app.Version + ".png";
        try {
            Directory.CreateDirectory(IconFolder);
            File.WriteAllBytes(IconPath(name), png);
            foreach (string old in Directory.EnumerateFiles(IconFolder, name[..33] + "*")) {
                if (Path.GetFileName(old) != name) File.Delete(old);
            }
            return name;
        } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
            return "";
        }
    }

    private static string Key(AdbApp app) => Localization.Culture.Name + "|" + app.Package;

    private static Dictionary<string, Entry> Cache() {
        if (_cache != null) return _cache;
        try {
            _cache = File.Exists(CachePath) ? JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(CachePath)) : null;
        } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) {
            // A damaged cache is replaced by the next save.
        }
        return _cache ??= [];
    }
}
