using System;
using System.Collections.Generic;

namespace ApkShellext2.Registration {
    /// <summary>
    /// The one COM class a registration entry can point at.
    /// </summary>
    internal enum ShellHandlerKind {
        /// <summary>Context menu handler (<c>ShellEx\ContextMenuHandlers</c>) - classic verbs.</summary>
        ContextMenu,
        /// <summary>Icon handler (<c>ShellEx\IconHandler</c>).</summary>
        IconHandler,
        /// <summary>Info tip handler (<c>ShellEx\{00021500-...}</c>).</summary>
        InfoTip,
        /// <summary>Thumbnail provider (<c>ShellEx\{e357fccd-...}</c>), currently .apk only.</summary>
        Thumbnail
    }
}
