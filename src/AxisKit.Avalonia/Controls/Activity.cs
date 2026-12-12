using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace AxisKit.Avalonia.Controls;

/// <summary>A fixed-size vector activity indicator. Does not report a completion percentage.</summary>
public sealed class Spinner : TemplatedControl
{
    public Spinner() => IsHitTestVisible = false;
}

/// <summary>Place one or more placeholders in the eventual content layout while data is pending.</summary>
public sealed class Skeleton : Border
{
    public Skeleton() => IsHitTestVisible = false;
}

/// <summary>Animates the natural height of a finite content block and clips it during transitions.</summary>
public sealed class RevealPanel : Decorator
{
    public static readonly StyledProperty<bool> IsExpandedProperty =
        AvaloniaProperty.Register<RevealPanel, bool>(nameof(IsExpanded), true);
    private static readonly StyledProperty<double> FractionProperty =
        AvaloniaProperty.Register<RevealPanel, double>("Fraction", 1d);

    public bool IsExpanded { get => GetValue(IsExpandedProperty); set => SetValue(IsExpandedProperty, value); }

    static RevealPanel() => AffectsMeasure<RevealPanel>(FractionProperty);

    public RevealPanel()
    {
        VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Top;
        ClipToBounds = true;
        Transitions = [new global::Avalonia.Animation.DoubleTransition
        {
            Property = FractionProperty, Duration = TimeSpan.FromMilliseconds(180),
            Easing = new global::Avalonia.Animation.Easings.CubicEaseOut()
        }];
    }

    protected override bool IsEnabledCore => base.IsEnabledCore && IsExpanded;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != IsExpandedProperty) return;
        UpdateIsEffectivelyEnabled();
        SetValue(FractionProperty, IsExpanded ? 1d : 0d);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var desired = base.MeasureOverride(availableSize);
        return new Size(desired.Width, desired.Height * GetValue(FractionProperty));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Child == null) return finalSize;
        var contentSize = new Size(finalSize.Width, Math.Max(finalSize.Height, Child.DesiredSize.Height));
        Child.Arrange(new Rect(contentSize));
        return new Size(finalSize.Width, Math.Min(finalSize.Height, contentSize.Height * GetValue(FractionProperty)));
    }
}
