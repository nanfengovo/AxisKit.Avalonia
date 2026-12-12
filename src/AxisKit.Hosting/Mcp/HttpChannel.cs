using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace AxisKit.Hosting.Mcp;

internal sealed class HttpChannel(HttpClient client, Uri endpoint) : IMcpChannel
{
    private string? _session;
    private bool _initialized;

    public async ValueTask<JsonElement> SendAsync(ReadOnlyMemory<byte> frame, long? id, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Content = new ReadOnlyMemoryContent(frame);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        if (_initialized) request.Headers.Add("MCP-Protocol-Version", McpClient.ProtocolVersion);
        if (_session != null) request.Headers.Add("MCP-Session-Id", _session);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (!_initialized && response.Headers.TryGetValues("MCP-Session-Id", out var sessions))
        {
            _session = sessions.Single();
            if (_session.Length is 0 or > 4096 || _session.Any(c => c is < '!' or > '~'))
                throw new InvalidDataException("Invalid session identifier.");
        }
        _initialized = true;
        if (id == null)
        {
            if (response.StatusCode != HttpStatusCode.Accepted)
                throw new InvalidDataException("MCP notification was not accepted.");
            return default;
        }
        await using var body = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        var mime = response.Content.Headers.ContentType?.MediaType;
        if (string.Equals(mime, "text/event-stream", StringComparison.OrdinalIgnoreCase))
            return await new McpLines(body).ReadAsync(id.Value, true, token).ConfigureAwait(false);
        if (!string.Equals(mime, "application/json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Unexpected MCP content type.");
        using var bytes = new MemoryStream();
        var buffer = new byte[8192];
        while (true)
        {
            var read = await body.ReadAsync(buffer, token).ConfigureAwait(false);
            if (read == 0) break;
            if (bytes.Length + read > McpFrames.Limit) throw new InvalidDataException("MCP response exceeds 2 MiB.");
            bytes.Write(buffer, 0, read);
        }
        var json = new UTF8Encoding(false, true).GetString(bytes.GetBuffer(), 0, (int)bytes.Length);
        return McpFrames.Result(json, id.Value) ?? throw new InvalidDataException("Expected a matching result.");
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
