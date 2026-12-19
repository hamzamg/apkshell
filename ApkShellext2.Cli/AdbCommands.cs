using System.CommandLine;
using ApkShellext2;

namespace ApkShellext2.Cli;

// The adb command group; every call goes to the device the user names or to the only one attached.
internal static class AdbCommands {
    public static Command Build() {
        Option<string?> adbPath = new("--adb") { Description = "Path to adb.exe", Recursive = true };
        Option<string?> serial = new("--serial", "-s") { Description = "Device serial from 'adb devices'", Recursive = true };
        Command adb = new("adb", "Installs, removes and copies apps through adb") { adbPath, serial };
        adb.Subcommands.Add(Devices(adbPath));
        adb.Subcommands.Add(Install(adbPath, serial));
        adb.Subcommands.Add(Uninstall(adbPath, serial));
        adb.Subcommands.Add(Pull(adbPath, serial));
        return adb;
    }

    private static AdbRunner? Runner(ParseResult result, Option<string?> adbPath) {
        string? path = AdbLocator.Find(result.GetValue(adbPath));
        if (path == null) {
            Console.Error.WriteLine("adb.exe was not found. Install the Android SDK platform-tools, or pass --adb <path>.");
            return null;
        }
        return new AdbRunner(path);
    }

    private static Command Devices(Option<string?> adbPath) {
        Command command = new("devices", "Lists attached devices and emulators");
        command.SetAction(result => {
            AdbRunner? runner = Runner(result, adbPath);
            if (runner == null) return 3;
            var (exit, output, error) = runner.Run(["devices", "-l"], echo: false);
            if (exit != 0) {
                Console.Error.Write(error);
                return exit;
            }
            List<AdbDevice> devices = AdbPlan.ParseDevices(output);
            if (devices.Count == 0) Console.Out.WriteLine("No devices attached.");
            foreach (AdbDevice d in devices) Console.Out.WriteLine($"{d.Serial,-24} {d.State,-12} {d.Description}");
            return 0;
        });
        return command;
    }

    private static Command Install(Option<string?> adbPath, Option<string?> serial) {
        Argument<FileInfo> file = new("file") { Description = "APK, XAPK, APKS or APKM" };
        Option<bool> replace = new("--replace", "-r") { Description = "Keep data and replace an installed app" };
        Option<bool> downgrade = new("--downgrade", "-d") { Description = "Allow a lower version code" };
        Command command = new("install", "Installs a package, with its splits") { file, replace, downgrade };
        command.SetAction(result => {
            AdbRunner? runner = Runner(result, adbPath);
            if (runner == null) return 3;
            string path = result.GetValue(file)!.FullName;
            string extension = Path.GetExtension(path).ToLowerInvariant();
            string? temp = null;
            try {
                List<string> apks;
                if (AdbPlan.SplitContainers.Contains(extension)) {
                    temp = Directory.CreateTempSubdirectory("apkshellext-").FullName;
                    apks = AdbPlan.ExtractSplits(path, temp);
                    Console.Error.WriteLine($"{apks.Count} APK(s) from {Path.GetFileName(path)}");
                } else if (extension == ".apk") {
                    apks = [path];
                } else {
                    Console.Error.WriteLine("adb can only install .apk, .xapk, .apks and .apkm files");
                    return 2;
                }
                var args = AdbPlan.Install(result.GetValue(serial), apks, result.GetValue(replace), result.GetValue(downgrade));
                return runner.Run(args, echo: true).Exit;
            } finally {
                if (temp != null) Directory.Delete(temp, recursive: true);
            }
        });
        return command;
    }

    private static Command Uninstall(Option<string?> adbPath, Option<string?> serial) {
        Argument<string> target = new("target") { Description = "Package name, or a package file to read it from" };
        Option<bool> yes = new("--yes") { Description = "Do not ask before removing the app and its data" };
        Command command = new("uninstall", "Removes an app from the device") { target, yes };
        command.SetAction(result => {
            AdbRunner? runner = Runner(result, adbPath);
            if (runner == null) return 3;
            string value = result.GetValue(target)!;
            string package = File.Exists(value) ? ReadPackage(value) : value;
            if (!AdbPlan.IsPackageName(package)) {
                Console.Error.WriteLine("Not a package name: " + package);
                return 2;
            }
            if (!result.GetValue(yes)) {
                if (Console.IsInputRedirected) {
                    Console.Error.WriteLine("Pass --yes to remove " + package + " without a prompt.");
                    return 2;
                }
                Console.Error.Write($"Remove {package} and its data from the device? [y/N] ");
                if (!string.Equals(Console.ReadLine()?.Trim(), "y", StringComparison.OrdinalIgnoreCase)) return 1;
            }
            return runner.Run(AdbPlan.Uninstall(result.GetValue(serial), package), echo: true).Exit;
        });
        return command;
    }

    private static Command Pull(Option<string?> adbPath, Option<string?> serial) {
        Argument<string> package = new("package") { Description = "Package name installed on the device" };
        Option<DirectoryInfo> output = new("--output", "-o") { Description = "Folder for the APK files", DefaultValueFactory = _ => new DirectoryInfo(".") };
        Command command = new("pull", "Copies an installed app's APK files from the device") { package, output };
        command.SetAction(result => {
            AdbRunner? runner = Runner(result, adbPath);
            if (runner == null) return 3;
            string name = result.GetValue(package)!;
            if (!AdbPlan.IsPackageName(name)) {
                Console.Error.WriteLine("Not a package name: " + name);
                return 2;
            }
            string? s = result.GetValue(serial);
            var (exit, text, error) = runner.Run(AdbPlan.PackagePaths(s, name), echo: false);
            List<string> remote = AdbPlan.ParsePackagePaths(text);
            if (exit != 0 || remote.Count == 0) {
                Console.Error.WriteLine("The device has no package " + name + ". " + error.Trim());
                return 1;
            }
            string folder = result.GetValue(output)!.FullName;
            if (remote.Count > 1) folder = Path.Combine(folder, name);
            Directory.CreateDirectory(folder);
            foreach (string path in remote) {
                string local = Path.Combine(folder, remote.Count == 1 ? name + ".apk" : Path.GetFileName(path));
                List<string> args = AdbPlan.Prefix(s);
                args.AddRange(["pull", path, local]);
                int code = runner.Run(args, echo: true).Exit;
                if (code != 0) return code;
            }
            return 0;
        });
        return command;
    }

    private static string ReadPackage(string path) {
        using IPackageReader reader = PackageReaderFactory.Create(path);
        return reader.PackageName ?? "";
    }
}
