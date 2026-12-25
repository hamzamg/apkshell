using System.Drawing;
using System.Drawing.Imaging;
using System.Xml;
using ApkQuickReader;

namespace ApkShell.App;

// Everything the inspector shows about one package, read off the UI thread.
internal sealed record PackageInspection(
    string Path,
    IReadOnlyList<KeyValuePair<string, string>> Facts,
    IReadOnlyList<PackagePermission> Permissions,
    PackageVerdict Level,
    string Verdict,
    string? Manifest,
    byte[]? IconPng) {
    public static PackageInspection Load(string path) {
        using IPackageReader reader = PackageReaderFactory.Create(path);
        var facts = new List<KeyValuePair<string, string>>();
        void Add(string key, string? value) {
            if (!string.IsNullOrEmpty(value)) facts.Add(new(Localization.Get("Fact" + key), Localization.Isolate(value)));
        }
        Add("Name", reader.AppName);
        Add("Package", reader.PackageName);
        Add("Version", string.IsNullOrEmpty(reader.Revision) ? reader.Version : $"{reader.Version} ({reader.Revision})");
        Add("Publisher", reader.Publisher);
        Add("Type", reader.Type.ToString());
        Add("MinSdk", reader.MinSdk);
        Add("TargetSdk", reader.TargetSdk);
        Add("Debuggable", reader.Debuggable?.ToString());
        Add("Packer", reader.Packer);
        Add("Size", Utility.getFileSize(path));

        XmlDocument? manifest = AndroidPermissions.Manifest(reader);
        IReadOnlyList<PackagePermission> permissions = AndroidPermissions.Read(reader);

        string verdict = Localization.Get("Verdict" + reader.Verdict);
        if (!string.IsNullOrEmpty(reader.VerdictEvidence)) verdict += " " + Localization.Isolate(reader.VerdictEvidence);

        byte[]? png = null;
        using (Bitmap? icon = reader.getIcon(new Size(256, 256))) {
            if (icon != null) {
                using var stream = new MemoryStream();
                icon.Save(stream, ImageFormat.Png);
                png = stream.ToArray();
            }
        }
        return new PackageInspection(path, facts, permissions, reader.Verdict, verdict, manifest == null ? null : Pretty(manifest), png);
    }

    private static string Pretty(XmlDocument doc) {
        using var text = new StringWriter();
        using (var writer = XmlWriter.Create(text, new XmlWriterSettings { Indent = true, OmitXmlDeclaration = true })) doc.WriteTo(writer);
        return text.ToString();
    }
}
