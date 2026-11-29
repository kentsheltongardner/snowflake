namespace Snowflake.Geometry;

/// <summary>
/// Which values Randomize must leave alone. Diameter, thickness, and symmetry start locked.
/// </summary>
public sealed class RandomizeOptions
{
    public bool LockDiameter { get; init; } = true;

    public bool LockThickness { get; init; } = true;

    public bool LockSymmetry { get; init; } = true;

    public bool LockSeed { get; init; }

    public bool LockHubSize { get; init; }

    public bool LockArmWidth { get; init; }

    public bool LockArmTaper { get; init; }

    public bool LockLevels { get; init; }

    public bool LockBranchRows { get; init; }

    public bool LockBranchLength { get; init; }

    public bool LockBranchAngle { get; init; }

    public bool LockBranchWidth { get; init; }

    public bool LockBranchTaper { get; init; }

    public bool LockChildScale { get; init; }

    public bool LockCrystals { get; init; }

    public bool LockVariation { get; init; }
}
