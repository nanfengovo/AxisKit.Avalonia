using System.Collections.Immutable;
using AxisKit.Core.Agents.Hosting;

namespace AxisKit.Core.Agents.Collaboration;

public enum AgentAvailability { Available, Busy, Offline }

/// <summary>Host-approved identity and display metadata. Never contains a bearer token or endpoint.</summary>
public sealed record AgentProfile(string Id, string Name, string Description, string Version,
    AgentAvailability Availability, ImmutableArray<AgentCapability> Skills)
{
    public bool Matches(string? query, bool availableOnly)
    {
        if (availableOnly && Availability != AgentAvailability.Available) return false;
        var term = query?.Trim();
        if (string.IsNullOrEmpty(term)) return true;
        bool Has(string value) => value.Contains(term, StringComparison.OrdinalIgnoreCase);
        return Has(Id) || Has(Name) || Has(Description) || Skills.Any(s => Has(s.Title) || Has(s.Id));
    }

    public static AgentProfile FromCard(string source, string json, AgentAvailability availability)
    {
        using var doc = AgentJson.Parse(json);
        var root = doc.RootElement;
        return new(source, root.Key("name"), root.Required("description").AsText(), root.Key("version"),
            availability, AgentDiscovery.FromAgentCard(source, json));
    }
}

public enum DelegationState { Queued, Working, InputRequired, Completed, Failed, Cancelled, Rejected }
public sealed record DelegatedTask(string Id, string? ParentId, string AgentId, string Title,
    DelegationState State, string Detail, TimeSpan Elapsed)
{
    public bool IsTerminal => State is DelegationState.Completed or DelegationState.Failed
        or DelegationState.Cancelled or DelegationState.Rejected;
}

/// <summary>Snapshots are ordered parent before child. Cancellation requests are not task results.</summary>
public sealed class DelegationLog
{
    public ImmutableList<DelegatedTask> Items { get; private set; } = [];
    private readonly Dictionary<string, int> _levels = new(StringComparer.Ordinal);
    public int Depth(string id) => _levels[id];
    public event EventHandler? Changed;

    public void Apply(DelegatedTask task)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(task.Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(task.AgentId);
        if (task.Elapsed < TimeSpan.Zero || !Enum.IsDefined(task.State)) throw new ArgumentException("Invalid task.");
        var index = Items.FindIndex(t => t.Id == task.Id);
        if (index < 0)
        {
            var depth = 0;
            if (task.ParentId is { } parent)
            {
                if (!_levels.TryGetValue(parent, out var level) || level >= 15)
                    throw new ArgumentException("Missing parent or depth exceeds 16.");
                depth = level + 1;
            }
            _levels.Add(task.Id, depth);
            Items = Items.Add(task);
        }
        else
        {
            var previous = Items[index];
            if (task == previous) return;
            if (previous.IsTerminal || previous.ParentId != task.ParentId || previous.AgentId != task.AgentId ||
                task.Elapsed < previous.Elapsed || task.State == DelegationState.Queued && previous.State != DelegationState.Queued)
                throw new InvalidOperationException("Invalid task transition or identity change.");
            Items = Items.SetItem(index, task);
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
