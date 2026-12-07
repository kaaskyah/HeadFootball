using System.Windows;

namespace HeadFootball;

internal static class GoalNet
{
    internal const double Radius = 1.5;

    // Outer net silhouette from goal-side.png, using the same scale and placement as ArenaView.
    // X is depth behind the goal line; Y is the offset below the crossbar.
    private static readonly Vector[] Profile =
    [
        new(-1, -4), new(12.5, 0), new(20.5, 6), new(29, 16),
        new(34.5, 26), new(38, 36), new(45.5, 46), new(49.5, 56),
        new(53.5, 66), new(57.5, 76), new(60, 86), new(62, 96),
        new(63.5, 106), new(63, 114)
    ];

    internal static Vector[] Outline(double line, int direction) =>
        Profile.Select(point => new Vector(line + direction * point.X, Match.GoalTop + point.Y)).ToArray();

    internal static void Bounce(ref Vector position, ref Vector velocity, Vector previous,
        double line, int direction)
    {
        double limit = Match.BallRadius + Radius;
        for (int pass = 0; pass < 2; pass++)
        for (int index = 0; index < Profile.Length - 1; index++)
        {
            Vector a = new(line + direction * Profile[index].X, Match.GoalTop + Profile[index].Y);
            Vector b = new(line + direction * Profile[index + 1].X, Match.GoalTop + Profile[index + 1].Y);
            Vector edge = b - a;
            Vector closest = a + edge * Math.Clamp((position - a) * edge / edge.LengthSquared, 0, 1);
            Vector offset = position - closest;
            double distance = offset.Length;
            if (distance >= limit)
                continue;

            Vector beforeClosest = a + edge * Math.Clamp((previous - a) * edge / edge.LengthSquared, 0, 1);
            Vector beforeOffset = previous - beforeClosest;
            Vector normal = distance > 0.0001 ? offset / distance
                : new Vector(direction * edge.Y, -direction * edge.X) / edge.Length;
            // Keep the ball on the side it approached from, including fast impacts near a vertex.
            if (beforeOffset.LengthSquared > 0.0001 && normal * beforeOffset < 0)
                normal = -normal;

            position = closest + normal * (limit + 0.01);
            double inward = velocity * normal;
            if (inward < 0)
                velocity -= normal * (1.60 * inward);
        }
    }
}
