namespace Snowflake.Geometry.Growth;

/// <summary>
/// Grows a snow crystal on a hexagonal lattice with the Gravner–Griffeath model.
/// </summary>
/// <remarks>
/// Each cell holds three masses: diffusive vapor d, a quasi-liquid boundary layer b, and ice c.
/// Every step runs five phases, all from the state the step began with:
/// <list type="number">
/// <item>Diffusion. Vapor in each free cell becomes the average of itself and its six neighbors.
/// A frozen neighbor reflects vapor back, and the lattice edge is a reservoir at the current humidity.</item>
/// <item>Freezing. At the boundary (free cells touching the crystal), arriving vapor condenses:
/// a fraction κ straight to ice, the rest into the boundary layer.</item>
/// <item>Attachment. A boundary cell joins the crystal once its boundary layer is thick enough.
/// Tips and edges (one or two frozen neighbors) need β, notches (three) need 1, or only α when the
/// nearby air is drier than θ, and cells with four or more frozen neighbors always join.</item>
/// <item>Melting. A fraction μ of the boundary layer and γ of the unattached ice evaporate back to vapor.</item>
/// <item>Noise. With σ above zero, each free cell's vapor is nudged up or down by that fraction.</item>
/// </list>
/// Because the tip threshold β differs from the notch threshold, growth is anisotropic: high β
/// favors flat facets and plates, low β lets the six corners outrun the faces and branch.
/// </remarks>
public sealed class CrystalSimulation
{
    /// <summary>Growth stops once a tip reaches this fraction of the lattice radius, before it feels the edge.</summary>
    public const double FinishFraction = 0.9;

    private readonly GrowthConditions _conditions;
    private readonly HexLattice _lattice;
    private readonly int[] _neighbors;
    private readonly double _finishDistance;
    private readonly Random? _noise;

    private readonly bool[] _frozen;
    private readonly byte[] _frozenNeighbors;
    private double[] _vapor;
    private double[] _vaporNext;
    private readonly double[] _boundary;
    private readonly double[] _ice;
    private readonly List<int> _joining = [];

    private double _humidity;

    public CrystalSimulation(GrowthConditions conditions)
    {
        ArgumentNullException.ThrowIfNull(conditions);
        _conditions = conditions;
        _lattice = HexLattice.Get(conditions.Resolution);
        _neighbors = _lattice.Neighbors;
        _finishDistance = _lattice.MaxDistance * FinishFraction;
        _noise = conditions.Noise > 0 ? new Random(conditions.Seed) : null;

        int count = _lattice.Count;
        _frozen = new bool[count];
        _frozenNeighbors = new byte[count];
        _vapor = new double[count];
        _vaporNext = new double[count];
        _boundary = new double[count];
        _ice = new double[count];

        _humidity = conditions.HumidityAt(0);
        Array.Fill(_vapor, _humidity);

        // The seed: a single frozen cell at the center, which is its own orbit.
        int seed = _lattice.CenterIndex;
        Freeze(seed);
        _ice[seed] = 1;
        foreach (int neighbor in NeighborsOf(seed))
            CountFrozenNeighbors(neighbor);
    }

    public int Steps { get; private set; }

    /// <summary>Distance from the center to the farthest frozen cell, in cell circumradii.</summary>
    public double Reach { get; private set; }

    /// <summary>How far growth has come, from 0 at the seed to 1 at full size.</summary>
    public double Progress => Math.Clamp(Reach / _finishDistance, 0, 1);

    public bool IsFinished => Reach >= _finishDistance || Steps >= _conditions.MaxSteps;

    /// <summary>Runs a whole growth, calling <paramref name="onFrame"/> with a snapshot every <paramref name="frameSteps"/> steps.</summary>
    public static GrownCrystal Grow(
        GrowthConditions conditions,
        CancellationToken cancellation = default,
        Action<GrownCrystal>? onFrame = null,
        int frameSteps = 400)
    {
        var simulation = new CrystalSimulation(conditions);
        while (!simulation.IsFinished)
        {
            cancellation.ThrowIfCancellationRequested();
            simulation.Step();
            if (onFrame != null && simulation.Steps % frameSteps == 0)
                onFrame(simulation.Snapshot());
        }

        return simulation.Snapshot();
    }

    public GrownCrystal Snapshot()
        => new(_lattice, (bool[])_frozen.Clone(), (double[])_ice.Clone(), Steps, Progress, IsFinished);

    public void Step()
    {
        UpdateHumidity();
        Diffuse();
        FreezeVapor();
        Attach();
        Melt();
        if (_noise != null)
            AddNoise();
        Steps++;
    }

    /// <summary>
    /// Follows the humidity schedule. The whole vapor field is scaled, not just the reservoir:
    /// the flake has drifted into different air, and the depleted zone around it keeps its shape.
    /// </summary>
    private void UpdateHumidity()
    {
        double target = _conditions.HumidityAt(Progress);
        if (target == _humidity)
            return;
        if (_humidity > 1e-12)
        {
            double scale = target / _humidity;
            for (int i = 0; i < _vapor.Length; i++)
                _vapor[i] *= scale;
        }

        _humidity = target;
    }

    private void Diffuse()
    {
        var vapor = _vapor;
        var next = _vaporNext;
        for (int i = 0; i < vapor.Length; i++)
        {
            if (_frozen[i])
            {
                next[i] = 0;
                continue;
            }

            double own = vapor[i];
            double sum = own;
            int row = i * 6;
            for (int k = 0; k < 6; k++)
            {
                int j = _neighbors[row + k];
                sum += j < 0 ? _humidity : _frozen[j] ? own : vapor[j];
            }

            next[i] = sum / 7.0;
        }

        _vaporNext = vapor;
        _vapor = next;
    }

    private void FreezeVapor()
    {
        double kappa = _conditions.Freezing;
        for (int i = 0; i < _vapor.Length; i++)
        {
            if (_frozen[i] || _frozenNeighbors[i] == 0)
                continue;
            double vapor = _vapor[i];
            _boundary[i] += (1 - kappa) * vapor;
            _ice[i] += kappa * vapor;
            _vapor[i] = 0;
        }
    }

    private void Attach()
    {
        double beta = _conditions.FacetingAt(Progress);
        double alpha = _conditions.NotchFill;
        double theta = _conditions.NotchDryness;
        _joining.Clear();
        for (int i = 0; i < _vapor.Length; i++)
        {
            int frozenNeighbors = _frozenNeighbors[i];
            if (_frozen[i] || frozenNeighbors == 0)
                continue;

            double boundary = _boundary[i];
            bool joins = frozenNeighbors switch
            {
                1 or 2 => boundary >= beta,
                3 => boundary >= 1 || (boundary >= alpha && NearbyVapor(i) < theta),
                _ => true,
            };
            if (joins)
                _joining.Add(i);
        }

        foreach (int i in _joining)
        {
            Freeze(i);
            _ice[i] += _boundary[i];
            _boundary[i] = 0;
            _vapor[i] = 0;
            Reach = Math.Max(Reach, _lattice.Distance[i]);
        }

        // Recount after all joins, from each cell's own neighbor list, which already
        // names every symmetric copy of the cells that just froze.
        foreach (int i in _joining)
        {
            foreach (int neighbor in NeighborsOf(i))
                CountFrozenNeighbors(neighbor);
        }
    }

    private void Melt()
    {
        double mu = _conditions.SurfaceMelting;
        double gamma = _conditions.IceMelting;
        for (int i = 0; i < _vapor.Length; i++)
        {
            if (_frozen[i] || _frozenNeighbors[i] == 0)
                continue;
            double fromBoundary = mu * _boundary[i];
            double fromIce = gamma * _ice[i];
            _boundary[i] -= fromBoundary;
            _ice[i] -= fromIce;
            _vapor[i] += fromBoundary + fromIce;
        }
    }

    private void AddNoise()
    {
        double sigma = _conditions.Noise;
        for (int i = 0; i < _vapor.Length; i++)
        {
            if (!_frozen[i])
                _vapor[i] *= _noise!.Next(2) == 0 ? 1 - sigma : 1 + sigma;
        }
    }

    private double NearbyVapor(int i)
    {
        double sum = _vapor[i];
        int row = i * 6;
        for (int k = 0; k < 6; k++)
        {
            int j = _neighbors[row + k];
            sum += j < 0 ? _humidity : _vapor[j];
        }

        return sum;
    }

    private void Freeze(int i) => _frozen[i] = true;

    private void CountFrozenNeighbors(int i)
    {
        int count = 0;
        int row = i * 6;
        for (int k = 0; k < 6; k++)
        {
            int j = _neighbors[row + k];
            if (j >= 0 && _frozen[j])
                count++;
        }

        _frozenNeighbors[i] = (byte)count;
    }

    private IEnumerable<int> NeighborsOf(int i)
    {
        int row = i * 6;
        for (int k = 0; k < 6; k++)
        {
            int j = _neighbors[row + k];
            if (j >= 0)
                yield return j;
        }
    }
}
