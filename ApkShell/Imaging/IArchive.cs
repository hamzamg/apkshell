using System;
using System.Collections.Generic;
using System.IO;

namespace ApkQuickReader {
    /// <summary>Archive entry; declared sizes are attacker data, never used to allocate.</summary>
    internal interface IArchiveEntry {
        /// <summary>The full stored path (zip "FullName": directories end in '/').</summary>
        string FullName { get; }

        /// <summary>The uncompressed size the container declares (may be a sentinel).</summary>
        long Length { get; }

        /// <summary>The compressed size the container declares (may be a sentinel).</summary>
        long CompressedLength { get; }

        /// <summary>Raw unbounded stream; only IArchive.ReadEntryBounded may consume it.</summary>
        Stream Open();
    }

    /// <summary>Read-only archive view; SafeArchive is the only implementation and factory.</summary>
    internal interface IArchive : IDisposable {
        /// <summary>Declared entry count, already gated against SafeArchive.MAX_ENTRIES.</summary>
        int DeclaredEntryCount { get; }

        /// <summary>Central-directory entries in container order; entries are not buffered.</summary>
        IEnumerable<IArchiveEntry> Entries { get; }

        /// <summary>First case-insensitive match, else null.</summary>
        IArchiveEntry GetEntry(string name);

        /// <summary>The ordinal-exact lookup, falling back to <see cref="GetEntry"/>.</summary>
        IArchiveEntry GetEntryExact(string name);

        /// <summary>Case-insensitive existence check.</summary>
        bool Contains(string name);

        /// <summary>True for a file entry, false for a directory (or null).</summary>
        bool IsFile(IArchiveEntry entry);

        /// <summary>The declared uncompressed size, or -1 when unknown (sentinel).</summary>
        long DeclaredLength(IArchiveEntry entry);

        /// <summary>Reads one entry under all caps; throws InvalidDataException on a hit.</summary>
        byte[] ReadEntryBounded(IArchiveEntry entry, long hardCap, string what);
    }
}
