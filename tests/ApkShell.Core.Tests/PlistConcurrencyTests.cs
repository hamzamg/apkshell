using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace ApkShell.Tests
{
    /// <summary>Concurrent plist reads from 8 threads must match single-threaded results.</summary>
    [TestFixture]
    public class PlistConcurrencyTests
    {
        private const int Threads = 8;
        private const int Rounds = 50;

        [Test]
#if NETFRAMEWORK
        [Timeout(120000)]
#else
        [MaxTime(120000)]
#endif
        public void ParsesTwoDifferentPlistsConcurrently_WithIdenticalResults()
        {
            byte[] first = Encode(Fixture("alpha", 1));
            byte[] second = Encode(Fixture("beta", 2));

            string expectedFirst = Describe(Plist.Read(first));
            string expectedSecond = Describe(Plist.Read(second));
            Assert.That(expectedFirst, Is.Not.EqualTo(expectedSecond), "the two fixtures must actually differ, otherwise a mix-up is invisible");
            Assert.That(expectedFirst, Does.Contain("alpha"));

            ConcurrentQueue<string> failures = new ConcurrentQueue<string>();
            using (ManualResetEventSlim start = new ManualResetEventSlim(false))
            {
                Task[] workers = new Task[Threads];
                for (int worker = 0; worker < Threads; worker++)
                {
                    int id = worker;
                    workers[worker] = Task.Run(() =>
                    {
                        start.Wait();
                        for (int round = 0; round < Rounds; round++)
                        {
                            bool takeFirst = ((id + round) & 1) == 0;
                            byte[] input = takeFirst ? first : second;
                            string expected = takeFirst ? expectedFirst : expectedSecond;
                            try
                            {
                                string actual = Describe(Plist.Read(input));
                                if (!string.Equals(actual, expected, StringComparison.Ordinal))
                                {
                                    failures.Enqueue("thread " + id + " round " + round + " returned " + actual);
                                }
                            }
                            catch (Exception ex)
                            {
                                failures.Enqueue("thread " + id + " round " + round + " threw " + ex.GetType().Name + ": " + ex.Message);
                            }
                        }
                    });
                }

                start.Set();
                Assert.That(Task.WaitAll(workers, TimeSpan.FromSeconds(100)), Is.True,
                    "concurrent parsing did not finish in 100 s");
            }

            Assert.That(failures, Is.Empty,
                "concurrent reads must not see each other's state:\n" + string.Join("\n", failures));
        }

        [Test]
        public void ReadsTheSameFixtureRepeatedly_WithoutDrift()
        {
            byte[] plist = Encode(Fixture("gamma", 3));
            string reference = Describe(Plist.Read(plist));

            for (int i = 0; i < 200; i++)
            {
                Assert.That(Describe(Plist.Read(plist)), Is.EqualTo(reference), "parse " + i + " drifted");
            }
        }

        private static Dictionary<string, object> Fixture(string name, int seed)
        {
            return new Dictionary<string, object>
            {
                { "name", name },
                { "seed", seed },
                {
                    "items", new List<object>
                    {
                        "first",
                        seed * 3,
                        seed % 2 == 1,
                        new List<object> { "deep-" + name, seed + 100 },
                    }
                },
                { "enabled", seed % 2 == 1 },
            };
        }

        // Object 0 is the root; every child is appended before its parent's bytes are written.
        private static byte[] Encode(object root) {
            var objects = new List<byte[]>();
            Add(root, objects);
            return BinaryPlistBuilder.Build(objects);
        }

        private static byte Add(object value, List<byte[]> objects) {
            int index = objects.Count;
            objects.Add(null);
            switch (value) {
                case string text: objects[index] = BinaryPlistBuilder.StringObject(text); break;
                case int number: objects[index] = BinaryPlistBuilder.LengthObject(number); break;
                case bool flag: objects[index] = new[] { (byte)(flag ? 9 : 8) }; break;
                case List<object> list:
                    objects[index] = BinaryPlistBuilder.ArrayObject(list.ConvertAll(item => Add(item, objects)).ToArray());
                    break;
                case Dictionary<string, object> map:
                    var refs = new List<byte>();
                    foreach (var pair in map) {
                        refs.Add(Add(pair.Key, objects));
                        refs.Add(Add(pair.Value, objects));
                    }
                    objects[index] = BinaryPlistBuilder.DictionaryObject(refs.ToArray());
                    break;
            }
            return (byte)index;
        }

        /// <summary>Order-independent rendering of a parsed plist for comparison.</summary>
        private static string Describe(object value)
        {
            StringBuilder builder = new StringBuilder();
            Append(value, builder);
            return builder.ToString();
        }

        private static void Append(object value, StringBuilder builder)
        {
            if (value == null)
            {
                builder.Append("null");
                return;
            }

            IDictionary<string, object> dictionary = value as IDictionary<string, object>;
            if (dictionary != null)
            {
                List<string> keys = new List<string>(dictionary.Keys);
                keys.Sort(StringComparer.Ordinal);
                builder.Append('{');
                foreach (string key in keys)
                {
                    builder.Append(key).Append('=');
                    Append(dictionary[key], builder);
                    builder.Append(';');
                }
                builder.Append('}');
                return;
            }

            IList<object> list = value as IList<object>;
            if (list != null)
            {
                builder.Append('[');
                foreach (object item in list)
                {
                    Append(item, builder);
                    builder.Append(',');
                }
                builder.Append(']');
                return;
            }

            byte[] bytes = value as byte[];
            if (bytes != null)
            {
                builder.Append("bytes:").Append(bytes.Length);
                return;
            }

            if (value is DateTime)
            {
                builder.Append(((DateTime)value).ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
                return;
            }

            builder.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
            builder.Append('<').Append(value.GetType().Name).Append('>');
        }
    }
}
