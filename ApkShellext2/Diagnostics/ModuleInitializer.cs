using System.Runtime.CompilerServices;

namespace ApkShellext2.Diagnostics {
    /// <summary>Installs error-log hooks on assembly load; must stay trivial and never throw.</summary>
    internal static class ModuleBootstrap {
        [ModuleInitializer]
        internal static void Initialize() {
            ErrorLog.EnsureHooks();
        }
    }
}
