using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Forms;
using AxisKit.Core.Agents.Messaging;

namespace AxisKit.Avalonia.Agents;

/// <summary>Virtualized thread navigation. Creation and transcript storage belong to the host.</summary>
public sealed class ConversationList : UserControl
{
    public static readonly StyledProperty<ConversationIndex?> ModelProperty =
        AvaloniaProperty.Register<ConversationList, ConversationIndex?>(nameof(Model));
    public ConversationIndex? Model { get => GetValue(ModelProperty); set => SetValue(ModelProperty, value); }
    public event EventHandler? NewRequested;

    private sealed record ThreadRow(ConversationEntry Entry, string? Group);
    private readonly Input _search = new() { Placeholder = "搜索会话", Prefix = new LineIcon { NameKey = Glyph.Search } };
    private readonly Input _name = new() { MaxLength = 128 };
    private readonly ListBox _list = new() { Classes = { "axis-menu" } };
    private readonly TextBlock _empty = AgentLayout.Label("暂无匹配会话", true);
    private readonly ActionButton _pin = AgentLayout.Action("置顶", ButtonKind.Text);
    private readonly ActionButton _rename = AgentLayout.Action("改名", ButtonKind.Text, Glyph.Edit);
    private readonly Grid _actions;
    private readonly Grid _editing;
    private string? _editingId;
    private bool _reloading;

    public ConversationList()
    {
        AutomationProperties.SetName(_search, "搜索会话");
        AutomationProperties.SetName(_name, "会话名称");
        AutomationProperties.SetName(_list, "会话列表");
        var create = AgentLayout.Action("新建", ButtonKind.Text, Glyph.Plus);
        create.Click += (_, _) => { _search.Text = ""; NewRequested?.Invoke(this, EventArgs.Empty); };
        _search.TextChanged += (_, _) => Refresh();
        _list.ItemTemplate = new FuncDataTemplate<ThreadRow>((row, _) => row == null ? null : Visualize(row));
        _list.SelectionChanged += (_, _) =>
        {
            if (!_reloading && _list.SelectedItem is ThreadRow row) Model?.Select(row.Entry.Id);
        };
        _pin.Click += (_, _) => { if (Model?.SelectedId is { } id) Model.TogglePin(id); };
        _rename.Click += (_, _) =>
        {
            var entry = Model?.Entries.Find(e => e.Id == Model.SelectedId);
            if (entry == null) return;
            _editingId = entry.Id;
            _name.Text = entry.Title;
            Refresh();
            _name.Focus();
            _name.SelectAll();
        };
        var save = AgentLayout.Action("保存", ButtonKind.Subtle);
        void Save()
        {
            if (_editingId is not { } id || string.IsNullOrWhiteSpace(_name.Text)) return;
            _editingId = null;
            Model?.Rename(id, _name.Text);
        }
        void Cancel() { _editingId = null; Refresh(); }
        save.Click += (_, _) => Save();
        var cancel = AgentLayout.Action("取消", ButtonKind.Text);
        cancel.Click += (_, _) => Cancel();
        _name.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { Save(); e.Handled = true; }
            if (e.Key == Key.Escape) { Cancel(); e.Handled = true; }
        };
        _actions = AgentLayout.Row("*,*", _pin, _rename);
        _editing = AgentLayout.Row("*,Auto,Auto", _name, save, cancel);
        var heading = AgentLayout.Row("*,Auto", AgentLayout.Label("会话", strong: true), create);
        var root = new Grid { RowDefinitions = new("Auto,Auto,*,Auto"), RowSpacing = 8 };
        Grid.SetRow(_search, 1);
        Grid.SetRow(_list, 2);
        Grid.SetRow(_empty, 2);
        Grid.SetRow(_actions, 3);
        Grid.SetRow(_editing, 3);
        root.Children.AddRange([heading, _search, _list, _empty, _actions, _editing]);
        Content = root;
        AttachedToVisualTree += (_, _) =>
        {
            if (Model != null) Model.Changed += Changed;
            Refresh();
        };
        DetachedFromVisualTree += (_, _) => { if (Model != null) Model.Changed -= Changed; };
        Refresh();
    }

    private static StackPanel Visualize(ThreadRow row)
    {
        var title = AgentLayout.Label(row.Entry.Title, strong: true);
        var summary = AgentLayout.Label(row.Entry.Summary, true);
        title.MaxLines = summary.MaxLines = 1;
        title.TextTrimming = summary.TextTrimming = TextTrimming.CharacterEllipsis;
        summary.IsVisible = !string.IsNullOrEmpty(row.Entry.Summary);
        var section = new StackPanel();
        if (row.Group != null)
        {
            var heading = AgentLayout.Label(row.Group, true);
            heading.Margin = new Thickness(9, 9, 0, 4);
            section.Children.Add(heading);
        }
        section.Children.Add(new Border
        {
            Classes = { "item" }, CornerRadius = new CornerRadius(7), Padding = new Thickness(9, 8),
            Child = new StackPanel { Spacing = 3, Children = { title, summary } }
        });
        return section;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ModelProperty) return;
        if (change.OldValue is ConversationIndex old) old.Changed -= Changed;
        if (Model != null && this.IsAttachedToVisualTree()) Model.Changed += Changed;
        _editingId = null;
        Refresh();
    }

    private void Changed(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        var rows = Model?.Search(_search.Text ?? "").GroupBy(e => e.Pinned ? "已置顶" : e.Group)
            .SelectMany(g => g.Select((e, index) => new ThreadRow(e, index == 0 ? g.Key : null))).ToArray() ?? [];
        var selected = rows.FirstOrDefault(row => row.Entry.Id == Model?.SelectedId);
        _reloading = true;
        try
        {
            if (_list.ItemsSource is not ThreadRow[] current || !current.SequenceEqual(rows)) _list.ItemsSource = rows;
            _list.SelectedItem = selected;
        }
        finally { _reloading = false; }
        if (selected?.Entry.Id != _editingId) _editingId = null;
        _empty.IsVisible = rows.Length == 0;
        _actions.IsVisible = selected != null && _editingId == null;
        _editing.IsVisible = _editingId != null;
        _pin.Content = selected?.Entry.Pinned == true ? "取消置顶" : "置顶";
    }
}
