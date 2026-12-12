using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using AxisKit.Avalonia.Controls;
using AxisKit.Core;

namespace AxisKit.Tests;

public class TraceDetailTests
{
    [AvaloniaFact]
    public async Task FormattingPreservesRawClipboardTextAndLeavesScrollbarRoom()
    {
        const string raw = """ {"step":"人工核对","values":[1,2,3,4,5,6,7,8],"message":"long synthetic record"} """;
        var journal = new TraceJournal();
        journal.Add(new(DateTimeOffset.Now, "sample", "step", raw));
        var viewer = new TraceViewer { Journal = journal, FollowLatest = true };
        var window = new Window { Content = viewer, Width = 860, Height = 176, Classes = { "axis" } };
        window.Show();
        try
        {
            var body = viewer.FindControl<SelectableTextBlock>("Body")!;
            var scroll = viewer.FindControl<ScrollViewer>("BodyScroll")!;
            var format = viewer.FindControl<ActionButton>("FormatDetail")!;
            var copy = viewer.FindControl<ActionButton>("CopyDetail")!;
            Assert.True(format.IsVisible);
            Assert.EndsWith(raw, body.Text);
            format.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.UpdateLayout();
            Assert.Contains("\n  \"step\": \"人工核对\"", body.Text);
            Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
            Assert.True(scroll.Bounds.Width - body.Bounds.Width >= 16);
            Assert.Equal(0, scroll.Viewport.Height % body.LineHeight);
            scroll.ScrollToEnd();
            window.UpdateLayout();
            Assert.Equal(scroll.Extent.Height, scroll.Offset.Y + scroll.Viewport.Height, 1);
            copy.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(raw, await window.Clipboard!.TryGetTextAsync());
            format.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.EndsWith(raw, body.Text);
            journal.Add(new(DateTimeOffset.Now, "sample", "bad", "{broken"));
            viewer.Refresh();
            Assert.False(format.IsVisible);
            Assert.EndsWith("{broken", body.Text);
            Assert.Equal(Glyph.Copy, copy.Icon);
            foreach (var malformed in new[] { """{"x":"\uD800"}""", """{"\uDC00":1}""", "{\"x\":\"\uD800\"}" })
            {
                journal.Add(new(DateTimeOffset.Now, "sample", "unicode", malformed));
                viewer.Refresh();
                window.UpdateLayout();
                Assert.False(format.IsVisible);
                Assert.EndsWith(malformed, body.Text);
                copy.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(malformed, await window.Clipboard!.TryGetTextAsync());
            }
        }
        finally { window.Close(); }
    }
}
