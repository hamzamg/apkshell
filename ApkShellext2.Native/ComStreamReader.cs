#nullable enable
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace ApkShellext2.Native {
    // Read-only, seekable Stream over a native IStream; disposing it leaves the IStream alone.
    internal sealed unsafe class ComStreamReader : Stream {
        private const uint SeekSet = 0;
        private const uint SeekCur = 1;
        private const uint SeekEnd = 2;

        private readonly IStream _stream;

        public ComStreamReader(IStream stream) => _stream = stream;

        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;

        public override long Length {
            get {
                long position = Position;
                ulong end;
                Check(_stream.Seek(0, SeekEnd, &end));
                Position = position;
                return (long)end;
            }
        }

        public override long Position {
            get {
                ulong position;
                Check(_stream.Seek(0, SeekCur, &position));
                return (long)position;
            }
            set => Seek(value, SeekOrigin.Begin);
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer) {
            if (buffer.IsEmpty) return 0;
            uint read;
            fixed (byte* p = buffer) Check(_stream.Read(p, (uint)buffer.Length, &read));
            return (int)Math.Min(read, (uint)buffer.Length);
        }

        public override long Seek(long offset, SeekOrigin origin) {
            uint mode = origin switch {
                SeekOrigin.Begin => SeekSet,
                SeekOrigin.Current => SeekCur,
                _ => SeekEnd,
            };
            ulong position;
            Check(_stream.Seek(offset, mode, &position));
            return (long)position;
        }

        public override void Flush() { }

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        private static void Check(int hr) {
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);
        }
    }
}
