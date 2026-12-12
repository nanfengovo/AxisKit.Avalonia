namespace AxisKit.Core.Feedback;

public sealed record Message(long Id, string Text, Tone Tone);

/// <summary>
/// A bounded, single-owner timeline. Time is monotonic. The renderer controls when
/// to advance it, so the queue works without an event loop or a wall-clock timer.
/// </summary>
public sealed class MessageQueue
{
    private sealed class Entry(Message message, TimeSpan remaining, long start)
    {
        public Message Message { get; } = message;
        public TimeSpan Remaining { get; set; } = remaining;
        public long? Start { get; set; } = start;

        public TimeSpan Left(TimeProvider clock, long now) =>
            Start is long timestamp ? Remaining - clock.GetElapsedTime(timestamp, now) : Remaining;
    }

    private readonly List<Entry> _items = [];
    private readonly TimeProvider _clock;
    private long _sequence;

    public MessageQueue(int capacity = 3, TimeProvider? clock = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        Capacity = capacity;
        _clock = clock ?? TimeProvider.System;
    }

    public int Capacity { get; }
    public IReadOnlyList<Message> Items => _items.Select(item => item.Message).ToArray();

    public Message Add(string text, Tone tone = Tone.Info, TimeSpan? duration = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var lifetime = duration ?? TimeSpan.FromSeconds(4);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lifetime, TimeSpan.Zero);

        Expire();
        if (_items.Count >= Capacity) _items.RemoveAt(0);
        var message = new Message(++_sequence, text, tone);
        _items.Add(new Entry(message, lifetime, _clock.GetTimestamp()));
        return message;
    }

    public bool Dismiss(long id) => _items.RemoveAll(item => item.Message.Id == id) != 0;

    public void Pause(long id)
    {
        var item = _items.Find(entry => entry.Message.Id == id);
        if (item?.Start == null) return;
        item.Remaining = item.Left(_clock, _clock.GetTimestamp());
        item.Start = null;
    }

    public void Resume(long id)
    {
        var item = _items.Find(entry => entry.Message.Id == id);
        if (item is not null) item.Start ??= _clock.GetTimestamp();
    }

    /// <summary>Removes expired messages and returns the next wake-up delay. Null means idle.</summary>
    public TimeSpan? Expire()
    {
        var now = _clock.GetTimestamp();
        _items.RemoveAll(item => item.Left(_clock, now) <= TimeSpan.Zero);
        return _items.Where(item => item.Start is not null)
            .Select(item => (TimeSpan?)item.Left(_clock, now)).Min();
    }

    public void Clear() => _items.Clear();
}
