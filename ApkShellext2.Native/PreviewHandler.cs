#nullable enable
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using ApkShellext2.Diagnostics;

namespace ApkShellext2.Native {
    // Preview pane handler hosted by prevhost.exe; reads by path so every package format works.
    [GeneratedComClass]
    internal sealed unsafe partial class PreviewHandler : IInitializeWithFile, IObjectWithSite, IOleWindow, IPreviewHandler, IPreviewHandlerVisuals {
        private const string ModuleName = "PreviewHandlerAot";
        private static readonly Guid IidPreviewHandlerFrame = new("fec87aaf-35f9-447a-adb7-20234491401a");

        private string? _path;
        private nint _site;
        private nint _parent;
        private Rect _rect;
        private nint _hwnd;
        private nint _hbitmap;
        private PreviewContent? _content;
        private Color _back = SystemColors.Window;
        private Color _fore = SystemColors.WindowText;
        private string _fontFamily = "Segoe UI";
        private float _fontPixels = 12f;

        public int Initialize(string pszFilePath, uint grfMode) {
            if (string.IsNullOrEmpty(pszFilePath)) return HResults.E_INVALIDARG;
            if (_path != null) return HResults.E_UNEXPECTED;
            _path = pszFilePath;
            return HResults.S_OK;
        }

        public int SetSite(nint pUnkSite) {
            if (_site != 0) Marshal.Release(_site);
            _site = pUnkSite;
            if (_site != 0) Marshal.AddRef(_site);
            return HResults.S_OK;
        }

        public int GetSite(Guid* riid, nint* ppvSite) {
            *ppvSite = 0;
            if (_site == 0) return HResults.E_FAIL;
            return Marshal.QueryInterface(_site, in *riid, out *ppvSite);
        }

        public int GetWindow(out nint phwnd) {
            phwnd = _hwnd;
            return _hwnd != 0 ? HResults.S_OK : HResults.E_FAIL;
        }

        public int ContextSensitiveHelp(int fEnterMode) => HResults.E_NOTIMPL;

        public int SetWindow(nint hwnd, Rect* prc) {
            if (hwnd == 0 || prc == null) return HResults.E_INVALIDARG;
            _parent = hwnd;
            _rect = *prc;
            if (_hwnd != 0) {
                PreviewWindow.Reparent(_hwnd, _parent);
                PreviewWindow.Move(_hwnd, _rect);
                Redraw();
            }
            return HResults.S_OK;
        }

        public int SetRect(Rect* prc) {
            if (prc == null) return HResults.E_INVALIDARG;
            _rect = *prc;
            if (_hwnd != 0) {
                PreviewWindow.Move(_hwnd, _rect);
                Redraw();
            }
            return HResults.S_OK;
        }

        public int DoPreview() {
            if (_path == null || _parent == 0) return HResults.E_UNEXPECTED;
            try {
                _content ??= PreviewRenderer.Load(_path, ModuleName);
                if (_hwnd == 0) _hwnd = PreviewWindow.Create(_parent, _rect);
                Redraw();
                return HResults.S_OK;
            } catch (Exception ex) {
                ErrorLog.Error(ModuleName, "DoPreview failed", ex);
                return Exports.Failure(ex);
            }
        }

        public int Unload() {
            if (_hwnd != 0) {
                PreviewWindow.DestroyWindow(_hwnd);
                _hwnd = 0;
            }
            FreeBitmap();
            _content?.Dispose();
            _content = null;
            _path = null;
            return HResults.S_OK;
        }

        public int SetFocus() => HResults.S_FALSE;

        public int QueryFocus(out nint phwnd) {
            phwnd = 0;
            return HResults.S_FALSE;
        }

        // Nothing here takes keys, so every accelerator goes to the frame as the guidelines ask.
        public int TranslateAccelerator(nint pmsg) {
            if (_site == 0) return HResults.S_FALSE;
            if (Marshal.QueryInterface(_site, in IidPreviewHandlerFrame, out nint framePtr) < 0) return HResults.S_FALSE;
            try {
                var frame = (IPreviewHandlerFrame)Exports.Wrappers.GetOrCreateObjectForComInstance(framePtr, CreateObjectFlags.UniqueInstance);
                int hr = frame.TranslateAccelerator(pmsg);
                if ((object)frame is ComObject com) com.FinalRelease();
                return hr;
            } finally {
                Marshal.Release(framePtr);
            }
        }

        public int SetBackgroundColor(uint color) {
            _back = FromColorRef(color);
            Redraw();
            return HResults.S_OK;
        }

        public int SetTextColor(uint color) {
            _fore = FromColorRef(color);
            Redraw();
            return HResults.S_OK;
        }

        // LOGFONTW: lfHeight at offset 0, lfFaceName (32 chars) at offset 28.
        public int SetFont(nint plf) {
            if (plf == 0) return HResults.E_INVALIDARG;
            int height = *(int*)plf;
            string face = new string((char*)(plf + 28));
            if (face.Length > 0) _fontFamily = face;
            if (height != 0) _fontPixels = Math.Abs(height);
            Redraw();
            return HResults.S_OK;
        }

        private static Color FromColorRef(uint c) => Color.FromArgb((int)(c & 0xFF), (int)(c >> 8 & 0xFF), (int)(c >> 16 & 0xFF));

        private void Redraw() {
            if (_hwnd == 0 || _content == null) return;
            var size = new Size(_rect.Right - _rect.Left, _rect.Bottom - _rect.Top);
            if (size.Width <= 0 || size.Height <= 0) return;
            nint next;
            using (Bitmap bmp = PreviewRenderer.Layout(_content, size, _back, _fore, _fontFamily, _fontPixels)) next = bmp.GetHbitmap();
            PreviewWindow.Show(_hwnd, next);
            FreeBitmap();
            _hbitmap = next;
        }

        private void FreeBitmap() {
            if (_hbitmap != 0) PreviewWindow.DeleteObject(_hbitmap);
            _hbitmap = 0;
        }
    }
}
