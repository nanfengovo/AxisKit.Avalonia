using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Controls;
using AxisKit.Core;
using AxisKit.Core.Agents.Collaboration;
using static AxisKit.Avalonia.Agents.AgentLayout;

namespace AxisKit.Avalonia.Agents;

public sealed class DelegationTimeline : UserControl
{
    public static readonly StyledProperty<DelegationLog?> LogProperty =
        AvaloniaProperty.Register<DelegationTimeline, DelegationLog?>(nameof(Log));
    public static readonly StyledProperty<DelegatedTask?> SelectedTaskProperty =
        AvaloniaProperty.Register<DelegationTimeline, DelegatedTask?>(nameof(SelectedTask), defaultBindingMode: BindingMode.TwoWay);
    public DelegationLog? Log { get => GetValue(LogProperty); set => SetValue(LogProperty, value); }
    public DelegatedTask? SelectedTask { get => GetValue(SelectedTaskProperty); set => SetValue(SelectedTaskProperty, value); }
    public event EventHandler<DelegatedTask>? CancelRequested;
    public event EventHandler<DelegatedTask>? InputRequested;
    private readonly ListBox _list = new() { Classes = { "axis-menu" }, MaxHeight = 252 };
    private readonly TextBlock _detail = Label("", true);
    private readonly ActionButton _cancel = Action("请求取消");
    private readonly ActionButton _input = Action("补充信息", ButtonKind.Primary);
    private bool _busy;

    public DelegationTimeline()
    {
        Content = new StackPanel { Spacing = 10, Children = { _list, Row("*,Auto,Auto", _detail, _input, _cancel) } };
        _list.ItemTemplate = new FuncDataTemplate<DelegatedTask>((t, _) => t == null ? null : TaskRow(t));
        _list.SelectionChanged += (_, _) =>
        {
            if (!_busy) SetCurrentValue(SelectedTaskProperty, _list.SelectedItem as DelegatedTask);
        };
        _cancel.Click += (_, _) => { if (SelectedTask is { IsTerminal: false } task) CancelRequested?.Invoke(this, task); };
        _input.Click += (_, _) => { if (SelectedTask is { State: DelegationState.InputRequired } task) InputRequested?.Invoke(this, task); };
        AttachedToVisualTree += (_, _) => { if (Log != null) Log.Changed += Changed; Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (Log != null) Log.Changed -= Changed; };
        Refresh();
    }

    private Control TaskRow(DelegatedTask task)
    {
        var (state, tone) = task.State switch
        {
            DelegationState.Completed => ("已完成", Tone.Success),
            DelegationState.Queued => ("排队中", Tone.Neutral),
            DelegationState.Working => ("进行中", Tone.Info),
            DelegationState.InputRequired => ("待补充", Tone.Warning),
            DelegationState.Cancelled => ("已取消", Tone.Neutral),
            DelegationState.Rejected => ("已拒绝", Tone.Error),
            _ => ("失败", Tone.Error)
        };
        return new Border { Classes = { "item" }, Padding = new Thickness(10 + 16 * (Log?.Depth(task.Id) ?? 0), 8, 10, 8),
            CornerRadius = new CornerRadius(6), Child = Row("Auto,*,Auto,Auto",
                new LineIcon { NameKey = task.ParentId == null ? Glyph.Route : Glyph.ArrowRight },
                new StackPanel { Spacing = 3, Children = { Label(task.Title, strong: true), Label($"{task.AgentId}  ·  {task.Id}", true) } },
                Label($"{task.Elapsed.TotalSeconds:0.0} s", true), new StatusBadge { Content = state, Tone = tone }) };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LogProperty)
        {
            if (change.OldValue is DelegationLog old) old.Changed -= Changed;
            if (this.IsAttachedToVisualTree() && Log != null) Log.Changed += Changed;
            SetCurrentValue(SelectedTaskProperty, null);
            Refresh();
        }
        if (change.Property == SelectedTaskProperty && !_busy) Refresh();
    }

    private void Changed(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        _busy = true;
        try
        {
            var task = Log?.Items.FirstOrDefault(t => t.Id == SelectedTask?.Id);
            _list.ItemsSource = Log?.Items;
            _list.SelectedItem = task;
            SetCurrentValue(SelectedTaskProperty, task);
            _cancel.IsVisible = task is { IsTerminal: false };
            _input.IsVisible = task?.State == DelegationState.InputRequired;
            _detail.Text = task?.Detail ?? "选择一项任务查看详情";
        }
        finally { _busy = false; }
    }
}
