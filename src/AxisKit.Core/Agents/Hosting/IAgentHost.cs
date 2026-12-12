using System.Collections.Immutable;

namespace AxisKit.Core.Agents.Hosting;

public enum AgentTurnStatus { Running, Completed, Cancelled, Failed }

public sealed record AgentTurn(string RunId, AgentPrompt Prompt, AgentCapability? Capability,
    string Text, AgentTurnStatus Status, string? Error, ImmutableList<AgUiStep> Steps);

/// <summary>History excludes the current, cancelled and failed turns. Entity IDs remain separate from prose.</summary>
public sealed record AgentRequest(string ThreadId, string RunId, AgentPrompt Prompt,
    AgentCapability? Capability, ImmutableList<AgentTurn> History);

/// <summary>
/// A host must revalidate the user, selected capability, entity access and arguments at execution time.
/// The host alone chooses endpoints, loads skills, authenticates and authorizes tool or remote-agent work.
/// Return one complete AG-UI JSON event per item, using the request's thread and run IDs. Expose only
/// public step summaries, assistant text and display-safe errors. Honour cancellation promptly.
/// </summary>
public interface IAgentHost
{
    IAsyncEnumerable<string> StreamAsync(AgentRequest request, CancellationToken cancellationToken);
}
