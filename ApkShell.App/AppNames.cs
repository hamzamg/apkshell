using System.Text.Json;
using ApkShell.Cli;

namespace ApkShell.App;

// An app name is inside its APK, which is slow to reach, so names already read stay on disk.
internal static class AppNames {
    private const int MaxBytes = 64 * 1024 * 1024;

    private sealed record Entry(string Version, string Name);

    private static readonly string CachePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ApkShell", "app-names.json");
    private static Dictionary<string, Entry>? _cache;
    private static bool _changed;

    // Used from the UI thread only, like Remember and Save.
    public static string? Known(AdbApp app) =>
        Cache().TryGetValue(Key(app), out Entry? entry) && entry.Version == app.Version ? entry.Name : null;

    public static void Remember(AdbApp app, string name) {
        Cache()[Key(app)] = new Entry(app.Version, name);
        _changed = true;
    }

    public static void Save() {
        if (!_changed) return;
        _changed = false;
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(CachePath)!);
            File.WriteAllText(CachePath, JsonSerializer.Serialize(Cache()));
        } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
            // The names are read from the device again next time.
        }
    }

    // Null when the app has no readable name; the list then keeps showing its package name.
    public static async Task<string?> ReadAsync(AdbRunner runner, string? serial, AdbApp app, CancellationToken cancel) {
        if (!AdbPlan.IsDevicePath(app.ApkPath)) return null;
        try {
            byte[]? data = await runner.RunBinaryAsync(AdbPlan.ReadNameParts(serial, app.ApkPath), MaxBytes, cancel);
            if (data == null || AdbPlan.SplitNameParts(data) is not { } parts) return null;
            using var stream = new MemoryStream(AdbPlan.BuildNameApk(parts.Manifest, parts.Table));
            using IPackageReader reader = PackageReaderFactory.Create(stream);
            string? name = reader.AppName?.Trim();
            return string.IsNullOrEmpty(name) ? null : name;
        } catch (Exception) {
            return null;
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
