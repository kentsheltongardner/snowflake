namespace Snowflake.Geometry;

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

    public Mesh3D ScaledXy(double factor)
    {
        if (Math.Abs(factor - 1) < 1e-12)
            return this;

        var vertices = new Vertex[Vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            var vertex = Vertices[i];
            vertices[i] = new Vertex(vertex.X * factor, vertex.Y * factor, vertex.Z);
        }

        return new Mesh3D(vertices, Triangles);
    }

    public Mesh3D Flipped()
    {
        var triangles = new Triangle[Triangles.Length];
        for (int i = 0; i < triangles.Length; i++)
        {
            var triangle = Triangles[i];
            triangles[i] = new Triangle(triangle.A, triangle.C, triangle.B);
        }

        return new Mesh3D(Vertices, triangles);
    }

    public readonly record struct Vertex(double X, double Y, double Z);

    public readonly record struct Triangle(int A, int B, int C);
}
