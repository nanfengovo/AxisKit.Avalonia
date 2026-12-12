using System.Text;
using AxisKit.Core.Agents.Tools;

namespace AxisKit.Hosting.Skills;

/// <summary>Read direct child manifests in a host-controlled, stable directory. Never executes skill code.</summary>
public static class SkillDirectory
{
    private const int MaxBytes = 256 * 1024;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public static SkillRegistry Load(string trustedRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(trustedRoot);
        var root = new DirectoryInfo(trustedRoot);
        if (!root.Exists) throw new DirectoryNotFoundException(root.FullName);
        if (root.LinkTarget != null) throw new InvalidDataException("Use a local directory, not a link.");
        var registry = new SkillRegistry();
        var buffer = new byte[MaxBytes + 1];
        var count = 0;
        foreach (var dir in root.EnumerateDirectories())
        {
            if (++count > 256) throw new InvalidDataException("Too many skill directories.");
            if (dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
            var file = new FileInfo(Path.Combine(dir.FullName, "SKILL.md"));
            if (!file.Exists || file.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
            using var stream = file.OpenRead();
            var length = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            if (length > MaxBytes) throw new InvalidDataException("Skill document exceeds 256 KiB.");
            var manifest = SkillManifest.Parse(Utf8.GetString(buffer, 0, length));
            if (!string.Equals(dir.Name, manifest.Name, StringComparison.Ordinal))
                throw new InvalidDataException("Skill name must match its directory.");
            registry.Add(manifest);
        }
        return registry;
    }
}
