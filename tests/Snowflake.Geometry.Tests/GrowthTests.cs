using Clipper2Lib;
using Snowflake.Geometry;
using Snowflake.Geometry.Growth;

namespace Snowflake.Geometry.Tests;

/// <summary>
/// The grown crystal: the lattice's symmetry bookkeeping, a repeatable simulation, and an outline
/// that prints as one sturdy piece at the requested size.
/// </summary>
public class GrowthTests
{
    [Fact]
    public void Lattice_stores_one_cell_per_symmetry_orbit()
    {
        var lattice = HexLattice.Get(12);
        int full = 3 * 12 * 13 + 1;

        Assert.Equal(full, lattice.Images.Sum(images => images.Length));
        Assert.Equal((0, 0), lattice.Cells[lattice.CenterIndex]);
        for (int i = 0; i < lattice.Count; i++)
        {
            Assert.Equal(lattice.Cells[i], HexLattice.Canonical(lattice.Cells[i]));
            foreach (var image in lattice.Images[i])
                Assert.Equal(lattice.Cells[i], HexLattice.Canonical(image));
        }
    }

    [Fact]
    public void Lattice_neighbors_point_at_the_representative_or_outside()
    {
        var lattice = HexLattice.Get(10);
        for (int i = 0; i < lattice.Count; i++)
        {
            var cell = lattice.Cells[i];
            for (int k = 0; k < 6; k++)
            {
                var direction = HexLattice.Directions[k];
                var neighbor = (cell.Q + direction.Q, cell.R + direction.R);
                int stored = lattice.Neighbors[i * 6 + k];
                if (HexLattice.HexDistance(neighbor) > lattice.Radius)
                    Assert.Equal(HexLattice.Outside, stored);
                else
                    Assert.Equal(HexLattice.Canonical(neighbor), lattice.Cells[stored]);
            }
        }
    }

    [Fact]
    public void Default_crystal_grows_to_the_edge()
    {
        var crystal = GrowthModel.Grow(GrowthSettings.CreateDefault());

        Assert.True(crystal.IsFinished);
        Assert.Equal(1, crystal.Progress, 6);
        Assert.True(crystal.FrozenCellCount > 100);
    }

    [Fact]
    public void Same_settings_grow_the_same_crystal_even_with_noise()
    {
        var settings = GrowthSettings.CreateDefault();
        settings.Resolution = 70;
        settings.Noise = 0.01;
        settings.Seed = 5;

        var first = GrowthModel.Grow(settings).FrozenCells().ToArray();
        var second = GrowthModel.Grow(settings).FrozenCells().ToArray();
        Assert.Equal(first, second);

        settings.Seed = 6;
        var other = GrowthModel.Grow(settings).FrozenCells().ToArray();
        Assert.NotEqual(first, other);
    }

    [Fact]
    public void Grown_cells_are_mirror_symmetric_about_the_vertical_arm()
    {
        var settings = GrowthSettings.CreateDefault();
        settings.Resolution = 80;
        settings.Noise = 0.01;
        var cells = GrowthModel.Grow(settings).TraceCells(1);

        // On the tracing grid a mirror across the vertical arm only negates x, so the check is exact.
        var mirrored = new Paths64(cells.Select(path => new Path64(path.Select(point => new Point64(-point.X, point.Y)))));
        var difference = Clipper.Xor(cells, mirrored, FillRule.NonZero);

        Assert.True(Clipper.Area(cells) > 0);
        Assert.Equal(0, Clipper.Area(difference));
    }

    public static TheoryData<int, double> RandomCases()
    {
        var data = new TheoryData<int, double>();
        for (int i = 0; i < 8; i++)
            data.Add(i, i % 2 == 0 ? 50 : 100);
        return data;
    }

    [Theory]
    [MemberData(nameof(RandomCases))]
    public void Random_crystals_are_one_piece_with_printable_bars_and_holes(int seed, double diameter)
    {
        var settings = GrowthSettings.CreateDefault();
        settings.RandomizeShape(new Random(seed));
        settings.Resolution = 80;
        settings.Diameter = diameter;
        double radius = diameter * 0.5;

        var outline = GrowthModel.BuildOutline(settings);

        Assert.Single(outline.Contours, contour => contour.SignedArea() > 0);
        Assert.InRange(outline.Contours.Max(contour => contour.Points.Max(point => point.Length)), 0.999, 1.001);

        foreach (var hole in outline.Contours.Where(contour => contour.SignedArea() < 0))
        {
            double holeAreaMm2 = -hole.SignedArea() * radius * radius;
            Assert.True(
                holeAreaMm2 > settings.MinFeature * settings.MinFeature,
                $"Hole of {holeAreaMm2:0.00} mm² is too small to print.");
        }

        // Shrinking by just under half the smallest feature must leave the crystal whole.
        double minFeature = settings.MinFeature / radius;
        var shrunk = Clipper.InflatePaths(
            outline.Paths, -minFeature * 0.45 * Outline.GridScale, JoinType.Round, EndType.Polygon);
        Assert.Single(shrunk, path => Clipper.IsPositive(path));
    }

    [Fact]
    public void Grown_crystal_exports_as_a_closed_solid_at_the_requested_size()
    {
        var settings = GrowthSettings.CreateDefault();
        settings.Diameter = 60;
        settings.Thickness = 2;
        var mesh = GrowthModel.BuildMesh(GrowthModel.BuildOutline(settings), settings);

        Assert.True(MeshValidation.IsWatertight(mesh, out int open), $"Open edges: {open}");
        Assert.InRange(mesh.MaxPlanRadius() * 2, settings.Diameter - 0.02, settings.Diameter + 0.02);
    }

    [Fact]
    public void Locked_growth_values_are_not_randomized()
    {
        var settings = GrowthSettings.CreateDefault();
        var before = settings.Clone();
        var options = new GrowthRandomizeOptions
        {
            LockResolution = true,
            LockHumidity = true,
            LockFaceting = true,
            LockAirChanges = true,
            LockThirdFaceting = true,
            LockNotchFill = true,
            LockSeed = true,
        };

        settings.RandomizeShape(new Random(9), options);

        Assert.Equal(before.Diameter, settings.Diameter);
        Assert.Equal(before.Thickness, settings.Thickness);
        Assert.Equal(before.MinFeature, settings.MinFeature);
        Assert.Equal(before.Resolution, settings.Resolution);
        Assert.Equal(before.Humidity, settings.Humidity);
        Assert.Equal(before.Faceting, settings.Faceting);
        Assert.Equal(before.AirChanges, settings.AirChanges);
        Assert.Equal(before.ThirdFaceting, settings.ThirdFaceting);
        Assert.Equal(before.NotchFill, settings.NotchFill);
        Assert.Equal(before.Seed, settings.Seed);
        Assert.NotEqual(before.ToConditions(), settings.ToConditions());
    }

    [Fact]
    public void Air_passes_through_each_stage_in_order()
    {
        var conditions = new GrowthConditions
        {
            Humidity = 0.5,
            Faceting = 2.0,
            AirChanges = 2,
            SecondAt = 0.3,
            SecondHumidity = 0.7,
            SecondFaceting = 1.2,
            ThirdAt = 0.7,
            ThirdHumidity = 0.6,
            ThirdFaceting = 1.9,
            ChangeSpan = 0.1,
        };

        Assert.Equal(0.5, conditions.HumidityAt(0.1), 9);
        Assert.Equal(0.7, conditions.HumidityAt(0.5), 9);
        Assert.Equal(0.6, conditions.HumidityAt(0.9), 9);
        Assert.Equal(1.2, conditions.FacetingAt(0.5), 9);
        Assert.InRange(conditions.FacetingAt(0.3), 1.2, 2.0);

        // Airs the crystal never reaches are ignored.
        Assert.Equal(2.0, (conditions with { AirChanges = 0 }).FacetingAt(0.9), 9);
        Assert.Equal(1.2, (conditions with { AirChanges = 1 }).FacetingAt(0.9), 9);
    }

    [Fact]
    public void Unused_airs_do_not_change_the_crystal()
    {
        var settings = GrowthSettings.CreateDefault();
        settings.AirChanges = 1;
        var before = settings.ToConditions();
        settings.ThirdFaceting = 2.5;
        settings.ThirdAt = 0.9;
        Assert.Equal(before, settings.ToConditions());

        settings.AirChanges = 2;
        Assert.NotEqual(before, settings.ToConditions());
    }

    [Fact]
    public void Random_crystals_vary_and_rarely_stall_or_fill_in()
    {
        // Each history grows a different kind of crystal, so random crystals should spread
        // over a wide range of fill instead of bunching at plain plates or fat stars.
        var fills = new double[24];
        var finished = new bool[24];
        Parallel.For(0, fills.Length, i =>
        {
            var settings = GrowthSettings.CreateDefault();
            settings.RandomizeShape(new Random(100 + i));
            settings.Resolution = 70;
            var crystal = GrowthModel.Grow(settings);
            finished[i] = crystal.IsFinished && crystal.Progress >= 1;
            fills[i] = GrowthModel.BuildOutline(crystal, settings).Area / (1.5 * Math.Sqrt(3));
        });

        Assert.True(finished.Count(done => done) >= 23, $"{finished.Count(done => !done)} crystals stalled.");
        Assert.True(fills.Count(fill => fill > 0.88) <= 2, "Too many crystals filled into plain hexagons.");
        Assert.True(fills.Max() - fills.Min() > 0.4, $"Fill only spans {fills.Min():0.00} to {fills.Max():0.00}.");
    }

    [Fact]
    public void Randomized_values_stay_in_range()
    {
        var random = new Random(3);
        for (int i = 0; i < 200; i++)
        {
            var settings = GrowthSettings.CreateDefault();
            settings.RandomizeShape(random, new GrowthRandomizeOptions { LockResolution = false });
            Assert.InRange(settings.Resolution, GrowthRanges.MinResolution, GrowthRanges.MaxResolution);
            Assert.InRange(settings.ThirdHumidity, GrowthRanges.MinHumidity, GrowthRanges.MaxHumidity);
            Assert.InRange(settings.SecondFaceting, GrowthRanges.MinFaceting, GrowthRanges.MaxFaceting);
            Assert.InRange(settings.NotchFill, GrowthRanges.MinNotchFill, GrowthRanges.MaxNotchFill);
            Assert.InRange(settings.IceMelting, GrowthRanges.MinIceMelting, GrowthRanges.MaxIceMelting);
            Assert.InRange(settings.Noise, GrowthRanges.MinNoise, GrowthRanges.MaxNoise);
        }
    }

    [Fact]
    public void Grown_design_saves_and_opens_in_the_grow_tab()
    {
        var original = GrowthSettings.CreateDefault();
        original.RandomizeShape(new Random(11));

        string path = Path.Combine(Path.GetTempPath(), $"snowflake-grow-{Guid.NewGuid():N}{SnowflakeFile.Extension}");
        try
        {
            SnowflakeFile.Save(path, original);
            var design = SnowflakeFile.Open(path);

            Assert.Equal(DesignMethod.Grow, design.Method);
            Assert.Null(design.Construct);
            Assert.NotNull(design.Grow);
            Assert.Equal(SnowflakeFile.ToJson(original), SnowflakeFile.ToJson(design.Grow!));
            Assert.Equal(original.ToConditions(), design.Grow!.ToConditions());

            // The Construct loader refuses a grown design rather than reading it as defaults.
            Assert.ThrowsAny<Exception>(() => SnowflakeFile.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Construct_design_opens_in_the_construct_tab()
    {
        var json = SnowflakeFile.ToJson(SnowflakeSettings.CreateDefault());
        var design = SnowflakeFile.Read(json);

        Assert.Equal(DesignMethod.Construct, design.Method);
        Assert.NotNull(design.Construct);
        Assert.Null(design.Grow);
    }
}
