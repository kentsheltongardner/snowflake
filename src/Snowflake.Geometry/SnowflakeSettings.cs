using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Snowflake.Geometry;

/// <summary>
/// Every control on the design surface. Shape values are fractions of the radius.
/// Diameter and thickness are millimeters.
/// </summary>
public sealed class SnowflakeSettings : INotifyPropertyChanged
{
    private double _diameter = ParameterRanges.DefaultDiameter;
    private double _thickness = ParameterRanges.DefaultThickness;
    private double _symmetry = ParameterRanges.DefaultSymmetry;
    private double _hubSize = ParameterRanges.DefaultHub;
    private double _armWidth = ParameterRanges.DefaultArmWidth;
    private double _armTaper = ParameterRanges.DefaultArmTaper;
    private double _levels = ParameterRanges.DefaultLevels;
    private double _branchRows = ParameterRanges.DefaultBranchRows;
    private double _branchLength = ParameterRanges.DefaultBranchLength;
    private double _branchAngle = ParameterRanges.DefaultBranchAngle;
    private double _branchWidth = ParameterRanges.DefaultBranchWidth;
    private double _branchTaper = ParameterRanges.DefaultBranchTaper;
    private double _childScale = ParameterRanges.DefaultChildScale;
    private double _crystals = ParameterRanges.DefaultCrystals;
    private double _variation = ParameterRanges.DefaultVariation;
    private int _seed = ParameterRanges.DefaultSeed;
    private int _batch;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Fires once after a single edit, or once at the end of a batch such as Randomize.</summary>
    public event EventHandler? Changed;

    public static SnowflakeSettings CreateDefault() => new();

    public double Diameter
    {
        get => _diameter;
        set => Set(ref _diameter, value, ParameterRanges.MinDiameter, ParameterRanges.MaxDiameter);
    }

    public double Thickness
    {
        get => _thickness;
        set => Set(ref _thickness, value, ParameterRanges.MinThickness, ParameterRanges.MaxThickness);
    }

    public double Symmetry
    {
        get => _symmetry;
        set => Set(ref _symmetry, value, ParameterRanges.MinSymmetry, ParameterRanges.MaxSymmetry, 1);
    }

    public int SymmetryCount => (int)Math.Round(_symmetry);

    public double HubSize
    {
        get => _hubSize;
        set => Set(ref _hubSize, value, ParameterRanges.MinHub, ParameterRanges.MaxHub);
    }

    public double ArmWidth
    {
        get => _armWidth;
        set => Set(ref _armWidth, value, ParameterRanges.MinArmWidth, ParameterRanges.MaxArmWidth);
    }

    public double ArmTaper
    {
        get => _armTaper;
        set => Set(ref _armTaper, value, ParameterRanges.MinTaper, ParameterRanges.MaxTaper);
    }

    public double Levels
    {
        get => _levels;
        set => Set(ref _levels, value, ParameterRanges.MinLevels, ParameterRanges.MaxLevels, 1);
    }

    public int LevelCount => (int)Math.Round(_levels);

    public double BranchRows
    {
        get => _branchRows;
        set => Set(ref _branchRows, value, ParameterRanges.MinBranchRows, ParameterRanges.MaxBranchRows, 1);
    }

    public int BranchRowCount => (int)Math.Round(_branchRows);

    public double BranchLength
    {
        get => _branchLength;
        set => Set(ref _branchLength, value, ParameterRanges.MinBranchLength, ParameterRanges.MaxBranchLength);
    }

    public double BranchAngle
    {
        get => _branchAngle;
        set => Set(ref _branchAngle, value, ParameterRanges.MinBranchAngle, ParameterRanges.MaxBranchAngle);
    }

    public double BranchWidth
    {
        get => _branchWidth;
        set => Set(ref _branchWidth, value, ParameterRanges.MinBranchWidth, ParameterRanges.MaxBranchWidth);
    }

    public double BranchTaper
    {
        get => _branchTaper;
        set => Set(ref _branchTaper, value, ParameterRanges.MinBranchTaper, ParameterRanges.MaxBranchTaper);
    }

    public double ChildScale
    {
        get => _childScale;
        set => Set(ref _childScale, value, ParameterRanges.MinChildScale, ParameterRanges.MaxChildScale);
    }

    public double Crystals
    {
        get => _crystals;
        set => Set(ref _crystals, value, ParameterRanges.MinCrystals, ParameterRanges.MaxCrystals);
    }

    public double Variation
    {
        get => _variation;
        set => Set(ref _variation, value, ParameterRanges.MinVariation, ParameterRanges.MaxVariation);
    }

    public int Seed
    {
        get => _seed;
        set
        {
            int clamped = Math.Clamp(value, ParameterRanges.MinSeed, ParameterRanges.MaxSeed);
            if (_seed == clamped)
                return;
            _seed = clamped;
            Notify();
        }
    }

    public void BeginUpdate() => _batch++;

    public void EndUpdate()
    {
        if (_batch == 0)
            return;
        _batch--;
        if (_batch == 0)
            Changed?.Invoke(this, EventArgs.Empty);
    }

    public SnowflakeSettings Clone()
    {
        var copy = new SnowflakeSettings();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(SnowflakeSettings other)
    {
        ArgumentNullException.ThrowIfNull(other);
        BeginUpdate();
        Diameter = other.Diameter;
        Thickness = other.Thickness;
        Symmetry = other.Symmetry;
        HubSize = other.HubSize;
        ArmWidth = other.ArmWidth;
        ArmTaper = other.ArmTaper;
        Levels = other.Levels;
        BranchRows = other.BranchRows;
        BranchLength = other.BranchLength;
        BranchAngle = other.BranchAngle;
        BranchWidth = other.BranchWidth;
        BranchTaper = other.BranchTaper;
        ChildScale = other.ChildScale;
        Crystals = other.Crystals;
        Variation = other.Variation;
        Seed = other.Seed;
        EndUpdate();
    }

    /// <summary>
    /// Picks a new pattern. Locked values are left alone. Diameter, thickness, and symmetry
    /// start locked so a print size and arm count are not thrown away unless the caller opens them.
    /// </summary>
    public void RandomizeShape(Random? random = null, RandomizeOptions? options = null)
    {
        random ??= Random.Shared;
        options ??= new RandomizeOptions();
        BeginUpdate();
        if (!options.LockSeed)
            Seed = random.Next(0, 1_000_000);
        if (!options.LockDiameter)
            Diameter = Math.Round(Lerp(random, 40, 160), 1);
        if (!options.LockThickness)
            Thickness = Math.Round(Lerp(random, 1.5, 6), 2);
        if (!options.LockSymmetry)
            Symmetry = random.NextDouble() < 0.65 ? 6 : random.Next(4, 9);
        if (!options.LockHubSize)
            HubSize = Lerp(random, 0.07, 0.16);
        if (!options.LockArmWidth)
            ArmWidth = Lerp(random, 0.034, 0.072);
        if (!options.LockArmTaper)
            ArmTaper = Lerp(random, 0.6, 0.9);
        if (!options.LockLevels)
            Levels = random.NextDouble() < 0.22 ? 3 : 2;
        if (!options.LockBranchRows)
            BranchRows = random.Next(3, 7);
        if (!options.LockBranchLength)
            BranchLength = Lerp(random, 0.3, 0.55);
        if (!options.LockBranchAngle)
            BranchAngle = Lerp(random, 52, 68);
        if (!options.LockBranchWidth)
            BranchWidth = Lerp(random, 0.02, 0.046);
        if (!options.LockBranchTaper)
            BranchTaper = Lerp(random, 0.5, 0.86);
        if (!options.LockChildScale)
            ChildScale = Lerp(random, 0.36, 0.6);
        if (!options.LockCrystals)
            Crystals = Lerp(random, 0.12, 0.9);
        if (!options.LockVariation)
            Variation = Lerp(random, 0.1, 0.55);
        EndUpdate();
    }

    public void ResetToDefaults()
    {
        BeginUpdate();
        Diameter = ParameterRanges.DefaultDiameter;
        Thickness = ParameterRanges.DefaultThickness;
        Symmetry = ParameterRanges.DefaultSymmetry;
        HubSize = ParameterRanges.DefaultHub;
        ArmWidth = ParameterRanges.DefaultArmWidth;
        ArmTaper = ParameterRanges.DefaultArmTaper;
        Levels = ParameterRanges.DefaultLevels;
        BranchRows = ParameterRanges.DefaultBranchRows;
        BranchLength = ParameterRanges.DefaultBranchLength;
        BranchAngle = ParameterRanges.DefaultBranchAngle;
        BranchWidth = ParameterRanges.DefaultBranchWidth;
        BranchTaper = ParameterRanges.DefaultBranchTaper;
        ChildScale = ParameterRanges.DefaultChildScale;
        Crystals = ParameterRanges.DefaultCrystals;
        Variation = ParameterRanges.DefaultVariation;
        Seed = ParameterRanges.DefaultSeed;
        EndUpdate();
    }

    private static double Lerp(Random random, double min, double max) => min + (max - min) * random.NextDouble();

    private bool Set(ref double field, double value, double min, double max, double step = 0, [CallerMemberName] string? name = null)
    {
        if (!double.IsFinite(value))
            return false;

        double snapped = Math.Clamp(value, min, max);
        if (step > 0)
            snapped = Math.Clamp(Math.Round(snapped / step) * step, min, max);

        if (field.Equals(snapped))
            return false;

        field = snapped;
        Notify(name);
        return true;
    }

    private void Notify([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        if (_batch == 0)
            Changed?.Invoke(this, EventArgs.Empty);
    }
}
