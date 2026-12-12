using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Agents.Spatial;
using AxisKit.Core.Scene;
using static AxisKit.Avalonia.Agents.AgentLayout;

namespace AxisKit.Avalonia.Agents;

/// <summary>Shows the selected object's current coordinates, domain metadata, related targets and notes.</summary>
public sealed class EntityInspector : SpatialPanel
{
    private readonly StackPanel _root = new() { Spacing = 9 };
    public EntityInspector()
    {
        Content = _root;
        Refresh();
    }

    protected override void Refresh()
    {
        _root.Children.Clear();
        if (Context is not { Anchor: { } anchor } context)
        {
            _root.Children.Add(Label("在场景中选择对象以查看属性和关联记录。", true));
            return;
        }
        var target = anchor.Target;
        var mention = Action("@ 加入对话", ButtonKind.Subtle);
        mention.Click += (_, _) => context.Reference(target);
        var caption = Label($"{anchor.Label}    ·    {anchor.Status}", strong: true);
        _root.Children.Add(Row("*,Auto", caption, mention));
        var position = anchor.Position;
        var fields = new List<EntityField>
        {
            new("对象标识", SpatialContext.Key(target)),
            new("空间坐标", $"{position.X:0.##}  /  {position.Y:0.##}  /  {position.Z:0.##}")
        };
        if (target.Kind == SceneObjectKind.Vehicle)
        {
            var vehicle = context.Frame.Vehicles.First(v => v.Target == target && v.Position.IsFinite && double.IsFinite(v.Heading));
            fields.Add(new("朝向", $"{(vehicle.Heading % Math.Tau * 180 / Math.PI + 360) % 360:0.#}°"));
        }
        fields.AddRange(context.Fields);
        var table = new Grid { ColumnDefinitions = new("*,*"), ColumnSpacing = 16, RowSpacing = 9 };
        for (var i = 0; i < fields.Count; i++)
        {
            if (i % 2 == 0) table.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var value = new SelectableTextBlock { Text = fields[i].Value, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
            var pair = Row("74,*", Label(fields[i].Name, true), value);
            Grid.SetColumn(pair, i % 2);
            Grid.SetRow(pair, i / 2);
            table.Children.Add(pair);
        }
        _root.Children.Add(table);
        var relations = new WrapPanel();
        foreach (var link in context.Links)
        {
            var related = context.Frame.Resolve(link.Target);
            var focus = Action($"{link.Relation} · {related?.Label ?? link.Target.Id}", ButtonKind.Default, Glyph.ArrowRight);
            focus.IsEnabled = related != null;
            focus.Margin = new Thickness(0, 0, 8, 4);
            ToolTip.SetTip(focus, related == null ? "对象在当前帧不可见" : SpatialContext.Key(link.Target));
            focus.Click += (_, _) => context.Select(link.Target);
            relations.Children.Add(focus);
        }
        if (relations.Children.Count > 0)
            _root.Children.Add(Row("74,*", Label("关联对象", true), relations));
        foreach (var note in context.Notes.Where(n => n.Target == target))
            _root.Children.Add(Row("74,*", Label(note.Resolved ? "已完成" : "待核对", true), Label(note.Text)));
    }
}
