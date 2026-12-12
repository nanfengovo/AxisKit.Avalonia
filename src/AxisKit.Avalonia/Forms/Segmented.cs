using Avalonia.Controls;
using Avalonia.Input;

namespace AxisKit.Avalonia.Forms;

/// <summary>One row of equal-width choices. Supports ItemsSource, ItemTemplate and standard list selection.</summary>
public sealed class Segmented : ListBox
{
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
