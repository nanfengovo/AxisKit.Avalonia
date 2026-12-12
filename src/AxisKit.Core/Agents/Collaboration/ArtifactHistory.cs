using System.Collections.Immutable;

namespace AxisKit.Core.Agents.Collaboration;

public sealed record ArtifactRevision(string Id, string FileName, string MediaType, string Text, string TaskId);
public enum EditKind { Unchanged, Insert, Remove }
public readonly record struct LineEdit(EditKind Kind, string Text);

/// <summary>Ordered, immutable text revisions. Binary resources stay with the host.</summary>
public sealed class ArtifactHistory(IEnumerable<ArtifactRevision> revisions)
{
    public ImmutableArray<ArtifactRevision> Revisions { get; } = Validate(revisions);

    private static ImmutableArray<ArtifactRevision> Validate(IEnumerable<ArtifactRevision> revisions)
    {
        var items = revisions.ToImmutableArray();
        if (items.Any(r => string.IsNullOrWhiteSpace(r.Id) || r.Text == null || r.Text.Length > 1_048_576)
            || items.DistinctBy(r => r.Id).Count() != items.Length)
            throw new ArgumentException("Expected unique revision IDs and at most 1 Mi UTF-16 units per file.");
        return items;
    }

    // Bound LCS space. Large documents use a linear prefix/suffix comparison.
    public static IEnumerable<LineEdit> Compare(string before, string after)
    {
        var a = before.ReplaceLineEndings("\n").Split('\n');
        var b = after.ReplaceLineEndings("\n").Split('\n');
        var i = 0;
        while (i < a.Length && i < b.Length && a[i] == b[i])
            yield return new(EditKind.Unchanged, a[i++]);
        var j = i;
        var m = a.Length;
        var n = b.Length;
        while (m > i && n > j && a[m - 1] == b[n - 1]) { m--; n--; }
        if ((long)(m - i + 1) * (n - j + 1) <= 262144)
        {
            var start = i;
            var lcs = new int[m - start + 1, n - start + 1];
            for (int x = m - 1; x >= start; --x)
            for (int y = n - 1; y >= start; --y)
                lcs[x - start, y - start] = a[x] == b[y] ? 1 + lcs[x - start + 1, y - start + 1]
                    : Math.Max(lcs[x - start + 1, y - start], lcs[x - start, y - start + 1]);
            while (i < m && j < n)
            {
                if (a[i] == b[j]) { yield return new(EditKind.Unchanged, a[i++]); j++; }
                else if (lcs[i - start + 1, j - start] >= lcs[i - start, j - start + 1])
                    yield return new(EditKind.Remove, a[i++]);
                else yield return new(EditKind.Insert, b[j++]);
            }
        }
        while (i < m) yield return new(EditKind.Remove, a[i++]);
        while (j < n) yield return new(EditKind.Insert, b[j++]);
        while (i < a.Length) yield return new(EditKind.Unchanged, a[i++]);
    }
}
