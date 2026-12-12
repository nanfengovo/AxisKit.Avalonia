using Avalonia.Controls;
using Avalonia.Headless.XUnit;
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
}
