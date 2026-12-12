using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Data;
using AxisKit.Avalonia.Forms;
using AxisKit.Avalonia.Scene;
using AxisKit.Core;
using AxisKit.Core.Scene;

namespace Gallery;

public partial class CatalogWindow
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
            var stage = new Border { Height = 110, CornerRadius = new CornerRadius(6), ClipToBounds = true, Child = specimen };
            stage.Bind(Border.BackgroundProperty, stage.GetResourceObservable("AxisSubtle"));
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
        Tile("button", Center(Stack(true, Action("新建", () => Navigate("button"), ButtonKind.Primary, Glyph.Plus),
            Action("更多", () => Navigate("button")))));
        Tile("input", Center(new Input { Width = 176, Prefix = new LineIcon { NameKey = Glyph.Search }, Placeholder = "试着输入文字" }));
        Tile("select", Center(new Segmented { ItemsSource = new[] { "日", "周", "月" }, SelectedIndex = 1, Width = 176 }));
        Tile("layout", Center(Stack(true, new Avatar { Content = "AK" }, new Avatar { Content = "林", Diameter = 44 }, new Avatar { Content = new LineIcon { NameKey = Glyph.Cube } })));
        Tile("status", Center(Stack(true, Badge("已通过", Tone.Success), Badge("待处理", Tone.Warning))));
        Tile("message", Center(Action("显示通知", () => Feedback.ShowMessage("已保存设置", Tone.Success), ButtonKind.Subtle, Glyph.Check)));
        Tile("icon", Center(Stack(true, new LineIcon { NameKey = Glyph.Sun }, new LineIcon { NameKey = Glyph.Cube }, new LineIcon { NameKey = Glyph.Pulse }, new LineIcon { NameKey = Glyph.Layers })));
        Tile("flow", new TrendPlot { Values = Curve, Unit = "ms", Margin = new Thickness(10) });
        Tile("scene", new SceneViewport { Scene = SceneSamples.Workshop() });
        Examples.Children.Add(grid);
        var other = new WrapPanel();
        foreach (var page in _pages.Where(p => p.Key is "nav" or "form" or "table" or "overlay" or "agent"))
            other.Children.Add(Action(page.Name, () => Navigate(page.Key), ButtonKind.Text, Glyph.ArrowRight));
        Examples.Children.Add(other);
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
            Feedback.ShowMessage("已完成", Tone.Success);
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
        foreach (var name in new[] { "Action", "Info", "Success", "Warning", "Error", "Canvas", "Panel", "Stroke", "Text", "Muted" })
        {
            var swatch = new Border { Height = 56, CornerRadius = new CornerRadius(6) };
            swatch.Bind(Border.BackgroundProperty, swatch.GetResourceObservable("Axis" + name));
            var item = Stack(false, swatch, Muted("Axis" + name));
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
        var count = 0;
        var output = Muted("点击右上角的刷新按钮，更新这张卡片。");
        var card = new SurfaceCard { Title = "内容区", Extra = Action("刷新", () => output.Text = $"已刷新 {++count} 次", ButtonKind.Text, Glyph.Refresh), Content = output };
        Example("标题与附加操作", card, """<c:SurfaceCard Title="内容区"><TextBlock Text="卡片正文" /></c:SurfaceCard>""");
        Example("头像与图形", Stack(true, new Avatar { Content = "U", Diameter = 28 }, new Avatar { Content = "AK" }, new Avatar { Content = new LineIcon { NameKey = Glyph.Layers }, Diameter = 52 }),
            """<c:Avatar Diameter="36" Content="AK" />""");
    }

    private void NavigationPreview()
    {
        var model = new NavigationState([new("inbox", "收件箱"), new("sent", "已发送"), new("archive", "归档")], "inbox");
        var label = Muted("收件箱");
        model.Changed += (_, _) => label.Text = model.Visible.First(r => r.Item.Key == model.SelectedKey).Title;
        var menu = new NavMenu { Model = model, Height = 136, Width = 200, HorizontalAlignment = HorizontalAlignment.Left };
        Example("侧边导航", Stack(true, menu, label), """var menu = new NavMenu { Model = new NavigationState([new("home", "首页")], "home") };""");
        var crumb = new Breadcrumb { ItemsSource = new[] { "首页", "组件", "导航" } };
        crumb.Invoked += (_, s) => Feedback.ShowMessage(s, Tone.Info);
        Example("面包屑", crumb, """<c:Breadcrumb ItemsSource="{Binding PathSegments}" />""");
    }
}
