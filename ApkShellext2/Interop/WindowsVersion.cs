using System;
using System.Runtime.InteropServices;

namespace ApkShellext2.Interop {
    /// <summary>Real build from RtlGetVersion; Environment.OSVersion lies without a manifest.</summary>
    internal static class WindowsVersion {
        /// <summary>Win11 22H2, where Explorer prefers IExplorerCommand for the new context menu.</summary>
        internal const int ExplorerCommandMinimumBuild = 22621;

        //  -1 = not measured yet, 0 = measurement failed (treat as "older than Windows 11").
        private static int cachedBuild = -1;

        /// <summary>Host build, or 0 when RtlGetVersion failed so the Win11 gate stays closed.</summary>
        internal static int BuildNumber {
            get {
                int measured = cachedBuild;
                if (measured >= 0) {
                    return measured;
                }
                measured = ReadBuildNumber();
                cachedBuild = measured;
                return measured;
            }
        }

        /// <summary>Reads the build from RtlGetVersion uncached, so tests can skip the cache.</summary>
        internal static int ReadBuildNumber() {
            var versionInfo = new OSVERSIONINFOEXW();
            versionInfo.dwOSVersionInfoSize = (uint)Marshal.SizeOf(typeof(OSVERSIONINFOEXW));
            int status = NativeMethods.RtlGetVersion(ref versionInfo);
            if (HResult.Failed(status)) {
                return 0;
            }
            return (int)versionInfo.dwBuildNumber;
        }

        /// <summary>Pure predicate, parameterised so the gate can be tested on any host.</summary>
        internal static bool SupportsExplorerCommand(int buildNumber) {
            return buildNumber >= ExplorerCommandMinimumBuild;
        }

        /// <summary>Gate for this host.</summary>
        internal static bool SupportsExplorerCommand() {
            return SupportsExplorerCommand(BuildNumber);
        }
    }
}
