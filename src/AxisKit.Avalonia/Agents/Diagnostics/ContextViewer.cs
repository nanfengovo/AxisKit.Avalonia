using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Data;
using AxisKit.Avalonia.Forms;
using AxisKit.Core;
using AxisKit.Core.Agents.Diagnostics;
using static AxisKit.Avalonia.Agents.AgentLayout;

namespace AxisKit.Avalonia.Agents;

public sealed class TokenUsage : UserControl
{
    public static readonly StyledProperty<TokenReport?> ReportProperty =
        AvaloniaProperty.Register<TokenUsage, TokenReport?>(nameof(Report));
    public TokenReport? Report { get => GetValue(ReportProperty); set => SetValue(ReportProperty, value); }
    public TokenUsage() => Refresh();
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ReportProperty) Refresh();
    }

    private void Refresh()
    {
        if (Report is not { } r) { Content = Label("尚未收到用量统计", true); return; }
        var ratio = (double)r.Occupied / r.Window;
        var bar = new ProgressBar { Minimum = 0, Maximum = 1, Height = 6, Value = Math.Min(ratio, 1) };
        bar.Bind(ForegroundProperty, bar.GetResourceObservable(ratio >= 1 ? "AxisError" : ratio >= .8 ? "AxisWarning" : "AxisAction"));
        AutomationProperties.SetName(bar, "上下文占用");
        var stats = Row("*,*,*,*",
            new Statistic { Title = "输入", Value = $"{r.Input:N0}", Description = "含缓存命中" },
            new Statistic { Title = "输出", Value = $"{r.Output:N0}", Description = $"合计 {r.Total:N0}" },
            new Statistic { Title = "缓存命中", Value = $"{r.Cached:N0}", Description = r.Input == 0 ? "—" : $"{(double)r.Cached / r.Input:P1}" },
            new Statistic { Title = "估算费用", Value = r.Cost?.ToString("0.######") ?? "—", Description = r.Currency });
        Content = new StackPanel { Spacing = 10, Children = { stats,
            Row("*,Auto", Label($"上下文窗口   {r.Occupied:N0} / {r.Window:N0} tokens", true),
                new StatusBadge { Content = $"{ratio:P1}", Tone = ratio >= 1 ? Tone.Error : ratio >= .8 ? Tone.Warning : Tone.Neutral }), bar } };
    }
}

public sealed class ContextViewer : UserControl
{
    public static readonly StyledProperty<ContextNode?> RootProperty =
        AvaloniaProperty.Register<ContextViewer, ContextNode?>(nameof(Root));
    public ContextNode? Root { get => GetValue(RootProperty); set => SetValue(RootProperty, value); }
    private readonly Input _filter = new() { Placeholder = "搜索上下文", Prefix = new LineIcon { NameKey = Glyph.Search } };
    private readonly TreeView _tree = new() { Height = 208 };
    private readonly SelectableTextBlock _detail = new() { LineHeight = 22, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 14, 10) };
    private readonly TextBlock _title = Label("", strong: true);
    public ContextViewer()
    {
        Content = Row("*,*", new StackPanel { Spacing = 8, Children = { _filter, _tree } },
            Panel(new StackPanel { Spacing = 12, Children = { _title, new ScrollViewer { Content = _detail, Height = 182 } } }));
        _filter.TextChanged += (_, _) => Refresh();
        _tree.SelectionChanged += (_, _) => Show((_tree.SelectedItem as TreeViewItem)?.Tag as ContextNode);
        Refresh();
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == RootProperty) Refresh();
    }
    private void Show(ContextNode? node)
    {
        _title.Text = node == null ? "没有匹配的内容" : $"{node.Name}  ·  {node.Tokens:N0} tokens";
        _detail.Text = node?.Content ?? "";
    }

    private void Refresh()
    {
        var term = _filter.Text?.Trim() ?? "";
        var count = 0;
        TreeViewItem Build(ContextNode node, int level)
        {
            count++;
            var row = new TreeViewItem { Tag = node, IsExpanded = level < 1 || term.Length > 0,
                Header = Label($"{node.Name}   ·   {node.Tokens:N0}") };
            foreach (var child in node.Children)
            {
                if (count >= 1024 || level >= 24) break;
                if (child.Matches(term)) row.Items.Add(Build(child, level + 1));
            }
            return row;
        }
        _tree.Items.Clear();
        if (Root == null || !Root.Matches(term)) { Show(null); return; }
        var root = Build(Root, 0);
        _tree.Items.Add(root);
        _tree.SelectedItem = root;
        Show(Root);
    }
}
