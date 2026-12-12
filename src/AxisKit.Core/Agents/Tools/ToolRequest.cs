using System.Text.Json;

namespace AxisKit.Core.Agents.Tools;

/// <summary>Source, name, schema and risk are all supplied by the trusted host.</summary>
public sealed record ToolDefinition(string Source, string Name, string InputSchema, ToolRisk Risk);

/// <summary>Immutable, validated preview. An argument change must produce a fresh request.</summary>
public sealed class ToolRequest
{
    public string CallId { get; } = Guid.NewGuid().ToString("N");
    public ToolDefinition Tool { get; }
    public string ArgumentsJson { get; }

    public ToolRequest(ToolDefinition tool, string argumentsJson)
    {
        ArgumentNullException.ThrowIfNull(tool);
        ArgumentException.ThrowIfNullOrWhiteSpace(tool.Source);
        ArgumentException.ThrowIfNullOrWhiteSpace(tool.Name);
        if (!Enum.IsDefined(tool.Risk)) throw new ArgumentOutOfRangeException(nameof(tool));
        ArgumentNullException.ThrowIfNull(argumentsJson);
        ArgumentNullException.ThrowIfNull(tool.InputSchema);
        using var schema = AgentJson.Parse(tool.InputSchema);
        using var arguments = AgentJson.Parse(argumentsJson);
        if (schema.RootElement.Key("type") != "object") throw new JsonException("需要对象形式的输入定义");
        Check(schema.RootElement, arguments.RootElement, "$");
        Tool = tool;
        ArgumentsJson = argumentsJson;
    }

    // Deliberately small, strict JSON Schema profile. Reject unsupported constraints even on omitted fields.
    private static void Check(JsonElement schema, JsonElement value, string path)
    {
        var type = schema.Key("type");
        if (type is not ("string" or "integer" or "boolean" or "number" or "array" or "object" or "null"))
            throw new JsonException("不支持的字段类型");
        var present = value.ValueKind != JsonValueKind.Undefined;
        if (present && !Matches(type, value)) throw new JsonException($"{path} 需要 {type}");
        foreach (var keyword in schema.EnumerateObject())
        {
            var rule = keyword.Value;
            switch (keyword.Name)
            {
                case "type" or "description" or "title" or "default" or "examples" or "$schema": break;
                case "properties" when type == "object" && rule.ValueKind == JsonValueKind.Object:
                    foreach (var field in rule.EnumerateObject())
                    {
                        var child = present && value.TryGetProperty(field.Name, out var v) ? v : default;
                        Check(field.Value, child, $"{path}.{field.Name}");
                    }
                    break;
                case "required" when type == "object" && rule.ValueKind == JsonValueKind.Array:
                    foreach (var key in rule.EnumerateArray())
                    {
                        var field = key.AsText(256, false);
                        if (present && !value.TryGetProperty(field, out _)) throw new JsonException($"{path}.{field} 为必填字段");
                    }
                    break;
                case "additionalProperties" when type == "object" && rule.ValueKind is JsonValueKind.True or JsonValueKind.False:
                    if (present && !rule.GetBoolean())
                    {
                        var hasFields = schema.TryGetProperty("properties", out var fields) && fields.ValueKind == JsonValueKind.Object;
                        foreach (var field in value.EnumerateObject())
                            if (!hasFields || !fields.TryGetProperty(field.Name, out _)) throw new JsonException($"{path}.{field.Name} 未定义");
                    }
                    break;
                case "items" when type == "array":
                    if (!present || value.GetArrayLength() == 0) Check(rule, default, path + "[]");
                    else
                    {
                        var i = 0;
                        foreach (var element in value.EnumerateArray()) Check(rule, element, $"{path}[{i++}]");
                    }
                    break;
                case "minLength" or "maxLength" when type == "string":
                case "minItems" or "maxItems" when type == "array":
                    if (rule.ValueKind != JsonValueKind.Number || !rule.TryGetInt32(out var limit) || limit < 0)
                        throw new JsonException("无效的长度限制");
                    if (!present) break;
                    var length = type == "string" ? value.GetString()!.EnumerateRunes().Count() : value.GetArrayLength();
                    if (keyword.Name.StartsWith("min", StringComparison.Ordinal) ? length < limit : length > limit)
                        throw new JsonException($"{path} 长度不符合 {keyword.Name} {limit}");
                    break;
                case "minimum" or "maximum" when type is "integer" or "number":
                    if (rule.ValueKind != JsonValueKind.Number || !rule.TryGetDecimal(out var threshold))
                        throw new JsonException("无效的数值范围");
                    if (present && (!value.TryGetDecimal(out var number) ||
                        (keyword.Name == "minimum" ? number < threshold : number > threshold)))
                        throw new JsonException($"{path} 不符合 {keyword.Name} {threshold}");
                    break;
                case "enum" when rule.ValueKind == JsonValueKind.Array && rule.GetArrayLength() > 0:
                    if (present && !rule.EnumerateArray().Any(candidate => EqualScalar(value, candidate)))
                        throw new JsonException($"{path} 不在选项内");
                    break;
                default: throw new JsonException($"不支持的约束或格式 {keyword.Name}");
            }
        }
    }

    private static bool EqualScalar(JsonElement value, JsonElement candidate) => value.ValueKind == candidate.ValueKind &&
        value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() == candidate.GetString(),
            JsonValueKind.Number => value.TryGetDecimal(out var a) && candidate.TryGetDecimal(out var b) && a == b,
            JsonValueKind.False or JsonValueKind.True or JsonValueKind.Null => true,
            _ => false
        };

    private static bool Matches(string type, JsonElement value) => type switch
    {
        "string" => value.ValueKind == JsonValueKind.String,
        "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
        "array" => value.ValueKind == JsonValueKind.Array,
        "object" => value.ValueKind == JsonValueKind.Object,
        "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
        "number" => value.ValueKind == JsonValueKind.Number && double.IsFinite(value.GetDouble()),
        _ => value.ValueKind == JsonValueKind.Null
    };
}

public enum PermissionScope { Denied, Once, Session }

/// <summary>Local UI consent only. Session grants are keyed by the exact read-only tool and argument snapshot.</summary>
public sealed class PermissionPolicy
{
    private readonly HashSet<(ToolDefinition, string)> _reads = [];
    public int Count => _reads.Count;

    public bool Allows(ToolRequest request) =>
        request.Tool.Risk == ToolRisk.ReadOnly && _reads.Contains((request.Tool, request.ArgumentsJson));

    public bool Decide(ToolRequest request, PermissionScope scope, bool acknowledged = false)
    {
        if (scope == PermissionScope.Once) return request.Tool.Risk != ToolRisk.High || acknowledged;
        if (scope != PermissionScope.Session || request.Tool.Risk != ToolRisk.ReadOnly) return false;
        _reads.Add((request.Tool, request.ArgumentsJson));
        return true;
    }

    public void RevokeAll() => _reads.Clear();
}
