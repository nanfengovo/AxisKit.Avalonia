using System.Text.Json;

namespace AxisKit.Core.Agents.Hosting;

/// <summary>One ordered AG-UI text stream. Tool approvals belong to AgentSession, never to chat text.</summary>
internal sealed class AgentReply(AgentRequest request)
{
    private readonly AgUiRun _run = new();
    private readonly HashSet<string> _ids = new(StringComparer.Ordinal);
    private string? _message;

    public AgentTurn Turn { get; private set; } = new(request.RunId, request.Prompt, request.Capability,
        "", AgentTurnStatus.Running, null, []);

    public bool Apply(string json)
    {
        using var doc = AgentJson.Parse(json);
        var item = doc.RootElement;
        var type = item.Key("type");
        if (item.TryGetProperty("subagentRunId", out _)) return false;
        if (item.TryGetProperty("threadId", out var thread) && thread.AsText() != request.ThreadId ||
            item.TryGetProperty("runId", out var run) && run.AsText() != request.RunId)
            throw new JsonException("Unexpected conversation identity.");

        switch (type)
        {
            case "TEXT_MESSAGE_START":
                var id = item.Key("messageId");
                if (_run.Status != AgUiStatus.Running || _message != null ||
                    item.Key("role") != "assistant" || _ids.Count >= 64 || !_ids.Add(id))
                    throw new JsonException("Expected a new assistant message.");
                _message = id;
                return false;
            case "TEXT_MESSAGE_CONTENT":
                if (_message != item.Key("messageId")) throw new JsonException("Mismatched text fragment.");
                var delta = item.Required("delta").AsText(65536);
                var separator = _ids.Count > 1 && _firstFragment ? "\n\n" : "";
                if (delta.Length == 0 || Turn.Text.Length + separator.Length + delta.Length > 65536)
                    throw new JsonException("Invalid assistant text length.");
                Turn = Turn with { Text = Turn.Text + separator + delta };
                _firstFragment = false;
                return true;
            case "TEXT_MESSAGE_END":
                if (_message != item.Key("messageId")) throw new JsonException("Mismatched message end.");
                _message = null;
                _firstFragment = true;
                return false;
            case "RUN_FINISHED" when _message != null || string.IsNullOrWhiteSpace(Turn.Text):
                throw new JsonException("Incomplete message.");
            case "TEXT_MESSAGE_CHUNK":
            case string tool when tool.StartsWith("TOOL_CALL_", StringComparison.Ordinal):
                throw new JsonException("Normalize chunks and handle tool workflows in the host.");
            default:
                if (!_run.Apply(json)) return false;
                var status = _run.Status switch
                {
                    AgUiStatus.Completed => AgentTurnStatus.Completed,
                    AgUiStatus.Failed => AgentTurnStatus.Failed,
                    _ => AgentTurnStatus.Running
                };
                Turn = Turn with { Status = status, Steps = _run.Steps, Error = _run.Error };
                return true;
        }
    }

    private bool _firstFragment = true;
}
