using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Threading;
using ApkQuickReader;
using ApkShellext2.Diagnostics;
using ApkShellext2.Interop;
using ApkShellext2.Registration;
using STATSTG = System.Runtime.InteropServices.ComTypes.STATSTG;

namespace ApkShellext2.Shell.Native {
    /// <summary>Thumbnail handler; stream input is copied to a bounded temp file.</summary>
    [ComVisible(true)]
    [Guid("D747C5A7-2F66-4B7D-8301-8531838E4ED3")]
    [ProgId(ShellGuids.ThumbnailProgId)]
    [ClassInterface(ClassInterfaceType.None)]
    public sealed class ThumbnailHandlerNative : IThumbnailProviderNative, IInitializeWithFileNative, IInitializeWithStreamNative {
        private const string ModuleName = "ThumbnailHandlerNative";
        private const string TemporaryDirectoryName = "ApkShellext2";
        private const uint WtsatArgb = 2;
        private const int CopyBufferSize = 81920;
        private const int StatFlagNoName = 1;
        private const int StaleCopyHours = 24;

        private string selectedPath;
        private string temporaryPath;

        /// <summary>Deletes an unrendered copy; swallows all, a throwing finalizer kills.</summary>
        ~ThumbnailHandlerNative() {
            try {
                DeleteTemporaryFile();
            } catch {
            }
        }

        public int Initialize(string pszFilePath, uint grfMode) {
            try {
                SweepStaleCopies();
                DeleteTemporaryFile();
                selectedPath = pszFilePath;
                return HResult.S_OK;
            } catch (Exception ex) {
                ErrorLog.Error(ModuleName, "Initialize failed", ex);
                return HResult.E_FAIL;
            }
        }

        public int Initialize(IStream pstream, uint grfMode) {
            try {
                if (pstream == null) {
                    return HResult.E_INVALIDARG;
                }
                SweepStaleCopies();
                DeleteTemporaryFile();
                selectedPath = null;

                long declared = DeclaredLength(pstream);
                if (declared > SafeArchive.MAX_BASE_APK) {
                    ErrorLog.Warn(ModuleName,
                        "Thumbnail stream declares " + declared + " bytes, more than the " + SafeArchive.MAX_BASE_APK + "-byte container limit; refused without copying",
                        null);
                    return HResult.E_FILE_TOO_LARGE;
                }

                string path = TemporaryFilePath();
                try {
                    int hr = CopyStreamTo(pstream, path);
                    if (hr != HResult.S_OK) {
                        TryDelete(path);
                        return hr;
                    }
                } catch {
                    TryDelete(path);
                    throw;
                }

                temporaryPath = path;
                selectedPath = path;
                return HResult.S_OK;
            } catch (Exception ex) {
                ErrorLog.Error(ModuleName, "Initialize from stream failed", ex);
                return HResult.E_FAIL;
            }
        }

        public int GetThumbnail(uint cx, out IntPtr phbmp, out uint pdwAlpha) {
            phbmp = IntPtr.Zero;
            pdwAlpha = 0;
            try {
                if (string.IsNullOrEmpty(selectedPath) || !File.Exists(selectedPath))
                    return HResult.S_FALSE;
                if (cx == 0)
                    return HResult.S_FALSE;

                // Sizes beyond the icon decode budget are refused rather than allocated.
                try {
                    IconDecodeLimits.ValidateRenderTarget(new Size((int)cx, (int)cx), "thumbnail");
                } catch (InvalidDataException ex) {
                    ErrorLog.Warn(ModuleName, "Thumbnail size " + cx + " is refused: " + ex.Message, ex);
                    return HResult.S_FALSE;
                }

                Bitmap thumbnail = ThumbnailRenderer.Render(selectedPath, cx, ModuleName);
                if (thumbnail == null)
                    return HResult.S_FALSE;

                phbmp = thumbnail.GetHbitmap();
                pdwAlpha = WtsatArgb;
                return HResult.S_OK;
            } catch (Exception ex) {
                phbmp = IntPtr.Zero;
                pdwAlpha = 0;
                ErrorLog.Error(ModuleName, "GetThumbnail failed for " + Path.GetFileName(selectedPath ?? string.Empty), ex);
                return HResult.S_FALSE;
            } finally {
                // Delete the copy now; keeping it would leave attacker-sized files behind.
                DeleteTemporaryFile();
            }
        }

        /// <summary>Reads the declared size with STATFLAG_NONAME, so no string needs freeing.</summary>
        private static long DeclaredLength(IStream pstream) {
            try {
                STATSTG stat;
                pstream.Stat(out stat, StatFlagNoName);
                return stat.cbSize;
            } catch (NotSupportedException) {
                return 0;
            } catch (COMException) {
                return 0;
            }
        }

        private static string TemporaryFilePath() {
            string directory = Path.Combine(Path.GetTempPath(), TemporaryDirectoryName);
            Directory.CreateDirectory(directory);
            return Path.Combine(directory, "thumb-" + Guid.NewGuid().ToString("N") + ".apk");
        }

        /// <summary>Copies at most the container limit, even when the declared size lies.</summary>
        private static int CopyStreamTo(IStream pstream, string path) {
            long total = 0;
            IntPtr read = Marshal.AllocHGlobal(sizeof(int));
            try {
                using (FileStream file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, CopyBufferSize)) {
                    byte[] buffer = new byte[CopyBufferSize];
                    while (true) {
                        Marshal.WriteInt32(read, 0);
                        pstream.Read(buffer, buffer.Length, read);
                        int count = Marshal.ReadInt32(read);
                        if (count < 0 || count > buffer.Length) {
                            throw new InvalidDataException("IStream.Read reported " + count + " bytes for a " + buffer.Length + "-byte buffer");
                        }
                        if (count == 0) {
                            return HResult.S_OK;
                        }
                        total += count;
                        if (total > SafeArchive.MAX_BASE_APK) {
                            ErrorLog.Warn(ModuleName,
                                "Thumbnail stream is larger than the " + SafeArchive.MAX_BASE_APK + "-byte container limit; copy stopped",
                                null);
                            return HResult.E_FILE_TOO_LARGE;
                        }
                        file.Write(buffer, 0, count);
                    }
                }
            } finally {
                Marshal.FreeHGlobal(read);
            }
        }

        /// <summary>Deletes the copy once; Interlocked.Exchange settles render vs finalizer.</summary>
        private void DeleteTemporaryFile() {
            string path = Interlocked.Exchange(ref temporaryPath, null);
            if (path == null) {
                return;
            }
            try {
                File.Delete(path);
            } catch (IOException ex) {
                ErrorLog.Warn(ModuleName, "Could not delete the temporary thumbnail " + path + ": " + ex.Message, ex);
            } catch (UnauthorizedAccessException ex) {
                ErrorLog.Warn(ModuleName, "Could not delete the temporary thumbnail " + path + ": " + ex.Message, ex);
            }
        }

        /// <summary>Best-effort removal of abandoned copies older than StaleCopyHours.</summary>
        private static void SweepStaleCopies() {
            try {
                string directory = Path.Combine(Path.GetTempPath(), TemporaryDirectoryName);
                if (!Directory.Exists(directory)) {
                    return;
                }
                DateTime limit = DateTime.UtcNow.AddHours(-StaleCopyHours);
                foreach (string file in Directory.GetFiles(directory, "thumb-*.apk")) {
                    try {
                        if (File.GetLastWriteTimeUtc(file) < limit) {
                            File.Delete(file);
                        }
                    } catch (IOException) {
                    } catch (UnauthorizedAccessException) {
                    }
                }
            } catch (IOException) {
            } catch (UnauthorizedAccessException) {
            }
        }

        private static void TryDelete(string path) {
            try {
                File.Delete(path);
            } catch (IOException) {
            } catch (UnauthorizedAccessException) {
            }
        }

        /// <summary>Called by regasm per class; registers every handler of the assembly.</summary>
        [ComRegisterFunction]
        public static void Register(Type serverType) {
            ShellRegistrar.RegisterFromComRegistration(serverType);
        }

        [ComUnregisterFunction]
        public static void Unregister(Type serverType) {
            ShellRegistrar.UnregisterFromComUnregistration(serverType);
        }
    }
}
