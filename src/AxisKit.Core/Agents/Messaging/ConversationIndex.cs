using System.Collections.Immutable;

namespace AxisKit.Core.Agents.Messaging;

public sealed record ConversationEntry(string Id, string Title, string Group, string Summary = "", bool Pinned = false);

/// <summary>Conversation metadata in most-recent-first order. No transcripts, credentials or persistence.</summary>
public sealed class ConversationIndex
{
    public ImmutableList<ConversationEntry> Entries { get; private set; } = [];
    public string? SelectedId { get; private set; }
    public event EventHandler? Changed;

    public ConversationIndex(IEnumerable<ConversationEntry> entries)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            Validate(entry);
            if (!ids.Add(entry.Id)) throw new ArgumentException("Duplicate thread ID.", nameof(entries));
            Entries = Entries.Add(entry);
        }
        SelectedId = Entries.FirstOrDefault()?.Id;
    }

    public IEnumerable<ConversationEntry> Search(string query)
    {
        query = query.Trim();
        return Entries.Where(entry => $"{entry.Title} {entry.Group} {entry.Summary} {entry.Id}"
            .Contains(query, StringComparison.OrdinalIgnoreCase)).OrderByDescending(entry => entry.Pinned);
    }

    public void Add(ConversationEntry entry)
    {
        Validate(entry);
        if (Entries.Any(e => e.Id == entry.Id)) throw new ArgumentException("Duplicate thread ID.", nameof(entry));
        Entries = Entries.Insert(0, entry);
        SelectedId = entry.Id;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Select(string id)
    {
        if (SelectedId == id) return;
        _ = IndexOf(id);
        SelectedId = id;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Rename(string id, string title)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        var index = IndexOf(id);
        Entries = Entries.SetItem(index, Entries[index] with { Title = title.Trim() });
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void TogglePin(string id)
    {
        var index = IndexOf(id);
        Entries = Entries.SetItem(index, Entries[index] with { Pinned = !Entries[index].Pinned });
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Remove(string id)
    {
        Entries = Entries.RemoveAt(IndexOf(id));
        if (SelectedId == id) SelectedId = Entries.FirstOrDefault()?.Id;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static void Validate(ConversationEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentException.ThrowIfNullOrWhiteSpace(entry.Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(entry.Title);
        ArgumentException.ThrowIfNullOrWhiteSpace(entry.Group);
    }

    private int IndexOf(string id)
    {
        var index = Entries.FindIndex(e => e.Id == id);
        return index < 0 ? throw new KeyNotFoundException("Unknown thread.") : index;
    }
}
