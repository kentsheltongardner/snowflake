namespace Snowflake.Geometry;

/// <summary>An indexed triangle mesh in millimeters. Triangles wind counterclockwise seen from outside.</summary>
public sealed class Mesh3D
{
    public Mesh3D(IReadOnlyList<Vertex> vertices, IReadOnlyList<Triangle> triangles)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(triangles);
        Vertices = vertices as Vertex[] ?? vertices.ToArray();
        Triangles = triangles as Triangle[] ?? triangles.ToArray();
    }

    public Vertex[] Vertices { get; }

    public Triangle[] Triangles { get; }

    public double MaxPlanRadius()
    {
        double maxSquared = 0;
        foreach (var vertex in Vertices)
            maxSquared = Math.Max(maxSquared, vertex.X * vertex.X + vertex.Y * vertex.Y);
        return Math.Sqrt(maxSquared);
    }

    public readonly record struct Vertex(double X, double Y, double Z);

    public readonly record struct Triangle(int A, int B, int C);
}
