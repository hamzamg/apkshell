#nullable enable
using System;
using System.IO;

namespace ApkQuickReader {
    /// <summary>A seekable view of an uncompressed zip entry; it does not own the container.</summary>
    internal sealed class StoredEntryStream : Stream {
        private readonly Stream _container;
        private readonly long _start;

        private StoredEntryStream(Stream container, long start, long length) {
            _container = container;
            _start = start;
            Length = length;
        }

        /// <summary>Null when the entry is not stored as is, or cannot be found in the container.</summary>
        public static Stream? TryOpen(Stream container, IArchiveEntry entry) {
            const int Probe = 64;
            if (entry.Length != entry.CompressedLength || entry.Length < Probe) return null;
            byte[] expected = new byte[Probe], actual = new byte[Probe];
            // ZipArchive does not tell where an entry starts, but reading it moves the container there.
            using (Stream read = entry.Open()) read.ReadExactly(expected);
            long start = container.Position - Probe;
            if (start < 0 || start > container.Length - entry.Length) return null;
            var view = new StoredEntryStream(container, start, entry.Length);
            view.ReadExactly(actual);
            view.Position = 0;
            return expected.AsSpan().SequenceEqual(actual) ? view : null;
        }

        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length { get; }
        public override long Position { get; set; }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer) {
            long left = Length - Position;
            if (left <= 0 || Position < 0) return 0;
            if (buffer.Length > left) buffer = buffer[..(int)left];
            // The archive reads the same container, so its position is set each time.
            _container.Position = _start + Position;
            int read = _container.Read(buffer);
            Position += read;
            return read;
        }

        public override long Seek(long offset, SeekOrigin origin) {
            long target = offset + (origin == SeekOrigin.Begin ? 0 : origin == SeekOrigin.Current ? Position : Length);
            if (target < 0) throw new IOException("seek before the start of the entry");
            return Position = target;
        }

        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
