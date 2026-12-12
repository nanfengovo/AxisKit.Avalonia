using System.Collections.Immutable;

namespace AxisKit.Core.Agents.Hosting;

public enum AgentCapabilityKind { Skill, McpTool, McpResource, McpPrompt, A2ASkill }

/// <summary>
/// A host-curated discovery entry. Source is a stable local provider ID, never a URI to open.
/// The tuple (Kind, Source, Id) identifies a capability. No field grants execution permission.
/// </summary>
public sealed record AgentCapability(AgentCapabilityKind Kind, string Source, string Id, string Title, string Description);

/// <summary>Ordered, immutable snapshot shared by search, the composer and the host bridge.</summary>
public sealed class AgentCatalog
{
    private readonly Dictionary<(AgentCapabilityKind Kind, string Source, string Id), AgentCapability> _entries = [];
    public ImmutableArray<AgentCapability> Items { get; }

    public AgentCatalog(IEnumerable<AgentCapability> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var entries = ImmutableArray.CreateBuilder<AgentCapability>();
        foreach (var item in items)
        {
            ArgumentNullException.ThrowIfNull(item);
            if (!Enum.IsDefined(item.Kind) || string.IsNullOrWhiteSpace(item.Source) ||
                string.IsNullOrWhiteSpace(item.Id) || string.IsNullOrWhiteSpace(item.Title) ||
                item.Source.Length > 256 || item.Id.Length > 2048 || item.Title.Length > 256 ||
                item.Description is null or { Length: > 2048 })
                throw new ArgumentException("Invalid capability metadata.", nameof(items));
            if (!_entries.TryAdd((item.Kind, item.Source, item.Id), item))
                throw new ArgumentException("Duplicate capability identity.", nameof(items));
            entries.Add(item);
        }
        Items = entries.ToImmutable();
    }

    public AgentCapability? Find(AgentCapabilityKind kind, string source, string id) =>
        _entries.GetValueOrDefault((kind, source, id));
}
