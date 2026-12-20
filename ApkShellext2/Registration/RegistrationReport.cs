using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ApkShellext2.Diagnostics;
using ApkShellext2.Interop;
using Microsoft.Win32;

namespace ApkShellext2.Registration {
    /// <summary>
    /// What one registration run touched. Used by the equivalence harness and by tests; the shell
    /// never sees it.
    /// </summary>
    internal sealed class RegistrationReport {
        private readonly List<string> _keys = new List<string>();
        private readonly HashSet<string> _seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal RegistrationReport(RegistrationScope scope, int buildNumber) {
            Scope = scope;
            BuildNumber = buildNumber;
        }

        internal RegistrationScope Scope { get; }

        /// <summary>The build number the Windows 11 gate was evaluated with.</summary>
        internal int BuildNumber { get; }

        /// <summary>True when the modern verb was written for at least one file class.</summary>
        internal bool ExplorerCommandRegistered { get; set; }

        /// <summary>
        /// Absolute key paths this run wrote or deleted, in the order it touched them, without
        /// duplicates. A key that already held the value this run would write is not rewritten and
        /// therefore not reported, so a second identical run reports a subset of the first.
        /// </summary>
        internal IReadOnlyList<string> KeysWritten {
            get { return _keys; }
        }

        internal void AddKey(string keyPath) {
            if (string.IsNullOrEmpty(keyPath)) {
                return;
            }
            if (_seen.Add(keyPath)) {
                _keys.Add(keyPath);
            }
        }
    }
}
