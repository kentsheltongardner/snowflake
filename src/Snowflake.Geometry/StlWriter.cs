using System.Text;

namespace Snowflake.Geometry;

public static class StlWriter
{
    public static string HeaderFor(SnowflakeSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return FormattableString.Invariant(
            $"SnowflakeStudio diameter {settings.Diameter:0.00} mm thickness {settings.Thickness:0.00} mm seed {settings.Seed}");
    }

    public static string HeaderFor(Growth.GrowthSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return FormattableString.Invariant(
            $"SnowflakeStudio grown diameter {settings.Diameter:0.00} mm thickness {settings.Thickness:0.00} mm seed {settings.Seed}");
    }

    public static void Write(string path, Mesh3D mesh, string header)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        File.WriteAllBytes(path, ToBytes(mesh, header));
    }

    public static byte[] ToBytes(Mesh3D mesh, string header)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        header ??= string.Empty;

        using var stream = new MemoryStream(84 + mesh.Triangles.Length * 50);
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
        writer.Write(HeaderBytes(header));
        writer.Write((uint)mesh.Triangles.Length);
        foreach (var triangle in mesh.Triangles)
        {
            var a = mesh.Vertices[triangle.A];
            var b = mesh.Vertices[triangle.B];
            var c = mesh.Vertices[triangle.C];
            var normal = Normal(a, b, c);
            writer.Write(normal.X);
            writer.Write(normal.Y);
            writer.Write(normal.Z);
            WriteVertex(writer, a);
            WriteVertex(writer, b);
            WriteVertex(writer, c);
            writer.Write((ushort)0);
        }

        writer.Flush();
        return stream.ToArray();
    }

    private static byte[] HeaderBytes(string header)
    {
        // Binary STL is often misread as ASCII when the header starts with "solid".
        if (header.StartsWith("solid", StringComparison.OrdinalIgnoreCase))
            header = "SnowflakeStudio " + header;

        var bytes = new byte[80];
        var raw = Encoding.ASCII.GetBytes(header);
        Array.Copy(raw, bytes, Math.Min(bytes.Length, raw.Length));
        return bytes;
    }

    private static void WriteVertex(BinaryWriter writer, Mesh3D.Vertex vertex)
    {
        writer.Write((float)vertex.X);
        writer.Write((float)vertex.Y);
        writer.Write((float)vertex.Z);
    }

    private static (float X, float Y, float Z) Normal(Mesh3D.Vertex a, Mesh3D.Vertex b, Mesh3D.Vertex c)
    {
        double ux = b.X - a.X;
        double uy = b.Y - a.Y;
        double uz = b.Z - a.Z;
        double vx = c.X - a.X;
        double vy = c.Y - a.Y;
        double vz = c.Z - a.Z;
        double nx = uy * vz - uz * vy;
        double ny = uz * vx - ux * vz;
        double nz = ux * vy - uy * vx;
        double length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
        if (length < 1e-12)
            return (0, 0, 0);
        return ((float)(nx / length), (float)(ny / length), (float)(nz / length));
    }
}
