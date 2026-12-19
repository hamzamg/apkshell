using System.Runtime.InteropServices;
using ComIStream = System.Runtime.InteropServices.ComTypes.IStream;

namespace ApkSpike;

// Built-in COM interop hosted by comhost.dll: loads CoreCLR into the host.
[ComImport]
[Guid("b824b49d-22ac-4161-ac8a-9916e8fa3f7f")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IInitializeWithStreamH1
{
    [PreserveSig]
    int Initialize(ComIStream pstm, uint grfMode);
}

[ComImport]
[Guid("e357fccd-a995-4576-b01f-234630154e96")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IThumbnailProviderH1
{
    [PreserveSig]
    int GetThumbnail(uint cx, out nint phbmp, out int pdwAlpha);
}

[ComVisible(true)]
[Guid("6a1f3c52-8d0e-4b7a-9f61-2c4d8e7b0a11")]
[ClassInterface(ClassInterfaceType.None)]
public sealed class ThumbnailProviderH1 : IInitializeWithStreamH1, IThumbnailProviderH1
{
    private ComIStream? _stream;

    public int Initialize(ComIStream pstm, uint grfMode)
    {
        if (_stream != null) return Native.E_UNEXPECTED;
        _stream = pstm;
        return Native.S_OK;
    }

    public int GetThumbnail(uint cx, out nint phbmp, out int pdwAlpha)
    {
        phbmp = 0;
        pdwAlpha = 2;
        if (_stream == null) return Native.E_UNEXPECTED;
        try
        {
            using var reader = new BuiltInStreamReader(_stream);
            var bgra = IconRenderer.RenderBgra(reader, (int)Math.Clamp(cx, 16u, 1024u), out int w, out int h);
            phbmp = Native.CreateHBitmap(bgra, w, h);
            return phbmp != 0 ? Native.S_OK : Native.E_FAIL;
        }
        catch (Exception ex)
        {
            return ex.HResult < 0 ? ex.HResult : Native.E_FAIL;
        }
        finally
        {
            Marshal.FinalReleaseComObject(_stream);
            _stream = null;
        }
    }
}

// Read-only Stream over the built-in COM IStream projection.
internal sealed class BuiltInStreamReader : Stream
{
    private readonly ComIStream _s;

    public BuiltInStreamReader(ComIStream s) => _s = s;

    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => false;

    public override long Length
    {
        get
        {
            long pos = Position;
            long end = Seek(0, SeekOrigin.End);
            Position = pos;
            return end;
        }
    }

    public override long Position
    {
        get => Seek(0, SeekOrigin.Current);
        set => Seek(value, SeekOrigin.Begin);
    }

    public override unsafe int Read(byte[] buffer, int offset, int count)
    {
        int read = 0;
        byte[] tmp = offset == 0 ? buffer : new byte[count];
        _s.Read(tmp, count, (nint)(&read));
        if (offset != 0) Array.Copy(tmp, 0, buffer, offset, read);
        return read;
    }

    public override unsafe long Seek(long offset, SeekOrigin origin)
    {
        long pos = 0;
        _s.Seek(offset, (int)origin, (nint)(&pos));
        return pos;
    }

    public override void Flush() { }
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
