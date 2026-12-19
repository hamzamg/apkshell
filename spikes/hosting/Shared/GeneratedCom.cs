using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

namespace ApkSpike;

// Source-generated COM definitions used by the NativeAOT variants.
internal static class Iids
{
    public static readonly Guid IUnknown = new("00000000-0000-0000-C000-000000000046");
    public static readonly Guid IClassFactory = new("00000001-0000-0000-C000-000000000046");
    public static readonly Guid IStream = new("0000000c-0000-0000-C000-000000000046");
    public static readonly Guid IInitializeWithStream = new("b824b49d-22ac-4161-ac8a-9916e8fa3f7f");
    public static readonly Guid IThumbnailProvider = new("e357fccd-a995-4576-b01f-234630154e96");
    public static readonly Guid IExplorerCommand = new("a08ce4d0-fa25-44ab-b57c-c7b1c323e0b9");
}

[GeneratedComInterface]
[Guid("00000001-0000-0000-C000-000000000046")]
internal partial interface IClassFactory
{
    [PreserveSig]
    int CreateInstance(nint outer, in Guid riid, out nint ppv);

    [PreserveSig]
    int LockServer(int fLock);
}

[GeneratedComInterface]
[Guid("0000000c-0000-0000-C000-000000000046")]
internal unsafe partial interface IStream
{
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
internal partial interface IInitializeWithStream
{
    [PreserveSig]
    int Initialize(nint pstm, uint grfMode);
}

[GeneratedComInterface]
[Guid("e357fccd-a995-4576-b01f-234630154e96")]
internal partial interface IThumbnailProvider
{
    [PreserveSig]
    int GetThumbnail(uint cx, out nint phbmp, out int pdwAlpha);
}

[GeneratedComInterface]
[Guid("a08ce4d0-fa25-44ab-b57c-c7b1c323e0b9")]
internal partial interface IExplorerCommand
{
    [PreserveSig]
    int GetTitle(nint items, out nint name);

    [PreserveSig]
    int GetIcon(nint items, out nint icon);

    [PreserveSig]
    int GetToolTip(nint items, out nint tip);

    [PreserveSig]
    int GetCanonicalName(out Guid guid);

    [PreserveSig]
    int GetState(nint items, int okToBeSlow, out uint state);

    [PreserveSig]
    int Invoke(nint items, nint bindCtx);

    [PreserveSig]
    int GetFlags(out uint flags);

    [PreserveSig]
    int EnumSubCommands(out nint enumCommands);
}

// Read-only Stream over a native IStream pointer.
internal sealed unsafe class ComStreamReader : Stream
{
    private readonly IStream _stream;

    public ComStreamReader(IStream stream) => _stream = stream;

    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => false;

    public override long Length
    {
        get
        {
            long pos = Position;
            ulong end;
            Check(_stream.Seek(0, 2, &end));
            Position = pos;
            return (long)end;
        }
    }

    public override long Position
    {
        get
        {
            ulong p;
            Check(_stream.Seek(0, 1, &p));
            return (long)p;
        }
        set => Seek(value, SeekOrigin.Begin);
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        uint read;
        fixed (byte* p = &buffer[offset])
        {
            int hr = _stream.Read(p, (uint)count, &read);
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);
        }
        return (int)read;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        ulong p;
        Check(_stream.Seek(offset, (uint)origin, &p));
        return (long)p;
    }

    public override void Flush() { }
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    private static void Check(int hr)
    {
        if (hr < 0) Marshal.ThrowExceptionForHR(hr);
    }
}
