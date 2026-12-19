namespace Snowflake.Geometry.Growth;

/// <summary>Which Grow values Randomize must leave alone. Print settings start locked.</summary>
public sealed class GrowthRandomizeOptions
{
    public bool LockDiameter { get; init; } = true;

    public bool LockThickness { get; init; } = true;

    public bool LockMinFeature { get; init; } = true;

    public bool LockResolution { get; init; }

    public bool LockHumidity { get; init; }

    public bool LockFaceting { get; init; }

    public bool LockAirChanges { get; init; }

    public bool LockSecondAt { get; init; }

    public bool LockSecondHumidity { get; init; }

    public bool LockSecondFaceting { get; init; }

    public bool LockThirdAt { get; init; }

    public bool LockThirdHumidity { get; init; }

    public bool LockThirdFaceting { get; init; }

    public bool LockChangeSpan { get; init; }

    public bool LockNotchFill { get; init; }

    public bool LockNotchDryness { get; init; }

    public bool LockFreezing { get; init; }

    public bool LockSurfaceMelting { get; init; }

    public bool LockIceMelting { get; init; }

    public bool LockNoise { get; init; }

    public bool LockSeed { get; init; }

    /// <summary>How many values are locked, for the status line.</summary>
    public int Count => new[]
    {
        LockDiameter, LockThickness, LockMinFeature, LockResolution, LockHumidity, LockFaceting,
        LockAirChanges, LockSecondAt, LockSecondHumidity, LockSecondFaceting, LockThirdAt,
        LockThirdHumidity, LockThirdFaceting, LockChangeSpan, LockNotchFill, LockNotchDryness,
        LockFreezing, LockSurfaceMelting, LockIceMelting, LockNoise, LockSeed,
    }.Count(locked => locked);
}
