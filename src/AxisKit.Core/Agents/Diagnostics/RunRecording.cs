using System.Collections.Immutable;
using System.Text.Json;

namespace AxisKit.Core.Agents.Diagnostics;

/// <summary>Input includes cache hits. Current context occupancy is independent of cumulative billing.</summary>
public sealed record TokenReport
{
    public long Input { get; }
    public long Output { get; }
    public long Cached { get; }
    public long Occupied { get; }
    public long Window { get; }
    public long Total => Input + Output;
    public decimal? Cost { get; }
    public string Currency { get; }
    public TokenReport(long input, long output, long cached, long occupied, long window,
        TokenPrices? prices = null)
    {
        if (input < 0 || output < 0 || input > long.MaxValue - output || cached < 0 || cached > input ||
            occupied < 0 || window < 1) throw new ArgumentOutOfRangeException(nameof(input));
        (Input, Output, Cached, Occupied, Window) = (input, output, cached, occupied, window);
        Currency = prices?.Currency ?? "";
        if (prices == null) return;
        if (prices.Input < 0 || prices.Cached < 0 || prices.Output < 0 || string.IsNullOrWhiteSpace(Currency))
            throw new ArgumentException("Invalid token price.", nameof(prices));
        Cost = ((input - cached) * prices.Input + cached * prices.Cached + output * prices.Output) / 1_000_000m;
    }
}

public sealed record TokenPrices(decimal Input, decimal Cached, decimal Output, string Currency);
public sealed record RunFrame(TimeSpan Offset, string Kind, string Summary, string Payload, Tone Tone = Tone.Info);
public enum PlaybackMode { Live, Paused, Playing }

/// <summary>Bounded display-safe recording. Seeking never invokes a tool or sends an event to a transport.</summary>
public sealed class RunRecording
{
    public string RunId { get; }
    public string ThreadId { get; }
    public int Capacity { get; }
    public ImmutableList<RunFrame> Frames { get; private set; } = [];
    public PlaybackMode Mode { get; private set; }
    public int Index { get; private set; } = -1;
    public RunFrame? Current => Index < 0 ? null : Frames[Index];
    public TimeSpan Position { get; private set; }
    public event EventHandler? Changed;
    public RunRecording(string threadId, string runId, int capacity = 2048)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(threadId);
        ArgumentException.ThrowIfNullOrWhiteSpace(runId);
        if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity));
        ThreadId = threadId;
        RunId = runId;
        Capacity = capacity;
    }

    public void Record(RunFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (frame.Offset < TimeSpan.Zero || Frames.Count > 0 && frame.Offset < Frames[^1].Offset)
            throw new ArgumentOutOfRangeException(nameof(frame));
        if (string.IsNullOrWhiteSpace(frame.Kind) || frame.Summary is null || frame.Payload is null or { Length: > 65536 })
            throw new ArgumentException("Invalid display event.");
        if (Frames.Count >= Capacity)
        {
            Frames = Frames.RemoveAt(0);
            Index = Math.Max(0, Index - 1);
            if (Position < Frames[0].Offset) Position = Frames[0].Offset;
        }
        Frames = Frames.Add(frame);
        if (Mode == PlaybackMode.Live) Move(Frames.Count - 1, Mode);
        else Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Capture(TimeSpan offset, string displaySafeAgUiJson, string summary, Tone tone = Tone.Info)
    {
        using var document = AgentJson.Parse(displaySafeAgUiJson);
        var item = document.RootElement;
        if (item.TryGetProperty("runId", out var run) && run.AsText() != RunId ||
            item.TryGetProperty("threadId", out var thread) && thread.AsText() != ThreadId)
            throw new JsonException("Event does not belong to this recording.");
        Record(new(offset, item.Key("type"), summary, displaySafeAgUiJson, tone));
    }

    public void Seek(int index)
    {
        if ((uint)index >= Frames.Count) throw new ArgumentOutOfRangeException(nameof(index));
        Move(index, PlaybackMode.Paused);
    }
    public void Follow() => Move(Frames.Count - 1, PlaybackMode.Live);
    public void Pause()
    {
        if (Mode == PlaybackMode.Paused) return;
        Mode = PlaybackMode.Paused;
        Changed?.Invoke(this, EventArgs.Empty);
    }
    public void Play()
    {
        if (Frames.Count < 2) return;
        if (Index == Frames.Count - 1) Move(0, PlaybackMode.Playing);
        else { Mode = PlaybackMode.Playing; Changed?.Invoke(this, EventArgs.Empty); }
    }

    public void Advance(TimeSpan elapsed, double speed = 1)
    {
        if (elapsed < TimeSpan.Zero || !double.IsFinite(speed) || speed is < 0.1 or > 16)
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        if (Mode != PlaybackMode.Playing) return;
        var remaining = Frames[^1].Offset - Position;
        Position = elapsed.Ticks * speed >= remaining.Ticks ? Frames[^1].Offset :
            Position + TimeSpan.FromTicks((long)(elapsed.Ticks * speed));
        var previous = Index;
        while (Index + 1 < Frames.Count && Frames[Index + 1].Offset <= Position) Index++;
        if (Index == Frames.Count - 1) Mode = PlaybackMode.Paused;
        if (previous != Index) Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Move(int index, PlaybackMode mode)
    {
        Index = index;
        Position = Current?.Offset ?? TimeSpan.Zero;
        Mode = mode;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
