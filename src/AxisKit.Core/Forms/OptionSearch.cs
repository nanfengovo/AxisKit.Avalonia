using System.Collections.Immutable;

namespace AxisKit.Core.Forms;

/// <summary>Local search over a stable string snapshot. Highlighting is independent of selection.</summary>
public sealed class OptionSearch
{
    private ImmutableArray<string> _options = [];
    public ImmutableArray<string> Matches { get; private set; } = [];
    public int HighlightedIndex { get; private set; } = -1;
    public string? Highlighted => HighlightedIndex >= 0 ? Matches[HighlightedIndex] : null;

    public void SetOptions(IEnumerable<string>? options)
    {
        _options = options == null ? [] : [.. options
            .Where(text => !string.IsNullOrWhiteSpace(text)).Distinct(StringComparer.Ordinal)];
        Filter("");
    }

    public bool Contains(string value) => _options.Contains(value, StringComparer.Ordinal);

    public void Filter(string? query, string? preferred = null)
    {
        var term = query?.Trim();
        Matches = string.IsNullOrEmpty(term) ? _options
            : [.. _options.Where(text => text.Contains(term, StringComparison.OrdinalIgnoreCase))];
        var index = preferred == null ? -1 : Matches.IndexOf(preferred);
        HighlightedIndex = Matches.Length == 0 ? -1 : Math.Max(0, index);
    }

    public void Move(int delta)
    {
        if (Matches.Length > 0)
            HighlightedIndex = ((HighlightedIndex + delta % Matches.Length) + Matches.Length) % Matches.Length;
    }
}
