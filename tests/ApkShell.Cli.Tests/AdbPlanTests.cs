using System.IO.Compression;
using ApkShell.Cli;
using NUnit.Framework;

namespace ApkShell.Cli.Tests;

[TestFixture]
public class AdbPlanTests {
    [TestCase("com.example.app", true)]
    [TestCase("a.b", true)]
    [TestCase("nodot", false)]
    [TestCase("com.example;reboot", false)]
    [TestCase("com.example app", false)]
    [TestCase("1com.example", false)]
    [TestCase("com..example", false)]
    public void PackageNamesAreCheckedBeforeTheyReachTheDevice(string value, bool valid) {
        Assert.That(AdbPlan.IsPackageName(value), Is.EqualTo(valid));
    }

    [Test]
    public void OneApkUsesInstallAndSplitsUseInstallMultiple() {
        Assert.That(AdbPlan.Install(null, ["a.apk"], false, false), Is.EqualTo(new[] { "install", "a.apk" }));
        Assert.That(AdbPlan.Install("emulator-5554", ["a.apk", "b.apk"], true, true),
            Is.EqualTo(new[] { "-s", "emulator-5554", "install-multiple", "-r", "-d", "a.apk", "b.apk" }));
    }

    [Test]
    public void AdbOpensNoWindowUnlessItSharesTheConsoleOfTheCommandLineTool() {
        var hidden = new AdbRunner("adb.exe").StartInfo(["devices"], echo: false);
        Assert.That(hidden.CreateNoWindow, Is.True);
        Assert.That(hidden.UseShellExecute, Is.False);
        Assert.That(hidden.RedirectStandardOutput && hidden.RedirectStandardError, Is.True);
        Assert.That(new AdbRunner("adb.exe").StartInfo(["devices"], echo: true).CreateNoWindow, Is.False);
    }

    [Test]
    public void UninstallRefusesAnythingButAPackageName() {
        Assert.Throws<ArgumentException>(() => AdbPlan.Uninstall(null, "x; rm -rf /"));
        Assert.That(AdbPlan.Uninstall(null, "com.example.app"), Is.EqualTo(new[] { "uninstall", "com.example.app" }));
    }

    [Test]
    public void DevicesAreReadFromAdbOutput() {
        const string output = "* daemon started successfully\r\nList of devices attached\r\nemulator-5554          device product:sdk model:sdk_x86 transport_id:1\r\nR58M1234   unauthorized usb:1-1 transport_id:2\r\n\r\n";
        var devices = AdbPlan.ParseDevices(output);
        Assert.That(devices.Select(d => d.Serial), Is.EqualTo(new[] { "emulator-5554", "R58M1234" }));
        Assert.That(devices[1].State, Is.EqualTo("unauthorized"));
    }

    [Test]
    public void PackagePathsKeepOnlyAbsoluteApkPaths() {
        const string output = "package:/data/app/~~x==/com.a-1/base.apk\npackage:/data/app/~~x==/com.a-1/split_config.arm64_v8a.apk\npackage:../evil.apk\nwarning\n";
        Assert.That(AdbPlan.ParsePackagePaths(output), Is.EqualTo(new[] {
            "/data/app/~~x==/com.a-1/base.apk", "/data/app/~~x==/com.a-1/split_config.arm64_v8a.apk" }));
    }

    [Test]
    public void LocatorPrefersTheExplicitPathThenTheSdkThenPath() {
        var env = new Dictionary<string, string?> { ["ANDROID_HOME"] = @"C:\sdk", ["PATH"] = @"C:\tools;C:\other" };
        string? Get(string name) => env.TryGetValue(name, out string? v) ? v : null;
        Assert.That(AdbLocator.Find(@"D:\adb.exe", Get, p => p == @"D:\adb.exe"), Is.EqualTo(@"D:\adb.exe"));
        Assert.That(AdbLocator.Find(@"D:\missing.exe", Get, p => p != @"D:\missing.exe"), Is.Null);
        Assert.That(AdbLocator.Find(null, Get, _ => true), Is.EqualTo(@"C:\sdk\platform-tools\adb.exe"));
        Assert.That(AdbLocator.Find(null, Get, p => p == @"C:\other\adb.exe"), Is.EqualTo(@"C:\other\adb.exe"));
        Assert.That(AdbLocator.Find(null, Get, _ => false), Is.Null);
    }

    [Test]
    public void SplitsAreExtractedWithoutStandalonesOrPathsFromTheArchive() {
        string folder = Directory.CreateTempSubdirectory("cli-test-").FullName;
        try {
            string container = Path.Combine(folder, "app.apks");
            using (ZipArchive zip = ZipFile.Open(container, ZipArchiveMode.Create)) {
                Add(zip, "splits/base-master.apk", "base");
                Add(zip, "splits/base-arm64_v8a.apk", "abi");
                Add(zip, "standalones/standalone-x86.apk", "old");
                Add(zip, "../../escape.apk", "evil");
                Add(zip, "toc.pb", "toc");
            }
            string output = Directory.CreateDirectory(Path.Combine(folder, "out")).FullName;
            List<string> apks = AdbPlan.ExtractSplits(container, output);
            Assert.That(apks.Select(Path.GetFileName), Is.EqualTo(new[] { "000-base-master.apk", "001-base-arm64_v8a.apk", "002-escape.apk" }));
            Assert.That(apks.All(p => Path.GetDirectoryName(p) == output), Is.True);
            Assert.That(File.ReadAllText(apks[0]), Is.EqualTo("base"));
        } finally {
            Directory.Delete(folder, true);
        }
    }

    [Test]
    public void ContainersWithNoApkOrTooMuchDataAreRefused() {
        string folder = Directory.CreateTempSubdirectory("cli-test-").FullName;
        try {
            string empty = Path.Combine(folder, "empty.xapk");
            using (ZipArchive zip = ZipFile.Open(empty, ZipArchiveMode.Create)) Add(zip, "manifest.json", "{}");
            Assert.Throws<InvalidDataException>(() => AdbPlan.ExtractSplits(empty, folder));
            string big = Path.Combine(folder, "big.xapk");
            using (ZipArchive zip = ZipFile.Open(big, ZipArchiveMode.Create)) Add(zip, "base.apk", new string('x', 4096));
            Assert.Throws<InvalidDataException>(() => AdbPlan.ExtractSplits(big, folder, maxBytes: 1024));
            string many = Path.Combine(folder, "many.apks");
            using (ZipArchive zip = ZipFile.Open(many, ZipArchiveMode.Create))
                for (int i = 0; i <= AdbPlan.MaxSplits; i++) Add(zip, i + ".apk", "");
            Assert.Throws<InvalidDataException>(() => AdbPlan.ExtractSplits(many, folder));
        } finally {
            Directory.Delete(folder, true);
        }
    }

    private static void Add(ZipArchive zip, string name, string text) {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open());
        writer.Write(text);
    }
}
