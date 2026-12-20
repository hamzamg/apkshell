using System;
using System.Drawing;
using System.Globalization;

namespace ApkShellext2 {
    /// <summary>Package metadata, platform facts, icon and flags exposed to the shell layer.</summary>
    public interface IPackageReader : IDisposable {
        string FileName { get; }
        // App name
        string AppName { get; }
        // Package name
        string PackageName { get; }
        // App version
        string Version { get; }
        // Sub version
        string Revision { get; }
        CultureInfo Culture { get; set; }
        // Publisher
        string Publisher { get; }
        Bitmap Icon { get; }
        string AppID { get; }
        AppPackageReader.AppType Type { get; }
        // android:minSdkVersion as written ("21" or a codename like "S"); kept as text, empty if absent
        string MinSdk { get; }
        // android:targetSdkVersion, same rules as MinSdk
        string TargetSdk { get; }
        // android:debuggable; null when the attribute is absent, which differs from an explicit false
        bool? Debuggable { get; }
        // Packer named by the APK signing block; empty when there is no block or no known tool
        string Packer { get; }
        // Archive path the icon reference resolves to; empty if unresolved, and may not exist in the zip
        string IconEntryPath { get; }
        // Structural hint shown to the user (normal/suspicious/tampered); no signature chain is verified
        PackageVerdict Verdict { get; }
        // Reasons behind Verdict joined with "; " (at most MaxEvidenceItems); empty when Verdict is Info
        string VerdictEvidence { get; }

        // use for other information, or file type specific info
        void setFlag(string flag, object value);
        object getFlag(string flag);
        Bitmap getIcon(Size size);
    }
}
