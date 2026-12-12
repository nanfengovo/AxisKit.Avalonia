using Avalonia;
using Avalonia.Controls;
using AxisKit.Core;

namespace AxisKit.Avalonia.Controls;

/// <summary>ListBox keyboard behavior with an optional external navigation state.</summary>
public sealed class NavMenu : ListBox
{
    public static readonly StyledProperty<NavigationState?> ModelProperty =
        AvaloniaProperty.Register<NavMenu, NavigationState?>(nameof(Model));

    protected override Type StyleKeyOverride => typeof(ListBox);
    private bool _refreshing;
    private bool _attached;
    private IReadOnlyList<NavRow>? _rows;

    public NavigationState? Model
    {
        get => GetValue(ModelProperty);
        set => SetValue(ModelProperty, value);
    }

    public NavMenu()
    {
        Classes.Add("axis-menu");
        SelectionChanged += (_, _) =>
        {
            if (!_refreshing && SelectedItem is NavRow row)
                Model?.Select(row.Item.Key);
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ModelProperty) return;
        if (change.OldValue is NavigationState previous) previous.Changed -= Refresh;
        if (_attached && Model != null) Model.Changed += Refresh;
        Refresh(this, EventArgs.Empty);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        if (Model != null) Model.Changed += Refresh;
        Refresh(this, EventArgs.Empty);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        if (Model != null) Model.Changed -= Refresh;
        base.OnDetachedFromVisualTree(e);
    }

    private void Refresh(object? sender, EventArgs args)
    {
        _refreshing = true;
        try
        {
            if (_rows != Model?.Visible)
                ItemsSource = _rows = Model?.Visible;
            SelectedItem = _rows?.FirstOrDefault(row => row.Item.Key == Model?.SelectedKey);
            if (_attached && SelectedIndex >= 0) ScrollIntoView(SelectedIndex);
        }
        finally { _refreshing = false; }
    }
}
