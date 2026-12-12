using System.Text.Json;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Threading;
using AxisKit.Core.Agents;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Agents;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Agents.Hosting;
using Gallery;

namespace AxisKit.Tests.Agents.Hosting;

public sealed class ChatViewTests
{
    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    [Fact]
    public void MapsTrustedMetadataWithoutInterpretingEndpointsOrInstructions()
    {
        var card = AgentDiscovery.FromAgentCard("review",
            """{"url":"https://example.invalid","skills":[{"id":"one","name":"Read","description":"Preview"}]}""");
        Assert.Equal(new AgentCapability(AgentCapabilityKind.A2ASkill, "review", "one", "Read", "Preview"), Assert.Single(card));
        var resources = AgentDiscovery.FromMcpResult("desk", AgentCapabilityKind.McpResource,
            """{"resources":[{"name":"A","uri":"sample://route","title":"Route"}]}""");
        Assert.Equal("sample://route", Assert.Single(resources).Id);
        Assert.Equal("Route", resources[0].Title);
        Assert.Throws<JsonException>(() => AgentDiscovery.FromMcpResult("desk", AgentCapabilityKind.McpTool, """{"resources":[]}"""));
        Assert.Throws<ArgumentException>(() => AgentDiscovery.FromAgentCard("review",
            """{"skills":[{"id":"one","name":"A"},{"id":"one","name":"B"}]}"""));
    }

    private sealed class AnswerHost : IAgentHost
    {
        public async IAsyncEnumerable<string> StreamAsync(AgentRequest request,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            yield return $$"""{"type":"RUN_STARTED","threadId":"{{request.ThreadId}}","runId":"{{request.RunId}}"}""";
            yield return """{"type":"TEXT_MESSAGE_START","role":"assistant","messageId":"m"}""";
            await Task.Yield();
            yield return """{"type":"TEXT_MESSAGE_CONTENT","messageId":"m","delta":"Example response."}""";
            yield return """{"type":"TEXT_MESSAGE_END","messageId":"m"}""";
            yield return $$"""{"type":"RUN_FINISHED","threadId":"{{request.ThreadId}}","runId":"{{request.RunId}}"}""";
        }
    }

    [AvaloniaFact]
    public async Task NewRepliesFollowTheBottomUntilTheReaderScrollsUp()
    {
        var session = new AgentConversation("thread", new([]), new AnswerHost());
        var chat = new AgentChatView { Conversation = session };
        var window = new Window { Width = 500, Height = 380, Content = chat };
        window.Show();
        try
        {
            var scroll = chat.FindControl<ScrollViewer>("History")!;
            var latest = chat.FindControl<ActionButton>("Latest")!;
            void Layout()
            {
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }
            var prompt = new AgentPrompt("Next", []);
            for (var i = 0; i < 3; i++)
            {
                await session.SendAsync(prompt);
                Layout();
                Assert.False(latest.IsVisible);
                Assert.InRange(scroll.Extent.Height - scroll.Viewport.Height - scroll.Offset.Y, -1, 1);
            }
            Assert.True(scroll.Offset.Y > 0);
            scroll.ScrollToHome();
            Layout();
            Assert.True(latest.IsVisible);
            await session.SendAsync(prompt);
            Layout();
            Assert.Equal(0, scroll.Offset.Y);
            Click(latest);
            Layout();
            Assert.False(latest.IsVisible);
            Assert.InRange(scroll.Extent.Height - scroll.Viewport.Height - scroll.Offset.Y, -1, 1);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void GalleryPreservesDraftAndEntityAndRoutesTurnsToTheChosenSource()
    {
        var window = new CatalogWindow();
        window.Show();
        try
        {
            window.Navigate("chat");
            window.UpdateLayout();
            var chat = window.GetVisualDescendants().OfType<AgentChatView>().Single();
            var picker = window.GetVisualDescendants().OfType<AgentCapabilityPicker>().Single();
            var session = chat.Conversation!;
            var first = Assert.Single(session.Turns);
            Assert.Equal(AgentTurnStatus.Completed, first.Status);
            Assert.Contains("35.7%", first.Text);
            Assert.Equal(5, picker.Catalog!.Items.Length);
            var editor = chat.Composer;
            editor.Text = "原草稿";
            editor.Mention(editor.Entities[1]);
            Click(chat.Prompts.Children.OfType<ActionButton>().First());
            Assert.StartsWith("原草稿", editor.Text);
            Assert.Equal("V-02", Assert.Single(editor.Mentions).Id);

            var tool = picker.Catalog.Items.Single(c => c.Kind == AgentCapabilityKind.McpTool);
            picker.Selection = tool;
            Assert.Equal(tool, chat.Capability);
            var submit = editor.FindControl<ActionButton>("Submit")!;
            Click(submit);
            Assert.True(session.IsRunning);
            Assert.Equal(tool, session.Turns[^1].Capability);
            Assert.Equal("V-02", Assert.Single(session.Turns[^1].Prompt.Entities).Id);
            Click(submit);
            Assert.Equal(AgentTurnStatus.Cancelled, session.Turns[^1].Status);
            Assert.False(editor.IsRunning);

            editor.Text = "保留";
            window.Navigate("home");
            window.Navigate("chat");
            window.UpdateLayout();
            Assert.Equal("保留", editor.Text);
            Click(window.GetVisualDescendants().OfType<ActionButton>().Single(b => Equals(b.Content, "新对话")));
            Assert.NotSame(session, chat.Conversation);
            Assert.Empty(chat.Conversation!.Turns);
            Assert.Empty(editor.Text);
        }
        finally { window.Close(); }
    }
}
