using System.Collections.Immutable;

namespace AxisKit.Core.Agents;

public sealed record AgentEntity(string Id, string Label);
public sealed record AgentPrompt(string Text, IReadOnlyList<AgentEntity> Entities);
public sealed record SpatialPrompt(string Label, string Text, AgentEntity? Entity = null);
public sealed record AgentSuggestion(int Start, int End, string Label, AgentEntity? Entity = null);

/// <summary>Entity references stay separate from user text, including during deletion or submission.</summary>
public sealed class AgentDraft
{
    public ImmutableList<AgentEntity> Mentions { get; private set; } = [];

    public bool Mention(AgentEntity entity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entity.Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(entity.Label);
        if (Mentions.Any(item => item.Id == entity.Id)) return false;
        Mentions = Mentions.Add(entity);
        return true;
    }

    public void Remove(string id) => Mentions = Mentions.RemoveAll(item => item.Id == id);
    public void Clear() => Mentions = [];

    public IReadOnlyList<AgentSuggestion> Suggest(string text, int caret, IEnumerable<AgentEntity> entities,
        IEnumerable<string> commands)
    {
        if (caret < 1 || caret > text.Length) return [];
        var start = caret;
        while (start > 0 && !char.IsWhiteSpace(text[start - 1])) start--;
        if (start == caret || text[start] is not ('@' or '/')) return [];
        var query = text[(start + 1)..caret];
        bool Matches(string value) => value.Contains(query, StringComparison.OrdinalIgnoreCase);
        var suggestions = text[start] == '@'
            ? entities.Where(item => (Matches(item.Id) || Matches(item.Label)) && !Mentions.Any(m => m.Id == item.Id))
                .Select(item => new AgentSuggestion(start, caret, "@" + item.Label, item))
            : commands.Select(value => value.TrimStart('/')).Where(Matches)
                .Select(command => new AgentSuggestion(start, caret, "/" + command));
        return suggestions.Take(6).ToArray();
    }
}
