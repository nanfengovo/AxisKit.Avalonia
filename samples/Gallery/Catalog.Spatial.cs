using Avalonia.Controls;
using Avalonia.Layout;
using AxisKit.Avalonia.Agents;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Scene;
using AxisKit.Core.Agents;
using AxisKit.Core.Scene;

namespace Gallery;

public partial class CatalogView
{
    private Control SpatialDemo()
    {
        var frame = SceneSamples.Workshop(.35);
        var hud = new SceneHud
        {
            Height = 394,
            Scene = frame,
            Prediction = new GhostPathLayer([new(-7, -3), new(0, -3), new(0, 3), new(7, 3)],
                TimeSpan.FromSeconds(84), TimeSpan.FromSeconds(68))
        };
        hud.Viewport.SelectedTarget = frame.Vehicles[0].Target;
        var slider = new Slider { Minimum = 0, Maximum = 1, Value = .35, VerticalAlignment = VerticalAlignment.Center };
        global::Avalonia.Automation.AutomationProperties.SetName(slider, "路线进度");
        slider.ValueChanged += (_, _) => hud.Scene = SceneSamples.Workshop(slider.Value);
        var motion = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12 };
        var caption = Muted("沿路线移动");
        caption.VerticalAlignment = VerticalAlignment.Center;
        var pause = Action("暂停预测动画", null, ButtonKind.Text);
        pause.Size = ControlSize.Small;
        pause.Click += (_, _) =>
        {
            hud.AnimatePrediction = !hud.AnimatePrediction;
            pause.Content = hud.AnimatePrediction ? "暂停预测动画" : "播放预测动画";
        };
        Grid.SetColumn(slider, 1);
        Grid.SetColumn(pause, 2);
        motion.Children.Add(caption);
        motion.Children.Add(slider);
        motion.Children.Add(pause);

        static AgentEntity Entity(SceneTarget target, string label) => new($"{target.Kind}/{target.Id}", label);
        var composer = new AgentComposer
        {
            Entities = frame.GetTargets().Select(t => Entity(t, frame.Resolve(t)!.Label)).ToArray(),
            Commands = ["compare", "inspect"]
        };
        var note = Muted("点选物体后加入对话，拖动滑块观察浮窗跟随。示例只在本地运行。");
        hud.MentionRequested += (_, e) => composer.Mention(Entity(e.Target, e.Label));
        composer.Submitted += (_, prompt) =>
        {
            var target = hud.Scene?.WithLayers(hud.Layers).GetTargets().FirstOrDefault(t =>
                prompt.Entities.Any(entity => entity.Id == $"{t.Kind}/{t.Id}"));
            if (target != null) hud.Viewport.SelectedTarget = target;
            note.Text = target == null && prompt.Entities.Count > 0 ? "引用对象已隐藏。请先开启对应图层。" :
                target == null ? "已在本地预览消息。加入对象后可定位场景中的引用。" :
                $"已定位 {target.Id}。当前路线 84 秒，预测路线 68 秒，预计节省 16 秒。";
            composer.IsRunning = false;
        };
        return Stack(false, hud, motion, composer, note);
    }
}
