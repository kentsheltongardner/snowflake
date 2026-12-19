using Clipper2Lib;

namespace Snowflake.Geometry.Growth;

/// <summary>Turns a grown crystal into a printable outline inside the unit circle.</summary>
/// <remarks>
/// A simulated crystal has features one cell wide, far finer than a printer can make. Rather than
/// redesign it, the outline is adjusted as little as possible, at the export size:
/// <list type="number">
/// <item>Thin parts (anything a disk of the smallest feature cannot roll through) are thickened
/// until they are the smallest feature wide. Wide parts keep their exact edges.</item>
/// <item>Gaps narrower than the smallest feature are closed.</item>
/// <item>Enclosed holes too small to print are filled.</item>
/// <item>Only the piece holding the center is kept, so the print is one solid.</item>
/// </list>
/// Finally the shape is scaled so its farthest point lies on the unit circle.
/// </remarks>
public static class CrystalOutline
{
    /// <param name="minFeature">Smallest printable bar or gap, as a fraction of the export radius. Zero keeps the raw cells.</param>
    public static Outline Build(GrownCrystal crystal, double minFeature)
    {
        ArgumentNullException.ThrowIfNull(crystal);
        var raw = crystal.TraceCells(scale: 1.0);
        // Traced in cell circumradii; this is the crystal's reach in those units.
        double extent = MaxRadius(raw) / Outline.GridScale;
        if (extent <= 0)
            throw new InvalidOperationException("The crystal has no cells.");

        // From here on, 1 is the crystal's reach. One cell, flat to flat, on the integer grid:
        double cell = Math.Sqrt(3.0) / extent * Outline.GridScale;
        var paths = Scale(raw, 1.0 / extent);
        paths = Clipper.Union(Clipper.SimplifyPaths(paths, cell * 0.2, true), FillRule.NonZero);

        if (minFeature > 0)
            paths = MakePrintable(paths, minFeature * Outline.GridScale, cell);

        double reach = MaxRadius(paths);
        if (reach <= 0)
            throw new InvalidOperationException("The crystal collapsed to an empty shape.");
        var outline = Outline.FromPaths(Scale(paths, Outline.GridScale / reach));
        // Pinholes left where dense side branches merged read as flaws, so holes up to twice the
        // smallest feature are filled, not just the unprintable ones.
        return outline.FillHolesNarrowerThan(minFeature * 2);
    }

    /// <summary>
    /// The raw cells of a crystal still growing, scaled so a finished crystal would fill the unit circle.
    /// The preview shows it spreading outward; it is not printable and is never exported.
    /// </summary>
    public static Outline Preview(GrownCrystal crystal)
    {
        ArgumentNullException.ThrowIfNull(crystal);
        double finish = crystal.Resolution * Math.Sqrt(3.0) * CrystalSimulation.FinishFraction;
        var paths = crystal.TraceCells(scale: 1.0 / finish);
        return Outline.FromPaths(Clipper.SimplifyPaths(paths, Outline.GridScale * 0.3 / finish, true));
    }

    private static Paths64 MakePrintable(Paths64 shape, double minFeature, double cell)
    {
        double half = minFeature * 0.5;
        double arc = Math.Max(minFeature * 0.02, 1);

        // Thin parts are what an opening by the smallest feature wipes away.
        var opened = Offset(Offset(shape, -half, JoinType.Round, arc), half, JoinType.Round, arc);
        var thin = Clipper.Difference(shape, opened, FillRule.NonZero);
        double thicken = Math.Max(0, half - cell * 0.5);
        if (thicken > 0 && thin.Count > 0)
            shape = Clipper.Union(shape, Offset(thin, thicken, JoinType.Miter, arc), FillRule.NonZero);

        // Closing leaves every gap at least one smallest feature wide.
        shape = Offset(Offset(shape, half, JoinType.Round, arc), -half, JoinType.Round, arc);
        return KeepCenterPiece(shape);
    }

    /// <summary>The piece containing the center (or the largest piece), with its own holes.</summary>
    private static Paths64 KeepCenterPiece(Paths64 shape)
    {
        var tree = new PolyTree64();
        var clipper = new Clipper64();
        clipper.AddSubject(shape);
        clipper.Execute(ClipType.Union, FillRule.NonZero, tree);

        PolyPath64? best = null;
        double bestScore = double.NegativeInfinity;
        var origin = new Point64(0, 0);
        for (int i = 0; i < tree.Count; i++)
        {
            var piece = (PolyPath64)tree[i];
            if (piece.Polygon == null)
                continue;
            double area = Math.Abs(Clipper.Area(piece.Polygon));
            bool holdsCenter = Clipper.PointInPolygon(origin, piece.Polygon) != PointInPolygonResult.IsOutside;
            double score = holdsCenter ? double.MaxValue : area;
            if (score > bestScore)
            {
                bestScore = score;
                best = piece;
            }
        }

        var kept = new Paths64();
        if (best?.Polygon == null)
            return kept;
        kept.Add(best.Polygon);
        for (int i = 0; i < best.Count; i++)
        {
            var hole = ((PolyPath64)best[i]).Polygon;
            if (hole != null)
                kept.Add(hole);
        }

        return kept;
    }

    private static Paths64 Offset(Paths64 paths, double delta, JoinType join, double arcTolerance)
        => Clipper.InflatePaths(paths, delta, join, EndType.Polygon, 2.0, arcTolerance);

    private static Paths64 Scale(Paths64 paths, double factor)
    {
        var scaled = new Paths64(paths.Count);
        foreach (var path in paths)
        {
            var copy = new Path64(path.Count);
            foreach (var point in path)
                copy.Add(new Point64(Math.Round(point.X * factor), Math.Round(point.Y * factor)));
            scaled.Add(copy);
        }

        return scaled;
    }

    private static double MaxRadius(Paths64 paths)
    {
        double max = 0;
        foreach (var path in paths)
        {
            foreach (var point in path)
                max = Math.Max(max, Math.Sqrt((double)point.X * point.X + (double)point.Y * point.Y));
        }

        return max;
    }
}
