using System.CommandLine;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using System.Text.Json;
using System.Xml;
using ApkShell;
using ApkShell.Shell.Commands;
using ApkQuickReader;

namespace ApkShell.Cli;

// Package commands that read files only; nothing here touches the network.
internal static class PackageCommands {
    public static IEnumerable<Command> All() {
        yield return Info();
        yield return Icon();
        yield return Csv();
        yield return DumpXml();
        yield return Rename();
        yield return Compare();
    }

    private static Argument<FileInfo[]> Files() => new("files") { Description = "Package files", Arity = ArgumentArity.OneOrMore };

    private static Command Info() {
        Argument<FileInfo[]> files = Files();
        Option<bool> json = new("--json") { Description = "Write JSON instead of text" };
        Option<bool> permissions = new("--permissions", "-p") { Description = "Also list the requested permissions and their risk" };
        Command command = new("info", "Shows what each package says about itself") { files, json, permissions };
        command.SetAction(result => {
            FileInfo[] paths = result.GetValue(files)!;
            bool asJson = result.GetValue(json);
            bool withPermissions = result.GetValue(permissions);
            int failures = 0;
            using var stream = Console.OpenStandardOutput();
            using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            if (asJson) writer.WriteStartArray();
            foreach (FileInfo file in paths) {
                IReadOnlyList<(string Key, string Value)> facts;
                IReadOnlyList<PackagePermission> rated = [];
                try {
                    facts = Facts(file.FullName);
                    if (withPermissions) rated = PackageSummary.Load(file.FullName).Permissions;
                } catch (Exception ex) {
                    failures++;
                    facts = new[] { ("file", file.FullName), ("error", ex.Message) };
                }
                if (asJson) {
                    writer.WriteStartObject();
                    foreach (var (key, value) in facts) writer.WriteString(key, value);
                    if (withPermissions) WritePermissions(writer, "permissions", rated);
                    writer.WriteEndObject();
                } else {
                    var text = new StringBuilder();
                    foreach (var (key, value) in facts) text.Append(key.PadRight(10)).Append(' ').AppendLine(value);
                    if (withPermissions) AppendPermissions(text, "permissions", rated);
                    Console.Out.WriteLine(text.ToString());
                }
            }
            if (asJson) writer.WriteEndArray();
            writer.Flush();
            return failures == 0 ? 0 : 1;
        });
        return command;
    }

    private static void WritePermissions(Utf8JsonWriter writer, string name, IReadOnlyList<PackagePermission> list) {
        writer.WriteStartArray(name);
        foreach (PackagePermission p in list) {
            writer.WriteStartObject();
            writer.WriteString("name", p.Name);
            writer.WriteString("risk", p.Risk.ToString().ToLowerInvariant());
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    private static void AppendPermissions(StringBuilder text, string title, IReadOnlyList<PackagePermission> list) {
        text.Append(title.PadRight(10)).Append(' ').Append(list.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)).AppendLine();
        foreach (PackagePermission p in list) {
            string risk = p.Risk == PermissionRisk.Normal ? "" : "[" + p.Risk.ToString().ToLowerInvariant() + "] ";
            text.Append("  ").Append(risk).AppendLine(p.Name);
        }
    }

    // Exit code 0 when both packages read; differences are output, not errors.
    private static Command Compare() {
        Argument<FileInfo> left = new("old") { Description = "Old package" };
        Argument<FileInfo> right = new("new") { Description = "New package" };
        Option<bool> json = new("--json") { Description = "Write JSON instead of text" };
        Option<bool> all = new("--all") { Description = "Also show facts that are the same" };
        Command command = new("compare", "Shows what changed between two packages") { left, right, json, all };
        command.SetAction(result => {
            PackageComparison diff;
            try {
                diff = PackageComparison.Compare(result.GetValue(left)!.FullName, result.GetValue(right)!.FullName);
            } catch (Exception ex) when (ex is not OutOfMemoryException) {
                // a broken file is a normal input here, not a crash
                Console.Error.WriteLine("error: " + ex.Message);
                return 1;
            }
            bool showAll = result.GetValue(all);
            var facts = diff.Facts.Where(f => showAll || !f.Same).ToList();
            if (result.GetValue(json)) {
                using var stream = Console.OpenStandardOutput();
                using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
                writer.WriteStartObject();
                writer.WriteBoolean("samePackage", diff.SamePackage);
                writer.WriteStartArray("facts");
                foreach (FactDifference f in facts) {
                    writer.WriteStartObject();
                    writer.WriteString("key", f.Key);
                    writer.WriteString("old", f.Left);
                    writer.WriteString("new", f.Right);
                    writer.WriteBoolean("same", f.Same);
                    writer.WriteEndObject();
                }
                writer.WriteEndArray();
                WritePermissions(writer, "added", diff.Added);
                WritePermissions(writer, "removed", diff.Removed);
                writer.WriteEndObject();
                writer.Flush();
                return 0;
            }
            var text = new StringBuilder();
            if (!diff.SamePackage) text.AppendLine("warning: the package names differ, these are two different apps");
            foreach (FactDifference f in facts) {
                text.Append(f.Same ? "  " : "* ").Append(f.Key.PadRight(10)).Append(' ').Append(f.Left).Append(" -> ").AppendLine(f.Right);
            }
            if (facts.Count == 0) text.AppendLine("No fact differs.");
            AppendPermissions(text, "added", diff.Added);
            AppendPermissions(text, "removed", diff.Removed);
            Console.Out.Write(text.ToString());
            return 0;
        });
        return command;
    }

    private static List<(string, string)> Facts(string path) {
        using IPackageReader reader = PackageReaderFactory.Create(path);
        var facts = new List<(string, string)> {
            ("file", path),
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
            ("icon", reader.IconEntryPath ?? ""),
        };
        facts.RemoveAll(f => f.Item2.Length == 0 && f.Item1 != "name");
        return facts;
    }

    private static Command Icon() {
        Argument<FileInfo> file = new("file") { Description = "Package file" };
        Option<FileInfo> output = new("--output", "-o") { Description = "PNG to write", Required = true };
        Option<int> size = new("--size") { Description = "Edge length in pixels", DefaultValueFactory = _ => 256 };
        Command command = new("icon", "Saves the package icon as PNG") { file, output, size };
        command.SetAction(result => {
            int edge = result.GetValue(size);
            if (edge < 16 || edge > 1024) {
                Console.Error.WriteLine("--size must be between 16 and 1024");
                return 2;
            }
            using IPackageReader reader = PackageReaderFactory.Create(result.GetValue(file)!.FullName);
            using Bitmap? icon = reader.getIcon(new Size(edge, edge));
            if (icon == null) {
                Console.Error.WriteLine("The package has no readable icon");
                return 1;
            }
            using Bitmap sized = icon.Width == edge && icon.Height == edge ? new Bitmap(icon) : Scale(icon, edge);
            sized.Save(result.GetValue(output)!.FullName, ImageFormat.Png);
            return 0;
        });
        return command;
    }

    private static Bitmap Scale(Bitmap source, int edge) {
        var target = new Bitmap(edge, edge, PixelFormat.Format32bppArgb);
        using Graphics g = Graphics.FromImage(target);
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
        g.DrawImage(source, new Rectangle(0, 0, edge, edge));
        return target;
    }

    private static Command Csv() {
        Argument<FileInfo[]> files = Files();
        Option<FileInfo> output = new("--output", "-o") { Description = "CSV to write", Required = true };
        Command command = new("csv", "Writes one CSV row per package") { files, output };
        command.SetAction(result => {
            using FileStream stream = File.Create(result.GetValue(output)!.FullName);
            PackageCsvResult written = PackageCsvWriter.Write(stream, result.GetValue(files)!.Select(f => f.FullName));
            Console.Error.WriteLine($"{written.Rows} rows, {written.Errors} errors");
            return written.Errors == 0 ? 0 : 1;
        });
        return command;
    }

    private static Command DumpXml() {
        Argument<FileInfo> file = new("file") { Description = "APK file" };
        Option<string> entry = new("--entry") { Description = "Binary XML entry inside the APK", DefaultValueFactory = _ => "AndroidManifest.xml" };
        Option<FileInfo?> output = new("--output", "-o") { Description = "XML to write; standard output when left out" };
        Command command = new("xml", "Decodes a binary XML entry of an APK") { file, entry, output };
        command.SetAction(result => {
            using IPackageReader reader = PackageReaderFactory.Create(result.GetValue(file)!.FullName);
            if (reader is not ApkReader apk) {
                Console.Error.WriteLine("Only APK files hold Android binary XML");
                return 2;
            }
            XmlDocument doc = apk.ExtractCompressedXml(result.GetValue(entry)!);
            var settings = new XmlWriterSettings { Indent = true };
            FileInfo? target = result.GetValue(output);
            using XmlWriter writer = target == null ? XmlWriter.Create(Console.Out, settings) : XmlWriter.Create(target.FullName, settings);
            doc.WriteTo(writer);
            return 0;
        });
        return command;
    }

    private static Command Rename() {
        Argument<FileInfo[]> files = Files();
        Option<bool> dryRun = new("--dry-run") { Description = "Print the new names without renaming" };
        Command command = new("rename", "Renames packages with the rename pattern from the settings") { files, dryRun };
        command.SetAction(result => {
            string[] paths = result.GetValue(files)!.Select(f => f.FullName).ToArray();
            bool dry = result.GetValue(dryRun);
            int failures = 0;
            foreach (string path in paths) {
                try {
                    string target = CommandRename.GetNewFileName(path, paths);
                    Console.Out.WriteLine(path + " -> " + target);
                    if (!dry && !string.Equals(path, target, StringComparison.Ordinal)) File.Move(path, target);
                } catch (Exception ex) {
                    failures++;
                    Console.Error.WriteLine(path + ": " + ex.Message);
                }
            }
            return failures == 0 ? 0 : 1;
        });
        return command;
    }
}
