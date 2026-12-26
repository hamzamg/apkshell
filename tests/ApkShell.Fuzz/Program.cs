using System.Diagnostics;
using System.Drawing;
using System.IO.Compression;
using ApkShell;
using ApkShell.Core.Tests;

// Usage: fuzz <seconds> <seed> <workdir> <sample>...; reads every mutated file like Explorer would.
int seconds = int.Parse(args[0]);
int seed = int.Parse(args[1]);
string work = Path.GetFullPath(args[2]);
string findings = Path.Combine(work, "findings");
Directory.CreateDirectory(findings);
var samples = args.Skip(3).Select(p => (Ext: Path.GetExtension(p), Bytes: File.ReadAllBytes(p))).ToList();
samples.Add((".xapk", Wrap(samples.First(s => s.Ext == ".apk").Bytes, "base.apk", "manifest.json", "{\"split_apks\":[{\"file\":\"base.apk\",\"id\":\"base\"}]}")));
samples.Add((".apks", Wrap(samples.First(s => s.Ext == ".apk").Bytes, "splits/base-master.apk", "toc.pb", "")));

var random = new Random(seed);
var stopwatch = Stopwatch.StartNew();
string current = Path.Combine(work, "current");
long runs = 0, slow = 0;
var errors = new Dictionary<string, int>();
while (stopwatch.Elapsed.TotalSeconds < seconds) {
    bool fanOut = random.Next(8) == 0;
    var sample = fanOut ? FanOut(random) : samples[random.Next(samples.Count)];
    byte[] input = fanOut ? sample.Bytes : random.Next(3) == 0 ? MutateBytes(sample.Bytes, random) : MutateEntry(sample.Bytes, random);
    string path = current + sample.Ext;
    if (!TryWrite(path, input)) continue;
    var timer = Stopwatch.StartNew();
    string outcome = Exercise(path);
    timer.Stop();
    if (!TryDelete(path) && !TryDeleteLater(path)) {
        // a reader kept the file open after it failed: Explorer would hold a lock on the user's file
        GC.Collect();
        GC.WaitForPendingFinalizers();
        outcome = "LEAK " + outcome;
        File.Copy(path, Path.Combine(findings, $"leak-{runs}{sample.Ext}"), true);
        TryDelete(path);
    }
    errors[outcome] = errors.GetValueOrDefault(outcome) + 1;
    if (timer.ElapsedMilliseconds > 2000) {
        slow++;
        File.Copy(path, Path.Combine(findings, $"slow-{timer.ElapsedMilliseconds}ms-{runs}{sample.Ext}"), true);
    }
    runs++;
}
Console.WriteLine($"runs={runs} slow={slow} seconds={seconds} seed={seed} workingSetMB={Environment.WorkingSet >> 20}");
foreach (var (key, count) in errors.OrderByDescending(e => e.Value)) Console.WriteLine($"  {count,7} {key}");
return slow == 0 && !errors.Keys.Any(k => k.StartsWith("LEAK", StringComparison.Ordinal)) ? 0 : 1;

// Valid containers whose parts name each other many times: small files that ask for much work.
static (string Ext, byte[] Bytes) FanOut(Random random) => random.Next(9) switch {
    0 => (".apk", FanOutPackages.ResourcePackage(random.Next(1, 9), random.Next(1, 40))),
    1 => (".apk", FanOutPackages.LayerPackage(".apk", random.Next(1, 9), random.Next(1, 9))),
    2 => (".aab", FanOutPackages.LayerPackage(".aab", random.Next(1, 9), random.Next(1, 9))),
    3 => (".aab", FanOutPackages.BundlePackage(random.Next(1, 17), (uint)random.Next(1, 12))),
    4 => (".ipa", FanOutPackages.PlistPackage(random.Next(1, 40))),
    5 => (".ipa", FanOutPackages.NestedTextPackage(random.Next(1, 200000))),
    6 => (".apk", FanOutPackages.RepeatedNamePackage(random.Next(1, 2000000), random.Next(1, 5000))),
    7 => (".apks", FanOutPackages.Stored(("base.apk", FanOutPackages.RepeatedNamePackage(random.Next(1, 100), random.Next(1, 50))))),
    _ => (".hap", FanOutPackages.PermissionPackage(random.Next(1, 40000))),
};

// antivirus can hold a fresh file for a moment; such a run is skipped, not counted
static bool TryWrite(string path, byte[] data) {
    for (int attempt = 0; attempt < 20; attempt++) {
        try {
            File.WriteAllBytes(path, data);
            return true;
        } catch (IOException) {
            Thread.Sleep(50);
        }
    }
    return false;
}

static bool TryDeleteLater(string path) {
    Thread.Sleep(200);
    return TryDelete(path);
}

static bool TryDelete(string path) {
    try {
        File.Delete(path);
        return true;
    } catch (IOException) {
        return false;
    }
}

static string Exercise(string path) {
    try {
        using IPackageReader reader = PackageReaderFactory.Create(path);
        _ = reader.AppName + reader.PackageName + reader.Version + reader.Revision + reader.Publisher;
        _ = reader.MinSdk + reader.TargetSdk + reader.Packer + reader.IconEntryPath + reader.Verdict;
        using Bitmap? icon = reader.getIcon(new Size(256, 256));
        return "ok";
    } catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException or AccessViolationException)) {
        return ex.GetType().Name + " " + Where(ex) + (ex is EntryPointNotFoundException or NullReferenceException ? " :: " + ex.Message + " :: " + (ex.StackTrace ?? "").Replace("\n", " / ") : "");
    }
}

static string Where(Exception ex) {
    string frame = (ex.StackTrace ?? "").Split('\n').FirstOrDefault(l => l.Contains("ApkShell", StringComparison.Ordinal) || l.Contains("ApkQuickReader", StringComparison.Ordinal)) ?? "";
    return frame.Trim();
}

static byte[] MutateBytes(byte[] source, Random random) {
    byte[] data = (byte[])source.Clone();
    int count = 1 + random.Next(16);
    for (int i = 0; i < count && data.Length > 0; i++) {
        int at = random.Next(data.Length);
        switch (random.Next(4)) {
            case 0: data[at] ^= (byte)(1 << random.Next(8)); break;
            case 1: data[at] = (byte)random.Next(256); break;
            case 2: data[at] = random.Next(2) == 0 ? (byte)0xFF : (byte)0; break;
            default: if (at + 4 <= data.Length) BitConverter.TryWriteBytes(data.AsSpan(at), random.Next(2) == 0 ? int.MaxValue : -1); break;
        }
    }
    if (random.Next(10) == 0) Array.Resize(ref data, random.Next(data.Length + 1));
    return data;
}

// Rewrites the zip with one entry mutated, so parsers see bad data behind a valid container.
static byte[] MutateEntry(byte[] source, Random random) {
    try {
        using var input = new ZipArchive(new MemoryStream(source), ZipArchiveMode.Read);
        var entries = input.Entries.Where(e => e.Length > 0 && e.Length < 4 << 20).ToList();
        if (entries.Count == 0) return MutateBytes(source, random);
        ZipArchiveEntry target = entries[random.Next(entries.Count)];
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true)) {
            foreach (ZipArchiveEntry entry in input.Entries) {
                using var buffer = new MemoryStream();
                using (Stream s = entry.Open()) s.CopyTo(buffer);
                byte[] bytes = buffer.ToArray();
                if (entry == target) {
                    bytes = entry.FullName.EndsWith(".apk", StringComparison.OrdinalIgnoreCase) && random.Next(2) == 0
                        ? MutateEntry(bytes, random) : MutateBytes(bytes, random);
                }
                using Stream w = zip.CreateEntry(entry.FullName, CompressionLevel.Fastest).Open();
                w.Write(bytes);
            }
        }
        return output.ToArray();
    } catch (InvalidDataException) {
        return MutateBytes(source, random);
    }
}

static byte[] Wrap(byte[] apk, string apkName, string extraName, string extra) {
    using var output = new MemoryStream();
    using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true)) {
        using (Stream s = zip.CreateEntry(apkName).Open()) s.Write(apk);
        using var w = new StreamWriter(zip.CreateEntry(extraName).Open());
        w.Write(extra);
    }
    return output.ToArray();
}
