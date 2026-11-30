namespace Snowflake.Geometry;

/// <summary>A point in the snowflake plane. Y points up.</summary>
public readonly struct Vec2
{
    public Vec2(double x, double y)
    {
        X = x;
        Y = y;
    }

    public double X { get; }

    public double Y { get; }

    public double LengthSquared => X * X + Y * Y;

    public double Length => Math.Sqrt(LengthSquared);

    public double Dot(Vec2 other) => X * other.X + Y * other.Y;

    /// <summary>Left perpendicular. Rotating a direction by this keeps a CCW outline on the left.</summary>
    public Vec2 Perpendicular => new(-Y, X);

    public Vec2 Normalized()
    {
        double length = Length;
        return length < 1e-12 ? new Vec2(1, 0) : this * (1.0 / length);
    }

    public static Vec2 FromAngle(double radians) => new(Math.Cos(radians), Math.Sin(radians));

    public static Vec2 operator + (Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);

    public static Vec2 operator - (Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);

    public static Vec2 operator * (Vec2 vector, double scale) => new(vector.X * scale, vector.Y * scale);

    public static Vec2 operator * (double scale, Vec2 vector) => vector * scale;

    public static Vec2 operator / (Vec2 vector, double scale) => new(vector.X / scale, vector.Y / scale);
}
