using LibTessDotNet.Double;

namespace Snowflake.Geometry;

/// <summary>
/// Fills the plan-view polygons and extrudes them into a closed solid.
/// XY is scaled by <c>radius</c> and Z runs from 0 to <c>thickness</c>, so the part sits on the print bed.
/// </summary>
public static class PrismExtruder
{
    public static Mesh3D Extrude(IReadOnlyList<Polygon> polygons, double radius, double thickness)
    {
        ArgumentNullException.ThrowIfNull(polygons);
        if (radius <= 0 || !double.IsFinite(radius))
            throw new ArgumentOutOfRangeException(nameof(radius), "Radius must be a positive finite number.");
        if (thickness <= 0 || !double.IsFinite(thickness))
            throw new ArgumentOutOfRangeException(nameof(thickness), "Thickness must be a positive finite number.");

        var tess = new Tess();
        int added = 0;
        foreach (var polygon in polygons)
        {
            var contour = Clean(polygon);
            if (contour == null)
                continue;

            var vertices = new ContourVertex[contour.Length];
            for (int i = 0; i < contour.Length; i++)
                vertices[i].Position = new Vec3(contour[i].X, contour[i].Y, 0);
            tess.AddContour(vertices, ContourOrientation.Original);
            added++;
        }

        if (added == 0)
            throw new InvalidOperationException("The snowflake has no surface to extrude.");

        try
        {
            tess.Tessellate(WindingRule.NonZero, ElementType.Polygons, 3, Combine, new Vec3(0, 0, 1));
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(
                "The snowflake outline could not be triangulated. Try wider arms or fewer branches.",
                exception);
        }

        int vertexCount = tess.VertexCount;
        if (vertexCount < 3 || tess.ElementCount < 1)
            throw new InvalidOperationException("The snowflake outline could not be triangulated.");

        var flat = new Vec2[vertexCount];
        var tessVertices = tess.Vertices;
        for (int i = 0; i < vertexCount; i++)
        {
            var position = tessVertices[i].Position;
            flat[i] = new Vec2(position.X, position.Y);
        }

        var tops = new List<(int A, int B, int C)>(tess.ElementCount);
        var elements = tess.Elements;
        for (int i = 0; i < tess.ElementCount; i++)
        {
            int a = elements[i * 3];
            int b = elements[i * 3 + 1];
            int c = elements[i * 3 + 2];
            if (a < 0 || b < 0 || c < 0)
                continue;
            tops.Add((a, b, c));
        }

        if (tops.Count == 0)
            throw new InvalidOperationException("The snowflake outline could not be triangulated.");

        var mesh = ExtrudePrism(flat, tops, radius, thickness);
        if (MeshValidation.SignedVolume(mesh) < 0)
            mesh = mesh.Flipped();
        return mesh;
    }

    private static Mesh3D ExtrudePrism(
        Vec2[] flat,
        List<(int A, int B, int C)> tops,
        double radius,
        double thickness)
    {
        int count = flat.Length;
        var vertices = new Mesh3D.Vertex[count * 2];
        for (int i = 0; i < count; i++)
        {
            double x = flat[i].X * radius;
            double y = flat[i].Y * radius;
            vertices[i] = new Mesh3D.Vertex(x, y, 0);
            vertices[i + count] = new Mesh3D.Vertex(x, y, thickness);
        }

        // Boundary edges are the ones whose opposite direction never appears.
        // A CCW top triangle leaves the interior on the left of each boundary edge.
        var open = new Dictionary<(int A, int B), int>();
        foreach (var (a, b, c) in tops)
        {
            AddEdge(open, a, b);
            AddEdge(open, b, c);
            AddEdge(open, c, a);
        }

        var triangles = new List<Mesh3D.Triangle>(tops.Count * 2 + open.Count * 2);
        foreach (var (a, b, c) in tops)
        {
            triangles.Add(new Mesh3D.Triangle(a + count, b + count, c + count));
            triangles.Add(new Mesh3D.Triangle(a, c, b));
        }

        foreach (var ((a, b), copies) in open)
        {
            for (int copy = 0; copy < copies; copy++)
            {
                triangles.Add(new Mesh3D.Triangle(a, b, b + count));
                triangles.Add(new Mesh3D.Triangle(a, b + count, a + count));
            }
        }

        return new Mesh3D(vertices, triangles);
    }

    private static void AddEdge(Dictionary<(int A, int B), int> open, int a, int b)
    {
        var reverse = (b, a);
        if (open.TryGetValue(reverse, out int reverseCount))
        {
            if (reverseCount == 1)
                open.Remove(reverse);
            else
                open[reverse] = reverseCount - 1;
            return;
        }

        open.TryGetValue((a, b), out int forward);
        open[(a, b)] = forward + 1;
    }

    private static Vec2[]? Clean(Polygon polygon)
    {
        var source = polygon.Points;
        if (source.Length < 3)
            return null;

        const double duplicate = 1e-10;
        var unique = new List<Vec2>(source.Length);
        foreach (var point in source)
        {
            if (unique.Count == 0 || (point - unique[^1]).LengthSquared > duplicate)
                unique.Add(point);
        }

        if (unique.Count > 1 && (unique[0] - unique[^1]).LengthSquared <= duplicate)
            unique.RemoveAt(unique.Count - 1);
        if (unique.Count < 3)
            return null;

        var cleaned = new List<Vec2>(unique.Count);
        for (int i = 0; i < unique.Count; i++)
        {
            var previous = unique[(i - 1 + unique.Count) % unique.Count];
            var current = unique[i];
            var next = unique[(i + 1) % unique.Count];
            var incoming = current - previous;
            var outgoing = next - current;
            double cross = incoming.X * outgoing.Y - incoming.Y * outgoing.X;
            if (Math.Abs(cross) > 1e-12)
                cleaned.Add(current);
        }

        if (cleaned.Count < 3)
            return null;

        double area = 0;
        for (int i = 0; i < cleaned.Count; i++)
        {
            var current = cleaned[i];
            var next = cleaned[(i + 1) % cleaned.Count];
            area += current.X * next.Y - next.X * current.Y;
        }

        if (Math.Abs(area) < 1e-10)
            return null;
        if (area < 0)
            cleaned.Reverse();
        return cleaned.ToArray();
    }

    private static object Combine(Vec3 position, object[] data, double[] weights) => null!;
}
