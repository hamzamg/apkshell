using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace ApkSpike;

// Reads the sample icon from a package stream and returns BGRA pixels.
internal static class IconRenderer
{
    public const long MaxEntryBytes = 8 * 1024 * 1024;

    public static byte[] RenderBgra(Stream package, int size, out int width, out int height)
    {
        using var zip = new ZipArchive(package, ZipArchiveMode.Read, leaveOpen: true);
        var manifest = zip.GetEntry("AndroidManifest.xml") ?? throw new InvalidDataException("No manifest");
        if (manifest.Length > MaxEntryBytes) throw new InvalidDataException("Manifest too large");
        var icon = zip.GetEntry("res/icon.png") ?? throw new InvalidDataException("No icon");
        if (icon.Length > MaxEntryBytes) throw new InvalidDataException("Icon too large");

        using var raw = new MemoryStream();
        using (var s = icon.Open()) s.CopyTo(raw);
        raw.Position = 0;

        using var src = new Bitmap(raw);
        using var dst = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(dst))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(src, 0, 0, size, size);
        }

        var data = dst.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try
        {
            var pixels = new byte[size * size * 4];
            for (int y = 0; y < size; y++)
                Marshal.Copy(data.Scan0 + y * data.Stride, pixels, y * size * 4, size * 4);
            width = size;
            height = size;
            return pixels;
        }
        finally
        {
            dst.UnlockBits(data);
        }
    }
}
