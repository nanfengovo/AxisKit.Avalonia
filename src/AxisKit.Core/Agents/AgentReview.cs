using System.Collections.Immutable;

namespace AxisKit.Core.Agents;

/// <summary>Public progress metadata explicitly supplied by a host.</summary>
public sealed record PublicStep(string Summary, AgUiStatus Status, TimeSpan? Elapsed = null);
public sealed record ParameterChange(string Name, string? Before, string? After);
public enum ToolRisk { ReadOnly, Write, High }
public sealed record ToolDecision(string CallId, AgentChoice Choice);

/// <summary>Single-use local confirmation. Only the host can classify a known tool as read-only.</summary>
public sealed class ToolReview
{
    public string CallId { get; }
    public string ToolName { get; }
    public string Summary { get; }
    public ToolRisk Risk { get; }
    public ImmutableArray<ParameterChange> Changes { get; }
    public ToolDecision? Decision { get; private set; }

    public ToolReview(string callId, string toolName, string summary, IEnumerable<ParameterChange> changes,
        IReadOnlyDictionary<string, ToolRisk> policy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(callId);
        ArgumentException.ThrowIfNullOrWhiteSpace(toolName);
        CallId = callId;
        ToolName = toolName;
        Summary = summary;
        Changes = [.. changes];
        Risk = policy.TryGetValue(toolName, out var risk) && Enum.IsDefined(risk) ? risk : ToolRisk.High;
        if (Risk == ToolRisk.ReadOnly && Changes.Length > 0) Risk = ToolRisk.High;
    }

    public bool Decide(AgentChoice choice, bool acknowledged = false)
    {
        if (Risk == ToolRisk.ReadOnly || Decision != null || !Enum.IsDefined(choice) ||
            Risk == ToolRisk.High && choice == AgentChoice.Approve && !acknowledged) return false;
        Decision = new(CallId, choice);
        return true;
    }
}

/// <summary>Snapshot and delta are copied before display. Null indicates an absent key.</summary>
public sealed class SharedStateSnapshot
{
    public ImmutableSortedDictionary<string, string> Values { get; }
    public ImmutableArray<ParameterChange> Rows { get; }

    public SharedStateSnapshot(IReadOnlyDictionary<string, string> values, SharedStateSnapshot? previous = null)
    {
        Values = values.ToImmutableSortedDictionary(StringComparer.Ordinal);
        var before = previous?.Values ?? Values;
        Rows = [.. before.Keys.Union(Values.Keys, StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .Select(key => new ParameterChange(key, before.GetValueOrDefault(key), Values.GetValueOrDefault(key)))];
    }
}
