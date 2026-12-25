using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace ApkShell.Cli;

internal sealed record AdbApp(string Package, string Version, string ApkPath);

internal sealed record AdbAppInfo(
    string VersionName, string VersionCode, string MinSdk, string TargetSdk, string Installed, string Updated, string Installer);

// Commands for the apps already on a device; every package name and path is checked first.
internal static partial class AdbPlan {
    private const string PartsMarker = "APKSHELL-APP";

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

    // Writes the manifest and string table of each app after a marker line, packed when possible.
    public static List<string> ReadAppParts(string? serial, IEnumerable<string> apkPaths) {
        string files = string.Concat(apkPaths.Select(p =>
            $"echo {PartsMarker}; unzip -p '{Checked(p)}' AndroidManifest.xml resources.arsc 2>/dev/null; "));
        List<string> args = Prefix(serial);
        args.AddRange(["exec-out", "{ " + files + "} | if command -v gzip >/dev/null; then gzip -1; else cat; fi"]);
        return args;
    }

    // The same with the table of the density split, for an app whose icon is only there.
    public static List<string> ReadSplitParts(string? serial, IEnumerable<string> apkPaths) {
        string files = string.Concat(apkPaths.Select(p => $"echo {PartsMarker}; unzip -p '{Checked(p)}' AndroidManifest.xml 2>/dev/null; "
            + $"for f in {SplitPattern(p)}; do unzip -p \"$f\" resources.arsc 2>/dev/null && break; done; "));
        List<string> args = Prefix(serial);
        args.AddRange(["exec-out", files]);
        return args;
    }

    // Outside the quotes the star is for the device shell; the folder part was checked before.
    private static string SplitPattern(string apkPath) => $"'{Checked(apkPath)[..apkPath.LastIndexOf('/')]}'/split_config.*dpi.apk";

    // One line of base64 for each file; the line is empty when the app does not have the file.
    public static List<string> ReadEntries(string? serial, IEnumerable<(string ApkPath, string Entry)> files) {
        List<string> args = Prefix(serial);
        args.Add("exec-out");
        args.Add(string.Concat(files.Select(f => 
            $"for f in '{Checked(f.ApkPath)}' {SplitPattern(f.ApkPath)}; do unzip -p \"$f\" '{CheckedEntry(f.Entry)}' 2>/dev/null && break; done | base64 -w 0; echo; ")));
        return args;
    }

    public static List<byte[]?> ParseEntries(string output, int count) {
        string[] lines = output.Split('\n');
        var files = new List<byte[]?>();
        for (int i = 0; i < count; i++) {
            string line = i < lines.Length ? lines[i].Trim() : "";
            byte[] data = new byte[line.Length];
            files.Add(line.Length > 0 && Convert.TryFromBase64String(line, data, out int size) ? data[..size] : null);
        }
        return files;
    }

    // Names come from the app, so only those that mean nothing to the device shell or to unzip pass.
    [GeneratedRegex(@"^[A-Za-z0-9_$][A-Za-z0-9_./$+-]*$")]
    private static partial Regex EntryPattern();

    public static bool IsEntryName(string value) => value.Length <= 255 && EntryPattern().IsMatch(value);

    private static string CheckedEntry(string name) => IsEntryName(name) ? name : throw new ArgumentException("unexpected file name: " + name);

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

    // Splits what ReadAppParts returned; an app whose files could not be read is null.
    public static List<(byte[] Manifest, byte[] Table)?> SplitAppParts(byte[] data, int count, int maxBytes) {
        data = Unpacked(data, maxBytes);
        ReadOnlySpan<byte> marker = System.Text.Encoding.ASCII.GetBytes(PartsMarker + "\n");
        var apps = new List<(byte[] Manifest, byte[] Table)?>();
        int at = 0;
        while (apps.Count < count) {
            int next = data.AsSpan(at).IndexOf(marker);
            if (next < 0) break;
            at += next + marker.Length;
            apps.Add(ReadParts(data, ref at));
        }
        while (apps.Count < count) apps.Add(null);
        return apps;
    }

    // The two binary files follow each other in any order; each starts with its type and its size.
    private static (byte[] Manifest, byte[] Table)? ReadParts(byte[] data, ref int at) {
        byte[]? manifest = null, table = null;
        while (at + 8 <= data.Length) {
            int type = BitConverter.ToUInt16(data, at);
            long size = BitConverter.ToUInt32(data, at + 4);
            if (type is not (2 or 3) || size < 8 || at + size > data.Length) break;
            if (type == 3) manifest ??= data.AsSpan(at, (int)size).ToArray();
            else table ??= data.AsSpan(at, (int)size).ToArray();
            at += (int)size;
        }
        return manifest != null && table != null ? (manifest, table) : null;
    }

    private static byte[] Unpacked(byte[] data, int maxBytes) {
        if (data.Length < 2 || data[0] != 0x1F || data[1] != 0x8B) return data;
        using var source = new GZipStream(new MemoryStream(data), CompressionMode.Decompress);
        using var output = new MemoryStream();
        byte[] buffer = new byte[81920];
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) > 0) {
            if (output.Length + read > maxBytes) throw new InvalidDataException("the app files are too large");
            output.Write(buffer, 0, read);
        }
        return output.ToArray();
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
