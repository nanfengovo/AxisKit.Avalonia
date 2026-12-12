using System.Text;
using System.Text.Json;

namespace AxisKit.Core.Agents;

internal static class AgentJson
{
    public static JsonDocument Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (json.Length > 65536)
            throw new JsonException("Agent message exceeds 64 Ki UTF-16 code units.");

        try
        {
            return ParseValidated(json);
        }
        catch (Exception ex) when (ex is InvalidOperationException or EncoderFallbackException
            or ArgumentException { InnerException: EncoderFallbackException })
        {
            throw new JsonException("Invalid Unicode sequence.", ex);
        }
    }

    private static JsonDocument ParseValidated(string json)
    {
        var options = new JsonDocumentOptions { MaxDepth = 16 };
#if NET10_0_OR_GREATER
        options.AllowDuplicateProperties = false;
#endif
        var document = JsonDocument.Parse(json, options);
        try
        {
#if NET10_0_OR_GREATER
            // Parsing already validates raw UTF-16. Only escaped surrogates can be deferred.
            if (!json.Contains("\\u", StringComparison.Ordinal))
                return document;
#endif
            ValidateStrings(document.RootElement);
            return document;
        }
        catch
        {
            document.Dispose();
            throw;
        }
    }

    // JsonDocument defers decoding escaped text until access. Decode every key and value
    // before the session can accept arguments or notify a renderer. Depth is capped at 16.
    private static void ValidateStrings(JsonElement item)
    {
        if (item.ValueKind == JsonValueKind.String)
        {
            _ = item.GetString();
        }
        else if (item.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in item.EnumerateArray())
                ValidateStrings(child);
        }
        else if (item.ValueKind == JsonValueKind.Object)
        {
#if !NET10_0_OR_GREATER
            var seen = new HashSet<string>(StringComparer.Ordinal);
#endif
            foreach (var property in item.EnumerateObject())
            {
#if NET10_0_OR_GREATER
                _ = property.Name;
#else
                if (!seen.Add(property.Name))
                    throw new JsonException("Duplicate property in agent message.");
#endif
                ValidateStrings(property.Value);
            }
        }
    }

#if !NET10_0_OR_GREATER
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

        var value = item.GetString()!;
        if ((!allowBlank && string.IsNullOrWhiteSpace(value)) || value.Length > maxLength)
            throw new JsonException("Invalid agent string length.");
        return value;
    }
}
