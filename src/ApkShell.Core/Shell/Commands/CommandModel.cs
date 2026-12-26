using System;
using System.Collections.Generic;
using System.Linq;

namespace ApkShell.Shell.Commands {
    /// <summary>UI-free context menu data for one selection, rendered by both menu adapters.</summary>
    public sealed class CommandModel {
        internal CommandModel(CommandItem root, IReadOnlyList<string> selectedPaths) {
            Root = root;
            SelectedPaths = selectedPaths ?? Array.Empty<string>();
            var items = new List<CommandItem>();
            Flatten(root, items);
            Items = items;
        }

        /// <summary>The single top-level item that carries the menu body.</summary>
        public CommandItem Root { get; private set; }

        public IReadOnlyList<string> SelectedPaths { get; private set; }

        /// <summary>Every node in pre-order, index-aligned with the command ids.</summary>
        public IReadOnlyList<CommandItem> Items { get; private set; }

        /// <summary>Number of items (and therefore command ids) the menu occupies.</summary>
        public int Count {
            get { return Items.Count; }
        }

        public CommandItem FindByIndex(int index) {
            if (index < CommandIds.First || index > CommandIds.Last) return null;
            int offset = index - CommandIds.First;
            return offset < Items.Count ? Items[offset] : null;
        }

        public CommandItem FindByVerb(string verb) {
            if (string.IsNullOrEmpty(verb)) return null;
            return Items.FirstOrDefault(i => string.Equals(i.Verb, verb, StringComparison.Ordinal));
        }

        /// <summary>Runs the item's action; false for unknown items, true for inert valid ids.</summary>
        public bool Invoke(CommandItem item) {
            if (item == null) return false;
            if (item.IsCommand && item.Enabled) {
                CommandActions.Execute(item.Action, SelectedPaths);
            }
            return true;
        }

        private static void Flatten(CommandItem item, List<CommandItem> items) {
            item.Index = items.Count;
            items.Add(item);
            foreach (var child in item.Children) {
                Flatten(child, items);
            }
        }
    }
}
