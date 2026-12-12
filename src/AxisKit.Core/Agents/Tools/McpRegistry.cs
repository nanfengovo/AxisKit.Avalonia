using System.Diagnostics;

namespace AxisKit.Core.Agents.Tools;

public enum McpTransport { Stdio, StreamableHttp }
public sealed record McpServer(string Name, McpTransport Transport, string Target);
public enum McpHealth { Unknown, Checking, Ready, Failed }
public sealed record McpEntry(McpServer Server, McpHealth Health = McpHealth.Unknown, int ToolCount = 0, TimeSpan? Elapsed = null);

/// <summary>Owns UI-context server states. A transport, endpoint allowlist and authentication are host concerns.</summary>
public sealed class McpRegistry
{
    private readonly Dictionary<string, McpEntry> _entries = new(StringComparer.Ordinal);
    public IReadOnlyCollection<McpEntry> Entries => _entries.Values;
    public event EventHandler? Changed;

    public void Save(McpServer server, string? replacing = null)
    {
        ArgumentNullException.ThrowIfNull(server);
        if (string.IsNullOrWhiteSpace(server.Name) || server.Name.Length > 64 || server.Name != server.Name.Trim() ||
            server.Name.Any(char.IsControl) || string.IsNullOrWhiteSpace(server.Target) || server.Target.Length > 2048 ||
            server.Target.Any(char.IsControl) || !Enum.IsDefined(server.Transport))
            throw new ArgumentException("请填写有效的名称与连接目标");
        if (server.Transport == McpTransport.StreamableHttp &&
            (!Uri.TryCreate(server.Target, UriKind.Absolute, out var uri) ||
            (uri.Scheme != "https" && !(uri.Scheme == "http" && uri.IsLoopback)) ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0))
            throw new ArgumentException("请使用无凭据、查询和片段的 HTTPS 地址或本地 HTTP 地址");
        if (replacing != server.Name && _entries.ContainsKey(server.Name)) throw new ArgumentException("服务名称已存在");
        if (replacing != null && !_entries.Remove(replacing)) throw new ArgumentException("原服务已移除");
        _entries.Add(server.Name, new(server));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Remove(string name)
    {
        if (_entries.Remove(name)) Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task ProbeAsync(string name, Func<McpServer, CancellationToken, Task<int>> probe,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(probe);
        var current = _entries[name];
        if (current.Health == McpHealth.Checking || cancellationToken.IsCancellationRequested) return;
        var pending = new McpEntry(current.Server, McpHealth.Checking);
        _entries[name] = pending;
        Changed?.Invoke(this, EventArgs.Empty);
        var timer = Stopwatch.StartNew();
        McpEntry result;
        try
        {
            var count = await probe(pending.Server, cancellationToken).WaitAsync(cancellationToken);
            result = count >= 0 ? new(pending.Server, McpHealth.Ready, count, timer.Elapsed)
                : new(pending.Server, McpHealth.Failed);
        }
        catch (Exception) { result = new(pending.Server, McpHealth.Failed); }
        if (!ReferenceEquals(_entries.GetValueOrDefault(name), pending)) return;
        _entries[name] = cancellationToken.IsCancellationRequested ? current : result;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
