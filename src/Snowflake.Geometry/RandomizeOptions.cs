namespace Snowflake.Geometry;

/// <summary>
/// Which values Randomize must leave alone. Diameter, thickness, and smallest feature start locked:
/// they describe the print and the printer, not the pattern.
/// Six-fold symmetry and 60° branching are fixed, as in real snow crystals.
/// </summary>
public sealed class RandomizeOptions
{
    public bool LockDiameter { get; init; } = true;

    public bool LockThickness { get; init; } = true;

    public bool LockMinFeature { get; init; } = true;

    public bool LockSeed { get; init; }

    public bool LockHubSize { get; init; }

    public bool LockArmWidth { get; init; }

    public bool LockArmTaper { get; init; }

    public bool LockLevels { get; init; }

    public bool LockBranchRows { get; init; }

    public bool LockBranchLength { get; init; }

    public bool LockBranchWidth { get; init; }

    public bool LockBranchTaper { get; init; }

    public bool LockChildScale { get; init; }

    public bool LockCenterPlate { get; init; }

    public bool LockLace { get; init; }

    public bool LockVariation { get; init; }
}
