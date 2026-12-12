using System.Runtime.CompilerServices;
using AxisKit.Core.Agents;
using AxisKit.Core.Agents.Hosting;

namespace AxisKit.Tests.Agents.Hosting;

public sealed class AgentConversationTests
{
    private static readonly AgentCapability Skill = new(AgentCapabilityKind.Skill, "local", "review", "Review", "Check a draft");
    private static readonly AgentPrompt Prompt = new("Review this", [new("v1", "Version 1")]);

    private sealed class Host : IAgentHost
    {
        public readonly List<AgentRequest> Requests = [];
        public TaskCompletionSource? FirstGate;
        public string? InvalidFrame;
        public bool ThrowOnStop;
        public bool Truncate;

        public async IAsyncEnumerable<string> StreamAsync(AgentRequest request,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            Requests.Add(request);
            using var registration = cancellationToken.Register(() =>
            {
                if (ThrowOnStop) throw new InvalidOperationException("Private host details");
            });
            yield return $$"""{"type":"RUN_STARTED","threadId":"{{request.ThreadId}}","runId":"{{request.RunId}}"}""";
            yield return """{"type":"TEXT_MESSAGE_START","role":"assistant","messageId":"reply"}""";
            yield return """{"type":"TEXT_MESSAGE_CONTENT","messageId":"reply","delta":"First"}""";
            if (Requests.Count == 1 && FirstGate != null) await FirstGate.Task; // Deliberately ignore cancellation.
            if (Truncate) yield break;
            if (InvalidFrame != null) yield return InvalidFrame;
            yield return """{"type":"TEXT_MESSAGE_CONTENT","messageId":"reply","delta":" part"}""";
            yield return """{"type":"TEXT_MESSAGE_END","messageId":"reply"}""";
            yield return $$"""{"type":"RUN_FINISHED","threadId":"{{request.ThreadId}}","runId":"{{request.RunId}}"}""";
        }
    }

    [Fact]
    public async Task ScopeIdentityByKindAndProviderAndRejectForgedMetadata()
    {
        var remote = Skill with { Kind = AgentCapabilityKind.A2ASkill };
        var tool = Skill with { Kind = AgentCapabilityKind.McpTool };
        var catalog = new AgentCatalog([Skill, remote, tool, tool with { Source = "other" }]);
        Assert.Same(tool, catalog.Find(AgentCapabilityKind.McpTool, "local", "review"));
        Assert.Throws<ArgumentException>(() => new AgentCatalog([Skill, Skill with { Title = "Other" }]));
        var host = new Host();
        var chat = new AgentConversation("one", catalog, host);
        await Assert.ThrowsAsync<ArgumentException>(() => chat.SendAsync(Prompt, Skill with { Title = "Other" }));
        Assert.Empty(host.Requests);
        Assert.Empty(chat.Turns);
    }

    [Fact]
    public async Task StreamsDeltasAndSnapshotsTheCompletedHistoryAndEntityReferences()
    {
        var host = new Host();
        var chat = new AgentConversation("one", new([Skill]), host);
        var entities = Prompt.Entities.ToList();
        var rendered = new List<string>();
        chat.Changed += (_, _) => rendered.Add(chat.Turns[^1].Text);
        await chat.SendAsync(Prompt with { Entities = entities }, Skill);
        entities.Clear();
        await chat.SendAsync(Prompt);
        Assert.Contains("First", rendered);
        Assert.Equal("First part", chat.Turns[^1].Text);
        var first = Assert.Single(host.Requests[1].History);
        Assert.Equal(AgentTurnStatus.Completed, first.Status);
        Assert.Equal(Skill, first.Capability);
        Assert.Equal("v1", Assert.Single(first.Prompt.Entities).Id);
        Assert.NotEqual(first.RunId, chat.Turns[^1].RunId);
        Assert.False(chat.IsRunning);
    }

    [Fact]
    public async Task LateFramesFromStoppedRunCannotOverwriteItsReplacement()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var host = new Host { FirstGate = gate, ThrowOnStop = true };
        var chat = new AgentConversation("one", new([]), host);
        var first = chat.SendAsync(Prompt);
        await Assert.ThrowsAsync<InvalidOperationException>(() => chat.SendAsync(Prompt));
        Assert.True(chat.Stop());
        Assert.False(chat.Stop());
        Assert.False(chat.IsRunning);
        await chat.SendAsync(Prompt);
        var snapshot = chat.Turns;
        gate.SetResult();
        await first;
        Assert.Same(snapshot, chat.Turns);
        Assert.Equal(AgentTurnStatus.Cancelled, chat.Turns[0].Status);
        Assert.Equal("First", chat.Turns[0].Text);
        Assert.Equal(AgentTurnStatus.Completed, chat.Turns[1].Status);
        Assert.Empty(host.Requests[1].History);
    }

    [Fact]
    public async Task APrecancelledRequestNeverReachesTheHost()
    {
        var host = new Host();
        var chat = new AgentConversation("one", new([]), host);
        await chat.SendAsync(Prompt, cancellationToken: new CancellationToken(canceled: true));
        Assert.Empty(host.Requests);
        Assert.Equal(AgentTurnStatus.Cancelled, Assert.Single(chat.Turns).Status);
        Assert.False(chat.IsRunning);
    }

    [Fact]
    public async Task HostRunErrorsPreservePublicPartialTextAndSkipHistory()
    {
        var host = new Host { InvalidFrame = """{"type":"RUN_ERROR","message":"Unavailable"}""" };
        var chat = new AgentConversation("one", new([]), host);
        await chat.SendAsync(Prompt);
        var turn = Assert.Single(chat.Turns);
        Assert.Equal(AgentTurnStatus.Failed, turn.Status);
        Assert.Equal("Unavailable", turn.Error);
        Assert.Equal("First", turn.Text);
        host.InvalidFrame = null;
        await chat.SendAsync(Prompt);
        Assert.Empty(host.Requests[1].History);
    }

    [Fact]
    public async Task TruncatedReplyFailsWithoutReportingASuccess()
    {
        var chat = new AgentConversation("one", new([]), new Host { Truncate = true });
        await chat.SendAsync(Prompt);
        Assert.Equal("Incomplete AG-UI stream.", Assert.Single(chat.Turns).Error);
    }

    [Theory]
    [InlineData("""{"type":"TOOL_CALL_CHUNK"}""")]
    [InlineData("""{"type":"TOOL_CALL_RESULT"}""")]
    [InlineData("""{"type":"TEXT_MESSAGE_CONTENT","messageId":"reply","runId":"another","delta":"bad"}""")]
    [InlineData("""{"type":"TEXT_MESSAGE_CONTENT","messageId":"reply","threadId":"another","delta":"bad"}""")]
    [InlineData("""{"type":"TEXT_MESSAGE_CONTENT","messageId":"other","delta":"bad"}""")]
    [InlineData("""{"type":"TEXT_MESSAGE_END","messageId":"reply"}""")]
    [InlineData("""{"type":"TOOL_CALL_START","toolCallId":"call","toolCallName":"untrusted"}""")]
    public async Task RejectsMisdirectedUnfinishedAndToolStreams(string frame)
    {
        var chat = new AgentConversation("one", new([]), new Host { InvalidFrame = frame });
        await chat.SendAsync(Prompt);
        var turn = Assert.Single(chat.Turns);
        Assert.Equal(AgentTurnStatus.Failed, turn.Status);
        Assert.Equal("First", turn.Text);
        Assert.Equal("Invalid AG-UI event.", turn.Error);
        Assert.False(chat.IsRunning);
    }
}
