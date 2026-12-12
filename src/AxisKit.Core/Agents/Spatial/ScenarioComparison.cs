using AxisKit.Core.Scene;

namespace AxisKit.Core.Agents.Spatial;

/// <summary>The sampler receives an elapsed time in [zero, Duration]. It must be deterministic.</summary>
public sealed class ScenarioTrack
{
    private readonly Func<TimeSpan, SceneFrame> _sample;
    public string Name { get; }
    public TimeSpan Duration { get; }

    public ScenarioTrack(string name, TimeSpan duration, Func<TimeSpan, SceneFrame> sample)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (duration <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(duration));
        Name = name;
        Duration = duration;
        _sample = sample ?? throw new ArgumentNullException(nameof(sample));
    }

    public SceneFrame At(TimeSpan elapsed) => _sample(elapsed < TimeSpan.Zero ? TimeSpan.Zero
        : elapsed > Duration ? Duration : elapsed) ?? throw new InvalidOperationException("No scene snapshot.");
}

/// <summary>Both tracks share absolute elapsed time. The shorter track holds its final sample.</summary>
public sealed class ScenarioComparison
{
    public ScenarioTrack Baseline { get; }
    public ScenarioTrack Candidate { get; }
    public SceneFrame Left { get; private set; }
    public SceneFrame Right { get; private set; }
    public TimeSpan Duration => Baseline.Duration > Candidate.Duration ? Baseline.Duration : Candidate.Duration;
    public TimeSpan Difference => Candidate.Duration - Baseline.Duration;
    public TimeSpan Position { get; private set; }
    public bool IsPlaying { get; private set; }
    public double Speed { get; private set; } = 1;
    public event EventHandler? Changed;

    public ScenarioComparison(ScenarioTrack baseline, ScenarioTrack candidate)
    {
        Baseline = baseline ?? throw new ArgumentNullException(nameof(baseline));
        Candidate = candidate ?? throw new ArgumentNullException(nameof(candidate));
        Left = baseline.At(TimeSpan.Zero);
        Right = candidate.At(TimeSpan.Zero);
    }

    public void Seek(TimeSpan position)
    {
        var elapsed = position < TimeSpan.Zero ? TimeSpan.Zero : position > Duration ? Duration : position;
        var left = Baseline.At(elapsed);
        var right = Candidate.At(elapsed);
        (Position, Left, Right) = (elapsed, left, right);
        if (Position == Duration) IsPlaying = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Play()
    {
        if (IsPlaying) return;
        if (Position == Duration) Seek(TimeSpan.Zero);
        IsPlaying = true;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Pause()
    {
        if (!IsPlaying) return;
        IsPlaying = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetSpeed(double speed)
    {
        if (!double.IsFinite(speed) || speed <= 0 || speed > 32)
            throw new ArgumentOutOfRangeException(nameof(speed));
        Speed = speed;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Advance(TimeSpan interval)
    {
        if (interval < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(interval));
        if (!IsPlaying || interval == TimeSpan.Zero) return;
        var delta = interval.Ticks * Speed;
        Seek(delta >= (Duration - Position).Ticks ? Duration : Position + TimeSpan.FromTicks((long)delta));
    }
}
