using System.Globalization;
using System.Text;
using Snowflake.Geometry;

namespace Snowflake.Geometry.Tests;

public class MeshTests
{
    [Fact]
    public void Square_prism_is_a_closed_solid_of_the_right_volume()
    {
        var square = new Polygon(
        [
            new Vec2(-5, -5),
            new Vec2(5, -5),
            new Vec2(5, 5),
            new Vec2(-5, 5),
        ]);

        var mesh = PrismExtruder.Extrude(Outline.Union([square]), radius: 1, thickness: 2);

        Assert.True(MeshValidation.IsWatertight(mesh, out int open), $"Open edges: {open}");
        Assert.InRange(MeshValidation.SignedVolume(mesh), 199.9, 200.1);
        Assert.Equal(0, mesh.Vertices.Min(vertex => vertex.Z));
        Assert.Equal(2, mesh.Vertices.Max(vertex => vertex.Z));
    }

    [Fact]
    public void Picture_frame_keeps_its_hole()
    {
        Polygon[] frame =
        [
            new([new Vec2(-5, -5), new Vec2(5, -5), new Vec2(5, -3), new Vec2(-5, -3)]),
            new([new Vec2(-5, 3), new Vec2(5, 3), new Vec2(5, 5), new Vec2(-5, 5)]),
            new([new Vec2(-5, -3), new Vec2(-3, -3), new Vec2(-3, 3), new Vec2(-5, 3)]),
            new([new Vec2(3, -3), new Vec2(5, -3), new Vec2(5, 3), new Vec2(3, 3)]),
        ];

        var outline = Outline.Union(frame);
        var mesh = PrismExtruder.Extrude(outline, radius: 1, thickness: 2);

        // The preview fills with the nonzero rule, so the hole must wind against the outer loop.
        Assert.Equal(2, outline.Contours.Count);
        Assert.Single(outline.Contours, contour => contour.SignedArea() > 0);
        Assert.Single(outline.Contours, contour => contour.SignedArea() < 0);

        Assert.True(MeshValidation.IsWatertight(mesh, out int open), $"Open edges: {open}");
        // 10×10 outer square minus a 6×6 hole, extruded 2 mm.
        Assert.InRange(MeshValidation.SignedVolume(mesh), 127.5, 128.5);
    }

    [Fact]
    public void Default_stems_are_wide_enough_for_a_typical_nozzle()
    {
        double feature = SnowflakeBuilder.ApproximateThinnestFeatureMm(SnowflakeSettings.CreateDefault());
        Assert.True(feature >= 0.6, $"Narrowest stem was {feature:0.00} mm.");
    }

    [Fact]
    public void Default_snowflake_exports_at_the_requested_size()
    {
        var settings = SnowflakeSettings.CreateDefault();
        var mesh = SnowflakeModel.BuildMesh(settings);

        MeshValidation.EnsurePrintable(mesh, settings.Diameter, settings.Thickness);
        Assert.InRange(mesh.MaxPlanRadius() * 2, settings.Diameter - 0.02, settings.Diameter + 0.02);
        Assert.Contains(mesh.Vertices, vertex => vertex.Y > settings.Diameter * 0.49);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 3)]
    [InlineData(2, 4)]
    [InlineData(3, 5)]
    [InlineData(1, 7)]
    public void Levels_and_branch_counts_stay_printable(int levels, int rows)
    {
        var settings = SnowflakeSettings.CreateDefault();
        settings.Levels = levels;
        settings.BranchRows = rows;
        settings.Diameter = 120;
        settings.Thickness = 1.2;

        var mesh = SnowflakeModel.BuildMesh(settings);
        MeshValidation.EnsurePrintable(mesh, 120, 1.2);
    }

    [Fact]
    public void Locked_values_are_not_randomized()
    {
        var settings = SnowflakeSettings.CreateDefault();
        settings.ArmWidth = 0.1;
        settings.BranchWidth = 0.07;
        settings.Seed = 7;
        settings.HubSize = 0.2;
        settings.Diameter = 15;
        settings.MinFeature = 1.7;

        settings.RandomizeShape(new Random(5), new RandomizeOptions
        {
            LockArmWidth = true,
            LockBranchWidth = true,
            LockSeed = true,
        });

        Assert.Equal(0.1, settings.ArmWidth, precision: 6);
        Assert.Equal(0.07, settings.BranchWidth, precision: 6);
        Assert.Equal(7, settings.Seed);
        Assert.Equal(15, settings.Diameter, precision: 6);
        Assert.Equal(1.7, settings.MinFeature, precision: 6);
        Assert.NotEqual(0.2, settings.HubSize);

        var opened = SnowflakeSettings.CreateDefault();
        opened.Diameter = 15;
        opened.RandomizeShape(new Random(8), new RandomizeOptions { LockDiameter = false });
        Assert.InRange(opened.Diameter, 40, 160);
    }

    [Fact]
    public void Random_patterns_are_closed_solids()
    {
        var random = new Random(1234);
        for (int i = 0; i < 6; i++)
        {
            var settings = SnowflakeSettings.CreateDefault();
            double diameter = settings.Diameter;
            double thickness = settings.Thickness;
            settings.RandomizeShape(random);

            Assert.Equal(diameter, settings.Diameter);
            Assert.Equal(thickness, settings.Thickness);

            var mesh = SnowflakeModel.BuildMesh(settings);
            MeshValidation.EnsurePrintable(mesh, settings.Diameter, settings.Thickness);
        }
    }

    [Fact]
    public void Center_plate_points_lie_on_the_arm_centerlines()
    {
        var settings = SnowflakeSettings.CreateDefault();
        settings.CenterPlate = 1;
        settings.Variation = 0;
        settings.BranchRows = 0;
        var polygons = SnowflakeBuilder.Build(settings);

        Polygon? plate = null;
        double plateRadius = 0;
        foreach (var polygon in polygons)
        {
            if (polygon.Points.Length != 6)
                continue;
            double radius = polygon.Points[0].Length;
            bool regular = polygon.Points.All(point => Math.Abs(point.Length - radius) < 1e-4);
            if (!regular || radius <= plateRadius)
                continue;
            plate = polygon;
            plateRadius = radius;
        }

        Assert.NotNull(plate);
        Assert.Contains(plate.Points, point => Math.Abs(Math.Atan2(point.Y, point.X) - Math.PI / 2) < 0.02);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Arm_segments_never_widen_toward_the_tip(double variation)
    {
        var widths = ArmSegmentWidths(variation, seed: 4);

        Assert.True(widths.Count >= 3, $"Expected several arm segments, found {widths.Count}.");
        for (int i = 1; i < widths.Count; i++)
            Assert.True(widths[i] <= widths[i - 1] + 1e-9, $"Segment {i} is wider than the one before it.");
    }

    [Fact]
    public void Variation_changes_arm_segment_widths()
    {
        var plain = ArmSegmentWidths(variation: 0, seed: 4);
        bool anyDifferent = Enumerable.Range(1, 8).Any(seed =>
        {
            var varied = ArmSegmentWidths(variation: 1, seed);
            return varied.Count != plain.Count || varied.Zip(plain).Any(pair => Math.Abs(pair.First - pair.Second) > 1e-4);
        });
        Assert.True(anyDifferent, "Variation never changed the arm widths.");
    }

    /// <summary>Widths of the bars along the upward arm, from the hub out.</summary>
    private static List<double> ArmSegmentWidths(double variation, int seed)
    {
        var settings = SnowflakeSettings.CreateDefault();
        settings.Variation = variation;
        settings.ArmTaper = 0;
        settings.ArmWidth = 0.07;
        settings.BranchRows = 3;
        settings.CenterPlate = 0;
        settings.Seed = seed;

        // Bars are elongated hexagons. Points 0 and 2 are the two shoulders at the start of the bar,
        // so their distance is the bar width. Regular hexagons are plates, not bars.
        var segments = new List<(double Y, double Width)>();
        foreach (var polygon in SnowflakeBuilder.Build(settings))
        {
            if (polygon.Points.Length != 6 || IsRegular(polygon))
                continue;
            double centerX = polygon.Points.Average(point => point.X);
            double centerY = polygon.Points.Average(point => point.Y);
            if (Math.Abs(centerX) > 1e-6 || centerY <= 0)
                continue;
            segments.Add((centerY, (polygon.Points[2] - polygon.Points[0]).Length));
        }

        return segments.OrderBy(segment => segment.Y).Select(segment => segment.Width).ToList();
    }
    [Fact]
    public void Pattern_reaches_the_unit_circle_and_is_rotationally_symmetric()
    {
        var settings = SnowflakeSettings.CreateDefault();
        settings.Variation = 0.7;
        settings.Seed = 99;
        var polygons = SnowflakeBuilder.Build(settings);

        double maxRadius = polygons.SelectMany(polygon => polygon.Points).Max(point => point.Length);
        Assert.InRange(maxRadius, 0.999, 1.001);
        Assert.All(polygons, polygon => Assert.True(polygon.SignedArea() > 0));

        var points = polygons.SelectMany(polygon => polygon.Points).ToArray();
        double step = Math.PI * 2.0 / 6;
        foreach (var point in points)
        {
            double cosine = Math.Cos(step);
            double sine = Math.Sin(step);
            var rotated = new Vec2(point.X * cosine - point.Y * sine, point.X * sine + point.Y * cosine);
            Assert.Contains(points, other => (other - rotated).Length < 1e-6);
        }
    }

    [Fact]
    public void Zero_variation_ignores_the_seed()
    {
        var first = SnowflakeSettings.CreateDefault();
        first.Variation = 0;
        first.Seed = 1;
        var second = first.Clone();
        second.Seed = 999_999;

        Assert.Equal(Signature(SnowflakeBuilder.Build(first)), Signature(SnowflakeBuilder.Build(second)));
    }

    [Fact]
    public void Different_seeds_change_the_pattern_when_variation_is_on()
    {
        var first = SnowflakeSettings.CreateDefault();
        first.Variation = 0.8;
        first.Seed = 1;
        var second = first.Clone();
        second.Seed = 2;

        Assert.NotEqual(Signature(SnowflakeBuilder.Build(first)), Signature(SnowflakeBuilder.Build(second)));
    }

    [Fact]
    public void Thickness_changes_height_without_changing_the_plan()
    {
        var thin = SnowflakeSettings.CreateDefault();
        thin.Thickness = 1;
        var thick = thin.Clone();
        thick.Thickness = 8;

        var thinMesh = SnowflakeModel.BuildMesh(thin);
        var thickMesh = SnowflakeModel.BuildMesh(thick);

        Assert.Equal(thinMesh.MaxPlanRadius(), thickMesh.MaxPlanRadius(), precision: 6);
        Assert.Equal(1, thinMesh.Vertices.Max(vertex => vertex.Z), precision: 6);
        Assert.Equal(8, thickMesh.Vertices.Max(vertex => vertex.Z), precision: 6);
    }

    [Fact]
    public void Same_settings_write_the_same_stl_bytes()
    {
        var settings = SnowflakeSettings.CreateDefault();
        byte[] first = StlWriter.ToBytes(SnowflakeModel.BuildMesh(settings), StlWriter.HeaderFor(settings));
        byte[] second = StlWriter.ToBytes(SnowflakeModel.BuildMesh(settings), StlWriter.HeaderFor(settings));
        Assert.Equal(first, second);
    }

    [Fact]
    public void Stl_is_binary_and_records_the_print_size()
    {
        var settings = SnowflakeSettings.CreateDefault();
        settings.Diameter = 80;
        settings.Thickness = 3;
        var mesh = SnowflakeModel.BuildMesh(settings);
        byte[] bytes = StlWriter.ToBytes(mesh, StlWriter.HeaderFor(settings));

        Assert.Equal(84 + mesh.Triangles.Length * 50, bytes.Length);
        Assert.Equal((uint)mesh.Triangles.Length, BitConverter.ToUInt32(bytes, 80));

        string header = Encoding.ASCII.GetString(bytes, 0, 80);
        Assert.StartsWith("SnowflakeStudio", header);
        Assert.DoesNotContain("solid", header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("80.00", header, StringComparison.Ordinal);
        Assert.Contains("3.00", header, StringComparison.Ordinal);
        Assert.Contains(settings.Seed.ToString(CultureInfo.InvariantCulture), header, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(777379)]
    [InlineData(285499)]
    [InlineData(48291)]
    public void Exported_top_face_matches_the_drawn_shapes(int seed)
    {
        // Every point that a bar or plate covers must be printed, and nothing else.
        // A floating-point tessellator used to drop and duplicate slivers where bars overlapped.
        var settings = SnowflakeSettings.CreateDefault();
        settings.RandomizeShape(new Random(seed), new RandomizeOptions { LockSeed = true });
        settings.Seed = seed;
        double radius = settings.Diameter * 0.5;
        var shapes = SnowflakeBuilder.Build(settings);
        var mesh = SnowflakeModel.BuildMesh(settings);
        var caps = mesh.Triangles
            .Select(triangle => new[] { mesh.Vertices[triangle.A], mesh.Vertices[triangle.B], mesh.Vertices[triangle.C] })
            .Where(corners => corners.All(corner => corner.Z > settings.Thickness * 0.5))
            .ToArray();

        // Sample a grid over the unit square. Each shape and cap triangle marks only the cells in its bounding box.
        const int grid = 400;
        const double margin = 2e-3;
        var clearlyInside = new bool[grid * grid];
        var nearShape = new bool[grid * grid];
        var covering = new int[grid * grid];
        foreach (var shape in shapes)
        {
            ForEachCellNear(shape.Points, grid, (cell, x, y) =>
            {
                clearlyInside[cell] |= InsideConvex(shape, x, y, margin);
                nearShape[cell] |= InsideConvex(shape, x, y, -margin);
            });
        }

        foreach (var corners in caps)
        {
            var unit = corners.Select(corner => new Vec2(corner.X / radius, corner.Y / radius)).ToArray();
            ForEachCellNear(unit, grid, (cell, x, y) =>
            {
                if (InTriangle(unit, x, y))
                    covering[cell]++;
            });
        }

        int mismatches = 0;
        for (int cell = 0; cell < grid * grid; cell++)
        {
            if (clearlyInside[cell] != nearShape[cell])
                continue; // too close to an edge to judge on a sampling grid
            if (covering[cell] != (clearlyInside[cell] ? 1 : 0))
                mismatches++;
        }

        Assert.Equal(0, mismatches);
    }

    [Fact]
    public void Top_face_area_equals_the_outline_area()
    {
        var settings = SnowflakeSettings.CreateDefault();
        settings.Diameter = 100;
        settings.Thickness = 2;
        var outline = SnowflakeModel.BuildOutline(settings);
        var mesh = SnowflakeModel.BuildMesh(outline, settings);

        double radius = settings.Diameter * 0.5;
        double expectedVolume = outline.Area * radius * radius * settings.Thickness;
        Assert.Equal(expectedVolume, MeshValidation.SignedVolume(mesh), precision: 3);
    }

    [Fact]
    public void Clockwise_shapes_add_area_instead_of_cutting_holes()
    {
        Polygon counterclockwise = new([new Vec2(0, 0), new Vec2(2, 0), new Vec2(2, 2), new Vec2(0, 2)]);
        Polygon clockwise = new([new Vec2(1, 1), new Vec2(1, 3), new Vec2(3, 3), new Vec2(3, 1)]);

        var outline = Outline.Union([counterclockwise, clockwise]);

        Assert.Single(outline.Contours);
        Assert.Equal(7, outline.Area, precision: 9);
    }

    [Fact]
    public void Outline_reaches_the_unit_circle()
    {
        var outline = SnowflakeModel.BuildOutline(SnowflakeSettings.CreateDefault());
        Assert.InRange(outline.MaxRadius, 1 - 1e-7, 1 + 1e-7);
    }

    private static bool IsRegular(Polygon polygon)
    {
        var center = new Vec2(polygon.Points.Average(point => point.X), polygon.Points.Average(point => point.Y));
        double radius = (polygon.Points[0] - center).Length;
        return polygon.Points.All(point => Math.Abs((point - center).Length - radius) < 1e-6);
    }

    /// <summary>Inside a CCW convex polygon by at least <paramref name="margin"/> (negative widens it).</summary>
    private static bool InsideConvex(Polygon polygon, double x, double y, double margin)
    {
        var points = polygon.Points;
        for (int i = 0; i < points.Length; i++)
        {
            var a = points[i];
            var edge = points[(i + 1) % points.Length] - a;
            double length = edge.Length;
            if (length < 1e-14)
                continue;
            if ((edge.X * (y - a.Y) - edge.Y * (x - a.X)) / length < margin)
                return false;
        }

        return true;
    }

    /// <summary>Visits the sample cells of a <paramref name="grid"/>² grid over [-1, 1]² that lie near the points' bounding box.</summary>
    private static void ForEachCellNear(Vec2[] points, int grid, Action<int, double, double> visit)
    {
        int Column(double value) => Math.Clamp((int)((value + 1) * 0.5 * grid), 0, grid - 1);
        int i0 = Column(points.Min(point => point.X) - 0.01), i1 = Column(points.Max(point => point.X) + 0.01);
        int j0 = Column(points.Min(point => point.Y) - 0.01), j1 = Column(points.Max(point => point.Y) + 0.01);
        for (int j = j0; j <= j1; j++)
        {
            for (int i = i0; i <= i1; i++)
                visit(j * grid + i, -1 + (i + 0.5) * 2.0 / grid, -1 + (j + 0.5) * 2.0 / grid);
        }
    }

    private static bool InTriangle(Vec2[] corners, double x, double y)
    {
        static double Side(Vec2 a, Vec2 b, double x, double y)
            => (b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X);

        double d1 = Side(corners[0], corners[1], x, y);
        double d2 = Side(corners[1], corners[2], x, y);
        double d3 = Side(corners[2], corners[0], x, y);
        return (d1 >= 0 && d2 >= 0 && d3 >= 0) || (d1 <= 0 && d2 <= 0 && d3 <= 0);
    }

    private static string Signature(IReadOnlyList<Polygon> polygons)
    {
        var builder = new System.Text.StringBuilder();
        foreach (var polygon in polygons)
        {
            foreach (var point in polygon.Points)
            {
                builder.Append(point.X.ToString("F5", CultureInfo.InvariantCulture));
                builder.Append(',');
                builder.Append(point.Y.ToString("F5", CultureInfo.InvariantCulture));
                builder.Append(';');
            }

            builder.Append('|');
        }

        return builder.ToString();
    }
}
