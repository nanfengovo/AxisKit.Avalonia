using Avalonia;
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
            var confirm = panel.FindControl<ActionButton>("Confirm")!;
            var restart = panel.FindControl<ActionButton>("Restart")!;
            static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            void Shortcut()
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
            Assert.False(confirm.IsEnabled);
            Assert.Equal("确认核对", confirm.Content);
            Click(confirm);
            Assert.Null(scene.SelectedTarget);
            Assert.Equal("V-01", scene.SuggestedTarget?.Id);
            Press(PhysicalKey.PageDown);
            Assert.Equal("待确认", state.Content);
            Press(PhysicalKey.PageDown);
            Assert.Equal(SceneObjectKind.Marker, scene.SelectedTarget?.Kind);
            Assert.Equal("待核对", state.Content);
            Assert.False(confirm.IsEnabled);
            Click(confirm);
            Assert.Empty(journal.Snapshot("RUN_FINISHED"));
            Press(PhysicalKey.Escape);
            Assert.Null(scene.SelectedTarget);
            Assert.False(confirm.IsEnabled);
            Shortcut();
            Shortcut();
            Assert.Equal("待确认", state.Content);
            Assert.True(confirm.IsEnabled);
            Assert.Empty(journal.Snapshot("RUN_FINISHED"));
            var frame = scene.Scene!;
            scene.Scene = frame with { Vehicles = [] };
            Assert.False(confirm.IsEnabled);
            Click(confirm);
            Assert.Empty(journal.Snapshot("RUN_FINISHED"));
            scene.Scene = frame;
            Assert.False(confirm.IsEnabled);
            Shortcut();
            Click(confirm);
            Click(confirm);
            Assert.Equal("已核对", state.Content);
            Assert.Single(journal.Snapshot("RUN_FINISHED"));
            Assert.False(confirm.IsEnabled);
            Click(restart);
            Assert.Null(scene.SelectedTarget);
            window.UpdateLayout();
            var point = cancel.TranslatePoint(new Point(cancel.Bounds.Width / 2, cancel.Bounds.Height / 2), window)!.Value;
            for (var click = 0; click < 2; click++)
            {
                window.MouseMove(point);
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                window.UpdateLayout();
            }
            Assert.True(restart.IsVisible);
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
            var palette = window.Catalog.FindControl<CommandPalette>("Palette")!;
            var search = palette.FindControl<AxisKit.Avalonia.Forms.Input>("Query")!;
            window.KeyPressQwerty(PhysicalKey.K, RawInputModifiers.Control);
            window.KeyReleaseQwerty(PhysicalKey.K, RawInputModifiers.Control);
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            Assert.True(palette.IsVisible);
            Assert.True(search.IsKeyboardFocusWithin);
            search.Text = "Table";
            Dispatcher.UIThread.RunJobs();
            window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Assert.False(palette.IsVisible);
            Assert.Equal("表格与分页", window.Catalog.FindControl<TextBlock>("PageTitle")!.Text);
            foreach (var route in new[] { "all", "button", "icon", "layout", "nav", "input", "select", "form", "status",
                "flow", "message", "overlay", "scene", "agent", "chat", "messages", "tools", "team", "spatial", "diagnostics", "prompts", "design", "home", "table" })
            {
                window.Navigate(route);
                window.UpdateLayout();
                Assert.True(window.Catalog.FindControl<StackPanel>("Examples")!.Children.Count > 0);
            }
            var table = window.GetVisualDescendants().OfType<DataTable>().First();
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
