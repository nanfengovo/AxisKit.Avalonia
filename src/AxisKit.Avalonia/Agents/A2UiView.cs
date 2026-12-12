using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AxisKit.Core.Agents;

namespace AxisKit.Avalonia.Agents;

public sealed class A2UiActionEventArgs(string surfaceId, string sourceComponentId, string name) : EventArgs
{
    public string SurfaceId { get; } = surfaceId;
    public string SourceComponentId { get; } = sourceComponentId;
    public string Name { get; } = name;
}

/// <summary>
/// Native renderer for the AxisKit A2UI subset. When mounted, update the surface on the UI thread.
/// The host owns all action authorization and transport.
/// </summary>
public sealed class A2UiView : Decorator
{
    public static readonly StyledProperty<A2UiSurface?> SurfaceProperty =
        AvaloniaProperty.Register<A2UiView, A2UiSurface?>(nameof(Surface));

    private readonly Dictionary<(string Id, string Action), Button> _buttons = [];
    private A2UiSurface? _subscribed;
    private bool _attached;

    public A2UiSurface? Surface
    {
        get => GetValue(SurfaceProperty);
        set => SetValue(SurfaceProperty, value);
    }

    public event EventHandler<A2UiActionEventArgs>? ActionRequested;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SurfaceProperty)
        {
            _buttons.Clear();
            Subscribe(_attached ? Surface : null);
            Refresh();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        Subscribe(Surface);
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        Subscribe(null);
        base.OnDetachedFromVisualTree(e);
    }

    private void Subscribe(A2UiSurface? surface)
    {
        if (_subscribed != null)
            _subscribed.Changed -= SurfaceChanged;
        _subscribed = surface;
        if (surface != null)
            surface.Changed += SurfaceChanged;
    }

    private void SurfaceChanged(object? sender, EventArgs args) => Refresh();

    private void Refresh()
    {
        var focused = _buttons.FirstOrDefault(entry => entry.Value.IsFocused);
        _buttons.Clear();
        Child = Surface?.Root is { } root ? Build(root) : null;
        if (focused.Value != null && _buttons.TryGetValue(focused.Key, out var replacement))
            replacement.Focus();
    }

    private Control Build(A2UiNode node) => node switch
    {
        A2UiNode.Column column => Stack(column),
        A2UiNode.Row row => Row(row),
        A2UiNode.Text text => Label(text.Value, text.Caption),
        A2UiNode.Card card => new Border { Classes = { "axis-panel" }, Child = Build(card.Child) },
        A2UiNode.Divider => new Separator(),
        A2UiNode.Button button => ActionButton(button),
        A2UiNode.Pending => Label("…", true),
        _ => throw new InvalidOperationException("Missing native renderer.")
    };

    private static TextBlock Label(string text, bool caption)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        if (caption)
            block.Classes.Add("axis-muted");
        return block;
    }

    private StackPanel Stack(A2UiNode.Column column)
    {
        var stack = new StackPanel { Spacing = 8 };
        foreach (var node in column.Children)
            stack.Children.Add(Build(node));
        return stack;
    }

    private Grid Row(A2UiNode.Row row)
    {
        var grid = new Grid { ColumnSpacing = 8 };
        foreach (var node in row.Children)
        {
            var child = Build(node);
            Grid.SetColumn(child, grid.ColumnDefinitions.Count);
            grid.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            grid.Children.Add(child);
        }
        return grid;
    }

    private Button ActionButton(A2UiNode.Button node)
    {
        var label = node.Label?.Value;
        var ready = !string.IsNullOrWhiteSpace(label);
        var button = new Button
        {
            Content = Label(ready ? label! : "…", false),
            HorizontalAlignment = HorizontalAlignment.Left,
            IsEnabled = ready
        };
        AutomationProperties.SetName(button, ready ? label! : "…");
        if (node.Primary)
            button.Classes.Add("axis-primary");

        var key = (node.Id, node.Action);
        _buttons.Add(key, button);
        button.Click += (_, _) =>
        {
            // A stale button can still have queued input after a surface update or deletion.
            if (ready && _subscribed?.SurfaceId is { } id && _buttons.GetValueOrDefault(key) == button)
                ActionRequested?.Invoke(this, new(id, node.Id, node.Action));
        };
        return button;
    }
}
