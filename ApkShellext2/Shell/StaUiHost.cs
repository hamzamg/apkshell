using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using ApkShellext2.Diagnostics;
using ApkShellext2.Properties;
using Microsoft.VisualBasic;

namespace ApkShellext2.Shell {
    /// <summary>Lazy STA thread for windowed menu actions, kept off the shell's thread.</summary>
    public static class StaUiHost {
        private static readonly object Gate = new object();
        private static readonly ManualResetEventSlim Ready = new ManualResetEventSlim(false);

        private static Thread thread;
        private static Control marshal;
        private static Preferences settingFormInstance;

        /// <summary>True on the dedicated UI thread.</summary>
        public static bool IsPumpThread {
            get { return thread != null && Thread.CurrentThread == thread; }
        }

        /// <summary>Shows the XML entry prompt; returns the entered text, "" when dismissed.</summary>
        public static string Prompt(string prompt, string defaultEntry) {
            return Send(() => Interaction.InputBox(prompt, Resources.strXmlEntryTitle, defaultEntry ?? ""));
        }

        /// <summary>Shows the folder picker; returns the chosen folder, or null on cancel.</summary>
        public static string PickFolder() {
            return Send(() => FolderPicker.Pick(Resources.strPickFolderTitle));
        }

        /// <summary>Opens the Preferences form, reusing the open modeless instance.</summary>
        public static void ShowPreferences(IReadOnlyList<string> selectedPaths) {
            Send(() => ShowPreferencesCore(selectedPaths));
        }

        /// <summary>Sets clipboard text on this STA thread; a held clipboard throws.</summary>
        public static void SetClipboardText(string text) {
            if (string.IsNullOrEmpty(text)) return;
            Send(() => Clipboard.SetText(text));
        }

        /// <summary>Exports package info to CSV in the background; failures are shown.</summary>
        public static void ExportCsv(IReadOnlyList<string> selectedPaths) {
            if (selectedPaths == null || selectedPaths.Count == 0) return;
            var paths = new List<string>(selectedPaths);

            string target = Send(() => AskExportPath(paths));
            if (string.IsNullOrEmpty(target)) return;

            var cancellation = new CancellationTokenSource();
            CsvExportProgressForm progress = null;
            try {
                progress = Send(() => ShowExportProgress(paths.Count, cancellation));
            } catch (Exception ex) {
                ErrorLog.Warn(typeof(StaUiHost).Name, "Could not show the CSV export progress window", ex);
            }

            CsvExportProgressForm window = progress;
            ThreadPool.QueueUserWorkItem(state => WriteCsvFile(paths, target, cancellation, window));
        }

        private static string AskExportPath(IReadOnlyList<string> paths) {
            using (var dialog = new SaveFileDialog()) {
                dialog.Title = Resources.strExportCsvTitle;
                dialog.FileName = PackageCsvWriter.DefaultFileName;
                dialog.DefaultExt = "csv";
                dialog.AddExtension = true;
                dialog.OverwritePrompt = true;
                dialog.Filter = "CSV (*.csv)|*.csv|All files (*.*)|*.*";
                try {
                    string folder = Path.GetDirectoryName(Path.GetFullPath(paths[0]));
                    if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder)) {
                        dialog.InitialDirectory = folder;
                    }
                } catch (Exception) {
                    // an unusable first path leaves the dialog at its default folder
                }
                return dialog.ShowDialog() == DialogResult.OK ? dialog.FileName : null;
            }
        }

        private static CsvExportProgressForm ShowExportProgress(int total, CancellationTokenSource cancellation) {
            var form = new CsvExportProgressForm(total, cancellation);
            form.Show();
            return form;
        }

        private static void WriteCsvFile(
            IReadOnlyList<string> paths,
            string target,
            CancellationTokenSource cancellation,
            CsvExportProgressForm progress) {
            string temp = null;
            try {
                // Write to a temp file first so a failure never leaves a half-written CSV.
                string folder = Path.GetDirectoryName(target);
                temp = Path.Combine(folder,
                    Path.GetFileName(target) + "." + Guid.NewGuid().ToString("N") + ".tmp");

                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                    PackageCsvWriter.Write(stream, paths, null, cancellation.Token,
                        (done, total) => ReportProgress(progress, done, total));
                }

                if (File.Exists(target)) File.Replace(temp, target, null);
                else File.Move(temp, target);
                temp = null;
            } catch (Exception ex) {
                ErrorLog.Error(typeof(StaUiHost).Name, "Could not export the package list to " + target, ex);
                ShowExportFailed();
            } finally {
                if (temp != null) {
                    try {
                        File.Delete(temp);
                    } catch (Exception) {
                        // the temporary file is already best-effort cleanup
                    }
                }
                CloseProgress(progress);
            }
        }

        private static void ReportProgress(CsvExportProgressForm form, int done, int total) {
            if (form == null || form.IsDisposed) return;
            try {
                form.BeginInvoke((Action)(() => form.SetProgress(done, total)));
            } catch (ObjectDisposedException) {
                // the window is gone
            } catch (InvalidOperationException) {
                // the progress window was closed while the export was still running
            }
        }

        private static void CloseProgress(CsvExportProgressForm form) {
            if (form == null || form.IsDisposed) return;
            try {
                Send(() => {
                    if (!form.IsDisposed) form.Close();
                });
            } catch (Exception ex) {
                ErrorLog.Warn(typeof(StaUiHost).Name, "Could not close the CSV export progress window", ex);
            }
        }

        private static void ShowExportFailed() {
            try {
                Send(() => MessageBox.Show(Resources.strExportCsvFailed, Resources.strExportCsvTitle,
                    MessageBoxButtons.OK, MessageBoxIcon.Error));
            } catch (Exception ex) {
                ErrorLog.Warn(typeof(StaUiHost).Name, "Could not show the CSV export error", ex);
            }
        }

        public static void Send(Action action) {
            if (action == null) throw new ArgumentNullException("action");
            Send(() => {
                action();
                return true;
            });
        }

        public static T Send<T>(Func<T> func) {
            if (func == null) throw new ArgumentNullException("func");
            if (IsPumpThread) return func();

            EnsureStarted();
            Control target = marshal;
            if (target == null) throw new InvalidOperationException("The menu UI thread is not available.");

            T result = default(T);
            Exception error = null;
            var done = new ManualResetEventSlim(false);
            target.BeginInvoke((Action)(() => {
                try {
                    result = func();
                } catch (Exception ex) {
                    error = ex;
                } finally {
                    done.Set();
                }
            }));
            done.Wait();
            if (error != null) throw new InvalidOperationException("The menu UI thread failed.", error);
            return result;
        }

        private static void EnsureStarted() {
            if (Ready.IsSet) return;
            lock (Gate) {
                if (Ready.IsSet) return;
                var t = new Thread(Pump) {
                    IsBackground = true,
                    Name = "ApkShellext2.UI"
                };
                t.SetApartmentState(ApartmentState.STA);
                thread = t;
                t.Start();
            }
            Ready.Wait();
        }

        private static void Pump() {
            try {
                var control = new Control();
                control.CreateControl();
                marshal = control;
            } catch (Exception ex) {
                ErrorLog.Warn(typeof(StaUiHost).Name, "Could not start the menu UI thread", ex);
            } finally {
                Ready.Set();
            }
            if (marshal != null) {
                Application.Run();
            }
        }

        private static void ShowPreferencesCore(IReadOnlyList<string> selectedPaths) {
            if (settingFormInstance == null || settingFormInstance.IsDisposed) {
                settingFormInstance = new Preferences();
                settingFormInstance.FormClosed += (s, e) => settingFormInstance = null;
                settingFormInstance.currentFile = selectedPaths[0];
                settingFormInstance.Show();
            } else {
                settingFormInstance.currentFile = selectedPaths[0];
                if (settingFormInstance.WindowState == FormWindowState.Minimized)
                    settingFormInstance.WindowState = FormWindowState.Normal;
                settingFormInstance.Activate();
                settingFormInstance.BringToFront();
            }
        }
    }
}
