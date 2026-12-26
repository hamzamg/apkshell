using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ApkShell.Diagnostics {
    /// <summary>Always-on failure log of the current user; rotates at 1 MiB and never throws.</summary>
    internal static class ErrorLog {
        private const int MaxLogBytes = 1024 * 1024;
        private const int MaxLineBytes = 4096;

        private static readonly char[] LineEnds = { '\r', '\n' };
        private static readonly object _writeLock = new object();
        private static readonly UTF8Encoding _utf8 = new UTF8Encoding(false);
        private static string _logPath = BuildPath("apkshellext-error.log");
        private static string _rotatedPath = BuildPath("apkshellext-error.1.log");
        private static readonly string _process;
        private static readonly string _pid;
        private static readonly string _version;
        private static long _size = -1;
        private static readonly Mutex _crossProcessLock = CreateCrossProcessLock();
        private static int _hooksInstalled;

        static ErrorLog() {
            try { _process = Process.GetCurrentProcess().ProcessName; } catch { _process = "?"; }
            try { _pid = Environment.ProcessId.ToString(CultureInfo.InvariantCulture); }
            catch { _pid = "?"; }
            try {
                Assembly a = Assembly.GetExecutingAssembly();
                _version = a.GetName().Version.ToString();
            } catch { _version = "?"; }
            EnsureHooks();
        }

        /// <summary>A folder only this user reads: the logs name the user's files (ADR-023).</summary>
        internal static string Folder {
            get {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return string.IsNullOrEmpty(local) ? "" : Path.Combine(local, "ApkShell", "Logs");
            }
        }

        private static string BuildPath(string fileName) {
            try {
                string dir = Folder;
                if (dir.Length == 0) return "";
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, fileName);
            } catch { return ""; }
        }

        /// <summary>Deletes the logs that 5.1.5 and older kept where every user can read them.</summary>
        internal static void RemoveSharedLogs(string dir) {
            if (string.IsNullOrEmpty(dir)) return;
            foreach (string name in new[] { "apkshellext-error.log", "apkshellext-error.1.log" }) {
                try { File.Delete(Path.Combine(dir, name)); } catch { }
            }
        }

        /// <summary>Full path of the live log file ("" when no writable directory was found).</summary>
        public static string LogPath { get { return _logPath; } }

        public static void Error(string module, string message, Exception ex = null) {
            Write("ERROR", module, message, ex);
        }

        public static void Warn(string module, string message, Exception ex = null) {
            Write("WARN", module, message, ex);
        }

        /// <summary>Arms observe-only global exception hooks once per AppDomain.</summary>
        public static void EnsureHooks() {
            if (Interlocked.Exchange(ref _hooksInstalled, 1) != 0) return;
            try { AppDomain.CurrentDomain.UnhandledException += OnUnhandledException; } catch { }
            try { TaskScheduler.UnobservedTaskException += OnUnobservedTaskException; } catch { }
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e) {
            // Observe only: the CLR terminates right after this; explorer's fatal handling stays untouched.
            try {
                Exception ex = e.ExceptionObject as Exception;
                string why = "IsTerminating=" + e.IsTerminating;
                if (ex == null)
                    why += " exceptionObject=" + (e.ExceptionObject ?? "null") + " (" +
                           (e.ExceptionObject == null ? "null" : e.ExceptionObject.GetType().FullName) + ")";
                Write("ERROR", "UnhandledException", why, ex);
            } catch { }
        }

        private static void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs e) {
            try {
                Write("ERROR", "UnobservedTaskException", "task exception was never observed", e.Exception);
                // Mark only our own task exception observed so explorer's bookkeeping is not poisoned.
                e.SetObserved();
            } catch { }
        }

        private static void Write(string level, string module, string message, Exception ex) {
            try {
                if (_logPath.Length == 0) return;
                string line = Format(level, module, message, ex) + "\r\n";
                byte[] bytes = _utf8.GetBytes(line);
                lock (_writeLock) {
                    // Append is not atomic across processes: a session mutex serialises size/rotate/append.
                    bool owns = false;
                    try {
                        owns = WaitCrossProcessLock();
                        // Another process may have appended: re-read the size while holding the lock.
                        _size = CurrentSize();
                        if (_size > 0 && _size + bytes.Length > MaxLogBytes) Rotate();
                        if (!Append(bytes)) {
                            // Likely raced another process' rotation: back off once, then drop the entry quietly.
                            try { Thread.Sleep(50); } catch { }
                            if (!Append(bytes)) return;
                        }
                        _size += bytes.Length;
                    } finally {
                        if (owns) {
                            try { _crossProcessLock.ReleaseMutex(); } catch { }
                        }
                    }
                }
            } catch { }
        }

        private static bool WaitCrossProcessLock() {
            if (_crossProcessLock == null) return false;
            try {
                // An abandoned mutex means the owner died mid-write; taking ownership is still correct.
                return _crossProcessLock.WaitOne(2000);
            } catch (AbandonedMutexException) {
                return true;
            } catch {
                return false;
            }
        }

        private static bool Append(byte[] bytes) {
            try {
                using (FileStream fs = new FileStream(_logPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite)) {
                    fs.Write(bytes, 0, bytes.Length);
                }
                return true;
            } catch { return false; }
        }

        private static long CurrentSize() {
            try {
                FileInfo fi = new FileInfo(_logPath);
                return fi.Exists ? fi.Length : 0;
            } catch { return 0; }
        }

        private static void Rotate() {
            try { if (File.Exists(_rotatedPath)) File.Delete(_rotatedPath); } catch { }
            try { if (File.Exists(_logPath)) File.Move(_logPath, _rotatedPath); } catch { }
            // The move may have failed (file held or moved elsewhere): re-read the real size.
            _size = CurrentSize();
        }

        private static Mutex CreateCrossProcessLock() {
            try {
                // Local\ is session-scoped; Global\ needs SeCreateGlobalPrivilege and fails for plain users.
                return new Mutex(false, @"Local\ApkShell.ErrorLog.Write");
            } catch { return null; }
        }

        private static string Format(string level, string module, string message, Exception ex) {
            StringBuilder sb = new StringBuilder(256);
            sb.Append(DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm:ss.fffzzz", CultureInfo.InvariantCulture));
            sb.Append(" | ").Append(_process).Append('(').Append(_pid).Append(')');
            sb.Append(" | tid ").Append(Environment.CurrentManagedThreadId.ToString(CultureInfo.InvariantCulture));
            sb.Append(" | ").Append(_version);
            sb.Append(" | ").Append(level ?? "");
            sb.Append(" | ").Append(OneLine(module));
            sb.Append(" | ").Append(OneLine(message));
            string detail = DescribeException(ex);
            if (detail.Length > 0) sb.Append(" | ").Append(detail);
            string line = sb.ToString();
            if (_utf8.GetByteCount(line) > MaxLineBytes)
                line = TruncateUtf8(line, MaxLineBytes - 3) + "...";
            return line;
        }

        private static string OneLine(string s) {
            if (string.IsNullOrEmpty(s)) return "";
            try {
                return s.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');
            } catch { return ""; }
        }

        private static string DescribeException(Exception ex) {
            try {
                if (ex == null) return "";
                StringBuilder sb = new StringBuilder();
                Type t = ex.GetType();
                sb.Append(t.FullName).Append(": ").Append(OneLine(ex.Message));
                string stack = StackOf(ex);
                if (stack.Length > 0) sb.Append(" | ").Append(stack);
                return sb.ToString();
            } catch { return ""; }
        }

        /// <summary>First 4 frames on one line; falls back to the first inner of an aggregate.</summary>
        private static string StackOf(Exception ex) {
            try {
                string st = ex.StackTrace;
                AggregateException agg = ex as AggregateException;
                if (string.IsNullOrEmpty(st) && agg != null) {
                    var inner = agg.Flatten().InnerExceptions;
                    if (inner.Count > 0) st = inner[0].StackTrace;
                }
                if (string.IsNullOrEmpty(st)) return "";
                string[] frames = st.Split(LineEnds, StringSplitOptions.RemoveEmptyEntries);
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < frames.Length && i < 4; i++) {
                    if (i > 0) sb.Append(" <- ");
                    sb.Append(frames[i].Trim());
                }
                return sb.ToString();
            } catch { return ""; }
        }

        /// <summary>UTF-8 byte-bounded truncation that never splits a surrogate pair.</summary>
        private static string TruncateUtf8(string s, int maxBytes) {
            try {
                if (maxBytes <= 0) return "";
                int bytes = 0;
                for (int i = 0; i < s.Length; i++) {
                    int w = _utf8.GetByteCount(s.AsSpan(i, 1));
                    if (bytes + w > maxBytes) return s.Substring(0, i);
                    bytes += w;
                }
            } catch { }
            return s;
        }
    }
}

