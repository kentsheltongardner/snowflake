using Clipper2Lib;

namespace Snowflake.Geometry;

/// <summary>
/// The merged plan-view shape of the snowflake: the union of every bar and plate.
/// It is the single source of truth for both the on-screen preview and the exported solid,
/// so what you see is exactly what gets extruded.
/// </summary>
/// <remarks>
/// Points are snapped to a fixed integer grid and merged with Clipper2, whose integer
/// arithmetic is exact. Floating-point tessellators misjudge the thousands of overlapping,
/// nearly coincident edges a snowflake produces and drop or duplicate slivers of area.
/// </remarks>
public sealed class Outline
{
    /// <summary>Grid steps per unit of radius. 1e-8 of the radius is far below printer resolution.</summary>
    internal const double GridScale = 1e8;

    private Outline(Paths64 paths)
    {
        Paths = paths;
        var contours = new Polygon[paths.Count];
        for (int i = 0; i < paths.Count; i++)
        {
            var path = paths[i];
            var points = new Vec2[path.Count];
            for (int j = 0; j < path.Count; j++)
                points[j] = FromGrid(path[j]);
            contours[i] = new Polygon(points);
        }

        Contours = contours;
    }

    /// <summary>
    /// Closed boundary loops. Outer boundaries run counterclockwise and holes run clockwise,
    /// so filling them with the nonzero rule reproduces the solid region.
    /// </summary>
    public IReadOnlyList<Polygon> Contours { get; }

    /// <summary>The same loops on the integer grid, for exact downstream geometry.</summary>
    internal Paths64 Paths { get; }

    public bool IsEmpty => Paths.Count == 0;

    /// <summary>Filled area, in squared units of the input.</summary>
    public double Area => Clipper.Area(Paths) / (GridScale * GridScale);

    /// <summary>Distance from the origin to the farthest boundary point.</summary>
    public double MaxRadius
    {
        get
        {
            double maxSquared = 0;
            foreach (var contour in Contours)
            {
                foreach (var point in contour.Points)
                    maxSquared = Math.Max(maxSquared, point.LengthSquared);
            }

            return Math.Sqrt(maxSquared);
        }
    }

    /// <summary>Merges overlapping shapes into one outline. A point covered by any shape is inside.</summary>
    public static Outline Union(IEnumerable<Polygon> shapes)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        var subjects = new Paths64();
        foreach (var shape in shapes)
        {
            var path = new Path64(shape.Points.Length);
            foreach (var point in shape.Points)
                path.Add(ToGrid(point));

            // Every shape must wind the same way, or a clockwise shape would cancel
            // a counterclockwise one where they overlap and punch a hole.
            if (Clipper.Area(path) < 0)
                path.Reverse();
            subjects.Add(path);
        }

        var merged = Clipper.Union(subjects, FillRule.NonZero);
        return new Outline(merged);
    }

    /// <summary>
    /// Fills every hole too small to hold a disk of diameter <paramref name="width"/>.
    /// A printer cannot leave such a pocket open, so the preview should not show one either.
    /// </summary>
    public Outline FillHolesNarrowerThan(double width)
    {
        if (width <= 0)
            return this;

        double inset = width * 0.5 * GridScale;
        var kept = new Paths64(Paths.Count);
        foreach (var path in Paths)
        {
            if (!Clipper.IsPositive(path))
            {
                var hole = new Path64(path);
                hole.Reverse();
                if (Clipper.InflatePaths([hole], -inset, JoinType.Round, EndType.Polygon).Count == 0)
                    continue;
            }

            kept.Add(path);
        }

        return kept.Count == Paths.Count ? this : new Outline(kept);
    }

    /// <summary>Merges loops already on the integer grid; overlaps and wrong windings are resolved by the union.</summary>
    internal static Outline FromPaths(Paths64 paths) => new(Clipper.Union(paths, FillRule.NonZero));

    internal static Point64 ToGrid(Vec2 point)
        => new(Math.Round(point.X * GridScale), Math.Round(point.Y * GridScale));

    internal static Vec2 FromGrid(Point64 point)
        => new(point.X / GridScale, point.Y / GridScale);
}
