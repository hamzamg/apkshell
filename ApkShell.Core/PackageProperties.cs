#nullable enable
using System;
using System.Collections.Generic;

namespace ApkShell {
    // Windows property keys the property handler fills, so Explorer can show and sort them as columns.
    public readonly record struct ShellPropertyKey(Guid FormatId, uint PropertyId, string CanonicalName);

    public static class PackageProperties {
        private static readonly Guid SummaryInformation = new("F29F85E0-4FF9-1068-AB91-08002B27B3D9");
        private static readonly Guid DocumentSummary = new("D5CDD502-2E9C-101B-9397-08002B2CF9AE");
        private static readonly Guid VersionInformation = new("0CEF7D53-FA64-11D1-A203-0000F81FEDEE");

        // System properties with a built-in schema; custom ones would need an HKLM registration.
        public static readonly ShellPropertyKey Title = new(SummaryInformation, 2, "System.Title");
        public static readonly ShellPropertyKey Subject = new(SummaryInformation, 3, "System.Subject");
        public static readonly ShellPropertyKey Company = new(DocumentSummary, 15, "System.Company");
        public static readonly ShellPropertyKey FileVersion = new(VersionInformation, 4, "System.FileVersion");
        public static readonly ShellPropertyKey ProductName = new(VersionInformation, 7, "System.Software.ProductName");
        public static readonly ShellPropertyKey ProductVersion = new(VersionInformation, 8, "System.Software.ProductVersion");

        // App name as Title and Product name, package id as Subject, version as File and Product version.
        public static IReadOnlyList<(ShellPropertyKey Key, string Value)> Read(IPackageReader reader) {
            var values = new List<(ShellPropertyKey, string)>();
            void Add(ShellPropertyKey key, string? value) {
                if (!string.IsNullOrWhiteSpace(value)) values.Add((key, value!.Trim()));
            }
            string? name = Safe(() => reader.AppName);
            Add(Title, name);
            Add(ProductName, name);
            Add(Subject, Safe(() => reader.PackageName));
            string? version = Safe(() => reader.Version);
            Add(FileVersion, version);
            Add(ProductVersion, version);
            Add(Company, Safe(() => reader.Publisher));
            return values;
        }

        // One unreadable field must not hide the others.
        private static string? Safe(Func<string> read) {
            try {
                return read();
            } catch (Exception ex) when (ex is not OutOfMemoryException) {
                return null;
            }
        }
    }
}
