#nullable enable
using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using ApkQuickReader;
using ApkShellext2.Diagnostics;

namespace ApkShellext2.Native {
    // Reads the package straight from the shell's IStream: no temporary copy, no file handle kept.
    [GeneratedComClass]
    internal sealed unsafe partial class ThumbnailHandler : IInitializeWithStream, IThumbnailProvider {
        private const string ModuleName = "ThumbnailHandlerAot";
        private const uint WtsatArgb = 2;
        private const uint StatFlagNoName = 1;

        private IStream? _stream;

        public int Initialize(nint pstm, uint grfMode) {
            if (pstm == 0) return HResults.E_INVALIDARG;
            if (_stream != null) return HResults.E_UNEXPECTED;
            try {
                _stream = (IStream)Exports.Wrappers.GetOrCreateObjectForComInstance(pstm, CreateObjectFlags.UniqueInstance);
                long declared = DeclaredLength(_stream);
                if (declared > SafeArchive.MAX_BASE_APK) {
                    ErrorLog.Warn(ModuleName, "Thumbnail stream declares " + declared + " bytes; refused", null);
                    ReleaseStream();
                    return HResults.E_FILE_TOO_LARGE;
                }
                return HResults.S_OK;
            } catch (Exception ex) {
                ReleaseStream();
                ErrorLog.Error(ModuleName, "Initialize from stream failed", ex);
                return Exports.Failure(ex);
            }
        }

        public int GetThumbnail(uint cx, out nint phbmp, out uint pdwAlpha) {
            phbmp = 0;
            pdwAlpha = WtsatArgb;
            if (_stream == null) return HResults.E_UNEXPECTED;
            try {
                if (cx == 0) return HResults.S_FALSE;
                IconDecodeLimits.ValidateRenderTarget(new Size((int)Math.Min(cx, int.MaxValue), (int)Math.Min(cx, int.MaxValue)), "thumbnail");
                using var reader = new ComStreamReader(_stream);
                using Bitmap? thumbnail = ThumbnailRenderer.Render(reader, cx, ModuleName);
                if (thumbnail == null) return HResults.S_FALSE;
                phbmp = Gdi.CreateArgbHBitmap(thumbnail);
                return phbmp != 0 ? HResults.S_OK : HResults.E_FAIL;
            } catch (InvalidDataException ex) {
                ErrorLog.Warn(ModuleName, "Thumbnail size " + cx + " is refused: " + ex.Message, ex);
                return HResults.S_FALSE;
            } catch (Exception ex) {
                ErrorLog.Error(ModuleName, "GetThumbnail failed", ex);
                return HResults.S_FALSE;
            } finally {
                ReleaseStream();
            }
        }

        private static long DeclaredLength(IStream stream) {
            // STATSTG is 80 bytes on x64 with cbSize at offset 16.
            byte* stat = stackalloc byte[80];
            if (stream.Stat(stat, StatFlagNoName) < 0) return 0;
            return *(long*)(stat + 16);
        }

        // Drops the native stream at once so the shell can rename or delete the file.
        private void ReleaseStream() {
            if ((object?)_stream is ComObject com) com.FinalRelease();
            _stream = null;
        }
    }
}
