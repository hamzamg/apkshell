using ApkShellext2.Cli;
using NUnit.Framework;

namespace ApkShellext2.Cli.Tests;

[TestFixture]
public class RepairTests {
    [Test]
    public void OnlyExplorerCacheDatabasesAreSelected() {
        string folder = Directory.CreateTempSubdirectory("repair-test-").FullName;
        try {
            foreach (string name in new[] { "thumbcache_256.db", "iconcache_32.db", "ExplorerStartupLog.etl", "other.db", "thumbcache_idx.txt" }) {
                File.WriteAllText(Path.Combine(folder, name), "");
            }
            Directory.CreateDirectory(Path.Combine(folder, "sub"));
            File.WriteAllText(Path.Combine(folder, "sub", "thumbcache_1.db"), "");
            Assert.That(Repair.CacheFiles(folder).Select(Path.GetFileName).Order(),
                Is.EqualTo(new[] { "iconcache_32.db", "thumbcache_256.db" }));
        } finally {
            Directory.Delete(folder, true);
        }
    }

    [Test]
    public void AnUnknownClassIsReportedAsNotRegistered() {
        Assert.That(Repair.State("{00000000-0000-0000-0000-00000000ABCD}"), Is.EqualTo("not registered"));
    }
}
