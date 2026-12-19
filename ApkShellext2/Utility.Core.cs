using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Threading;
using ApkShellext2.Diagnostics;
using Microsoft.Win32;

namespace ApkShellext2 {
    // Helpers shared by the parsers and the shell layer; no UI and no network here.
    public static partial class Utility {
        // Settings always live in the registry; kept for older callers.
        public const bool UseRegisteryForSettings = true;

        // Fixed name so every assembly reads the same key (ADR-006).
        public const string SettingsKeyName = "ApkShellext2";

        private const string SettingsKeyPath = @"SOFTWARE\" + SettingsKeyName;

        public static Bitmap ResizeBitmap(Bitmap original, Size size) {
            if (original == null) return null;
            Bitmap b = new Bitmap(size.Width, size.Height);
            using (Graphics g = Graphics.FromImage(b)) {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(original, 0, 0, size.Width, size.Height);
            }
            return b;
        }

        public static Bitmap ResizeBitmap(Bitmap original, int width) {
            return ResizeBitmap(original, new Size(width, width));
        }

        public static void SetRegistrySetting(string key, int value) {
            try {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(SettingsKeyPath)) {
                    k.SetValue(key, value);
                }
            } catch (Exception ex) {
                ErrorLog.Error("Settings", "Error happens during write settings: " + key, ex);
            }
        }

        public static void setRegistrySettingString(string key, string value) {
            try {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(SettingsKeyPath)) {
                    k.SetValue(key, value);
                }
            } catch (Exception ex) {
                ErrorLog.Error("Settings", "Error happens during write settings: " + key, ex);
            }
        }

        static object getRegisterySetting(string key, object defValue) {
            try {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(SettingsKeyPath))
                    return k.GetValue(key, defValue);
            } catch (Exception ex) {
                ErrorLog.Error("Settings", "Error happens during reading settings: " + key, ex);
                return defValue;
            }
        }

        public static int getRegistrySetting(string key, int defValue = 0) {
            return (int)getRegisterySetting(key, defValue);
        }

        public static string getRegistrySettingString(string key, string defValue = "") {
            return (string)getRegisterySetting(key, defValue);
        }

        public static string GetSetting(string key, string defvalue = "") {
            return getRegisterySetting(key, defvalue).ToString();
        }

        // Accepts DWORD values and the text forms true/yes/on/1 and false/no/off/0.
        public static bool GetSettingBool(string key, bool defvalue = false) {
            object raw = getRegisterySetting(key, null);
            if (raw == null) return defvalue;
            if (raw is bool) return (bool)raw;
            if (raw is int) return (int)raw != 0;
            return ParseBoolean(raw.ToString(), defvalue);
        }

        private static bool ParseBoolean(string text, bool defvalue) {
            text = (text ?? string.Empty).Trim();
            if (text.Length == 0) return false;
            if (text == "1" || text.Equals("true", StringComparison.OrdinalIgnoreCase)
                || text.Equals("yes", StringComparison.OrdinalIgnoreCase)
                || text.Equals("on", StringComparison.OrdinalIgnoreCase))
                return true;
            if (text == "0" || text.Equals("false", StringComparison.OrdinalIgnoreCase)
                || text.Equals("no", StringComparison.OrdinalIgnoreCase)
                || text.Equals("off", StringComparison.OrdinalIgnoreCase))
                return false;
            return defvalue;
        }

        public static void SaveSetting(string key, object value) {
            setRegistrySettingString(key, value.ToString());
        }

        // Culture for localized app labels, or null when the feature is off.
        public static CultureInfo requestedNameCulture() {
            try {
                if (!GetSettingBool("UseAppNameLanguage", false))
                    return null;
                string name = GetSetting("AppNameLanguage", "").Trim();
                if (name.Length > 0) {
                    try { return CultureInfo.GetCultureInfo(name); } catch { }
                }
            } catch { }
            return Thread.CurrentThread.CurrentUICulture;
        }

        public static Bitmap AppTypeIcon(AppPackageReader.AppType type) {
            switch (type) {
                case AppPackageReader.AppType.AndroidApp:
                    return LoadTypeIcon("Android.png");
                case AppPackageReader.AppType.iOSApp:
                    return LoadTypeIcon("Apple.png");
                case AppPackageReader.AppType.WindowsPhoneApp:
                case AppPackageReader.AppType.WindowsPhoneAppBundle:
                    return LoadTypeIcon("Windows.png");
                default:
                    return null;
            }
        }

#if NETFULL
        private static Bitmap LoadTypeIcon(string name) {
            switch (name) {
                case "Android.png": return Properties.NonLocalizeResources.iconAndroid;
                case "Apple.png": return Properties.NonLocalizeResources.iconApple;
                default: return Properties.NonLocalizeResources.windows;
            }
        }
#else
        // Resx bitmaps need BinaryFormatter-era readers, so the PNGs are embedded raw.
        private static Bitmap LoadTypeIcon(string name) {
            using (var s = typeof(Utility).Assembly.GetManifestResourceStream("ApkShellext2.TypeIcons." + name)) {
                if (s == null) return null;
                using (var decoded = new Bitmap(s)) return new Bitmap(decoded);
            }
        }
#endif

        public static Bitmap CombineBitmap(Bitmap background, Bitmap foreground, Rectangle backgroundPos, Rectangle foregroundPos, Size outputSize) {
            Bitmap b = new Bitmap(outputSize.Width, outputSize.Height);
            using (Graphics g = Graphics.FromImage(b)) {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(background, backgroundPos);
                g.DrawImage(foreground, foregroundPos);
                return b;
            }
        }

        public static string getFileSize(string path) {
            float filesize = new System.IO.FileInfo(path).Length;
            if (filesize < 1024 * 1024) {
                return string.Format("{0:0.###}K", filesize / 1024);
            } else {
                return string.Format("{0:0.###}M", filesize / 1024 / 1024);
            }
        }

#if !NETFULL
        // The shell DLL never checks for updates (plan rule 2), so the menu shows no version hint.
        public static bool NewVersionAvailible() => false;

        // Picks the language for our strings without touching the host thread's culture.
        public static void Localize() {
            string lang = GetSetting("Language", "en-US");
            try {
                Properties.Resources.Culture = CultureInfo.GetCultureInfo(lang);
            } catch (CultureNotFoundException) {
                Properties.Resources.Culture = CultureInfo.GetCultureInfo("en-US");
            }
        }
#endif

        // Informational lines go to the opt-in verbose log only.
        public static void Log(object caller, string title, string message) {
            ErrorLog.EnsureHooks();
            string output = "";
            if (caller != null)
                output += "<" + caller.GetType().Name + ">";
            if (title != "")
                output += "|" + title + "|";
            if (DbgLog.Enabled)
                DbgLog.W(output + message);
        }
    }
}
