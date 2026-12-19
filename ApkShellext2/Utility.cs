using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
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

        #region Resolve resource dll by internal resource
        // buffer for loaded resource dll;
        private static int _bufCultureInfoLCID;
        private static byte[] _binResourceDll;

        /// <summary>
        /// This hook up is trying to resolve the resource dll which is including inside 
        /// the main assembly.
        /// The purpose is for keeping a single dll release including language resource.
        /// The language resource dll will be generated once resource file get updated,
        /// and will copied into Resources folder after first time build.
        /// So once any language resource get changed, need 2 times build to get the new 
        /// resource dll included.
        /// </summary>
        public static void HookResolveResourceDll() {
            AppDomain.CurrentDomain.AssemblyResolve += new ResolveEventHandler(ResourceDllResolveEventHandler);
        }

        public static Assembly ResourceDllResolveEventHandler(object sender, ResolveEventArgs args) {
            Log(null, "Localize", "Resolve resource dll " + args.Name);
            AssemblyName MissingAssembly = new AssemblyName(args.Name);
            CultureInfo ci = Thread.CurrentThread.CurrentCulture;
            if (_bufCultureInfoLCID != ci.LCID) {
                string resourceName = "ApkShellext2.Resources." + ci.Name.Replace("-", "_") + "." + MissingAssembly.Name + ".dll";

                Log(null, "Localize", "Extracting resource dll: " + resourceName);
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)) {
                    if (stream == null)
                        return null;
                    _binResourceDll = new BinaryReader(stream).ReadBytes((int)stream.Length);
                    _bufCultureInfoLCID = ci.LCID;
                }
            }
            Log(null, "Localize", "Loading culture dll with " + new CultureInfo(_bufCultureInfoLCID).DisplayName);
            return Assembly.Load(_binResourceDll);
        }

        #endregion

        /// <summary>
        /// Load Resource Dll and set the culture info
        /// Resource Dll is buffered in static byte array in this class
        /// This is needed before any thread loading localize string
        /// </summary>
        public static void Localize() {
            //HookResolveResourceDll();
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

        /// <summary>
        ///  Enumerate satallite dll folders, get lang code
        /// </summary>
        /// <returns></returns>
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
            // Opt-out: HKCU\SOFTWARE\ApkShellext2 "CheckForUpdates"=dword 0 / "False"
            // stops the daily background request to GitHub entirely.
            if (!Utility.GetSettingBool("CheckForUpdates", true)) return;
            // Menu building must never wait on this: the mutex, the registry
            // and the network all move to a fire-and-forget background thread.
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

        // The date is stored as an invariant ISO 8601 day (yyyy-MM-dd) so a change
        // of the Windows display language or calendar (ar-SA uses Hijri) cannot
        // make the stored value unreadable. Values written by older versions in
        // the current culture are still accepted once.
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
                // whatever comes back lands in HKCU and feeds NewVersionAvailible;
                // store only something shaped like a version, never the raw body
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
                    // the registry value is only version-shaped by convention,
                    // never let a hand-edited/corrupt value throw into the menu
                    if (!float.TryParse(latestV[i], out latest) || !float.TryParse(curV[i], out current))
                        return false;
                    if (latest > current)
                        return true;
                    break;
                }
            }
            return false;
        }

        // http://stackoverflow.com/questions/6803073/get-local-ip-address
        //public static string LocalIPAddress() {
        //    IPHostEntry host;
        //    string localIP = "";
        //    host = Dns.GetHostEntry(Dns.GetHostName());
        //    foreach (IPAddress ip in host.AddressList) {
        //        if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) {
        //            localIP = ip.ToString();
        //            break;
        //        }
        //    }
        //    return localIP;
        //}

        public static string GetMd5Hash(MD5 md5Hash, string input) {

            // Convert the input string to a byte array and compute the hash. 
            byte[] data = md5Hash.ComputeHash(Encoding.UTF8.GetBytes(input));

            // Create a new Stringbuilder to collect the bytes 
            // and create a string.
            StringBuilder sBuilder = new StringBuilder();

            // Loop through each byte of the hashed data  
            // and format each one as a hexadecimal string. 
            for (int i = 0; i < data.Length; i++) {
                sBuilder.Append(data[i].ToString("x2"));
            }

            // Return the hexadecimal string, only left 6 chars 
            return sBuilder.ToString().Substring(0,6);
        }

        public static void refreshShell() {
            NativeMethods.NotifyAssociationsChanged();
        }
    }
}
