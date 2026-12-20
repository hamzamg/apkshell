using System;
using System.Collections.Generic;

namespace ApkShellext2.Registration {
    /// <summary>A registered COM server: its CLSID, ProgID and managed class name.</summary>
    internal sealed class ShellHandler {
        private readonly string _className;

        internal ShellHandler(ShellHandlerKind kind, string clsid, string progId, string className) {
            Kind = kind;
            Clsid = clsid;
            ProgId = progId;
            _className = className;
        }

        internal ShellHandlerKind Kind { get; }

        /// <summary>CLSID in braces, as the registry stores it and install*.bat hard codes it.</summary>
        internal string Clsid { get; }

        /// <summary>ProgID the class is published under; same as the handler's [ProgId].</summary>
        internal string ProgId { get; }

        /// <summary>Full name of the managed type mscoree.dll activates for the CLSID.</summary>
        internal string ClassName {
            get { return _className; }
        }
    }
}
