using System.IO.Pipes;
using ApkSpike;

// Out-of-process renderer for the H3 shim; exits after an idle period.
const string PipeName = "ApkSpikeWorker";
var idle = TimeSpan.FromSeconds(30);

while (true)
{
    using var server = new NamedPipeServerStream(PipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
        PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
    using var cts = new CancellationTokenSource(idle);
    try
    {
        await server.WaitForConnectionAsync(cts.Token);
    }
    catch (OperationCanceledException)
    {
        return;
    }

    using var r = new BinaryReader(server, System.Text.Encoding.UTF8, leaveOpen: true);
    using var w = new BinaryWriter(server, System.Text.Encoding.UTF8, leaveOpen: true);
    try
    {
        int len = r.ReadInt32();
        var package = r.ReadBytes(len);
        int size = r.ReadInt32();
        var bgra = IconRenderer.RenderBgra(new MemoryStream(package), Math.Clamp(size, 16, 1024), out int width, out int height);
        w.Write(0);
        w.Write(width);
        w.Write(height);
        w.Write(bgra);
    }
    catch (Exception ex)
    {
        File.AppendAllText(Path.Combine(Path.GetTempPath(), "apkspike-worker.log"), ex + Environment.NewLine);
        w.Write(ex.HResult < 0 ? ex.HResult : unchecked((int)0x80004005));
    }
    w.Flush();
}
