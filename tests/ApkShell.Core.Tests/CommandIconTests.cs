using System;
using System.Drawing;
using System.Linq;
using ApkShell.Shell.Commands;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    [TestFixture]
    public class CommandIconTests {
        private static CommandIcon[] Named =>
            Enum.GetValues<CommandIcon>().Where(i => i != CommandIcon.None && i != CommandIcon.PackageThumbnails).ToArray();

        // A picture missing from the DLL would leave the menu without its icon and without an error.
        [TestCaseSource(nameof(Named))]
        public void EveryMenuIconIsInTheAssembly(CommandIcon icon) {
            using Bitmap bitmap = CommandIconResolver.Resolve(icon, 16, Array.Empty<string>());
            Assert.That(bitmap, Is.Not.Null);
            Assert.That(bitmap.Size, Is.EqualTo(new Size(16, 16)));
            var pixels = from x in Enumerable.Range(0, 16) from y in Enumerable.Range(0, 16) select bitmap.GetPixel(x, y).A;
            Assert.That(pixels.Max(), Is.GreaterThan(100), "the icon is empty");
        }
    }
}
