namespace Snowflake.Geometry;

/// <summary>A simple filled polygon in the snowflake plane.</summary>
public sealed class Polygon
{
    public Polygon(IReadOnlyList<Vec2> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        Points = points as Vec2[] ?? points.ToArray();
    }

    public Vec2[] Points { get; }

    public double SignedArea()
    {
        double sum = 0;
        var points = Points;
        for (int i = 0; i < points.Length; i++)
        {
            var current = points[i];
            var next = points[(i + 1) % points.Length];
            sum += current.X * next.Y - next.X * current.Y;
        }

        return sum * 0.5;
    }

    public Polygon Scaled(double scale)
    {
        var points = new Vec2[Points.Length];
        for (int i = 0; i < points.Length; i++)
            points[i] = Points[i] * scale;
        return new Polygon(points);
    }

    public Polygon Rotated(double radians)
    {
        double cosine = Math.Cos(radians);
        double sine = Math.Sin(radians);
        var points = new Vec2[Points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            double x = Points[i].X;
            double y = Points[i].Y;
            points[i] = new Vec2(x * cosine - y * sine, x * sine + y * cosine);
        }

        return new Polygon(points);
    }

    public static Polygon Regular(Vec2 center, double radius, int sides, double rotationRadians)
    {
        if (sides < 3)
            throw new ArgumentOutOfRangeException(nameof(sides));

        var points = new Vec2[sides];
        for (int i = 0; i < sides; i++)
        {
            double angle = rotationRadians + i * (Math.PI * 2.0 / sides);
            points[i] = center + Vec2.FromAngle(angle) * radius;
        }

        return new Polygon(points);
    }
}
