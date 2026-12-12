using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Feedback;
using AxisKit.Core;

namespace AxisKit.Tests.Feedback;

public sealed class FeedbackHostTests
{
    [AvaloniaFact]
    public async Task DialogCyclesFocusAndReturnsItToTheInvokerOnEscape()
    {
        var trigger = new Button { Content = "Open" };
        var host = new FeedbackHost { Content = trigger };
        var window = Show(host);
        try
        {
            Assert.True(trigger.Focus());
            var result = host.ShowDialogAsync("Title", "Body", "Apply", "Back");
            Assert.True(host.IsPromptOpen);
            Assert.False(trigger.IsEffectivelyEnabled);
            Assert.False(result.IsCompleted);
            var cancel = ButtonWithText(host, "Back");
            Assert.True(cancel.IsFocused);
            Press(window, PhysicalKey.Tab);
            Assert.True(ButtonWithText(host, "Apply").IsFocused);
            Press(window, PhysicalKey.Tab);
            Assert.True(host.GetVisualDescendants().OfType<PromptView>().Single().IsKeyboardFocusWithin);
            Press(window, PhysicalKey.Escape);
            Assert.True(result.IsCompleted);
            Assert.False(await result);
            Assert.False(host.IsPromptOpen);
            Assert.True(trigger.IsFocused);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task DrawerReleasesItsContentAndStaleButtonsCannotDismissTheNextPrompt()
    {
        var field = new TextBox { Text = "Draft" };
        var host = new FeedbackHost { Content = new Border() };
        var window = Show(host);
        try
        {
            var result = host.ShowDrawerAsync("Settings", field, "Apply", "Back");
            window.UpdateLayout();
            Assert.NotNull(field.Parent);
            var save = ButtonWithText(host, "Apply");
            save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(await result);
            Assert.Null(field.Parent);
            var next = host.ShowDrawerAsync("Settings", field, "Update", "Cancel");
            save.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(next.IsCompleted);
            ButtonWithText(host, "Cancel").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(await next);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task TokenCancellationAndDetachEndPendingTasks()
    {
        var host = new FeedbackHost { Content = new Border() };
        var window = Show(host);
        try
        {
            using var cancellation = new CancellationTokenSource();
            var result = host.ShowDialogAsync("Title", "Body", cancellationToken: cancellation.Token);
            Assert.Throws<InvalidOperationException>(() => { _ = host.ShowDialogAsync("Other", "Body"); });
            cancellation.Cancel();
            Dispatcher.UIThread.RunJobs();
            Assert.True(result.IsCompleted);
            Assert.False(await result);
            var next = host.ShowDrawerAsync("Title", "Body");
            window.Content = null;
            Assert.True(next.IsCompleted);
            Assert.False(await next);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void MessagesAreBoundedAndDoNotStealFocus()
    {
        var trigger = new Button { Content = "Notify" };
        var host = new FeedbackHost { Content = trigger };
        var window = Show(host);
        try
        {
            trigger.Focus();
            host.ShowMessage("A");
            var id = host.ShowMessage("B");
            host.ShowMessage("C");
            host.ShowMessage("D");
            host.DismissMessage(id);
            window.UpdateLayout();
            var alerts = host.GetVisualDescendants().OfType<Alert>().ToArray();
            Assert.Equal(["C", "D"], alerts.Select(a => a.Title));
            Assert.True(trigger.IsFocused);
            var close = alerts[0].GetVisualDescendants().OfType<Button>().Single();
            close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal("D", Assert.Single(host.GetVisualDescendants().OfType<Alert>()).Title);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TonesReactToThemeChangesAndLoadingUsesNativeProgress()
    {
        var alert = new Alert { Title = "Hello", Tone = Tone.Success };
        var loading = new Loading { IsIndeterminate = false, Value = 40 };
        var empty = new Empty { Description = "No items", Content = new Button { Content = "Retry" } };
        var window = Show(new StackPanel { Children = { alert, loading, empty } });
        try
        {
            window.RequestedThemeVariant = ThemeVariant.Light;
            var light = alert.Background;
            Assert.NotNull(light);
            window.RequestedThemeVariant = ThemeVariant.Dark;
            Assert.NotEqual(light, alert.Background);
            var bar = Assert.Single(loading.GetVisualDescendants().OfType<ProgressBar>());
            Assert.False(bar.IsIndeterminate);
            Assert.Equal(40, bar.Value);
            Assert.True(ButtonWithText(empty, "Retry").Focus());
        }
        finally { window.Close(); }
    }

    private static Window Show(Control content)
    {
        var window = new Window { Content = content, Width = 440, Height = 320 };
        window.Classes.Add("axis");
        window.Show();
        return window;
    }

    private static Button ButtonWithText(Control parent, string text) =>
        parent.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, text));

    private static void Press(Window window, PhysicalKey key)
    {
        window.KeyPressQwerty(key, RawInputModifiers.None);
        window.KeyReleaseQwerty(key, RawInputModifiers.None);
    }
}
