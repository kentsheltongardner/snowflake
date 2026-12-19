using Clipper2Lib;

namespace Snowflake.Geometry;

/// <summary>
/// Extrudes a plan-view <see cref="Outline"/> into a closed solid.
/// XY is scaled by <c>radius</c> and Z runs from 0 to <c>thickness</c>, so the part sits on the print bed.
/// </summary>
public static class PrismExtruder
{
    public static Mesh3D Extrude(Outline outline, double radius, double thickness)
    {
        ArgumentNullException.ThrowIfNull(outline);
        if (radius <= 0 || !double.IsFinite(radius))
            throw new ArgumentOutOfRangeException(nameof(radius), "Radius must be a positive finite number.");
        if (thickness <= 0 || !double.IsFinite(thickness))
            throw new ArgumentOutOfRangeException(nameof(thickness), "Thickness must be a positive finite number.");
        if (outline.IsEmpty)
            throw new InvalidOperationException("The snowflake has no surface to extrude.");

        var (flat, caps) = TriangulateCap(outline);
        return BuildPrism(flat, caps, radius, thickness);
    }

    /// <summary>
    /// Fills the outline with counterclockwise triangles that share vertices by exact grid position.
    /// The triangulation is constrained to the outline, so no triangle crosses a boundary.
    /// </summary>
    private static (List<Vec2> Flat, List<(int A, int B, int C)> Caps) TriangulateCap(Outline outline)
    {
        var result = Clipper.Triangulate(outline.Paths, out Paths64 triangles, useDelaunay: true);
        if (result != TriangulateResult.success || triangles.Count == 0)
            throw new InvalidOperationException($"The snowflake outline could not be triangulated ({result}).");

        var flat = new List<Vec2>();
        var indexOf = new Dictionary<(long X, long Y), int>();
        int Index(Point64 point)
        {
            var key = (point.X, point.Y);
            if (!indexOf.TryGetValue(key, out int index))
            {
                index = flat.Count;
                indexOf.Add(key, index);
                flat.Add(Outline.FromGrid(point));
            }

            return index;
        }

        var caps = new List<(int A, int B, int C)>(triangles.Count);
        foreach (var triangle in triangles)
        {
            if (triangle.Count != 3)
                throw new InvalidOperationException("The snowflake triangulation returned a non-triangle.");

            double area = Clipper.Area(triangle);
            if (area == 0)
                continue;

            int a = Index(triangle[0]);
            int b = Index(triangle[1]);
            int c = Index(triangle[2]);
            caps.Add(area > 0 ? (a, b, c) : (a, c, b));
        }

        if (caps.Count == 0)
            throw new InvalidOperationException("The snowflake outline could not be triangulated.");
        return (flat, caps);
    }

    /// <summary>
    /// Builds the bottom cap, the top cap, and a vertical wall along every boundary edge.
    /// A boundary edge is a cap edge that no neighboring triangle shares in reverse.
    /// The interior lies on its left, so the wall faces outward.
    /// </summary>
    private static Mesh3D BuildPrism(List<Vec2> flat, List<(int A, int B, int C)> caps, double radius, double thickness)
    {
        int count = flat.Count;
        var vertices = new Mesh3D.Vertex[count * 2];
        for (int i = 0; i < count; i++)
        {
            double x = flat[i].X * radius;
            double y = flat[i].Y * radius;
            vertices[i] = new Mesh3D.Vertex(x, y, 0);
            vertices[i + count] = new Mesh3D.Vertex(x, y, thickness);
        }

        var boundary = new EdgeBalance();
        foreach (var (a, b, c) in caps)
        {
            boundary.Add(a, b);
            boundary.Add(b, c);
            boundary.Add(c, a);
        }

        var triangles = new List<Mesh3D.Triangle>(caps.Count * 2 + boundary.Count * 2);
        foreach (var (a, b, c) in caps)
        {
            triangles.Add(new Mesh3D.Triangle(a + count, b + count, c + count));
            triangles.Add(new Mesh3D.Triangle(a, c, b));
        }

        foreach (var (a, b) in boundary.Unmatched())
        {
            triangles.Add(new Mesh3D.Triangle(a, b, b + count));
            triangles.Add(new Mesh3D.Triangle(a, b + count, a + count));
        }

        return new Mesh3D(vertices, triangles);
    }
}
