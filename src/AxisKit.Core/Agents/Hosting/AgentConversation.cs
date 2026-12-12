using System.Collections.Immutable;
using System.Text.Json;

namespace AxisKit.Core.Agents.Hosting;

/// <summary>
/// Single active turn per conversation, retaining the most recent 64 turns. Invoke SendAsync and
/// Stop on the owning context. Changed follows that context. A stopped stream cannot update a new turn.
/// </summary>
public sealed partial class AgentConversation
{
    private readonly IAgentHost _host;
    private CancellationTokenSource? _active;
    public string ThreadId { get; }
    public AgentCatalog Catalog { get; }
    public ImmutableList<AgentTurn> Turns { get; private set; } = [];
    public bool IsRunning => _active != null;
    public event EventHandler? Changed;

    public AgentConversation(string threadId, AgentCatalog catalog, IAgentHost host)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(threadId);
        if (threadId.Length > 256) throw new ArgumentOutOfRangeException(nameof(threadId));
        ThreadId = threadId;
        Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    public async Task SendAsync(AgentPrompt prompt, AgentCapability? capability = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt.Text);
        if (IsRunning) throw new InvalidOperationException("Stop the active turn before sending again.");
        if (capability != null && Catalog.Find(capability.Kind, capability.Source, capability.Id) != capability)
            throw new ArgumentException("Selection does not match this catalog.", nameof(capability));

        var request = new AgentRequest(ThreadId, Guid.NewGuid().ToString("N"),
            prompt with { Entities = prompt.Entities.ToImmutableArray() }, capability,
            Turns.FindAll(t => t.Status == AgentTurnStatus.Completed));
        var reply = new AgentReply(request);
        using var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _active = source;
        if (Turns.Count == 64) Turns = Turns.RemoveAt(0);
        Turns = Turns.Add(reply.Turn);
        string? error = null;
        try
        {
            Changed?.Invoke(this, EventArgs.Empty);
            source.Token.ThrowIfCancellationRequested();
            await foreach (var json in _host.StreamAsync(request, source.Token))
            {
                if (_active != source || source.IsCancellationRequested) return;
                if (!reply.Apply(json)) continue;
                if (reply.Turn.Status != AgentTurnStatus.Running) return;
                Turns = Turns.SetItem(Turns.Count - 1, reply.Turn);
                Changed?.Invoke(this, EventArgs.Empty);
                if (_active != source || source.IsCancellationRequested) return;
            }
            error = "Incomplete AG-UI stream.";
        }
        catch (JsonException) { error = "Invalid AG-UI event."; }
        catch (Exception) { error = "Agent host unavailable."; } // Never expose raw transport exceptions.
        finally
        {
            if (_active == source)
            {
                _active = null;
                var result = source.IsCancellationRequested
                    ? reply.Turn with { Status = AgentTurnStatus.Cancelled, Error = null }
                    : error != null ? reply.Turn with { Status = AgentTurnStatus.Failed, Error = error } : reply.Turn;
                Turns = Turns.SetItem(Turns.Count - 1, result);
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public bool Stop()
    {
        if (_active is not { } source) return false;
        _active = null;
        Turns = Turns.SetItem(Turns.Count - 1, Turns[^1] with { Status = AgentTurnStatus.Cancelled });
        try { source.Cancel(); }
        catch (AggregateException) { /* A faulty host cancellation callback must not escape into the UI. */ }
        finally { Changed?.Invoke(this, EventArgs.Empty); }
        return true;
    }
}
