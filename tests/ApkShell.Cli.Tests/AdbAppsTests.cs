using System.IO.Compression;
using NUnit.Framework;

namespace ApkShell.Cli.Tests;

[TestFixture]
public class AdbAppsTests {
    private const string ApkPath = "/data/app/~~wgHLppGVEyt8Lv2G103NQQ==/com.example.app-rvKrRgbh34ULZR7G8OBySg==/base.apk";

    [Test]
    public void ParsesPackagesWhosePathsHoldEqualsSigns() {
        List<AdbApp> apps = AdbPlan.ParsePackages($"package:{ApkPath}=com.example.app versionCode:42\r\npackage:/system/app/A/A.apk=com.a.b\r\nnoise\n");
        Assert.That(apps, Is.EqualTo(new[] { new AdbApp("com.example.app", "42", ApkPath), new AdbApp("com.a.b", "", "/system/app/A/A.apk") }));
    }

    [Test]
    public void ListsUserOrSystemPackagesOfTheChosenDevice() {
        Assert.That(string.Join(' ', AdbPlan.ListPackages("S1", system: false)), Is.EqualTo("-s S1 shell pm list packages -f -3 --show-versioncode"));
        Assert.That(AdbPlan.ListPackages(null, system: true, versions: false), Does.Contain("-s").And.Not.Contain("--show-versioncode"));
    }

    [TestCase("com.a.b; reboot")]
    [TestCase("$(reboot)")]
    public void RefusesAPackageNameTheDeviceShellWouldRun(string name) {
        Assert.Throws<ArgumentException>(() => AdbPlan.Launch(null, name));
        Assert.Throws<ArgumentException>(() => AdbPlan.ClearData(null, name));
        Assert.Throws<ArgumentException>(() => AdbPlan.ForceStop(null, name));
        Assert.Throws<ArgumentException>(() => AdbPlan.OpenSettings(null, name));
        Assert.Throws<ArgumentException>(() => AdbPlan.Dump(null, name));
    }

    [TestCase(ApkPath, true)]
    [TestCase("/data/app/a b.apk", false)]
    [TestCase("/data/app/a;reboot.apk", false)]
    [TestCase("/data/../a.apk", false)]
    [TestCase("data/a.apk", false)]
    public void AcceptsOnlyPlainDevicePaths(string path, bool ok) {
        Assert.That(AdbPlan.IsDevicePath(path), Is.EqualTo(ok));
        if (!ok) Assert.Throws<ArgumentException>(() => AdbPlan.ReadNameParts(null, path));
    }

    [Test]
    public void ReadsTheInstalledVersionNotTheFactoryOne() {
        const string dump = """
            Packages:
              Package [com.a.b] (1f):
                versionCode=264909700 minSdk=23 targetSdk=36
                versionName=2.26.49 beta
                firstInstallTime=2023-07-01 19:46:33
                lastUpdateTime=2026-12-20 08:13:20
                installerPackageName=com.android.vending
            Hidden system packages:
              Package [com.a.b] (2f):
                versionName=1.0
            """;
        Assert.That(AdbPlan.ParseInfo(dump, "com.a.b"), Is.EqualTo(new AdbAppInfo(
            "2.26.49 beta", "264909700", "23", "36", "2023-07-01 19:46:33", "2026-12-20 08:13:20", "com.android.vending")));
        Assert.That(AdbPlan.ParseInfo(dump, "com.other.app").VersionName, Is.Empty);
    }

    [TestCase(0, "Success", true)]
    [TestCase(0, "Failed", false)]
    [TestCase(1, "Success", false)]
    [TestCase(0, "Failure [DELETE_FAILED_INTERNAL_ERROR]", false)]
    [TestCase(0, "java.lang.SecurityException: no", false)]
    [TestCase(0, "** No activities found to run, monkey aborted.", false)]
    public void ReadsAFailureFromTheTextToo(int exit, string output, bool ok) => Assert.That(AdbPlan.Succeeded(exit, output), Is.EqualTo(ok));

    [Test]
    public void AddsUpFileSizes() => Assert.That(AdbPlan.SumSizes("10\r\n32\r\nstat: error\r\n"), Is.EqualTo(42));

    [Test]
    public void SplitsTheTwoFilesAndPacksThemAgain() {
        byte[] manifest = [3, 0, 8, 0, 9, 0, 0, 0, 1], table = [2, 0, 12, 0, 10, 0, 0, 0, 7, 8];
        var parts = AdbPlan.SplitNameParts([.. table, .. manifest]);
        Assert.That(parts, Is.Not.Null);
        using var zip = new ZipArchive(new MemoryStream(AdbPlan.BuildNameApk(parts!.Value.Manifest, parts.Value.Table)));
        Assert.That(zip.GetEntry("AndroidManifest.xml")!.Length, Is.EqualTo(9));
        Assert.That(zip.GetEntry("resources.arsc")!.Length, Is.EqualTo(10));
    }

    [Test]
    public void RefusesIncompleteOrFalseSizes() {
        Assert.That(AdbPlan.SplitNameParts([3, 0, 8, 0, 255, 255, 255, 255]), Is.Null);
        Assert.That(AdbPlan.SplitNameParts([3, 0, 8, 0, 0, 0, 0, 0]), Is.Null);
        Assert.That(AdbPlan.SplitNameParts([]), Is.Null);
    }
}
