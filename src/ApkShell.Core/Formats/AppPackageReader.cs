using System;
using System.Drawing;
using System.Globalization;
using System.IO;

namespace ApkShell {
    /// <summary>Base class with the members every package reader shares.</summary>
    public class AppPackageReader : IPackageReader {
        public const string extAPK = ".apk";
        public const string extAAB = ".aab";
        public const string extIPA = ".ipa";
        public const string extAPPX = ".appx";
        public const string extAPPXBUNDLE = ".appxbundle";
        public const string extMSIX = ".msix";
        public const string extMSIXBUNDLE = ".msixbundle";
        // multi-split android containers (bundletool / APKMirror / APKPure)
        public const string extAPKS = ".apks";
        public const string extAPKM = ".apkm";
        public const string extXAPK = ".xapk";
        // HarmonyOS module
        public const string extHAP = ".hap";

        public enum AppType {
            AndroidApp,
            // Android App Bundle
            AndroidAab,
            iOSApp,
            WindowsPhoneAppBundle,
            WindowsPhoneApp,
            // HarmonyOS module (.hap)
            HarmonyApp
        }

        public virtual string FileName { get; protected set; }
        // App name 
        public virtual string AppName { get { return ""; } }
        // Package Name
        public virtual string PackageName { get { return ""; } }

        // App version
        public virtual string Version { get { return ""; } }
        // Sub version
        public virtual string Revision { get { return ""; } }

        public virtual CultureInfo Culture { get; set; }

        // Publisher
        public virtual string Publisher { get { return ""; } }

        public virtual Bitmap Icon { get { return null; } }

        // Readers without a manifest icon answer empty; ApkReader resolves it, bundles forward it.
        public virtual string IconEntryPath { get { return ""; } }

        public virtual string AppID { get { return ""; } }

        public virtual AppType Type { get { return AppType.AndroidApp; } }

        // Platform facts: containers without a manifest answer empty; manifest readers override.
        public virtual string MinSdk { get { return ""; } }
        public virtual string TargetSdk { get { return ""; } }
        public virtual bool? Debuggable { get { return null; } }
        public virtual string Packer { get { return ""; } }

        // A container that proves nothing stays neutral; ApkReader grades, bundles forward the verdict.
        public virtual PackageVerdict Verdict { get { return PackageVerdict.Info; } }
        public virtual string VerdictEvidence { get { return ""; } }

        public virtual Bitmap getIcon(Size size) {
            return Utility.ResizeBitmap(Icon, size);
        }

        public void Dispose() {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>Readers close their archive here; a second call must do nothing.</summary>
        protected virtual void Dispose(bool disposing) { }

        protected void Log(string message) {
            Utility.Log(this, Path.GetFileName(FileName), message);
        }
    }
}
