namespace AxisKit.Avalonia.Scene;

public sealed partial class SceneViewport
{
    internal void MatchCamera(SceneViewport source)
    {
        if (_yaw == source._yaw && _pitch == source._pitch && _zoom == source._zoom) return;
        SetView(source._yaw, source._pitch, source._zoom, source._pitch == 0);
    }
}
