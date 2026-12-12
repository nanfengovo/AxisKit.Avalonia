using System.Collections.Immutable;
using System.Text.Json;

namespace AxisKit.Core.Agents;

public enum AgUiStatus { Idle, Running, Completed, Failed }

public sealed record AgUiStep(string Name, AgUiStatus Status);

/// <summary>Reduces an ordered, single-run AG-UI lifecycle stream. Supply one JSON event per call.</summary>
public sealed class AgUiRun
{
    public string? ThreadId { get; private set; }
    public string? RunId { get; private set; }
    public AgUiStatus Status { get; private set; }
    public string? Error { get; private set; }
    public ImmutableList<AgUiStep> Steps { get; private set; } = [];

    public event EventHandler? Changed;

    /// <summary>
    /// Returns false for unrelated event types. Invalid or misordered lifecycle events throw
    /// <see cref="JsonException"/> and leave the previous state intact.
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
                if (Status != AgUiStatus.Idle)
                    throw new JsonException("Create one reducer per run.");
                (ThreadId, RunId) = (item.Key("threadId"), item.Key("runId"));
                Status = AgUiStatus.Running;
                break;

            case "STEP_STARTED":
            case "STEP_FINISHED":
                RequireCurrent(item);
                UpdateStep(item.Key("stepName"), type == "STEP_STARTED");
                break;

            case "RUN_FINISHED":
                RequireCurrent(item);
                if (item.Key("threadId") != ThreadId || item.Key("runId") != RunId)
                    throw new JsonException("Unexpected completion identity.");
                if (item.TryGetProperty("outcome", out var outcome) && outcome.Key("type") != "success")
                    throw new JsonException("Only successful RUN_FINISHED outcomes are supported.");
                if (Steps.Any(step => step.Status == AgUiStatus.Running))
                    throw new JsonException("Finish active steps before completing the run.");
                Status = AgUiStatus.Completed;
                break;

            case "RUN_ERROR":
                RequireCurrent(item);
                Error = item.Required("message").AsText(2048, false);
                Steps = Steps.ConvertAll(step => step.Status == AgUiStatus.Running
                    ? step with { Status = AgUiStatus.Failed } : step);
                Status = AgUiStatus.Failed;
                break;

            default:
                return false;
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private void RequireCurrent(JsonElement item)
    {
        if (Status != AgUiStatus.Running
            || item.TryGetProperty("runId", out var run) && run.AsText() != RunId
            || item.TryGetProperty("threadId", out var thread) && thread.AsText() != ThreadId)
            throw new JsonException("Event does not belong to the active run.");
    }

    private void UpdateStep(string name, bool starting)
    {
        var index = Steps.FindIndex(step => step.Name == name && step.Status == AgUiStatus.Running);
        if (starting)
        {
            if (index >= 0 || Steps.Count >= 512)
                throw new JsonException("Duplicate active step or step limit exceeded.");
            Steps = Steps.Add(new(name, AgUiStatus.Running));
        }
        else
        {
            if (index < 0)
                throw new JsonException("No matching active step.");
            Steps = Steps.SetItem(index, new(name, AgUiStatus.Completed));
        }
    }
}
