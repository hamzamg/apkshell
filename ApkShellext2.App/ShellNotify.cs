using System.Runtime.InteropServices;

namespace ApkShellext2.App;

// Tells Explorer that file associations changed so it reloads icon handlers.
internal static class ShellNotify {
    private const int ShcneAssocChanged = 0x08000000;

    public static void AssociationsChanged() => SHChangeNotify(ShcneAssocChanged, 0, 0, 0);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, nint item1, nint item2);
}
