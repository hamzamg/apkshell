using System.CommandLine;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using QRCoder;

namespace ApkShellext2.Cli;

// One-file HTTP server on the local network, behind a random path, shown as a QR code.
internal static class Share {
    public static Command Build() {
        Argument<FileInfo> file = new("file") { Description = "File to offer, usually an APK" };
        Option<string?> address = new("--address") { Description = "Local IPv4 address to listen on; the first LAN address when left out" };
        Option<int> port = new("--port") { Description = "Port; a free one when 0", DefaultValueFactory = _ => 0 };
        Option<int> minutes = new("--minutes") { Description = "Stop after this many minutes", DefaultValueFactory = _ => 10 };
        Option<bool> keep = new("--keep") { Description = "Keep serving after the first complete download" };
        Option<FileInfo?> png = new("--png") { Description = "Also save the QR code as PNG" };
        Command command = new("share", "Shares a file to a phone on the same network through a QR code") { file, address, port, minutes, keep, png };
        command.SetAction(async (result, cancel) => {
            FileInfo source = result.GetValue(file)!;
            if (!source.Exists) {
                Console.Error.WriteLine("No such file: " + source.FullName);
                return 2;
            }
            IPAddress? ip = result.GetValue(address) is { } text ? IPAddress.Parse(text) : LanAddress();
            if (ip == null) {
                Console.Error.WriteLine("No local network address was found; pass --address.");
                return 3;
            }
            int limit = Math.Clamp(result.GetValue(minutes), 1, 120);
            var listener = new TcpListener(ip, result.GetValue(port));
            listener.Start();
            string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            string path = "/" + token + "/" + Uri.EscapeDataString(source.Name);
            string url = $"http://{ip}:{((IPEndPoint)listener.LocalEndpoint).Port}{path}";
            using (var generator = new QRCodeGenerator())
            using (QRCodeData data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M)) {
                Console.Out.Write(Terminal(data.ModuleMatrix));
                if (result.GetValue(png) is { } target) SavePng(data.ModuleMatrix, target.FullName);
            }
            Console.Out.WriteLine(url);
            Console.Out.WriteLine($"Serving for {limit} minutes on this network only; press Ctrl+C to stop. Windows may ask to allow apkshellext through the firewall.");
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            stop.CancelAfter(TimeSpan.FromMinutes(limit));
            int served = await Serve(listener, path, source, result.GetValue(keep), stop.Token);
            listener.Stop();
            Console.Out.WriteLine(served > 0 ? $"Done: {served} download(s)." : "Stopped with no download.");
            return 0;
        });
        return command;
    }

    internal static async Task<int> Serve(TcpListener listener, string path, FileInfo source, bool keep, CancellationToken stop) {
        int served = 0, rejected = 0;
        while (!stop.IsCancellationRequested && rejected < 50) {
            TcpClient client;
            try {
                client = await listener.AcceptTcpClientAsync(stop);
            } catch (OperationCanceledException) {
                break;
            }
            using (client) {
                try {
                    Outcome outcome = await Handle(client.GetStream(), path, source, stop);
                    if (outcome == Outcome.Sent) {
                        served++;
                        Console.Out.WriteLine("Sent to " + client.Client.RemoteEndPoint);
                        if (!keep) break;
                    } else if (outcome == Outcome.Rejected) {
                        rejected++;
                    }
                } catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException) {
                    Console.Error.WriteLine("Transfer interrupted: " + ex.Message);
                }
            }
        }
        return served;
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

    private static void SavePng(List<System.Collections.BitArray> matrix, string path) {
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
