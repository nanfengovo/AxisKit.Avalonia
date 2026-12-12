using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Agents;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Agents;
using static AxisKit.Tests.Agents.AgentSessionTests;

namespace AxisKit.Tests.Agents;

public sealed class AgentActivityViewTests
{
    [AvaloniaFact]
    public void RetainsDisclosureAndRestoresKeyboardFocusWithoutReplayingApproval()
    {
        var session = Proposal();
        var view = new AgentActivityView { Session = session };
        var window = new Window { Classes = { "axis" }, Content = view, Width = 520, Height = 540 };
        window.Show();
        try
        {
            T Part<T>(string name) where T : Control =>
                view.GetVisualDescendants().OfType<T>().Single(item => item.Name == name);
            void Invoke(ActionButton button)
            {
                Assert.True(button.Focus());
                window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
            }

            var disclosure = Part<ActionButton>("Disclosure");
            var approve = Part<ActionButton>("Approve");
            Assert.True(Part<Border>("Details").IsVisible);
            Invoke(disclosure);
            Assert.False(Part<Border>("Details").IsVisible);
            Invoke(approve);
            Assert.Equal(AgentChoice.Approve, Assert.Single(session.Tools).Decision?.Choice);
            Assert.True(disclosure.IsFocused);
            Assert.False(Part<WrapPanel>("Actions").IsVisible);
            session.Apply(Resume);
            session.Apply(Result);
            session.Apply(Finish);
            Assert.False(Part<Border>("Details").IsVisible);
            Invoke(disclosure);
            Assert.Equal("fixture", Part<SelectableTextBlock>("Output").Text);
            window.RequestedThemeVariant = ThemeVariant.Dark;
            Assert.NotEqual(approve.Background, approve.Foreground);

            view.Session = Proposal();
            window.UpdateLayout();
            approve.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.NotNull(view.Session.Pending);
            Invoke(Part<ActionButton>("Deny"));
            Assert.Equal(AgentChoice.Deny, view.Session.Tools[0].Decision?.Choice);
        }
        finally
        {
            window.Close();
        }
    }
}
