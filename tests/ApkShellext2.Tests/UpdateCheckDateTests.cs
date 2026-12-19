using System;
using System.Globalization;
using System.Threading;
using NUnit.Framework;

namespace ApkShellext2.Tests
{
    /// <summary>
    /// The day of the last update check is stored culture-free. Before, it was written with
    /// DateTime.ToString() and read with DateTime.TryParse in the current culture, so a change
    /// of the Windows display language or calendar could make the stored value unreadable.
    /// </summary>
    [TestFixture]
    public sealed class UpdateCheckDateTests
    {
        [TestCase("en-US")]
        [TestCase("ar-SA")]
        [TestCase("ar-DZ")]
        [TestCase("de-DE")]
        public void TheStoredDayIsTheSameInEveryCulture(string culture)
        {
            CultureInfo saved = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo(culture);
                Assert.That(Utility.FormatLastCheckUpdateTime(new DateTime(2026, 12, 19)), Is.EqualTo("2026-12-19"));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = saved;
            }
        }

        [Test]
        public void ADayWrittenInOneCultureReadsBackInAnother()
        {
            CultureInfo saved = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("en-US");
                string stored = Utility.FormatLastCheckUpdateTime(new DateTime(2026, 12, 19));
                Thread.CurrentThread.CurrentCulture = new CultureInfo("ar-SA");
                Assert.That(Utility.ParseLastCheckUpdateTime(stored), Is.EqualTo(new DateTime(2026, 12, 19)));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = saved;
            }
        }

        [Test]
        public void AValueFromAnOlderVersionInTheCurrentCultureIsStillRead()
        {
            DateTime day = new DateTime(2026, 12, 19);
            Assert.That(Utility.ParseLastCheckUpdateTime(day.ToString(CultureInfo.CurrentCulture)), Is.EqualTo(day));
        }

        [TestCase("0")]
        [TestCase("")]
        [TestCase(null)]
        [TestCase("not a date")]
        public void AnUnreadableValueMeansNeverChecked(string value)
        {
            Assert.That(Utility.ParseLastCheckUpdateTime(value), Is.EqualTo(DateTime.MinValue));
        }
    }
}
