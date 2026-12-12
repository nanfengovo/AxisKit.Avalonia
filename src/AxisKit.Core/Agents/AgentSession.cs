using System.Collections.Immutable;
using System.Text.Json;

namespace AxisKit.Core.Agents;

/// <summary>
/// Sequential AG-UI tool runs within a single thread. This profile supports one tool interrupt per
/// pause. The host authorizes, submits and executes actions. All events run on the caller's thread.
/// </summary>
public sealed class AgentSession
{
    private AgUiRun _run = new();
    private readonly HashSet<string> _runs = new(StringComparer.Ordinal);
    private ImmutableList<AgUiStep> _history = [];

    public string? ThreadId => _run.ThreadId;
    public string? RunId => _run.RunId;
    public string? Error => _run.Error;
    public AgentPhase Phase { get; private set; }
    public AgentApproval? Pending { get; private set; }
    public ImmutableList<AgUiStep> Steps => _history.AddRange(_run.Steps);
    public ImmutableList<AgentTool> Tools { get; private set; } = [];
    public event EventHandler? Changed;
    public event EventHandler<AgentDecision>? DecisionMade;

    /// <summary>
    /// Takes one complete AG-UI event. Unknown event types are ignored. Unsupported interrupt
    /// formats throw JsonException and leave the session unchanged.
    /// </summary>
    public bool Apply(string json)
    {
        using var document = AgentJson.Parse(json);
        var item = document.RootElement;
        var type = item.Key("type");
        if (item.TryGetProperty("subagentRunId", out _))
            return false;

        switch (type)
        {
            case "RUN_STARTED":
                Start(item, json);
                break;
            case "TOOL_CALL_START":
            case "TOOL_CALL_ARGS":
            case "TOOL_CALL_END":
            case "TOOL_CALL_RESULT":
                RequireActive(item);
                UpdateTool(item, type);
                break;
            case "RUN_FINISHED":
                RequireActive(item);
                if (item.TryGetProperty("outcome", out var outcome) && outcome.Key("type") == "interrupt")
                    Pause(item, outcome);
                else
                {
                    if (Tools.Any(tool => tool.Result == null))
                        throw new JsonException("A tool result is still missing.");
                    _run.Apply(json);
                    Phase = AgentPhase.Completed;
                }
                break;
            case "STEP_STARTED":
            case "STEP_FINISHED":
            case "RUN_ERROR":
                RequireActive(item);
                if (type == "STEP_STARTED" && Steps.Count >= 512)
                    throw new JsonException("Session step limit exceeded.");
                _run.Apply(json);
                if (type == "RUN_ERROR") Phase = AgentPhase.Failed;
                break;
            default:
                return false;
        }
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Accepts only a live interrupt. Duplicate or stale responses have no effect.</summary>
    public bool Decide(string interruptId, AgentChoice choice)
    {
        if (Pending is not { } pending || pending.Id != interruptId || !Enum.IsDefined(choice))
            return false;

        var answer = new AgentDecision(ThreadId!, RunId!, pending.Id, pending.ToolCallId, choice);
        var index = Tools.FindIndex(tool => tool.Id == pending.ToolCallId);
        Tools = Tools.SetItem(index, Tools[index] with { Decision = answer });
        Phase = AgentPhase.Responded;
        Pending = null;
        Changed?.Invoke(this, EventArgs.Empty);
        DecisionMade?.Invoke(this, answer);
        return true;
    }

    private void Start(JsonElement item, string json)
    {
        var runId = item.Key("runId");
        if (Phase is not (AgentPhase.Idle or AgentPhase.Responded) || _runs.Contains(runId) ||
            ThreadId != null && item.Key("threadId") != ThreadId)
            throw new JsonException("Expected a fresh run on the same thread after a response.");

        var next = new AgUiRun();
        next.Apply(json);
        _history = Steps;
        _runs.Add(runId);
        _run = next;
        Phase = AgentPhase.Running;
    }

    private void RequireActive(JsonElement item)
    {
        if (Phase != AgentPhase.Running ||
            item.TryGetProperty("runId", out var run) && run.AsText() != RunId ||
            item.TryGetProperty("threadId", out var thread) && thread.AsText() != ThreadId)
            throw new JsonException("Event is outside the active run.");
    }

    private void UpdateTool(JsonElement item, string type)
    {
        var id = item.Key("toolCallId");
        var index = Tools.FindIndex(tool => tool.Id == id);
        if (type == "TOOL_CALL_START")
        {
            if (index >= 0 || Tools.Count >= 64)
                throw new JsonException("Duplicate tool ID or tool limit exceeded.");
            Tools = Tools.Add(new(id, item.Key("toolCallName")));
            return;
        }

        if (index < 0)
            throw new JsonException("No matching tool proposal.");
        var tool = Tools[index];
        var updated = type switch
        {
            "TOOL_CALL_ARGS" => tool.Append(item.Required("delta").AsText(8192)),
            "TOOL_CALL_END" => tool.FinishArguments(),
            "TOOL_CALL_RESULT" => tool.Receive(item),
            _ => throw new InvalidOperationException("Unknown tool event.")
        };
        Tools = Tools.SetItem(index, updated);
    }

    private void Pause(JsonElement item, JsonElement outcome)
    {
        if (item.Key("runId") != RunId || item.Key("threadId") != ThreadId ||
            _run.Steps.Any(step => step.Status == AgUiStatus.Running))
            throw new JsonException("Finish active steps before a tool interrupt.");

        var interrupts = outcome.Required("interrupts");
        if (interrupts.ValueKind != JsonValueKind.Array || interrupts.GetArrayLength() != 1)
            throw new JsonException("Only one tool interrupt per run is supported.");

        var request = interrupts[0];
        request.Only("id", "reason", "toolCallId", "message", "metadata");
        if (request.Key("reason") != "tool_call")
            throw new JsonException("Only tool-bound approvals are supported.");
        var id = request.Key("id");
        var call = request.Key("toolCallId");
        if (!Tools.Any(tool => tool.Id == call && tool.ArgumentsComplete && tool.Result == null && tool.Decision == null)
            || Tools.Any(tool => tool.Decision?.InterruptId == id))
            throw new JsonException("Invalid tool approval correlation.");

        var prompt = request.TryGetProperty("message", out var message) ? message.AsText() : "";
        Pending = new(id, call, prompt);
        Phase = AgentPhase.AwaitingDecision;
    }
}
