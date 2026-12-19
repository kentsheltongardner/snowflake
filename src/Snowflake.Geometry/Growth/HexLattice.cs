namespace Snowflake.Geometry.Growth;

/// <summary>
/// A hexagonal lattice of radius <see cref="Radius"/> cells, stored as one twelfth of itself.
/// </summary>
/// <remarks>
/// A snow crystal grown from a single seed in still air keeps the twelve symmetries of the hexagon
/// (six rotations, each with a mirror image), so every field the simulation tracks is the same on
/// all twelve images of a cell. Only one representative per orbit is stored; a neighbor outside
/// the stored wedge is looked up through its representative. That makes the simulation about
/// twelve times faster and keeps the result exactly symmetric.
/// <para>
/// Cells use axial coordinates (q, r) with flat-topped hexagons of circumradius 1, so the cell at
/// (0, n) lies straight up the Y axis. Crystal tips grow along those six neighbor directions, so one
/// arm points up, as in the Construct view.
/// </para>
/// </remarks>
internal sealed class HexLattice
{
    /// <summary>Neighbor offsets, in the order of the hexagon edges they cross (edge k faces 30° + 60°·k).</summary>
    internal static readonly (int Q, int R)[] Directions = [(1, 0), (0, 1), (-1, 1), (-1, 0), (0, -1), (1, -1)];

    /// <summary>Index used for a neighbor beyond the lattice edge: the vapor reservoir.</summary>
    public const int Outside = -1;

    private static readonly double Sqrt3 = Math.Sqrt(3.0);
    private static readonly Dictionary<int, HexLattice> Cache = [];

    private HexLattice(int radius)
    {
        Radius = radius;
        var index = new Dictionary<(int Q, int R), int>();
        var cells = new List<(int Q, int R)>();
        for (int q = -radius; q <= radius; q++)
        {
            for (int r = Math.Max(-radius, -q - radius); r <= Math.Min(radius, -q + radius); r++)
            {
                var cell = (q, r);
                if (Canonical(cell) != cell)
                    continue;
                index[cell] = cells.Count;
                cells.Add(cell);
            }
        }

        Count = cells.Count;
        CenterIndex = index[(0, 0)];
        Cells = [.. cells];
        Neighbors = new int[Count * 6];
        Images = new (int Q, int R)[Count][];
        Distance = new double[Count];
        for (int i = 0; i < Count; i++)
        {
            var (q, r) = Cells[i];
            for (int k = 0; k < 6; k++)
            {
                var neighbor = (q + Directions[k].Q, r + Directions[k].R);
                Neighbors[i * 6 + k] = HexDistance(neighbor) > radius ? Outside : index[Canonical(neighbor)];
            }

            Images[i] = [.. SymmetryImages(Cells[i]).Distinct()];
            Distance[i] = Center(Cells[i]).Length;
        }
    }

    /// <summary>Lattice radius in cells, counted along a neighbor direction.</summary>
    public int Radius { get; }

    /// <summary>Number of stored cells: one per symmetry orbit.</summary>
    public int Count { get; }

    /// <summary>Index of the center cell, which is its own orbit.</summary>
    public int CenterIndex { get; }

    /// <summary>The stored representative of each orbit.</summary>
    public (int Q, int R)[] Cells { get; }

    /// <summary>Six neighbor indices per cell, or <see cref="Outside"/>.</summary>
    public int[] Neighbors { get; }

    /// <summary>All distinct cells of the full lattice that share a stored cell's orbit.</summary>
    public (int Q, int R)[][] Images { get; }

    /// <summary>Distance from the lattice center to the cell center, in cell circumradii.</summary>
    public double[] Distance { get; }

    /// <summary>Distance from the center to the farthest cell center: a corner of the lattice hexagon.</summary>
    public double MaxDistance => Radius * Sqrt3;

    /// <summary>Lattices are immutable and costly to build, so each radius is built once.</summary>
    public static HexLattice Get(int radius)
    {
        if (radius < 4)
            throw new ArgumentOutOfRangeException(nameof(radius), "A lattice needs a radius of at least 4 cells.");
        lock (Cache)
        {
            if (!Cache.TryGetValue(radius, out var lattice))
            {
                lattice = new HexLattice(radius);
                Cache[radius] = lattice;
            }

            return lattice;
        }
    }

    /// <summary>Center of a cell in the plane, with flat-topped cells of circumradius 1.</summary>
    public static Vec2 Center((int Q, int R) cell) => new(1.5 * cell.Q, Sqrt3 * (cell.R + cell.Q * 0.5));

    public static int HexDistance((int Q, int R) cell)
        => (Math.Abs(cell.Q) + Math.Abs(cell.R) + Math.Abs(cell.Q + cell.R)) / 2;

    /// <summary>The twelve images of a cell under the hexagon's rotations and reflections.</summary>
    public static IEnumerable<(int Q, int R)> SymmetryImages((int Q, int R) cell)
    {
        // Cube coordinates x = q, z = r, y = -q - r. A 60° turn maps (x, y, z) to (-z, -x, -y);
        // swapping y and z is a reflection.
        int x = cell.Q, z = cell.R, y = -x - z;
        for (int turn = 0; turn < 6; turn++)
        {
            yield return (x, z);
            yield return (x, y);
            (x, y, z) = (-z, -x, -y);
        }
    }

    /// <summary>The orbit representative: the image with the smallest (q, r).</summary>
    public static (int Q, int R) Canonical((int Q, int R) cell)
    {
        var best = cell;
        foreach (var image in SymmetryImages(cell))
        {
            if (image.Q < best.Q || (image.Q == best.Q && image.R < best.R))
                best = image;
        }

        return best;
    }
}
