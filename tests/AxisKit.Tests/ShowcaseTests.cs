using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Agents;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Data;
using AxisKit.Avalonia.Forms;
using AxisKit.Avalonia.Scene;
using AxisKit.Core.Scene;
using Gallery;

namespace AxisKit.Tests;

public class ShowcaseTests
{
    [AvaloniaFact]
    public void ReviewNeedsAHumanPickThenASeparateDecision()
    {
        var panel = new Workspace();
        var window = new Window { Content = panel, Width = 970, Height = 745, Classes = { "axis" } };
        window.Show();
        try
        {
            var scene = panel.FindControl<SceneViewport>("Viewport")!;
            var state = panel.FindControl<StatusBadge>("State")!;
            var cancel = panel.FindControl<ActionButton>("Cancel")!;
            var view = panel.FindControl<A2UiView>("AgentView")!;
            var journal = panel.FindControl<TraceViewer>("Viewer")!.Journal!;
            void Respond()
            {
                window.UpdateLayout();
                view.GetVisualDescendants().OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            void Press(PhysicalKey key)
            {
                Assert.True(scene.Focus());
                window.KeyPressQwerty(key, RawInputModifiers.None);
                window.KeyReleaseQwerty(key, RawInputModifiers.None);
            }
            Assert.Null(scene.SelectedTarget);
            Assert.Equal("V-01", scene.SuggestedTarget?.Id);
            Press(PhysicalKey.PageDown);
            Assert.Equal("待确认", state.Content);
            Press(PhysicalKey.PageDown);
            Assert.Equal(SceneObjectKind.Marker, scene.SelectedTarget?.Kind);
            Assert.Equal("待核对", state.Content);
            Press(PhysicalKey.Escape);
            Assert.Null(scene.SelectedTarget);
            Respond();
            Assert.Equal("待确认", state.Content);
            Assert.Empty(journal.Snapshot("RUN_FINISHED"));
            Respond();
            Assert.Equal("已核对", state.Content);
            Assert.Single(journal.Snapshot("RUN_FINISHED"));
            Respond();
            Assert.Null(scene.SelectedTarget);
            cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal("已取消", state.Content);
            Assert.Single(journal.Snapshot("RUN_FINISHED"));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void GalleryNavigationAndFilterToolbarWorkAtMinimumWidth()
    {
        var window = new CatalogWindow { Width = 950, Height = 640, RequestedThemeVariant = ThemeVariant.Dark };
        window.Show();
        try
        {
            foreach (var route in new[] { "all", "button", "icon", "layout", "nav", "input", "select", "form", "status",
                "flow", "message", "overlay", "scene", "agent", "design", "home", "table" })
            {
                window.Navigate(route);
                window.UpdateLayout();
                Assert.True(window.FindControl<StackPanel>("Examples")!.Children.Count > 0);
            }
            var table = window.GetVisualDescendants().OfType<DataTable>().Single();
            var filter = Assert.IsType<Segmented>(table.Toolbar);
            filter.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(3, table.Source!.Pages.TotalCount);
            table.Source.Search = "SVG";
            Assert.Single(table.Source.Rows);
            window.RequestedThemeVariant = ThemeVariant.Light;
            Assert.Equal(1, filter.SelectedIndex);
            Assert.Equal("SVG", table.Source.Search);
        }
        finally { window.Close(); }
    }
}
