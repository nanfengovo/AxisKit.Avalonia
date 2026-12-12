using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Forms;
using AxisKit.Core;

namespace Gallery;

public partial class CatalogView
{
    private bool _collapsed, _compact;
    private int _accent;
    private readonly List<string> _tabs = [];
    private readonly Dictionary<string, (Control[] Children, Vector Offset)> _pagesByTab = [];
    private static readonly (string Label, string Light, string Dark)[] Palettes =
    [
        ("石墨", "#171717", "#EDEDED"), ("靛青", "#4338CA", "#B8B8FF"),
        ("翡翠", "#047857", "#6EE7B7"), ("琥珀", "#92400E", "#FBC573"), ("紫罗兰", "#6D28D9", "#D3B9FF")
    ];

    private void SetupShell()
    {
        var expandedWidth = Rail.Width;
        Collapse.Click += (_, _) =>
        {
            _collapsed = !_collapsed;
            Rail.Width = _collapsed ? 64 : expandedWidth;
            Rail.Padding = _collapsed ? new Thickness(9, 14, 9, 0) : new Thickness(14, 18, 14, 0);
            Filter.Text = null;
            Filter.IsVisible = !_collapsed;
            QuickFind.IsVisible = _collapsed;
            QuickFind.HorizontalAlignment = HorizontalAlignment.Center;
            Navigation.ItemTemplate = new FuncDataTemplate<NavRow>((row, _) => row == null ? null : MenuRow(row));
            if (Navigation.SelectedIndex >= 0) Navigation.ScrollIntoView(Navigation.SelectedIndex);
        };
        TabScroll.PointerWheelChanged += (_, e) =>
        {
            if (e.Delta.Y == 0 || TabScroll.Extent.Width <= TabScroll.Viewport.Width) return;
            TabScroll.Offset = new Vector(TabScroll.Offset.X - e.Delta.Y * 56, 0);
            e.Handled = true;
        };
        QuickFind.Click += (_, _) => OpenCommands();
        Preferences.Click += (_, _) => Customize();
        Palette.Closed += (_, _) => Shell.IsEnabled = true;
        Palette.Invoked += (_, key) =>
        {
            if (key == "theme") SwitchTheme();
            else if (key == "settings") Customize();
            else Navigate(key);
        };
    }

    private void SwitchTheme() => Application.Current!.RequestedThemeVariant =
        ActualThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark;

    internal void OpenCommands()
    {
        if (Feedback.IsPromptOpen || Palette.IsVisible) return;
        var commands = _pages.Select(p => new NavItem(p.Key, p.Name, p.Group, p.Alias))
            .Append(new("theme", "切换明暗主题", Alias: "Theme"))
            .Append(new("settings", "主题与密度", Alias: "Preferences"));
        Feedback.ClearMessages();
        Palette.Open(commands);
        Shell.IsEnabled = false;
    }

    private void UpdateTabs()
    {
        Tabs.Children.Clear();
        foreach (var key in _tabs)
        {
            var page = _pages.Single(p => p.Key == key);
            var tab = Action(page.Name, () => Navigate(key), ButtonKind.Text, key == "home" ? Glyph.Panel : Glyph.None);
            tab.Size = ControlSize.Small;
            var row = Stack(true, tab);
            row.Spacing = 0;
            if (key != "home")
            {
                var close = Action("", () =>
                {
                    var index = _tabs.IndexOf(key);
                    _tabs.Remove(key);
                    _pagesByTab.Remove(key);
                    if (key == _shown) Navigate(_tabs[Math.Max(0, index - 1)]);
                    else UpdateTabs();
                }, ButtonKind.Text, Glyph.Close);
                close.Classes.Add("icon-only");
                close.Padding = new Thickness(3);
                close.MinHeight = 24;
                AutomationProperties.SetName(close, "关闭" + page.Name);
                ToolTip.SetTip(close, "关闭页签");
                row.Children.Add(close);
            }
            var holder = new Border { Child = row, CornerRadius = new CornerRadius(6), Padding = new Thickness(0, 0, 3, 0) };
            if (key == _shown)
            {
                holder.Bind(BackgroundProperty, holder.GetResourceObservable("AxisInfoFill"));
                tab.Bind(ForegroundProperty, tab.GetResourceObservable("AxisBrand"));
                tab.FontWeight = FontWeight.SemiBold;
                holder.Loaded += (_, _) => holder.BringIntoView();
            }
            Tabs.Children.Add(holder);
        }
    }

    private async void Customize()
    {
        if (Feedback.IsPromptOpen) return;
        var old = (_accent, _compact);
        var group = new StackPanel { Spacing = 8 };
        var options = new List<ActionButton>();
        for (var i = 0; i < Palettes.Length; i++)
        {
            var index = i;
            var choice = Action("", () =>
            {
                foreach (var item in options) item.Icon = Glyph.None;
                options[index].Icon = Glyph.Check;
                SetAppearance(index, _compact);
            });
            choice.HorizontalAlignment = HorizontalAlignment.Stretch;
            if (_accent == index) choice.Icon = Glyph.Check;
            choice.Content = Stack(true,
                new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7),
                    Background = Brush.Parse(ActualThemeVariant == ThemeVariant.Dark ? Palettes[i].Dark : Palettes[i].Light) },
                new TextBlock { Text = Palettes[i].Label });
            options.Add(choice);
            group.Children.Add(choice);
        }
        var density = new Segmented { ItemsSource = new[] { "舒适", "紧凑" }, SelectedIndex = _compact ? 1 : 0 };
        density.SelectionChanged += (_, _) => SetAppearance(_accent, density.SelectedIndex == 1);
        var panel = Stack(false, Muted("强调色"), group, Muted("界面密度"), density,
            Muted("本次展厅会话中生效。状态标记保留独立的语义颜色。"));
        if (!await Feedback.ShowDrawerAsync("主题与密度", panel, "应用", "取消"))
            SetAppearance(old._accent, old._compact);
    }

    private void SetAppearance(int index, bool compact)
    {
        (_accent, _compact) = (index, compact);
        foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            var color = Color.Parse(variant == ThemeVariant.Dark ? Palettes[index].Dark : Palettes[index].Light);
            var brush = new SolidColorBrush(color);
            var colors = new ResourceDictionary();
            if (index != 0)
            {
                colors["AxisAction"] = colors["AxisBrand"] = brush;
                colors["AxisActionHover"] = new SolidColorBrush(color, .91);
                colors["AxisActionPressed"] = new SolidColorBrush(color, .81);
                colors["AxisInfoFill"] = new SolidColorBrush(color, .12);
            }
            Resources.ThemeDictionaries[variant] = colors;
        }
        Resources["AxisInset"] = new Thickness(compact ? 12 : 16);
        PageBody.Margin = compact ? new Thickness(16, 14) : new Thickness(26, 20, 26, 26);
        PageBody.Spacing = compact ? 12 : 20;
        Examples.Spacing = compact ? 10 : 16;
        Classes.Set("compact", compact);
    }
}
