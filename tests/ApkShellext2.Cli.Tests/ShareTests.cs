using System.Net;
using System.Net.Sockets;
using ApkShellext2.Cli;
using NUnit.Framework;

namespace ApkShellext2.Cli.Tests;

[TestFixture]
public class ShareTests {
    [TestCase("192.168.1.20", true)]
    [TestCase("10.0.0.5", true)]
    [TestCase("172.20.1.1", true)]
    [TestCase("172.32.1.1", false)]
    [TestCase("8.8.8.8", false)]
    public void OnlyPrivateAddressesArePickedAutomatically(string address, bool expected) {
        Assert.That(ShareServer.IsPrivate(IPAddress.Parse(address)), Is.EqualTo(expected));
    }

    [Test]
    public async Task WrongPathsAre404AndTheRightPathSendsTheFileOnce() {
        string file = Path.GetTempFileName();
        await File.WriteAllBytesAsync(file, Enumerable.Range(0, 70000).Select(i => (byte)i).ToArray());
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try {
            Task<int> server = ShareServer.Serve(listener, "/token/app.apk", new FileInfo(file), keep: false, stop.Token);
            using var http = new HttpClient();
            HttpResponseMessage wrong = await http.GetAsync($"http://127.0.0.1:{port}/other/app.apk");
            Assert.That(wrong.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            byte[] body = await http.GetByteArrayAsync($"http://127.0.0.1:{port}/token/app.apk");
            Assert.That(body, Is.EqualTo(await File.ReadAllBytesAsync(file)));
            Assert.That(await server, Is.EqualTo(1));
        } finally {
            listener.Stop();
            File.Delete(file);
        }
    }

    [Test]
    public void TheTerminalCodePacksTwoRowsPerLine() {
        var matrix = new List<System.Collections.BitArray> {
            new(new[] { true, false }), new(new[] { true, true }), new(new[] { false, false }),
        };
        Assert.That(ShareServer.Terminal(matrix), Is.EqualTo(" \u2580\n\u2580\u2580\n"));
    }
}
