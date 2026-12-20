#nullable enable
using System;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace ApkShell.Native {
    // Shell interfaces as source-generated COM; layouts follow the Windows SDK headers.
    internal static class Iids {
        public static readonly Guid IUnknown = new("00000000-0000-0000-C000-000000000046");
        public static readonly Guid IClassFactory = new("00000001-0000-0000-C000-000000000046");
    }

    [GeneratedComInterface]
    [Guid("00000001-0000-0000-C000-000000000046")]
    internal partial interface IClassFactory {
        [PreserveSig]
        int CreateInstance(nint outer, in Guid riid, out nint ppv);

        [PreserveSig]
        int LockServer(int fLock);
    }

    [GeneratedComInterface]
    [Guid("0000010c-0000-0000-C000-000000000046")]
    internal partial interface IPersist {
        [PreserveSig]
        int GetClassID(out Guid pClassID);
    }

    [GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
    [Guid("0000010b-0000-0000-C000-000000000046")]
    internal partial interface IPersistFile : IPersist {
        [PreserveSig]
        int IsDirty();

        [PreserveSig]
        int Load(string pszFileName, uint dwMode);

        [PreserveSig]
        int Save(nint pszFileName, int fRemember);

        [PreserveSig]
        int SaveCompleted(nint pszFileName);

        [PreserveSig]
        int GetCurFile(out nint ppszFileName);
    }

    [GeneratedComInterface]
    [Guid("000214FA-0000-0000-C000-000000000046")]
    internal unsafe partial interface IExtractIconW {
        [PreserveSig]
        int GetIconLocation(uint uFlags, char* pszIconFile, uint cchMax, int* piIndex, uint* pwFlags);

        [PreserveSig]
        int Extract(char* pszFile, uint nIconIndex, nint* phiconLarge, nint* phiconSmall, uint nIconSize);
    }

    [GeneratedComInterface]
    [Guid("0000000c-0000-0000-C000-000000000046")]
    internal unsafe partial interface IStream {
        [PreserveSig]
        int Read(byte* pv, uint cb, uint* pcbRead);

        [PreserveSig]
        int Write(byte* pv, uint cb, uint* pcbWritten);

        [PreserveSig]
        int Seek(long move, uint origin, ulong* newPosition);

        [PreserveSig]
        int SetSize(ulong newSize);

        [PreserveSig]
        int CopyTo(nint stm, ulong cb, ulong* read, ulong* written);

        [PreserveSig]
        int Commit(uint flags);

        [PreserveSig]
        int Revert();

        [PreserveSig]
        int LockRegion(ulong offset, ulong cb, uint type);

        [PreserveSig]
        int UnlockRegion(ulong offset, ulong cb, uint type);

        [PreserveSig]
        int Stat(void* statstg, uint flags);

        [PreserveSig]
        int Clone(nint* stm);
    }

    [GeneratedComInterface]
    [Guid("b824b49d-22ac-4161-ac8a-9916e8fa3f7f")]
    internal partial interface IInitializeWithStream {
        [PreserveSig]
        int Initialize(nint pstm, uint grfMode);
    }

    [GeneratedComInterface]
    [Guid("e357fccd-a995-4576-b01f-234630154e96")]
    internal partial interface IThumbnailProvider {
        [PreserveSig]
        int GetThumbnail(uint cx, out nint phbmp, out uint pdwAlpha);
    }

    [GeneratedComInterface]
    [Guid("00021500-0000-0000-C000-000000000046")]
    internal partial interface IQueryInfo {
        [PreserveSig]
        int GetInfoTip(uint dwFlags, out nint ppwszTip);

        [PreserveSig]
        int GetInfoFlags(out uint pdwFlags);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [GeneratedComInterface(StringMarshalling = StringMarshalling.Utf16)]
    [Guid("b7d14566-0509-4cce-a71f-0a554233bd9b")]
    internal partial interface IInitializeWithFile {
        [PreserveSig]
        int Initialize(string pszFilePath, uint grfMode);
    }

    [GeneratedComInterface]
    [Guid("FC4801A3-2BA9-11CF-A229-00AA003D7352")]
    internal unsafe partial interface IObjectWithSite {
        [PreserveSig]
        int SetSite(nint pUnkSite);

        [PreserveSig]
        int GetSite(Guid* riid, nint* ppvSite);
    }

    [GeneratedComInterface]
    [Guid("00000114-0000-0000-C000-000000000046")]
    internal partial interface IOleWindow {
        [PreserveSig]
        int GetWindow(out nint phwnd);

        [PreserveSig]
        int ContextSensitiveHelp(int fEnterMode);
    }

    [GeneratedComInterface]
    [Guid("8895b1c6-b41f-4c1c-a562-0d564250836f")]
    internal unsafe partial interface IPreviewHandler {
        [PreserveSig]
        int SetWindow(nint hwnd, Rect* prc);

        [PreserveSig]
        int SetRect(Rect* prc);

        [PreserveSig]
        int DoPreview();

        [PreserveSig]
        int Unload();

        [PreserveSig]
        int SetFocus();

        [PreserveSig]
        int QueryFocus(out nint phwnd);

        [PreserveSig]
        int TranslateAccelerator(nint pmsg);
    }

    [GeneratedComInterface]
    [Guid("196bf9a5-b346-4ef0-aa1e-5dcdb76768b1")]
    internal partial interface IPreviewHandlerVisuals {
        [PreserveSig]
        int SetBackgroundColor(uint color);

        [PreserveSig]
        int SetFont(nint plf);

        [PreserveSig]
        int SetTextColor(uint color);
    }

    [GeneratedComInterface]
    [Guid("fec87aaf-35f9-447a-adb7-20234491401a")]
    internal partial interface IPreviewHandlerFrame {
        [PreserveSig]
        int GetWindowContext(nint pinfo);

        [PreserveSig]
        int TranslateAccelerator(nint pmsg);
    }

    [GeneratedComInterface]
    [Guid("000214E8-0000-0000-C000-000000000046")]
    internal partial interface IShellExtInit {
        [PreserveSig]
        int Initialize(nint pidlFolder, nint pdtobj, nint hkeyProgID);
    }

    [GeneratedComInterface]
    [Guid("000214e4-0000-0000-c000-000000000046")]
    internal partial interface IContextMenu {
        [PreserveSig]
        int QueryContextMenu(nint hmenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);

        [PreserveSig]
        int InvokeCommand(nint pici);

        [PreserveSig]
        int GetCommandString(nuint idCmd, uint uType, nint pReserved, nint pszName, uint cchMax);
    }

    // Only GetData is declared: it is the first IDataObject method, so the vtable slot matches.
    [GeneratedComInterface]
    [Guid("0000010e-0000-0000-C000-000000000046")]
    internal unsafe partial interface IDataObjectGetData {
        [PreserveSig]
        int GetData(FormatEtc* format, StgMedium* medium);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct FormatEtc {
        public ushort Format;
        public nint Device;
        public uint Aspect;
        public int Index;
        public uint Tymed;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct StgMedium {
        public uint Tymed;
        public nint Handle;
        public nint ReleaseOwner;
    }

    [GeneratedComInterface]
    [Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
    internal partial interface IShellItem {
        [PreserveSig]
        int BindToHandler(nint pbc, nint bhid, nint riid, nint ppv);

        [PreserveSig]
        int GetParent(nint ppsi);

        [PreserveSig]
        int GetDisplayName(uint sigdnName, out nint ppszName);
    }

    // Slots up to GetItemAt keep the vtable aligned; only GetCount and GetItemAt are used.
    [GeneratedComInterface]
    [Guid("b63ea76d-1f85-456f-a19c-48159efa858b")]
    internal partial interface IShellItemArray {
        [PreserveSig]
        int BindToHandler(nint pbc, nint bhid, nint riid, nint ppvOut);

        [PreserveSig]
        int GetPropertyStore(int flags, nint riid, nint ppv);

        [PreserveSig]
        int GetPropertyDescriptionList(nint keyType, nint riid, nint ppv);

        [PreserveSig]
        int GetAttributes(int attribFlags, uint sfgaoMask, nint psfgaoAttribs);

        [PreserveSig]
        int GetCount(out uint pdwNumItems);

        [PreserveSig]
        int GetItemAt(uint dwIndex, out IShellItem? ppsi);
    }

    [GeneratedComInterface]
    [Guid("a08ce4d0-fa25-44ab-b57c-c7b1c323e0b9")]
    internal partial interface IExplorerCommand {
        [PreserveSig]
        int GetTitle(IShellItemArray? psiItemArray, out nint ppszName);

        [PreserveSig]
        int GetIcon(IShellItemArray? psiItemArray, out nint ppszIcon);

        [PreserveSig]
        int GetToolTip(IShellItemArray? psiItemArray, out nint ppszInfotip);

        [PreserveSig]
        int GetCanonicalName(out Guid pguidCommandName);

        [PreserveSig]
        int GetState(IShellItemArray? psiItemArray, int fOkToBeSlow, out uint pCmdState);

        [PreserveSig]
        int Invoke(IShellItemArray? psiItemArray, nint pbc);

        [PreserveSig]
        int GetFlags(out uint pFlags);

        [PreserveSig]
        int EnumSubCommands(out IEnumExplorerCommand? ppEnum);
    }

    [GeneratedComInterface]
    [Guid("a88826f8-186f-4987-aade-ea0cef8fbfe8")]
    internal unsafe partial interface IEnumExplorerCommand {
        [PreserveSig]
        int Next(uint celt, nint* pUICommand, uint* pceltFetched);

        [PreserveSig]
        int Skip(uint celt);

        [PreserveSig]
        int Reset();

        [PreserveSig]
        int Clone(out IEnumExplorerCommand? ppenum);
    }

    // PROPERTYKEY from propsys.h.
    [StructLayout(LayoutKind.Sequential)]
    internal struct PropertyKey {
        public Guid FormatId;
        public uint PropertyId;
    }

    [GeneratedComInterface]
    [Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99")]
    internal unsafe partial interface IPropertyStore {
        [PreserveSig]
        int GetCount(uint* cProps);

        [PreserveSig]
        int GetAt(uint iProp, PropertyKey* pkey);

        [PreserveSig]
        int GetValue(PropertyKey* key, void* pv);

        [PreserveSig]
        int SetValue(PropertyKey* key, void* propvar);

        [PreserveSig]
        int Commit();
    }

    [GeneratedComInterface]
    [Guid("c8e2d566-186e-4d49-bf41-6909ead56acc")]
    internal unsafe partial interface IPropertyStoreCapabilities {
        [PreserveSig]
        int IsPropertyWritable(PropertyKey* key);
    }
}