namespace AxisKit.Core.Scene;

/// <summary>World coordinates in a right-handed coordinate system with Z up.</summary>
public readonly record struct ScenePoint(double X, double Y, double Z = 0)
{
    public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);

    public ScenePoint Offset(double x, double y, double z = 0) => new(X + x, Y + y, Z + z);
}

public sealed record SceneMarker(string Label, ScenePoint Position, bool Highlighted = false);

public sealed record ScenePath(IReadOnlyList<ScenePoint> Points, bool Highlighted = false);

/// <param name="Position">Center of the lower face.</param>
/// <param name="Width">Extent along the X axis.</param>
/// <param name="Depth">Extent along the Y axis.</param>
/// <param name="Height">Extent along the Z axis.</param>
/// <param name="IsRack">Draw shelves and crates within this box.</param>
public sealed record SceneBox(ScenePoint Position, double Width, double Depth, double Height, bool IsRack = false)
{
    public bool IsValid => Position.IsFinite && double.IsFinite(Width + Height + Depth)
                           && Width > 0 && Depth > 0 && Height > 0;
}

/// <param name="Label">An optional name, or an empty string for an unlabeled object.</param>
/// <param name="Position">Center of the footprint.</param>
/// <param name="Heading">Radians measured counterclockwise from +X towards +Y.</param>
/// <param name="Loaded">Show a container on the deck.</param>
public sealed record SceneVehicle(string Label, ScenePoint Position, double Heading = 0, bool Loaded = false);

/// <summary>A snapshot. Replace it to publish an update. Keep its collections stable while displayed.</summary>
public sealed record SceneFrame(
    IReadOnlyList<SceneMarker> Markers,
    IReadOnlyList<ScenePath> Paths,
    IReadOnlyList<SceneBox> Boxes,
    IReadOnlyList<SceneVehicle> Vehicles);
