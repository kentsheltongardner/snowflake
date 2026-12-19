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
    private double _minFeature = ParameterRanges.DefaultMinFeature;
    private double _hubSize = ParameterRanges.DefaultHub;
    private double _armWidth = ParameterRanges.DefaultArmWidth;
    private double _armTaper = ParameterRanges.DefaultArmTaper;
    private double _levels = ParameterRanges.DefaultLevels;
    private double _branchRows = ParameterRanges.DefaultBranchRows;
    private double _branchLength = ParameterRanges.DefaultBranchLength;
    private double _branchWidth = ParameterRanges.DefaultBranchWidth;
    private double _branchTaper = ParameterRanges.DefaultBranchTaper;
    private double _childScale = ParameterRanges.DefaultChildScale;
    private double _centerPlate = ParameterRanges.DefaultCenterPlate;
    private double _lace = ParameterRanges.DefaultLace;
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

    /// <summary>
    /// Narrowest bar and narrowest gap the printer can make, in millimeters.
    /// The pattern never goes below it at the export diameter.
    /// </summary>
    public double MinFeature
    {
        get => _minFeature;
        set => Set(ref _minFeature, value, ParameterRanges.MinMinFeature, ParameterRanges.MaxMinFeature);
    }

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

    public double CenterPlate
    {
        get => _centerPlate;
        set => Set(ref _centerPlate, value, ParameterRanges.MinCenterPlate, ParameterRanges.MaxCenterPlate);
    }

    /// <summary>Chance that a branch reaching the seam between two arms fuses with its mirror. Fused branches form rings and make the print stronger.</summary>
    public double Lace
    {
        get => _lace;
        set => Set(ref _lace, value, ParameterRanges.MinLace, ParameterRanges.MaxLace);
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
        MinFeature = other.MinFeature;
        HubSize = other.HubSize;
        ArmWidth = other.ArmWidth;
        ArmTaper = other.ArmTaper;
        Levels = other.Levels;
        BranchRows = other.BranchRows;
        BranchLength = other.BranchLength;
        BranchWidth = other.BranchWidth;
        BranchTaper = other.BranchTaper;
        ChildScale = other.ChildScale;
        CenterPlate = other.CenterPlate;
        Lace = other.Lace;
        Variation = other.Variation;
        Seed = other.Seed;
        EndUpdate();
    }

    /// <summary>
    /// Picks a new pattern. Locked values are left alone. Diameter, thickness, and smallest feature start locked.
    /// The ranges were chosen by generating hundreds of flakes and keeping the ones that look like real
    /// stellar dendrites: about a quarter to a third of the disk filled, three to six rows of branches,
    /// and side branches that are long mid-arm. Six-fold symmetry and 60° branching are fixed.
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
        if (!options.LockMinFeature)
            MinFeature = Math.Round(Lerp(random, 0.8, 1.6), 2);
        if (!options.LockHubSize)
            HubSize = Lerp(random, 0.07, 0.16);
        if (!options.LockArmWidth)
            ArmWidth = Lerp(random, 0.04, 0.08);
        if (!options.LockArmTaper)
            ArmTaper = Lerp(random, 0.05, 0.7);
        if (!options.LockLevels)
            Levels = random.NextDouble() < 0.22 ? 3 : 2;
        if (!options.LockBranchRows)
            BranchRows = random.Next(3, 7);
        if (!options.LockBranchLength)
            BranchLength = Lerp(random, 0.3, 0.55);
        if (!options.LockBranchWidth)
            BranchWidth = Lerp(random, 0.028, 0.055);
        if (!options.LockBranchTaper)
            BranchTaper = Lerp(random, 0.05, 0.7);
        if (!options.LockChildScale)
            ChildScale = Lerp(random, 0.36, 0.6);
        if (!options.LockCenterPlate)
            CenterPlate = Lerp(random, 0.12, 0.9);
        if (!options.LockLace)
            Lace = random.NextDouble();
        if (!options.LockVariation)
            Variation = Lerp(random, 0.1, 0.55);
        EndUpdate();
    }

    public void ResetToDefaults()
    {
        BeginUpdate();
        Diameter = ParameterRanges.DefaultDiameter;
        Thickness = ParameterRanges.DefaultThickness;
        MinFeature = ParameterRanges.DefaultMinFeature;
        HubSize = ParameterRanges.DefaultHub;
        ArmWidth = ParameterRanges.DefaultArmWidth;
        ArmTaper = ParameterRanges.DefaultArmTaper;
        Levels = ParameterRanges.DefaultLevels;
        BranchRows = ParameterRanges.DefaultBranchRows;
        BranchLength = ParameterRanges.DefaultBranchLength;
        BranchWidth = ParameterRanges.DefaultBranchWidth;
        BranchTaper = ParameterRanges.DefaultBranchTaper;
        ChildScale = ParameterRanges.DefaultChildScale;
        CenterPlate = ParameterRanges.DefaultCenterPlate;
        Lace = ParameterRanges.DefaultLace;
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
