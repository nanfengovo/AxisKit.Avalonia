using System.Text.Json;

namespace AxisKit.Core.Agents;

/// <summary>Closed local catalog. Action names come from the renderer, never from remote prose.</summary>
public abstract record ReviewNode(string Id, string Title, string Target, string Action) : A2UiNode(Id)
{
    public sealed record Metric(string Id, string Title, string Target, string Before, string After)
        : ReviewNode(Id, Title, Target, "inspectMetric");
    public sealed record Patch(string Id, string Title, string Target, string Before, string After)
        : ReviewNode(Id, Title, Target, "reviewPatch");
    public sealed record Citation(string Id, string Title, string Target, string Excerpt)
        : ReviewNode(Id, Title, Target, "inspectTrace");
    public sealed record Entity(string Id, string Title, string Target, string Summary)
        : ReviewNode(Id, Title, Target, "focusEntity");

    internal static ReviewNode Parse(string id, string kind, JsonElement item)
    {
        string Text(string key, int limit = 96) => item.Required(key).AsText(limit, false);
        var title = Text("title");
        var target = Text("target", 128);
        switch (kind)
        {
            case "MetricDiffCard":
            case "ParameterPatchCard":
                item.Only("id", "component", "title", "target", "before", "after");
                return kind == "MetricDiffCard"
                    ? new Metric(id, title, target, Text("before"), Text("after"))
                    : new Patch(id, title, target, Text("before"), Text("after"));
            case "CitationCard":
                item.Only("id", "component", "title", "target", "excerpt");
                return new Citation(id, title, target, Text("excerpt", 512));
            case "EntityActionCard":
                item.Only("id", "component", "title", "target", "summary");
                return new Entity(id, title, target, Text("summary", 512));
            default:
                throw new JsonException("Unsupported local review component.");
        }
    }
}
