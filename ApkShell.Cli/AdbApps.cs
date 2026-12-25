using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace ApkShell.Cli;

internal sealed record AdbApp(string Package, string Version, string ApkPath);

internal sealed record AdbAppInfo(
    string VersionName, string VersionCode, string MinSdk, string TargetSdk, string Installed, string Updated, string Installer);

// Commands for the apps already on a device; every package name and path is checked first.
internal static partial class AdbPlan {
    // The device shell reads these paths, so only the characters Android itself uses are allowed.
    [GeneratedRegex(@"^/[A-Za-z0-9_./~=+@,-]+\.apk$")]
    private static partial Regex DevicePathPattern();

    [GeneratedRegex(@"^package:(?<path>/.+)=(?<name>[^=\s]+)(?:\s+versionCode:(?<version>\d+))?")]
    private static partial Regex PackageLinePattern();

    public static bool IsDevicePath(string value) =>
        DevicePathPattern().IsMatch(value) && !value.Contains("..", StringComparison.Ordinal);

    // Android 7 and older do not know --show-versioncode.
    public static List<string> ListPackages(string? serial, bool system, bool versions = true) {
        List<string> args = Prefix(serial);
        args.AddRange(["shell", "pm", "list", "packages", "-f", system ? "-s" : "-3"]);
        if (versions) args.Add("--show-versioncode");
        return args;
    }

    public static List<AdbApp> ParsePackages(string output) {
        var apps = new List<AdbApp>();
        foreach (string line in Lines(output)) {
            Match m = PackageLinePattern().Match(line);
            if (!m.Success || !IsPackageName(m.Groups["name"].Value)) continue;
            apps.Add(new AdbApp(m.Groups["name"].Value, m.Groups["version"].Value, m.Groups["path"].Value));
        }
        return apps;
    }

    public static List<string> Launch(string? serial, string package) =>
        Shell(serial, package, "monkey", "-p", package, "-c", "android.intent.category.LAUNCHER", "1");

    public static List<string> OpenSettings(string? serial, string package) =>
        Shell(serial, package, "am", "start", "-a", "android.settings.APPLICATION_DETAILS_SETTINGS", "-d", "package:" + package);

    public static List<string> ForceStop(string? serial, string package) => Shell(serial, package, "am", "force-stop", package);

    public static List<string> ClearData(string? serial, string package) => Shell(serial, package, "pm", "clear", package);

    public static List<string> Dump(string? serial, string package) => Shell(serial, package, "dumpsys", "package", package);

    public static List<string> FileSizes(string? serial, IEnumerable<string> paths) {
        List<string> args = Prefix(serial);
        args.AddRange(["shell", "stat", "-c", "%s"]);
        args.AddRange(paths.Select(Checked));
        return args;
    }

    public static List<string> Pull(string? serial, string remote, string local) {
        List<string> args = Prefix(serial);
        args.AddRange(["pull", Checked(remote), local]);
        return args;
    }

    // The manifest and the string table are enough to read an app's name without copying the whole APK.
    public static List<string> ReadNameParts(string? serial, string apkPath) {
        List<string> args = Prefix(serial);
        args.AddRange(["exec-out", "unzip", "-p", Checked(apkPath), "AndroidManifest.xml", "resources.arsc"]);
        return args;
    }

    // am, pm and monkey can report a failure in their text and still exit with 0.
    public static bool Succeeded(int exit, string output) =>
        exit == 0 && !Lines(output).Any(l => l.StartsWith("Fail", StringComparison.Ordinal) || l.StartsWith("Error", StringComparison.Ordinal)
            || l.Contains("Exception", StringComparison.Ordinal) || l.Contains("No activities found", StringComparison.Ordinal));

    public static long SumSizes(string output) =>
        Lines(output).Sum(l => long.TryParse(l, NumberStyles.None, CultureInfo.InvariantCulture, out long size) ? size : 0);

    // Reads the first "Package [name]" block; a later one is the factory version of the app.
    public static AdbAppInfo ParseInfo(string output, string package) {
        var values = new Dictionary<string, string>();
        bool inside = false;
        foreach (string line in Lines(output)) {
            if (line.StartsWith("Package [", StringComparison.Ordinal)) {
                if (inside) break;
                inside = line.StartsWith("Package [" + package + "]", StringComparison.Ordinal);
                continue;
            }
            if (!inside) continue;
            // Only this line holds several values; the others may have spaces in theirs.
            foreach (string part in line.StartsWith("versionCode=", StringComparison.Ordinal) ? line.Split(' ') : [line]) {
                int eq = part.IndexOf('=');
                if (eq > 0) values.TryAdd(part[..eq], part[(eq + 1)..]);
            }
        }
        string Get(string key) => values.TryGetValue(key, out string? v) && v != "null" ? v : "";
        return new AdbAppInfo(Get("versionName"), Get("versionCode"), Get("minSdk"), Get("targetSdk"),
            Get("firstInstallTime"), Get("lastUpdateTime"), Get("installerPackageName"));
    }

    // Splits the two binary files adb returned back to back; each starts with its type and its size.
    public static (byte[] Manifest, byte[] Table)? SplitNameParts(byte[] data) {
        byte[]? manifest = null, table = null;
        for (int at = 0; at + 8 <= data.Length;) {
            int type = BitConverter.ToUInt16(data, at);
            long size = BitConverter.ToUInt32(data, at + 4);
            if (size < 8 || at + size > data.Length) break;
            if (type == 3) manifest ??= data.AsSpan(at, (int)size).ToArray();
            else if (type == 2) table ??= data.AsSpan(at, (int)size).ToArray();
            else break;
            at += (int)size;
        }
        return manifest != null && table != null ? (manifest, table) : null;
    }

    // A small APK with just those two files, for the normal package reader.
    public static byte[] BuildNameApk(byte[] manifest, byte[] table) {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true)) {
            foreach (var (name, bytes) in new[] { ("AndroidManifest.xml", manifest), ("resources.arsc", table) }) {
                using Stream entry = zip.CreateEntry(name, CompressionLevel.NoCompression).Open();
                entry.Write(bytes);
            }
        }
        return stream.ToArray();
    }

    private static string[] Lines(string output) =>
        output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string Checked(string path) => IsDevicePath(path) ? path : throw new ArgumentException("unexpected device path: " + path);

    private static List<string> Shell(string? serial, string package, params string[] command) {
        if (!IsPackageName(package)) throw new ArgumentException("not a package name: " + package);
        List<string> args = Prefix(serial);
        args.Add("shell");
        args.AddRange(command);
        return args;
    }
}
