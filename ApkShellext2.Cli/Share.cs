using System.CommandLine;
using System.Net;

namespace ApkShellext2.Cli;

// The share command; the server itself lives in ShareServer.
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
            IPAddress? ip = result.GetValue(address) is { } text ? IPAddress.Parse(text) : ShareServer.LanAddress();
            if (ip == null) {
                Console.Error.WriteLine("No local network address was found; pass --address.");
                return 3;
            }
            int limit = Math.Clamp(result.GetValue(minutes), 1, 120);
            var (listener, path, url) = ShareServer.Open(ip, result.GetValue(port), source.Name);
            List<System.Collections.BitArray> matrix = ShareServer.Matrix(url);
            Console.Out.Write(ShareServer.Terminal(matrix));
            if (result.GetValue(png) is { } target) ShareServer.SavePng(matrix, target.FullName);
            ShareServer.Interrupted = message => Console.Error.WriteLine("Transfer interrupted: " + message);
            Console.Out.WriteLine(url);
            Console.Out.WriteLine($"Serving for {limit} minutes on this network only; press Ctrl+C to stop. Windows may ask to allow apkshellext through the firewall.");
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            stop.CancelAfter(TimeSpan.FromMinutes(limit));
            int served = await ShareServer.Serve(listener, path, source, result.GetValue(keep), stop.Token);
            listener.Stop();
            Console.Out.WriteLine(served > 0 ? $"Done: {served} download(s)." : "Stopped with no download.");
            return 0;
        });
        return command;
    }
}
