using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Controls;
using Avalonia.Input;

namespace AxisKit.Avalonia.Forms;

/// <summary>One row of equal-width choices. Supports ItemsSource, ItemTemplate and standard list selection.</summary>
public sealed class Segmented : ListBox
{
    private Border? _indicator;
    private readonly TranslateTransform _slide = new();

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _indicator = e.NameScope.Find<Border>("PART_Indicator");
        if (_indicator != null) _indicator.RenderTransform = _slide;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = base.ArrangeOverride(finalSize);
        PositionIndicator();
        return size;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SelectedIndexProperty) PositionIndicator();
    }

    private void PositionIndicator()
    {
        if (_indicator == null) return;
        var item = (uint)SelectedIndex >= (uint)ItemCount ? null : ContainerFromIndex(SelectedIndex);
        var visible = item is { Bounds.Width: > 0 };
        if (_indicator.IsVisible != visible) _indicator.IsVisible = visible;
        if (!visible) return;
        // Initial positioning and viewport resizes must not animate from stale bounds.
        var resized = !double.IsFinite(_indicator.Width) || Math.Abs(_indicator.Width - item!.Bounds.Width) > 1;
        _indicator.Width = item!.Bounds.Width;
        if (resized)
        {
            _slide.Transitions = null;
            _slide.X = item.Bounds.X;
            _slide.Transitions = new Transitions
            {
                new DoubleTransition
                {
                    Property = TranslateTransform.XProperty,
                    Duration = TimeSpan.FromMilliseconds(160), Easing = new CubicEaseOut()
                }
            };
        }
        else _slide.X = item.Bounds.X;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Handled || ItemCount == 0 || e.KeyModifiers != KeyModifiers.None ||
            e.Key is not (Key.Left or Key.Right or Key.Home or Key.End))
        {
            base.OnKeyDown(e);
            return;
        }

        var start = SelectedIndex < 0 ? 0 : SelectedIndex;
        var index = e.Key switch
        {
            Key.Home => 0,
            Key.End => ItemCount - 1,
            Key.Left => (start + ItemCount - 1) % ItemCount,
            _ => SelectedIndex < 0 ? 0 : (start + 1) % ItemCount
        };
        SetCurrentValue(SelectedIndexProperty, index);
        ContainerFromIndex(index)?.Focus(NavigationMethod.Directional);
        e.Handled = true;
    }
}
