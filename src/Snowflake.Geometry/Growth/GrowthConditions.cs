namespace Snowflake.Geometry.Growth;

/// <summary>
/// The physical inputs to one growth run, in the terms of the Gravner–Griffeath snow crystal model
/// (Gravner and Griffeath, "Modeling snow crystal growth II", Physical Review E 79, 2009).
/// </summary>
/// <remarks>
/// A falling flake passes through layers of air of different temperature and moisture, and each
/// layer leaves its mark: a plate center, arms, plate tips on the arms, arms again. The conditions
/// model that as up to three airs. The crystal grows in the first, and the air may change to a
/// second and then a third as it grows. Only humidity and faceting change; they decide whether
/// the crystal grows as a plate or branches.
/// </remarks>
public sealed record GrowthConditions
{
    /// <summary>Lattice radius in cells. More cells give finer detail and take longer.</summary>
    public int Resolution { get; init; } = 120;

    /// <summary>Vapor density ρ of the first air.</summary>
    public double Humidity { get; init; } = 0.6;

    /// <summary>
    /// Attachment threshold β for tips and edges (cells with one or two frozen neighbors) in the first air.
    /// High values hold tips back until the faces catch up, giving faceted plates; low values let tips race ahead into branches.
    /// </summary>
    public double Faceting { get; init; } = 1.6;

    /// <summary>How many times the air changes: 0, 1 (to the second air), or 2 (second, then third).</summary>
    public int AirChanges { get; init; }

    /// <summary>Growth progress, from 0 to 1, at which the second air is halfway in.</summary>
    public double SecondAt { get; init; } = 0.4;

    public double SecondHumidity { get; init; } = 0.6;

    public double SecondFaceting { get; init; } = 1.6;

    /// <summary>Growth progress at which the third air is halfway in. Never before <see cref="SecondAt"/>.</summary>
    public double ThirdAt { get; init; } = 0.7;

    public double ThirdHumidity { get; init; } = 0.6;

    public double ThirdFaceting { get; init; } = 1.6;

    /// <summary>How long each change takes, as a fraction of the growth. Small values are a sudden change.</summary>
    public double ChangeSpan { get; init; } = 0.1;

    /// <summary>Boundary mass α at which a notch (three frozen neighbors) fills in where the air is dry.</summary>
    public double NotchFill { get; init; } = 0.15;

    /// <summary>Nearby vapor θ below which a notch counts as dry enough to fill at <see cref="NotchFill"/>.</summary>
    public double NotchDryness { get; init; } = 0.03;

    /// <summary>Fraction κ of arriving vapor that freezes straight into the crystal at the surface.</summary>
    public double Freezing { get; init; } = 0.005;

    /// <summary>Fraction μ of the quasi-liquid surface layer that evaporates back each step.</summary>
    public double SurfaceMelting { get; init; } = 0.04;

    /// <summary>Fraction γ of unattached surface ice that evaporates back each step.</summary>
    public double IceMelting { get; init; } = 0.0001;

    /// <summary>Random flicker σ of the vapor, as a fraction of it. Zero grows the same crystal every time.</summary>
    public double Noise { get; init; }

    /// <summary>Seed for <see cref="Noise"/>.</summary>
    public int Seed { get; init; }

    /// <summary>Upper bound on simulation steps, in case the air is too dry for the crystal to finish.</summary>
    public int MaxSteps { get; init; } = 60_000;

    public double HumidityAt(double progress) => Schedule(Humidity, SecondHumidity, ThirdHumidity, progress);

    public double FacetingAt(double progress) => Schedule(Faceting, SecondFaceting, ThirdFaceting, progress);

    /// <summary>Steps smoothly from the first value to the second around <see cref="SecondAt"/>, then to the third around <see cref="ThirdAt"/>.</summary>
    private double Schedule(double first, double second, double third, double progress)
    {
        if (AirChanges <= 0)
            return first;
        double value = first + (second - first) * Step(SecondAt, progress);
        if (AirChanges >= 2)
            value += (third - second) * Step(Math.Max(ThirdAt, SecondAt), progress);
        return value;
    }

    private double Step(double at, double progress)
    {
        double span = Math.Max(ChangeSpan, 1e-6);
        double t = Math.Clamp((progress - at) / span + 0.5, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
