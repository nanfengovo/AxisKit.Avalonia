using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Forms;
using AxisKit.Core.Agents.Hosting;

namespace AxisKit.Avalonia.Agents;

/// <summary>Filters a host-provided snapshot. Selecting a capability never invokes it.</summary>
public sealed class AgentCapabilityPicker : UserControl
{
    public static readonly StyledProperty<AgentCatalog?> CatalogProperty =
        AvaloniaProperty.Register<AgentCapabilityPicker, AgentCatalog?>(nameof(Catalog));
    public static readonly StyledProperty<AgentCapability?> SelectionProperty =
        AvaloniaProperty.Register<AgentCapabilityPicker, AgentCapability?>(nameof(Selection), defaultBindingMode: BindingMode.TwoWay);

    public AgentCatalog? Catalog { get => GetValue(CatalogProperty); set => SetValue(CatalogProperty, value); }
    public AgentCapability? Selection { get => GetValue(SelectionProperty); set => SetValue(SelectionProperty, value); }

    private readonly Input _search = new() { Placeholder = "搜索能力或来源", Prefix = new LineIcon { NameKey = Glyph.Search } };
    private readonly ListBox _items = new() { Classes = { "axis-menu" }, Margin = new Thickness(0, 8) };
    private readonly TextBlock _empty = AgentLayout.Label("没有匹配的能力", true);
    private readonly TextBlock _description = AgentLayout.Label("", true);
    private bool _refreshing;

    public AgentCapabilityPicker()
    {
        AutomationProperties.SetName(_search, "搜索能力或来源");
        AutomationProperties.SetName(_items, "可选能力");
        _items.ItemTemplate = new FuncDataTemplate<AgentCapability>((item, _) => item == null ? null : Row(item));
        _items.SelectionChanged += (_, _) =>
        {
            if (!_refreshing && _items.SelectedItem is AgentCapability entry)
                SetCurrentValue(SelectionProperty, entry);
        };
        _search.TextChanged += (_, _) => Refresh();
        var clear = AgentLayout.Action("清除", ButtonKind.Text);
        clear.Click += (_, _) => SetCurrentValue(SelectionProperty, null);
        var heading = AgentLayout.Row("*,Auto", AgentLayout.Label("可用能力", strong: true), clear);
        var root = new Grid { RowDefinitions = new("Auto,Auto,*,Auto"), RowSpacing = 5 };
        Grid.SetRow(_search, 1);
        Grid.SetRow(_items, 2);
        Grid.SetRow(_empty, 2);
        Grid.SetRow(_description, 3);
        root.Children.AddRange([heading, _search, _items, _empty, _description]);
        Content = root;
        Refresh();
    }

    internal static string Category(AgentCapabilityKind kind) => kind switch
    {
        AgentCapabilityKind.Skill => "Skill",
        AgentCapabilityKind.McpResource => "MCP 资源",
        AgentCapabilityKind.McpTool => "MCP 工具",
        AgentCapabilityKind.McpPrompt => "MCP 提示",
        AgentCapabilityKind.A2ASkill => "A2A",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static Border Row(AgentCapability item)
    {
        var glyph = item.Kind switch
        {
            AgentCapabilityKind.Skill => Glyph.Spark, AgentCapabilityKind.McpTool => Glyph.Settings,
            AgentCapabilityKind.McpResource => Glyph.Layers, AgentCapabilityKind.McpPrompt => Glyph.Edit,
            _ => Glyph.Route
        };
        var title = AgentLayout.Label(item.Title, strong: true);
        var source = AgentLayout.Label($"{Category(item.Kind)}   ·   {item.Source}", true);
        title.MaxLines = source.MaxLines = 1;
        title.TextTrimming = source.TextTrimming = TextTrimming.CharacterEllipsis;
        var icon = new LineIcon { NameKey = glyph, Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center };
        icon.Bind(LineIcon.ForegroundProperty, icon.GetResourceObservable("AxisMuted"));
        var row = new Border
        {
            Classes = { "item" }, Padding = new Thickness(10, 9), CornerRadius = new CornerRadius(7),
            Child = AgentLayout.Row("Auto,*", icon, new StackPanel { Spacing = 3, Children = { title, source } })
        };
        ToolTip.SetTip(row, $"{item.Title} · {item.Source} / {item.Id}\n{item.Description}");
        return row;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CatalogProperty || change.Property == SelectionProperty) Refresh();
    }

    private void Refresh()
    {
        if (Selection is { } selected && Catalog?.Find(selected.Kind, selected.Source, selected.Id) != selected)
        {
            SetCurrentValue(SelectionProperty, null);
            return;
        }
        var query = _search.Text?.Trim() ?? "";
        bool Matches(string value) => value.Contains(query, StringComparison.OrdinalIgnoreCase);
        var entries = Catalog?.Items.Where(c => Matches(c.Title) || Matches(c.Id) || Matches(c.Source)
            || Matches(Category(c.Kind)) || Matches(c.Description)).ToArray() ?? [];
        _refreshing = true;
        try
        {
            if (_items.ItemsSource is not AgentCapability[] current || !current.SequenceEqual(entries))
                _items.ItemsSource = entries;
            _items.SelectedItem = entries.Contains(Selection) ? Selection : null;
            _empty.IsVisible = entries.Length == 0;
            _description.Text = Selection is { } item ? $"{item.Title} · {item.Description}" : "未指定能力，使用普通对话。";
            _description.MaxLines = 3;
            _description.TextTrimming = TextTrimming.CharacterEllipsis;
        }
        finally { _refreshing = false; }
    }
}
