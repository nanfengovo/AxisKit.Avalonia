using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Agents;

namespace AxisKit.Avalonia.Agents;

/// <summary>Native step and tool inspector. Supply a session on the UI thread and handle its DecisionMade event.</summary>
public sealed partial class AgentActivityView : UserControl
{
    public static readonly StyledProperty<AgentSession?> SessionProperty =
        AvaloniaProperty.Register<AgentActivityView, AgentSession?>(nameof(Session));
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<AgentActivityView, string>(nameof(Title), "运行活动");

    public AgentSession? Session { get => GetValue(SessionProperty); set => SetValue(SessionProperty, value); }
    public string Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    private AgentSession? _mounted;
    private bool _attached;
    private readonly List<AgUiStep> _steps = [];

    public AgentActivityView()
    {
        InitializeComponent();
        Refresh();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SessionProperty || change.Property == TitleProperty)
            Refresh();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        Unsubscribe();
        base.OnDetachedFromVisualTree(e);
    }

    private void Unsubscribe()
    {
        if (_mounted != null)
            _mounted.Changed -= SessionChanged;
        _mounted = null;
        _steps.Clear();
        StepList.Children.Clear();
        ToolList.Children.Clear();
    }

    private void SessionChanged(object? sender, EventArgs args) => Refresh();

    private void Refresh()
    {
        if (!_attached) return;
        if (_mounted != Session)
        {
            Unsubscribe();
            _mounted = Session;
            if (_mounted != null)
                _mounted.Changed += SessionChanged;
        }

        TitleBlock.Text = Title;
        PhaseBlock.Text = _mounted?.Phase switch
        {
            AgentPhase.Running => "运行中",
            AgentPhase.AwaitingDecision => "待确认",
            AgentPhase.Responded => "等待服务响应",
            AgentPhase.Completed => "运行结束",
            AgentPhase.Failed => "运行失败",
            _ => "等待开始"
        };
        ErrorBlock.Text = _mounted?.Error;
        ErrorBlock.IsVisible = !string.IsNullOrEmpty(ErrorBlock.Text);
        StepList.IsVisible = _mounted?.Steps.Count > 0;
        ToolList.IsVisible = _mounted?.Tools.Count > 0;
        if (_mounted == null) return;

        // Reuse rows across argument chunks. Do not discard focus or the user's disclosure state.
        var row = 0;
        foreach (var step in _mounted.Steps)
        {
            if (row == _steps.Count)
            {
                _steps.Add(step);
                StepList.Children.Add(StepRow(step));
            }
            else if (step != _steps[row])
            {
                _steps[row] = step;
                StepList.Children[row] = StepRow(step);
            }
            row++;
        }

        for (var i = 0; i < _mounted.Tools.Count; i++)
        {
            if (i == ToolList.Children.Count)
                ToolList.Children.Add(new AgentToolCard());
            ((AgentToolCard)ToolList.Children[i]).Display(_mounted, _mounted.Tools[i]);
        }
    }

    private static Grid StepRow(AgUiStep step)
    {
        var row = new Grid { ColumnDefinitions = new("20,*,Auto"), ColumnSpacing = 10, Margin = new(0, 1) };
        var label = new TextBlock { Text = step.Name, TextWrapping = TextWrapping.Wrap };
        var status = new TextBlock { Classes = { "axis-muted" } };
        var icon = new LineIcon { Width = 15, Height = 15 };
        (status.Text, icon.NameKey) = step.Status switch
        {
            AgUiStatus.Completed => ("已完成", Glyph.Check),
            AgUiStatus.Failed => ("失败", Glyph.Close),
            _ => ("进行中", Glyph.Pulse)
        };
        Grid.SetColumn(label, 1);
        Grid.SetColumn(status, 2);
        row.Children.Add(icon);
        row.Children.Add(label);
        row.Children.Add(status);
        return row;
    }
}
