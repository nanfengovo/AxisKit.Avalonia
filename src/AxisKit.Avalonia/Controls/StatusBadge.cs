using Avalonia;
using Avalonia.Controls;
using AxisKit.Core;

namespace AxisKit.Avalonia.Controls;

public sealed class StatusBadge : ContentControl
{
    public static readonly StyledProperty<Tone> ToneProperty =
        AvaloniaProperty.Register<StatusBadge, Tone>(nameof(Tone));

    public Tone Tone
    {
        get => GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }
}

/// <summary>Bind ItemsSource to an ordered sequence of FlowStep. ItemTemplate is replaceable.</summary>
public sealed class FlowTimeline : ItemsControl;
