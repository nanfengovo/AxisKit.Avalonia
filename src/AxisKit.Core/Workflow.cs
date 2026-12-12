namespace AxisKit.Core;

public enum Tone { Neutral, Info, Success, Warning, Error }

/// <summary>Hosts supply localized strings. Order and state belong to the producer.</summary>
public sealed record FlowStep(string Title, string State, Tone Tone, string Detail = "");

public sealed record TraceEntry(
    DateTimeOffset Time, string Source, string Summary, string Detail,
    Tone Tone = Tone.Info, string Correlation = "")
{
    public string Clock => Time.ToString("HH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture);
    public string Level => Tone switch
    {
        Tone.Success => "OK",
        Tone.Warning => "WARN",
        Tone.Error => "ERROR",
        Tone.Info => "INFO",
        _ => "TRACE"
    };

    public bool Matches(string query) =>
        new[] { Summary, Detail, Source, Correlation, Level, Clock }
            .Any(field => field.Contains(query, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Bounded newest-first snapshot store. No view or dispatcher dependency.</summary>
public sealed class TraceJournal
{
    private readonly Queue<TraceEntry> _entries = new();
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
            if (_entries.Count == Capacity)
                _entries.Dequeue();
            _entries.Enqueue(entry);
        }
    }

    public IReadOnlyList<TraceEntry> Snapshot(string? search = null, Tone? tone = null)
    {
        var query = search?.Trim();
        lock (_gate)
            return _entries.Reverse().Where(e => (tone is null || e.Tone == tone)
                && (string.IsNullOrEmpty(query) || e.Matches(query))).ToArray();
    }
}
