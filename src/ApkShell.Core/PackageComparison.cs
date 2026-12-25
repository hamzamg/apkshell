#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ApkShell {
    // Invariant facts and permissions of one package, for the CLI and for comparisons.
    public sealed record PackageSummary(string Path, IReadOnlyList<(string Key, string Value)> Facts,
        IReadOnlyList<PackagePermission> Permissions) {
        public static readonly string[] FactKeys = {
            "type", "name", "package", "version", "revision", "publisher", "minSdk", "targetSdk",
            "debuggable", "packer", "verdict", "size",
        };

        public string Fact(string key) => Facts.FirstOrDefault(f => f.Key == key).Value ?? "";

        public static PackageSummary Load(string path) {
            using IPackageReader reader = PackageReaderFactory.Create(path);
            var facts = new List<(string, string)> {
                ("type", reader.Type.ToString()),
                ("name", reader.AppName ?? ""),
                ("package", reader.PackageName ?? ""),
                ("version", reader.Version ?? ""),
                ("revision", reader.Revision ?? ""),
                ("publisher", reader.Publisher ?? ""),
                ("minSdk", reader.MinSdk ?? ""),
                ("targetSdk", reader.TargetSdk ?? ""),
                ("debuggable", reader.Debuggable?.ToString() ?? ""),
                ("packer", reader.Packer ?? ""),
                ("verdict", reader.Verdict.ToString()),
                ("size", new FileInfo(path).Length.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            };
            return new PackageSummary(path, facts, AndroidPermissions.Read(reader));
        }
    }

    public sealed record FactDifference(string Key, string Left, string Right) {
        public bool Same => string.Equals(Left, Right, StringComparison.Ordinal);
    }

    // What differs between two packages: every fact side by side, and the permission changes.
    public sealed record PackageComparison(IReadOnlyList<FactDifference> Facts,
        IReadOnlyList<PackagePermission> Added, IReadOnlyList<PackagePermission> Removed,
        IReadOnlyList<PackagePermission> Kept) {
        public bool SamePackage => Facts.First(f => f.Key == "package").Same;

        public static PackageComparison Compare(PackageSummary left, PackageSummary right) {
            var facts = PackageSummary.FactKeys.Select(k => new FactDifference(k, left.Fact(k), right.Fact(k))).ToList();
            var leftNames = new HashSet<string>(left.Permissions.Select(p => p.Name), StringComparer.Ordinal);
            var rightNames = new HashSet<string>(right.Permissions.Select(p => p.Name), StringComparer.Ordinal);
            return new PackageComparison(facts,
                right.Permissions.Where(p => !leftNames.Contains(p.Name)).ToList(),
                left.Permissions.Where(p => !rightNames.Contains(p.Name)).ToList(),
                right.Permissions.Where(p => leftNames.Contains(p.Name)).ToList());
        }

        public static PackageComparison Compare(string left, string right) =>
            Compare(PackageSummary.Load(left), PackageSummary.Load(right));
    }
}
