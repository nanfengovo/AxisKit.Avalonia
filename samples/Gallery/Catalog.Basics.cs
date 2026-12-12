using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Controls.Templates;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Data;
using AxisKit.Avalonia.Forms;
using AxisKit.Avalonia.Scene;
using AxisKit.Core;
using AxisKit.Core.Scene;

namespace Gallery;

public partial class CatalogView
{
    private static readonly double[] Curve = [12, 16, 13, 22, 29, 25, 16, 12, 14, 28, 34, 26, 24, 20, 23, 18];

    private void Overview()
    {
        var grid = new UniformGrid { Columns = 3, Margin = new Thickness(-7) };
        grid.SizeChanged += (_, args) => grid.Columns = args.NewSize.Width < 780 ? 2 : 3;
        void Tile(string key, Control specimen)
        {
            var page = _pages.Single(p => p.Key == key);
            var open = Action("", () => Navigate(key), ButtonKind.Text, Glyph.ArrowRight);
            open.Classes.Add("icon-only");
            global::Avalonia.Automation.AutomationProperties.SetName(open, "查看" + page.Name);
            ToolTip.SetTip(open, "查看" + page.Name);
            open.Padding = new Thickness(5);
            open.Size = ControlSize.Small;
            var stage = new Border { Height = 124, CornerRadius = new CornerRadius(6), ClipToBounds = true, Child = specimen };
            stage.Bind(Border.BackgroundProperty, stage.GetResourceObservable("AxisSubtle"));
            stage.Cursor = new global::Avalonia.Input.Cursor(global::Avalonia.Input.StandardCursorType.Hand);
            stage.PointerReleased += (_, e) => { if (!e.Handled) Navigate(key); };
            grid.Children.Add(new SurfaceCard
            {
                Title = page.Name,
                Extra = open,
                Margin = new Thickness(7),
                Content = Stack(false, stage, Muted(page.Alias))
            });
        }
        static Control Center(Control visual)
        {
            visual.HorizontalAlignment = HorizontalAlignment.Center;
            visual.VerticalAlignment = VerticalAlignment.Center;
            return visual;
        }
        Tile("table", Center(Mini(Stack(false,
            Stack(true, Muted("文件名称                 状态"), Muted("类型")),
            Stack(true, new LineIcon { NameKey = Glyph.Layers }, new TextBlock { Text = "图标集" }, Badge("已发布", Tone.Success), Muted("SVG")),
            Stack(true, new LineIcon { NameKey = Glyph.Table }, new TextBlock { Text = "字段表" }, Badge("审核中", Tone.Warning), Muted("CSV"))))));
        Tile("form", Center(Mini(Stack(false, new TextBlock { Text = "项目名称   *", FontWeight = FontWeight.Medium },
            new Input { Text = "设计系统", Width = 190, Prefix = new LineIcon { NameKey = Glyph.Edit } }))));
        Tile("agent", Center(Mini(Stack(false, Stack(true, new LineIcon { NameKey = Glyph.Spark }, new TextBlock { Text = "路线耗时" }, Badge("预计", Tone.Warning)),
            Stack(true, new TextBlock { Text = "42 s    →    27 s", FontWeight = FontWeight.SemiBold, FontSize = 18 }, Badge("−35.7%", Tone.Success))))));
        Tile("chat", Center(Mini(Stack(false, Stack(true, new LineIcon { NameKey = Glyph.Chat },
            new TextBlock { Text = "空间助手", FontWeight = FontWeight.SemiBold }, Badge("Skill", Tone.Success)),
            new TextBlock { Text = "建议路线预计节省 15 秒。" }, Muted("MCP  ·  A2A  ·  AG-UI")))));
        Tile("messages", Center(Mini(Stack(false, Stack(true, new LineIcon { NameKey = Glyph.Chat }, Muted("置顶 · 今天")),
            new TextBlock { Text = "对比路线耗时" }, Muted("review.md   ·   2 KB")))));
        Tile("tools", Center(Mini(Stack(false, Stack(true, new LineIcon { NameKey = Glyph.Settings },
            new TextBlock { Text = "Atlas" }, Badge("可用", Tone.Success)), Muted("MCP   /   3 个工具")))));
        Tile("team", Center(Mini(Stack(false, Stack(true, new Avatar { Content = "A" }, new LineIcon { NameKey = Glyph.ArrowRight },
            new Avatar { Content = "B" }), Muted("已委派   ·   路线复核")))));
        Tile("spatial", new SceneViewport { Scene = SceneSamples.Workshop(), Height = 122 });
        Tile("diagnostics", Center(Mini(Stack(false, Stack(true, new LineIcon { NameKey = Glyph.Pulse },
            new TextBlock { Text = "run-042" }, Badge("完成", Tone.Success)), Muted("8 个事件   ·   6.1 s")))));
        Tile("prompts", Center(Mini(Stack(false, Muted("模板    /    版本 2"), new TextBlock { Text = "请核对 {{对象}} 的路线" },
            Badge("对象   V-01", Tone.Neutral)))));
        Tile("scene", new SceneViewport { Scene = SceneSamples.Workshop() });
        Tile("overlay", Center(Mini(Stack(false, new TextBlock { Text = "保存这次修改？", FontWeight = FontWeight.SemiBold },
            Stack(true, Action("取消"), Action("保存", null, ButtonKind.Primary, Glyph.Check))))));
        Tile("status", new TrendPlot { Values = Curve, Unit = "ms", Margin = new Thickness(10) });
        Tile("nav", Center(new Breadcrumb { ItemsSource = new[] { "首页", "项目", "设置" } }));
        Tile("design", Center(Stack(true, new[] { "Action", "Success", "Warning", "Error" }.Select(token =>
        {
            var patch = new Border { Width = 32, Height = 38, CornerRadius = new CornerRadius(6) };
            patch.Bind(Border.BackgroundProperty, patch.GetResourceObservable("Axis" + token));
            return patch;
        }).ToArray())));
        Tile("flow", Center(Stack(false, Stack(true, Badge("已完成", Tone.Success), Muted("读取数据")),
            Stack(true, Badge("进行中", Tone.Warning), Muted("校验字段")))));
        Tile("button", Center(Stack(true, Action("新建", () => Navigate("button"), ButtonKind.Primary, Glyph.Plus),
            Action("更多", () => Navigate("button")))));
        Tile("input", Center(new Input { Width = 176, Prefix = new LineIcon { NameKey = Glyph.Search }, Placeholder = "试着输入文字" }));
        Tile("select", Center(new Segmented { ItemsSource = new[] { "日", "周", "月" }, SelectedIndex = 1, Width = 176 }));
        Tile("layout", Center(Stack(true, new Avatar { Content = "AK" }, new Avatar { Content = "林", Diameter = 44 }, new Avatar { Content = new LineIcon { NameKey = Glyph.Cube } })));
        Tile("message", Center(Action("显示通知", () => Feedback.ShowMessage("已保存设置", Tone.Success), ButtonKind.Subtle, Glyph.Check)));
        Tile("icon", Center(Stack(true, new LineIcon { NameKey = Glyph.Sun }, new LineIcon { NameKey = Glyph.Cube }, new LineIcon { NameKey = Glyph.Pulse }, new LineIcon { NameKey = Glyph.Layers })));
        Examples.Children.Add(grid);
    }

    private static Border Mini(Control content)
    {
        var panel = new Border { Child = content, CornerRadius = new CornerRadius(8), Padding = new Thickness(12),
            BorderThickness = new Thickness(1), IsHitTestVisible = false };
        panel.Bind(Border.BackgroundProperty, panel.GetResourceObservable("AxisPanel"));
        panel.Bind(Border.BorderBrushProperty, panel.GetResourceObservable("AxisStroke"));
        panel.Bind(Border.BoxShadowProperty, panel.GetResourceObservable("AxisSurfaceShadow"));
        return panel;
    }

    private static StatusBadge Badge(string label, Tone tone) => new() { Content = label, Tone = tone };

    private void Buttons()
    {
        var actions = new WrapPanel();
        foreach (var (text, kind) in new[] { ("主操作", ButtonKind.Primary), ("标准按钮", ButtonKind.Default), ("次要操作", ButtonKind.Subtle), ("文字按钮", ButtonKind.Text), ("危险操作", ButtonKind.Danger) })
        {
            var button = Action(text, () => Feedback.ShowMessage($"点击了{text}", Tone.Info), kind);
            button.Margin = new Thickness(0, 0, 12, 4);
            actions.Children.Add(button);
        }
        Example("按钮类型", actions, """<c:ActionButton Kind="Primary" Content="主操作" />""");
        var busy = Action("提交", null, ButtonKind.Primary, Glyph.Send);
        busy.Click += async (_, _) =>
        {
            busy.IsBusy = true;
            await Task.Delay(1400);
            busy.IsBusy = false;
            if (busy.IsLoaded) Feedback.ShowMessage("已完成", Tone.Success);
        };
        Example("图标、加载与禁用", Stack(true, busy, Action("复制", () => Copy("<c:ActionButton />"), ButtonKind.Default, Glyph.Copy),
            new ActionButton { Content = "不可用", IsEnabled = false }),
            """<c:ActionButton Kind="Primary" Icon="Send" IsBusy="{Binding IsSending}" Content="提交" />""");
        Example("三种尺寸", Stack(true, Enum.GetValues<ControlSize>().Select(s =>
            new ActionButton { Size = s, Content = s.ToString(), Icon = Glyph.Plus, Kind = ButtonKind.Subtle }).ToArray()),
            """<c:ActionButton Size="Large" Icon="Plus" Kind="Subtle" Content="Large" />""");
    }

    private void Icons()
    {
        var grid = new UniformGrid { Columns = 5 };
        foreach (var icon in Enum.GetValues<Glyph>().Skip(1))
        {
            var button = new Button
            {
                Content = Stack(false, new LineIcon { NameKey = icon, Width = 23, Height = 23, HorizontalAlignment = HorizontalAlignment.Center }, Muted(icon.ToString())),
                Margin = new Thickness(4),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                Height = 78
            };
            button.Click += (_, _) => Copy($"<c:LineIcon NameKey=\"{icon}\" />");
            grid.Children.Add(button);
        }
        Example("线性图标", grid, """<c:LineIcon NameKey="Cube" Width="24" Height="24" />""");
    }

    private void Foundations()
    {
        var palette = new UniformGrid { Columns = 5 };
        palette.SizeChanged += (_, e) => palette.Columns = e.NewSize.Width < 650 ? 3 : 5;
        foreach (var name in new[] { "Action", "Info", "Success", "Warning", "Error", "Canvas", "Panel", "Stroke", "Text", "Muted" })
        {
            var swatch = new Border { Height = 56, CornerRadius = new CornerRadius(7), BorderThickness = new Thickness(1) };
            swatch.Bind(Border.BorderBrushProperty, swatch.GetResourceObservable("AxisFieldStroke"));
            string Hex(ThemeVariant variant)
            {
                if (this.TryFindResource("Axis" + name, variant, out var value) && value is ISolidColorBrush brush)
                    return $"#{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}";
                return "—";
            }
            swatch.Bind(Border.BackgroundProperty, swatch.GetResourceObservable("Axis" + name));
            var item = Stack(false, swatch, new TextBlock { Text = "Axis" + name, FontWeight = FontWeight.SemiBold },
                Muted("浅   " + Hex(ThemeVariant.Light)), Muted("深   " + Hex(ThemeVariant.Dark)));
            item.Spacing = 5;
            item.Margin = new Thickness(6);
            palette.Children.Add(item);
        }
        Example("语义色板", palette, """<Border Background="{DynamicResource AxisInfoFill}" />""");
        Example("文字层级与留白", Stack(false, new TextBlock { Text = "页面标题  26", FontSize = 26, FontWeight = FontWeight.SemiBold },
            new TextBlock { Text = "区域标题  15", Classes = { "axis-heading" } }, new TextBlock { Text = "正文  13    使用系统字体，保持清晰的文本层级。" },
            Muted("辅助文字  12    基线 4  ·  控件间距 8  ·  组间距 12  ·  内边距 16  ·  面板圆角 12")),
            """<TextBlock Classes="axis-heading" Text="区域标题" />""");
    }

    private void Cards()
    {
        var plots = new[] { Curve, new double[] { 14, 18, 25, 28, 12, 17, 25, 29, 21, 33, 31, 23, 18, 27, 22, 16 } };
        int batch = 0;
        var plot = new TrendPlot { Values = plots[0], Height = 118, Unit = "ms" };
        var last = new TextBlock { Text = "18 ms", FontWeight = FontWeight.SemiBold, FontSize = 23 };
        var output = Muted("样本 01   ·   16 次测量");
        void Refresh()
        {
            batch = 1 - batch;
            plot.Values = plots[batch];
            last.Text = $"{plot.Values[^1]} ms";
            output.Text = $"样本 {batch + 1:00}   ·   {plot.Values.Count} 次测量";
        }
        var chart = new SurfaceCard
        {
            Title = "预览生成耗时", Extra = Action("切换样本", Refresh, ButtonKind.Text, Glyph.Refresh),
            Content = Stack(false, Stack(true, last, Badge("本地", Tone.Neutral)), plot, output)
        };
        var team = new SurfaceCard
        {
            Title = "协作成员", Extra = Badge("3 人", Tone.Info),
            Content = Stack(false,
                Stack(true, new Avatar { Content = "林" }, Stack(false, new TextBlock { Text = "林晓" }, Muted("设计规范   ·   负责人"))),
                Stack(true, new Avatar { Content = "沈" }, Stack(false, new TextBlock { Text = "沈言" }, Muted("图标与组件   ·   编辑"))),
                Stack(true, new Avatar { Content = "陈" }, Stack(false, new TextBlock { Text = "陈星" }, Muted("可访问性   ·   审阅"))))
        };
        var columns = new Grid { ColumnDefinitions = new ColumnDefinitions("1.5*,*"), ColumnSpacing = 14 };
        Grid.SetColumn(team, 1);
        columns.Children.Add(chart);
        columns.Children.Add(team);
        Example("标题与附加操作", columns, """<c:SurfaceCard Title="预览生成耗时"><c:TrendPlot Values="{Binding Samples}" /></c:SurfaceCard>""");
        Example("头像与图形", Stack(true, new Avatar { Content = "U", Diameter = 28 }, new Avatar { Content = "AK" }, new Avatar { Content = new LineIcon { NameKey = Glyph.Layers }, Diameter = 52 }),
            """<c:Avatar Diameter="36" Content="AK" />""");
    }

    private void NavigationPreview()
    {
        var items = new[] { new NavItem("inbox", "收件箱", Alias: "12"), new NavItem("sent", "已发送", Alias: "24"), new NavItem("archive", "归档", Alias: "86") };
        var model = new NavigationState(items, "inbox");
        var menu = new NavMenu { Model = model, Width = 178, Margin = new Thickness(8), VerticalAlignment = VerticalAlignment.Center };
        menu.ItemTemplate = new FuncDataTemplate<NavRow>((row, _) =>
        {
            var icon = row?.Item.Key switch { "sent" => Glyph.Send, "archive" => Glyph.Layers, _ => Glyph.Bell };
            var content = new Grid { ColumnDefinitions = new ColumnDefinitions("24,*,Auto") };
            var label = new TextBlock { Text = row?.Title };
            var count = Muted(row?.Alias ?? "");
            Grid.SetColumn(label, 1);
            Grid.SetColumn(count, 2);
            content.Children.Add(new LineIcon { NameKey = icon, Width = 16, Height = 16, HorizontalAlignment = HorizontalAlignment.Left });
            content.Children.Add(label);
            content.Children.Add(count);
            return new Border { Classes = { "item" }, Child = content, Padding = new Thickness(12, 9), CornerRadius = new CornerRadius(7) };
        });
        var detail = new StackPanel { Spacing = 10, Margin = new Thickness(20) };
        void ShowMailbox()
        {
            var selected = items.Single(i => i.Key == model.SelectedKey);
            detail.Children.Clear();
            detail.Children.Add(Stack(true, new TextBlock { Text = selected.Title, Classes = { "axis-heading" } }, Badge(selected.Alias + " 封", Tone.Neutral)));
            var messages = selected.Key switch
            {
                "sent" => new[] { "已发送本周更新", "图标资源使用指南", "项目排期变更" },
                "archive" => new[] { "上月版本说明", "已归档的评审记录", "主题切换提案" },
                _ => new[] { "组件库设计评审", "季度路线图已更新", "邀请你加入设计工作区" }
            };
            foreach (var text in messages)
                detail.Children.Add(Stack(true, new LineIcon { NameKey = Glyph.Chat, Width = 15, Height = 15 }, Muted(text)));
        }
        model.Changed += (_, _) => ShowMailbox();
        ShowMailbox();
        var content = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        var rail = new Border { Child = menu, CornerRadius = new CornerRadius(8) };
        rail.Bind(Border.BackgroundProperty, rail.GetResourceObservable("AxisSubtle"));
        Grid.SetColumn(detail, 1);
        content.Children.Add(rail);
        content.Children.Add(detail);
        Example("侧边导航", content, """var menu = new NavMenu { Model = new NavigationState([new("inbox", "收件箱")], "inbox") };""");
        var crumb = new Breadcrumb { ItemsSource = new[] { "首页", "组件", "导航" } };
        crumb.Invoked += (_, s) => Feedback.ShowMessage(s, Tone.Info);
        Example("面包屑", crumb, """<c:Breadcrumb ItemsSource="{Binding PathSegments}" />""");
    }
}
