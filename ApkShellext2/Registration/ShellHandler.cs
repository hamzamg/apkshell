using System;
using System.Collections.Generic;

namespace ApkShellext2.Registration {
    /// <summary>
    /// A registered COM server: the CLSID the shell activates and the ProgID/class name the shell
    /// stores under <c>CLSID\{guid}</c> and its version subkey.
    /// </summary>
    internal sealed class ShellHandler {
        private readonly string _className;

        internal ShellHandler(ShellHandlerKind kind, string clsid, string progId, string className) {
            Kind = kind;
            Clsid = clsid;
            ProgId = progId;
            _className = className;
        }

        internal ShellHandlerKind Kind { get; }

        /// <summary>CLSID in braces, exactly as the registry stores it and as install*.bat hard codes it.</summary>
        internal string Clsid { get; }

        /// <summary>
        /// ProgID the class is published under: the value of <c>CLSID\{guid}\ProgId</c> and the name of
        /// the <c>&lt;ProgId&gt;</c> key that points back at the CLSID. The native handler declares the
        /// same string with <c>[ProgId]</c>, so a regasm run and this registrar record one ProgID per
        /// class id. It is not the type the CLR activates - that is <see cref="ClassName"/>.
        /// </summary>
        internal string ProgId { get; }

        /// <summary>
        /// The managed type <c>mscoree.dll</c> activates for <see cref="Clsid"/>: its full name. regasm
        /// records it in four places (the CLSID key's default value, the <c>&lt;ProgId&gt;</c> key's
        /// default value, <c>InprocServer32\Class</c> and the version subkey's <c>Class</c>), and the
        /// shell reads <c>InprocServer32\Class</c> to decide which class to activate.
        /// </summary>
        internal string ClassName {
            get { return _className; }
        }
    }
}
