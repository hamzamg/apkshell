using System.Collections.Generic;
using System.Linq;
using ApkShellext2;
using ApkShellext2.Shell.Commands;
using ApkShellext2.Tests;
using NUnit.Framework;

namespace ApkShellext2.Core.Tests {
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
    }
}
