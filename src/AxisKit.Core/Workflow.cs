using System.Collections.Immutable;
using System.Globalization;

namespace AxisKit.Core;

public enum Tone { Neutral, Info, Success, Warning, Error }

/// <summary>Hosts supply localized strings. Order and state belong to the producer.</summary>
public sealed record FlowStep(string Title, string State, Tone Tone, string Detail = "");

public sealed record TraceEntry(
    DateTimeOffset Time, string Source, string Summary, string Detail,
    Tone Tone = Tone.Info, string Correlation = "")
{
    private const string ClockFormat = "HH:mm:ss.fff";
    public string Clock => Time.ToString(ClockFormat, CultureInfo.InvariantCulture);
    public string Level => Tone switch
    {
        Tone.Success => "OK",
        Tone.Warning => "WARN",
        Tone.Error => "ERROR",
        Tone.Info => "INFO",
        _ => "TRACE"
    };

    public bool Matches(string query)
    {
        ArgumentNullException.ThrowIfNull(query);
        const StringComparison comparison = StringComparison.OrdinalIgnoreCase;
        if (query.Length == 0 || Summary.Contains(query, comparison) || Detail.Contains(query, comparison) ||
            Source.Contains(query, comparison) || Correlation.Contains(query, comparison) ||
            Level.Contains(query, comparison))
            return true;

        // Only a clock-shaped substring can match the remaining field. Avoid allocating
        // its display string for every scanned entry, even when the query includes a time.
        if (query.Length > ClockFormat.Length || (!char.IsAsciiDigit(query[0]) && query[0] is not (':' or '.')))
            return false;
        Span<char> clock = stackalloc char[ClockFormat.Length];
        return Time.TryFormat(clock, out var written, ClockFormat, CultureInfo.InvariantCulture)
            && ((ReadOnlySpan<char>)clock[..written]).Contains(query.AsSpan(), comparison);
    }
}

/// <summary>Bounded newest-first snapshot store. No view or dispatcher dependency.</summary>
public sealed class TraceJournal
{
    private ImmutableList<TraceEntry> _entries = ImmutableList<TraceEntry>.Empty;
    private readonly object _gate = new();
    public int Capacity { get; }

    public TraceJournal(int capacity = 500)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        Capacity = capacity;
    }

    public void Add(TraceEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        lock (_gate)
        {
            var retained = _entries.Count == Capacity ? _entries.RemoveAt(Capacity - 1) : _entries;
            _entries = retained.Insert(0, entry);
        }
    }

    public IReadOnlyList<TraceEntry> Snapshot(string? search = null, Tone? tone = null)
    {
        ImmutableList<TraceEntry> snapshot;
        lock (_gate)
            snapshot = _entries;

        var query = search?.Trim();
        if (tone is null && string.IsNullOrEmpty(query))
            return snapshot;

        // The immutable snapshot stays valid while writers publish a newer root.
        var matches = new List<TraceEntry>();
        foreach (var entry in snapshot)
        {
            if (tone is not null && entry.Tone != tone)
                continue;
            if (string.IsNullOrEmpty(query) || entry.Matches(query))
                matches.Add(entry);
        }
        return matches.AsReadOnly();
    }
}
