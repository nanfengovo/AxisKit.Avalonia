using System.Text.Json;

namespace AxisKit.Core.Agents;

internal static class AgentJson
{
    public static JsonDocument Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (json.Length > 65536)
            throw new JsonException("Agent message exceeds 64 Ki UTF-16 code units.");

#if NET10_0_OR_GREATER
        return JsonDocument.Parse(json, new JsonDocumentOptions
        {
            MaxDepth = 16,
            AllowDuplicateProperties = false
        });
#else
        var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
        try
        {
            RejectDuplicates(document.RootElement);
            return document;
        }
        catch
        {
            document.Dispose();
            throw;
        }
#endif
    }

#if !NET10_0_OR_GREATER
    // System.Text.Json in .NET 8 accepts duplicate keys. Check nested objects too,
    // including objects inside arrays. The parser limits recursion to 16 levels.
    private static void RejectDuplicates(JsonElement item)
    {
        if (item.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in item.EnumerateArray())
                RejectDuplicates(child);
        }
        else if (item.ValueKind == JsonValueKind.Object)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in item.EnumerateObject())
            {
                if (!seen.Add(property.Name))
                    throw new JsonException("Duplicate property in agent message.");
                RejectDuplicates(property.Value);
            }
        }
    }

    public static int GetPropertyCount(this JsonElement item) => item.EnumerateObject().Count();
#endif

    public static JsonElement Required(this JsonElement item, string key)
    {
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty(key, out var field))
            throw new JsonException($"Missing property '{key}'.");
        return field;
    }

    public static void Only(this JsonElement item, params string[] names)
    {
        if (item.ValueKind != JsonValueKind.Object)
            throw new JsonException("Expected a JSON object.");
        foreach (var field in item.EnumerateObject())
            if (!names.Contains(field.Name))
                throw new JsonException("Unsupported message field.");
    }

    public static string Key(this JsonElement item, string key) => item.Required(key).AsText(256, false);

    public static string AsText(this JsonElement item, int maxLength = 2048, bool allowBlank = true)
    {
        if (item.ValueKind != JsonValueKind.String)
            throw new JsonException("Expected a string.");

        string value;
        try
        {
            value = item.GetString()!;
        }
        catch (InvalidOperationException ex)
        {
            throw new JsonException("Invalid Unicode sequence.", ex);
        }

        if ((!allowBlank && string.IsNullOrWhiteSpace(value)) || value.Length > maxLength)
            throw new JsonException("Invalid agent string length.");
        return value;
    }
}
