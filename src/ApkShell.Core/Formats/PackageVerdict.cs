using System.Collections.Generic;

namespace ApkShell {
    /// <summary>Structural at-a-glance hint for the user, not a security guarantee.</summary>
    public enum PackageVerdict {
        /// <summary>No structural evidence of repacking or tampering.</summary>
        Info,
        /// <summary>A repacking marker or a debuggable manifest.</summary>
        Suspicious,
        /// <summary>The container contradicts what its own manifest and table say.</summary>
        Tampered
    }

    /// <summary>Facts the verdict is graded from, keeping the rules a pure function.</summary>
    public sealed class PackageVerdictEvidence {
        /// <summary>Icon named by resource id, but the package has no resources.arsc.</summary>
        public bool IconReferenceWithoutResourceTable { get; set; }

        /// <summary>The resolved icon path is not an entry of the archive.</summary>
        public bool IconEntryMissing { get; set; }

        /// <summary>Packer named by the APK signing block; empty when none of the known tools.</summary>
        public string Packer { get; set; }

        /// <summary>The manifest explicitly marks the package debuggable.</summary>
        public bool Debuggable { get; set; }
    }

    /// <summary>Grades evidence in one place so CSV, infotip and tests agree.</summary>
    public static class PackageVerdictRules {
        /// <summary>Evidence text is capped at three items; the user reads one line.</summary>
        public const int MaxEvidenceItems = 3;

        // Google Play adds this block to the apps it delivers, so it is no sign of repacking.
        private const string GooglePlayBlock = "Frosting";

        /// <summary>Grades evidence, tampered facts first; text is empty exactly for Info.</summary>
        public static PackageVerdict Grade(PackageVerdictEvidence evidence, out string text) {
            text = "";
            if (evidence == null) return PackageVerdict.Info;

            var items = new List<string>(5);
            bool tampered = false;
            if (evidence.IconReferenceWithoutResourceTable) {
                tampered = true;
                items.Add("resources.arsc is missing");
            }
            if (evidence.IconEntryMissing) {
                tampered = true;
                items.Add("the icon the manifest names is not in the package");
            }
            if (!string.IsNullOrEmpty(evidence.Packer) && evidence.Packer != GooglePlayBlock)
                items.Add("signed by " + evidence.Packer);
            if (evidence.Debuggable)
                items.Add("the manifest marks the package debuggable");

            if (items.Count > MaxEvidenceItems)
                items.RemoveRange(MaxEvidenceItems, items.Count - MaxEvidenceItems);
            if (items.Count == 0) return PackageVerdict.Info;

            text = string.Join("; ", items);
            return tampered ? PackageVerdict.Tampered : PackageVerdict.Suspicious;
        }
    }
}
