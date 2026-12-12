using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;

namespace AxisKit.Core.Agents.Diagnostics;

public sealed record PromptRevision(int Version, string Template);
public sealed record PromptPreview(string Text, ImmutableArray<string> Unresolved);

/// <summary>Literal, single-pass placeholder substitution. No expressions, scripts or file references.</summary>
public sealed partial class PromptWorkspace
{
    [GeneratedRegex(@"\{\{\s*([\p{L}_][\p{L}\p{N}_.-]{0,63})\s*\}\}", RegexOptions.CultureInvariant)]
    private static partial Regex Placeholder();
    public ImmutableList<PromptRevision> Versions { get; private set; } = [];
    public string Template { get; set; } = "";
    public Dictionary<string, string> Values { get; } = new(StringComparer.Ordinal);
    public IEnumerable<string> Variables => Placeholder().Matches(Template).Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal);
    public void Save()
    {
        if (Versions.Count > 0 && Versions[^1].Template == Template) return;
        Versions = Versions.Add(new(Versions.Count + 1, Template));
    }
    public void Restore(int version) => Template = Versions.Single(v => v.Version == version).Template;

    public PromptPreview Render()
    {
        var missing = new HashSet<string>(StringComparer.Ordinal);
        var text = new StringBuilder();
        var start = 0;
        foreach (Match match in Placeholder().Matches(Template))
        {
            var key = match.Groups[1].Value;
            text.Append(Template, start, match.Index - start);
            if (!Values.TryGetValue(key, out var value) || string.IsNullOrEmpty(value))
            {
                missing.Add(key);
                value = match.Value;
            }
            if (value.Length > 65536 - text.Length) throw new InvalidOperationException("Rendered prompt exceeds 65536 characters.");
            text.Append(value);
            start = match.Index + match.Length;
        }
        if (Template.Length - start > 65536 - text.Length) throw new InvalidOperationException("Prompt is too large.");
        text.Append(Template, start, Template.Length - start);
        return new(text.ToString(), missing.ToImmutableArray());
    }
}

/// <summary>Supply only display-safe context. Values flagged as private are discarded at construction.</summary>
public sealed class ContextNode
{
    public string Name { get; }
    public string Content { get; }
    public long Tokens { get; }
    public ImmutableArray<ContextNode> Children { get; }
    public ContextNode(string name, string content, long tokens = 0, bool hidden = false, params ContextNode[] children)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfNegative(tokens);
        Name = name;
        Content = hidden ? "已隐藏" : content;
        Children = hidden ? [] : children.ToImmutableArray();
        Tokens = checked(tokens + Children.Sum(c => c.Tokens));
    }

    public bool Matches(string term) => Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
        Content.Contains(term, StringComparison.OrdinalIgnoreCase) || Children.Any(c => c.Matches(term));
}
