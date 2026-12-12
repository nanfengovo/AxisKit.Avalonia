using AxisKit.Core;
using AxisKit.Core.Feedback;

namespace AxisKit.Tests.Feedback;

public sealed class FeedbackStateTests
{
    private sealed class ManualTime : TimeProvider
    {
        private long _time;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _time;
        public void Advance(int seconds) => _time += TimeSpan.FromSeconds(seconds).Ticks;
    }

    [Fact]
    public void PausedMessageRetainsItsRemainingLifetime()
    {
        var time = new ManualTime();
        var queue = new MessageQueue(clock: time);
        var first = queue.Add("first", Tone.Info, TimeSpan.FromSeconds(4));
        queue.Add("second", Tone.Success, TimeSpan.FromSeconds(5));
        time.Advance(1);
        queue.Pause(first.Id);
        Assert.Equal(TimeSpan.FromSeconds(4), queue.Expire());
        time.Advance(9);
        Assert.Null(queue.Expire());
        Assert.Equal(first, Assert.Single(queue.Items));
        queue.Resume(first.Id);
        Assert.Equal(TimeSpan.FromSeconds(3), queue.Expire());
        time.Advance(3);
        Assert.Null(queue.Expire());
        Assert.Empty(queue.Items);
    }

    [Fact]
    public void EvictionDoesNotAllowStaleDismissalsToRemoveNewerMessages()
    {
        var queue = new MessageQueue(1);
        var old = queue.Add("saved");
        var current = queue.Add("saved");
        Assert.False(queue.Dismiss(old.Id));
        Assert.Equal(current, Assert.Single(queue.Items));
        Assert.True(queue.Dismiss(current.Id));
        Assert.Throws<ArgumentOutOfRangeException>(() => queue.Add("invalid", duration: TimeSpan.Zero));
        Assert.Throws<ArgumentException>(() => queue.Add(" "));
    }

    [Fact]
    public async Task FirstDecisionWins()
    {
        var prompt = new Prompt(PromptKind.Dialog, "Apply changes?", "Apply", "Cancel");
        Assert.True(prompt.Cancel());
        Assert.False(prompt.Confirm());
        Assert.False(await prompt.Result);
    }
}
