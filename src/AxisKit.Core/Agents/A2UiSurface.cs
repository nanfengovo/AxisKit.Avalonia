using System.Text.Json;

namespace AxisKit.Core.Agents;

/// <summary>
/// Projects a bounded A2UI 1.0 surface into a UI-independent tree. Use one instance per
/// surface. Validation completes before the snapshot changes. Events run on the caller's thread.
/// </summary>
public sealed class A2UiSurface
{
    public const string BasicCatalog = "https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json";
    public const string LocalCatalog = "urn:axiskit:catalog:review:1";
    private readonly bool _local;

    public A2UiSurface() { }
    private A2UiSurface(bool local) => _local = local;

    /// <summary>Opt into four local decision-support cards on a separate surface.</summary>
    public static A2UiSurface CreateLocal() => new(true);
    public string CatalogId => _local ? LocalCatalog : BasicCatalog;

    private Dictionary<string, A2UiComponent> _components = new(StringComparer.Ordinal);
    private Dictionary<string, string> _data = new(StringComparer.Ordinal);
    private bool _deleted;

    public string? SurfaceId { get; private set; }
    public A2UiNode? Root { get; private set; }
    public event EventHandler? Changed;

    /// <summary>Applies one envelope. Throws <see cref="JsonException"/> on invalid or unsupported input.</summary>
    public void Apply(string json)
    {
        using var document = AgentJson.Parse(json);
        var message = document.RootElement;
        if (message.Key("version") != "1.0" || message.GetPropertyCount() != 2)
            throw new JsonException("Expected one A2UI 1.0 operation.");

        var operation = message.EnumerateObject().First(field => field.Name != "version");
        var item = operation.Value;
        var id = item.Key("surfaceId");
        var create = operation.Name == "createSurface";
        if (_deleted || (create ? SurfaceId is not null : SurfaceId != id))
            throw new JsonException("Unexpected surface identity or lifecycle.");

        var components = _components;
        var data = _data;
        switch (operation.Name)
        {
            case "createSurface":
                item.Only("surfaceId", "catalogId", "dataModel", "components");
                if (item.Key("catalogId") != CatalogId)
                    throw new JsonException("Unsupported component catalog.");
                if (item.TryGetProperty("dataModel", out var model))
                    data = ReadData(model);
                if (item.TryGetProperty("components", out var initial))
                    components = Merge(initial);
                break;

            case "updateComponents":
                item.Only("surfaceId", "components");
                components = Merge(item.Required("components"));
                break;

            case "updateDataModel":
                item.Only("surfaceId", "path", "value");
                var path = item.TryGetProperty("path", out var pointer) ? pointer.AsText() : "/";
                data = UpdateData(path, item.Required("value"));
                break;

            case "deleteSurface":
                item.Only("surfaceId");
                _deleted = true;
                components = new(StringComparer.Ordinal);
                data = new(StringComparer.Ordinal);
                break;

            default:
                throw new JsonException("Unsupported A2UI operation.");
        }

        var root = _deleted ? null : Resolve("root", components, data);
        (_components, _data, Root, SurfaceId) = (components, data, root, _deleted ? null : id);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private Dictionary<string, A2UiComponent> Merge(JsonElement items)
    {
        if (items.ValueKind != JsonValueKind.Array || items.GetArrayLength() > 128)
            throw new JsonException("Expected a list of up to 128 components.");

        var next = new Dictionary<string, A2UiComponent>(_components, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items.EnumerateArray())
        {
            var component = A2UiCatalog.Parse(item, _local);
            if (!seen.Add(component.Id))
                throw new JsonException("Duplicate component ID in update.");
            next[component.Id] = component;
            if (next.Count > 128)
                throw new JsonException("Component limit exceeded.");
        }

        A2UiCatalog.Validate(next);
        return next;
    }

    private static Dictionary<string, string> ReadData(JsonElement model)
    {
        if (model.ValueKind != JsonValueKind.Object || model.GetPropertyCount() > 128)
            throw new JsonException("Expected an object with up to 128 string values.");

        return model.EnumerateObject().ToDictionary(
            field => A2UiCatalog.Identifier(field.Name), field => field.Value.AsText(), StringComparer.Ordinal);
    }

    private Dictionary<string, string> UpdateData(string path, JsonElement value)
    {
        var remove = value.ValueKind == JsonValueKind.Null;
        if (path == "/")
            return remove ? new(StringComparer.Ordinal) : ReadData(value);

        var next = new Dictionary<string, string>(_data, StringComparer.Ordinal);
        var key = A2UiCatalog.BindingKey(path);
        if (remove)
            next.Remove(key);
        else
            next[key] = value.AsText();
        if (next.Count > 128)
            throw new JsonException("Data model key limit exceeded.");
        return next;
    }

    private static A2UiNode Resolve(string id,
        Dictionary<string, A2UiComponent> components, Dictionary<string, string> data)
    {
        if (!components.TryGetValue(id, out var item))
            return new A2UiNode.Pending(id);
        if (item.Extension != null) return item.Extension;

        A2UiNode Child(string key) => Resolve(key, components, data);

        return item.Kind switch
        {
            "Text" when item.Binding != null && !data.ContainsKey(item.Binding) => new A2UiNode.Pending(id),
            "Text" => new A2UiNode.Text(id, item.Literal ?? data[item.Binding!], item.Variant == "caption"),
            "Row" => new A2UiNode.Row(id, [.. item.Children.Select(Child)]),
            "Column" => new A2UiNode.Column(id, [.. item.Children.Select(Child)]),
            "Card" => new A2UiNode.Card(id, Child(item.Children[0])),
            "Button" => new A2UiNode.Button(id, item.Action!, Child(item.Children[0]) as A2UiNode.Text,
                item.Variant == "primary"),
            "Divider" => new A2UiNode.Divider(id),
            _ => throw new InvalidOperationException("Missing node projection.")
        };
    }
}
