using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using AxisKit.Core.Agents.Hosting;

namespace AxisKit.Hosting.Chat;

/// <summary>One plain-text Chat Completions choice over SSE. The caller owns the authenticated HttpClient.</summary>
public sealed class OpenAiCompatibleChatHost : IAgentHost
{
    private readonly HttpClient _client;
    private readonly Uri _endpoint;
    private readonly string _model;

    public OpenAiCompatibleChatHost(HttpClient client, Uri endpoint, string model)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        if (!endpoint.IsAbsoluteUri || !string.IsNullOrEmpty(endpoint.UserInfo) || !string.IsNullOrEmpty(endpoint.Fragment)
            || (endpoint.Scheme != "https" && !(endpoint.IsLoopback && endpoint.Scheme == "http")))
            throw new ArgumentException("Use an HTTPS endpoint or an HTTP loopback endpoint.", nameof(endpoint));
        _client = client;
        _endpoint = endpoint;
        _model = model;
    }

    public async IAsyncEnumerable<string> StreamAsync(AgentRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (request.Capability != null || request.Prompt.Entities.Count != 0 ||
            request.History.Any(t => t.Capability != null || t.Prompt.Entities.Count != 0 || t.Status != AgentTurnStatus.Completed))
            throw new NotSupportedException("This adapter accepts only plain text. Route tools and entities separately.");
        cancellationToken.ThrowIfCancellationRequested();
        using var message = new HttpRequestMessage(HttpMethod.Post, _endpoint) { Content = CreateBody(request) };
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        using var response = await _client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        if (!string.Equals(response.Content.Headers.ContentType?.MediaType, "text/event-stream", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Expected an SSE response.");
        var identity = $"\"threadId\":{Quote(request.ThreadId)},\"runId\":{Quote(request.RunId)}";
        var id = Quote(request.RunId + "-reply");
        yield return $"{{\"type\":\"RUN_STARTED\",{identity}}}";
        yield return $"{{\"type\":\"TEXT_MESSAGE_START\",\"messageId\":{id},\"role\":\"assistant\"}}";
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var stopped = false;
        var emitted = false;
        await foreach (var frame in ReadEvents(stream, cancellationToken))
        {
            if (frame == "[DONE]")
            {
                if (!stopped || !emitted) throw new InvalidDataException("Incomplete text response.");
                yield return $"{{\"type\":\"TEXT_MESSAGE_END\",\"messageId\":{id}}}";
                yield return $"{{\"type\":\"RUN_FINISHED\",{identity}}}";
                yield break;
            }

            using var document = JsonDocument.Parse(frame, new JsonDocumentOptions { MaxDepth = 16 });
            var root = document.RootElement;
            JsonFields.RequireUnique(root);
            if (root.TryGetProperty("error", out _)) throw new InvalidDataException("Provider rejected the request.");
            var choices = root.GetProperty("choices");
            if (choices.GetArrayLength() == 0 && root.TryGetProperty("usage", out _)) continue;
            if (stopped || choices.GetArrayLength() != 1 || choices[0].GetProperty("index").GetInt32() != 0)
                throw new InvalidDataException("Unexpected response choice.");
            var choice = choices[0];
            var delta = choice.GetProperty("delta");
            if (delta.TryGetProperty("tool_calls", out var calls) && calls.ValueKind != JsonValueKind.Null ||
                delta.TryGetProperty("function_call", out var function) && function.ValueKind != JsonValueKind.Null ||
                delta.TryGetProperty("role", out var role) && role.GetString() != "assistant")
                throw new NotSupportedException("Only assistant text is supported.");
            if (choice.TryGetProperty("finish_reason", out var reason) && reason.ValueKind != JsonValueKind.Null)
            {
                if (reason.GetString() != "stop") throw new InvalidDataException("Completion stopped unexpectedly.");
                stopped = true;
            }
            if (delta.TryGetProperty("content", out var field) && field.GetString() is { Length: > 0 } text)
            {
                emitted = true;
                // Escaping a single UTF-16 unit can require six JSON characters.
                for (var offset = 0; offset < text.Length;)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var end = Math.Min(text.Length, offset + 8192);
                    if (end < text.Length && char.IsHighSurrogate(text[end - 1])) end--;
                    yield return $"{{\"type\":\"TEXT_MESSAGE_CONTENT\",\"messageId\":{id},\"delta\":{Quote(text[offset..end])}}}";
                    offset = end;
                }
            }
        }
        throw new EndOfStreamException("Missing SSE completion marker.");
    }

    private ByteArrayContent CreateBody(AgentRequest request)
    {
        using var bytes = new MemoryStream();
        using var json = new Utf8JsonWriter(bytes);
        json.WriteStartObject();
        json.WriteString("model", _model);
        json.WriteBoolean("stream", true);
        json.WriteStartArray("messages");
        foreach (var turn in request.History)
        {
            Append("user", turn.Prompt.Text);
            Append("assistant", turn.Text);
        }
        Append("user", request.Prompt.Text);
        json.WriteEndArray();
        json.WriteEndObject();
        json.Flush();
        return new ByteArrayContent(bytes.ToArray()) { Headers = { ContentType = new MediaTypeHeaderValue("application/json") } };

        void Append(string role, string text)
        {
            json.WriteStartObject();
            json.WriteString("role", role);
            json.WriteString("content", text);
            json.WriteEndObject();
        }
    }

    private static string Quote(string text) => $"\"{JsonEncodedText.Encode(text)}\"";

    // Read bounded lines even when the peer never sends a newline. CR, LF and CRLF are valid.
    private static async IAsyncEnumerable<string> ReadEvents(Stream stream,
        [EnumeratorCancellation] CancellationToken token)
    {
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true), leaveOpen: true);
        var buffer = new char[4096];
        var data = new StringBuilder();
        var line = new StringBuilder();
        var cr = false;
        while (true)
        {
            int count = await reader.ReadAsync(buffer.AsMemory(), token);
            if (count == 0) yield break;
            for (var i = 0; i < count; i++)
            {
                var ch = buffer[i];
                var skip = cr && ch == '\n';
                cr = ch == '\r';
                if (skip) continue;
                if (ch is not ('\r' or '\n'))
                {
                    if (line.Length + data.Length >= 65536) throw new InvalidDataException("Oversized SSE event.");
                    line.Append(ch);
                    continue;
                }
                if (line.Length == 0 && data.Length > 0)
                {
                    yield return data.ToString().Trim();
                    data.Clear();
                }
                else if (line.ToString() is { } value && value.StartsWith("data:", StringComparison.Ordinal))
                    data.Append(value, 5, value.Length - 5).Append('\n');
                line.Clear();
            }
        }
    }
}
