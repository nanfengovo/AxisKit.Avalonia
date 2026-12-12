using Avalonia;
using Avalonia.Data;
using AxisKit.Core.Scene;

namespace AxisKit.Avalonia.Scene;

public sealed class ScenePickEventArgs(SceneTarget? target) : EventArgs
{
    public SceneTarget? Target { get; } = target;
}

public sealed class SceneActivationEventArgs(SceneTarget target) : EventArgs
{
    public SceneTarget Target { get; } = target;
}

public sealed partial class SceneViewport
{
    public static readonly StyledProperty<SceneTarget?> SelectedTargetProperty =
        AvaloniaProperty.Register<SceneViewport, SceneTarget?>(nameof(SelectedTarget),
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<SceneTarget?> SuggestedTargetProperty =
        AvaloniaProperty.Register<SceneViewport, SceneTarget?>(nameof(SuggestedTarget));

    private SceneHitMap? _hits;
    private List<SceneTarget> _targets = [];
    private Point? _press;

    public SceneTarget? SelectedTarget
    {
        get => GetValue(SelectedTargetProperty);
        set => SetValue(SelectedTargetProperty, value);
    }

    public SceneTarget? SuggestedTarget
    {
        get => GetValue(SuggestedTargetProperty);
        set => SetValue(SuggestedTargetProperty, value);
    }

    /// <summary>Raised for a user pick, including null when clearing. Programmatic changes never raise it.</summary>
    public event EventHandler<ScenePickEventArgs>? TargetPicked;

    /// <summary>Raised only when the user presses Enter on a currently available target.</summary>
    public event EventHandler<SceneActivationEventArgs>? TargetActivated;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SceneProperty)
        {
            if (Scene is { } frame)
                (_min, _max) = SceneRenderer.WorldBounds(frame);
            UpdateTargets();
            UpdateCamera();
        }
        else if (change.Property == BoundsProperty)
            UpdateCamera();
    }

    private void UpdateTargets()
    {
        _hits = null;
        VisibleFrame = Scene?.WithLayers(_layers);
        _targets = VisibleFrame?.GetTargets().ToList() ?? [];
        if (SelectedTarget is { } previous && !_targets.Contains(previous))
            SetCurrentValue(SelectedTargetProperty, null);
    }

    private SceneTarget? Known(SceneTarget? target) =>
        target is not null && _targets.Contains(target) ? target : null;

    /// <summary>Look up a point in local DIPs on the last rendered frame without changing selection.</summary>
    public SceneTarget? PickAt(Point position)
    {
        if (!new Rect(Bounds.Size).Contains(position)) return null;
        foreach (var overlay in _overlays)
            if (overlay.Width > 0 && overlay.Contains(position)) return null;
        return Known(_hits?.Find(position));
    }

    private void Pick(SceneTarget? target)
    {
        SetCurrentValue(SelectedTargetProperty, target);
        TargetPicked?.Invoke(this, new ScenePickEventArgs(target));
    }

    private void Cycle(int direction)
    {
        if (_targets.Count == 0)
            return;
        var index = _targets.IndexOf(SelectedTarget!);
        if (index < 0 && direction < 0)
            index = 0;
        Pick(_targets[(index + direction + _targets.Count) % _targets.Count]);
    }

    private void Activate()
    {
        if (Known(SelectedTarget) is { } target)
            TargetActivated?.Invoke(this, new SceneActivationEventArgs(target));
    }
}
