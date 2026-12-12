using System.Diagnostics;
using System.Text.Json;

namespace AxisKit.Hosting.Mcp;

internal sealed class StdioChannel : IMcpChannel
{
    private static readonly byte[] Newline = [(byte)'\n'];
    private readonly McpLines _output;
    private readonly Stream _input;
    private readonly Process? _process;

    internal StdioChannel(Stream output, Stream input, Process? process = null)
    {
        if (!output.CanRead || !input.CanWrite) throw new ArgumentException("Expected readable output and writable input.");
        _output = new McpLines(output);
        _input = input;
        _process = process;
    }

    internal static StdioChannel Start(string executablePath, IEnumerable<string> arguments)
    {
        if (OperatingSystem.IsBrowser()) throw new PlatformNotSupportedException();
        if (!Path.IsPathFullyQualified(executablePath) || !File.Exists(executablePath) ||
            executablePath.StartsWith(@"\\", StringComparison.Ordinal) || executablePath.StartsWith("//", StringComparison.Ordinal))
            throw new ArgumentException("Provide a trusted absolute local executable path.", nameof(executablePath));
        var start = new ProcessStartInfo(executablePath)
        {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true,
            RedirectStandardError = true, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(executablePath)!
        };
        start.Environment.Clear();
        if (OperatingSystem.IsWindows()) start.Environment["SystemRoot"] = Environment.GetEnvironmentVariable("SystemRoot");
        foreach (var arg in arguments) start.ArgumentList.Add(arg);
        var process = Process.Start(start) ?? throw new InvalidOperationException("Failed to start MCP server.");
        _ = DrainAsync(process.StandardError.BaseStream);
        return new StdioChannel(process.StandardOutput.BaseStream, process.StandardInput.BaseStream, process);
    }

    private static async Task DrainAsync(Stream error)
    {
        try { await error.CopyToAsync(Stream.Null).ConfigureAwait(false); }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
    }

    public async ValueTask<JsonElement> SendAsync(ReadOnlyMemory<byte> frame, long? id, CancellationToken token)
    {
        await _input.WriteAsync(frame, token).ConfigureAwait(false);
        await _input.WriteAsync(Newline, token).ConfigureAwait(false);
        await _input.FlushAsync(token).ConfigureAwait(false);
        return id.HasValue ? await _output.ReadAsync(id.Value, false, token).ConfigureAwait(false) : default;
    }

    public async ValueTask DisposeAsync()
    {
        if (_process == null) return;
        using var process = _process;
        process.StandardInput.Close();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        try { await process.WaitForExitAsync(limit.Token).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
    }
}
