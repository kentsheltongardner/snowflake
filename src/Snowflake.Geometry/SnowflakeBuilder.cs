namespace Snowflake.Geometry;

/// <summary>
/// Builds a snowflake as filled polygons inside the unit circle.
/// One arm is generated, mirrored across its spine, then copied by rotation so the
/// symmetry is exact. The result is scaled so the farthest vertex lies on the circle,
/// which becomes the major diameter at export.
/// </summary>
public static class SnowflakeBuilder
{
    private const double ArmTipFraction = 0.02;
    private const double BranchTipFraction = 0.12;
    private const double ChildWidthFactor = 0.7;
    private const double OuterBranchWidthFactor = 0.75;

    public static List<Polygon> Build(SnowflakeSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        int symmetry = settings.SymmetryCount;
        var random = new SplitMix64(settings.Seed);
        IReadOnlyList<Bud> side = settings.BranchRowCount == 0
            ? []
            : CreatePrimarySide(settings, random);

        var arm = new List<Polygon>();
        AddArm(arm, settings, Math.PI / 2.0, side);

        var polygons = new List<Polygon>(arm.Count * symmetry + 2);
        double step = Math.PI * 2.0 / symmetry;
        for (int sector = 0; sector < symmetry; sector++)
        {
            foreach (var polygon in arm)
                polygons.Add(sector == 0 ? polygon : polygon.Rotated(sector * step));
        }

        polygons.Add(Polygon.Regular(new Vec2(0, 0), settings.HubSize, symmetry, Math.PI / 2.0));
        if (settings.Crystals > 0.02)
        {
            double radius = settings.HubSize * (0.85 + 0.9 * settings.Crystals);
            double rotation = Math.PI / 2.0 + Math.PI / symmetry;
            polygons.Add(Polygon.Regular(new Vec2(0, 0), radius, symmetry, rotation));
        }

        Normalize(polygons);
        polygons.RemoveAll(polygon => polygon.Points.Length < 3 || Math.Abs(polygon.SignedArea()) < 1e-10);
        return polygons;
    }

    /// <summary>
    /// Approximate width of the narrowest stem, in millimeters. Tips taper to a point on purpose,
    /// so this measures the stem a nozzle actually has to deposit.
    /// </summary>
    public static double ApproximateThinnestFeatureMm(SnowflakeSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        const double armSample = 0.82;
        double armStem = settings.ArmWidth * (1.0 - settings.ArmTaper * Math.Pow(armSample, 0.85));
        armStem = Math.Max(armStem, settings.ArmWidth * ArmTipFraction);
        double thinnest = armStem;

        if (settings.BranchRowCount > 0)
        {
            double stem = settings.BranchWidth * OuterBranchWidthFactor;
            thinnest = Math.Min(thinnest, stem);
            if (settings.LevelCount >= 2)
                thinnest = Math.Min(thinnest, stem * ChildWidthFactor);
            if (settings.LevelCount >= 3)
                thinnest = Math.Min(thinnest, stem * ChildWidthFactor * ChildWidthFactor);
        }

        return thinnest * (settings.Diameter * 0.5);
    }

    private static void AddArm(List<Polygon> polygons, SnowflakeSettings settings, double angle, IReadOnlyList<Bud> side)
    {
        var axis = Vec2.FromAngle(angle);
        var left = axis.Perpendicular;
        double inner = settings.HubSize * 0.5;
        const double outer = 1.0;
        const int samples = 8;

        var leftRail = new List<Vec2>(samples);
        var rightRail = new List<Vec2>(samples);
        for (int i = 0; i < samples; i++)
        {
            double t = i / (double)(samples - 1);
            double radius = inner + (outer - inner) * t;
            double halfWidth = ArmHalfWidth(settings, t);
            var center = axis * radius;
            leftRail.Add(center + left * halfWidth);
            rightRail.Add(center - left * halfWidth);
        }

        polygons.Add(Polygon.FromRails(leftRail, rightRail));

        if (settings.Crystals > 0.001)
        {
            for (int crystal = 1; crystal <= 3; crystal++)
            {
                double t = crystal / 4.2;
                double radius = inner + (outer - inner) * t;
                double size = ArmHalfWidth(settings, t) * 2.0 * (0.4 + 0.95 * settings.Crystals);
                polygons.Add(Polygon.Regular(axis * radius, size, 6, angle + Math.PI / 6.0));
            }
        }

        foreach (var bud in side)
        {
            PlaceBud(polygons, settings, axis * inner, angle, outer - inner, settings.ArmWidth, bud, depth: 0);
            PlaceBud(polygons, settings, axis * inner, angle, outer - inner, settings.ArmWidth, Mirror(bud), depth: 0);
        }
    }

    private static void PlaceBud(
        List<Polygon> polygons,
        SnowflakeSettings settings,
        Vec2 parentStart,
        double parentAngle,
        double parentLength,
        double parentWidth,
        Bud bud,
        int depth)
    {
        if (parentLength < 0.02)
            return;

        var parentDirection = Vec2.FromAngle(parentAngle);
        var origin = parentStart + parentDirection * (parentLength * bud.Along);
        double angle = parentAngle + bud.AngleOffsetRadians;
        var direction = Vec2.FromAngle(angle);

        double length = depth == 0
            ? settings.BranchLength * MiddleHeavy(bud.Along) * bud.LengthScale
            : parentLength * settings.ChildScale * Lerp(0.95, 0.55, bud.Along) * bud.LengthScale;

        double width = depth == 0
            ? settings.BranchWidth * Lerp(1.0, OuterBranchWidthFactor, bud.Along) * bud.WidthScale
            : parentWidth * ChildWidthFactor * bud.WidthScale;
        width = Math.Max(width, 0.004);

        double tipWidth = Math.Max(width * (1.0 - settings.BranchTaper), width * BranchTipFraction);
        double reach = DistanceToCircle(origin, direction, Math.Max(0.05, 1.0 - tipWidth * 0.5 - 0.004));
        length = Math.Min(length, Math.Max(0, reach));
        if (length < 0.018)
            return;

        polygons.Add(Tapered(origin, origin + direction * length, width, tipWidth));

        if (depth == 0 && settings.Crystals > 0.2)
        {
            double node = width * (0.5 + 0.7 * settings.Crystals);
            polygons.Add(Polygon.Regular(origin, node, 6, angle + Math.PI / 6.0));
        }

        if (length < 0.045)
            return;

        foreach (var child in bud.Children)
            PlaceBud(polygons, settings, origin, angle, length, width, child, depth + 1);
    }

    private static Polygon Tapered(Vec2 start, Vec2 end, double widthStart, double widthEnd)
    {
        var direction = (end - start).Normalized();
        var left = direction.Perpendicular;
        double length = (end - start).Length;
        var mid = start + direction * (length * 0.55);
        double widthMid = widthStart * 0.72 + widthEnd * 0.28;
        double halfStart = widthStart * 0.5;
        double halfMid = widthMid * 0.5;
        double halfEnd = widthEnd * 0.5;
        return new Polygon(
        [
            start - left * halfStart,
            mid - left * halfMid,
            end - left * halfEnd,
            end + left * halfEnd,
            mid + left * halfMid,
            start + left * halfStart,
        ]);
    }

    private static List<Bud> CreatePrimarySide(SnowflakeSettings settings, SplitMix64 random)
    {
        int rows = settings.BranchRowCount;
        int childRows = settings.LevelCount >= 2 ? Math.Clamp((rows + 1) / 2, 1, 4) : 0;
        bool grandchildren = settings.LevelCount >= 3;
        var buds = new List<Bud>(rows);

        for (int row = 0; row < rows; row++)
        {
            double u = rows == 1 ? 0.55 : row / (double)(rows - 1);
            double along = Lerp(0.2, 0.86, u) + random.NextSigned() * settings.Variation * 0.04;
            var bud = new Bud
            {
                Along = Math.Clamp(along, 0.14, 0.92),
                AngleOffsetRadians = Degrees(settings.BranchAngle) + random.NextSigned() * settings.Variation * Degrees(6),
                LengthScale = 1 + random.NextSigned() * settings.Variation * 0.18,
                WidthScale = 1 + random.NextSigned() * settings.Variation * 0.08,
            };

            for (int child = 0; child < childRows; child++)
            {
                double childAlong = childRows == 1
                    ? 0.55
                    : Lerp(0.32, 0.78, child / (double)(childRows - 1));
                AddChildPair(bud, childAlong, settings, random, grandchildren);
            }

            buds.Add(bud);
        }

        return buds;
    }

    private static void AddChildPair(Bud parent, double along, SnowflakeSettings settings, SplitMix64 random, bool grandchildren)
    {
        for (int side = 0; side < 2; side++)
        {
            double sign = side == 0 ? 1 : -1;
            var child = new Bud
            {
                Along = Math.Clamp(along + random.NextSigned() * settings.Variation * 0.03, 0.22, 0.84),
                AngleOffsetRadians = sign * Degrees(settings.BranchAngle) + random.NextSigned() * settings.Variation * Degrees(5),
                LengthScale = 1 + random.NextSigned() * settings.Variation * 0.12,
                WidthScale = 1 + random.NextSigned() * settings.Variation * 0.05,
            };
            if (grandchildren)
                AddGrandchildPair(child, settings, random);
            parent.Children.Add(child);
        }
    }

    private static void AddGrandchildPair(Bud parent, SnowflakeSettings settings, SplitMix64 random)
    {
        double along = Math.Clamp(0.55 + random.NextSigned() * settings.Variation * 0.05, 0.35, 0.75);
        for (int side = 0; side < 2; side++)
        {
            double sign = side == 0 ? 1 : -1;
            parent.Children.Add(new Bud
            {
                Along = along,
                AngleOffsetRadians = sign * Degrees(settings.BranchAngle) + random.NextSigned() * settings.Variation * Degrees(4),
                LengthScale = 1 + random.NextSigned() * settings.Variation * 0.1,
                WidthScale = 1,
            });
        }
    }

    private static Bud Mirror(Bud bud)
    {
        var mirror = new Bud
        {
            Along = bud.Along,
            AngleOffsetRadians = -bud.AngleOffsetRadians,
            LengthScale = bud.LengthScale,
            WidthScale = bud.WidthScale,
        };
        foreach (var child in bud.Children)
            mirror.Children.Add(Mirror(child));
        return mirror;
    }

    private static double ArmHalfWidth(SnowflakeSettings settings, double t)
    {
        double width = settings.ArmWidth * (1.0 - settings.ArmTaper * Math.Pow(Math.Clamp(t, 0, 1), 0.85));
        width = Math.Max(width, settings.ArmWidth * ArmTipFraction);
        return width * 0.5;
    }

    /// <summary>Longest side branches near the middle of the arm, shorter toward the hub and the tip.</summary>
    private static double MiddleHeavy(double along)
    {
        double dome = 1.0 - Math.Abs(along - 0.48) * 0.9;
        return Math.Clamp(dome, 0.38, 1);
    }

    private static double DistanceToCircle(Vec2 origin, Vec2 direction, double radius)
    {
        double radiusSquared = radius * radius;
        if (origin.LengthSquared > radiusSquared)
            return 0;

        double b = origin.Dot(direction);
        double c = origin.LengthSquared - radiusSquared;
        double discriminant = b * b - c;
        if (discriminant <= 0)
            return 0;

        return Math.Max(0, -b + Math.Sqrt(discriminant));
    }

    private static void Normalize(List<Polygon> polygons)
    {
        double maxSquared = 0;
        foreach (var polygon in polygons)
        {
            foreach (var point in polygon.Points)
                maxSquared = Math.Max(maxSquared, point.LengthSquared);
        }

        double maxRadius = Math.Sqrt(maxSquared);
        if (maxRadius < 1e-8 || Math.Abs(maxRadius - 1) < 1e-9)
            return;

        double scale = 1.0 / maxRadius;
        for (int i = 0; i < polygons.Count; i++)
            polygons[i] = polygons[i].Scaled(scale);
    }

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    private static double Degrees(double degrees) => degrees * (Math.PI / 180.0);

    private sealed class Bud
    {
        public double Along { get; init; }

        public double AngleOffsetRadians { get; init; }

        public double LengthScale { get; init; }

        public double WidthScale { get; init; }

        public List<Bud> Children { get; } = [];
    }

    /// <summary>Fixed splitmix64 stream so a seed rebuilds the same flake across machines.</summary>
    private sealed class SplitMix64
    {
        private ulong _state;

        public SplitMix64(int seed) => _state = (ulong)(uint)seed;

        public double NextDouble()
        {
            _state += 0x9E3779B97F4A7C15UL;
            ulong z = _state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (z >> 11) * (1.0 / (1UL << 53));
        }

        public double NextSigned() => NextDouble() * 2.0 - 1.0;
    }
}
