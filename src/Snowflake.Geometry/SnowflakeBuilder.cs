namespace Snowflake.Geometry;

/// <summary>
/// Builds a snowflake as filled polygons inside the unit circle, with an arm tip on the circle.
/// </summary>
/// <remarks>
/// <para>
/// The design follows how stellar dendrite snow crystals grow. Six arms leave a hexagonal hub.
/// Side branches leave each arm at 60°, so they run parallel to the neighboring arm, and they are
/// longest near the middle of the arm. Twigs leave the branches at 60° in turn.
/// </para>
/// <para>
/// Only one twelfth is grown: the wedge between an arm and the seam halfway to the next arm
/// (see <see cref="SectorGrower"/>). Every piece keeps a clear gap from everything else, or meets its
/// mirror image exactly at the seam. That wedge is then mirrored across the arm and copied around
/// the center, so the flake has exact six-fold, mirror-symmetric structure and no crossing lines.
/// </para>
/// <para>
/// Widths and gaps never drop below the settings' smallest printable feature at the export size.
/// </para>
/// </remarks>
public static class SnowflakeBuilder
{
    private const int Fold = 6;
    private const double BranchTurn = Math.PI / 3.0;
    private const double ArmAngle = Math.PI / 2.0;
    private const double ChildWidthFactor = 0.8;

    /// <summary>Gap between neighboring bars as a fraction of the wider bar's width.</summary>
    private const double GapRatio = 0.7;

    public static List<Polygon> Build(SnowflakeSettings settings) => Lay(settings).Polygons;

    /// <summary>Width of the narrowest bar in millimeters at the export diameter.</summary>
    public static double ApproximateThinnestFeatureMm(SnowflakeSettings settings)
        => Lay(settings).NarrowestBar * (settings.Diameter * 0.5);

    private static (List<Polygon> Polygons, double NarrowestBar) Lay(SnowflakeSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        double radiusMm = settings.Diameter * 0.5;
        double minFeature = settings.MinFeature / radiusMm;
        var grower = new SectorGrower(minWidth: minFeature, minGap: minFeature, gapRatio: GapRatio);
        var random = new SplitMix64(settings.Seed);
        // Which branches fuse at the seam comes from its own stream, so Lace does not reshuffle lengths
        // and widths. With no variation it ignores the seed, like everything else.
        var lace = new SplitMix64(settings.Variation > 0 ? settings.Seed ^ 0x5A17 : 0x5A17);

        AddHub(grower, settings);
        var arm = AddArm(grower, settings, random);
        GrowBranches(grower, settings, random, lace, arm);
        return (Assemble(grower), grower.NarrowestBar);
    }

    private static void AddHub(SectorGrower grower, SnowflakeSettings settings)
    {
        var center = new Vec2(0, 0);
        grower.AddAxisPlate(center, settings.HubSize, ArmAngle, settings.ArmWidth);
        if (settings.CenterPlate > 0.02)
        {
            // Turned 30° from the hub so one of its points lies on each arm.
            double radius = settings.HubSize * (0.85 + 0.9 * settings.CenterPlate);
            grower.AddAxisPlate(center, radius, Math.PI / 6.0, settings.ArmWidth);
        }
    }

    /// <summary>The arm along +Y, in segments of their own length and width. Returns each joint and the ids that meet there.</summary>
    private static List<(Vec2 Point, double Along, int[] Ids)> AddArm(SectorGrower grower, SnowflakeSettings settings, SplitMix64 random)
    {
        var axis = Vec2.FromAngle(ArmAngle);
        int rows = settings.BranchRowCount;
        int segmentCount = Math.Max(3, rows + 1);

        var widths = new double[segmentCount];
        for (int i = 0; i < segmentCount; i++)
        {
            double t = (i + 0.5) / segmentCount;
            double nominal = Math.Max(settings.ArmWidth * (1.0 - settings.ArmTaper * 0.4 * t), settings.ArmWidth * 0.7);
            // The arm is the flake's backbone; it tapers smoothly and only wavers a little.
            widths[i] = grower.ClampWidth(JitteredWidth(nominal, settings.Variation * 0.4, random));
            if (i > 0)
                widths[i] = Math.Min(widths[i], widths[i - 1]); // tips are never wider than what feeds them
        }

        // The pointed tip of the last segment lands exactly on the unit circle.
        double inner = settings.HubSize * 0.42;
        double span = 1.0 - Bar.CapReach * widths[^1] - inner;
        double[] lengths = JitteredShares(ArmWeights(segmentCount), span, settings.Variation, random, refit: true);

        var ids = new int[segmentCount];
        var cursor = axis * inner;
        var ends = new Vec2[segmentCount];
        for (int i = 0; i < segmentCount; i++)
        {
            var end = cursor + axis * lengths[i];
            ids[i] = grower.AddAxisBar(new Bar(cursor, end, widths[i]));
            ends[i] = end;
            cursor = end;
        }

        var joints = new List<(Vec2, double, int[])>();
        double covered = 0;
        for (int i = 0; i < rows && i + 1 < segmentCount; i++)
        {
            covered += lengths[i];
            joints.Add((ends[i], covered / span, [ids[i], ids[i + 1]]));
        }

        return joints;
    }

    /// <summary>
    /// Grows a branch from every arm joint, then twigs from the branches, then twigs of twigs.
    /// Bigger pieces claim their room first, so small ones fit around them.
    /// </summary>
    private static void GrowBranches(
        SectorGrower grower,
        SnowflakeSettings settings,
        SplitMix64 random,
        SplitMix64 lace,
        List<(Vec2 Point, double Along, int[] Ids)> joints)
    {
        var pending = new List<Sprout>();
        foreach (var (point, along, ids) in joints)
        {
            var chain = BuildChain(settings, random, lace, depth: 0, along, parentLength: 0, parentNominalWidth: settings.BranchWidth);
            pending.Add(new Sprout(chain, point, ArmAngle + BranchTurn, [.. ids]));
        }

        while (pending.Count > 0)
        {
            var next = new List<Sprout>();
            foreach (var sprout in pending)
                GrowChain(grower, sprout, next);
            pending = next;
        }
    }

    /// <summary>Places one chain of bars end to end, and queues the twigs that leave its joints.</summary>
    private static void GrowChain(SectorGrower grower, Sprout sprout, List<Sprout> twigs)
    {
        var chain = sprout.Chain;
        var direction = Vec2.FromAngle(sprout.Angle);
        var cursor = sprout.Origin;
        IReadOnlyCollection<int> ignore = sprout.Ignore;
        List<int>? openJoint = null;
        for (int i = 0; i < chain.Lengths.Length; i++)
        {
            double width = chain.Widths[i];
            double minLength = i == 0 ? width * 1.5 : width;
            var placed = grower.Grow(cursor, direction, chain.Lengths[i], width, minLength, ignore, chain.JoinsSeam);
            if (placed is not var (bar, id, truncated))
                return;

            // Everything that leaves a joint shares it: the continuing segment and the sibling twig.
            openJoint?.Add(id);
            if (i == 0)
                sprout.Ignore.Add(id);
            cursor = bar.End;
            if (truncated)
                return;

            ignore = [id];
            if (chain.Sprout != null && i < chain.SproutNodes)
            {
                openJoint = [id];
                twigs.Add(new Sprout(chain.Sprout, cursor, sprout.Angle + BranchTurn, openJoint));
                twigs.Add(new Sprout(chain.Sprout, cursor, sprout.Angle - BranchTurn, openJoint));
            }
            else
            {
                openJoint = null;
            }
        }
    }

    private static List<Polygon> Assemble(SectorGrower grower)
    {
        var wedge = new List<Polygon>(grower.Plates);
        foreach (var bar in grower.AxisBars)
            wedge.Add(bar.ToPolygon());
        foreach (var bar in grower.SideBars)
        {
            wedge.Add(bar.ToPolygon());
            var mirrored = new Bar(SectorGrower.MirrorAcrossArm(bar.Start), SectorGrower.MirrorAcrossArm(bar.End), bar.Width);
            wedge.Add(mirrored.ToPolygon());
        }

        var polygons = new List<Polygon>(wedge.Count * Fold);
        double step = Math.PI * 2.0 / Fold;
        for (int sector = 0; sector < Fold; sector++)
        {
            foreach (var polygon in wedge)
                polygons.Add(sector == 0 ? polygon : polygon.Rotated(sector * step));
        }

        polygons.RemoveAll(polygon => polygon.Points.Length < 3 || Math.Abs(polygon.SignedArea()) < 1e-12);
        return polygons;
    }

    private static Chain BuildChain(
        SnowflakeSettings settings,
        SplitMix64 random,
        SplitMix64 lace,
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

        double[] lengths = JitteredShares(weights, total, settings.Variation, random, refit: false);
        double nominalWidth = depth == 0 ? settings.BranchWidth : parentNominalWidth * ChildWidthFactor;
        var widths = new double[count];
        for (int i = 0; i < count; i++)
        {
            double t = (i + 0.5) / count;
            double tapered = Math.Max(nominalWidth * (1.0 - settings.BranchTaper * 0.4 * t), nominalWidth * 0.7);
            widths[i] = JitteredWidth(tapered, settings.Variation * 0.6, random);
            if (i > 0)
                widths[i] = Math.Min(widths[i], widths[i - 1]);
        }

        // Lace is the chance that a branch reaching the seam fuses with its mirror instead of stopping short.
        bool joinsSeam = (lace.NextSigned() + 1) * 0.5 < settings.Lace;

        Chain? sprout = null;
        if (nodes > 0)
        {
            double sproutParentLength = 0;
            foreach (double length in lengths)
                sproutParentLength += length;
            sprout = BuildChain(settings, random, lace, depth + 1, 0.55, sproutParentLength, nominalWidth);
        }

        return new Chain(lengths, widths, sprout, nodes, joinsSeam);
    }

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
    /// Splits <paramref name="total"/> by <paramref name="weights"/>, jittering each share on its own.
    /// <paramref name="refit"/> rescales the result back to the total, so the arm tip stays on the circle.
    /// </summary>
    private static double[] JitteredShares(double[] weights, double total, double variation, SplitMix64 random, bool refit)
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

    private static double JitteredWidth(double nominal, double variation, SplitMix64 random)
    {
        double factor = 1 + random.NextSigned() * variation * 0.85;
        return Math.Max(0.004, nominal * Math.Clamp(factor, 0.7, 1.55));
    }

    /// <summary>Longest side branches near the middle of the arm, shorter toward the hub and the tip.</summary>
    private static double MiddleHeavy(double along)
    {
        double dome = 1.0 - Math.Abs(along - 0.48) * 0.9;
        return Math.Clamp(dome, 0.45, 1);
    }

    /// <summary>A twig, branch, or twig of a twig waiting to be grown from a joint.</summary>
    private sealed record Sprout(Chain Chain, Vec2 Origin, double Angle, List<int> Ignore);

    private sealed class Chain(double[] lengths, double[] widths, Chain? sprout, int sproutNodes, bool joinsSeam)
    {
        public double[] Lengths { get; } = lengths;

        public double[] Widths { get; } = widths;

        public Chain? Sprout { get; } = sprout;

        public int SproutNodes { get; } = sproutNodes;

        /// <summary>Whether this chain may grow to the seam and fuse with its mirror image.</summary>
        public bool JoinsSeam { get; } = joinsSeam;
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
