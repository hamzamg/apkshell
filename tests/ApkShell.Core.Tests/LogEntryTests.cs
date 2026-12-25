using System;
using NUnit.Framework;

namespace ApkShell.Core.Tests {
    [TestFixture]
    public sealed class LogEntryTests {
        private const string Start = "2026-12-25T18:53:18.437+01:00 | dllhost(27156) | tid 1 | 5.1.6.0 | ";

        [Test]
        public void ReadsEveryPartOfAFullLine() {
            LogEntry e = LogEntry.Parse(Start + "ERROR | App | It broke | System.IOException: a | b | at X() <- at Y()\r")!;
            Assert.That(e.IsError, Is.True);
            Assert.That(e.Time, Is.EqualTo(new DateTimeOffset(2026, 12, 25, 18, 53, 18, 437, TimeSpan.FromHours(1))));
            Assert.That((e.Process, e.Version, e.Module, e.Message), Is.EqualTo(("dllhost(27156)", "5.1.6.0", "App", "It broke")));
            Assert.That(e.Error, Does.StartWith("System.IOException"));
        }

        [Test]
        public void PutsEachStackFrameOnItsOwnLine() =>
            Assert.That(LogEntry.Parse(Start + "WARN | M | m | E: x | at X() <- at Y()")!.Stack.Split(Environment.NewLine), Has.Length.EqualTo(2));

        [Test]
        public void ReadsALineWithoutAnException() {
            LogEntry e = LogEntry.Parse(Start + "WARN | M | only text")!;
            Assert.That(e.IsWarning, Is.True);
            Assert.That((e.Message, e.Error, e.Stack), Is.EqualTo(("only text", "", "")));
        }

        [Test]
        public void KeepsAnUnknownLineAndSkipsAnEmptyOne() {
            Assert.That(LogEntry.Parse("something else")!.Message, Is.EqualTo("something else"));
            Assert.That(LogEntry.Parse("\r"), Is.Null);
        }
    }
}
