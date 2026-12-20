using System;
using System.Collections.Generic;
using System.IO;

namespace ApkShellext2 {
    /// <summary>Builds clipboard text: one line per file, CRLF-separated, no trailing break.</summary>
    public static class PackageClipboardText {
        /// <summary>The values a copy command can offer, in the order the submenu lists them.</summary>
        public enum Field {
            FilePath,
            AppName,
            PackageName,
            Version
        }

        /// <summary>The values in menu order.</summary>
        public static readonly Field[] Fields = {
            Field.FilePath, Field.AppName, Field.PackageName, Field.Version
        };

        public const string LineBreak = "\r\n";

        /// <summary>Reads one selected file; a null reader leaves only its path.</summary>
        public static PackageClipboardEntry ReadEntry(string path, IPackageReader reader) {
            string appName = "", packageName = "", version = "";
            if (reader != null) {
                appName = reader.AppName ?? "";
                packageName = reader.PackageName ?? "";
                string number = reader.Version ?? "";
                string revision = reader.Revision ?? "";
                // Follows the CSV columns: revision in parentheses, never a lone revision without a number.
                if (number != "") {
                    version = revision != "" ? number + " (" + revision + ")" : number;
                }
            }
            return new PackageClipboardEntry(path, appName, packageName, version);
        }

        /// <summary>Joins the per-file values into the four clipboard texts.</summary>
        public static PackageClipboardTextSet Join(IEnumerable<PackageClipboardEntry> entries) {
            if (entries == null) throw new ArgumentNullException("entries");
            return new PackageClipboardTextSet(entries);
        }

        /// <summary>An unread selection: every item is offered; values are read after a pick.</summary>
        public static PackageClipboardTextSet JoinPaths(IEnumerable<string> paths) {
            return JoinPaths(paths, true);
        }

        /// <summary>Like JoinPaths for a selection with no package type; only the path applies.</summary>
        public static PackageClipboardTextSet JoinPaths(IEnumerable<string> paths, bool packageValuesOffered) {
            if (paths == null) throw new ArgumentNullException("paths");
            var entries = new List<PackageClipboardEntry>();
            foreach (string path in paths) {
                entries.Add(new PackageClipboardEntry(path, "", "", ""));
            }
            return new PackageClipboardTextSet(entries, packageValuesOffered);
        }

        /// <summary>Reads the selection with the production reader factory.</summary>
        public static string Read(Field field, IEnumerable<string> paths) {
            return Read(field, paths, null);
        }

        /// <summary>Returns one field's text; unreadable files still contribute their path.</summary>
        public static string Read(Field field, IEnumerable<string> paths, Func<string, IPackageReader> openReader) {
            if (paths == null) throw new ArgumentNullException("paths");
            Func<string, IPackageReader> create = openReader ?? PackageReaderFactory.Create;
            var entries = new List<PackageClipboardEntry>();
            foreach (string path in paths) {
                IPackageReader reader = null;
                try {
                    reader = create(path);
                    entries.Add(ReadEntry(path, reader));
                } catch (Exception) {
                    // an unsupported or unreadable file still answers the path question
                    entries.Add(ReadEntry(path, null));
                } finally {
                    if (reader != null) reader.Dispose();
                }
            }
            return Join(entries).Get(field);
        }

        /// <summary>Absolute path as in the CSV; a refused path stays as it was passed in.</summary>
        internal static string AbsolutePath(string path) {
            if (string.IsNullOrEmpty(path)) return "";
            try {
                return Path.GetFullPath(path);
            } catch (Exception) {
                return path;
            }
        }
    }

    /// <summary>One selected file's copyable values; an empty string means "not available".</summary>
    public sealed class PackageClipboardEntry {
        internal PackageClipboardEntry(string path, string appName, string packageName, string version) {
            FilePath = PackageClipboardText.AbsolutePath(path);
            AppName = appName ?? "";
            PackageName = packageName ?? "";
            Version = version ?? "";
        }

        public string FilePath { get; private set; }
        public string AppName { get; private set; }
        public string PackageName { get; private set; }
        public string Version { get; private set; }

        internal string Get(PackageClipboardText.Field field) {
            switch (field) {
                case PackageClipboardText.Field.FilePath: return FilePath;
                case PackageClipboardText.Field.AppName: return AppName;
                case PackageClipboardText.Field.PackageName: return PackageName;
                case PackageClipboardText.Field.Version: return Version;
                default: return "";
            }
        }
    }

    /// <summary>The four clipboard texts of a selection; Has decides what the submenu offers.</summary>
    public sealed class PackageClipboardTextSet {
        private readonly string filePath;
        private readonly string appName;
        private readonly string packageName;
        private readonly string version;
        private readonly bool[] offered = new bool[PackageClipboardText.Fields.Length];

        internal PackageClipboardTextSet(IEnumerable<PackageClipboardEntry> entries) {
            var filePaths = new List<string>();
            var appNames = new List<string>();
            var packageNames = new List<string>();
            var versions = new List<string>();
            foreach (PackageClipboardEntry entry in entries) {
                if (entry.FilePath != "") filePaths.Add(entry.FilePath);
                if (entry.AppName != "") appNames.Add(entry.AppName);
                if (entry.PackageName != "") packageNames.Add(entry.PackageName);
                if (entry.Version != "") versions.Add(entry.Version);
            }
            filePath = JoinLines(filePaths);
            appName = JoinLines(appNames);
            packageName = JoinLines(packageNames);
            version = JoinLines(versions);
            for (int i = 0; i < PackageClipboardText.Fields.Length; i++) {
                offered[i] = Get(PackageClipboardText.Fields[i]).Length > 0;
            }
        }

        /// <summary>An unread selection: values are offered by type and stay empty until read.</summary>
        internal PackageClipboardTextSet(IEnumerable<PackageClipboardEntry> entries, bool packageValuesOffered)
            : this(entries) {
            offered[(int)PackageClipboardText.Field.AppName] = packageValuesOffered;
            offered[(int)PackageClipboardText.Field.PackageName] = packageValuesOffered;
            offered[(int)PackageClipboardText.Field.Version] = packageValuesOffered;
        }

        public string FilePath {
            get { return filePath; }
        }

        public string AppName {
            get { return appName; }
        }

        public string PackageName {
            get { return packageName; }
        }

        public string Version {
            get { return version; }
        }

        public string Get(PackageClipboardText.Field field) {
            switch (field) {
                case PackageClipboardText.Field.FilePath: return filePath;
                case PackageClipboardText.Field.AppName: return appName;
                case PackageClipboardText.Field.PackageName: return packageName;
                case PackageClipboardText.Field.Version: return version;
                default: return "";
            }
        }

        /// <summary>True when the submenu offers this value; an unread selection uses its types.</summary>
        public bool Has(PackageClipboardText.Field field) {
            int index = (int)field;
            return index >= 0 && index < offered.Length && offered[index];
        }

        private static string JoinLines(List<string> lines) {
            return string.Join(PackageClipboardText.LineBreak, lines.ToArray());
        }
    }
}
