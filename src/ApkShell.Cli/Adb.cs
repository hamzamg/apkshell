using System.Diagnostics;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace ApkShell.Cli;

// Finds adb.exe from the Android SDK platform-tools; this tool never downloads it.
internal static class AdbLocator {
    public static string? Find(string? explicitPath, Func<string, string?> env, Func<string, bool> exists) {
        if (!string.IsNullOrEmpty(explicitPath)) return exists(explicitPath) ? explicitPath : null;
        var candidates = new List<string>();
        foreach (string name in new[] { "ANDROID_HOME", "ANDROID_SDK_ROOT" }) {
            string? root = env(name);
            if (!string.IsNullOrEmpty(root)) candidates.Add(Path.Combine(root, "platform-tools", "adb.exe"));
        }
        string? local = env("LOCALAPPDATA");
        if (!string.IsNullOrEmpty(local)) candidates.Add(Path.Combine(local, "Android", "Sdk", "platform-tools", "adb.exe"));
        foreach (string dir in (env("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) {
            candidates.Add(Path.Combine(dir, "adb.exe"));
        }
        return candidates.FirstOrDefault(exists);
    }

    public static string? Find(string? explicitPath) => Find(explicitPath, Environment.GetEnvironmentVariable, File.Exists);
}

internal sealed record AdbDevice(string Serial, string State, string Description);

// Builds adb argument lists; kept free of process calls so the rules can be tested.
internal static partial class AdbPlan {
    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z0-9_]+)+$")]
    private static partial Regex PackagePattern();

    public static bool IsPackageName(string value) => value.Length <= 255 && PackagePattern().IsMatch(value);

    public static List<string> Prefix(string? serial) => string.IsNullOrEmpty(serial) ? [] : ["-s", serial];

    public static List<string> Install(string? serial, IReadOnlyList<string> apks, bool replace, bool downgrade) {
        if (apks.Count == 0) throw new ArgumentException("nothing to install");
        List<string> args = Prefix(serial);
        args.Add(apks.Count == 1 ? "install" : "install-multiple");
        if (replace) args.Add("-r");
        if (downgrade) args.Add("-d");
        args.AddRange(apks);
        return args;
    }

    public static List<string> Uninstall(string? serial, string package) {
        if (!IsPackageName(package)) throw new ArgumentException("not a package name: " + package);
        List<string> args = Prefix(serial);
        args.Add("uninstall");
        args.Add(package);
        return args;
    }

    public static List<string> PackagePaths(string? serial, string package) {
        if (!IsPackageName(package)) throw new ArgumentException("not a package name: " + package);
        List<string> args = Prefix(serial);
        args.AddRange(["shell", "pm", "path", package]);
        return args;
    }

    public static List<string> ParsePackagePaths(string output) =>
        output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => l.StartsWith("package:", StringComparison.Ordinal) && l.EndsWith(".apk", StringComparison.Ordinal))
            .Select(l => l["package:".Length..])
            .Where(p => p.StartsWith('/') && !p.Contains("..", StringComparison.Ordinal))
            .ToList();

    public static List<AdbDevice> ParseDevices(string output) {
        var devices = new List<AdbDevice>();
        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) {
            if (line.StartsWith("List of devices", StringComparison.Ordinal) || line.StartsWith('*')) continue;
            string[] parts = line.Split((char[]?)null, 3, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2) devices.Add(new AdbDevice(parts[0], parts[1], parts.Length > 2 ? parts[2] : ""));
        }
        return devices;
    }

    // A large app has some hundred splits; adb gets one argument for each.
    internal const int MaxSplits = 1000;

    // Copies the installable splits of an XAPK/APKS/APKM; standalone APKs for old Android are skipped.
    public static List<string> ExtractSplits(string container, string folder, long maxBytes = 8L << 30) {
        using ZipArchive zip = ZipFile.OpenRead(container);
        var entries = zip.Entries
            .Where(e => e.FullName.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
            .Where(e => !e.FullName.StartsWith("standalones/", StringComparison.OrdinalIgnoreCase))
            .Where(e => !e.FullName.StartsWith("universal", StringComparison.OrdinalIgnoreCase) || zip.Entries.Count(x => x.FullName.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) == 1)
            .ToList();
        if (entries.Count == 0) throw new InvalidDataException("no APK inside " + Path.GetFileName(container) + " (an encrypted APKM cannot be installed)");
        if (entries.Count > MaxSplits) throw new InvalidDataException("the container has " + entries.Count + " APK files");
        long total = entries.Sum(e => e.Length);
        if (total > maxBytes) throw new InvalidDataException("the splits are larger than " + (maxBytes >> 20) + " MB");
        var written = new List<string>();
        int index = 0;
        foreach (ZipArchiveEntry entry in entries) {
            string name = (index++).ToString("D3") + "-" + string.Concat(Path.GetFileName(entry.FullName).Split(Path.GetInvalidFileNameChars()));
            string target = Path.Combine(folder, name);
            using (Stream source = entry.Open())
            using (FileStream output = File.Create(target)) {
                CopyBounded(source, output, entry.Length);
            }
            written.Add(target);
        }
        return written;
    }

    // A copy that is still in use must not hide the result of the install; Windows clears it later.
    public static void DeleteFolder(string folder) {
        try {
            Directory.Delete(folder, true);
        } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
        }
    }

    private static void CopyBounded(Stream source, Stream output, long declared) {
        byte[] buffer = new byte[81920];
        long copied = 0;
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) > 0) {
            copied += read;
            if (copied > declared) throw new InvalidDataException("an entry is larger than its header says");
            output.Write(buffer, 0, read);
        }
    }
}

// Runs adb with an argument list, so paths and names never pass through a shell.
internal sealed class AdbRunner(string adbPath) {
    // Long enough for a large install, short enough that a missing device does not hang forever.
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(10);

    public (int Exit, string Output, string Error) Run(IEnumerable<string> args, bool echo) {
        using Process process = Process.Start(StartInfo(args, echo)) ?? throw new InvalidOperationException("adb did not start");
        // Both pipes drain at once, so a full stderr cannot block adb.
        Task<string> output = echo ? Task.FromResult("") : process.StandardOutput.ReadToEndAsync();
        Task<string> error = echo ? Task.FromResult("") : process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(Timeout)) {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("adb did not finish within " + Timeout.TotalMinutes + " minutes");
        }
        return (process.ExitCode, output.Result, error.Result);
    }

    // Returns what adb wrote as bytes, or null when it failed, sent too much or took too long.
    public async Task<byte[]?> RunBinaryAsync(IEnumerable<string> args, int maxBytes, CancellationToken cancel) {
        using Process process = Process.Start(StartInfo(args, echo: false)) ?? throw new InvalidOperationException("adb did not start");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromMinutes(1));
        try {
            Task<string> error = process.StandardError.ReadToEndAsync(limit.Token);
            using var data = new MemoryStream();
            byte[] buffer = new byte[81920];
            int read;
            while ((read = await process.StandardOutput.BaseStream.ReadAsync(buffer, limit.Token)) > 0) {
                if (data.Length + read > maxBytes) {
                    limit.Cancel();
                    return null;
                }
                data.Write(buffer, 0, read);
            }
            await error;
            await process.WaitForExitAsync(limit.Token);
            return process.ExitCode == 0 ? data.ToArray() : null;
        } catch (OperationCanceledException) {
            return null;
        } finally {
            if (!process.HasExited) process.Kill();
        }
    }

    // Without CreateNoWindow, Windows opens a terminal for adb when the app has no console of its own.
    internal ProcessStartInfo StartInfo(IEnumerable<string> args, bool echo) {
        var info = new ProcessStartInfo(adbPath) {
            RedirectStandardOutput = !echo, RedirectStandardError = !echo, UseShellExecute = false, CreateNoWindow = !echo,
        };
        foreach (string arg in args) info.ArgumentList.Add(arg);
        return info;
    }
}
