using System;
using System.IO;
using System.Linq;
using System.Threading;

namespace ApkShell.Diagnostics {
    /// <summary>Keeps the detailed log and its pictures within a fixed size; never throws.</summary>
    internal static class LogSpace {
        /// <summary>Starts a new file when the log is full and keeps one older file.</summary>
        public static void Rotate(string path, string older, long maxBytes) {
            if (Length(path) < maxBytes) return;
            Exclusively(() => {
                // Another process may have done it while this one waited.
                long length = Length(path);
                if (length < maxBytes) return;
                // Logs of earlier versions had no limit: such a file is not kept as the older one.
                if (length > maxBytes * 2) File.Delete(path);
                else File.Move(path, older, true);
            });
        }

        /// <summary>Deletes the oldest files until the folder fits.</summary>
        public static void Trim(string folder, long maxBytes) {
            if (!Directory.Exists(folder)) return;
            Exclusively(() => {
                long total = 0;
                foreach (FileInfo file in new DirectoryInfo(folder).GetFiles().OrderByDescending(f => f.LastWriteTimeUtc)) {
                    total += file.Length;
                    if (total <= maxBytes) continue;
                    try { file.Delete(); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                }
            });
        }

        private static long Length(string path) {
            var file = new FileInfo(path);
            return file.Exists ? file.Length : 0;
        }

        // Explorer, its helpers and the app write the same files.
        private static void Exclusively(Action work) {
            using (var mutex = new Mutex(false, @"Local\ApkShell.DetailedLog.Space")) {
                bool owned;
                try { owned = mutex.WaitOne(1000); } catch (AbandonedMutexException) { owned = true; }
                if (!owned) return;
                try {
                    work();
                } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                    // A file in use is handled by a later write.
                } finally {
                    mutex.ReleaseMutex();
                }
            }
        }
    }
}
