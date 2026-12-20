using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace ApkShellext2 {
    /// <summary>Result of one export: rows written, non-ok rows, and cancellation.</summary>
    public sealed class PackageCsvResult {
        public int Rows { get; internal set; }
        public int Errors { get; internal set; }
        public bool Cancelled { get; internal set; }
    }
}
