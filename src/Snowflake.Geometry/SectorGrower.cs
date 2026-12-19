namespace Snowflake.Geometry;

/// <summary>
/// Places bars in one twelfth of the snowflake: the 30° wedge between the arm on +Y and the
/// seam line at 120°, where this wedge meets the mirror image grown by the neighboring arm.
/// Every bar is checked against everything already placed, and against the mirror images of
/// those bars across the arm and across the seam, so the full flake never has crossings or near-misses.
/// </summary>
/// <remarks>
/// A bar that would come too close to something stops short, leaving at least the clearance gap.
/// A bar heading for the seam either stops short of it or, if it would have overshot it anyway,
/// grows exactly to the seam so it meets its own mirror image in a clean chevron, the way
/// branches of neighboring arms fuse in real stellar crystals. Either way there is no sliver gap.
/// </remarks>
internal sealed class SectorGrower
{
    /// <summary>Direction along the seam line, 30° past the arm.</summary>
    private static readonly Vec2 SeamDirection = Vec2.FromAngle(Math.PI * 2.0 / 3.0);

    /// <summary>Unit normal of the seam line pointing back toward the arm. Points in this wedge are positive.</summary>
    private static readonly Vec2 SeamNormal = new(SeamDirection.Y, -SeamDirection.X);

    private readonly List<Obstacle> _obstacles = [];
    private readonly double _minWidth;
    private readonly double _minGap;
    private readonly double _gapRatio;
    private int _nextId;

    /// <param name="minWidth">Narrowest bar allowed, in units of the radius.</param>
    /// <param name="minGap">Narrowest gap allowed between separate bars, in units of the radius.</param>
    /// <param name="gapRatio">Gap between two bars as a fraction of the wider one, when that is larger than <paramref name="minGap"/>.</param>
    public SectorGrower(double minWidth, double minGap, double gapRatio)
    {
        _minWidth = minWidth;
        _minGap = minGap;
        _gapRatio = gapRatio;
    }

    /// <summary>Bars on the arm's axis. They are their own mirror image.</summary>
    public List<Bar> AxisBars { get; } = [];

    /// <summary>Bars in the wedge, off the axis. Mirror them across the arm for the other half of the arm.</summary>
    public List<Bar> SideBars { get; } = [];

    /// <summary>Plates centered on the axis: the hub and the center plate.</summary>
    public List<Polygon> Plates { get; } = [];

    public double NarrowestBar { get; private set; } = double.PositiveInfinity;

    public double ClampWidth(double width) => Math.Max(width, _minWidth);

    /// <summary>Adds a bar on the arm's axis without checks. Returns its id.</summary>
    public int AddAxisBar(Bar bar)
    {
        int id = _nextId++;
        AxisBars.Add(bar);
        Track(bar.Width);
        AddObstacle(id, bar.Spine, bar.Width * 0.5, bar.Width, isPlate: false, onAxis: true);
        return id;
    }

    /// <summary>
    /// Adds a regular hexagon centered on the axis. Bars starting inside it may pass through it.
    /// <paramref name="barWidth"/> is the width of the bar it decorates, which sets its clearance gap.
    /// </summary>
    public void AddAxisPlate(Vec2 center, double radius, double rotation, double barWidth, int id = -1)
    {
        Plates.Add(Polygon.Regular(center, radius, 6, rotation));
        AddObstacle(id < 0 ? _nextId++ : id, (center, center), radius, barWidth, isPlate: true, onAxis: true);
    }

    /// <summary>
    /// Grows a side bar from <paramref name="start"/> toward <paramref name="direction"/> for at most
    /// <paramref name="length"/>. Returns the bar actually placed, or null when there is no room
    /// for at least <paramref name="minLength"/>.
    /// </summary>
    /// <param name="ignore">Ids of the bars this one grows from; they share its joint.</param>
    /// <param name="mayJoinSeam">
    /// Whether the bar may grow exactly to the seam and fuse with its mirror. Otherwise a bar that
    /// reaches for the seam stops well short, so the pair reads as two tips rather than a near-miss.
    /// </param>
    public (Bar Bar, int Id, bool Truncated)? Grow(
        Vec2 start, Vec2 direction, double length, double width, double minLength, IReadOnlyCollection<int> ignore, bool mayJoinSeam)
    {
        width = ClampWidth(width);
        double ownGap = GapFor(width, width) * (mayJoinSeam ? 1 : 2);
        double seamApproach = -direction.Dot(SeamNormal);
        double toSeam = double.PositiveInfinity;
        double clearOfSeam = double.PositiveInfinity;
        if (seamApproach > 1e-9)
        {
            double startDepth = start.Dot(SeamNormal);
            toSeam = mayJoinSeam ? startDepth / seamApproach : double.PositiveInfinity;
            // The bar and its mirror stay ownGap apart while its far corner is (width + gap) / 2 from the seam.
            clearOfSeam = (startDepth - (width + ownGap) * 0.5) / seamApproach - width * Bar.CornerReach;
        }

        double reachLimit = double.IsPositiveInfinity(toSeam) ? length : Math.Max(length, toSeam);
        double room = FreeLength(start, direction, width, reachLimit, ignore);

        double placed;
        bool joinsSeam = false;
        double wanted = Math.Min(length, room);
        if (wanted <= clearOfSeam)
        {
            placed = wanted;
        }
        else if (room >= toSeam && length >= (Math.Max(clearOfSeam, 0) + toSeam) * 0.5)
        {
            placed = toSeam;
            joinsSeam = true;
        }
        else
        {
            placed = clearOfSeam;
        }

        if (placed < minLength || placed < width)
            return null;

        var bar = new Bar(start, start + direction * placed, width);
        int id = _nextId++;
        SideBars.Add(bar);
        Track(width);
        AddObstacle(id, bar.Spine, width * 0.5, width, isPlate: false);
        return (bar, id, placed < length - 1e-9 && !joinsSeam);
    }

    private double GapFor(double widthA, double widthB) => Math.Max(_minGap, _gapRatio * Math.Max(widthA, widthB));

    /// <summary>Longest length up to <paramref name="limit"/> that keeps clear of every obstacle and inside the unit circle.</summary>
    private double FreeLength(Vec2 start, Vec2 direction, double width, double limit, IReadOnlyCollection<int> ignore)
    {
        var relevant = new List<Obstacle>(_obstacles.Count);
        foreach (var obstacle in _obstacles)
        {
            // Only the parent itself shares the joint; its mirror images elsewhere still count.
            if (ignore.Contains(obstacle.Id) && (obstacle.IsOriginal || obstacle.OnAxis))
                continue;
            // A bar may start inside a plate (a branch leaving the hub); the plate is then part of its joint.
            if (obstacle.IsPlate && Bar.PointSegmentDistance(start, obstacle.A, obstacle.B) < obstacle.Radius)
                continue;
            relevant.Add(obstacle);
        }

        if (!Fits(start, direction, width, 0, relevant))
            return 0;
        if (Fits(start, direction, width, limit, relevant))
            return limit;

        double lo = 0;
        double hi = limit;
        for (int i = 0; i < 30; i++)
        {
            double mid = (lo + hi) * 0.5;
            if (Fits(start, direction, width, mid, relevant))
                lo = mid;
            else
                hi = mid;
        }

        return lo;
    }

    private bool Fits(Vec2 start, Vec2 direction, double width, double length, List<Obstacle> obstacles)
    {
        var end = start + direction * length;
        var left = direction.Perpendicular;
        double half = width * 0.5;
        var corner = end + direction * (width * Bar.CornerReach);
        if ((end + direction * (width * Bar.CapReach)).LengthSquared > 1
            || (corner + left * half).LengthSquared > 1
            || (corner - left * half).LengthSquared > 1)
        {
            return false;
        }

        var spineStart = start - direction * (width * Bar.CornerReach);
        foreach (var obstacle in obstacles)
        {
            double needed = half + obstacle.Radius + GapFor(width, obstacle.Width);
            if (Bar.SegmentDistance(spineStart, corner, obstacle.A, obstacle.B) < needed)
                return false;
        }

        return true;
    }

    private void AddObstacle(int id, (Vec2 A, Vec2 B) spine, double radius, double width, bool isPlate, bool onAxis = false)
    {
        _obstacles.Add(new Obstacle(id, spine.A, spine.B, radius, width, isPlate, IsOriginal: true, onAxis));
        // The neighbors of this wedge are its mirror images across the arm and across the seam.
        // Pieces on the axis are their own mirror image across the arm.
        if (!onAxis)
            _obstacles.Add(new Obstacle(id, MirrorAcrossArm(spine.A), MirrorAcrossArm(spine.B), radius, width, isPlate, IsOriginal: false, onAxis));
        _obstacles.Add(new Obstacle(id, MirrorAcrossSeam(spine.A), MirrorAcrossSeam(spine.B), radius, width, isPlate, IsOriginal: false, onAxis));
    }

    private void Track(double width) => NarrowestBar = Math.Min(NarrowestBar, width);

    public static Vec2 MirrorAcrossArm(Vec2 point) => new(-point.X, point.Y);

    private static Vec2 MirrorAcrossSeam(Vec2 point) => SeamDirection * (2 * point.Dot(SeamDirection)) - point;

    private readonly record struct Obstacle(
        int Id, Vec2 A, Vec2 B, double Radius, double Width, bool IsPlate, bool IsOriginal, bool OnAxis);
}
