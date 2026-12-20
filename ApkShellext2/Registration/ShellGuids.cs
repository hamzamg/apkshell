using System;
using System.Collections.Generic;

namespace ApkShellext2.Registration {
    /// <summary>All shell registry constants; installers hard code the same values.</summary>
    internal static class ShellGuids {
        // Handler CLSIDs (the [Guid] of each Shell\Native class); never change them across rewrites.
        internal const string ContextMenuClsid = "{DCB629FC-F86F-456F-8E24-98B9B2643A9B}";
        internal const string IconHandlerClsid = "{1F869CEE-4FDA-35D9-896F-43975A87D1F6}";
        internal const string InfoTipClsid = "{946435A5-FE96-416D-99DB-E94EE9FB46C8}";
        internal const string ThumbnailClsid = "{D747C5A7-2F66-4B7D-8301-8531838E4ED3}";

        /// <summary>Windows 11 ExplorerCommandHandler CLSID; registered only from build 22621.</summary>
        internal const string ExplorerCommandClsid = "{0B6C1F2A-7D34-4E5B-9A18-3C2D4E5F6071}";

        internal const string ContextMenuProgId = "ApkShellext2.ApkContextMenu";
        internal const string IconHandlerProgId = "ApkShellext2.ApkIconHandler";
        internal const string InfoTipProgId = "ApkShellext2.ApkInfoTipHandler";
        internal const string ThumbnailProgId = "ApkShellext2.ApkThumbnailHandler";

        // The type serving each CLSID; repeats what the handler attributes already say.
        internal const string ContextMenuClassName = "ApkShellext2.Shell.Native.ContextMenuHandler";
        internal const string IconHandlerClassName = "ApkShellext2.Shell.Native.IconHandlerNative";
        internal const string InfoTipClassName = "ApkShellext2.Shell.Native.InfoTipHandlerNative";
        internal const string ThumbnailClassName = "ApkShellext2.Shell.Native.ThumbnailHandlerNative";

        // Modern verb class: no [ComRegisterFunction]; its server block is inert without the verb key.
        internal const string ExplorerCommandClassName = "ApkShellext2.Shell.Native.ExplorerCommandInstance";

        /// <summary>Registry key names and shell defined value names.</summary>
        internal const string ClsidKey = "CLSID";
        internal const string ProgIdKey = "ProgId";
        internal const string InprocServer32Key = "InprocServer32";
        internal const string ImplementedCategoriesKey = "Implemented Categories";
        internal const string ShellExKey = "ShellEx";
        internal const string ContextMenuHandlersKey = "ContextMenuHandlers";
        internal const string DefaultIconKey = "DefaultIcon";
        internal const string ExplorerCommandHandlerValue = "ExplorerCommandHandler";

        /// <summary>Modern menu verb key: <c>{file class}\shell\ApkShellext2</c>.</summary>
        internal const string ShellKey = "shell";
        internal const string VerbKeyName = "ApkShellext2";

        /// <summary>MultiSelectModel=Player: activate once with the whole selection.</summary>
        internal const string MultiSelectModelValue = "MultiSelectModel";
        internal const string MultiSelectModelPlayer = "Player";

        /// <summary>Icon handler slot: a subkey with our CLSID as default; values are ignored.</summary>
        internal const string IconHandlerSlotName = "IconHandler";

        /// <summary>ShellEx slot of the info tip handler (<c>IID_IQueryInfo</c>).</summary>
        internal const string InfoTipSlotName = "{00021500-0000-0000-C000-000000000046}";

        /// <summary>ShellEx slot of the thumbnail provider (<c>IID_IThumbnailProvider</c>).</summary>
        internal const string ThumbnailSlotName = "{E357FCCD-A995-4576-B01F-234630154E96}";

        /// <summary>Subkey of ContextMenuHandlers that names this extension's menu handler.</summary>
        internal const string ContextMenuHandlerName = "ApkContextMenu";

        /// <summary>The .NET managed category regasm writes, so the class looks regasm-made.</summary>
        internal const string ManagedCategoryClsid = "{62C8FE65-4EBB-45E7-B440-6E39B2CDBF29}";

        /// <summary>In-proc server module: the CLR shim, not our DLL.</summary>
        internal const string InprocServerModule = "mscoree.dll";

        /// <summary>Handler threading model; do not switch to "Apartment" without re-measuring.</summary>
        internal const string ThreadingModel = "Both";

        /// <summary>CLR version <c>mscoree.dll</c> loads: net48 assemblies are always v4.0.30319.</summary>
        internal const string RuntimeVersion = "v4.0.30319";

        /// <summary>Value names inside <c>InprocServer32</c> and its version subkey.</summary>
        internal const string ValueThreadingModel = "ThreadingModel";
        internal const string ValueClass = "Class";
        internal const string ValueAssembly = "Assembly";
        internal const string ValueRuntimeVersion = "RuntimeVersion";
        internal const string ValueCodeBase = "CodeBase";

        /// <summary>Value written to <c>{class}\DefaultIcon</c>; the extension decides the icon.</summary>
        internal const string DefaultIconValue = "%1";

        /// <summary>Historical backup value name; never rename or overwrite the backup.</summary>
        internal const string DefaultIconBackupValueName = "SharpShell_Backup_DefaultIcon";

        /// <summary>First-generation class key with no server left; the install removes it.</summary>
        internal const string LegacyHandlerClassName = "KKHomeProj.ApkShellExt.ApkShellExt";

        /// <summary>File extensions the extension advertises, in installer order.</summary>
        internal static readonly string[] Extensions = {
            ".apk", ".ipa", ".aab", ".appx", ".appxbundle", ".apks", ".apkm", ".xapk"
        };

        /// <summary>The four handlers, in the order regasm and the installers register them.</summary>
        internal static readonly ShellHandler[] Handlers = {
            new ShellHandler(ShellHandlerKind.ContextMenu, ContextMenuClsid, ContextMenuProgId, ContextMenuClassName),
            new ShellHandler(ShellHandlerKind.IconHandler, IconHandlerClsid, IconHandlerProgId, IconHandlerClassName),
            new ShellHandler(ShellHandlerKind.InfoTip, InfoTipClsid, InfoTipProgId, InfoTipClassName),
            new ShellHandler(ShellHandlerKind.Thumbnail, ThumbnailClsid, ThumbnailProgId, ThumbnailClassName)
        };

        /// <summary>Icon: all; info tip and menu: all but .aab; thumbnail: .apk only.</summary>
        internal static bool AppliesTo(ShellHandlerKind kind, string extension) {
            if (string.IsNullOrEmpty(extension)) {
                return false;
            }
            bool isAab = string.Equals(extension, ".aab", StringComparison.OrdinalIgnoreCase);
            switch (kind) {
                case ShellHandlerKind.IconHandler:
                    return true;
                case ShellHandlerKind.InfoTip:
                case ShellHandlerKind.ContextMenu:
                    return !isAab;
                case ShellHandlerKind.Thumbnail:
                    return string.Equals(extension, ".apk", StringComparison.OrdinalIgnoreCase);
                default:
                    return false;
            }
        }

        /// <summary>Class name for an unowned extension: <c>.apk</c> becomes <c>apk.1</c>.</summary>
        internal static string DefaultClassForExtension(string extension) {
            if (string.IsNullOrEmpty(extension) || extension[0] != '.') {
                throw new ArgumentException("An extension must start with a dot, got '" + extension + "'.", nameof(extension));
            }
            return extension.Substring(1) + ".1";
        }

        /// <summary>Display name of a class this registrar invented (<c>apk Application</c>).</summary>
        internal static string DefaultClassDisplayName(string extension) {
            if (string.IsNullOrEmpty(extension) || extension[0] != '.') {
                throw new ArgumentException("An extension must start with a dot, got '" + extension + "'.", nameof(extension));
            }
            return extension.Substring(1) + " Application";
        }

        /// <summary>ShellEx subkey of a handler slot; context menu is written separately.</summary>
        internal static string SlotName(ShellHandlerKind kind) {
            switch (kind) {
                case ShellHandlerKind.IconHandler:
                    return IconHandlerSlotName;
                case ShellHandlerKind.InfoTip:
                    return InfoTipSlotName;
                case ShellHandlerKind.Thumbnail:
                    return ThumbnailSlotName;
                default:
                    return null;
            }
        }

        /// <summary>Locates a handler by kind; null when not registered.</summary>
        internal static ShellHandler Find(ShellHandlerKind kind) {
            foreach (ShellHandler handler in Handlers) {
                if (handler.Kind == kind) {
                    return handler;
                }
            }
            return null;
        }

        /// <summary>All four CLSIDs, for the Blocked list sweep and for tests.</summary>
        internal static IReadOnlyList<string> AllClsids() {
            return new[] { ContextMenuClsid, IconHandlerClsid, InfoTipClsid, ThumbnailClsid };
        }

        /// <summary>Every CLSID this assembly can serve, command included (Blocked sweep).</summary>
        internal static IReadOnlyList<string> AllServerClsids() {
            return new[] { ContextMenuClsid, IconHandlerClsid, InfoTipClsid, ThumbnailClsid, ExplorerCommandClsid };
        }

        /// <summary>All four ProgIDs, for unregistration and for tests.</summary>
        internal static IReadOnlyList<string> AllProgIds() {
            return new[] { ContextMenuProgId, IconHandlerProgId, InfoTipProgId, ThumbnailProgId };
        }
    }
}
