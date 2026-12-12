using System.Buffers;
using System.Text.Json;
using AxisKit.Core.Agents.Tools;

namespace AxisKit.Hosting.Mcp;

/// <summary>
/// Sequential MCP client. The host supplies approved destinations, client authentication, tool
/// classification and execution authorization. Neither discovery nor a UI consent grants authority.
/// </summary>
public sealed class McpClient : IAsyncDisposable
{
    public const string ProtocolVersion = "2025-11-25";
    private readonly IMcpChannel _channel;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly CancellationTokenSource _shutdown = new();
    private long _id;
    private bool _ready;
    private bool _faulted;
    private int _disposed;
    public string Source { get; }

    private McpClient(string source, IMcpChannel channel)
    {
        Source = source;
        _channel = channel;
    }

    /// <summary>The caller owns the dedicated HttpClient and must disable redirects.</summary>
    public static McpClient ForHttp(HttpClient client, Uri endpoint, string? source = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(endpoint);
        if (!endpoint.IsAbsoluteUri || (endpoint.Scheme != "https" && !(endpoint.Scheme == "http" && endpoint.IsLoopback))
            || endpoint.UserInfo.Length != 0 || endpoint.Query.Length != 0 || endpoint.Fragment.Length != 0)
            throw new ArgumentException("Expected HTTPS or loopback HTTP with no credentials, query or fragment.", nameof(endpoint));
        return new(CheckSource(source ?? endpoint.AbsoluteUri), new HttpChannel(client, endpoint));
    }

    /// <summary>Only accept a fixed, absolute executable approved by the host. No shell or inherited secrets.</summary>
    public static McpClient StartStdio(string executablePath, IEnumerable<string> arguments, string? source = null) =>
        new(CheckSource(source ?? executablePath), StdioChannel.Start(executablePath, arguments));

    /// <summary>Attach to an already authenticated local process. Both streams remain caller-owned.</summary>
    public static McpClient ForStreams(string source, Stream serverOutput, Stream serverInput) =>
        new(CheckSource(source), new StdioChannel(serverOutput, serverInput));

    private static string CheckSource(string source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        return source;
    }

    public Task<JsonElement> InitializeAsync(CancellationToken cancellationToken = default) =>
        ExchangeAsync("initialize", writer =>
        {
            writer.WriteString("protocolVersion", ProtocolVersion);
            writer.WriteStartObject("capabilities");
            writer.WriteEndObject();
            writer.WriteStartObject("clientInfo");
            writer.WriteString("name", "AxisKit.Hosting");
            writer.WriteString("version", typeof(McpClient).Assembly.GetName().Version?.ToString(3) ?? "0.4.0");
            writer.WriteEndObject();
        }, cancellationToken);

    public Task<JsonElement> ListToolsAsync(CancellationToken cancellationToken = default, string? cursor = null) =>
        ListAsync("tools/list", cursor, cancellationToken);
    public Task<JsonElement> ListResourcesAsync(CancellationToken cancellationToken = default, string? cursor = null) =>
        ListAsync("resources/list", cursor, cancellationToken);
    public Task<JsonElement> ListPromptsAsync(CancellationToken cancellationToken = default, string? cursor = null) =>
        ListAsync("prompts/list", cursor, cancellationToken);

    private Task<JsonElement> ListAsync(string method, string? cursor, CancellationToken token) =>
        ExchangeAsync(method, writer => { if (cursor != null) writer.WriteString("cursor", cursor); }, token);

    public Task<JsonElement> ReadResourceAsync(string uri, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(uri);
        return ExchangeAsync("resources/read", writer => writer.WriteString("uri", uri), cancellationToken);
    }

    public Task<JsonElement> GetPromptAsync(string name, IReadOnlyDictionary<string, string> arguments,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(arguments);
        return ExchangeAsync("prompts/get", writer =>
        {
            writer.WriteString("name", name);
            writer.WriteStartObject("arguments");
            foreach (var argument in arguments) writer.WriteString(argument.Key, argument.Value);
            writer.WriteEndObject();
        }, cancellationToken);
    }

    public Task<JsonElement> CallToolAsync(ToolRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (Source != request.Tool.Source)
            throw new ArgumentException("Tool belongs to another server.", nameof(request));
        return ExchangeAsync("tools/call", writer =>
        {
            writer.WriteString("name", request.Tool.Name);
            writer.WritePropertyName("arguments");
            using var args = JsonDocument.Parse(request.ArgumentsJson);
            args.RootElement.WriteTo(writer);
        }, cancellationToken);
    }

    private async Task<JsonElement> ExchangeAsync(string method, Action<Utf8JsonWriter> write, CancellationToken token)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token, token);
        await _gate.WaitAsync(linked.Token).ConfigureAwait(false);
        try
        {
            var initialize = method == "initialize";
            if (_faulted) throw new InvalidOperationException("Reconnect after a failed exchange.");
            if (_ready == initialize) throw new InvalidOperationException("Initialize once before sending requests.");
            var id = ++_id;
            var payload = Frame(method, id, write);
            try
            {
                var result = await _channel.SendAsync(payload, id, linked.Token).ConfigureAwait(false);
                if (initialize)
                {
                    if (!result.TryGetProperty("protocolVersion", out var protocol) ||
                        protocol.ValueKind != JsonValueKind.String || protocol.GetString() != ProtocolVersion ||
                        !result.TryGetProperty("capabilities", out var caps) || caps.ValueKind != JsonValueKind.Object)
                        throw new InvalidDataException("Incompatible MCP initialization response.");
                    await _channel.SendAsync(Frame("notifications/initialized", null, null), null, linked.Token)
                        .ConfigureAwait(false);
                    _ready = true;
                }
                return result;
            }
            catch (McpRpcException) when (!initialize) { throw; }
            catch
            {
                // A partially read stdio frame must never be mistaken for the next reply.
                _faulted = true;
                throw;
            }
        }
        finally { _gate.Release(); }
    }

    private static ReadOnlyMemory<byte> Frame(string method, long? id, Action<Utf8JsonWriter>? write)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer);
        writer.WriteStartObject();
        writer.WriteString("jsonrpc", "2.0");
        if (id.HasValue) writer.WriteNumber("id", id.Value);
        writer.WriteString("method", method);
        if (write != null)
        {
            writer.WriteStartObject("params");
            write(writer);
            writer.WriteEndObject();
        }
        writer.WriteEndObject();
        writer.Flush();
        if (buffer.WrittenCount > McpFrames.Limit) throw new ArgumentOutOfRangeException(nameof(write));
        return buffer.WrittenMemory;
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try { _shutdown.Cancel(); }
        catch (AggregateException) { /* External transports may register throwing callbacks. */ }
        await _gate.WaitAsync().ConfigureAwait(false);
        try { await _channel.DisposeAsync().ConfigureAwait(false); }
        finally { _gate.Release(); _shutdown.Dispose(); }
    }
}

/// <summary>Untrusted error text and data from servers are intentionally not included in the exception.</summary>
public sealed class McpRpcException(int code) : Exception($"MCP request failed ({code}).")
{
    public int Code { get; } = code;
}
