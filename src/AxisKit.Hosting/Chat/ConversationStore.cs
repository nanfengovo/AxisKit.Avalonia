using System.Text.Json;
using System.Text.Json.Serialization;
using AxisKit.Core.Agents.Hosting;
using AxisKit.Core.Agents.Messaging;

namespace AxisKit.Hosting.Chat;

public sealed record ConversationWorkspace(ConversationIndex Index, IReadOnlyDictionary<string, AgentConversation> Sessions);

internal sealed record ChatSnapshot(int Version, string? SelectedId, ConversationEntry[] Entries,
    Dictionary<string, AgentTurn[]> Sessions);

[JsonSerializable(typeof(ChatSnapshot))]
internal partial class ChatStorageJson : JsonSerializerContext;

/// <summary>
/// Local JSON in a trusted, user-specific directory. The host controls permissions, encryption and lifecycle.
/// One writer per file. Attachments and service credentials are not captured.
/// </summary>
public static class ConversationStore
{
    private const int MaxBytes = 16 * 1024 * 1024;

    public static async Task SaveAsync(string path, ConversationWorkspace workspace, CancellationToken token = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(workspace);
        token.ThrowIfCancellationRequested();
        var index = workspace.Index;
        var sessions = new Dictionary<string, AgentTurn[]>(StringComparer.Ordinal);
        foreach (var pair in workspace.Sessions)
        {
            if (pair.Value.IsRunning || pair.Key != pair.Value.ThreadId ||
                !index.Entries.Any(entry => entry.Id == pair.Key))
                throw new InvalidOperationException("Stop active turns and reconcile the index before saving.");
            sessions.Add(pair.Key, pair.Value.Turns.ToArray());
        }
        var snapshot = new ChatSnapshot(1, index.SelectedId, index.Entries.ToArray(), sessions);
        path = Path.GetFullPath(path);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None, Options = FileOptions.Asynchronous
        };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        try
        {
            await using (var stream = new FileStream(temp, options))
            {
                await JsonSerializer.SerializeAsync(stream, snapshot, ChatStorageJson.Default.ChatSnapshot, token);
                await stream.FlushAsync(token);
                if (stream.Length > MaxBytes) throw new InvalidDataException("Conversation file exceeds 16 MiB.");
            }
            token.ThrowIfCancellationRequested();
            File.Move(temp, path, overwrite: true);
        }
        finally { File.Delete(temp); }
    }

    public static async Task<ConversationWorkspace> LoadAsync(string path, AgentCatalog catalog, IAgentHost host,
        CancellationToken token = default)
    {
        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 16384, true);
        if (file.Length > MaxBytes) throw new InvalidDataException("Conversation file exceeds 16 MiB.");
        var bytes = new byte[(int)file.Length];
        await file.ReadExactlyAsync(bytes, token);
        var snapshot = JsonSerializer.Deserialize(bytes, ChatStorageJson.Default.ChatSnapshot);
        if (snapshot is not { Version: 1, Entries: not null, Sessions: not null })
            throw new InvalidDataException("Unsupported conversation archive.");
        var index = new ConversationIndex(snapshot.Entries);
        if (snapshot.SelectedId != null) index.Select(snapshot.SelectedId);
        var sessions = new Dictionary<string, AgentConversation>(StringComparer.Ordinal);
        foreach (var (key, turns) in snapshot.Sessions)
        {
            if (!index.Entries.Any(e => e.Id == key)) throw new InvalidDataException("Missing conversation metadata.");
            sessions.Add(key, AgentConversation.Restore(key, catalog, host, turns));
        }
        return new(index, sessions);
    }
}
