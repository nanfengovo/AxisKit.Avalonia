using System.Collections.Immutable;

namespace AxisKit.Core.Agents;

/// <summary>Resolved, immutable snapshot of the supported A2UI Basic Catalog components.</summary>
public abstract record A2UiNode(string Id)
{
    public sealed record Pending(string Id) : A2UiNode(Id);
    public sealed record Text(string Id, string Value, bool Caption) : A2UiNode(Id);
    public sealed record Column(string Id, ImmutableArray<A2UiNode> Children) : A2UiNode(Id);
    public sealed record Row(string Id, ImmutableArray<A2UiNode> Children) : A2UiNode(Id);
    public sealed record Button(string Id, string Action, Text? Label, bool Primary) : A2UiNode(Id);
    public sealed record Card(string Id, A2UiNode Child) : A2UiNode(Id);
    public sealed record Divider(string Id) : A2UiNode(Id);
}
