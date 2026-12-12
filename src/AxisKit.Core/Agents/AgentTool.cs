using System.Text.Json;
using System.Text.Json.Nodes;

namespace AxisKit.Core.Agents;

public enum AgentChoice { Approve, Deny, Cancel }
public enum AgentPhase { Idle, Running, AwaitingDecision, Responded, Completed, Failed }

/// <summary>A user response for a single tool interrupt. An approval never supplies a tool result.</summary>
public sealed record AgentDecision(
    string ThreadId, string RunId, string InterruptId, string ToolCallId, AgentChoice Choice)
{
    /// <summary>Creates the resume array fragment for a host-built RunAgentInput.</summary>
    public string ToResumeJson()
    {
        var response = new JsonObject { ["interruptId"] = InterruptId };
        if (Choice == AgentChoice.Cancel)
            response["status"] = "cancelled";
        else
        {
            response["status"] = "resolved";
            response["payload"] = new JsonObject { ["approved"] = Choice == AgentChoice.Approve };
        }
        return new JsonArray(response).ToJsonString();
    }
}

public sealed record AgentApproval(string Id, string ToolCallId, string Message);

/// <summary>An immutable tool proposal and its observed outcome. Result may carry a service error.</summary>
public sealed record AgentTool(
    string Id, string Name, string Arguments = "", bool ArgumentsComplete = false,
    AgentDecision? Decision = null, string? Result = null, string? ResultMessageId = null)
{
    internal AgentTool Append(string delta)
    {
        if (delta.Length == 0)
            throw new JsonException("Expected a non-empty tool argument fragment.");
        if (ArgumentsComplete || Arguments.Length + delta.Length > 8192)
            throw new JsonException("Tool arguments already closed or over 8192 characters.");
        return this with { Arguments = Arguments + delta };
    }

    internal AgentTool FinishArguments()
    {
        if (ArgumentsComplete)
            throw new JsonException("Tool arguments already closed.");
        var arguments = Arguments.Length == 0 ? "{}" : Arguments;
        using var document = AgentJson.Parse(arguments);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
            throw new JsonException("Expected a complete JSON object for tool arguments.");
        return this with { Arguments = arguments, ArgumentsComplete = true };
    }

    internal AgentTool Receive(JsonElement item)
    {
        if (!ArgumentsComplete || Result != null)
            throw new JsonException("Tool arguments are incomplete or a result already exists.");
        return this with
        {
            Result = item.Required("content").AsText(8192),
            ResultMessageId = item.Key("messageId")
        };
    }
}
