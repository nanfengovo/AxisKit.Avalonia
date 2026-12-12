namespace AxisKit.Core.Scene;

[Flags]
public enum SceneLayers
{
    None = 0,
    Markers = 1,
    Network = 2,
    Route = 4,
    Prediction = 8,
    All = Markers | Network | Route | Prediction
}

/// <summary>An illustrative alternative. Both estimates come from the host, in the same time horizon.</summary>
public sealed class GhostPathLayer
{
    public GhostPathLayer(IEnumerable<ScenePoint> points, TimeSpan currentDuration, TimeSpan estimatedDuration)
    {
        ArgumentNullException.ThrowIfNull(points);
        var snapshot = points.ToArray();
        if (snapshot.Length < 2 || snapshot.Any(p => !p.IsFinite))
            throw new ArgumentException("Expected at least two finite points.", nameof(points));
        if (currentDuration < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(currentDuration));
        if (estimatedDuration < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(estimatedDuration));
        Points = Array.AsReadOnly(snapshot);
        CurrentDuration = currentDuration;
        EstimatedDuration = estimatedDuration;
    }

    public IReadOnlyList<ScenePoint> Points { get; }
    public TimeSpan CurrentDuration { get; }
    public TimeSpan EstimatedDuration { get; }
    /// <summary>Negative when the alternative is faster.</summary>
    public TimeSpan DurationDelta => EstimatedDuration - CurrentDuration;
}

/// <summary>Immutable information for a user-confirmed reference, independent of the view or camera.</summary>
public sealed record SceneAnchor(SceneTarget Target, string Label, ScenePoint Position, ScenePoint Attachment, string Status);

public sealed partial record SceneFrame
{
    public SceneFrame WithLayers(SceneLayers layers)
    {
        const SceneLayers paths = SceneLayers.Network | SceneLayers.Route;
        if ((layers & (paths | SceneLayers.Markers)) == (paths | SceneLayers.Markers))
            return this;
        return this with
        {
            Markers = layers.HasFlag(SceneLayers.Markers) ? Markers : [],
            Paths = (layers & paths) == paths ? Paths :
                Paths.Where(p => layers.HasFlag(p.Highlighted ? SceneLayers.Route : SceneLayers.Network)).ToArray()
        };
    }

    /// <summary>Resolve only a currently visible, unique identity. Paths use their middle segment.</summary>
    public SceneAnchor? Resolve(SceneTarget target)
    {
        if (!GetTargets().Contains(target))
            return null;
        string Name(string label) => string.IsNullOrWhiteSpace(label) ? target.Id : label;
        switch (target.Kind)
        {
            case SceneObjectKind.Vehicle:
                var v = Vehicles.First(v => v.Position.IsFinite && double.IsFinite(v.Heading) && v.Target == target);
                return new(target, Name(v.Label), v.Position, v.Position.Offset(0, 0, v.Loaded ? 1.2 : .62),
                    v.Loaded ? "载货" : "空载");
            case SceneObjectKind.Marker:
                var m = Markers.First(m => m.Position.IsFinite && m.Target == target);
                return new(target, Name(m.Label), m.Position, m.Position, m.Highlighted ? "重点地标" : "地标");
            case SceneObjectKind.Box:
                var b = Boxes.First(b => b.IsValid && b.Target == target);
                return new(target, b.Id!, b.Position, b.Position.Offset(0, 0, b.Height), b.IsRack ? "货架" : "静态物体");
            case SceneObjectKind.Path:
                var p = Paths.First(p => p.Target == target && p.Points.Count > 1 && p.Points.All(a => a.IsFinite));
                var i = p.Points.Count / 2;
                var a = p.Points[i - 1];
                var c = p.Points[i];
                var middle = new ScenePoint(a.X / 2 + c.X / 2, a.Y / 2 + c.Y / 2, a.Z / 2 + c.Z / 2);
                return new(target, p.Id!, middle, middle, p.Highlighted ? "当前路线" : "路网");
            default:
                return null;
        }
    }
}
