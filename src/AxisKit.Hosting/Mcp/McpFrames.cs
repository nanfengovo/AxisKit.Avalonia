using System.Text;
using System.Text.Json;

namespace AxisKit.Hosting.Mcp;

internal interface IMcpChannel : IAsyncDisposable
{
    ValueTask<JsonElement> SendAsync(ReadOnlyMemory<byte> frame, long? id, CancellationToken token);
}

internal static class McpFrames
{
    internal const int Limit = 2 * 1024 * 1024;

    // Notifications do not terminate a response stream. This client advertises no request handlers.
    internal static JsonElement? Result(string json, long id)
    {
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 });
        var item = doc.RootElement;
        JsonFields.RequireUnique(item);
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("jsonrpc", out var version) ||
            version.ValueKind != JsonValueKind.String || version.GetString() != "2.0")
            throw new InvalidDataException("Expected a JSON-RPC 2.0 message.");
        if (item.TryGetProperty("method", out var method))
        {
            if (!item.TryGetProperty("id", out _) && method.ValueKind == JsonValueKind.String &&
                method.GetString()!.StartsWith("notifications/", StringComparison.Ordinal))
                return null;
            throw new InvalidDataException("Server requests are unsupported.");
        }
        if (!item.TryGetProperty("id", out var received) || received.ValueKind != JsonValueKind.Number ||
            !received.TryGetInt64(out var number) || number != id)
            throw new InvalidDataException("Unexpected MCP reply id.");
        var success = item.TryGetProperty("result", out var result);
        if (item.TryGetProperty("error", out var error))
        {
            if (success || error.ValueKind != JsonValueKind.Object || !error.TryGetProperty("code", out var code) ||
                code.ValueKind != JsonValueKind.Number || !code.TryGetInt32(out var value))
                throw new InvalidDataException("Invalid RPC error.");
            throw new McpRpcException(value);
        }
        if (!success || result.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Missing MCP result.");
        return result.Clone();
    }
}

/// <summary>Bounded line reader preserving any unread bytes after a newline on process pipes.</summary>
internal sealed class McpLines(Stream input)
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private readonly byte[] _buffer = new byte[8192];
    private int _offset;
    private int _count;

    public async ValueTask<JsonElement> ReadAsync(long id, bool sse, CancellationToken token)
    {
        var total = 0;
        var skipLf = false;
        var data = new StringBuilder();
        using var line = new MemoryStream();
        while (true)
        {
            token.ThrowIfCancellationRequested();
            if (_offset == _count)
            {
                _count = await input.ReadAsync(_buffer, token).ConfigureAwait(false);
                if (_count == 0) throw new EndOfStreamException("MCP stream ended before a reply.");
                _offset = 0;
            }
            if (skipLf)
            {
                skipLf = false;
                if (_buffer[_offset] == (byte)'\n')
                {
                    _offset++;
                    if (++total > McpFrames.Limit) throw new InvalidDataException("MCP response exceeds 2 MiB.");
                    continue;
                }
            }
            var end = _offset;
            while (end < _count && _buffer[end] != (byte)'\n' && (!sse || _buffer[end] != (byte)'\r')) end++;
            var terminated = end < _count;
            total += end - _offset + (terminated ? 1 : 0);
            if (total > McpFrames.Limit) throw new InvalidDataException("MCP response exceeds 2 MiB.");
            line.Write(_buffer, _offset, end - _offset);
            _offset = terminated ? end + 1 : end;
            if (!terminated) continue;
            skipLf = sse && _buffer[end] == (byte)'\r';
            var text = Utf8.GetString(line.GetBuffer(), 0, (int)line.Length).TrimEnd('\r');
            line.SetLength(0);
            if (sse)
            {
                if (text.StartsWith("data:", StringComparison.Ordinal))
                    data.Append(text[5..].TrimStart(' ')).Append('\n');
                if (text.Length != 0 || data.Length == 0) continue;
                text = data.ToString();
                data.Clear();
            }
            if (!string.IsNullOrWhiteSpace(text) && McpFrames.Result(text, id) is { } reply)
                return reply;
        }
    }
}
