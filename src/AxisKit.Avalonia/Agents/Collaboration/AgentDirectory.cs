using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Forms;
using AxisKit.Core;
using AxisKit.Core.Agents.Collaboration;
using AxisKit.Core.Agents.Hosting;
using static AxisKit.Avalonia.Agents.AgentLayout;

namespace AxisKit.Avalonia.Agents;

public sealed class AgentSelector : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<AgentProfile>> AgentsProperty =
        AvaloniaProperty.Register<AgentSelector, IReadOnlyList<AgentProfile>>(nameof(Agents), Array.Empty<AgentProfile>());
    public static readonly StyledProperty<AgentProfile?> SelectedAgentProperty =
        AvaloniaProperty.Register<AgentSelector, AgentProfile?>(nameof(SelectedAgent), defaultBindingMode: BindingMode.TwoWay);
    public IReadOnlyList<AgentProfile> Agents { get => GetValue(AgentsProperty); set => SetValue(AgentsProperty, value); }
    public AgentProfile? SelectedAgent { get => GetValue(SelectedAgentProperty); set => SetValue(SelectedAgentProperty, value); }
    public string? Query { get => _query.Text; set => _query.Text = value; }
    public bool AvailableOnly { get => _available.IsChecked == true; set => _available.IsChecked = value; }

    private readonly Input _query = new() { Placeholder = "名称或技能", Prefix = new LineIcon { NameKey = Glyph.Search } };
    private readonly CheckBox _available = new() { Content = "可用" };
    private readonly ListBox _list = new() { Classes = { "axis-menu" }, MaxHeight = 240 };
    private readonly TextBlock _empty = Label("没有匹配的助手", true);
    private bool _refreshing;
    public AgentSelector()
    {
        AutomationProperties.SetName(_query, "搜索助手或技能");
        AutomationProperties.SetName(_list, "协作助手");
        Content = new StackPanel { Spacing = 8, Children = { Row("*,Auto", _query, _available), _list, _empty } };
        _list.ItemTemplate = new FuncDataTemplate<AgentProfile>((p, _) => p == null ? null : new Border
        {
            Classes = { "item" }, Padding = new Thickness(10, 8), CornerRadius = new CornerRadius(7),
            Child = Row("Auto,*,Auto", Portrait(p), new StackPanel { Spacing = 3,
                Children = { Label(p.Name, strong: true), Label(p.Id, true) } }, State(p))
        });
        _list.SelectionChanged += (_, _) =>
        {
            if (!_refreshing) SetCurrentValue(SelectedAgentProperty, _list.SelectedItem as AgentProfile);
        };
        _query.TextChanged += (_, _) => Refresh();
        _available.IsCheckedChanged += (_, _) => Refresh();
        Refresh();
    }

    internal static Avatar Portrait(AgentProfile p) => new() { Diameter = 34,
        Content = new LineIcon { NameKey = p.Skills.Length > 1 ? Glyph.Layers : Glyph.Spark, Width = 16, Height = 16 } };
    internal static StatusBadge State(AgentProfile p) => p.Availability switch
    {
        AgentAvailability.Available => new() { Tone = Tone.Success, Content = "可用" },
        AgentAvailability.Busy => new() { Tone = Tone.Warning, Content = "忙碌" },
        _ => new() { Tone = Tone.Neutral, Content = "离线" }
    };

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (!_refreshing && (change.Property == AgentsProperty || change.Property == SelectedAgentProperty)) Refresh();
    }

    private void Refresh()
    {
        var items = Agents.Where(p => p.Matches(Query, AvailableOnly)).ToArray();
        _refreshing = true;
        try
        {
            if (_list.ItemsSource is not AgentProfile[] old || !old.SequenceEqual(items)) _list.ItemsSource = items;
            _empty.IsVisible = items.Length == 0;
            var selected = items.FirstOrDefault(p => p.Id == SelectedAgent?.Id);
            _list.SelectedItem = selected;
            SetCurrentValue(SelectedAgentProperty, selected);
        }
        finally { _refreshing = false; }
    }
}

/// <summary>Only requests a delegation. The host revalidates the selected profile and skill.</summary>
public sealed class AgentCard : UserControl
{
    public static readonly StyledProperty<AgentProfile?> ProfileProperty =
        AvaloniaProperty.Register<AgentCard, AgentProfile?>(nameof(Profile));
    public AgentProfile? Profile { get => GetValue(ProfileProperty); set => SetValue(ProfileProperty, value); }
    public event EventHandler<AgentCapability>? DelegationRequested;
    public AgentCard() => Refresh();

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ProfileProperty) Refresh();
    }

    private void Refresh()
    {
        if (Profile is not { } p) { Content = Label("选择助手查看能力", true); return; }
        var items = new StackPanel { Spacing = 12 };
        items.Children.Add(Row("Auto,*,Auto", AgentSelector.Portrait(p), new StackPanel { Spacing = 3,
            Children = { Label(p.Name, strong: true), Label($"{p.Id}  ·  v{p.Version}", true) } }, AgentSelector.State(p)));
        items.Children.Add(Label(p.Description));
        foreach (var skill in p.Skills)
        {
            var send = Action("委派", ButtonKind.Default, Glyph.Send);
            send.IsEnabled = p.Availability == AgentAvailability.Available &&
                skill.Kind == AgentCapabilityKind.A2ASkill && p.Id == skill.Source;
            send.Click += (_, _) =>
            {
                if (Profile == p && send.IsEnabled) DelegationRequested?.Invoke(this, skill);
            };
            AutomationProperties.SetName(send, $"委派 {skill.Title}");
            items.Children.Add(Row("*,Auto", new StackPanel { Spacing = 3,
                Children = { Label(skill.Title, strong: true), Label(skill.Description, true) } }, send));
        }
        if (p.Skills.Length == 0) items.Children.Add(Label("未公开技能", true));
        Content = Panel(items);
    }
}
