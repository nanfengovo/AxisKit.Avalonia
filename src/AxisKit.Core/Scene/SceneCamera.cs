namespace AxisKit.Core.Scene;

/// <summary>A screen coordinate in DIPs and a world-space depth increasing toward the observer.</summary>
public readonly record struct ProjectedPoint(double X, double Y, double Depth);

/// <summary>An orthographic camera. Angles are in radians. The XY plane is horizontal.</summary>
public sealed class SceneCamera
{
    private readonly double _cosYaw;
    private readonly double _sinYaw;
    private readonly double _cosPitch;
    private readonly double _sinPitch;
    private readonly ScenePoint _center;
    private readonly double _originX;
    private readonly double _originY;

    public double Scale { get; }
    public double Foreshortening => _sinPitch;

    /// <summary>Frame a bounding box between two opposite corners, with zoom relative to that fit.</summary>
    public SceneCamera(ScenePoint min, ScenePoint max, double width, double height,
        double yaw = Math.PI / 8, double pitch = Math.PI / 5, double zoom = 1)
        : this(min, max, width, height, yaw, pitch, zoom, false) { }

    /// <summary>Project a vertical elevation. No unique intersection with a horizontal plane exists.</summary>
    public static SceneCamera Elevation(ScenePoint min, ScenePoint max, double width, double height,
        double yaw = 0, double zoom = 1) => new(min, max, width, height, yaw, 0, zoom, true);

    private SceneCamera(ScenePoint min, ScenePoint max, double width, double height,
        double yaw, double pitch, double zoom, bool elevation)
    {
        if (!min.IsFinite || !max.IsFinite || min.X >= max.X || min.Y >= max.Y || min.Z > max.Z)
            throw new ArgumentException("Expected ordered corners and a nonempty footprint.");
        if (!double.IsFinite(width) || width <= 0)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (!double.IsFinite(height) || height <= 0)
            throw new ArgumentOutOfRangeException(nameof(height));
        if (!double.IsFinite(zoom) || zoom <= 0)
            throw new ArgumentOutOfRangeException(nameof(zoom));
        if (!double.IsFinite(yaw))
            throw new ArgumentOutOfRangeException(nameof(yaw));
        if (!elevation && (!double.IsFinite(pitch) || pitch <= 0 || pitch > Math.PI / 2))
            throw new ArgumentOutOfRangeException(nameof(pitch));

        (_sinYaw, _cosYaw) = Math.SinCos(yaw);
        (_sinPitch, _cosPitch) = Math.SinCos(pitch);
        _center = new(min.X / 2 + max.X / 2, min.Y / 2 + max.Y / 2, min.Z / 2 + max.Z / 2);
        _originX = width / 2;
        _originY = height / 2;
        var dx = max.X - min.X;
        var dy = max.Y - min.Y;
        var spanX = Math.Abs(_cosYaw) * dx + Math.Abs(_sinYaw) * dy;
        var spanY = (Math.Abs(_sinYaw) * dx + Math.Abs(_cosYaw) * dy) * _sinPitch
                    + (max.Z - min.Z) * _cosPitch;
        Scale = zoom * Math.Min(width / spanX, height / spanY);
        if (!double.IsFinite(Scale) || Scale <= 0)
            throw new ArgumentException("The projected extent is outside the supported numeric range.");
    }

    public ProjectedPoint Project(ScenePoint point)
    {
        var x = point.X - _center.X;
        var y = point.Y - _center.Y;
        var z = point.Z - _center.Z;
        var toward = _sinYaw * x - _cosYaw * y;
        return new(_originX + Scale * (_cosYaw * x + _sinYaw * y),
            _originY + Scale * (_sinPitch * toward - _cosPitch * z),
            _cosPitch * toward + _sinPitch * z);
    }

    /// <summary>Intersect the pointer ray with a plane at a known elevation.</summary>
    public ScenePoint Unproject(double screenX, double screenY, double z = 0)
    {
        if (_sinPitch == 0)
            throw new InvalidOperationException("An elevation cannot be unprojected to a unique ground point.");
        var right = (screenX - _originX) / Scale;
        var toward = ((screenY - _originY) / Scale + _cosPitch * (z - _center.Z)) / _sinPitch;
        return new(_center.X + right * _cosYaw + toward * _sinYaw,
            _center.Y + right * _sinYaw - toward * _cosYaw, z);
    }
}
