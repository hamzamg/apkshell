#nullable enable
using System.Collections.Generic;
using ApkShellext2.Shell.Commands;

namespace ApkShellext2 {
    // The menu the NativeAOT DLL shows: the shared catalog minus commands that need a window.
    public static class ShellMenu {
        public static bool NeedsWindow(CommandAction action) =>
            action == CommandAction.Export || action == CommandAction.Preferences ||
            action == CommandAction.DumpXml || action == CommandAction.DumpManifest;

        public static CommandModel Build(IReadOnlyList<string> selectedPaths) {
            CommandModel full = CommandCatalog.Build(selectedPaths);
            CommandItem root = Copy(full.Root);
            return new CommandModel(root, full.SelectedPaths);
        }

        private static CommandItem Copy(CommandItem source) {
            var copy = new CommandItem(source.Text) {
                Verb = source.Verb,
                HelpText = source.HelpText,
                Action = source.Action,
                Icon = source.Icon,
                Enabled = source.Enabled,
                IsSeparator = source.IsSeparator,
            };
            var children = new List<CommandItem>();
            foreach (CommandItem child in source.Children) {
                if (!child.IsSeparator && NeedsWindow(child.Action)) continue;
                CommandItem kept = Copy(child);
                if (!kept.IsSeparator && kept.Action == CommandAction.None && child.HasChildren && !kept.HasChildren) continue;
                if (kept.IsSeparator && (children.Count == 0 || children[^1].IsSeparator)) continue;
                children.Add(kept);
            }
            while (children.Count > 0 && children[^1].IsSeparator) children.RemoveAt(children.Count - 1);
            copy.Children = children;
            return copy;
        }
    }
}
