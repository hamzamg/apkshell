using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using QRCoder;

namespace ApkShell.Cli;

// One-file HTTP server on the local network behind a random path; shared by the CLI and the app.
internal static class ShareServer {
    // Opens the listener and returns the link to put in the QR code.
    public static (TcpListener Listener, string Path, string Url) Open(IPAddress ip, int port, string fileName) {
        var listener = new TcpListener(ip, port);
        listener.Start();
        string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        string path = "/" + token + "/" + Uri.EscapeDataString(fileName);
        return (listener, path, $"http://{ip}:{((IPEndPoint)listener.LocalEndpoint).Port}{path}");
    }

    public static List<System.Collections.BitArray> Matrix(string url) {
        using var generator = new QRCodeGenerator();
        using QRCodeData data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
        return data.ModuleMatrix;
    }

    public static Action<string>? Interrupted { get; set; }

    // Devices are served side by side, so a slow or silent one cannot block the others.
    private const int MaxClients = 16;

    internal static async Task<int> Serve(TcpListener listener, string path, FileInfo source, bool keep, CancellationToken stop) {
        int served = 0;
        using var done = CancellationTokenSource.CreateLinkedTokenSource(stop);
        using var slots = new SemaphoreSlim(MaxClients);
        var clients = new List<Task>();
        try {
            while (true) {
                await slots.WaitAsync(done.Token);
                TcpClient client = await listener.AcceptTcpClientAsync(done.Token);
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
                    if (await Handle(client.GetStream(), path, source, done.Token) == Outcome.Sent) {
                        Interlocked.Increment(ref served);
                        if (!keep) done.Cancel();
                    }
                } catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException) {
                    if (!done.IsCancellationRequested) Interrupted?.Invoke(ex.Message);
                } finally {
                    slots.Release();
                }
            }
        }
    }

    internal enum Outcome { Sent, Head, Rejected }

    internal static async Task<Outcome> Handle(Stream stream, string path, FileInfo source, CancellationToken stop) {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        string? requestLine = await ReadHead(stream, timeout.Token);
        string[] parts = requestLine?.Split(' ') ?? [];
        bool head = parts.Length == 3 && parts[0] == "HEAD";
        if (parts.Length != 3 || (parts[0] != "GET" && !head) || !string.Equals(parts[1], path, StringComparison.Ordinal)) {
            await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), stop);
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
    private static async Task<string?> ReadHead(Stream stream, CancellationToken cancel) {
        var buffer = new byte[8192];
        int length = 0;
        while (length < buffer.Length) {
            int read = await stream.ReadAsync(buffer.AsMemory(length), cancel);
            if (read == 0) return null;
            length += read;
            string text = Encoding.ASCII.GetString(buffer, 0, length);
            if (text.Contains("\r\n\r\n", StringComparison.Ordinal)) return text[..text.IndexOf("\r\n", StringComparison.Ordinal)];
        }
        return null;
    }

    internal static IPAddress? LanAddress() {
        var candidates = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
            .Select(n => n.GetIPProperties())
            .Select(p => (HasGateway: p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)),
                Address: p.UnicastAddresses.Select(u => u.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && IsPrivate(a))))
            .Where(c => c.Address != null)
            .OrderByDescending(c => c.HasGateway);
        return candidates.Select(c => c.Address).FirstOrDefault();
    }

    internal static bool IsPrivate(IPAddress address) {
        byte[] b = address.GetAddressBytes();
        return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);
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
