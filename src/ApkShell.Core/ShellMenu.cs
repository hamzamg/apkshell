#nullable enable
using System.Collections.Generic;
using ApkShell.Shell.Commands;

namespace ApkShell {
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

        // One level only: Explorer shows a packaged command's nested submenu blank or with a white frame.
        public static CommandModel BuildFlat(IReadOnlyList<string> selectedPaths) {
            CommandModel nested = Build(selectedPaths);
            CommandItem root = Copy(nested.Root);
            var flat = new List<CommandItem>();
            bool afterGroup = false;
            foreach (CommandItem child in root.Children) {
                if (child.IsSeparator || child.HasChildren || afterGroup) AddSeparator(flat);
                afterGroup = child.HasChildren;
                if (child.HasChildren) flat.AddRange(child.Children);
                else if (!child.IsSeparator) flat.Add(child);
            }
            root.Children = flat;
            return new CommandModel(root, nested.SelectedPaths);
        }

        private static void AddSeparator(List<CommandItem> items) {
            if (items.Count > 0 && !items[^1].IsSeparator) items.Add(new CommandItem("") { IsSeparator = true });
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
