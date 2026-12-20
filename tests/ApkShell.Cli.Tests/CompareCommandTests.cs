using System.CommandLine;
using System.IO.Compression;
using System.Text;
using ApkShell.Cli;
using NUnit.Framework;

namespace ApkShell.Cli.Tests;

[TestFixture]
[NonParallelizable]
public class CompareCommandTests {
    private string _dir = "";

    [SetUp]
    public void SetUp() => _dir = Directory.CreateTempSubdirectory("apkshell-compare-").FullName;

    [TearDown]
    public void TearDown() => Directory.Delete(_dir, true);

    private string Hap(string name, string version, string permission) {
        string path = Path.Combine(_dir, name);
        using ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using (var writer = new StreamWriter(zip.CreateEntry("module.json").Open(), Encoding.UTF8)) {
            writer.Write("{\"app\":{\"bundleName\":\"com.example.c\",\"label\":\"C\",\"versionName\":\"" + version +
                "\"},\"module\":{\"requestPermissions\":[{\"name\":\"" + permission + "\"}]}}");
        }
        return path;
    }

    private static (int Exit, string Output) Run(params string[] args) {
        RootCommand root = new();
        foreach (Command command in PackageCommands.All()) root.Subcommands.Add(command);
        TextWriter saved = Console.Out;
        var output = new StringWriter();
        Console.SetOut(output);
        try {
            int exit = root.Parse(args).Invoke();
            return (exit, output.ToString());
        } finally {
            Console.SetOut(saved);
        }
    }

    [Test]
    public void CompareShowsChangedFactsAndPermissions() {
        string left = Hap("a.hap", "1.0", "ohos.permission.INTERNET");
        string right = Hap("b.hap", "2.0", "ohos.permission.CAMERA");
        var (exit, output) = Run("compare", left, right);
        Assert.That(exit, Is.EqualTo(0));
        Assert.That(output, Does.Contain("* version    1.0 -> 2.0"));
        Assert.That(output, Does.Not.Contain("package"));
        Assert.That(output, Does.Contain("added      1").And.Contain("  ohos.permission.CAMERA"));
        Assert.That(output, Does.Contain("removed    1").And.Contain("  ohos.permission.INTERNET"));
        Assert.That(output, Does.Not.Contain("warning"));
    }

    [Test]
    public void InfoListsPermissionsOnRequest() {
        string hap = Hap("c.hap", "1.0", "ohos.permission.INTERNET");
        var (exit, output) = Run("info", hap, "--permissions");
        Assert.That(exit, Is.EqualTo(0));
        Assert.That(output, Does.Contain("permissions 1"));
        Assert.That(output, Does.Contain("  ohos.permission.INTERNET"));
    }

    [Test]
    public void CompareReportsAnUnreadableFile() {
        string good = Hap("d.hap", "1.0", "ohos.permission.INTERNET");
        string bad = Path.Combine(_dir, "bad.hap");
        File.WriteAllText(bad, "not a zip");
        TextWriter saved = Console.Error;
        var errors = new StringWriter();
        Console.SetError(errors);
        try {
            var (exit, _) = Run("compare", bad, good);
            Assert.That(exit, Is.EqualTo(1));
        } finally {
            Console.SetError(saved);
        }
        Assert.That(errors.ToString(), Does.StartWith("error: "));
    }
}