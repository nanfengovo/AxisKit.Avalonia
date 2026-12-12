using AxisKit.Core.Scene;

namespace AxisKit.Tests.Scene;

public sealed class SceneCameraTests
{
    [Theory]
    [InlineData(0, 90)]
    [InlineData(15, 23)]
    [InlineData(115, 45)]
    [InlineData(-178, 72)]
    [InlineData(310, 10)]
    public void EveryCornerFitsAndScreenCoordinatesRoundTrip(double yaw, double pitch)
    {
        var low = new ScenePoint(-5, -17, -2);
        var high = new ScenePoint(12, 2, 13);
        var camera = new SceneCamera(low, high, 640, 360, yaw * Math.PI / 180, pitch * Math.PI / 180);
        foreach (var x in new[] { low.X, high.X })
            foreach (var y in new[] { low.Y, high.Y })
                foreach (var z in new[] { low.Z, high.Z })
                {
                    var p = camera.Project(new(x, y, z));
                    Assert.InRange(p.X, -1e-8, 640 + 1e-8);
                    Assert.InRange(p.Y, -1e-8, 360 + 1e-8);
                    var restored = camera.Unproject(p.X, p.Y, z);
                    Assert.Equal(x, restored.X, 9);
                    Assert.Equal(y, restored.Y, 9);
                    Assert.Equal(z, restored.Z);
                }
    }

    [Fact]
    public void HeightChangesDepthAndProjectsUp()
    {
        var camera = new SceneCamera(new(-2, -2), new(2, 2, 3), 500, 250);
        var bottom = camera.Project(default);
        var top = camera.Project(new(0, 0, 3));
        Assert.Equal(bottom.X, top.X);
        Assert.True(top.Y < bottom.Y);
        Assert.True(top.Depth > bottom.Depth);
    }

    [Fact]
    public void InvalidProjectionParametersAreRejected()
    {
        Assert.Throws<ArgumentException>(() => new SceneCamera(default, default, 400, 200));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneCamera(default, new(1, 1), 400, 200, pitch: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneCamera(default, new(1, 1), 400, 200, zoom: double.NaN));
    }

    [Theory]
    [InlineData(-1, -7, -3)]
    [InlineData(.2, -4, -2)]
    [InlineData(.5, 0, 0)]
    [InlineData(.8, 4, 2)]
    [InlineData(2, 7, 3)]
    public void WorkshopFollowsTheHighlightedRoute(double progress, double x, double y)
    {
        var frame = SceneSamples.Workshop(progress);
        Assert.Single(frame.Paths, p => p.Highlighted);
        Assert.Equal(new ScenePoint(x, y), Assert.Single(frame.Vehicles).Position);
    }
}
