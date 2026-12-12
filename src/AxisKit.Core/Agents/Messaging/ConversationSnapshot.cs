using System.Collections.Immutable;

namespace AxisKit.Core.Agents.Hosting;

public sealed partial class AgentConversation
{
    /// <summary>Restores settled turns from trusted local storage without replaying requests.</summary>
    public static AgentConversation Restore(string threadId, AgentCatalog catalog, IAgentHost host,
        IEnumerable<AgentTurn> turns)
    {
        ArgumentNullException.ThrowIfNull(turns);
        var conversation = new AgentConversation(threadId, catalog, host);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var turn in turns)
        {
            if (turn == null || conversation.Turns.Count >= 64 || string.IsNullOrWhiteSpace(turn.RunId)
                || turn.RunId.Length > 256 || !ids.Add(turn.RunId) || !Enum.IsDefined(turn.Status)
                || turn.Status == AgentTurnStatus.Running || turn.Prompt == null ||
                string.IsNullOrWhiteSpace(turn.Prompt.Text) || turn.Prompt.Entities == null ||
                turn.Prompt.Entities.Any(e => e == null || string.IsNullOrWhiteSpace(e.Id) || e.Label == null) ||
                turn.Text == null || turn.Text.Length > 65536 || turn.Steps == null || turn.Steps.Count > 512 ||
                turn.Steps.Any(step => step == null || string.IsNullOrWhiteSpace(step.Name) || !Enum.IsDefined(step.Status)) ||
                turn.Status == AgentTurnStatus.Completed && string.IsNullOrWhiteSpace(turn.Text))
                throw new InvalidDataException("Invalid archived turn.");
            if (turn.Capability is { } selected && catalog.Find(selected.Kind, selected.Source, selected.Id) != selected)
                throw new InvalidDataException("Capability is unavailable or has changed.");
            var prompt = turn.Prompt with { Entities = turn.Prompt.Entities.ToImmutableArray() };
            conversation.Turns = conversation.Turns.Add(turn with { Prompt = prompt });
        }
        return conversation;
    }
}
