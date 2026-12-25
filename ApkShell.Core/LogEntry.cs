#nullable enable
using System;
using System.Globalization;

namespace ApkShell {
    // One line of the error log, split into the parts ErrorLog writes.
    public sealed record LogEntry(DateTimeOffset? Time, string Process, string Version, string Level, string Module, string Message, string Error, string Stack) {
        public bool IsError => Level == "ERROR";
        public bool IsWarning => Level == "WARN";

        // A line in another shape is kept whole as the message, so nothing in the file is hidden.
        public static LogEntry? Parse(string line) {
            line = line.TrimEnd('\r', '\n');
            if (string.IsNullOrWhiteSpace(line)) return null;
            string[] parts = line.Split(" | ", 9);
            if (parts.Length < 7 || !DateTimeOffset.TryParse(parts[0], CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset time))
                return new LogEntry(null, "", "", "", "", line, "", "");
            return new LogEntry(time, parts[1], parts[3], parts[4], parts[5], parts[6],
                parts.Length > 7 ? parts[7] : "", parts.Length > 8 ? parts[8].Replace(" <- ", Environment.NewLine) : "");
        }
    }
}
