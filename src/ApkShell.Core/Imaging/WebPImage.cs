using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace ApkShell {
    /// <summary>Decodes a WebP image with the libwebp that ships next to this module.</summary>
    public static unsafe partial class WebPImage {
        private const string Library = "libwebp_x64.dll";
        private const int DecoderAbi = 0x0208;
        private static readonly nint Module = LoadModule();

        [StructLayout(LayoutKind.Sequential)]
        private struct Features {
            public int Width, Height, HasAlpha, HasAnimation, Format;
            private fixed uint _padding[5];
        }

        // RIFF container with the WEBP form type.
        public static bool IsWebP(byte[] data) =>
            data != null && data.Length >= 12 && data.AsSpan(0, 4).SequenceEqual("RIFF"u8) && data.AsSpan(8, 4).SequenceEqual("WEBP"u8);

        public static Bitmap Decode(byte[] data) {
            if (Module == 0) throw new DllNotFoundException(Library + " is not next to this module.");
            fixed (byte* source = data) {
                Features features;
                int status = WebPGetFeaturesInternal(source, (nuint)data.Length, &features, DecoderAbi);
                if (status != 0) throw new InvalidDataException("libwebp cannot read this image (status " + status + ").");
                if (features.Width < 1 || features.Height < 1) throw new InvalidDataException("the WebP image has no size");
                IconDecodeLimits.ValidateDeclaredSize(features.Width, features.Height, "WebP image");

                bool alpha = features.HasAlpha != 0;
                var bitmap = new Bitmap(features.Width, features.Height, alpha ? PixelFormat.Format32bppArgb : PixelFormat.Format24bppRgb);
                BitmapData target = null;
                byte* decoded = null;
                try {
                    target = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.WriteOnly, bitmap.PixelFormat);
                    nuint size = (nuint)target.Stride * (nuint)target.Height;
                    decoded = alpha
                        ? WebPDecodeBGRAInto(source, (nuint)data.Length, (byte*)target.Scan0, size, target.Stride)
                        : WebPDecodeBGRInto(source, (nuint)data.Length, (byte*)target.Scan0, size, target.Stride);
                    if (decoded == null) throw new InvalidDataException("libwebp cannot decode this image.");
                } finally {
                    if (target != null) bitmap.UnlockBits(target);
                    // Never hand out a half decoded picture.
                    if (decoded == null) bitmap.Dispose();
                }
                return bitmap;
            }
        }

        // A full path keeps Windows from picking a DLL of the same name from the current folder.
        private static nint LoadModule() {
            foreach (string folder in new[] { Diagnostics.ModuleLocation.Directory, AppContext.BaseDirectory }) {
                string path = string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, Library);
                if (path != null && File.Exists(path) && NativeLibrary.TryLoad(path, out nint module)) return module;
            }
            return 0;
        }

        [LibraryImport(Library)]
        private static partial int WebPGetFeaturesInternal(byte* data, nuint size, Features* features, int abi);

        [LibraryImport(Library)]
        private static partial byte* WebPDecodeBGRInto(byte* data, nuint size, byte* output, nuint outputSize, int stride);

        [LibraryImport(Library)]
        private static partial byte* WebPDecodeBGRAInto(byte* data, nuint size, byte* output, nuint outputSize, int stride);
    }
}
