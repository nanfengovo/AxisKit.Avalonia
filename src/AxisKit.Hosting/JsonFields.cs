using System.Text.Json;

namespace AxisKit.Hosting;

internal static class JsonFields
{
    internal static void RequireUnique(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var field in element.EnumerateObject())
            {
                if (!keys.Add(field.Name)) throw new InvalidDataException("Duplicate key in JSON response.");
                RequireUnique(field.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var child in element.EnumerateArray()) RequireUnique(child);
    }
}
