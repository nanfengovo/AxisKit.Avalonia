using Avalonia;
using Avalonia.Controls;
using AxisKit.Core.Scene;

namespace AxisKit.Avalonia.Scene;

public sealed class SceneMentionEventArgs(SceneAnchor anchor) : EventArgs
{
    public SceneTarget Target => anchor.Target;
    public string Label => anchor.Label;
    public ScenePoint Position => anchor.Position;
    public string Status => anchor.Status;
}

/// <summary>Inline object card, also usable in a property panel without a viewport.</summary>
public sealed partial class SpatialAnchorPopover : UserControl
{
    public static readonly StyledProperty<SceneAnchor?> AnchorProperty =
        AvaloniaProperty.Register<SpatialAnchorPopover, SceneAnchor?>(nameof(Anchor));

    public SceneAnchor? Anchor { get => GetValue(AnchorProperty); set => SetValue(AnchorProperty, value); }
    public event EventHandler<SceneMentionEventArgs>? MentionRequested;
    public event EventHandler? DismissRequested;

    public SpatialAnchorPopover()
    {
        InitializeComponent();
        Dismiss.Click += (_, _) => DismissRequested?.Invoke(this, EventArgs.Empty);
        Mention.Click += (_, _) =>
        {
            if (Anchor is { } anchor)
                MentionRequested?.Invoke(this, new SceneMentionEventArgs(anchor));
        };
        Update();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AnchorProperty) Update();
    }

    private void Update()
    {
        var anchor = Anchor;
        LabelText.Text = anchor?.Label;
        ToolTip.SetTip(LabelText, anchor?.Label);
        StatusText.Text = anchor?.Status;
        Mention.IsEnabled = anchor != null;
        PositionText.Text = anchor?.Position is { } p
            ? $"X {p.X:0.##}    Y {p.Y:0.##}    Z {p.Z:0.##}" : null;
        ToolTip.SetTip(PositionText, PositionText.Text);
    }
}
