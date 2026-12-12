using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace AxisKit.Avalonia.Forms;

/// <summary>Decimal input with native stepping, culture-aware formatting and a non-editable unit.</summary>
public sealed class NumberInput : NumericUpDown
{
    public static readonly StyledProperty<string?> UnitProperty =
        AvaloniaProperty.Register<NumberInput, string?>(nameof(Unit));

    public string? Unit { get => GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    protected override Type StyleKeyOverride => typeof(NumericUpDown);

    public NumberInput()
    {
        Classes.Add("axis-number");
        ClipValueToMinMax = true;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == UnitProperty)
            InnerRightContent = string.IsNullOrWhiteSpace(Unit) ? null : new TextBlock
            {
                Text = Unit,
                Classes = { "axis-muted" },
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
    }
}
