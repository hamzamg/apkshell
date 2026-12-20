using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace ApkShellext2 {
    /// <summary>What one export produced: rows written, rows that are not <c>ok</c>, and whether the user cancelled.</summary>
    public sealed class PackageCsvResult {
        public int Rows { get; internal set; }
        public int Errors { get; internal set; }
        public bool Cancelled { get; internal set; }
    }
}
