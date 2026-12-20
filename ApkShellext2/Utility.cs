using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web;
using ApkShellext2.Diagnostics;
using ApkShellext2.Interop;
using ApkShellext2.Properties;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace ApkShellext2 {
    public static partial class Utility {
        private static Mutex checkUpdateMutex = new Mutex(false, @"Local\ApkShellextCheckUpdate");

        /// <summary>Loads the resource dll and culture; call before any thread localizes text.</summary>
        public static void Localize() {
            string lang = Utility.GetSetting("Language", "en-US");
            if (lang != Thread.CurrentThread.CurrentUICulture.Name) {
                try {
                    Thread.CurrentThread.CurrentCulture = new CultureInfo(lang);
                    Thread.CurrentThread.CurrentUICulture = new CultureInfo(lang);
                } catch {
                    lang = "en-US";
                    Thread.CurrentThread.CurrentCulture = new CultureInfo(lang);
                    Thread.CurrentThread.CurrentUICulture = new CultureInfo(lang);
                } finally {
                    Log(null, "Localize", "Set current Thread culture to " + Thread.CurrentThread.CurrentCulture.DisplayName);
                }
            }
            
        }

        /// <summary>Enumerates satellite dll folders to get supported language codes.</summary>
        public static CultureInfo[] getSupportedLanguages() {
            List<CultureInfo> result = new List<CultureInfo>();
            result.Add(new CultureInfo("en-US")); //default is en-US
            DirectoryInfo dir = new DirectoryInfo(getInstallPath());
            DirectoryInfo[] sub = dir.GetDirectories("??-??");
            foreach (var d in sub) {
                FileInfo[] f = d.GetFiles("ApkShellext2.resources.dll");
                if (f.Length == 1)
                    result.Add(new CultureInfo(d.Name));
            }
            return result.ToArray();
        }

        public static string getInstallPath() {
            string codebase = new Uri(Assembly.GetExecutingAssembly().EscapedCodeBase).LocalPath;
            return Path.GetDirectoryName(codebase);
        }

        public static void CheckUpdate() {
            // Opt-out: HKCU\SOFTWARE\ApkShellext2 CheckForUpdates=0 stops the daily GitHub request.
            if (!Utility.GetSettingBool("CheckForUpdates", true)) return;
            // Menu building must never wait: mutex, registry and network run on a background thread.
            Thread thUpdate = new Thread(new ThreadStart(() => {
                try {
                    if (!checkUpdateMutex.WaitOne(TimeSpan.FromSeconds(5))) return;
                    try {
                        DateTime t = ParseLastCheckUpdateTime(Utility.GetSetting("LastCheckUpdateTime", "0"));
                        if (t < System.DateTime.Today) {
                            Utility.SaveSetting("LastCheckUpdateTime", FormatLastCheckUpdateTime(System.DateTime.Today));
                            Utility.getLatestVersion();
                        }
                    } finally {
                        checkUpdateMutex.ReleaseMutex();
                    }
                } catch { }
            }));
            thUpdate.IsBackground = true;
            thUpdate.Start();
        }

        // Stored as invariant yyyy-MM-dd so a display language or calendar change stays readable.
        public static string FormatLastCheckUpdateTime(DateTime day) {
            return day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public static DateTime ParseLastCheckUpdateTime(string value) {
            DateTime t;
            if (DateTime.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out t))
                return t;
            if (DateTime.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.None, out t))
                return t;
            return DateTime.MinValue;
        }

        public static void getLatestVersion() {
            try {
                byte[] buf = new byte[1024];
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(Properties.NonLocalizeResources.urlGithubHomeLatest);
                // execute the request
                HttpWebResponse response = (HttpWebResponse)
                    request.GetResponse();
                // we will read data via the response stream
                Stream resStream = response.GetResponseStream();
                int count = resStream.Read(buf, 0, buf.Length);
                string s = "";
                if (count != 0) {
                    s = Encoding.ASCII.GetString(buf, 0, count);
                }
                s = Regex.Replace(s, @"\t|\n|\r", "").Trim();
                // Response lands in HKCU: store only a version-shaped value, never the raw body.
                if (!Regex.IsMatch(s, @"^\d+(\.\d+){0,3}$")) {
                    ErrorLog.Warn("Update", "Unexpected update-check response, ignored: " +
                        (s.Length > 80 ? s.Substring(0, 80) + "..." : s));
                    return;
                }
                Utility.SaveSetting("LatestVersion", s);
                Log(null, "Update", "Get the latest version :" + s);
            } catch (Exception ex) {
                ErrorLog.Error("Update", "Error During check update", ex);
            }
        }

        public static bool NewVersionAvailible() {
            string[] latestV = Utility.GetSetting("LatestVersion").Split(new Char[] { '.' });
            if (latestV.Length != 4)
                return false;
            string[] curV = Assembly.GetExecutingAssembly().GetName().Version.ToString().Split(new Char[] { '.' });
            // version number should be always 4 parts
            float latest, current;
            for (int i = 0; i < latestV.Length; i++) {
                if (latestV[i] != curV[i]) {
                    // A hand-edited or corrupt registry value must never throw into the menu.
                    if (!float.TryParse(latestV[i], out latest) || !float.TryParse(curV[i], out current))
                        return false;
                    if (latest > current)
                        return true;
                    break;
                }
            }
            return false;
        }

        public static void refreshShell() {
            NativeMethods.NotifyAssociationsChanged();
        }
    }
}
