namespace AxisKit.Core.Scene;

/// <summary>A synthetic sample in world units, independent of any transport or scheduler.</summary>
public static class SceneSamples
{
    private static readonly IReadOnlyList<ScenePoint> Route = [new(-7, -3), new(-4, -3), new(-4, 0), new(4, 0), new(4, 3), new(7, 3)];
    private static readonly double[] Lengths = Route.Zip(Route.Skip(1),
        (a, b) => double.Hypot(a.X - b.X, a.Y - b.Y)).ToArray();

    private static readonly SceneFrame WorkshopLayout = new(
        [
            new("A · 01", new(-7, -3), true), new("A · 02", new(-7, 0)), new("A · 03", new(-7, 3)),
            new("B · 01", new(7, -3)), new("B · 02", new(7, 0)), new("B · 03", new(7, 3), true)
        ],
        [
            new([new(-7, 3), new(7, 3), new(7, -3), new(-7, -3), new(-7, 3)]),
            new([new(-7, 0), new(7, 0)]), new([new(-4, -3), new(-4, 3)]),
            new([new(4, -3), new(4, 3)]), new([new(0, -3), new(0, 3)]), new(Route, true) { Id = "route" }
        ],
        [
            new(new(-5.5, 1.5), 1.45, 1.35, 1) { Id = "pod-01" },
            new(new(-2, 1.5), 2.5, 1.2, 1.65, true) { Id = "rack-01" },
            new(new(2, 1.5), 2.5, 1.2, 1.65, true) { Id = "rack-02" },
            new(new(5.5, 1.5), 1.45, 1.35, 1) { Id = "pod-02" },
            new(new(-2, -1.5), 2.5, 1.2, 1.2, true) { Id = "rack-03" },
            new(new(2, -1.5), 2.5, 1.2, 1.2, true) { Id = "rack-04" }
        ], []);

    /// <summary>Progress from 0 through 1 moves the vehicle at constant speed along the path.</summary>
    public static SceneFrame Workshop(double progress = 0.35)
    {
        if (!double.IsFinite(progress))
            throw new ArgumentOutOfRangeException(nameof(progress));
        var distance = Math.Clamp(progress, 0, 1) * Lengths.Sum();
        for (var i = 1; i < Route.Count; i++)
        {
            var start = Route[i - 1];
            var x = Route[i].X - start.X;
            var y = Route[i].Y - start.Y;
            var segment = Lengths[i - 1];
            if (distance <= segment)
            {
                var center = start.Offset(x * distance / segment, y * distance / segment);
                return WorkshopLayout with { Vehicles = [new("V-01", center, Math.Atan2(y, x), true)] };
            }

            distance -= segment;
        }

        throw new InvalidOperationException("The sample route length has changed.");
    }
}
