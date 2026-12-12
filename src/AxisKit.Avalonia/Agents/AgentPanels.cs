using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AxisKit.Avalonia.Controls;
using AxisKit.Core;
using AxisKit.Core.Agents;

namespace AxisKit.Avalonia.Agents;

internal static class AgentLayout
{
    internal static TextBlock Label(string value, bool muted = false, bool strong = false)
    {
        var block = new TextBlock
        {
            Text = value, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center,
            FontSize = muted ? 12 : 13, FontWeight = strong ? FontWeight.SemiBold : FontWeight.Normal
        };
        block.Bind(TextBlock.ForegroundProperty, block.GetResourceObservable(muted ? "AxisMuted" : "AxisText"));
        return block;
    }

    internal static Grid Row(string columns, params Control[] items)
    {
        var grid = new Grid { ColumnDefinitions = new(columns), ColumnSpacing = 9 };
        for (var i = 0; i < items.Length; i++)
        {
            Grid.SetColumn(items[i], i);
            grid.Children.Add(items[i]);
        }
        return grid;
    }

    internal static ActionButton Action(string content, ButtonKind kind = ButtonKind.Default, Glyph icon = Glyph.None)
        => new() { Content = content, Size = ControlSize.Small, Kind = kind, Icon = icon };

    internal static Border Panel(Control content) => new()
    {
        Classes = { "axis-panel" }, Padding = new Thickness(13, 11), Child = content
    };
}

public sealed class SpatialPrompts : WrapPanel
{
    public static readonly StyledProperty<IReadOnlyList<SpatialPrompt>> ItemsProperty =
        AvaloniaProperty.Register<SpatialPrompts, IReadOnlyList<SpatialPrompt>>(nameof(Items), Array.Empty<SpatialPrompt>());
    public IReadOnlyList<SpatialPrompt> Items { get => GetValue(ItemsProperty); set => SetValue(ItemsProperty, value); }
    public event EventHandler<SpatialPrompt>? Invoked;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ItemsProperty) return;
        Children.Clear();
        foreach (var item in Items)
        {
            var action = AgentLayout.Action(item.Label, ButtonKind.Default, Glyph.Spark);
            action.Margin = new Thickness(0, 2, 6, 2);
            ToolTip.SetTip(action, item.Text);
            action.Click += (_, _) => { if (action.Parent == this) Invoked?.Invoke(this, item); };
            Children.Add(action);
        }
    }
}

/// <summary>Renders only host-approved, public progress summaries and elapsed times.</summary>
public sealed class ThoughtChain : Decorator
{
    public static readonly StyledProperty<IReadOnlyList<PublicStep>> StepsProperty =
        AvaloniaProperty.Register<ThoughtChain, IReadOnlyList<PublicStep>>(nameof(Steps), Array.Empty<PublicStep>());
    public static readonly StyledProperty<bool> IsExpandedProperty =
        AvaloniaProperty.Register<ThoughtChain, bool>(nameof(IsExpanded), true);
    public IReadOnlyList<PublicStep> Steps { get => GetValue(StepsProperty); set => SetValue(StepsProperty, value); }
    public bool IsExpanded { get => GetValue(IsExpandedProperty); set => SetValue(IsExpandedProperty, value); }
    private readonly RevealPanel _reveal = new();
    private readonly StackPanel _steps = new() { Spacing = 9 };
    private readonly ActionButton _toggle = AgentLayout.Action("", ButtonKind.Text, Glyph.List);

    public ThoughtChain()
    {
        _toggle.Click += (_, _) => SetCurrentValue(IsExpandedProperty, !IsExpanded);
        _steps.Margin = new Thickness(0, 7, 0, 0);
        _reveal.Child = _steps;
        Child = AgentLayout.Panel(new StackPanel { Children = { _toggle, _reveal } });
        Refresh();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == StepsProperty)
        {
            var previous = change.GetOldValue<IReadOnlyList<PublicStep>>();
            bool running = previous.Any(step => step.Status == AgUiStatus.Running);
            if (running && Steps.Count > 0 && Steps.All(step => step.Status == AgUiStatus.Completed))
                SetCurrentValue(IsExpandedProperty, false);
            else if (!running && Steps.Any(step => step.Status == AgUiStatus.Running) ||
                Steps.Any(step => step.Status == AgUiStatus.Failed))
                SetCurrentValue(IsExpandedProperty, true);
        }
        if (change.Property == StepsProperty || change.Property == IsExpandedProperty) Refresh();
    }

    private void Refresh()
    {
        double seconds = Steps.Sum(s => s.Elapsed?.TotalSeconds ?? 0);
        var duration = seconds > 0 ? $"   ·   合计 {seconds:0.##} s" : "";
        _toggle.Content = $"执行进度  {Steps.Count(s => s.Status == AgUiStatus.Completed)} / {Steps.Count}{duration}   ·   {(IsExpanded ? "收起" : "展开")}";
        _reveal.IsExpanded = IsExpanded;
        _steps.Children.Clear();
        foreach (var step in Steps)
        {
            var (glyph, state) = step.Status switch
            {
                AgUiStatus.Completed => (Glyph.Check, "已完成"),
                AgUiStatus.Failed => (Glyph.Close, "失败"),
                AgUiStatus.Running => (Glyph.Pulse, "执行中"),
                _ => (Glyph.Clock, "待处理")
            };
            Control icon = step.Status == AgUiStatus.Running
                ? new Controls.Spinner { VerticalAlignment = VerticalAlignment.Center }
                : new LineIcon { NameKey = glyph, Width = 15, Height = 15 };
            var elapsed = step.Elapsed is { } span ? $" · {span.TotalSeconds:0.##} s" : "";
            _steps.Children.Add(AgentLayout.Row("16,*,Auto", icon,
                AgentLayout.Label(step.Summary), AgentLayout.Label(state + elapsed, true)));
        }
    }
}

public sealed class ParamDiff : Decorator
{
    public static readonly StyledProperty<IReadOnlyList<ParameterChange>> ChangesProperty =
        AvaloniaProperty.Register<ParamDiff, IReadOnlyList<ParameterChange>>(nameof(Changes), Array.Empty<ParameterChange>());
    public IReadOnlyList<ParameterChange> Changes { get => GetValue(ChangesProperty); set => SetValue(ChangesProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ChangesProperty) return;
        var area = new StackPanel { Spacing = 3 };
        var header = AgentLayout.Row("1.2*,*,*", AgentLayout.Label("字段", true),
            AgentLayout.Label("修改前", true), AgentLayout.Label("修改后", true));
        header.Margin = new Thickness(8, 2);
        area.Children.Add(header);
        foreach (var field in Changes)
        {
            var changed = field.Before != field.After;
            var row = new Border
            {
                CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 5),
                Child = AgentLayout.Row("1.2*,*,*", AgentLayout.Label(field.Name),
                    AgentLayout.Label(field.Before ?? "—", true), AgentLayout.Label(field.After ?? "—", strong: changed))
            };
            if (changed) row.Bind(Border.BackgroundProperty, row.GetResourceObservable("AxisSubtle"));
            area.Children.Add(row);
        }
        Child = area;
    }
}

public sealed class SharedStateView : Decorator
{
    public static readonly StyledProperty<SharedStateSnapshot?> SnapshotProperty =
        AvaloniaProperty.Register<SharedStateView, SharedStateSnapshot?>(nameof(Snapshot));
    public SharedStateSnapshot? Snapshot { get => GetValue(SnapshotProperty); set => SetValue(SnapshotProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != SnapshotProperty) return;
        if (Snapshot == null) { Child = null; return; }
        var changed = Snapshot.Rows.Count(r => r.Before != r.After);
        var label = AgentLayout.Row("*,Auto", AgentLayout.Label("共享状态", strong: true),
            AgentLayout.Label($"{Snapshot.Values.Count} 项  ·  {changed} 项变更", true));
        Child = AgentLayout.Panel(new StackPanel
        {
            Spacing = 9, Children = { label, new ParamDiff { Changes = Snapshot.Rows } }
        });
    }
}
