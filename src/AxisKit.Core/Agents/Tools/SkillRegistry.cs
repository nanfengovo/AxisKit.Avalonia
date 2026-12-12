using System.Collections.Immutable;

namespace AxisKit.Core.Agents.Tools;

/// <summary>Display metadata from a host-approved SKILL.md. No script, YAML tag or URI is evaluated.</summary>
public sealed class SkillManifest
{
    public string Name { get; }
    public string Description { get; }
    public string Version { get; }
    public ImmutableArray<string> Dependencies { get; }
    public string Instructions { get; }

    public SkillManifest(string name, string description, string version, IEnumerable<string> dependencies, string instructions)
    {
        Name = CheckName(name);
        if (string.IsNullOrWhiteSpace(description) || description.Length > 1024 ||
            string.IsNullOrWhiteSpace(version) || version.Length > 64)
            throw new FormatException("技能摘要或版本无效");
        Description = description;
        Version = version;
        Dependencies = [.. dependencies.Select(CheckName).Distinct(StringComparer.Ordinal)];
        if (Dependencies.Contains(name)) throw new FormatException("技能不能依赖自身");
        Instructions = instructions ?? throw new ArgumentNullException(nameof(instructions));
    }

    private static string CheckName(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > 64 || name.StartsWith('-') || name.EndsWith('-') ||
            name.Contains("--", StringComparison.Ordinal) ||
            name.Any(c => c != '-' && !char.IsAsciiDigit(c) && !char.IsAsciiLetterLower(c)))
            throw new FormatException("技能标识需使用小写字母、数字和单个连字符");
        return name;
    }

    /// <summary>Parses a bounded front matter subset. Hosts with full YAML can supply typed metadata directly.</summary>
    public static SkillManifest Parse(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        if (markdown.Length > 262144) throw new FormatException("技能文档过长");
        var lines = markdown.TrimStart('\uFEFF').ReplaceLineEndings("\n").Split('\n');
        var end = Array.IndexOf(lines, "---", 1);
        if (lines[0] != "---" || end < 1) throw new FormatException("缺少 SKILL.md 元数据分隔符");
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        var parent = "";
        for (var i = 1; i < end; i++)
        {
            var line = lines[i].TrimEnd();
            if (line.Length == 0 || line.TrimStart().StartsWith('#')) continue;
            var split = line.IndexOf(':');
            if (split < 1) throw new FormatException("需要键值形式的技能元数据");
            var key = line[..split].Trim();
            var value = line[(split + 1)..].Trim();
            if (char.IsWhiteSpace(line[0]))
            {
                if (parent != "metadata") throw new FormatException("仅支持 metadata 下的扩展字段");
                key = "metadata." + key;
            }
            else parent = key;
            if (value is ">" or ">-" or "|" or "|-")
            {
                var block = new List<string>();
                while (i + 1 < end && (lines[i + 1].Length == 0 || char.IsWhiteSpace(lines[i + 1][0])))
                    block.Add(lines[++i].Trim());
                value = string.Join(value[0] == '>' ? " " : "\n", block).Trim();
            }
            if (!fields.TryAdd(key, Unquote(value))) throw new FormatException("技能字段重复");
        }

        var deps = fields.GetValueOrDefault("metadata.dependencies", fields.GetValueOrDefault("dependencies", ""));
        return new SkillManifest(fields.GetValueOrDefault("name", ""), fields.GetValueOrDefault("description", ""),
            fields.GetValueOrDefault("metadata.version", fields.GetValueOrDefault("version", "—")),
            deps.Trim('[', ']').Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Unquote),
            string.Join("\n", lines[(end + 1)..]).Trim());
    }

    private static string Unquote(string text) =>
        text.Length >= 2 && text[0] is '\'' or '"' && text[^1] == text[0] ? text[1..^1] : text;
}

public sealed record SkillEntry(SkillManifest Manifest, bool Installed = false, bool Enabled = false);

/// <summary>Session-local installation state. Dependency changes are explicit and never run code.</summary>
public sealed class SkillRegistry
{
    private readonly Dictionary<string, SkillEntry> _entries = new(StringComparer.Ordinal);
    public IReadOnlyCollection<SkillEntry> Entries => _entries.Values;
    public event EventHandler? Changed;

    public void Add(SkillManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (!_entries.TryAdd(manifest.Name, new SkillEntry(manifest)))
            throw new InvalidOperationException("技能标识已存在");
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Install(string name)
    {
        if (!_entries[name].Installed) Update(name, true, false);
    }
    public void Uninstall(string name) => Update(name, false, false);
    public void SetEnabled(string name, bool enabled)
    {
        if (!_entries[name].Installed) throw new InvalidOperationException("请先安装技能");
        Update(name, true, enabled);
    }

    private void Update(string name, bool install, bool enable)
    {
        var current = _entries[name];
        if (install)
        {
            foreach (var dep in current.Manifest.Dependencies)
                if (!_entries.TryGetValue(dep, out var entry) || !entry.Installed || enable && !entry.Enabled)
                    throw new InvalidOperationException($"请先{(enable ? "启用" : "安装")} {dep}");
        }
        if (!enable)
        {
            var dependent = Entries.FirstOrDefault(e => e.Manifest.Dependencies.Contains(name) &&
                (install ? e.Enabled : e.Installed));
            if (dependent != null) throw new InvalidOperationException($"{dependent.Manifest.Name} 正在依赖此技能");
        }
        _entries[name] = current with { Installed = install, Enabled = enable };
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
