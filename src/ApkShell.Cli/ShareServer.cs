using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using QRCoder;

namespace ApkShell.Cli;

// One-file HTTPS server on the local network behind a random path; shared by the CLI and the app.
internal static class ShareServer {
    // Opens the listener and returns the link to put in the QR code.
    public static (TcpListener Listener, string Path, string Url) Open(IPAddress ip, int port, string fileName, bool https) {
        var listener = new TcpListener(ip, port);
        listener.Start();
        string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        string path = "/" + token + "/" + Uri.EscapeDataString(fileName);
        return (listener, path, $"{(https ? "https" : "http")}://{listener.LocalEndpoint}{path}");
    }

    public static List<System.Collections.BitArray> Matrix(string url) {
        using var generator = new QRCodeGenerator();
        using QRCodeData data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
        return data.ModuleMatrix;
    }

    public static Action<string>? Interrupted { get; set; }

    // Devices are served side by side, so a slow or silent one cannot block the others.
    private const int MaxClients = 16;

    internal static async Task<int> Serve(TcpListener listener, string path, FileInfo source, bool keep, CancellationToken stop,
        X509Certificate2? certificate = null, Action? connected = null) {
        int served = 0;
        using var done = CancellationTokenSource.CreateLinkedTokenSource(stop);
        using var slots = new SemaphoreSlim(MaxClients);
        var clients = new List<Task>();
        try {
            while (true) {
                await slots.WaitAsync(done.Token);
                TcpClient client = await listener.AcceptTcpClientAsync(done.Token);
                connected?.Invoke();
                clients.RemoveAll(t => t.IsCompleted);
                clients.Add(ServeClient(client));
            }
        } catch (OperationCanceledException) {
        }
        await Task.WhenAll(clients);
        return served;

        async Task ServeClient(TcpClient client) {
            using (client) {
                try {
                    if (await Answer(client) == Outcome.Sent) {
                        Interlocked.Increment(ref served);
                        if (!keep) done.Cancel();
                    }
                } catch (Exception ex) when (ex is IOException or SocketException or AuthenticationException or OperationCanceledException) {
                    if (!done.IsCancellationRequested) Interrupted?.Invoke(ex.Message);
                } finally {
                    slots.Release();
                }
            }
        }

        async Task<Outcome> Answer(TcpClient client) {
            NetworkStream plain = client.GetStream();
            if (certificate == null) return await Handle(plain, path, source, done.Token);
            // A browser that was given the link without https is sent to the right one.
            if (!await StartsTls(client.Client, done.Token)) return await Handle(plain, path, source, done.Token, $"https://{listener.LocalEndpoint}{path}");
            await using var secure = new SslStream(plain);
            if (!await Handshake(secure, certificate, done.Token)) return Outcome.Rejected;
            Outcome outcome = await Handle(secure, path, source, done.Token);
            try {
                await secure.ShutdownAsync();
            } catch (IOException) {
                // The phone already has the whole file and closed the connection first.
            }
            return outcome;
        }
    }

    // Every TLS connection begins with a handshake record, whose type is 22.
    private static async Task<bool> StartsTls(Socket socket, CancellationToken stop) {
        using CancellationTokenSource timeout = Timeout(stop);
        var first = new byte[1];
        return await socket.ReceiveAsync(first, SocketFlags.Peek, timeout.Token) == 1 && first[0] == 22;
    }

    // A browser drops its first connection while it shows the certificate warning; that is no error.
    private static async Task<bool> Handshake(SslStream secure, X509Certificate2 certificate, CancellationToken stop) {
        using CancellationTokenSource timeout = Timeout(stop);
        try {
            await secure.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = certificate }, timeout.Token);
            return true;
        } catch (Exception ex) when (ex is IOException or AuthenticationException or OperationCanceledException) {
            return false;
        }
    }

    private static CancellationTokenSource Timeout(CancellationToken stop) {
        var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        return timeout;
    }

    internal enum Outcome { Sent, Head, Rejected }

    internal static async Task<Outcome> Handle(Stream stream, string path, FileInfo source, CancellationToken stop, string? redirect = null) {
        string? requestLine = await ReadHead(stream, stop);
        // The other side left, or never sent a request, so there is nobody to answer.
        if (requestLine == null) return Outcome.Rejected;
        string[] parts = requestLine.Split(' ');
        bool head = parts.Length == 3 && parts[0] == "HEAD";
        if (parts.Length != 3 || (parts[0] != "GET" && !head) || !string.Equals(parts[1], path, StringComparison.Ordinal)) {
            await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), stop);
            return Outcome.Rejected;
        }
        if (redirect != null) {
            await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 307 Temporary Redirect\r\nLocation: {redirect}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), stop);
            return Outcome.Rejected;
        }
        string type = source.Extension.Equals(".apk", StringComparison.OrdinalIgnoreCase) ? "application/vnd.android.package-archive" : "application/octet-stream";
        string ascii = new string(source.Name.Select(c => c is >= ' ' and < (char)127 && c != '"' && c != '\\' ? c : '_').ToArray());
        string header = "HTTP/1.1 200 OK\r\n" +
            $"Content-Type: {type}\r\nContent-Length: {source.Length}\r\n" +
            $"Content-Disposition: attachment; filename=\"{ascii}\"; filename*=UTF-8''{Uri.EscapeDataString(source.Name)}\r\n" +
            "Cache-Control: no-store\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(header), stop);
        if (head) return Outcome.Head;
        await using FileStream file = source.OpenRead();
        await file.CopyToAsync(stream, stop);
        await stream.FlushAsync(stop);
        return Outcome.Sent;
    }

    // Reads the request head (at most 8 KB) and returns its first line.
    private static async Task<string?> ReadHead(Stream stream, CancellationToken stop) {
        using CancellationTokenSource timeout = Timeout(stop);
        var buffer = new byte[8192];
        int length = 0;
        while (length < buffer.Length) {
            int read;
            try {
                read = await stream.ReadAsync(buffer.AsMemory(length), timeout.Token);
            } catch (Exception ex) when (ex is IOException or AuthenticationException or OperationCanceledException) {
                return null;
            }
            if (read == 0) return null;
            length += read;
            string text = Encoding.ASCII.GetString(buffer, 0, length);
            if (text.Contains("\r\n\r\n", StringComparison.Ordinal)) return text[..text.IndexOf("\r\n", StringComparison.Ordinal)];
        }
        return null;
    }

    // Two module rows per text line; light modules are drawn so dark terminals show a normal code.
    internal static string Terminal(List<System.Collections.BitArray> matrix) {
        var text = new StringBuilder();
        for (int y = 0; y < matrix.Count; y += 2) {
            for (int x = 0; x < matrix[y].Length; x++) {
                bool top = !matrix[y][x];
                bool bottom = y + 1 < matrix.Count && !matrix[y + 1][x];
                text.Append(top && bottom ? '\u2588' : top ? '\u2580' : bottom ? '\u2584' : ' ');
            }
            text.Append('\n');
        }
        return text.ToString();
    }

    public static void SavePng(List<System.Collections.BitArray> matrix, string path) {
        const int scale = 8;
        using var bitmap = new System.Drawing.Bitmap(matrix.Count * scale, matrix.Count * scale);
        using (var g = System.Drawing.Graphics.FromImage(bitmap)) {
            g.Clear(System.Drawing.Color.White);
            for (int y = 0; y < matrix.Count; y++)
                for (int x = 0; x < matrix.Count; x++)
                    if (matrix[y][x]) g.FillRectangle(System.Drawing.Brushes.Black, x * scale, y * scale, scale, scale);
        }
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }
}
