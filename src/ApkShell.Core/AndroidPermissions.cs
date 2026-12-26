#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using ApkQuickReader;

namespace ApkShell {
    // How much a permission matters to the user; Dangerous is Android's runtime-prompt group.
    public enum PermissionRisk {
        Normal,
        Special,
        Dangerous,
    }

    public sealed record PackagePermission(string Name, PermissionRisk Risk);

    // Reads requested permissions from Android manifests and rates them.
    public static class AndroidPermissions {
        private const string Prefix = "android.permission.";

        // Runtime permissions (protectionLevel dangerous) in the Android 16 platform manifest.
        private static readonly HashSet<string> DangerousNames = new(StringComparer.Ordinal) {
            "READ_CALENDAR", "WRITE_CALENDAR", "CAMERA", "READ_CONTACTS", "WRITE_CONTACTS", "GET_ACCOUNTS",
            "ACCESS_FINE_LOCATION", "ACCESS_COARSE_LOCATION", "ACCESS_BACKGROUND_LOCATION", "ACCESS_MEDIA_LOCATION",
            "RECORD_AUDIO", "READ_PHONE_STATE", "READ_PHONE_NUMBERS", "CALL_PHONE", "ANSWER_PHONE_CALLS",
            "READ_CALL_LOG", "WRITE_CALL_LOG", "ADD_VOICEMAIL", "USE_SIP", "PROCESS_OUTGOING_CALLS",
            "ACCEPT_HANDOVER", "BODY_SENSORS", "BODY_SENSORS_BACKGROUND", "ACTIVITY_RECOGNITION", "SEND_SMS",
            "RECEIVE_SMS", "READ_SMS", "RECEIVE_WAP_PUSH", "RECEIVE_MMS", "READ_CELL_BROADCASTS",
            "READ_EXTERNAL_STORAGE", "WRITE_EXTERNAL_STORAGE", "READ_MEDIA_IMAGES", "READ_MEDIA_VIDEO",
            "READ_MEDIA_AUDIO", "READ_MEDIA_VISUAL_USER_SELECTED", "BLUETOOTH_SCAN", "BLUETOOTH_CONNECT",
            "BLUETOOTH_ADVERTISE", "UWB_RANGING", "NEARBY_WIFI_DEVICES", "POST_NOTIFICATIONS", "RANGING",
        };

        // Not runtime prompts, but granted only in system settings and often abused.
        private static readonly HashSet<string> SpecialNames = new(StringComparer.Ordinal) {
            "SYSTEM_ALERT_WINDOW", "WRITE_SETTINGS", "REQUEST_INSTALL_PACKAGES", "MANAGE_EXTERNAL_STORAGE",
            "PACKAGE_USAGE_STATS", "QUERY_ALL_PACKAGES", "BIND_ACCESSIBILITY_SERVICE", "BIND_DEVICE_ADMIN",
            "BIND_NOTIFICATION_LISTENER_SERVICE", "BIND_VPN_SERVICE", "REQUEST_IGNORE_BATTERY_OPTIMIZATIONS",
            "SCHEDULE_EXACT_ALARM", "USE_FULL_SCREEN_INTENT", "MANAGE_MEDIA", "ACCESS_NOTIFICATION_POLICY",
            "REQUEST_DELETE_PACKAGES", "READ_LOGS", "INSTALL_PACKAGES", "CHANGE_CONFIGURATION",
        };

        public static PermissionRisk Rate(string name) {
            if (name.StartsWith("android.permission.health.", StringComparison.Ordinal)) return PermissionRisk.Dangerous;
            if (!name.StartsWith(Prefix, StringComparison.Ordinal)) return PermissionRisk.Normal;
            string shortName = name.Substring(Prefix.Length);
            if (DangerousNames.Contains(shortName)) return PermissionRisk.Dangerous;
            return SpecialNames.Contains(shortName) ? PermissionRisk.Special : PermissionRisk.Normal;
        }

        // Highest risk first, then by name; empty when the package has no Android manifest.
        public static IReadOnlyList<PackagePermission> Read(IPackageReader reader) {
            XmlDocument? manifest = Manifest(reader);
            var names = new SortedSet<string>(StringComparer.Ordinal);
            if (manifest != null) {
                foreach (XmlElement e in manifest.GetElementsByTagName("*").OfType<XmlElement>()) {
                    if (e.LocalName is not ("uses-permission" or "uses-permission-sdk-23")) continue;
                    string? name = e.Attributes.Cast<XmlAttribute>().FirstOrDefault(a => a.LocalName == "name")?.Value;
                    if (!string.IsNullOrEmpty(name)) names.Add(name!);
                }
            }
            if (reader is HapReader hap) foreach (string name in hap.Permissions) names.Add(name);
            return names.Select(n => new PackagePermission(n, Rate(n)))
                .OrderByDescending(p => p.Risk).ThenBy(p => p.Name, StringComparer.Ordinal).ToList();
        }

        public static XmlDocument? Manifest(IPackageReader reader) {
            try {
                return reader switch {
                    ApkReader apk => apk.ExtractCompressedXml("AndroidManifest.xml"),
                    AabReader aab => aab.ExtractCompressedXml("base/manifest/AndroidManifest.xml"),
                    SplitApkBundleReader split => split.BaseManifest(),
                    _ => null,
                };
            } catch (Exception ex) when (ex is IOException or InvalidDataException or XmlException or NotSupportedException) {
                return null;
            }
        }
    }
}
