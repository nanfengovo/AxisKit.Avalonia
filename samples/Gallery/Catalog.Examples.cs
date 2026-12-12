using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Data;
using AxisKit.Avalonia.Feedback;
using AxisKit.Avalonia.Forms;
using AxisKit.Avalonia.Scene;
using AxisKit.Core;
using AxisKit.Core.Data;
using AxisKit.Core.Scene;
using AxisKit.Core.Agents;
using AxisKit.Avalonia.Agents;

namespace Gallery;

public partial class CatalogView
{
    private void Choices()
    {
        Example("可搜索的选项", new SearchSelect { ItemsSource = new[] { "北京", "杭州", "成都", "上海", "深圳" }, Placeholder = "选择城市", Width = 278, HorizontalAlignment = HorizontalAlignment.Left },
            """<f:SearchSelect ItemsSource="{Binding Cities}" Placeholder="选择城市" AllowClear="True" />""");
        Example("分段选择", new Segmented { ItemsSource = new[] { "列表", "网格", "时间线" }, SelectedIndex = 1, Width = 310, HorizontalAlignment = HorizontalAlignment.Left },
            """<f:Segmented ItemsSource="{Binding LayoutOptions}" SelectedIndex="1" />""");
        Example("原生布尔与互斥选择", Stack(true, new CheckBox { Content = "自动保存", IsChecked = true }, new RadioButton { Content = "公开", GroupName = "visibility", IsChecked = true },
            new RadioButton { Content = "私有", GroupName = "visibility" }, new ToggleSwitch { IsChecked = true, OnContent = "启用", OffContent = "关闭" }),
            """<CheckBox Content="自动保存" IsChecked="True" />""");
    }

    private void Flow()
    {
        Example("步骤时间线", new FlowTimeline { ItemsSource = new FlowStep[] { new("上传", "已完成", Tone.Success), new("校验", "处理中", Tone.Info), new("发布", "等待", Tone.Neutral) } },
            """<c:FlowTimeline ItemsSource="{Binding Steps}" />""");
        var journal = new TraceJournal();
        journal.Add(new(DateTimeOffset.Now, "示例", "上传完成", "3 files", Tone.Success, "example"));
        journal.Add(new(DateTimeOffset.Now, "示例", "正在校验", "Reading manifest", Tone.Info, "example"));
        Example("过滤与详情", new TraceViewer { Height = 204, Journal = journal }, """<c:TraceViewer Journal="{Binding Journal}" />""");
    }

    private void Messages()
    {
        Example("操作反馈", Stack(true, Action("成功", () => Feedback.ShowMessage("已保存", Tone.Success)),
            Action("警告", () => Feedback.ShowMessage("请检查输入", Tone.Warning)), Action("错误", () => Feedback.ShowMessage("格式不匹配", Tone.Error))),
            """Feedback.ShowMessage("已保存", Tone.Success);""");
        Example("可关闭提醒", new Alert { Title = "即将结束", Description = "请在离开前保存当前草稿。", Tone = Tone.Warning, IsClosable = true },
            """<o:Alert Title="即将结束" Tone="Warning" IsClosable="True" />""");
        var skeleton = Stack(false, new Skeleton { Width = 124, Height = 14, HorizontalAlignment = HorizontalAlignment.Left },
            new Skeleton { Height = 11 }, new Skeleton { Width = 185, Height = 11, HorizontalAlignment = HorizontalAlignment.Left });
        skeleton.Width = 242;
        var preview = Stack(true, new Skeleton { Width = 54, Height = 54, CornerRadius = new CornerRadius(27) }, skeleton);
        Example("内容骨架", preview, """<c:Skeleton Height="14" Width="124"/>""");
        Example("空态与等待", Stack(true, new Empty { Description = "暂无内容", Width = 236 }, new Loading { Description = "正在读取…", Width = 236 }),
            """<o:Empty Description="暂无内容" />""");
    }

    private void Overlays()
    {
        var name = new TextBlock { Text = "产品设计组", Classes = { "axis-heading" } };
        var layouts = new[] { "网格", "列表" };
        int layout = 0;
        bool notify = true;
        string Summary() => $"{layouts[layout]}布局   ·   {(notify ? "接收更新提醒" : "已静音")}";
        var summary = Muted(Summary());
        var drawer = Action("编辑属性", null, ButtonKind.Default, Glyph.Edit);
        drawer.Click += async (_, _) =>
        {
            var field = new Input { Text = name.Text };
            var modes = new Segmented { ItemsSource = layouts, SelectedIndex = layout };
            var alerts = new ToggleSwitch { IsChecked = notify, OnContent = "接收更新提醒", OffContent = "静音" };
            var editor = Stack(false, Muted("设置此工作区在展厅中的显示方式。"),
                new FormField { Label = "显示名称", Content = field },
                new FormField { Label = "默认布局", Content = modes }, alerts);
            if (!await Feedback.ShowDrawerAsync("工作区属性", editor, "保存", "取消")) return;
            name.Text = string.IsNullOrWhiteSpace(field.Text) ? name.Text : field.Text.Trim();
            layout = modes.SelectedIndex == 1 ? 1 : 0;
            notify = alerts.IsChecked == true;
            summary.Text = Summary();
            Feedback.ShowMessage("已保存工作区属性", Tone.Success);
        };
        var identity = Stack(true, new Avatar { Diameter = 48, Content = new LineIcon { NameKey = Glyph.Layers } },
            Stack(false, name, summary));
        var profile = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 14 };
        Grid.SetColumn(drawer, 1);
        profile.Children.Add(identity);
        profile.Children.Add(drawer);
        Example("属性抽屉", profile, """
            if (await Feedback.ShowDrawerAsync("工作区属性", editor, "保存", "取消"))
                SaveDraft();
            """);
        var open = Action("打开对话框", null, ButtonKind.Primary, Glyph.Check);
        var applied = Muted("尚未应用");
        open.Click += async (_, _) =>
        {
            var body = Stack(false, Muted("将以下偏好应用到本次展厅会话。"), Mini(Stack(false,
                new TextBlock { Text = name.Text, TextWrapping = global::Avalonia.Media.TextWrapping.Wrap }, Muted(Summary()))));
            if (!await Feedback.ShowDialogAsync("应用工作区设置", body, "应用", "取消")) return;
            applied.Text = $"上次应用   ·   {name.Text}   /   {Summary()}";
            Feedback.ShowMessage("已应用", Tone.Success);
        };
        Example("确认变更", Stack(false, Stack(true, Badge("本地预览", Tone.Info), Muted("取消或按 Esc 可保留原有设置。")),
            Stack(true, open, applied)), """
            var confirmed = await Feedback.ShowDialogAsync("应用工作区设置", preview, "应用", "取消");
            """);
    }

    private void Scene()
    {
        Example("路线对比与空间标注", SpatialDemo(), """
            var hud = new SceneHud { Scene = SceneSamples.Workshop(.35), Height = 394 };
            hud.Prediction = new GhostPathLayer([new(-7,-3), new(0,-3), new(0,3), new(7,3)],
                TimeSpan.FromSeconds(84), TimeSpan.FromSeconds(68));
            """);
        var scene = new SceneViewport { Scene = SceneSamples.Workshop(), Height = 386,
            SuggestedTarget = new(SceneObjectKind.Vehicle, "V-01") };
        var picked = Muted("建议 V-01，点击对象查看选择。按 Esc 清空。");
        scene.TargetPicked += (_, e) => picked.Text = e.Target is { } target ? $"已选 {target.Kind}   /   {target.Id}" : "已清空选择";
        var plan = Action("俯视", scene.TopView);
        var reset = Action("复位", scene.ResetView);
        ToolTip.SetTip(plan, "视口内按 T 俯视");
        ToolTip.SetTip(reset, "视口内按 Home 复位");
        Example("正交投影", Stack(false, scene, Stack(true, plan, reset, picked)),
            """var scene = new SceneViewport { Scene = SceneSamples.Workshop(0.35) };""");
    }

    private void Agents()
    {
        Example("空间指令与证据核对", IntelligenceDemo(), """
            var surface = A2UiSurface.CreateLocal();
            var composer = new AgentComposer { Commands = ["调整采样"] };
            composer.Mention(new AgentEntity("V-01", "V-01"));
            """);
        Example("工具审批与执行结果", AgentDemo(), """
            <a:AgentActivityView Session="{Binding Session}" Title="运行活动" />
            """);
    }
}
