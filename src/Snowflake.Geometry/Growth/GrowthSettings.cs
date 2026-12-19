namespace Snowflake.Geometry.Growth;

/// <summary>
/// Every control of the Grow mode: the print size, the airs the crystal grows in, and how its
/// surface behaves. <see cref="ToConditions"/> turns them into the inputs of one simulation run.
/// </summary>
public sealed class GrowthSettings : SettingsBase
{
    private double _diameter = ParameterRanges.DefaultDiameter;
    private double _thickness = ParameterRanges.DefaultThickness;
    private double _minFeature = ParameterRanges.DefaultMinFeature;
    private double _resolution = GrowthRanges.DefaultResolution;
    private double _humidity = GrowthRanges.DefaultHumidity;
    private double _faceting = GrowthRanges.DefaultFaceting;
    private double _airChanges = GrowthRanges.DefaultAirChanges;
    private double _secondAt = GrowthRanges.DefaultSecondAt;
    private double _secondHumidity = GrowthRanges.DefaultSecondHumidity;
    private double _secondFaceting = GrowthRanges.DefaultSecondFaceting;
    private double _thirdAt = GrowthRanges.DefaultThirdAt;
    private double _thirdHumidity = GrowthRanges.DefaultThirdHumidity;
    private double _thirdFaceting = GrowthRanges.DefaultThirdFaceting;
    private double _changeSpan = GrowthRanges.DefaultChangeSpan;
    private double _notchFill = GrowthRanges.DefaultNotchFill;
    private double _notchDryness = GrowthRanges.DefaultNotchDryness;
    private double _freezing = GrowthRanges.DefaultFreezing;
    private double _surfaceMelting = GrowthRanges.DefaultSurfaceMelting;
    private double _iceMelting = GrowthRanges.DefaultIceMelting;
    private double _noise = GrowthRanges.DefaultNoise;
    private int _seed = GrowthRanges.DefaultSeed;

    public static GrowthSettings CreateDefault() => new();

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

    /// <summary>Narrowest bar and gap the printer makes, in millimeters, at the export diameter.</summary>
    public double MinFeature
    {
        get => _minFeature;
        set => Set(ref _minFeature, value, ParameterRanges.MinMinFeature, ParameterRanges.MaxMinFeature);
    }

    /// <summary>Lattice radius in cells. Finer lattices grow finer detail and take longer.</summary>
    public double Resolution
    {
        get => _resolution;
        set => Set(ref _resolution, value, GrowthRanges.MinResolution, GrowthRanges.MaxResolution, 10);
    }

    public int ResolutionCells => (int)Math.Round(_resolution);

    /// <summary>Humidity of the first air.</summary>
    public double Humidity
    {
        get => _humidity;
        set => Set(ref _humidity, value, GrowthRanges.MinHumidity, GrowthRanges.MaxHumidity);
    }

    /// <summary>Faceting of the first air.</summary>
    public double Faceting
    {
        get => _faceting;
        set => Set(ref _faceting, value, GrowthRanges.MinFaceting, GrowthRanges.MaxFaceting);
    }

    /// <summary>How many times the air changes, 0 to 2. A whole number; it is a double for the slider.</summary>
    public double AirChanges
    {
        get => _airChanges;
        set => Set(ref _airChanges, value, GrowthRanges.MinAirChanges, GrowthRanges.MaxAirChanges, 1);
    }

    public int AirChangeCount => (int)Math.Round(_airChanges);

    public double SecondAt
    {
        get => _secondAt;
        set => Set(ref _secondAt, value, GrowthRanges.MinChangeAt, GrowthRanges.MaxChangeAt);
    }

    public double SecondHumidity
    {
        get => _secondHumidity;
        set => Set(ref _secondHumidity, value, GrowthRanges.MinHumidity, GrowthRanges.MaxHumidity);
    }

    public double SecondFaceting
    {
        get => _secondFaceting;
        set => Set(ref _secondFaceting, value, GrowthRanges.MinFaceting, GrowthRanges.MaxFaceting);
    }

    /// <summary>When the third air arrives. If set before <see cref="SecondAt"/>, it arrives together with the second.</summary>
    public double ThirdAt
    {
        get => _thirdAt;
        set => Set(ref _thirdAt, value, GrowthRanges.MinChangeAt, GrowthRanges.MaxChangeAt);
    }

    public double ThirdHumidity
    {
        get => _thirdHumidity;
        set => Set(ref _thirdHumidity, value, GrowthRanges.MinHumidity, GrowthRanges.MaxHumidity);
    }

    public double ThirdFaceting
    {
        get => _thirdFaceting;
        set => Set(ref _thirdFaceting, value, GrowthRanges.MinFaceting, GrowthRanges.MaxFaceting);
    }

    public double ChangeSpan
    {
        get => _changeSpan;
        set => Set(ref _changeSpan, value, GrowthRanges.MinChangeSpan, GrowthRanges.MaxChangeSpan);
    }

    public double NotchFill
    {
        get => _notchFill;
        set => Set(ref _notchFill, value, GrowthRanges.MinNotchFill, GrowthRanges.MaxNotchFill);
    }

    public double NotchDryness
    {
        get => _notchDryness;
        set => Set(ref _notchDryness, value, GrowthRanges.MinNotchDryness, GrowthRanges.MaxNotchDryness);
    }

    public double Freezing
    {
        get => _freezing;
        set => Set(ref _freezing, value, GrowthRanges.MinFreezing, GrowthRanges.MaxFreezing);
    }

    public double SurfaceMelting
    {
        get => _surfaceMelting;
        set => Set(ref _surfaceMelting, value, GrowthRanges.MinSurfaceMelting, GrowthRanges.MaxSurfaceMelting);
    }

    public double IceMelting
    {
        get => _iceMelting;
        set => Set(ref _iceMelting, value, GrowthRanges.MinIceMelting, GrowthRanges.MaxIceMelting);
    }

    public double Noise
    {
        get => _noise;
        set => Set(ref _noise, value, GrowthRanges.MinNoise, GrowthRanges.MaxNoise);
    }

    public int Seed
    {
        get => _seed;
        set => Set(ref _seed, value, ParameterRanges.MinSeed, ParameterRanges.MaxSeed);
    }

    public GrowthConditions ToConditions() => new()
    {
        Resolution = ResolutionCells,
        Humidity = Humidity,
        Faceting = Faceting,
        AirChanges = AirChangeCount,

        // Values of airs that never arrive do not change the crystal, so they are left out
        // and the last crystal can be reused when only they change.
        SecondAt = AirChangeCount >= 1 ? SecondAt : 0,
        SecondHumidity = AirChangeCount >= 1 ? SecondHumidity : 0,
        SecondFaceting = AirChangeCount >= 1 ? SecondFaceting : 0,
        ThirdAt = AirChangeCount >= 2 ? Math.Max(ThirdAt, SecondAt) : 0,
        ThirdHumidity = AirChangeCount >= 2 ? ThirdHumidity : 0,
        ThirdFaceting = AirChangeCount >= 2 ? ThirdFaceting : 0,
        ChangeSpan = AirChangeCount >= 1 ? ChangeSpan : 0,
        NotchFill = NotchFill,
        NotchDryness = NotchDryness,
        Freezing = Freezing,
        SurfaceMelting = SurfaceMelting,
        IceMelting = IceMelting,
        Noise = Noise,
        Seed = Noise > 0 ? Seed : 0,
        MaxSteps = 40_000,
    };

    public GrowthSettings Clone()
    {
        var copy = new GrowthSettings();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(GrowthSettings other)
    {
        ArgumentNullException.ThrowIfNull(other);
        BeginUpdate();
        Diameter = other.Diameter;
        Thickness = other.Thickness;
        MinFeature = other.MinFeature;
        Resolution = other.Resolution;
        Humidity = other.Humidity;
        Faceting = other.Faceting;
        AirChanges = other.AirChanges;
        SecondAt = other.SecondAt;
        SecondHumidity = other.SecondHumidity;
        SecondFaceting = other.SecondFaceting;
        ThirdAt = other.ThirdAt;
        ThirdHumidity = other.ThirdHumidity;
        ThirdFaceting = other.ThirdFaceting;
        ChangeSpan = other.ChangeSpan;
        NotchFill = other.NotchFill;
        NotchDryness = other.NotchDryness;
        Freezing = other.Freezing;
        SurfaceMelting = other.SurfaceMelting;
        IceMelting = other.IceMelting;
        Noise = other.Noise;
        Seed = other.Seed;
        EndUpdate();
    }

    public void ResetToDefaults() => CopyFrom(CreateDefault());

    /// <summary>
    /// Picks a new history of airs and new surface behavior. Locked values are left alone.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Maps of the model over humidity and faceting show a sharp line: below it a crystal branches,
    /// from fine ferns near faceting 1 to broad leafy arms just under the line, and above it every
    /// crystal is a plain hexagon. The line rises with humidity and falls as surface melting rises
    /// (see <see cref="PlateFaceting"/>). Surface melting under about 0.04 grows mostly fat stars and hexagons.
    /// </para>
    /// <para>
    /// So Randomize builds a history rather than drawing values one by one. It picks how many
    /// times the air changes, then whether each air grows a plate or branches, mostly alternating
    /// the way real flakes do: plate centers that sprout arms, arms that end in plates, arms with
    /// a plate band partway out. Each air's faceting is then placed relative to the line for its
    /// humidity, so every air grows the form it was chosen for. A plate air comes first only
    /// briefly and last only near the end, since a long plate air swallows everything into a hexagon.
    /// </para>
    /// </remarks>
    public void RandomizeShape(Random? random = null, GrowthRandomizeOptions? options = null)
    {
        random ??= Random.Shared;
        options ??= new GrowthRandomizeOptions();
        BeginUpdate();
        if (!options.LockDiameter)
            Diameter = Math.Round(Lerp(random, 40, 160), 1);
        if (!options.LockThickness)
            Thickness = Math.Round(Lerp(random, 1.5, 6), 2);
        if (!options.LockMinFeature)
            MinFeature = Math.Round(Lerp(random, 0.8, 1.6), 2);
        if (!options.LockResolution)
            Resolution = Lerp(random, 60, 130);

        // Surface first: where the plate line sits depends on surface melting.
        if (!options.LockSurfaceMelting)
            SurfaceMelting = LogLerp(random, 0.04, 0.12);
        if (!options.LockFreezing)
        {
            // Strong melting with strong freezing starves growth until it stalls, so the more the
            // surface melts, the less vapor may freeze straight to ice.
            double ratio = 0.07 / SurfaceMelting;
            Freezing = LogLerp(random, 0.001, Math.Clamp(0.03 * ratio * ratio, 0.006, 0.03));
        }
        if (!options.LockNotchFill)
            NotchFill = LogLerp(random, 0.005, 0.4);
        if (!options.LockNotchDryness)
            NotchDryness = LogLerp(random, 0.005, 0.06);
        if (!options.LockIceMelting)
            IceMelting = LogLerp(random, 0.00001, 0.0003);

        if (!options.LockAirChanges)
        {
            double draw = random.NextDouble();
            AirChanges = draw < 0.2 ? 0 : draw < 0.6 ? 1 : 2;
        }

        int changes = AirChangeCount;
        Span<bool> plate = stackalloc bool[3];
        plate[0] = changes > 0 && random.NextDouble() < 0.45;
        for (int air = 1; air <= changes; air++)
        {
            // Mostly alternate; two plate airs in a row would just be one plate.
            plate[air] = !plate[air - 1] && random.NextDouble() < 0.8;
        }

        if (changes == 1)
        {
            if (!options.LockSecondAt)
                SecondAt = plate[0] ? Lerp(random, 0.15, 0.5) : plate[1] ? Lerp(random, 0.68, 0.9) : Lerp(random, 0.25, 0.7);
        }
        else if (changes == 2)
        {
            if (!options.LockSecondAt)
                SecondAt = plate[0] ? Lerp(random, 0.12, 0.4) : Lerp(random, 0.2, 0.55);
            if (!options.LockThirdAt)
            {
                ThirdAt = plate[2]
                    ? Lerp(random, Math.Max(SecondAt + 0.15, 0.68), 0.92)
                    : Lerp(random, SecondAt + 0.12, Math.Min(SecondAt + 0.35, 0.9));
            }
        }

        for (int air = 0; air < 3; air++)
        {
            bool used = air <= changes;
            double humidity = used
                ? plate[air] ? Lerp(random, 0.5, 0.75) : Lerp(random, 0.4, 0.8)
                : air == 1 ? Humidity : SecondHumidity;
            humidity = SetHumidity(air, humidity, options);

            // Tips stop advancing while a plate air holds them back, so growth progress stalls
            // and the faces fill in. A later plate air only just over the line grows plate tips;
            // well over it, it fills the whole flake into a hexagon.
            double line = PlateFaceting(humidity, SurfaceMelting);
            double faceting = !used ? air == 1 ? Faceting : SecondFaceting
                : plate[air] ? line + (air == 0 ? Lerp(random, 0.12, 0.4) : Lerp(random, 0.03, 0.25))
                : 1.0 + Lerp(random, 0.03, 0.75) * (line - 1.0);
            SetFaceting(air, faceting, options);
        }

        if (!options.LockChangeSpan)
            ChangeSpan = Lerp(random, 0.03, 0.15);
        if (!options.LockNoise)
            Noise = random.NextDouble() < 0.3 ? LogLerp(random, 0.002, 0.02) : 0;
        if (!options.LockSeed)
            Seed = random.Next(0, 1_000_000);
        EndUpdate();
    }

    /// <summary>
    /// The faceting above which a crystal grown in steady air of this humidity is a plain hexagon.
    /// Fitted to maps of the model at surface melting 0.048 and 0.10, and interpolated between them.
    /// </summary>
    public static double PlateFaceting(double humidity, double surfaceMelting)
    {
        double t = Math.Clamp((surfaceMelting - 0.048) / 0.052, -0.4, 1.5);
        double offset = 0.68 + 0.22 * t;
        double slope = 1.73 - 0.53 * t;
        return offset + slope * humidity;
    }

    /// <summary>Sets one air's humidity unless it is locked, and returns the value in effect.</summary>
    private double SetHumidity(int air, double value, GrowthRandomizeOptions options)
    {
        switch (air)
        {
            case 0 when !options.LockHumidity: Humidity = value; break;
            case 1 when !options.LockSecondHumidity: SecondHumidity = value; break;
            case 2 when !options.LockThirdHumidity: ThirdHumidity = value; break;
        }

        return air switch { 0 => Humidity, 1 => SecondHumidity, _ => ThirdHumidity };
    }

    private void SetFaceting(int air, double value, GrowthRandomizeOptions options)
    {
        switch (air)
        {
            case 0 when !options.LockFaceting: Faceting = value; break;
            case 1 when !options.LockSecondFaceting: SecondFaceting = value; break;
            case 2 when !options.LockThirdFaceting: ThirdFaceting = value; break;
        }
    }
}
