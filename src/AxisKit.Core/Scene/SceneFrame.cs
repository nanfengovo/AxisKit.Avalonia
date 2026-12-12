namespace AxisKit.Core.Scene;

/// <summary>World coordinates in a right-handed coordinate system with Z up.</summary>
public readonly record struct ScenePoint(double X, double Y, double Z = 0)
{
    public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);

    public ScenePoint Offset(double x, double y, double z = 0) => new(X + x, Y + y, Z + z);
}

public enum SceneObjectKind { Vehicle, Marker, Path, Box }

/// <summary>A stable identity within a scene. The same ID may appear in different kinds.</summary>
public sealed record SceneTarget(SceneObjectKind Kind, string Id);

public sealed record SceneMarker(string Label, ScenePoint Position, bool Highlighted = false)
{
    public string? Id { get; init; }
    public SceneTarget Target => new(SceneObjectKind.Marker, Id ?? Label);
}

public sealed record ScenePath(IReadOnlyList<ScenePoint> Points, bool Highlighted = false)
{
    public string? Id { get; init; }
    public SceneTarget? Target => Id is null ? null : new(SceneObjectKind.Path, Id);
}

/// <param name="Position">Center of the lower face.</param>
/// <param name="Width">Extent along the X axis.</param>
/// <param name="Depth">Extent along the Y axis.</param>
/// <param name="Height">Extent along the Z axis.</param>
/// <param name="IsRack">Draw shelves and crates within this box.</param>
public sealed record SceneBox(ScenePoint Position, double Width, double Depth, double Height, bool IsRack = false)
{
    public string? Id { get; init; }
    public SceneTarget? Target => Id is null ? null : new(SceneObjectKind.Box, Id);
    public bool IsValid => Position.IsFinite && double.IsFinite(Width + Height + Depth)
                           && Width > 0 && Depth > 0 && Height > 0;
}

/// <param name="Label">An optional name, or an empty string for an unlabeled object.</param>
/// <param name="Position">Center of the footprint.</param>
/// <param name="Heading">Radians measured counterclockwise from +X towards +Y.</param>
/// <param name="Loaded">Show a container on the deck.</param>
public sealed record SceneVehicle(string Label, ScenePoint Position, double Heading = 0, bool Loaded = false)
{
    public string? Id { get; init; }
    public SceneTarget Target => new(SceneObjectKind.Vehicle, Id ?? Label);
}

/// <summary>A snapshot. Replace it to publish an update. Keep its collections stable while displayed.</summary>
public sealed partial record SceneFrame(
    IReadOnlyList<SceneMarker> Markers,
    IReadOnlyList<ScenePath> Paths,
    IReadOnlyList<SceneBox> Boxes,
    IReadOnlyList<SceneVehicle> Vehicles)
{
    /// <summary>Identities safe for lookup and keyboard navigation. Ambiguous IDs are excluded.</summary>
    public IReadOnlyList<SceneTarget> GetTargets()
    {
        IEnumerable<SceneTarget?> Enumerate()
        {
            foreach (var v in Vehicles)
                if (v.Position.IsFinite && double.IsFinite(v.Heading)) yield return v.Target;
            foreach (var m in Markers)
                if (m.Position.IsFinite) yield return m.Target;
            foreach (var p in Paths)
                if (p.Id is not null && p.Points.Count > 1 && p.Points.All(a => a.IsFinite)) yield return p.Target;
            foreach (var b in Boxes)
                if (b.IsValid) yield return b.Target;
        }

        return Enumerate().OfType<SceneTarget>().Where(t => !string.IsNullOrWhiteSpace(t.Id))
            .GroupBy(t => t).Where(g => g.Count() == 1).Select(g => g.Key).ToArray();
    }
}
