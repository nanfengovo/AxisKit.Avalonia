using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Controls;
using AxisKit.Core;

namespace AxisKit.Tests;

public class NavigationTests
{
    [Fact]
    public void FilterDoesNotReassignHiddenSelections()
    {
        var model = new NavigationState([new("a", "按钮", "通用", "Button"), new("b", "图标", "通用", "Icon")], "a");
        model.Filter("icon");
        Assert.True(model.Visible.Single().ShowGroup);
        Assert.Equal("a", model.SelectedKey);
        Assert.Throws<ArgumentException>(() => model.Select("missing"));
        Assert.Throws<ArgumentException>(() => new NavigationState([new("a", "1"), new("a", "2")]));
    }

    [AvaloniaFact]
    public void NativeSelectionAndBusyStateFollowModel()
    {
        var model = new NavigationState([new("a", "A"), new("b", "B")], "b");
        var menu = new NavMenu { Model = model };
        var button = new ActionButton { IsBusy = true, Content = "Send", Icon = Glyph.Send };
        var window = new Window { Content = new StackPanel { Children = { menu, button } }, Width = 400, Height = 320 };
        window.Show();
        Assert.False(button.IsEffectivelyEnabled);
        button.IsBusy = false;
        Assert.True(button.IsEffectivelyEnabled);
        Assert.Equal(1, menu.SelectedIndex);
        model.Filter("A");
        Assert.Equal(-1, menu.SelectedIndex);
        model.Filter("");
        Assert.Equal(1, menu.SelectedIndex);
        menu.SelectedIndex = 0;
        Assert.Equal("a", model.SelectedKey);
        window.Close();
    }

    [AvaloniaFact]
    public void BreadcrumbSeparatesAdjacentItemsOnly()
    {
        var trail = new Breadcrumb { ItemsSource = new[] { "Home", "Settings", "Theme" } };
        var window = new Window { Content = trail, Width = 360, Height = 80 };
        window.Show();
        var marks = trail.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Text == "/").ToArray();
        Assert.Equal(3, marks.Length);
        Assert.False(marks[0].IsVisible);
        Assert.True(marks[1].IsVisible && marks[2].IsVisible);
        window.Close();
    }
}
