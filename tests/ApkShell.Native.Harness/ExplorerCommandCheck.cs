using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using ApkShell.Native;

internal static unsafe partial class Harness {
    private static readonly Guid ExplorerCommandClsid = new("0B6C1F2A-7D34-4E5B-9A18-3C2D4E5F6071");
    private static readonly Guid IidExplorerCommand = new("a08ce4d0-fa25-44ab-b57c-c7b1c323e0b9");
    private static readonly Guid IidShellItemArray = new("b63ea76d-1f85-456f-a19c-48159efa858b");

    // Walks the Windows 11 command tree for one file the way Explorer does.
    private static void ExplorerCommandTree(delegate* unmanaged<Guid*, Guid*, nint*, int> getClassObject, string file, bool report) {
        var root = (IExplorerCommand)Create(getClassObject, ExplorerCommandClsid, IidExplorerCommand);
        IShellItemArray items = ItemsFor(file);
        try {
            Check(root.GetState(items, 0, out uint state) == 0 && state == 0u, "command state " + state);
            Check(root.GetTitle(items, out nint title) == 0 && title != 0, "command title");
            string? text = Marshal.PtrToStringUni(title);
            Marshal.FreeCoTaskMem(title);
            int count = Walk(root, 0);
            Check(count > 3, "command tree has " + count + " entries");
            if (report) Console.WriteLine($"cmd   {Path.GetFileName(file)} title=\"{text}\" entries={count}");
        } finally {
            Release(root);
            if ((object)items is ComObject com) com.FinalRelease();
        }
    }

    private static int Walk(IExplorerCommand command, int depth) {
        if (command.GetFlags(out uint flags) != 0 || (flags & 0x1u) == 0) return 0;
        Check(depth == 0, "Explorer cannot show a nested submenu");
        Check(command.EnumSubCommands(out IEnumExplorerCommand? children) == 0 && children != null, "EnumSubCommands");
        int count = 0;
        nint child;
        uint fetched;
        while (children!.Next(1, &child, &fetched) == 0 && fetched == 1) {
            var sub = (IExplorerCommand)Wrappers.GetOrCreateObjectForComInstance(child, CreateObjectFlags.UniqueInstance);
            Marshal.Release(child);
            sub.GetFlags(out uint subFlags);
            if ((subFlags & 0x8u) == 0) {
                Check(sub.GetTitle(null, out nint name) == 0 && name != 0, "sub title");
                Marshal.FreeCoTaskMem(name);
            }
            count += 1 + Walk(sub, depth + 1);
            Release(sub);
        }
        Release(children);
        return count;
    }

    private static IShellItemArray ItemsFor(string file) {
        Guid iidItem = new("43826d1e-e718-42ee-bc55-a1e261c37bfe");
        Check(SHCreateItemFromParsingName(Path.GetFullPath(file), 0, &iidItem, out nint item) == 0, "SHCreateItemFromParsingName");
        Check(SHCreateShellItemArrayFromShellItem(item, IidShellItemArray, out nint array) == 0, "SHCreateShellItemArrayFromShellItem");
        Marshal.Release(item);
        var result = (IShellItemArray)Wrappers.GetOrCreateObjectForComInstance(array, CreateObjectFlags.UniqueInstance);
        Marshal.Release(array);
        return result;
    }

    [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHCreateItemFromParsingName(string path, nint bindContext, Guid* riid, out nint item);

    [LibraryImport("shell32.dll")]
    private static partial int SHCreateShellItemArrayFromShellItem(nint item, in Guid riid, out nint array);
}
