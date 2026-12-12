namespace AxisKit.Core.Forms;

/// <summary>A rule returns a localized validation error or null for a valid value.</summary>
public delegate string? FieldRule<in T>(T value);

public static class FieldRules
{
    public static FieldRule<object?> Required(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return value => value is null || value is string text && string.IsNullOrWhiteSpace(text)
            ? message : null;
    }

    public static FieldRule<string?> MaxLength(int limit, string message)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(limit);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return text => text?.Length > limit ? message : null;
    }

    public static FieldRule<decimal?> Range(decimal min, decimal max, string message)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(min, max);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        return value => value < min || value > max ? message : null;
    }

    public static FieldRule<T> Combine<T>(params FieldRule<T>[] rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var validators = rules.ToArray();
        return value =>
        {
            foreach (var validate in validators)
                if (validate(value) is { Length: > 0 } error)
                    return error;
            return null;
        };
    }
}
