using System.Collections.Immutable;
using System.Text.Json;

namespace AxisKit.Core.Agents;

internal sealed record A2UiComponent(
    string Id, string Kind, ImmutableArray<string> Children,
    string? Literal = null, string? Binding = null, string? Variant = null, string? Action = null,
    ReviewNode? Extension = null);

internal static class A2UiCatalog
{
    public static string Identifier(string value)
    {
        if (value.Length is < 1 or > 64 || !char.IsAsciiLetter(value[0]) ||
            value.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
            throw new JsonException("Expected a short ASCII identifier beginning with a letter.");
        return value;
    }

    public static string BindingKey(string path)
    {
        if (!path.StartsWith('/'))
            throw new JsonException("Expected a top-level absolute binding.");
        return Identifier(path[1..]);
    }

    public static A2UiComponent Parse(JsonElement item, bool local)
    {
        var id = Identifier(item.Key("id"));
        var kind = item.Key("component");
        switch (kind)
        {
            case "Column":
            case "Row":
                item.Only("id", "component", "children");
                var children = item.Required("children");
                if (children.ValueKind != JsonValueKind.Array || children.GetArrayLength() > 128)
                    throw new JsonException("Expected up to 128 child IDs.");
                return new(id, kind, [.. children.EnumerateArray().Select(child => Identifier(child.AsText()))]);

            case "Text":
                item.Only("id", "component", "text", "variant");
                var text = item.Required("text");
                var variant = Variant(item, "body", "caption");
                if (text.ValueKind == JsonValueKind.String)
                    return new(id, kind, [], Literal: text.AsText(), Variant: variant);
                text.Only("@path");
                return new(id, kind, [], Binding: BindingKey(text.Key("@path")), Variant: variant);

            case "Button":
                item.Only("id", "component", "child", "action", "variant");
                var action = item.Required("action");
                action.Only("event");
                var intent = action.Required("event");
                intent.Only("name");
                return new(id, kind, [Identifier(item.Key("child"))],
                    Variant: Variant(item, "default", "primary"), Action: Identifier(intent.Key("name")));

            case "Card":
                item.Only("id", "component", "child");
                return new(id, kind, [Identifier(item.Key("child"))]);

            case "Divider":
                item.Only("id", "component", "axis");
                if (item.TryGetProperty("axis", out var axis) && axis.AsText() != "horizontal")
                    throw new JsonException("Only horizontal dividers are supported.");
                return new(id, kind, []);

            default:
                if (local) return new(id, kind, [], Extension: ReviewNode.Parse(id, kind, item));
                throw new JsonException("Component is outside the supported Basic Catalog subset.");
        }
    }

    private static string Variant(JsonElement item, string fallback, string alternative)
    {
        if (!item.TryGetProperty("variant", out var variant))
            return fallback;
        var name = variant.AsText();
        if (name != fallback && name != alternative)
            throw new JsonException("Unsupported component variant.");
        return name;
    }

    // Check detached components too, so a later change to root cannot activate a latent cycle.
    public static void Validate(Dictionary<string, A2UiComponent> components)
    {
        var parents = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var component in components.Values)
        {
            foreach (var child in component.Children)
            {
                if (child == "root" || !parents.TryAdd(child, component.Id) || parents.Count >= 128)
                    throw new JsonException("Expected a tree of up to 128 components including root.");
                if (component.Kind == "Button" && components.TryGetValue(child, out var label) && label.Kind != "Text")
                    throw new JsonException("A button must have a text label.");
            }
        }

        foreach (var child in parents.Keys)
        {
            var depth = 1;
            var current = child;
            while (parents.TryGetValue(current, out current))
                if (++depth > 16)
                    throw new JsonException("Cyclic component graph or depth greater than 16.");
        }
    }
}
