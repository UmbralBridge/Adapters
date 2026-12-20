using System.Diagnostics;

namespace UmbralBridge.AdapterSdk;

public sealed record Invocation(Package Package, Grant Grant, Request Request);

public static class AdapterClient
{
    public static async Task<byte[]> ReadBoundedAsync(Stream stream, int limit, CancellationToken token)
    {
        var bytes = new byte[limit + 1];
        var n = 0;
        while (n <= limit)
        {
            int read = await stream.ReadAsync(bytes.AsMemory(n), token);
            if (read == 0) return bytes[..n];
            n += read;
        }
        throw new InvalidDataException("Message too large");
    }

    // Install this executable alongside the trusted client. Never take its path from a manifest.
    public static async Task<Response> InvokeAsync(Invocation invocation, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var data = Protocol.Encode(invocation);
        if (data.Length > Protocol.MaxEnvelope) throw new InvalidDataException();
        var snapshot = Protocol.Decode<Invocation>(data);
        Protocol.Authorize(snapshot.Package, snapshot.Grant, snapshot.Request);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(3));
        var folder = Path.Combine(AppContext.BaseDirectory, "Worker");
        if (!Directory.Exists(folder)) folder = AppContext.BaseDirectory;
        var info = new ProcessStartInfo(Path.Combine(folder,
            OperatingSystem.IsWindows() ? "UmbralBridge.AdapterHost.exe" : "UmbralBridge.AdapterHost"))
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = folder,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        info.Environment.Clear();
        foreach (var key in new[] { "SystemRoot", "DOTNET_ROOT", "TEMP", "TMP" })
            if (Environment.GetEnvironmentVariable(key) is { } value) info.Environment[key] = value;
        using var worker = Process.Start(info) ?? throw new IOException();
        using var stop = deadline.Token.Register(() =>
        {
            try { if (!worker.HasExited) worker.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        });
        try
        {
            await worker.StandardInput.BaseStream.WriteAsync(data, deadline.Token);
            worker.StandardInput.Close();
            var reply = await ReadBoundedAsync(worker.StandardOutput.BaseStream, Protocol.MaxFrame, deadline.Token);
            await worker.WaitForExitAsync(deadline.Token);
            if (worker.ExitCode != 0) throw new InvalidDataException("Adapter rejected");
            return Protocol.Validate(snapshot.Package, snapshot.Grant, snapshot.Request, Protocol.Decode<Response>(reply));
        }
        finally
        {
            if (!worker.HasExited) worker.Kill();
        }
    }
}
