using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Agents;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Feedback;
using AxisKit.Avalonia.Forms;
using AxisKit.Avalonia.Scene;
using AxisKit.Core.Agents;
using AxisKit.Core.Scene;
using Gallery;

namespace AxisKit.Tests;

public sealed class VisualReviewTests
{
    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    [AvaloniaFact]
    public void GalleryResizesFieldsToTheAvailableWorkspaceAndRetainsDrafts()
    {
        var window = new CatalogWindow { Width = 1260, Height = 900 };
        window.Show();
        try
        {
            window.Navigate("form");
            window.UpdateLayout();
            var rail = window.Catalog.FindControl<Border>("Rail")!;
            var scroll = window.Catalog.FindControl<ScrollViewer>("Scroll")!;
            var collapse = window.Catalog.FindControl<ActionButton>("Collapse")!;
            var field = window.GetVisualDescendants().OfType<FormField>().First(f => f.Label == "项目名称");
            var editor = Assert.IsType<Input>(field.Content);
            editor.Text = "draft";
            Assert.Equal(220, rail.Bounds.Width);
            Assert.Equal(100, scroll.TranslatePoint(default, window.Catalog)!.Value.Y);
            Assert.Equal(FormLabelPlacement.Left, field.LabelPlacement);
            window.Catalog.Width = 950;
            window.UpdateLayout();
            Assert.Equal(FormLabelPlacement.Top, field.LabelPlacement);
            Click(collapse);
            window.UpdateLayout();
            Assert.Equal(64, rail.Bounds.Width);
            Assert.Equal(FormLabelPlacement.Left, field.LabelPlacement);
            Click(collapse);
            window.UpdateLayout();
            Assert.Equal(220, rail.Bounds.Width);
            Assert.Equal(FormLabelPlacement.Top, field.LabelPlacement);
            Assert.Same(editor, field.Content);
            Assert.Equal("draft", editor.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SpinnerKeepsTheSameButtonAndNeighborBounds()
    {
        ActionButton[] buttons = [
            new() { Content = "提交", Icon = Glyph.Send },
            new() { Content = "提交" },
            new() { Icon = Glyph.Copy, Classes = { "icon-only" } }
        ];
        var panel = new StackPanel { Orientation = global::Avalonia.Layout.Orientation.Horizontal };
        panel.Children.AddRange(buttons);
        var window = new Window { Content = panel, Width = 430, Height = 160, Classes = { "axis" } };
        window.Show();
        try
        {
            var original = buttons.Select(b => b.Bounds).ToArray();
            foreach (var button in buttons)
            {
                button.IsBusy = true;
                window.UpdateLayout();
                Assert.False(button.IsEffectivelyEnabled);
                Assert.Equal(original, buttons.Select(b => b.Bounds).ToArray());
                var spinner = Assert.Single(button.GetVisualDescendants().OfType<AxisKit.Avalonia.Controls.Spinner>(), s => s.IsEffectivelyVisible);
                Assert.Equal(new Size(14, 14), spinner.Bounds.Size);
                Assert.Empty(button.GetVisualDescendants().OfType<ProgressBar>());
                button.IsBusy = false;
                window.UpdateLayout();
                Assert.True(button.IsEffectivelyEnabled);
                Assert.Equal(original, buttons.Select(b => b.Bounds).ToArray());
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AccentPreviewRevertsOnEscapeAndNotificationsDoNotCrossPages()
    {
        var window = new CatalogWindow { RequestedThemeVariant = ThemeVariant.Light };
        window.Show();
        try
        {
            Color Brush()
            {
                Assert.True(window.Catalog.TryFindResource("AxisAction", ThemeVariant.Light, out var value));
                return Assert.IsAssignableFrom<ISolidColorBrush>(value).Color;
            }
            var initial = Brush();
            var host = window.Catalog.FindControl<FeedbackHost>("Feedback")!;
            host.ShowMessage("临时反馈");
            window.UpdateLayout();
            Assert.Single(host.GetVisualDescendants().OfType<Alert>());
            window.Navigate("button");
            window.UpdateLayout();
            Assert.Empty(host.GetVisualDescendants().OfType<Alert>());
            Click(window.Catalog.FindControl<ActionButton>("Preferences")!);
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            var swatch = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "翡翠");
            Click(swatch.GetVisualAncestors().OfType<Button>().First());
            Assert.Equal(Color.Parse("#047857"), Brush());
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            Assert.False(host.IsPromptOpen);
            Assert.Equal(initial, Brush());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CollapsedSectionsStayClosedEvenInsideAStretchingParent()
    {
        var button = new Button { Content = "Filter" };
        var panel = new RevealPanel { Child = button, IsExpanded = false };
        var window = new Window { Content = new Grid { Children = { panel } }, Width = 450, Height = 300 };
        window.Show();
        try
        {
            Assert.False(button.IsEffectivelyEnabled);
            Assert.Equal(0, panel.Bounds.Height);
            var chain = new ThoughtChain { Steps = [new("prepare", AgUiStatus.Running)] };
            Assert.True(chain.IsExpanded);
            chain.Steps = [new("prepare", AgUiStatus.Completed, TimeSpan.FromSeconds(2))];
            Assert.False(chain.IsExpanded);
            chain.Steps = [new("check", AgUiStatus.Failed)];
            Assert.True(chain.IsExpanded);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void HiddenReferencesAreNotPresentedAsLocated()
    {
        var window = new CatalogWindow();
        window.Show();
        try
        {
            window.Navigate("scene");
            window.UpdateLayout();
            var hud = window.GetVisualDescendants().OfType<SceneHud>().Single();
            var composer = window.GetVisualDescendants().OfType<AgentComposer>().Single();
            var marker = composer.Entities.First(item => item.Id.StartsWith("Marker/", StringComparison.Ordinal));
            hud.Layers &= ~SceneLayers.Markers;
            composer.Mention(marker);
            composer.Text = "/inspect";
            Click(composer.FindControl<ActionButton>("Submit")!);
            Assert.NotEqual(SceneObjectKind.Marker, hud.Viewport.SelectedTarget?.Kind);
            Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("引用对象已隐藏") == true);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void MetricOnlyComparesMatchingUnitsWithAPositiveBaseline()
    {
        var holder = new Border();
        var window = new Window { Content = holder, Width = 410, Height = 230 };
        window.Show();
        try
        {
            string[] Labels(string before, string after)
            {
                holder.Child = new MetricDiffCard(new ReviewNode.Metric("a", "耗时", "b", before, after));
                window.UpdateLayout();
                return holder.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").ToArray();
            }
            Assert.Contains("-19.0%", Labels("84 s", "68 s"));
            Assert.DoesNotContain(Labels("84 s", "68 ms"), text => text.EndsWith('%'));
            Assert.DoesNotContain(Labels("0 s", "68 s"), text => text.EndsWith('%'));
        }
        finally { window.Close(); }
    }
}
