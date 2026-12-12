using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using AxisKit.Avalonia.Controls;
using AxisKit.Core;

namespace Gallery;

public partial class CatalogView : UserControl
{
    private sealed record Page(string Key, string Name, string Alias, string Group, string Description, Action Render);
    private readonly Page[] _pages;
    private readonly NavigationState _state;
    private string? _shown;

    public CatalogView()
    {
        InitializeComponent();
        SearchKey.Text = OperatingSystem.IsMacOS() ? "⌘ K" : "Ctrl K";
        Release.Text = "v" + typeof(ActionButton).Assembly.GetName().Version?.ToString(3);
        _pages = [
            new("home","工作台","Dashboard","","在场景里核对 Agent 建议的对象，查看每次选择产生的事件。",Dashboard),
            new("all","组件总览","Overview","","按使用场景浏览控件。选择分类即可试用组件、查看用法与复制代码。",Overview),
            new("button","按钮","Button","通用","将同一组操作按优先级排列。忙碌时保留原始文字，阻止重复触发。",Buttons),
            new("icon","图标","Icon","通用","以 24 单位网格绘制的矢量线条，支持自定义路径。点击图标复制用法。",Icons),
            new("design","设计规范","Foundations","通用","语义颜色、排版与尺寸。切换明暗模式可以实时对照同一组资源。",Foundations),
            new("layout","卡片与布局","Card","布局与导航","面板支持标题、额外操作和任意内容。使用原生 Grid 和 StackPanel 编排布局。",Cards),
            new("nav","导航","Navigation","布局与导航","菜单、面包屑与分段选择共享页面状态。方向键可移动菜单选项。",NavigationPreview),
            new("input","输入框","Input","数据录入","原生文本编辑，支持前后缀、清空、密码显隐和数值范围。",Inputs),
            new("select","选择器","Select","数据录入","选择少量互斥选项时使用分段控件，长列表支持键盘搜索。",Choices),
            new("form","表单","Form","数据录入","标签、帮助与错误提示在同一个字段中组合。试着提交空值。",Form),
            new("table","表格与分页","Table","数据展示","输入关键词、选择行或点击列标题排序。表格状态与分页逻辑可以脱离界面独立使用。",Table),
            new("status","状态与指标","Display","数据展示","用文字、色彩和单位表达状态。图表横轴采用样本序号。",Display),
            new("flow","步骤与日志","Timeline","数据展示","按事件顺序查看步骤，选中一条日志即可复制详情。",Flow),
            new("message","提示与空态","Feedback","反馈","短提示用于告知操作结果。需要用户持续关注的内容请保留在页面内。",Messages),
            new("overlay","对话框与抽屉","Overlay","反馈","在当前窗口中确认决定或编辑少量信息。按 Esc 取消。",Overlays),
            new("scene","三维视口","3D","扩展","拖动旋转，滚轮缩放，Home 复位。合成几何数据使用正交投影。",Scene),
            new("agent","Agent 工具","AG-UI · A2UI","扩展","核对工具参数，决定是否授权，再查看工具返回的结果。",Agents)
        ];
        _state = new(_pages.Select(p => new NavItem(p.Key, p.Name, p.Group, p.Alias)), "home");
        Navigation.ItemTemplate = new FuncDataTemplate<NavRow>((row, _) => row == null ? null : MenuRow(row));
        Navigation.Model = _state;
        Collapse.Click += (_, _) => Rail.IsVisible = !Rail.IsVisible;
        Explore.Click += (_, _) => Navigate("all");
        KeyDown += (_, e) =>
        {
            bool desktopKey = e.Key == Key.K && e.KeyModifiers is KeyModifiers.Meta or KeyModifiers.Control;
            bool browserKey = OperatingSystem.IsBrowser() && e.Key == Key.OemQuestion
                && e.KeyModifiers == KeyModifiers.None && e.Source is not TextBox;
            if (!desktopKey && !browserKey) return;
            Rail.IsVisible = true;
            Filter.Focus();
            Filter.SelectAll();
            e.Handled = true;
        };
        _state.Changed += (_, _) => ShowPage(_state.SelectedKey!);
        Filter.TextChanged += (_, _) =>
        {
            KeyCap.IsVisible = string.IsNullOrEmpty(Filter.Text);
            _state.Filter(Filter.Text);
            NoMatch.IsVisible = _state.Visible.Count == 0;
        };
        Filter.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && _state.Visible.Count > 0)
                _state.Select(_state.Visible[0].Item.Key);
            if (e.Key == Key.Escape) Filter.Text = null;
        };
        Home.Click += (_, _) => Navigate("all");
        Rules.Click += (_, _) => Navigate("design");
        if (OperatingSystem.IsBrowser())
        {
            Demo.Content = "工作台";
            Demo.Icon = Glyph.Cube;
            SearchKey.Text = "/";
            ToolTip.SetTip(Filter, "按 / 搜索组件");
        }
        Demo.Click += (_, _) => OpenPreview();
        ThemeSwitch.Click += (_, _) => Application.Current!.RequestedThemeVariant =
            ActualThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark;
        ActualThemeVariantChanged += (_, _) => ThemeSwitch.Icon = ActualThemeVariant == ThemeVariant.Dark ? Glyph.Sun : Glyph.Moon;
        ShowPage("home");
    }

    public event EventHandler? PreviewRequested;

    private void OpenPreview()
    {
        if (PreviewRequested == null) Navigate("home");
        else PreviewRequested.Invoke(this, EventArgs.Empty);
    }

    private void Dashboard() => Examples.Children.Add(new Workspace());

    private static StackPanel MenuRow(NavRow row)
    {
        var glyph = row.Item.Key switch
        {
            "home" => Glyph.Panel, "all" => Glyph.Grid, "button" => Glyph.Cursor,
            "icon" => Glyph.Sun, "design" => Glyph.Layers, "layout" => Glyph.Panel,
            "nav" => Glyph.Compass, "input" => Glyph.Input, "select" => Glyph.List,
            "form" => Glyph.Edit, "table" => Glyph.Table, "status" => Glyph.Bars,
            "flow" => Glyph.Pulse, "message" => Glyph.Bell, "overlay" => Glyph.Chat,
            "scene" => Glyph.Cube, "agent" => Glyph.Spark, _ => Glyph.Grid
        };
        var label = new TextBlock { Text = row.Title, VerticalAlignment = VerticalAlignment.Center };
        var icon = new LineIcon { NameKey = glyph, Width = 16, Height = 16 };
        icon.Bind(LineIcon.ForegroundProperty, icon.GetResourceObservable("AxisMuted"));
        var body = Stack(true, icon, label);
        body.Spacing = 10;
        var item = new Border { Classes = { "item" }, Padding = new Thickness(10, 6), CornerRadius = new CornerRadius(7), Child = body };
        var panel = new StackPanel();
        if (row.ShowGroup)
            panel.Children.Add(new TextBlock { Classes = { "axis-muted" }, Text = row.Group, Margin = new Thickness(10, 9, 0, 3) });
        panel.Children.Add(item);
        return panel;
    }

    public void Navigate(string page)
    {
        Filter.Text = null;
        _state.Select(page);
    }

    private void ShowPage(string key)
    {
        if (_shown == key) return;
        _shown = key;
        var page = _pages.Single(p => p.Key == key);
        PageTitle.Text = page.Name;
        Explore.IsVisible = key == "home";
        EnglishTitle.Text = page.Alias;
        PathText.Text = page.Group.Length == 0 ? $"展厅    /    {page.Name}" : $"组件库    /    {page.Group}    /    {page.Name}";
        Lead.Text = page.Description;
        Rules.Kind = key == "design" ? ButtonKind.Subtle : ButtonKind.Text;
        Home.Kind = key is "design" or "home" ? ButtonKind.Text : ButtonKind.Subtle;
        Examples.Children.Clear();
        page.Render();
        Scroll.ScrollToHome();
    }

    private static ActionButton Action(string text, Action? run = null, ButtonKind kind = ButtonKind.Default, Glyph icon = Glyph.None)
    {
        var button = new ActionButton { Content = text, Kind = kind, Icon = icon };
        if (run != null) button.Click += (_, _) => run();
        return button;
    }

    private static StackPanel Stack(bool horizontal, params Control[] children)
    {
        var stack = new StackPanel { Orientation = horizontal ? Orientation.Horizontal : Orientation.Vertical, Spacing = 12 };
        foreach (var child in children) stack.Children.Add(child);
        return stack;
    }

    private static TextBlock Muted(string text) => new() { Text = text, Classes = { "axis-muted" }, TextWrapping = TextWrapping.Wrap };

    private async void Copy(string text)
    {
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard == null) throw new InvalidOperationException();
            await clipboard.SetTextAsync(text);
            Feedback.ShowMessage("已复制示例代码", Tone.Success);
        }
        catch (Exception) { Feedback.ShowMessage("剪贴板当前不可用", Tone.Warning); }
    }

    private void Example(string title, Control demo, string snippet)
    {
        var source = new SelectableTextBlock { Text = snippet, FontFamily = "Menlo, Consolas, monospace", FontSize = 12, LineHeight = 20, TextWrapping = TextWrapping.Wrap };
        var code = new Border { Child = source, Padding = new Thickness(16), CornerRadius = new CornerRadius(6), IsVisible = false };
        code.Bind(BackgroundProperty, code.GetResourceObservable("AxisSubtle"));
        var toggle = Action("代码", () => code.IsVisible = !code.IsVisible, ButtonKind.Text, Glyph.Code);
        var copy = Action("复制", () => Copy(snippet), ButtonKind.Text, Glyph.Copy);
        toggle.Size = copy.Size = ControlSize.Small;
        Examples.Children.Add(new SurfaceCard
        {
            Title = title,
            Padding = new Thickness(20),
            Extra = Stack(true, toggle, copy),
            Content = Stack(false, demo, code)
        });
    }
}
