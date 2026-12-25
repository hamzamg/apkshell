using System.Collections.Generic;
using System.Linq;
using ApkShell;
using ApkShell.Shell.Commands;
using ApkShell.Tests;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    [TestFixture]
    public class ShellMenuTests {
        private static IEnumerable<CommandItem> All(CommandItem item) {
            yield return item;
            foreach (CommandItem child in item.Children)
                foreach (CommandItem x in All(child)) yield return x;
        }

        [Test]
        public void WindowCommandsAreLeftOutAndStoresStay() {
            CommandModel full = CommandCatalog.Build(new[] { MenuFixtures.PlainApkPath() });
            CommandModel shell = ShellMenu.Build(new[] { MenuFixtures.PlainApkPath() });
            Assert.That(full.Items.Any(i => ShellMenu.NeedsWindow(i.Action)), Is.True);
            Assert.That(shell.Items.Any(i => ShellMenu.NeedsWindow(i.Action)), Is.False);
            Assert.That(shell.Items.Any(i => i.Action == CommandAction.GooglePlay), Is.True);
            Assert.That(shell.Items.Any(i => i.Action == CommandAction.Rename), Is.True);
        }

        [Test]
        public void NoEmptySubmenusOrStraySeparators() {
            CommandModel shell = ShellMenu.Build(new[] { MenuFixtures.PlainApkPath(), MenuFixtures.IpaPath() });
            foreach (CommandItem item in All(shell.Root)) {
                if (item.Children.Count == 0) continue;
                Assert.That(item.Children[0].IsSeparator, Is.False, item.Text);
                Assert.That(item.Children[^1].IsSeparator, Is.False, item.Text);
                for (int i = 1; i < item.Children.Count; i++)
                    Assert.That(item.Children[i].IsSeparator && item.Children[i - 1].IsSeparator, Is.False, item.Text);
            }
            Assert.That(shell.Items.Select(i => i.Index), Is.EqualTo(Enumerable.Range(0, shell.Count)));
        }

        [Test]
        public void FlatMenuHasOneLevelAndEveryCommand() {
            foreach (string[] paths in new[] {
                new[] { MenuFixtures.PlainApkPath() },
                new[] { MenuFixtures.IpaPath() },
                new[] { MenuFixtures.PlainApkPath(), MenuFixtures.IpaPath() },
            }) {
                CommandModel nested = ShellMenu.Build(paths);
                CommandModel flat = ShellMenu.BuildFlat(paths);
                Assert.That(nested.Root.Children.Any(i => i.HasChildren), Is.True);
                Assert.That(flat.Root.Children.Any(i => i.HasChildren), Is.False);
                Assert.That(flat.Items.Where(i => i.IsCommand).Select(i => i.Text),
                    Is.EqualTo(nested.Items.Where(i => i.IsCommand).Select(i => i.Text)));
                IReadOnlyList<CommandItem> items = flat.Root.Children;
                Assert.That(items[0].IsSeparator || items[^1].IsSeparator, Is.False);
                for (int i = 1; i < items.Count; i++)
                    Assert.That(items[i].IsSeparator && items[i - 1].IsSeparator, Is.False);
                Assert.That(flat.Items.Select(i => i.Index), Is.EqualTo(Enumerable.Range(0, flat.Count)));
            }
        }
    }
}
