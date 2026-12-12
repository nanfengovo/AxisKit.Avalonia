using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Agents;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Agents.Messaging;

namespace AxisKit.Tests.Agents.Messaging;

public sealed class MessagingTests
{
    [Fact]
    public void SelectionIsByIdentityEvenWhenNamesCollide()
    {
        var model = new ConversationIndex([new("1", "Brief", "Today"), new("2", "Brief", "Today", "Metrics")]);
        model.Select("2");
        model.TogglePin("2");
        model.Rename("2", "  Second  ");
        Assert.Equal("Second", model.Search("").First().Title);
        Assert.Equal("2", Assert.Single(model.Search("metrics")).Id);
        model.Remove("2");
        Assert.Equal("1", model.SelectedId);
        Assert.Throws<ArgumentException>(() => model.Add(new("1", "New", "Today")));
    }

    [Fact]
    public void TableFencesFormulasAndUnclosedCodeAreBounded()
    {
        var document = MarkdownDocument.Parse("# Title\n|A|B|\n|---|---|\n|1|2|\n$$v^2$$\n```txt\n**raw**");
        Assert.Equal(MessageBlockKind.Heading, document[0].Kind);
        Assert.Equal(MessageBlockKind.Table, document[1].Kind);
        Assert.Equal(MessageBlockKind.Equation, document[2].Kind);
        Assert.Equal(new MessageBlock(MessageBlockKind.Code, "**raw**", "txt"), document[3]);
        Assert.Equal(MarkdownDocument.MaxBlocks, MarkdownDocument.Parse(string.Concat(Enumerable.Repeat("- item\n", 200))).Length);
        Assert.Throws<ArgumentOutOfRangeException>(() => MarkdownDocument.Parse(new string('a', 65537)));
    }

    [Fact]
    public async Task CancelledUploadCannotOverwriteRetryAndBytesAreBounded()
    {
        var bytes = new byte[] { 1, 2 };
        var file = new MessageAttachment("test", bytes);
        bytes[0] = 4;
        Assert.Equal(1, file.Content.Span[0]);
        var gate = new TaskCompletionSource<string>();
        var first = file.TransferAsync((_, _, _) => gate.Task);
        file.Cancel();
        Assert.Equal(AttachmentState.Cancelled, file.State);
        await file.TransferAsync((_, _, _) => Task.FromResult("fresh"));
        gate.SetResult("stale");
        await first;
        Assert.Equal(AttachmentState.Uploaded, file.State);
        Assert.Equal("fresh", file.Receipt);
        Assert.Equal(100, file.Percent);
        using var stream = new MemoryStream(new byte[MessageAttachment.MaxBytes + 1]);
        await Assert.ThrowsAsync<InvalidDataException>(() => MessageAttachment.ReadAsync("large", stream));
    }

    [AvaloniaFact]
    public void MarkdownStreamsAsTextAndDoesNotFetchImages()
    {
        var message = new MarkdownMessage { IsStreaming = true, Text = "**ok**\n![x](https://example.invalid)\n```cs\nvar x = 1;\n```" };
        var window = new Window { Content = message, Width = 520, Height = 360 };
        window.Show();
        try
        {
            Assert.Empty(message.GetVisualDescendants().OfType<CodeBlock>());
            message.IsStreaming = false;
            window.UpdateLayout();
            var code = Assert.Single(message.GetVisualDescendants().OfType<CodeBlock>());
            Assert.Equal("cs", code.Language);
            Assert.Equal("var x = 1;", code.Text);
            Assert.Empty(message.GetVisualDescendants().OfType<Image>());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AttachmentsAndActionFeedbackHaveIndependentLifetimes()
    {
        var picker = new AttachmentPicker();
        picker.Add(new MessageAttachment("sample", new byte[] { 1 }));
        Assert.Single(picker.Attachments);
        picker.Clear();
        Assert.Empty(picker.Attachments);
        var actions = new MessageActions { Text = "First", MessageId = "one" };
        MessageActionRequest? request = null;
        actions.Requested += (_, e) => request = e;
        var button = actions.Children.OfType<ActionButton>().Single(b => Equals(b.Content, "有用"));
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(MessageActionKind.Helpful, request?.Kind);
        Assert.Equal("one", request?.MessageId);
        actions.MessageId = "two";
        Assert.Null(actions.Feedback);
    }
}
