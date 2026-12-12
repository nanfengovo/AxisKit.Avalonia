using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Forms;
using AxisKit.Core;
using AxisKit.Core.Agents.Tools;
using static AxisKit.Avalonia.Agents.AgentLayout;

namespace AxisKit.Avalonia.Agents;

/// <summary>Search a local catalog and manage its in-memory installation state.</summary>
public sealed class SkillBrowser : UserControl
{
    public static readonly StyledProperty<SkillRegistry?> RegistryProperty =
        AvaloniaProperty.Register<SkillBrowser, SkillRegistry?>(nameof(Registry));
    public SkillRegistry? Registry { get => GetValue(RegistryProperty); set => SetValue(RegistryProperty, value); }
    public SkillEntry? Selected => _list.SelectedItem as SkillEntry;
    public event EventHandler? SelectionChanged;

    private readonly Input _search = new() { Placeholder = "搜索技能、描述或依赖", Prefix = new LineIcon { NameKey = Glyph.Search } };
    private readonly ListBox _list = new() { Classes = { "axis-menu" }, MaxHeight = 248, MinHeight = 44 };
    private readonly StackPanel _details = new() { Spacing = 10 };
    private readonly TextBlock _notice = Label("", true);
    private readonly TextBlock _count = Label("", true);

    public SkillBrowser()
    {
        AutomationProperties.SetName(_search, "搜索技能");
        AutomationProperties.SetName(_list, "技能列表");
        AutomationProperties.SetLiveSetting(_notice, AutomationLiveSetting.Polite);
        _list.ItemTemplate = new FuncDataTemplate<SkillEntry>((item, _) =>
        {
            if (item == null) return null;
            var name = Label(item.Manifest.Name, strong: true);
            name.MaxLines = 1;
            name.TextTrimming = TextTrimming.CharacterEllipsis;
            var icon = new LineIcon { NameKey = Glyph.Spark, Width = 16, Height = 16 };
            icon.Bind(LineIcon.ForegroundProperty, icon.GetResourceObservable("AxisMuted"));
            return new Border
            {
                Classes = { "item" }, Padding = new Thickness(10, 9), CornerRadius = new CornerRadius(7),
                Child = Row("Auto,*,Auto", icon, name, Label(State(item), true))
            };
        });
        _list.SelectionChanged += (_, _) => { Detail(); SelectionChanged?.Invoke(this, EventArgs.Empty); };
        _search.TextChanged += (_, _) => Refresh();
        var left = new StackPanel { Spacing = 8, Children = { _search, _list, _count } };
        var detail = new Border { Child = _details, BorderThickness = new Thickness(1, 0, 0, 0), Padding = new Thickness(20, 0, 0, 0) };
        detail.Bind(Border.BorderBrushProperty, detail.GetResourceObservable("AxisStroke"));
        var grid = Row("2*,3*", left, detail);
        grid.ColumnSpacing = 18;
        Content = grid;
        AttachedToVisualTree += (_, _) =>
        {
            if (Registry != null) Registry.Changed += OnChanged;
            Refresh();
        };
        DetachedFromVisualTree += (_, _) => { if (Registry != null) Registry.Changed -= OnChanged; };
    }

    private static string State(SkillEntry item) => item.Enabled ? "已启用" : item.Installed ? "已停用" : "未安装";

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != RegistryProperty) return;
        if (change.GetOldValue<SkillRegistry?>() is { } old) old.Changed -= OnChanged;
        if (Registry != null && this.IsAttachedToVisualTree()) Registry.Changed += OnChanged;
        Refresh();
    }

    private void OnChanged(object? sender, EventArgs args) => Refresh();

    private void Refresh()
    {
        var name = Selected?.Manifest.Name;
        var query = _search.Text?.Trim() ?? "";
        var found = Registry?.Entries.Where(e => e.Manifest.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
            || e.Manifest.Description.Contains(query, StringComparison.OrdinalIgnoreCase)
            || e.Manifest.Dependencies.Any(d => d.Contains(query, StringComparison.OrdinalIgnoreCase))).ToArray() ?? [];
        _list.ItemsSource = found;
        _list.SelectedItem = found.FirstOrDefault(e => e.Manifest.Name == name) ?? found.FirstOrDefault();
        _count.Text = $"显示 {found.Length} 项    ·    已启用 {Registry?.Entries.Count(e => e.Enabled) ?? 0} 项";
        Detail();
    }

    private void Detail()
    {
        _details.Children.Clear();
        _notice.IsVisible = false;
        if (Selected is not { } item || Registry is not { } registry)
        {
            _details.Children.Add(Label("没有匹配的技能", true));
            return;
        }
        var manifest = item.Manifest;
        var name = Label(manifest.Name, strong: true);
        name.FontSize = 15;
        _details.Children.Add(Row("*,Auto", name, new StatusBadge
            { Tone = item.Enabled ? Tone.Success : Tone.Neutral, Content = State(item) }));
        _details.Children.Add(Label(manifest.Description));
        var deps = manifest.Dependencies.Length == 0 ? "无" : string.Join("、", manifest.Dependencies);
        _details.Children.Add(Label($"版本  {manifest.Version}     ·     依赖  {deps}", true));
        if (!string.IsNullOrWhiteSpace(manifest.Instructions))
        {
            var body = new SelectableTextBlock
            {
                Text = manifest.Instructions, LineHeight = 20, FontSize = 12, TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 12, 0)
            };
            var instructions = new Border
            {
                Padding = new Thickness(11, 8), CornerRadius = new CornerRadius(6),
                Child = new ScrollViewer { Content = body, MaxHeight = 92 }
            };
            instructions.Bind(Border.BackgroundProperty, instructions.GetResourceObservable("AxisSubtle"));
            _details.Children.Add(instructions);
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        void Add(string text, ButtonKind kind, Action action)
        {
            var button = Action(text, kind);
            button.Click += (_, _) =>
            {
                if (Selected != item || Registry != registry) return;
                try { action(); }
                catch (InvalidOperationException error) { _notice.Text = error.Message; _notice.IsVisible = true; }
            };
            buttons.Children.Add(button);
        }
        if (item.Installed)
        {
            Add(item.Enabled ? "停用" : "启用", item.Enabled ? ButtonKind.Default : ButtonKind.Primary,
                () => registry.SetEnabled(manifest.Name, !item.Enabled));
            Add("卸载", ButtonKind.Text, () => registry.Uninstall(manifest.Name));
        }
        else Add("安装", ButtonKind.Primary, () => registry.Install(manifest.Name));
        _details.Children.Add(buttons);
        _details.Children.Add(_notice);
    }
}
