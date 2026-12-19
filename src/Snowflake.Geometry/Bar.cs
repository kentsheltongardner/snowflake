namespace Snowflake.Geometry;

/// <summary>
/// One straight piece of ice: an elongated hexagon of constant width from <see cref="Start"/> to <see cref="End"/>,
/// with pointed 120° caps past each end, like the facets of a real crystal branch.
/// </summary>
internal readonly record struct Bar(Vec2 Start, Vec2 End, double Width)
{
    /// <summary>How far a pointed cap reaches past the end point, as a fraction of the width.</summary>
    public const double CapReach = 0.57735026918962573; // √3 / 3

    /// <summary>How far the cap's side corners sit past the end point, as a fraction of the width.</summary>
    public const double CornerReach = CapReach / 2;

    public Vec2 Direction => (End - Start).Normalized();

    public double Length => (End - Start).Length;

    /// <summary>
    /// Segment that, swept by a disk of radius half the width, encloses the hexagon.
    /// Distances between these capsules decide clearance.
    /// </summary>
    public (Vec2 A, Vec2 B) Spine
    {
        get
        {
            var direction = Direction;
            double reach = Width * CornerReach;
            return (Start - direction * reach, End + direction * reach);
        }
    }

    public Polygon ToPolygon()
    {
        var direction = Direction;
        var left = direction.Perpendicular;
        double half = Width * 0.5;
        double corner = Width * CornerReach;
        double tip = Width * CapReach;
        return new Polygon(
        [
            Start + left * half - direction * corner,
            Start - direction * tip,
            Start - left * half - direction * corner,
            End - left * half + direction * corner,
            End + direction * tip,
            End + left * half + direction * corner,
        ]);
    }

    /// <summary>Shortest distance between segments <c>p0–p1</c> and <c>q0–q1</c>.</summary>
    public static double SegmentDistance(Vec2 p0, Vec2 p1, Vec2 q0, Vec2 q1)
    {
        if (SegmentsCross(p0, p1, q0, q1))
            return 0;
        return Math.Min(
            Math.Min(PointSegmentDistance(p0, q0, q1), PointSegmentDistance(p1, q0, q1)),
            Math.Min(PointSegmentDistance(q0, p0, p1), PointSegmentDistance(q1, p0, p1)));
    }

    public static double PointSegmentDistance(Vec2 point, Vec2 a, Vec2 b)
    {
        var ab = b - a;
        double lengthSquared = ab.LengthSquared;
        double t = lengthSquared < 1e-24 ? 0 : Math.Clamp((point - a).Dot(ab) / lengthSquared, 0, 1);
        return (point - (a + ab * t)).Length;
    }

    private static bool SegmentsCross(Vec2 p0, Vec2 p1, Vec2 q0, Vec2 q1)
    {
        static double Cross(Vec2 o, Vec2 a, Vec2 b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
        double d1 = Cross(q0, q1, p0);
        double d2 = Cross(q0, q1, p1);
        double d3 = Cross(p0, p1, q0);
        double d4 = Cross(p0, p1, q1);
        return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
    }
}
