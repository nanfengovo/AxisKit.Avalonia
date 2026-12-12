using System.Text.Json;
using AxisKit.Core.Agents;

namespace AxisKit.Tests.Agents;

public sealed class AgUiRunTests
{
    private const string Start = """{"type":"RUN_STARTED","threadId":"t","runId":"r"}""";
    private const string Finish = """{"type":"RUN_FINISHED","threadId":"t","runId":"r"}""";
    private const string BeginA = """{"type":"STEP_STARTED","stepName":"A"}""";
    private const string EndA = """{"type":"STEP_FINISHED","stepName":"A"}""";

    [Fact]
    public void CanRepeatStepsAfterClosingAndIgnoreUnrelatedEvents()
    {
        var run = new AgUiRun();
        var changes = 0;
        run.Changed += (_, _) => changes++;
        Assert.True(run.Apply(Start));
        Assert.False(run.Apply("""{"type":"TEXT_MESSAGE_START","role":"assistant","messageId":"m"}"""));
        Assert.False(run.Apply("""{"type":"STEP_STARTED","subagentRunId":"child","stepName":"A"}"""));
        run.Apply(BeginA);
        var initial = run.Steps;
        run.Apply(EndA);
        run.Apply(BeginA);
        run.Apply(EndA);
        run.Apply(Finish);
        Assert.Equal(6, changes);
        Assert.Equal("t", run.ThreadId);
        Assert.Equal("r", run.RunId);
        Assert.Equal(AgUiStatus.Completed, run.Status);
        Assert.Equal(AgUiStatus.Running, Assert.Single(initial).Status);
        Assert.Equal(2, run.Steps.Count);
        Assert.All(run.Steps, step => Assert.Equal(AgUiStatus.Completed, step.Status));
        Assert.Throws<JsonException>(() => run.Apply(BeginA));
        Assert.Throws<JsonException>(() => run.Apply(Start));
    }

    [Fact]
    public void RejectsMisorderedAmbiguousAndCrossRunEventsAtomically()
    {
        var run = new AgUiRun();
        Assert.Throws<JsonException>(() => run.Apply("""{"type":"RUN_STARTED","threadId":"t"}"""));
        Assert.Null(run.ThreadId);
        Assert.Throws<JsonException>(() => run.Apply(BeginA));
        run.Apply(Start);
        Assert.Throws<JsonException>(() => run.Apply(EndA));
        run.Apply(BeginA);
        Assert.Throws<JsonException>(() => run.Apply(BeginA));
        Assert.Throws<JsonException>(() => run.Apply(Finish));
        Assert.Throws<JsonException>(() => run.Apply("""{"type":"RUN_ERROR","message":"x","runId":"y"}"""));
        Assert.Equal(AgUiStatus.Running, Assert.Single(run.Steps).Status);
        run.Apply(EndA);
        Assert.Throws<JsonException>(() => run.Apply("""{"type":"RUN_FINISHED","threadId":"t","runId":"y"}"""));
        Assert.Throws<JsonException>(() => run.Apply("""{"type":"RUN_FINISHED","threadId":"t","runId":"r","outcome":{"type":"interrupt"}}"""));
        Assert.Equal(AgUiStatus.Running, run.Status);
        Assert.Null(run.Error);
    }

    [Fact]
    public void ErrorClosesOnlyActiveStepsAndIsTerminal()
    {
        var run = new AgUiRun();
        run.Apply(Start);
        run.Apply(BeginA);
        run.Apply("""{"type":"STEP_STARTED","stepName":"B"}""");
        run.Apply(EndA);
        run.Apply("""{"type":"RUN_ERROR","message":"test failure"}""");
        Assert.Equal(AgUiStatus.Failed, run.Status);
        Assert.Equal("test failure", run.Error);
        Assert.Equal(AgUiStatus.Completed, run.Steps[0].Status);
        Assert.Equal(AgUiStatus.Failed, run.Steps[1].Status);
        Assert.Throws<JsonException>(() => run.Apply(Finish));
    }
}
