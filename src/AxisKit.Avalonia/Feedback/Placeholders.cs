using Avalonia;
using Avalonia.Controls;

namespace AxisKit.Avalonia.Feedback;

/// <summary>The optional content slot can hold a retry button or other local action.</summary>
public abstract class Placeholder : ContentControl
{
    public static readonly StyledProperty<string> DescriptionProperty =
        AvaloniaProperty.Register<Placeholder, string>(nameof(Description), "");

    public string Description { get => GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
}

public sealed class Empty : Placeholder;

public sealed class Loading : Placeholder
{
    public static readonly StyledProperty<bool> IsIndeterminateProperty =
        AvaloniaProperty.Register<Loading, bool>(nameof(IsIndeterminate), true);
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<Loading, double>(nameof(Value), validate: value => value is >= 0 and <= 100);

    public bool IsIndeterminate
    {
        get => GetValue(IsIndeterminateProperty);
        set => SetValue(IsIndeterminateProperty, value);
    }

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
}
