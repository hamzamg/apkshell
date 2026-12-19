#nullable enable
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using ApkShellext2.Diagnostics;

namespace ApkShellext2.Native {
    // IQueryInfo returns the tooltip text the ToolTipPattern setting expands to.
    [GeneratedComClass]
    internal sealed partial class InfoTipHandler : PersistFileHandler, IQueryInfo {
        private const string ModuleName = "InfoTipHandlerAot";

        protected override Guid ClassId => Exports.InfoTipHandlerClsid;

        public int GetInfoTip(uint dwFlags, out nint ppwszTip) {
            ppwszTip = 0;
            try {
                if (string.IsNullOrEmpty(SelectedPath) || !File.Exists(SelectedPath)) return HResults.S_FALSE;
                string tip = InfoTipRenderer.Render(SelectedPath, ModuleName);
                if (string.IsNullOrEmpty(tip)) return HResults.S_FALSE;
                ppwszTip = Marshal.StringToCoTaskMemUni(tip);
                return HResults.S_OK;
            } catch (Exception ex) {
                ErrorLog.Error(ModuleName, "GetInfoTip failed", ex);
                return Exports.Failure(ex);
            }
        }

        public int GetInfoFlags(out uint pdwFlags) {
            pdwFlags = 0;
            return HResults.S_OK;
        }
    }
}
