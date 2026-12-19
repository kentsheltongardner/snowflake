namespace Snowflake.Geometry;

/// <summary>
/// Builds a snowflake as filled polygons inside the unit circle.
/// One arm is generated, mirrored across its spine, then copied by rotation so the
/// six-fold symmetry is exact. Branches are chains of elongated hexagonal bars. Each bar has
/// its own length and width, and the next branch grows from the joint between bars.
/// The result is scaled so the farthest vertex lies on the circle, which becomes the
/// major diameter at export.
/// </summary>
public static class SnowflakeBuilder
{
    private const int Fold = 6;
    private const double BranchAngle = Math.PI / 3.0;
    private const double ChildWidthFactor = 0.85;

    public static List<Polygon> Build(SnowflakeSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var random = new SplitMix64(settings.Seed);
        var arm = new List<Polygon>();
        AddArm(arm, settings, Math.PI / 2.0, random);

        var polygons = new List<Polygon>(arm.Count * Fold + 2);
        double step = Math.PI * 2.0 / Fold;
        for (int sector = 0; sector < Fold; sector++)
        {
            foreach (var polygon in arm)
                polygons.Add(sector == 0 ? polygon : polygon.Rotated(sector * step));
        }

        polygons.Add(Polygon.Regular(new Vec2(0, 0), settings.HubSize, Fold, Math.PI / 2.0));
        if (settings.Crystals > 0.02)
        {
            double radius = settings.HubSize * (0.85 + 0.9 * settings.Crystals);
            // The plate used to sit 30° off the arms, so a flat faced each branch.
            // Indexing it by that 30° puts a point on every branch centerline.
            polygons.Add(Polygon.Regular(new Vec2(0, 0), radius, Fold, Math.PI / 6.0));
        }

        Normalize(polygons);
        polygons.RemoveAll(polygon => polygon.Points.Length < 3 || Math.Abs(polygon.SignedArea()) < 1e-10);
        return polygons;
    }

    /// <summary>
    /// Approximate width of the narrowest stem, in millimeters. Each bar keeps a
    /// constant width, so this is the narrowest bar a nozzle has to deposit.
    /// </summary>
    public static double ApproximateThinnestFeatureMm(SnowflakeSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        double thinnest = Narrowest(settings.ArmWidth, settings.ArmTaper);

        if (settings.BranchRowCount > 0)
        {
            double branch = Narrowest(settings.BranchWidth, settings.BranchTaper);
            thinnest = Math.Min(thinnest, branch);
            if (settings.LevelCount >= 2)
                thinnest = Math.Min(thinnest, Narrowest(settings.BranchWidth * ChildWidthFactor, settings.BranchTaper));
            if (settings.LevelCount >= 3)
            {
                double grandchild = settings.BranchWidth * ChildWidthFactor * ChildWidthFactor;
                thinnest = Math.Min(thinnest, Narrowest(grandchild, settings.BranchTaper));
            }
        }

        return thinnest * (settings.Diameter * 0.5);
    }

    private static void AddArm(List<Polygon> polygons, SnowflakeSettings settings, double angle, SplitMix64 random)
    {
        var axis = Vec2.FromAngle(angle);
        double inner = settings.HubSize * 0.42;
        double span = 1.0 - inner;
        int rows = settings.BranchRowCount;
        int segmentCount = Math.Max(3, rows + 1);
        double[] weights = ArmWeights(segmentCount);
        double[] lengths = IndependentShares(weights, span, settings.Variation, random, refit: true);
        double[] widths = new double[segmentCount];
        for (int i = 0; i < segmentCount; i++)
        {
            double t = (i + 0.5) / segmentCount;
            double nominal = Math.Max(settings.ArmWidth * (1.0 - settings.ArmTaper * 0.4 * t), settings.ArmWidth * 0.7);
            widths[i] = IndependentWidth(nominal, settings.Variation, random);
        }

        var cursor = axis * inner;
        double covered = 0;
        for (int i = 0; i < segmentCount; i++)
        {
            var end = cursor + axis * lengths[i];
            AddBar(polygons, i == 0 ? cursor : cursor - axis * JointOverlap(lengths[i], widths[i]), end, widths[i]);

            if (settings.Crystals > 0.001)
            {
                var mid = cursor + axis * (lengths[i] * 0.5);
                double size = widths[i] * (0.55 + settings.Crystals);
                polygons.Add(Polygon.Regular(mid, size, Fold, angle));
            }

            covered += lengths[i];
            bool node = i < rows;
            if (node)
            {
                double along = covered / span;
                var chain = BuildChain(settings, random, depth: 0, along, parentLength: 0, parentNominalWidth: settings.BranchWidth);
                Place(polygons, chain, end, angle + BranchAngle);
                Place(polygons, chain, end, angle - BranchAngle);
            }

            cursor = end;
        }
    }

    private static Chain BuildChain(
        SnowflakeSettings settings,
        SplitMix64 random,
        int depth,
        double along,
        double parentLength,
        double parentNominalWidth)
    {
        int nodes = depth switch
        {
            0 when settings.LevelCount >= 2 => 1,
            1 when settings.LevelCount >= 3 => 1,
            _ => 0,
        };
        int count = Math.Max(2, nodes + 1);
        double total = depth == 0
            ? settings.BranchLength * MiddleHeavy(along)
            : parentLength * settings.ChildScale * (0.92 - 0.25 * along);
        var weights = new double[count];
        for (int i = 0; i < count; i++)
            weights[i] = i == count - 1 ? 0.68 : 1.0;

        double[] lengths = IndependentShares(weights, total, settings.Variation, random, refit: false);
        double nominalWidth = depth == 0 ? settings.BranchWidth : parentNominalWidth * ChildWidthFactor;
        var widths = new double[count];
        for (int i = 0; i < count; i++)
        {
            double t = (i + 0.5) / count;
            double tapered = nominalWidth * (1.0 - settings.BranchTaper * 0.4 * t);
            tapered = Math.Max(tapered, nominalWidth * 0.7);
            widths[i] = IndependentWidth(tapered, settings.Variation, random);
        }

        Chain? sprout = null;
        if (nodes > 0)
        {
            double sproutParentLength = 0;
            foreach (double length in lengths)
                sproutParentLength += length;
            sprout = BuildChain(settings, random, depth + 1, 0.55, sproutParentLength, nominalWidth);
        }

        return new Chain(lengths, widths, sprout, nodes);
    }

    private static void Place(List<Polygon> polygons, Chain chain, Vec2 origin, double angle)
    {
        var direction = Vec2.FromAngle(angle);
        var cursor = origin;
        for (int i = 0; i < chain.Lengths.Length; i++)
        {
            double room = FitLength(cursor, direction, chain.Widths[i], chain.Lengths[i]);
            if (room < 0.012)
                return;

            var end = cursor + direction * room;
            var start = i == 0 ? cursor : cursor - direction * JointOverlap(room, chain.Widths[i]);
            AddBar(polygons, start, end, chain.Widths[i]);
            cursor = end;

            if (chain.Sprout != null && i < chain.SproutNodes)
            {
                Place(polygons, chain.Sprout, cursor, angle + BranchAngle);
                Place(polygons, chain.Sprout, cursor, angle - BranchAngle);
            }
        }
    }

    /// <summary>Elongated hexagonal bar. Width is constant from the joint to the next joint.</summary>
    private static void AddBar(List<Polygon> polygons, Vec2 start, Vec2 end, double width)
    {
        if ((end - start).Length < 0.008 || width < 0.003)
            return;

        var direction = (end - start).Normalized();
        var left = direction.Perpendicular;
        double half = width * 0.5;
        polygons.Add(new Polygon(
        [
            start + left * half - direction * Math.Sqrt(3) / 3 * half,
            start - direction * Math.Sqrt(3) / 3 * width,
            start - left * half - direction * Math.Sqrt(3) / 3 * half,
            end - left * half + direction * Math.Sqrt(3) / 3 * half,
            end + direction * Math.Sqrt(3) / 3 * width,
            end + left * half + direction * Math.Sqrt(3) / 3 * half,
        ]));
    }

    private static double JointOverlap(double length, double width) => Math.Min(length * 0.18, width * 0.45);

    private static double[] ArmWeights(int count)
    {
        var weights = new double[count];
        for (int i = 0; i < count; i++)
        {
            double t = count == 1 ? 0.5 : i / (double)(count - 1);
            double shoulder = i == 0 ? 0.62 : 1;
            double tip = i == count - 1 ? 0.58 : 1;
            double belly = 0.75 + Math.Sin(t * Math.PI) * 0.55;
            weights[i] = shoulder * tip * belly;
        }

        return weights;
    }

    /// <summary>
    /// Each share is jittered on its own. <paramref name="refit"/> is only for the main arm,
    /// so its tip still lands on the circle; side bars keep the jittered lengths.
    /// </summary>
    private static double[] IndependentShares(double[] weights, double total, double variation, SplitMix64 random, bool refit)
    {
        double weightSum = 0;
        foreach (double weight in weights)
            weightSum += weight;

        var lengths = new double[weights.Length];
        double lengthSum = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            double share = total * weights[i] / weightSum;
            double factor = 1 + random.NextSigned() * variation * 0.7;
            lengths[i] = Math.Max(0.008, share * Math.Clamp(factor, 0.4, 1.75));
            lengthSum += lengths[i];
        }

        if (refit && lengthSum > 1e-8)
        {
            double scale = total / lengthSum;
            for (int i = 0; i < lengths.Length; i++)
                lengths[i] *= scale;
        }

        return lengths;
    }

    private static double IndependentWidth(double nominal, double variation, SplitMix64 random)
    {
        double factor = 1 + random.NextSigned() * variation * 0.85;
        return Math.Max(0.004, nominal * Math.Clamp(factor, 0.7, 1.55));
    }

    private static double Narrowest(double nominal, double taper)
    {
        double tapered = Math.Max(nominal * (1.0 - taper * 0.4), nominal * 0.7);
        return tapered * 0.7;
    }

    /// <summary>Longest side branches near the middle of the arm, shorter toward the hub and the tip.</summary>
    private static double MiddleHeavy(double along)
    {
        double dome = 1.0 - Math.Abs(along - 0.48) * 0.9;
        return Math.Clamp(dome, 0.45, 1);
    }

    private static double FitLength(Vec2 start, Vec2 direction, double width, double maxLength)
    {
        if (maxLength <= 0 || start.Length > 1)
            return 0;

        var left = direction.Perpendicular;
        double half = width * 0.5;
        double lo = 0;
        double hi = maxLength;
        for (int i = 0; i < 18; i++)
        {
            double mid = (lo + hi) * 0.5;
            var end = start + direction * mid;
            bool inside = (end + left * half).LengthSquared <= 1 && (end - left * half).LengthSquared <= 1;
            if (inside)
                lo = mid;
            else
                hi = mid;
        }

        return lo;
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

    private sealed class Chain(double[] lengths, double[] widths, Chain? sprout, int sproutNodes)
    {
        public double[] Lengths { get; } = lengths;

        public double[] Widths { get; } = widths;

        public Chain? Sprout { get; } = sprout;

        public int SproutNodes { get; } = sproutNodes;
    }

    /// <summary>Fixed splitmix64 stream so a seed rebuilds the same flake across machines.</summary>
    private sealed class SplitMix64
    {
        private ulong _state;

        public SplitMix64(int seed) => _state = (ulong)(uint)seed;

        public double NextSigned()
        {
            _state += 0x9E3779B97F4A7C15UL;
            ulong z = _state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            double unit = (z >> 11) * (1.0 / (1UL << 53));
            return unit * 2.0 - 1.0;
        }
    }
}
