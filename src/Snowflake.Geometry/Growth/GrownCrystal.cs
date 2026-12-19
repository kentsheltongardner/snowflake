using Clipper2Lib;

namespace Snowflake.Geometry.Growth;

/// <summary>A frozen moment of a growth run: which cells are ice, and how much ice each holds.</summary>
public sealed class GrownCrystal
{
    private readonly HexLattice _lattice;
    private readonly bool[] _frozen;
    private readonly double[] _ice;

    internal GrownCrystal(HexLattice lattice, bool[] frozen, double[] ice, int steps, double progress, bool isFinished)
    {
        _lattice = lattice;
        _frozen = frozen;
        _ice = ice;
        Steps = steps;
        Progress = progress;
        IsFinished = isFinished;
    }

    public int Steps { get; }

    /// <summary>From 0 at the seed to 1 at full size.</summary>
    public double Progress { get; }

    /// <summary>True when growth ran to full size or to its step limit.</summary>
    public bool IsFinished { get; }

    /// <summary>Lattice radius in cells.</summary>
    public int Resolution => _lattice.Radius;

    /// <summary>Number of frozen cells in the whole crystal, all twelve symmetric copies counted.</summary>
    public int FrozenCellCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _frozen.Length; i++)
            {
                if (_frozen[i])
                    count += _lattice.Images[i].Length;
            }

            return count;
        }
    }

    /// <summary>Ice mass of each frozen cell in the full lattice, for shading or relief.</summary>
    public IEnumerable<(Vec2 Center, double Ice)> FrozenCells()
    {
        for (int i = 0; i < _frozen.Length; i++)
        {
            if (!_frozen[i])
                continue;
            foreach (var cell in _lattice.Images[i])
                yield return (HexLattice.Center(cell), _ice[i]);
        }
    }

    /// <summary>
    /// The exact outline of the frozen cells, in cell circumradii. Every edge between a frozen and a
    /// free cell is emitted once, counterclockwise around ice, and the edges are chained into loops,
    /// so outer boundaries run counterclockwise and holes clockwise, as <see cref="Outline"/> expects.
    /// </summary>
    internal Paths64 TraceCells(double scale)
    {
        var frozen = new HashSet<(int Q, int R)>();
        for (int i = 0; i < _frozen.Length; i++)
        {
            if (_frozen[i])
                frozen.UnionWith(_lattice.Images[i]);
        }

        // Corners on a doubled integer grid: x2 = 2X, y2 = 2Y/√3. Corner k sits at angle 60°·k.
        ReadOnlySpan<int> cornerX = [2, 1, -1, -2, -1, 1];
        ReadOnlySpan<int> cornerY = [0, 1, 1, 0, -1, -1];
        var next = new Dictionary<(int X, int Y), (int X, int Y)>();
        foreach (var (q, r) in frozen)
        {
            int cx = 3 * q;
            int cy = 2 * r + q;
            for (int k = 0; k < 6; k++)
            {
                var (dq, dr) = HexLattice.Directions[k];
                if (frozen.Contains((q + dq, r + dr)))
                    continue;
                // Each lattice vertex touches three cells, so it starts at most one boundary edge.
                int k1 = (k + 1) % 6;
                next[(cx + cornerX[k], cy + cornerY[k])] = (cx + cornerX[k1], cy + cornerY[k1]);
            }
        }

        double unitX = 0.5 * scale * Outline.GridScale;
        double unitY = Math.Sqrt(3.0) * 0.5 * scale * Outline.GridScale;
        var paths = new Paths64();
        while (next.Count > 0)
        {
            var start = next.Keys.First();
            var path = new Path64();
            var corner = start;
            do
            {
                path.Add(new Point64(Math.Round(corner.X * unitX), Math.Round(corner.Y * unitY)));
                var following = next[corner];
                next.Remove(corner);
                corner = following;
            }
            while (corner != start);
            paths.Add(path);
        }

        return paths;
    }
}
