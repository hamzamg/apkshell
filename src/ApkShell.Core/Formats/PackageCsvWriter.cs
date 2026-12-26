using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace ApkShell {
    /// <summary>Writes reader info as an Excel-friendly CSV (BOM, CRLF, RFC 4180).</summary>
    public static class PackageCsvWriter {
        /// <summary>The file name the save dialog starts with.</summary>
        public const string DefaultFileName = "apk-info.csv";

        /// <summary>Header row in column order; the order is a contract for external scripts.</summary>
        public static readonly string[] Columns = {
            "File", "Folder", "AppName", "Package", "Version", "Revision",
            "Publisher", "AppID", "Type", "MinSdk", "TargetSdk", "Debuggable", "Packer",
            "Verdict", "Evidence", "SizeBytes", "Sha256", "Xxh3", "Modified", "Status"
        };

        public const string StatusOk = "ok";
        public const string StatusUnsupported = "unsupported type";
        public const string StatusUnreadable = "unreadable";
        public const string StatusCancelled = "cancelled";
        /// <summary>Prefix of a status that names why the platform facts could not be read.</summary>
        public const string StatusErrorPrefix = "error: ";

        /// <summary>Writes the selection using the production reader factory.</summary>
        public static PackageCsvResult Write(Stream output, IEnumerable<string> paths) {
            return Write(output, paths, null, CancellationToken.None, null);
        }

        /// <summary>Writes one row per path; an unreadable path gets a status row.</summary>
        public static PackageCsvResult Write(
            Stream output,
            IEnumerable<string> paths,
            Func<string, IPackageReader> openReader,
            CancellationToken cancellationToken,
            Action<int, int> progress) {

            if (output == null) throw new ArgumentNullException("output");
            if (!output.CanWrite) throw new ArgumentException("The output stream is not writable.", "output");
            if (paths == null) throw new ArgumentNullException("paths");

            var selected = new List<string>();
            foreach (string path in paths) selected.Add(path);
            int total = selected.Count;
            Func<string, IPackageReader> create = openReader ?? PackageReaderFactory.Create;
            var result = new PackageCsvResult();

            using (var writer = new StreamWriter(output, new UTF8Encoding(true), 4096, true)) {
                writer.NewLine = "\r\n";
                WriteRecord(writer, Columns);

                foreach (string path in selected) {
                    string fullPath, folder;
                    SplitPath(path, out fullPath, out folder);
                    string fileName = SafeFileName(fullPath);
                    string appName = "", package = "", version = "", revision = "";
                    string publisher = "", appId = "", type = "";
                    string minSdk = "", targetSdk = "", debuggable = "", packer = "";
                    string verdict = "", evidence = "";
                    string size = "", modified = "";
                    string sha256 = "", xxh3 = "";
                    string status;

                    if (cancellationToken.IsCancellationRequested) {
                        status = StatusCancelled;
                        result.Cancelled = true;
                    } else {
                        FileInfo file = ReadFileInfo(path);
                        AppPackageReader.AppType appType;
                        if (!TryGetAppType(path, out appType)) {
                            status = StatusUnsupported;
                        } else {
                            type = appType.ToString();
                            if (file == null) {
                                status = StatusUnreadable;
                            } else {
                                ReadSizeAndModified(file, out size, out modified);
                                bool hashesRead = TryReadHashes(path, out sha256, out xxh3);
                                string factsError = "";
                                bool factsRead = true;
                                try {
                                    using (IPackageReader reader = create(path)) {
                                        if (reader == null)
                                            throw new InvalidOperationException("The reader factory returned no reader.");
                                        appName = reader.AppName ?? "";
                                        package = reader.PackageName ?? "";
                                        version = reader.Version ?? "";
                                        revision = reader.Revision ?? "";
                                        publisher = reader.Publisher ?? "";
                                        appId = reader.AppID ?? "";
                                        type = reader.Type.ToString();
                                        factsRead = TryReadPlatformFacts(
                                            reader, out minSdk, out targetSdk, out debuggable, out packer, out factsError);
                                        TryReadVerdict(reader, out verdict, out evidence);
                                    }
                                    if (!factsRead)
                                        status = StatusErrorPrefix + factsError;
                                    else
                                        status = hashesRead ? StatusOk : StatusUnreadable;
                                } catch (Exception) {
                                    minSdk = ""; targetSdk = ""; debuggable = ""; packer = "";
                                    status = StatusUnreadable;
                                }
                            }
                        }
                    }

                    WriteRecord(writer, new[] {
                        fileName, folder, appName, package, version, revision,
                        publisher, appId, type, minSdk, targetSdk, debuggable, packer,
                        verdict, evidence, size, sha256, xxh3, modified, status
                    });
                    result.Rows++;
                    if (status != StatusOk && status != StatusCancelled) result.Errors++;

                    if (progress != null) progress(result.Rows, total);
                    if (status == StatusCancelled) break;
                }
                writer.Flush();
            }
            return result;
        }

        private static void SplitPath(string path, out string fullPath, out string folder) {
            fullPath = path ?? "";
            folder = "";
            try {
                string full = Path.GetFullPath(path);
                fullPath = full;
                folder = Path.GetDirectoryName(full) ?? "";
            } catch (Exception) {
                // keep the raw path so the row still identifies the selection entry
            }
        }

        private static string SafeFileName(string path) {
            try {
                return Path.GetFileName(path);
            } catch (Exception) {
                return path ?? "";
            }
        }

        private static FileInfo ReadFileInfo(string path) {
            try {
                var file = new FileInfo(path);
                return file.Exists ? file : null;
            } catch (Exception) {
                return null;
            }
        }

        private static bool TryGetAppType(string path, out AppPackageReader.AppType type) {
            try {
                type = PackageReaderFactory.GetAppType(path);
                return true;
            } catch (NotSupportedException) {
                type = default(AppPackageReader.AppType);
                return false;
            } catch (ArgumentException) {
                type = default(AppPackageReader.AppType);
                return false;
            }
        }

        private static void ReadSizeAndModified(FileInfo file, out string size, out string modified) {
            size = "";
            modified = "";
            try {
                size = file.Length.ToString(CultureInfo.InvariantCulture);
            } catch (Exception) {
                // a file that disappears between the existence check and the read keeps a blank size
            }
            try {
                modified = new DateTimeOffset(file.LastWriteTime)
                    .ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
            } catch (Exception) {
                // same as the size: the row is still written
            }
        }

        private static bool TryReadHashes(string path, out string sha256, out string xxh3) {
            sha256 = "";
            xxh3 = "";
            try {
                FileHash hash = FileHasher.Compute(path);
                sha256 = hash.Sha256;
                xxh3 = hash.Xxh3;
                return true;
            } catch (Exception) {
                // a file that cannot be read keeps both hash columns blank
                return false;
            }
        }

        /// <summary>Reads platform facts; a throwing getter blanks the four columns.</summary>
        private static bool TryReadPlatformFacts(
            IPackageReader reader,
            out string minSdk, out string targetSdk, out string debuggable, out string packer,
            out string error) {
            minSdk = ""; targetSdk = ""; debuggable = ""; packer = ""; error = "";
            try {
                minSdk = reader.MinSdk ?? "";
                targetSdk = reader.TargetSdk ?? "";
                bool? flag = reader.Debuggable;
                debuggable = !flag.HasValue ? "" : (flag.Value ? "true" : "false");
                packer = reader.Packer ?? "";
                return true;
            } catch (Exception ex) {
                minSdk = ""; targetSdk = ""; debuggable = ""; packer = "";
                error = OneLineMessage(ex);
                return false;
            }
        }

        /// <summary>Reads the verdict; a failure blanks cells but keeps row status.</summary>
        private static void TryReadVerdict(IPackageReader reader, out string verdict, out string evidence) {
            verdict = "";
            evidence = "";
            try {
                verdict = reader.Verdict.ToString();
            } catch (Exception) {
                return;
            }
            try {
                evidence = reader.VerdictEvidence ?? "";
            } catch (Exception) {
                evidence = "";
            }
        }

        /// <summary>Collapses an exception message to one line, falling back to the type name.</summary>
        private static string OneLineMessage(Exception exception) {
            string message = exception.Message ?? "";
            var line = new StringBuilder();
            bool pendingSpace = false;
            foreach (char c in message) {
                if (char.IsWhiteSpace(c)) {
                    if (line.Length > 0) pendingSpace = true;
                    continue;
                }
                if (pendingSpace) {
                    line.Append(' ');
                    pendingSpace = false;
                }
                line.Append(c);
            }
            return line.Length == 0 ? exception.GetType().Name : line.ToString();
        }

        private static readonly System.Buffers.SearchValues<char> Quoted = System.Buffers.SearchValues.Create(",\"\r\n");

        private static void WriteRecord(StreamWriter writer, string[] values) {
            for (int i = 0; i < values.Length; i++) {
                if (i > 0) writer.Write(',');
                writer.Write(Escape(values[i]));
            }
            writer.WriteLine();
        }

        private const string FormulaStarts = "=+-@\t\r";

        private static string Escape(string value) {
            if (string.IsNullOrEmpty(value)) return "";
            // A package controls its own name: keep spreadsheets from running it as a formula.
            if (FormulaStarts.Contains(value[0])) value = "'" + value;
            bool quotes = value.AsSpan().ContainsAny(Quoted)
                || char.IsWhiteSpace(value[0])
                || char.IsWhiteSpace(value[value.Length - 1]);
            if (!quotes) return value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }
}
