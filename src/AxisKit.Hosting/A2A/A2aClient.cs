using System.Collections.Immutable;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AxisKit.Core.Agents.Collaboration;

namespace AxisKit.Hosting.A2A;

public abstract record A2aResponse(string Source, string? ContextId);
public sealed record A2aMessage(string Source, string? ContextId, string MessageId, string Text)
    : A2aResponse(Source, ContextId);
public enum A2aTaskState { Submitted, Working, Completed, Failed, Canceled, InputRequired, Rejected, AuthRequired }
public sealed record A2aTask(string Source, string ContextId, string Id, A2aTaskState State,
    string? Detail, ImmutableArray<ArtifactRevision> Artifacts) : A2aResponse(Source, ContextId)
{
    public bool IsTerminal => State is A2aTaskState.Completed or A2aTaskState.Failed
        or A2aTaskState.Canceled or A2aTaskState.Rejected;
}

/// <summary>
/// A2A v1.0 HTTP+JSON text subset. The host supplies an authenticated HttpClient with a trusted
/// BaseAddress and redirects disabled. Card URLs and artifact references are never followed.
/// </summary>
public sealed class A2aClient
{
    private readonly HttpClient _http;
    private readonly Uri _endpoint;
    public string Source { get; }

    public A2aClient(HttpClient http, string source)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        var root = http.BaseAddress;
        if (root == null || root.UserInfo.Length != 0 || root.Query.Length != 0 || root.Fragment.Length != 0 ||
            !(root.Scheme == Uri.UriSchemeHttps || root.Scheme == Uri.UriSchemeHttp && root.IsLoopback))
            throw new ArgumentException("Set a trusted HTTPS or loopback HTTP base address.", nameof(http));
        _endpoint = new Uri(root.AbsoluteUri.TrimEnd('/') + "/");
        _http = http;
        Source = source;
    }

    public async Task<AgentProfile> GetAgentCardAsync(CancellationToken cancellationToken = default)
    {
        using var doc = await RequestAsync("/.well-known/agent-card.json", null, cancellationToken).ConfigureAwait(false);
        return AgentProfile.FromCard(Source, doc.RootElement.GetRawText(), AgentAvailability.Available);
    }

    /// <summary>Supply taskId and contextId for a follow-up. The result may be a direct message or a task.</summary>
    public async Task<A2aResponse> SendMessageAsync(string text, string? contextId = null, string? taskId = null,
        bool returnImmediately = false, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        if (text.Length > 65536) throw new ArgumentOutOfRangeException(nameof(text));
        if (contextId != null) ValidateId(contextId);
        if (taskId != null)
        {
            ValidateId(taskId);
            ArgumentException.ThrowIfNullOrWhiteSpace(contextId);
        }
        using var buffer = new MemoryStream();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteStartObject("message");
            writer.WriteString("role", "ROLE_USER");
            writer.WriteString("messageId", Guid.NewGuid().ToString("N"));
            if (contextId != null) writer.WriteString("contextId", contextId);
            if (taskId != null) writer.WriteString("taskId", taskId);
            writer.WriteStartArray("parts");
            writer.WriteStartObject();
            writer.WriteString("text", text);
            writer.WriteEndObject();
            writer.WriteEndArray();
            writer.WriteEndObject();
            writer.WriteStartObject("configuration");
            writer.WriteBoolean("returnImmediately", returnImmediately);
            writer.WriteStartArray("acceptedOutputModes");
            writer.WriteStringValue("text/plain");
            writer.WriteEndArray();
            writer.WriteEndObject();
            writer.WriteEndObject();
        }
        using var doc = await RequestAsync("message:send", buffer.ToArray(), cancellationToken).ConfigureAwait(false);
        var root = doc.RootElement;
        var hasMessage = root.TryGetProperty("message", out var message);
        if (hasMessage == root.TryGetProperty("task", out var task))
            throw new JsonException("Expected exactly one A2A task or message.");
        A2aResponse result;
        if (hasMessage)
        {
            if (Required(message, "role") != "ROLE_AGENT") throw new JsonException("Unexpected sender role.");
            result = new A2aMessage(Source, Optional(message, "contextId"), Required(message, "messageId"), Parts(message));
        }
        else result = ReadTask(task, taskId);
        if (contextId != null && result.ContextId != contextId)
            throw new JsonException("Unexpected response context.");
        return result;
    }

    public Task<A2aTask> GetTaskAsync(string id, CancellationToken cancellationToken = default) =>
        TaskOperationAsync(id, false, cancellationToken);

    /// <summary>Cancellation is confirmed only by the returned state. A local token abandons the HTTP wait.</summary>
    public Task<A2aTask> CancelTaskAsync(string id, CancellationToken cancellationToken = default) =>
        TaskOperationAsync(id, true, cancellationToken);

    private async Task<A2aTask> TaskOperationAsync(string id, bool cancel, CancellationToken cancellationToken)
    {
        ValidateId(id);
        var path = $"tasks/{Uri.EscapeDataString(id)}" + (cancel ? ":cancel" : "");
        using var doc = await RequestAsync(path, cancel ? "{}"u8.ToArray() : null, cancellationToken).ConfigureAwait(false);
        return ReadTask(doc.RootElement, id);
    }

    private async Task<JsonDocument> RequestAsync(string path, byte[]? body, CancellationToken cancellationToken)
    {
        // Prefix the relative path so that the colon in message:send cannot become a URI scheme.
        var uri = new Uri(_endpoint, path.StartsWith('/') ? path : "./" + path);
        using var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, uri);
        request.Headers.Add("A2A-Version", "1.0");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (body != null)
        {
            request.Content = new ByteArrayContent(body);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        }
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        const int limit = 1_048_576;
        if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException("A2A response exceeds 1 MiB.");
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var bytes = new MemoryStream();
        var chunk = new byte[8192];
        int count;
        while ((count = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) != 0)
        {
            if (bytes.Length + count > limit) throw new InvalidDataException("A2A response exceeds 1 MiB.");
            bytes.Write(chunk, 0, count);
        }
        var options = new JsonDocumentOptions { MaxDepth = 32 };
#if NET10_0_OR_GREATER
        options.AllowDuplicateProperties = false;
#endif
        var doc = JsonDocument.Parse(bytes.ToArray(), options);
        try
        {
            if (doc.RootElement.ValueKind != JsonValueKind.Object) throw new JsonException("Expected an A2A object.");
#if !NET10_0_OR_GREATER
            RejectDuplicates(doc.RootElement);
#endif
            return doc;
        }
        catch { doc.Dispose(); throw; }
    }

#if !NET10_0_OR_GREATER
    private static void RejectDuplicates(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array)
            foreach (var child in element.EnumerateArray()) RejectDuplicates(child);
        if (element.ValueKind != JsonValueKind.Object) return;
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (!keys.Add(property.Name)) throw new JsonException("Duplicate A2A field.");
            RejectDuplicates(property.Value);
        }
    }
#endif

    private A2aTask ReadTask(JsonElement task, string? expected)
    {
        var id = Required(task, "id");
        if (expected != null && expected != id) throw new JsonException("Unexpected task identity.");
        if (!task.TryGetProperty("status", out var status)) throw new JsonException("Missing task status.");
        var state = Required(status, "state") switch
        {
            "TASK_STATE_SUBMITTED" => A2aTaskState.Submitted,
            "TASK_STATE_WORKING" => A2aTaskState.Working,
            "TASK_STATE_COMPLETED" => A2aTaskState.Completed,
            "TASK_STATE_FAILED" => A2aTaskState.Failed,
            "TASK_STATE_CANCELED" => A2aTaskState.Canceled,
            "TASK_STATE_INPUT_REQUIRED" => A2aTaskState.InputRequired,
            "TASK_STATE_REJECTED" => A2aTaskState.Rejected,
            "TASK_STATE_AUTH_REQUIRED" => A2aTaskState.AuthRequired,
            _ => throw new JsonException("Unknown task state.")
        };
        var detail = status.TryGetProperty("message", out var message) ? Parts(message) : null;
        var artifacts = ImmutableArray.CreateBuilder<ArtifactRevision>();
        if (task.TryGetProperty("artifacts", out var entries))
        {
            if (entries.ValueKind != JsonValueKind.Array) throw new JsonException("Expected artifacts.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in entries.EnumerateArray())
            {
                var artifactId = Required(entry, "artifactId");
                if (!ids.Add(artifactId)) throw new JsonException("Duplicate artifact ID.");
                artifacts.Add(new(artifactId, Optional(entry, "name") ?? artifactId, "text/plain", Parts(entry), id));
            }
        }
        return new(Source, Required(task, "contextId"), id, state, detail, artifacts.ToImmutable());
    }

    private static string Parts(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object || !value.TryGetProperty("parts", out var parts) ||
            parts.ValueKind != JsonValueKind.Array || parts.GetArrayLength() == 0) throw new JsonException("Missing parts.");
        var text = new StringBuilder();
        foreach (var part in parts.EnumerateArray())
        {
            if (part.ValueKind != JsonValueKind.Object || part.TryGetProperty("url", out _) ||
                part.TryGetProperty("raw", out _) || part.TryGetProperty("data", out _) ||
                !part.TryGetProperty("text", out var field) || field.ValueKind != JsonValueKind.String)
                throw new JsonException("Only A2A text parts are supported.");
            text.Append(field.GetString());
        }
        return text.ToString();
    }

    private static string? Optional(JsonElement element, string key) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(key, out var field)
            ? Required(element, key) : null;

    private static string Required(JsonElement element, string key)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(key, out var field)
            || field.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(field.GetString()))
            throw new JsonException($"Missing or invalid {key}.");
        return field.GetString()!;
    }

    private static void ValidateId(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        if (id.Length > 512 || id is "." or ".." || id.Any(char.IsControl))
            throw new ArgumentException("Invalid identifier.", nameof(id));
    }
}
