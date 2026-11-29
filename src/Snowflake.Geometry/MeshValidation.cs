namespace Snowflake.Geometry;

public static class MeshValidation
{
    public static double SignedVolume(Mesh3D mesh)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        double volume = 0;
        var vertices = mesh.Vertices;
        foreach (var triangle in mesh.Triangles)
        {
            var a = vertices[triangle.A];
            var b = vertices[triangle.B];
            var c = vertices[triangle.C];
            volume += a.X * (b.Y * c.Z - b.Z * c.Y)
                + a.Y * (b.Z * c.X - b.X * c.Z)
                + a.Z * (b.X * c.Y - b.Y * c.X);
        }

        return volume / 6.0;
    }

    public static bool IsWatertight(Mesh3D mesh, out int openEdges)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        var indexOf = new Dictionary<Quantized, int>();
        int Identify(Mesh3D.Vertex vertex)
        {
            var key = Quantized.From(vertex);
            if (!indexOf.TryGetValue(key, out int index))
            {
                index = indexOf.Count;
                indexOf.Add(key, index);
            }

            return index;
        }

        var open = new Dictionary<(int A, int B), int>();
        foreach (var triangle in mesh.Triangles)
        {
            int a = Identify(mesh.Vertices[triangle.A]);
            int b = Identify(mesh.Vertices[triangle.B]);
            int c = Identify(mesh.Vertices[triangle.C]);
            AddEdge(open, a, b);
            AddEdge(open, b, c);
            AddEdge(open, c, a);
        }

        openEdges = 0;
        foreach (int count in open.Values)
            openEdges += count;
        return openEdges == 0;
    }

    public static void EnsurePrintable(Mesh3D mesh, double diameterMm, double thicknessMm)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        if (mesh.Triangles.Length == 0)
            throw new InvalidOperationException("The mesh is empty.");

        int vertexCount = mesh.Vertices.Length;
        foreach (var triangle in mesh.Triangles)
        {
            if ((uint)triangle.A >= (uint)vertexCount
                || (uint)triangle.B >= (uint)vertexCount
                || (uint)triangle.C >= (uint)vertexCount)
            {
                throw new InvalidOperationException("The mesh has a triangle with an invalid vertex index.");
            }
        }

        foreach (var vertex in mesh.Vertices)
        {
            if (!double.IsFinite(vertex.X) || !double.IsFinite(vertex.Y) || !double.IsFinite(vertex.Z))
                throw new InvalidOperationException("The mesh has a non-finite coordinate.");

            bool onBed = Math.Abs(vertex.Z) <= 1e-4;
            bool onTop = Math.Abs(vertex.Z - thicknessMm) <= 1e-3;
            if (!onBed && !onTop)
                throw new InvalidOperationException("The mesh is not a flat extrusion of the requested thickness.");
        }

        if (!IsWatertight(mesh, out int openEdges))
        {
            throw new InvalidOperationException(
                $"The mesh is not a closed solid ({openEdges} open edges). Try a simpler pattern.");
        }

        double volume = SignedVolume(mesh);
        if (volume <= 0)
            throw new InvalidOperationException("The mesh does not enclose a positive volume.");

        double measuredDiameter = mesh.MaxPlanRadius() * 2.0;
        double tolerance = Math.Max(0.05, diameterMm * 0.001);
        if (Math.Abs(measuredDiameter - diameterMm) > tolerance)
        {
            throw new InvalidOperationException(
                $"The mesh diameter is {measuredDiameter:0.00} mm, but the requested major diameter is {diameterMm:0.00} mm.");
        }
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

    private readonly record struct Quantized(long X, long Y, long Z)
    {
        public static Quantized From(Mesh3D.Vertex vertex) => new(
            (long)Math.Round(vertex.X * 10000.0),
            (long)Math.Round(vertex.Y * 10000.0),
            (long)Math.Round(vertex.Z * 10000.0));
    }
}
