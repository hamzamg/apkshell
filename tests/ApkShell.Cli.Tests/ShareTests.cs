using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using ApkShell.Cli;
using NUnit.Framework;

namespace ApkShell.Cli.Tests;

[TestFixture]
public class ShareTests {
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
    public async Task SilentAndWrongClientsDoNotStopTheOthers() {
        string file = Path.GetTempFileName();
        await File.WriteAllTextAsync(file, "content");
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try {
            Task<int> server = ShareServer.Serve(listener, "/token/app.apk", new FileInfo(file), keep: false, stop.Token);
            using var silent = new TcpClient();
            await silent.ConnectAsync(IPAddress.Loopback, port);
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            for (int i = 0; i < 60; i++)
                Assert.That((await http.GetAsync($"http://127.0.0.1:{port}/{i}")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(await http.GetStringAsync($"http://127.0.0.1:{port}/token/app.apk"), Is.EqualTo("content"));
            Assert.That(await server.WaitAsync(TimeSpan.FromSeconds(5)), Is.EqualTo(1), "the silent client is dropped");
        } finally {
            listener.Stop();
            File.Delete(file);
        }
    }

    [Test]
    public async Task HttpsSendsTheFileAfterDroppedConnectionsAndAnHttpRedirect() {
        string file = Path.GetTempFileName();
        byte[] content = Enumerable.Range(0, 300000).Select(i => (byte)(i * 7)).ToArray();
        await File.WriteAllBytesAsync(file, content);
        using X509Certificate2 certificate = ShareCertificate.Create(IPAddress.Loopback);
        var (listener, path, url) = ShareServer.Open(IPAddress.Loopback, 0, "app.apk", https: true);
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var interrupted = new List<string>();
        ShareServer.Interrupted = interrupted.Add;
        try {
            Assert.That(url, Is.EqualTo($"https://127.0.0.1:{port}{path}"));
            Task<int> server = ShareServer.Serve(listener, path, new FileInfo(file), keep: false, stop.Token, certificate);

            using (var strict = new HttpClient())
                await Assert.ThrowsAsync<HttpRequestException>(() => strict.GetAsync(url), "the certificate is not trusted");
            using (var noise = new TcpClient()) {
                await noise.ConnectAsync(IPAddress.Loopback, port);
                await noise.GetStream().WriteAsync(new byte[] { 22, 3, 1, 0, 4, 1, 2, 3, 4 });
            }
            Assert.That(server.IsCompleted, Is.False, "a failed handshake is not a download");

            using var handler = new HttpClientHandler {
                AllowAutoRedirect = false,
                ServerCertificateCustomValidationCallback = (_, shown, _, _) => shown?.Thumbprint == certificate.Thumbprint,
            };
            using var http = new HttpClient(handler);
            HttpResponseMessage moved = await http.GetAsync($"http://127.0.0.1:{port}{path}");
            Assert.That(moved.StatusCode, Is.EqualTo(HttpStatusCode.TemporaryRedirect));
            Assert.That(moved.Headers.Location?.AbsoluteUri, Is.EqualTo(url));
            HttpResponseMessage guess = await http.GetAsync($"http://127.0.0.1:{port}/other/app.apk");
            Assert.That(guess.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "a wrong path learns nothing");
            Assert.That((await http.GetAsync($"https://127.0.0.1:{port}/other")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

            Assert.That(await http.GetByteArrayAsync(url), Is.EqualTo(content));
            Assert.That(await server.WaitAsync(TimeSpan.FromSeconds(5)), Is.EqualTo(1));
            Assert.That(interrupted, Is.Empty);
        } finally {
            ShareServer.Interrupted = null;
            listener.Stop();
            File.Delete(file);
        }
    }

    [Test]
    public void TheCertificateNamesTheAddressAndEndsSoon() {
        using X509Certificate2 certificate = ShareCertificate.Create(IPAddress.Parse("192.168.1.20"));
        Assert.That(certificate.MatchesHostname("192.168.1.20"), Is.True);
        Assert.That(certificate.MatchesHostname("192.168.1.21"), Is.False);
        Assert.That(certificate.HasPrivateKey, Is.True);
        Assert.That(certificate.NotAfter, Is.LessThan(DateTime.Now.AddDays(2)));
        Assert.That(certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>().Single().EnhancedKeyUsages[0].Value, Is.EqualTo("1.3.6.1.5.5.7.3.1"));
    }

    [Test]
    public void TheTerminalCodePacksTwoRowsPerLine() {
        var matrix = new List<System.Collections.BitArray> {
            new(new[] { true, false }), new(new[] { true, true }), new(new[] { false, false }),
        };
        Assert.That(ShareServer.Terminal(matrix), Is.EqualTo(" \u2580\n\u2580\u2580\n"));
    }
}
