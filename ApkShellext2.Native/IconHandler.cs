#nullable enable
using System;
using System.Drawing;
using System.IO;
using ApkShellext2.Diagnostics;

namespace ApkShellext2.Native {
    // IExtractIconW draws the package icon; IPersistFile carries the item path.
    [System.Runtime.InteropServices.Marshalling.GeneratedComClass]
    internal sealed unsafe partial class IconHandler : PersistFileHandler, IExtractIconW {
        private const string ModuleName = "IconHandlerAot";
        private const uint GilNotFilename = 0x00000008;
        private const uint GilDontCache = 0x00000010;

        protected override Guid ClassId => Exports.IconHandlerClsid;

        public int GetIconLocation(uint uFlags, char* pszIconFile, uint cchMax, int* piIndex, uint* pwFlags) {
            if (piIndex == null || pwFlags == null) return HResults.E_POINTER;
            *piIndex = 0;
            *pwFlags = GilNotFilename | GilDontCache;
            return HResults.S_OK;
        }

        public int Extract(char* pszFile, uint nIconIndex, nint* phiconLarge, nint* phiconSmall, uint nIconSize) {
            if (phiconLarge != null) *phiconLarge = 0;
            if (phiconSmall != null) *phiconSmall = 0;
            try {
                // Null handles with S_OK make the shell keep its generic icon.
                if (string.IsNullOrEmpty(SelectedPath) || !File.Exists(SelectedPath)) return HResults.S_OK;
                uint large = nIconSize & 0xFFFF;
                uint small = nIconSize >> 16;
                if (large > 0 && phiconLarge != null) *phiconLarge = HandleOf(IconRenderer.Render(SelectedPath, large, ModuleName));
                if (small > 0 && phiconSmall != null) *phiconSmall = HandleOf(IconRenderer.Render(SelectedPath, small, ModuleName));
                return HResults.S_OK;
            } catch (Exception ex) {
                ErrorLog.Error(ModuleName, "Extract failed for " + Path.GetFileName(SelectedPath ?? string.Empty), ex);
                return Exports.Failure(ex);
            }
        }

        private static nint HandleOf(Icon? icon) => icon == null ? 0 : icon.Handle;
    }
}
