using System;
using System.IO;
using System.IO.Compression;

// The few SharpZipLib types that the PNGDecrush submodule names, on top of .NET.

namespace ICSharpCode.SharpZipLib.Zip.Compression {
    /// <summary>Holds the level PNGDecrush asks for; the shim does not use it.</summary>
    internal sealed class Deflater {
        public Deflater(int level) => Level = level;

        public int Level { get; }
    }
}

namespace ICSharpCode.SharpZipLib.Zip.Compression.Streams {
    /// <summary>Writes a zlib stream and leaves the target open.</summary>
    internal sealed class DeflaterOutputStream : Stream {
        private readonly ZLibStream zlib;

        // The PNG is decoded right after this and never stored, so speed counts and size does not.
        public DeflaterOutputStream(Stream target, Deflater deflater) => zlib = new ZLibStream(target, CompressionLevel.Fastest, true);

        /// <summary>Writes the rest and the checksum; later calls do nothing.</summary>
        public void Finish() => zlib.Dispose();

        public override void Write(byte[] buffer, int offset, int count) => zlib.Write(buffer, offset, count);
        public override void Write(ReadOnlySpan<byte> buffer) => zlib.Write(buffer);
        public override void Flush() => zlib.Flush();

        protected override void Dispose(bool disposing) {
            if (disposing) Finish();
            base.Dispose(disposing);
        }

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}

namespace ICSharpCode.SharpZipLib.Checksum {
    /// <summary>The CRC-32 of PNG chunks (polynomial 0xEDB88320).</summary>
    internal sealed class Crc32 {
        private static readonly uint[] Table = BuildTable();
        private uint crc = uint.MaxValue;

        public long Value => ~crc;

        public void Update(byte[] buffer) {
            foreach (byte value in buffer) crc = Table[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }

        private static uint[] BuildTable() {
            var table = new uint[256];
            for (uint i = 0; i < table.Length; i++) {
                uint value = i;
                for (int bit = 0; bit < 8; bit++) value = (value & 1) != 0 ? 0xEDB88320 ^ (value >> 1) : value >> 1;
                table[i] = value;
            }
            return table;
        }
    }
}
