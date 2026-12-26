using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace ApkShell {
    /// <summary>Captures Trace/Debug output (Svg.NET swallows render exceptions into Trace).</summary>
    internal class TraceToFileListener : DefaultTraceListener {
        public override void WriteLine(string message) { DbgLog.W("TRACE " + message); }
        public override void Write(string message) { DbgLog.W("TRACE " + message); }
    }

    /// <summary>Size-limited debug log for host processes; enabled by HKCU DebugLog=True.</summary>
    internal static class DbgLog {
        private static readonly object _lock = new object();
        private static readonly string _path =
            Path.Combine(Diagnostics.ErrorLog.Folder, "apkshellext-dbg.log");
        private static readonly string _olderPath = Path.Combine(Diagnostics.ErrorLog.Folder, "apkshellext-dbg.1.log");
        private static readonly string _dumpFolder = Path.Combine(Diagnostics.ErrorLog.Folder, "apkshellext-dbg");
        private const long MaxLogBytes = 5 * 1024 * 1024;
        private const long MaxDumpBytes = 20 * 1024 * 1024;
        private const int DumpsPerTrim = 25;
        private static readonly bool? _enabled = Init();
        private static readonly string _proc;

        static DbgLog() {
            try { _proc = Process.GetCurrentProcess().ProcessName; }
            catch { _proc = "?"; }
            if (_enabled == true) {
#if DEBUG
                // DEBUG-only: release builds must not touch explorer's listeners; CoreCLR lacks Debug.Listeners.
                try {
                    System.Diagnostics.Trace.Listeners.Clear();
                    System.Diagnostics.Trace.Listeners.Add(new TraceToFileListener());
                    var dbgL = typeof(System.Diagnostics.Debug).GetProperty("Listeners",
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    if (dbgL != null) {
                        var coll = (TraceListenerCollection)dbgL.GetValue(null);
                        coll.Clear();
                        coll.Add(new TraceToFileListener());
                    }
                    W("TRACE listeners attached");
                } catch { }
#endif
                try {
                    var st = typeof(Svg.SvgDocument);
                    var an = st.Assembly;
                    W("ENV svgasm=" + an.FullName + " loc=" + SafeLoc(an) + " clr=" + Environment.Version +
                      " cu=" + System.Globalization.CultureInfo.CurrentCulture.Name +
                      " cui=" + System.Globalization.CultureInfo.CurrentUICulture.Name);
                } catch (Exception ex) { W("ENV FAIL " + ex); }
            }
        }

        private static string SafeLoc(System.Reflection.Assembly a) {
            try { return a.IsDynamic ? "(dynamic)" : a.GetName().Name; } catch { return "(n/a)"; }
        }


        private static bool? Init() {
            try {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\ApkShell")) {
                    object raw = key == null ? null : key.GetValue("DebugLog");
                    if (raw != null && Utility.GetSettingBool("DebugLog", false))
                        return true;
                }
            } catch { }
            return false;
        }

        public static bool Enabled { get { return _enabled == true; } }

        public static void W(string msg) {
            if (_enabled != true) return;
            try {
                string line = DateTime.Now.ToString("HH:mm:ss.fff") + " [" + _proc + "/" +
                    Thread.CurrentThread.ManagedThreadId + " clr" + Environment.Version + "] " + msg + "\n";
                lock (_lock) {
                    Diagnostics.LogSpace.Rotate(_path, _olderPath, MaxLogBytes);
                    File.AppendAllText(_path, line);
                }
            } catch { }
        }

        private static int _seq;
        private static int _dumps;

        private static string DumpFolder() {
            Directory.CreateDirectory(_dumpFolder);
            if (Interlocked.Increment(ref _dumps) % DumpsPerTrim == 1) Diagnostics.LogSpace.Trim(_dumpFolder, MaxDumpBytes);
            return _dumpFolder;
        }

        /// <summary>Saves an intermediate text artifact (translated SVG) for diffing.</summary>
        public static void DumpText(string text, string tag) {
            if (_enabled != true || string.IsNullOrEmpty(text)) return;
            try {
                string dir = DumpFolder();
                int n = Interlocked.Increment(ref _seq);
                string safe = tag.Replace('\\', '_').Replace('/', '_');
                string p = Path.Combine(dir, DateTime.Now.ToString("HHmmss") + "_" + n.ToString("D3") + "_" + _proc + "_" + safe);
                File.WriteAllText(p, text);
                W("DUMPTEXT " + safe + " -> " + p);
            } catch { }
        }

        /// <summary>Saves the exact bitmap a handler returns for out-of-proc inspection.</summary>
        public static void Dump(System.Drawing.Bitmap b, string tag) {
            if (_enabled != true || b == null) return;
            try {
                string dir = DumpFolder();
                string safe = tag.Replace('\\', '_').Replace('/', '_');
                if (safe.Length > 40) safe = safe.Substring(safe.Length - 40);
                string p = Path.Combine(dir, DateTime.Now.ToString("HHmmss_fff") + "_" + _proc + "_" + safe + "_" + b.Width + ".png");
                b.Save(p, System.Drawing.Imaging.ImageFormat.Png);
                W("DUMP " + safe + " -> " + p);
            } catch { }
        }

        /// <summary>Compact 4x4 ARGB corner/center sample of a bitmap for pixel forensics.</summary>
        public static string Sample(System.Drawing.Bitmap b) {
            if (b == null) return "null";
            try {
                int[] xs = { 2, b.Width / 4, b.Width / 2, b.Width - 3 };
                int[] ys = { 2, b.Height / 4, b.Height / 2, b.Height - 3 };
                var sb = new System.Text.StringBuilder(b.Width + "x" + b.Height + ":");
                foreach (int y in ys) foreach (int x in xs) {
                    var c = b.GetPixel(x, y);
                    sb.Append(' ').Append(c.A.ToString("X2")).Append(c.R.ToString("X2"))
                      .Append(c.G.ToString("X2")).Append(c.B.ToString("X2"));
                }
                return sb.ToString();
            } catch (Exception ex) { return "sample-fail " + ex.Message; }
        }
    }
}
