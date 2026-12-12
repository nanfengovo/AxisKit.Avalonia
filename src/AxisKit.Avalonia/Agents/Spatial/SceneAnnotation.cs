using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Forms;
using AxisKit.Avalonia.Scene;
using AxisKit.Core.Agents.Spatial;
using AxisKit.Core.Scene;
using static AxisKit.Avalonia.Agents.AgentLayout;

namespace AxisKit.Avalonia.Agents;

/// <summary>Notes are attached to typed scene targets, never to screen coordinates.</summary>
public sealed class SceneAnnotation : SpatialPanel
{
    private readonly Canvas _pins = new() { ClipToBounds = true };
    private readonly StackPanel _list = new() { Spacing = 3 };
    private readonly Input _draft = new() { MaxLength = 512 };
    private readonly ActionButton _save = Action("添加", ButtonKind.Primary, Glyph.Plus);
    private readonly ActionButton _cancel = Action("取消", ButtonKind.Text);
    private readonly TextBlock _summary = Label("", true);
    private Guid? _editing;
    private IReadOnlyList<SceneNote>? _previous;
    private SceneFrame? _frame;
    private readonly List<(ActionButton Pin, SceneTarget Target)> _markers = [];
    public SceneViewport Viewport { get; } = new() { MinHeight = 190 };

    public static readonly StyledProperty<bool> MentionOnPickProperty =
        AvaloniaProperty.Register<SceneAnnotation, bool>(nameof(MentionOnPick));
    public bool MentionOnPick { get => GetValue(MentionOnPickProperty); set => SetValue(MentionOnPickProperty, value); }

    public SceneAnnotation()
    {
        AutomationProperties.SetName(_draft, "空间批注");
        AutomationProperties.SetName(Viewport, "批注视口");
        var reset = Action("复位", ButtonKind.Text, Glyph.Reset);
        reset.Click += (_, _) => Viewport.ResetView();
        var top = Action("俯视", ButtonKind.Text, Glyph.Grid);
        top.Click += (_, _) => Viewport.TopView();
        var map = new Border
        {
            CornerRadius = new CornerRadius(9), ClipToBounds = true,
            Child = new Grid { Children = { Viewport, _pins } }
        };
        var root = new Grid { RowDefinitions = new("Auto,*,Auto,Auto"), RowSpacing = 8 };
        var head = Row("*,Auto,Auto", _summary, top, reset);
        var edit = Row("*,Auto,Auto", _draft, _cancel, _save);
        var notes = new ScrollViewer
        {
            MaxHeight = 112, HorizontalScrollBarVisibility = global::Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = _list
        };
        Grid.SetRow(map, 1);
        Grid.SetRow(edit, 2);
        Grid.SetRow(notes, 3);
        root.Children.AddRange([head, map, edit, notes]);
        Content = root;

        _draft.TextChanged += (_, _) => Validate();
        _cancel.Click += (_, _) => BeginEdit(null);
        _save.Click += (_, _) =>
        {
            if (Context is not { } context || string.IsNullOrWhiteSpace(_draft.Text)) return;
            if (_editing is { } id) context.Edit(id, _draft.Text);
            else if (context.Selection != null) context.Annotate(context.Selection, _draft.Text);
            BeginEdit(null);
        };
        Viewport.TargetPicked += (_, args) =>
        {
            if (Context?.Select(args.Target) == true && MentionOnPick && args.Target != null)
                Context.Reference(args.Target);
        };
        Viewport.TargetActivated += (_, args) => Context?.Reference(args.Target);
        Viewport.ViewChanged += (_, _) => PositionPins();
        BeginEdit(null);
        Refresh();
    }

    protected override void ResetContext() => BeginEdit(null);

    private void BeginEdit(SceneNote? note)
    {
        _editing = note?.Id;
        _draft.Text = note?.Text ?? "";
        _save.Content = note == null ? "添加" : "保存";
        _save.Icon = note == null ? Glyph.Plus : Glyph.Check;
        _cancel.IsVisible = note != null;
        Validate();
        if (note != null) _draft.Focus();
    }

    private void Validate()
    {
        _save.IsEnabled = (_editing != null || Context?.Selection != null) && !string.IsNullOrWhiteSpace(_draft.Text);
    }

    protected override void Refresh()
    {
        var context = Context;
        var frame = context?.Frame;
        if (Viewport.Scene != frame) Viewport.Scene = frame;
        Viewport.SelectedTarget = context?.Selection;
        var notes = context?.Notes;
        var target = context?.Anchor?.Label;
        if (_editing != null && notes?.Any(n => n.Id == _editing) != true) BeginEdit(null);
        _summary.Text = _editing != null ? $"编辑批注 · {notes!.First(n => n.Id == _editing).Target.Id}"
            : $"{target ?? "点选对象"}   ·   {notes?.Count(n => !n.Resolved) ?? 0} 条待核对";
        _draft.Placeholder = target == null ? "先在视口中选择对象" : $"为 {target} 添加批注";
        Validate();
        if (ReferenceEquals(notes, _previous) && ReferenceEquals(frame, _frame)) return;
        _frame = frame;
        _previous = notes;
        _markers.Clear();
        _pins.Children.Clear();
        _list.Children.Clear();
        if (context != null)
        {
            var number = 0;
            foreach (var note in context.Notes)
                AddItem(context, note, ++number);
        }
        PositionPins();
    }

    private void AddItem(SpatialContext context, SceneNote note, int index)
    {
        var anchor = context.Frame.Resolve(note.Target);
        var number = index.ToString("00");
        var title = $"{number}   {anchor?.Label ?? "目标不可见"}  ·  {note.Text}";
        var focus = Action("", ButtonKind.Text);
        focus.HorizontalAlignment = HorizontalAlignment.Stretch;
        focus.HorizontalContentAlignment = HorizontalAlignment.Left;
        var text = Label(title, note.Resolved);
        text.MaxLines = 1;
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        focus.Content = text;
        focus.IsEnabled = anchor != null;
        ToolTip.SetTip(focus, title);
        AutomationProperties.SetName(focus, title);
        focus.Click += (_, _) => context.Select(note.Target);
        var status = Action(note.Resolved ? "重开" : "完成", ButtonKind.Subtle);
        status.Click += (_, _) => context.Resolve(note.Id, !note.Resolved);
        var edit = Icon("编辑批注 " + number, Glyph.Edit);
        edit.Click += (_, _) => BeginEdit(note);
        var remove = Icon("删除批注 " + number, Glyph.Close);
        remove.Click += (_, _) => context.Remove(note.Id);
        _list.Children.Add(Row("*,Auto,Auto,Auto", focus, status, edit, remove));
        if (anchor == null || note.Resolved) return;
        var pin = Action(number, ButtonKind.Primary);
        pin.Width = 32;
        pin.Padding = new Thickness(4);
        pin.Height = 26;
        pin.MinHeight = 26;
        pin.CornerRadius = new CornerRadius(12, 12, 12, 2);
        ToolTip.SetTip(pin, title);
        AutomationProperties.SetName(pin, title);
        pin.Click += (_, _) =>
        {
            context.Select(note.Target);
            focus.BringIntoView();
        };
        _pins.Children.Add(pin);
        _markers.Add((pin, note.Target));
    }

    private static ActionButton Icon(string name, Glyph glyph)
    {
        var button = Action("", ButtonKind.Text, glyph);
        button.Classes.Add("icon-only");
        ToolTip.SetTip(button, name);
        AutomationProperties.SetName(button, name);
        return button;
    }

    private void PositionPins()
    {
        var occupied = new List<Rect>();
        var area = new Rect(Viewport.Bounds.Size);
        foreach (var (pin, target) in _markers)
        {
            pin.IsVisible = false;
            if (Viewport.Scene?.Resolve(target) is not { } anchor ||
                Viewport.Project(anchor.Attachment) is not { } p || !area.Contains(p)) continue;
            // Slot above or beside the object. The list remains available for hidden pins.
            foreach (var offset in PinOffsets)
            {
                var rect = new Rect(p + offset, new Size(32, 26));
                if (!area.Contains(rect) || occupied.Any(r => r.Intersects(rect))) continue;
                Canvas.SetLeft(pin, rect.X);
                Canvas.SetTop(pin, rect.Y);
                pin.IsVisible = true;
                occupied.Add(rect);
                break;
            }
        }
        Viewport.SetOverlays(occupied.ToArray());
    }

    private static readonly Vector[] PinOffsets =
        [new(6, -31), new(-38, -31), new(6, 5), new(-38, 5), new(6, -61), new(-38, -61)];
}
