using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Agents;
using AxisKit.Core.Agents;
using static AxisKit.Tests.Agents.A2UiSurfaceTests;

namespace AxisKit.Tests.Agents;

public sealed class A2UiViewTests
{
    [AvaloniaFact]
    public void RendersNativeControlsAndReportsOnlyCurrentIntent()
    {
        var surface = new A2UiSurface();
        surface.Apply(Create);
        surface.Apply(Components("""
            {"id":"root","component":"Row","children":["label","ok"]},
            {"id":"label","component":"Text","text":{"@path":"/state"}},
            {"id":"ok","component":"Button","child":"caption","variant":"primary","action":{"event":{"name":"confirm"}}}
            """));
        var view = new A2UiView { Surface = surface };
        var actions = new List<A2UiActionEventArgs>();
        view.ActionRequested += (_, action) => actions.Add(action);
        var window = new Window { Content = view };
        window.Show();
        try
        {
            Button Current() => view.GetVisualDescendants().OfType<Button>().Single();

            Assert.False(Current().IsEnabled);
            surface.Apply(Components("""{"id":"caption","component":"Text","text":"Confirm"}"""));
            var button = Current();
            Assert.Equal("Confirm", AutomationProperties.GetName(button));
            Assert.True(button.Focus());
            window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
            var action = Assert.Single(actions);
            Assert.Equal(("demo", "ok", "confirm"), (action.SurfaceId, action.SourceComponentId, action.Name));

            surface.Apply(Update);
            Assert.True(Current().IsFocused);
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), label => label.Text == "Done");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Single(actions);

            window.Content = null;
            surface.Apply(Delete);
            window.Content = view;
            Assert.Null(view.Child);
        }
        finally
        {
            window.Close();
        }
    }
}
