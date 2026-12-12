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
    private void Inputs()
    {
        Example("前缀、后缀与清空", Stack(true, new Input { Prefix = new LineIcon { NameKey = Glyph.Search }, Placeholder = "搜索项目", Width = 240 },
            new Input { Text = "axis", Suffix = ".example", Width = 210 }), """<f:Input Text="axis" Suffix=".example" AllowClear="True" />""");
        Example("密码显隐", new Input { IsPassword = true, AllowReveal = true, Placeholder = "输入示例文字", MaxWidth = 360, HorizontalAlignment = HorizontalAlignment.Left },
            """<f:Input IsPassword="True" AllowReveal="True" Placeholder="输入示例文字" />""");
        Example("带单位的数值", new NumberInput { Value = 25, Minimum = 0, Maximum = 100, Increment = 5, Unit = "%", Width = 180, HorizontalAlignment = HorizontalAlignment.Left },
            """<f:NumberInput Value="25" Minimum="0" Maximum="100" Increment="5" Unit="%" />""");
    }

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

    private void Form()
    {
        var name = new Input { Placeholder = "给项目起一个名称" };
        var type = new SearchSelect { ItemsSource = new[] { "设计", "研发", "测试" }, Placeholder = "选择分组" };
        var field = new FormField { Label = "项目名称", Content = name, IsRequired = true, Help = "用于侧栏和搜索结果" };
        var group = new FormField { Label = "所属分组", Content = type, IsRequired = true };
        var submit = Action("保存", () =>
        {
            if (field.Validate() & group.Validate()) Feedback.ShowMessage("校验通过，示例未写入磁盘", Tone.Success);
        }, ButtonKind.Primary, Glyph.Check);
        var reset = Action("重置", () => { name.Text = null; type.SelectedItem = null; field.ResetValidation(); group.ResetValidation(); });
        var form = Stack(false, field, group, Stack(true, submit, reset));
        form.Width = 390;
        form.HorizontalAlignment = HorizontalAlignment.Left;
        Example("必填校验与重置", form, """
            <f:FormField Label="项目名称" IsRequired="True" Help="用于侧栏和搜索结果">
              <f:Input Placeholder="给项目起一个名称" />
            </f:FormField>
            """);
    }

    private sealed record Sample(string Name, string Type, int Size, string State);

    private void Table()
    {
        var items = new[] {new Sample("图标资源","SVG",24,"已发布"),new("组件清单","JSON",9,"草稿"),new("布局规范","PDF",128,"已发布"),
            new("设计源文件","FIG",514,"审核中"),new("交互原型","HTML",75,"草稿"),new("变更说明","MD",10,"已发布"),new("共用样式","AXAML",18,"审核中")};
        var data = new TableState<Sample>(items, [new("文件名", s => s.Name), new("类型", s => s.Type, 110), new("大小 (KB)", s => s.Size, 136), new("状态", s => s.State, 130)], 4, rowKey: s => s.Name);
        var table = new DataTable { Height = 306, CellFactory = (row, col) => col == 3 && row.Item is Sample s ? Badge(s.State, s.State == "已发布" ? Tone.Success : s.State == "草稿" ? Tone.Neutral : Tone.Warning) : null, Source = data };
        var states = new[] { "全部", "已发布", "审核中", "草稿" };
        var filters = new Segmented { ItemsSource = states, Width = 274, SelectedIndex = 0 };
        filters.SelectionChanged += (_, _) =>
        {
            data.Replace(filters.SelectedIndex <= 0 ? items : items.Where(s => s.State == states[filters.SelectedIndex]));
            data.Pages.Current = 1;
        };
        table.Toolbar = filters;
        Example("筛选、排序与自定义单元格", table, """
            var data = new TableState<string>(["A","B","C"], [new("名称", s => s)], pageSize: 2);
            var filters = new Segmented { ItemsSource = new[] { "全部", "A" }, SelectedIndex = 0 };
            filters.SelectionChanged += (_, _) => data.Replace(filters.SelectedIndex == 1 ? ["A"] : ["A", "B"]);
            var table = new DataTable { Source = data, Toolbar = filters };
            """);
        Example("独立翻页", new Pagination { Model = new PageState(86, 10) }, """var pager = new Pagination { Model = new PageState(86, 10) };""");
        RemoteTable();
    }

    private void Display()
    {
        Example("状态标签", Stack(true, Badge("等待", Tone.Neutral), Badge("同步中", Tone.Info), Badge("成功", Tone.Success), Badge("警告", Tone.Warning), Badge("失败", Tone.Error)),
            """<c:StatusBadge Tone="Success" Content="成功" />""");
        var stats = Stack(true, new Statistic { Title = "请求数", Value = "1,248", Width = 156 }, new Statistic { Title = "成功率", Value = "99.8", Tone = Tone.Success, Suffix = "%", Width = 156 },
            new Statistic { Title = "平均响应", Value = "19.4", Suffix = "ms", Tone = Tone.Info });
        Example("统计数值与趋势", Stack(false, stats, new TrendPlot { Values = Curve, Unit = "ms", Height = 170 }), """
            <d:Statistic Title="成功率" Value="99.8" Suffix="%" Tone="Success" />
            <c:TrendPlot Values="{Binding Samples}" Unit="ms" />
            """);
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
        Example("空态与等待", Stack(true, new Empty { Description = "暂无内容", Width = 236 }, new Loading { Description = "正在读取…", Width = 236 }),
            """<o:Empty Description="暂无内容" />""");
    }

    private void Overlays()
    {
        var open = Action("打开对话框", null, ButtonKind.Primary);
        open.Click += async (_, _) => Feedback.ShowMessage(await Feedback.ShowDialogAsync("应用设置", "确认使用这组示例设置？", "应用", "取消") ? "已应用" : "已取消", Tone.Info);
        var drawer = Action("编辑属性", null, ButtonKind.Subtle, Glyph.Edit);
        drawer.Click += async (_, _) =>
        {
            var field = new FormField { Label = "显示名称", Content = new Input { Text = "工作区" } };
            if (await Feedback.ShowDrawerAsync("属性", field, "保存", "取消")) Feedback.ShowMessage("已保存", Tone.Success);
        };
        Example("异步确认", Stack(true, open, drawer), """
            var confirmed = await Feedback.ShowDialogAsync("应用设置", "确认应用？", "应用", "取消");
            var saved = await Feedback.ShowDrawerAsync("属性", new TextBox(), "保存", "取消");
            """);
    }

    private void Scene()
    {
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
        Example("工具审批与执行结果", AgentDemo(), """
            <a:AgentActivityView Session="{Binding Session}" Title="运行活动" />
            """);
        var surface = new A2UiSurface();
        const string json = """
            {"version":"1.0","createSurface":{"surfaceId":"demo",
             "catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json",
             "components":[{"id":"root","component":"Button","child":"caption","action":{"event":{"name":"confirm"}}},
                           {"id":"caption","component":"Text","text":"确认预览"}]}}
            """;
        surface.Apply(json);
        var view = new A2UiView { Surface = surface };
        view.ActionRequested += (_, e) => { if (e.Name == "confirm") Feedback.ShowMessage("宿主收到 confirm", Tone.Success); };
        Example("A2UI · 原生渲染", view, json);
        Example("AG-UI · 运行事件", Action("打开组合示例", OpenPreview, ButtonKind.Primary, Glyph.Play),
            """{"type":"RUN_STARTED","threadId":"gallery","runId":"demo"}""");
    }
}
