using AxisKit.Core.Agents;
using System.Text.Json;

namespace AxisKit.Tests.Agents;

public sealed class AgentSessionTests
{
    internal const string Start = """{"type":"RUN_STARTED","threadId":"demo","runId":"start"}""";
    internal const string Open = """{"type":"TOOL_CALL_START","toolCallId":"c1","toolCallName":"preview_table"}""";
    internal const string End = """{"type":"TOOL_CALL_END","toolCallId":"c1"}""";
    internal const string Pause = """
        {"type":"RUN_FINISHED","threadId":"demo","runId":"start","outcome":{
        "type":"interrupt","interrupts":[{"id":"i1","reason":"tool_call","toolCallId":"c1",
        "message":"Preview data?","metadata":{"ag-ui:tool-execution":"server"}}]}}
        """;
    internal const string Resume = """{"type":"RUN_STARTED","threadId":"demo","runId":"next"}""";
    internal const string Result = """{"type":"TOOL_CALL_RESULT","messageId":"m1","toolCallId":"c1","content":"fixture"}""";
    internal const string Finish = """{"type":"RUN_FINISHED","threadId":"demo","runId":"next"}""";

    internal static AgentSession WithArguments(string arguments)
    {
        var session = new AgentSession();
        session.Apply(Start);
        session.Apply(Open);
        session.Apply(JsonSerializer.Serialize(new { type = "TOOL_CALL_ARGS", toolCallId = "c1", delta = arguments }));
        return session;
    }

    [Theory]
    [InlineData("""{"x":"\uD800"}""")]
    [InlineData("""{"\uDC00":1}""")]
    [InlineData("""{"a":[{"\uD800":true}]}""")]
    [InlineData("""{"a":["\uDC00"]}""")]
    [InlineData("""{"a":"\uD800\uD800"}""")]
    public void RejectsMalformedArgumentsBeforeNotificationOrApproval(string arguments)
    {
        var session = WithArguments(arguments);
        var previous = session.Tools;
        var changes = 0;
        session.Changed += (_, _) => changes++;

        Assert.ThrowsAny<JsonException>(() => session.Apply(End));
        Assert.ThrowsAny<JsonException>(() => session.Apply(Pause));
        Assert.False(session.Decide("i1", AgentChoice.Approve));
        Assert.Null(session.Pending);
        Assert.Same(previous, session.Tools);
        Assert.Equal(arguments, Assert.Single(session.Tools).Arguments);
        Assert.False(session.Tools[0].ArgumentsComplete);
        Assert.Equal(0, changes);
    }

    [Theory]
    [InlineData(0xD800)]
    [InlineData(0xDC00)]
    public void ReportsUnpairedUtf16InKeysAndValuesAsJsonErrors(int codeUnit)
    {
        // Construct at runtime so metadata serialization cannot replace invalid UTF-16.
        var invalid = ((char)codeUnit).ToString();
        var session = new AgentSession();
        Assert.ThrowsAny<JsonException>(() => session.Apply(Start.Replace("demo", invalid)));
        Assert.ThrowsAny<JsonException>(() => session.Apply(Start.Replace("threadId", invalid)));
        Assert.Equal(AgentPhase.Idle, session.Phase);
        Assert.True(session.Apply(Start));
    }

    [Fact]
    public void RejectsInvalidUnicodeInUnusedFieldsBeforeApplyingTheEvent()
    {
        var session = new AgentSession();
        var invalid = Start.Replace("\"demo\"", """ "demo","extra":[{"bad":"\uD800"}] """);
        Assert.ThrowsAny<JsonException>(() => session.Apply(invalid));
        Assert.Equal(AgentPhase.Idle, session.Phase);
    }

    internal static AgentSession Proposal(bool pause = true)
    {
        var session = new AgentSession();
        session.Apply(Start);
        session.Apply("""{"type":"STEP_STARTED","stepName":"prepare"}""");
        session.Apply("""{"type":"STEP_FINISHED","stepName":"prepare"}""");
        session.Apply(Open);
        session.Apply("""{"type":"TOOL_CALL_ARGS","toolCallId":"c1","delta":"{\"limit\":"}""");
        session.Apply("""{"type":"TOOL_CALL_ARGS","toolCallId":"c1","delta":"2}"}""");
        session.Apply(End);
        if (pause) session.Apply(Pause);
        return session;
    }

    [Theory]
    [InlineData(AgentChoice.Approve, true)]
    [InlineData(AgentChoice.Deny, false)]
    [InlineData(AgentChoice.Cancel, null)]
    public void RecordsOnlyOneDecisionAndRequiresSeparateResult(AgentChoice choice, bool? approved)
    {
        var session = Proposal();
        Assert.Equal(AgentPhase.AwaitingDecision, session.Phase);
        var proposal = Assert.Single(session.Tools);
        Assert.Equal("""{"limit":2}""", proposal.Arguments);
        var replies = new List<AgentDecision>();
        session.DecisionMade += (_, answer) => replies.Add(answer);
        Assert.False(session.Decide("stale", choice));
        Assert.True(session.Decide("i1", choice));
        Assert.False(session.Decide("i1", choice));
        var reply = Assert.Single(replies);
        Assert.Equal(("demo", "start", "i1", "c1"), (reply.ThreadId, reply.RunId, reply.InterruptId, reply.ToolCallId));
        Assert.Null(proposal.Decision);
        Assert.Null(session.Tools[0].Result);
        Assert.Equal(AgentPhase.Responded, session.Phase);
        using var resume = JsonDocument.Parse(reply.ToResumeJson());
        var element = resume.RootElement[0];
        Assert.Equal("i1", element.GetProperty("interruptId").GetString());
        Assert.Equal(approved == null ? "cancelled" : "resolved", element.GetProperty("status").GetString());
        if (approved is bool answer)
            Assert.Equal(answer, element.GetProperty("payload").GetProperty("approved").GetBoolean());
        else
            Assert.False(element.TryGetProperty("payload", out _));

        Assert.Throws<JsonException>(() => session.Apply(Result));
        Assert.Throws<JsonException>(() => session.Apply(Start));
        Assert.Throws<JsonException>(() => session.Apply(Resume.Replace("demo", "other")));
        session.Apply(Resume);
        Assert.Throws<JsonException>(() => session.Apply(Finish));
        session.Apply(Result);
        Assert.Throws<JsonException>(() => session.Apply(Result));
        session.Apply(Finish);
        Assert.Equal(AgentPhase.Completed, session.Phase);
        Assert.Equal("fixture", session.Tools[0].Result);
        Assert.Equal("prepare", Assert.Single(session.Steps).Name);
        Assert.Throws<JsonException>(() => session.Apply(Resume));
    }

    [Fact]
    public void NormalToolCanReturnWithoutRequiringApproval()
    {
        var session = Proposal(false);
        Assert.Equal(AgentPhase.Running, session.Phase);
        Assert.Null(session.Pending);
        Assert.False(session.Apply("""{"type":"TEXT_MESSAGE_START"}"""));
        session.Apply(Result);
        session.Apply(Finish.Replace("next", "start"));
        Assert.Equal("m1", Assert.Single(session.Tools).ResultMessageId);
        Assert.Equal(AgentPhase.Completed, session.Phase);
    }

    [Fact]
    public void RejectsInvalidOrCrossRunFragmentsWithoutPublishingCorruptData()
    {
        var session = new AgentSession();
        Assert.Throws<JsonException>(() => session.Apply(Open));
        session.Apply(Start);
        session.Apply(Open);
        Assert.Throws<JsonException>(() => session.Apply(Open));
        Assert.Throws<JsonException>(() => session.Apply(End.Replace("c1", "other")));
        Assert.Throws<JsonException>(() => session.Apply(Result));
        Assert.Throws<JsonException>(() => session.Apply(Pause));
        session.Apply("""{"type":"TOOL_CALL_ARGS","toolCallId":"c1","delta":"{"}""");
        var previous = session.Tools;
        Assert.ThrowsAny<JsonException>(() => session.Apply(End));
        Assert.Throws<JsonException>(() => session.Apply(
            JsonSerializer.Serialize(new { type = "TOOL_CALL_ARGS", toolCallId = "c1", delta = new string('x', 8192) })));
        Assert.Same(previous, session.Tools);
        session.Apply("""{"type":"TOOL_CALL_ARGS","toolCallId":"c1","delta":"  "}""");
        session.Apply("""{"type":"TOOL_CALL_ARGS","toolCallId":"c1","delta":"}"}""");
        session.Apply(End);
        Assert.Throws<JsonException>(() => session.Apply(End));
    }

    [Fact]
    public void UnsupportedInterruptsNeverEnableApprovalAndFailureKeepsDecision()
    {
        var session = Proposal(false);
        Assert.Throws<JsonException>(() => session.Apply(Pause.Replace("c1", "other")));
        Assert.Throws<JsonException>(() => session.Apply(Pause.Replace("tool_call", "input_required")));
        Assert.Throws<JsonException>(() => session.Apply(Pause.Replace("metadata", "responseSchema")));
        Assert.Throws<JsonException>(() => session.Apply(Pause.Replace("metadata", "expiresAt")));
        Assert.Null(session.Pending);
        session.Apply(Pause);
        Assert.False(session.Decide("i1", (AgentChoice)99));
        Assert.True(session.Decide("i1", AgentChoice.Approve));
        session.Apply(Resume);
        session.Apply("""{"type":"RUN_ERROR","message":"fixture error"}""");
        Assert.Equal(AgentPhase.Failed, session.Phase);
        Assert.Equal("fixture error", session.Error);
        Assert.Null(session.Tools[0].Result);
        Assert.Equal(AgentChoice.Approve, session.Tools[0].Decision?.Choice);
    }
}
