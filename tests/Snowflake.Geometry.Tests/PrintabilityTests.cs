using Clipper2Lib;
using Snowflake.Geometry;

namespace Snowflake.Geometry.Tests;

/// <summary>
/// The guarantees random patterns rely on: one connected piece, no bar thinner than the smallest
/// feature, no enclosed pocket too small to print, and mirror symmetry about every arm.
/// </summary>
public class PrintabilityTests
{
    public static TheoryData<int, double> RandomCases()
    {
        var data = new TheoryData<int, double>();
        for (int i = 0; i < 12; i++)
            data.Add(i, i % 3 == 0 ? 40 : i % 3 == 1 ? 80 : 150);
        return data;
    }

    [Theory]
    [MemberData(nameof(RandomCases))]
    public void Random_patterns_are_one_piece_with_printable_bars_and_holes(int seed, double diameter)
    {
        var settings = SnowflakeSettings.CreateDefault();
        settings.RandomizeShape(new Random(seed));
        settings.Diameter = diameter;
        double radius = diameter * 0.5;

        var outline = SnowflakeModel.BuildOutline(settings);

        Assert.Single(outline.Contours, contour => contour.SignedArea() > 0);

        double narrowestMm = SnowflakeBuilder.ApproximateThinnestFeatureMm(settings);
        Assert.True(narrowestMm >= settings.MinFeature - 1e-6, $"Narrowest bar {narrowestMm:0.000} mm.");

        double minFeature = settings.MinFeature / radius;
        foreach (var hole in outline.Contours.Where(contour => contour.SignedArea() < 0))
        {
            double holeAreaMm2 = -hole.SignedArea() * radius * radius;
            Assert.True(
                holeAreaMm2 > settings.MinFeature * settings.MinFeature,
                $"Hole of {holeAreaMm2:0.00} mm² is too small to print.");
        }

        // Shrinking every bar by just under half the smallest feature must leave the flake whole.
        // A bar thinner than the smallest feature would vanish and cut a branch off.
        var shrunk = Clipper.InflatePaths(
            outline.Paths, -minFeature * 0.45 * Outline.GridScale, JoinType.Round, EndType.Polygon);
        Assert.Single(shrunk, path => Clipper.IsPositive(path));
    }

    [Fact]
    public void Pattern_is_mirror_symmetric_about_the_vertical_arm()
    {
        var settings = SnowflakeSettings.CreateDefault();
        settings.Variation = 0.8;
        settings.Seed = 3;
        var outline = SnowflakeModel.BuildOutline(settings);

        var mirrored = Outline.Union(outline.Contours
            .Select(contour => new Polygon(contour.Points.Select(point => new Vec2(-point.X, point.Y)).ToArray())));
        var difference = Clipper.Xor(outline.Paths, mirrored.Paths, FillRule.NonZero);
        double differenceArea = Math.Abs(Clipper.Area(difference)) / (Outline.GridScale * Outline.GridScale);

        Assert.True(differenceArea < outline.Area * 1e-6, $"Mirror image differs by {differenceArea:E2}.");
    }

    [Fact]
    public void Lace_joins_branches_into_rings()
    {
        int HoleCount(double lace)
        {
            var settings = SnowflakeSettings.CreateDefault();
            settings.Lace = lace;
            return SnowflakeModel.BuildOutline(settings).Contours.Count(contour => contour.SignedArea() < 0);
        }

        Assert.Equal(0, HoleCount(0));
        Assert.True(HoleCount(1) >= 6, "Full lace should close at least one ring.");
    }

    [Fact]
    public void Holes_narrower_than_the_smallest_feature_are_filled()
    {
        Polygon Square(double x0, double y0, double x1, double y1)
            => new([new Vec2(x0, y0), new Vec2(x1, y0), new Vec2(x1, y1), new Vec2(x0, y1)]);

        // A ring whose hole is 0.1 wide and one whose hole is 0.4 wide.
        Polygon[] RingWithHole(double offset, double hole) =>
        [
            Square(offset, 0, offset + 1, 0.3),
            Square(offset, 0.3 + hole, offset + 1, 0.6 + hole),
            Square(offset, 0, offset + 0.3, 0.6 + hole),
            Square(offset + 0.7, 0, offset + 1, 0.6 + hole),
        ];

        var outline = Outline.Union(RingWithHole(0, 0.1).Concat(RingWithHole(2, 0.4)));
        Assert.Equal(2, outline.Contours.Count(contour => contour.SignedArea() < 0));

        var filled = outline.FillHolesNarrowerThan(0.2);
        Assert.Single(filled.Contours, contour => contour.SignedArea() < 0);
        Assert.True(filled.Area > outline.Area);
    }
}
