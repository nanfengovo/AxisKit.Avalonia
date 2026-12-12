using System.Collections.Immutable;
using System.Text.Json;

namespace AxisKit.Core.Agents.Hosting;

/// <summary>
/// Projects display metadata from a host-approved result page or Agent Card. This is not a
/// protocol validator. Hosts must verify origin, permissions and metadata before publishing entries.
/// </summary>
public static class AgentDiscovery
{
    public static ImmutableArray<AgentCapability> FromMcpResult(string source, AgentCapabilityKind kind, string resultJson)
    {
        var key = kind switch
        {
            AgentCapabilityKind.McpTool => "tools",
            AgentCapabilityKind.McpResource => "resources",
            AgentCapabilityKind.McpPrompt => "prompts",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        return ReadPage(source, kind, resultJson, key);
    }

    public static ImmutableArray<AgentCapability> FromAgentCard(string source, string cardJson) =>
        ReadPage(source, AgentCapabilityKind.A2ASkill, cardJson, "skills");

    private static ImmutableArray<AgentCapability> ReadPage(string source, AgentCapabilityKind kind, string json, string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        using var document = AgentJson.Parse(json);
        var entries = document.RootElement.Required(key);
        if (entries.ValueKind != JsonValueKind.Array || entries.GetArrayLength() > 256)
            throw new JsonException("Expected at most 256 capability entries per page.");
        var items = new List<AgentCapability>();
        foreach (var entry in entries.EnumerateArray())
        {
            var name = entry.Key("name");
            var id = kind switch
            {
                AgentCapabilityKind.McpResource => entry.Required("uri").AsText(2048, false),
                AgentCapabilityKind.A2ASkill => entry.Key("id"),
                _ => name
            };
            var title = kind != AgentCapabilityKind.A2ASkill && entry.TryGetProperty("title", out var label)
                ? label.AsText(256, false) : name;
            var description = entry.TryGetProperty("description", out var text) ? text.AsText() : "";
            items.Add(new(kind, source, id, title, description));
        }
        return new AgentCatalog(items).Items;
    }
}
