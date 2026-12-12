using System.Collections.Immutable;
using System.Net;
using System.Text;
using System.Text.Json;
using AxisKit.Core.Agents;
using AxisKit.Core.Agents.Hosting;
using AxisKit.Core.Agents.Messaging;
using AxisKit.Hosting.Chat;

namespace AxisKit.Tests.Hosting.Chat;

public sealed class ChatHostTests
{
    private static readonly Uri Endpoint = new("https://example.invalid/chat/completions");
    private const string Success = ": pulse\r\n\r\n" +
        "data: {\"choices\":[\r\ndata: {\"index\":0,\"delta\":{\"role\":\"assistant\"}}]}\r\n\r\n" +
        "data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":\"你好\"}}]}\n\n" +
        "data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":\"!\"},\"finish_reason\":\"stop\"}]}\n\n" +
        "data: [DONE]\n\n";

    private sealed class FakeSse(string body) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal(Endpoint, request.RequestUri);
            Requests.Add(await request.Content!.ReadAsStringAsync(token));
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "text/event-stream")
            };
        }
    }

    [Fact]
    public Task DuplicateFinishReasonCannotHideTruncation() =>
        RefusesIncompleteOrNonTextOutput(Success.Replace("\"finish_reason\":\"stop\"", "\"finish_reason\":\"length\",\"finish_reason\":\"stop\""));

    [Fact]
    public async Task LargeCjkDeltaAndSurrogateBoundarySurviveEscapedEventLimit()
    {
        var text = new string('测', 8191) + "🌙" + new string('试', 6000);
        using var client = new HttpClient(new FakeSse(Success.Replace("你好", text)));
        var session = new AgentConversation("one", new([]), new OpenAiCompatibleChatHost(client, Endpoint, "example"));
        await session.SendAsync(new("Test", []));
        Assert.Equal(text + "!", Assert.Single(session.Turns).Text);
    }

    [Fact]
    public async Task PersistedMetadataAndTurnsRestoreWithoutReplayingRequests()
    {
        var handler = new FakeSse(Success);
        using var client = new HttpClient(handler);
        var host = new OpenAiCompatibleChatHost(client, Endpoint, "example");
        var catalog = new AgentCatalog([]);
        var index = new ConversationIndex([new("one", "Sample", "Week"), new("two", "More", "Week")]);
        index.Select("two");
        index.TogglePin("two");
        var session = new AgentConversation("two", catalog, host);
        await session.SendAsync(new("First", []));
        Assert.Equal("你好!", Assert.Single(session.Turns).Text);
        var directory = Directory.CreateTempSubdirectory("axis-chat-");
        try
        {
            var path = Path.Combine(directory.FullName, "local.json");
            var workspace = new ConversationWorkspace(index, new Dictionary<string, AgentConversation> { ["two"] = session });
            await ConversationStore.SaveAsync(path, workspace);
            index.Rename("two", "Updated");
            await ConversationStore.SaveAsync(path, workspace);
            var state = await ConversationStore.LoadAsync(path, catalog, host);
            Assert.Equal("two", state.Index.SelectedId);
            Assert.Equal("Updated", state.Index.Search("").First().Title);
            Assert.True(state.Index.Search("").First().Pinned);
            Assert.Single(handler.Requests);
            await state.Sessions["two"].SendAsync(new("Second", []));
            Assert.Equal(2, handler.Requests.Count);
            using var sent = JsonDocument.Parse(handler.Requests[1]);
            var messages = sent.RootElement.GetProperty("messages");
            Assert.Equal(3, messages.GetArrayLength());
            Assert.Equal("你好!", messages[1].GetProperty("content").GetString());
            Assert.Equal("Second", messages[2].GetProperty("content").GetString());
            Assert.True(sent.RootElement.GetProperty("stream").GetBoolean());
        }
        finally { directory.Delete(recursive: true); }
    }

    [Fact]
    public async Task NeverSendsCapabilitiesOrEntityContextToAPlainChatEndpoint()
    {
        var handler = new FakeSse(Success);
        using var client = new HttpClient(handler);
        var host = new OpenAiCompatibleChatHost(client, Endpoint, "example");
        var tool = new AgentCapability(AgentCapabilityKind.McpTool, "local", "test", "Test", "Example");
        var session = new AgentConversation("one", new([tool]), host);
        await session.SendAsync(new("test", []), tool);
        await session.SendAsync(new("test", [new("object", "Object")]));
        Assert.Empty(handler.Requests);
        Assert.All(session.Turns, t => Assert.Equal(AgentTurnStatus.Failed, t.Status));
    }

    [Theory]
    [InlineData("data: [DONE]\n\n")]
    [InlineData("data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":\"partial\"}}]}\n\n")]
    [InlineData("data: {\"choices\":[{\"index\":0,\"delta\":{\"tool_calls\":[{}]}}]}\n\n" + Success)]
    public async Task RefusesIncompleteOrNonTextOutput(string raw)
    {
        using var client = new HttpClient(new FakeSse(raw));
        var session = new AgentConversation("one", new([]), new OpenAiCompatibleChatHost(client, Endpoint, "example"));
        await session.SendAsync(new("test", []));
        Assert.Equal(AgentTurnStatus.Failed, Assert.Single(session.Turns).Status);
    }

    [Fact]
    public void RestoreRejectsActiveRunsAndChangedCapabilities()
    {
        using var client = new HttpClient(new FakeSse(Success));
        var host = new OpenAiCompatibleChatHost(client, Endpoint, "example");
        var turn = new AgentTurn("one", new("start", []), null, "", AgentTurnStatus.Running, null, ImmutableList<AgUiStep>.Empty);
        Assert.Throws<InvalidDataException>(() => AgentConversation.Restore("thread", new([]), host, [turn]));
        var other = turn with
        {
            Text = "message", Status = AgentTurnStatus.Completed,
            Capability = new(AgentCapabilityKind.Skill, "foreign", "key", "Title", "Example")
        };
        Assert.Throws<InvalidDataException>(() => AgentConversation.Restore("thread", new([]), host, [other]));
    }
}
