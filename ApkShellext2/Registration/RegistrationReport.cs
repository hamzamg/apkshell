using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ApkShellext2.Diagnostics;
using ApkShellext2.Interop;
using Microsoft.Win32;

namespace ApkShellext2.Registration {
    /// <summary>What one registration run touched; for harness and tests only.</summary>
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

        /// <summary>Key paths written or deleted, in order; unchanged keys are not reported.</summary>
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
