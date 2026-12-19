namespace Snowflake.Geometry.Growth;

/// <summary>
/// Slider limits and defaults for the Grow mode. The defaults grow a stellar plate whose arms turn
/// into fern-like dendrites a third of the way out, after the crystal falls into moister air.
/// </summary>
/// <remarks>
/// Ranges come from the parameter sets published with the Gravner–Griffeath model, widened until
/// maps of humidity against faceting stopped finding new forms. Rates that span orders of
/// magnitude are meant for logarithmic sliders.
/// </remarks>
public static class GrowthRanges
{
    public const double MinResolution = 60;
    public const double MaxResolution = 240;
    public const double DefaultResolution = 90;

    public const double MinHumidity = 0.3;
    public const double MaxHumidity = 0.95;
    public const double DefaultHumidity = 0.53;

    public const double MinFaceting = 1.0;
    public const double MaxFaceting = 3.0;
    public const double DefaultFaceting = 1.70;

    public const double MinAirChanges = 0;
    public const double MaxAirChanges = 2;
    public const double DefaultAirChanges = 1;

    public const double MinChangeAt = 0.02;
    public const double MaxChangeAt = 0.98;
    public const double DefaultSecondAt = 0.32;
    public const double DefaultThirdAt = 0.75;

    public const double DefaultSecondHumidity = 0.74;
    public const double DefaultSecondFaceting = 1.43;
    public const double DefaultThirdHumidity = 0.74;
    public const double DefaultThirdFaceting = 1.43;

    public const double MinChangeSpan = 0.02;
    public const double MaxChangeSpan = 0.5;
    public const double DefaultChangeSpan = 0.07;

    public const double MinNotchFill = 0.001;
    public const double MaxNotchFill = 0.5;
    public const double DefaultNotchFill = 0.079;

    public const double MinNotchDryness = 0.001;
    public const double MaxNotchDryness = 0.12;
    public const double DefaultNotchDryness = 0.034;

    public const double MinFreezing = 0.0005;
    public const double MaxFreezing = 0.2;
    public const double DefaultFreezing = 0.0094;

    public const double MinSurfaceMelting = 0.005;
    public const double MaxSurfaceMelting = 0.2;
    public const double DefaultSurfaceMelting = 0.048;

    public const double MinIceMelting = 0.000005;
    public const double MaxIceMelting = 0.002;
    public const double DefaultIceMelting = 0.00035;

    public const double MinNoise = 0;
    public const double MaxNoise = 0.03;
    public const double DefaultNoise = 0;

    public const int DefaultSeed = 1;
}
