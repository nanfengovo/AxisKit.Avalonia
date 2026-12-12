using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Forms;
using AxisKit.Core;
using AxisKit.Core.Agents.Diagnostics;
using static AxisKit.Avalonia.Agents.AgentLayout;

namespace AxisKit.Avalonia.Agents;

public sealed class RunInspector : UserControl
{
    public static readonly StyledProperty<RunRecording?> RecordingProperty =
        AvaloniaProperty.Register<RunInspector, RunRecording?>(nameof(Recording));
    public RunRecording? Recording { get => GetValue(RecordingProperty); set => SetValue(RecordingProperty, value); }
    public string? Query { get => _filter.Text; set => _filter.Text = value; }
    private readonly TextBlock _identity = Label("", true);
    private readonly Input _filter = new() { Placeholder = "搜索事件或报文", Prefix = new LineIcon { NameKey = Glyph.Search } };
    private readonly CheckBox _errors = new() { Content = "仅异常" };
    private readonly ListBox _list = new() { Classes = { "axis-menu" }, Height = 215 };
    private readonly SelectableTextBlock _detail = new() { TextWrapping = TextWrapping.Wrap, LineHeight = 21, Margin = new Thickness(0, 0, 12, 8) };
    private readonly TextBlock _summary = Label("", strong: true);
    private bool _updating;
    private object? _lastFrames;

    public RunInspector()
    {
        var copy = Action("复制", ButtonKind.Text, Glyph.Copy);
        copy.Click += async (_, _) =>
        {
            if (_detail.Text is not { Length: > 0 } text) return;
            try
            {
                var clipboard = TopLevel.GetTopLevel(this)?.Clipboard ?? throw new InvalidOperationException();
                await clipboard.SetTextAsync(text);
                copy.Content = "已复制";
            }
            catch (Exception) { copy.Content = "复制失败"; }
            await Task.Delay(1200);
            copy.Content = "复制";
        };
        _list.ItemTemplate = new FuncDataTemplate<RunFrame>((f, _) =>
        {
            if (f == null) return null;
            var title = Label(f.Summary, strong: true);
            title.MaxLines = 1;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            return new Border { Classes = { "item" }, Padding = new Thickness(8, 6), CornerRadius = new CornerRadius(6),
                Child = Row("Auto,*,Auto", Label($"+{f.Offset.TotalSeconds:0.00}s", true),
                    new StackPanel { Children = { title, Label(f.Kind, true) } },
                    new StatusBadge { Content = f.Tone switch { Tone.Error => "异常", Tone.Warning => "注意",
                        Tone.Success => "完成", _ => "记录" }, Tone = f.Tone }) };
        });
        var detail = new StackPanel { Spacing = 12, Children = { Row("*,Auto", _summary, copy),
            new ScrollViewer { Height = 160, Content = _detail } } };
        Content = new StackPanel { Spacing = 12, Children = {
            Row("*,220,Auto", _identity, _filter, _errors), Row("*,*", _list, Panel(detail)) } };
        _list.SelectionChanged += (_, _) =>
        {
            if (!_updating && Recording is { } r && _list.SelectedItem is RunFrame frame)
            {
                var i = r.Frames.FindIndex(f => ReferenceEquals(frame, f));
                if (i >= 0) r.Seek(i);
            }
        };
        _filter.TextChanged += (_, _) => Refresh(true);
        _errors.IsCheckedChanged += (_, _) => Refresh(true);
        AttachedToVisualTree += (_, _) => { if (Recording != null) Recording.Changed += Changed; Refresh(true); };
        DetachedFromVisualTree += (_, _) => { if (Recording != null) Recording.Changed -= Changed; };
        Refresh(true);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != RecordingProperty) return;
        if (change.OldValue is RunRecording old) old.Changed -= Changed;
        if (this.IsAttachedToVisualTree() && Recording != null) Recording.Changed += Changed;
        Refresh(true);
    }

    private void Changed(object? sender, EventArgs e) => Refresh(false);

    private void Refresh(bool force)
    {
        _updating = true;
        try
        {
            var frames = Recording?.Frames;
            if (force || !ReferenceEquals(_lastFrames, frames))
            {
                _lastFrames = frames;
                var query = Query?.Trim() ?? "";
                _list.ItemsSource = frames?.Where(f => (_errors.IsChecked != true || f.Tone == Tone.Error)
                    && (f.Kind.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        f.Summary.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        f.Payload.Contains(query, StringComparison.OrdinalIgnoreCase))).ToArray();
            }
            _identity.Text = Recording == null ? "暂无运行" : $"{Recording.ThreadId}  /  {Recording.RunId}   ·   {_list.ItemCount} 条";
            _list.SelectedItem = Recording?.Current is { } selected && _list.Items.Contains(selected) ? selected : null;
            if (_list.SelectedItem is RunFrame current)
            {
                _list.ScrollIntoView(current);
                _summary.Text = current.Summary;
                _detail.Text = current.Payload;
            }
            else { _summary.Text = _list.ItemCount == 0 ? "没有匹配的事件" : "当前帧已被过滤"; _detail.Text = ""; }
        }
        finally { _updating = false; }
    }
}
