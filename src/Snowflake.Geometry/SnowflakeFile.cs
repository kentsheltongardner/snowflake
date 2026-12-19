using System.Text.Json;
using System.Text.Json.Serialization;
using Snowflake.Geometry.Growth;

namespace Snowflake.Geometry;

/// <summary>The two ways Snowflake Studio makes a flake, one per editor tab.</summary>
public enum DesignMethod
{
    /// <summary>Laid out geometrically from arms, branches, and plates.</summary>
    Construct,

    /// <summary>Grown by simulating vapor freezing onto a crystal.</summary>
    Grow,
}

/// <summary>A design read from a file: its method and the settings for that method.</summary>
public sealed class SnowflakeDesign
{
    private SnowflakeDesign(DesignMethod method, SnowflakeSettings? construct, GrowthSettings? grow)
    {
        Method = method;
        Construct = construct;
        Grow = grow;
    }

    public DesignMethod Method { get; }

    /// <summary>Set when <see cref="Method"/> is <see cref="DesignMethod.Construct"/>.</summary>
    public SnowflakeSettings? Construct { get; }

    /// <summary>Set when <see cref="Method"/> is <see cref="DesignMethod.Grow"/>.</summary>
    public GrowthSettings? Grow { get; }

    internal static SnowflakeDesign Of(SnowflakeSettings settings) => new(DesignMethod.Construct, settings, null);

    internal static SnowflakeDesign Of(GrowthSettings settings) => new(DesignMethod.Grow, null, settings);
}

/// <summary>
/// Saves and loads a snowflake design as a small JSON document.
/// A design is every setting, seed included; the same file always rebuilds the same flake.
/// </summary>
/// <remarks>
/// Values missing from a file keep their defaults and out-of-range values are clamped,
/// so a file from an older or newer build still opens as long as its version is understood.
/// Constructed designs are written as version 1, which every build reads. Grown designs are
/// version 2, so a build without the Grow mode says it cannot read them instead of silently
/// opening a default constructed flake.
/// </remarks>
public static class SnowflakeFile
{
    public const string Extension = ".snowflake";
    public const string DialogFilter = "Snowflake design (*.snowflake)|*.snowflake|All files (*.*)|*.*";

    private const string FormatName = "SnowflakeStudio";
    private const string GrowMethodName = "grow";
    private const string ConstructMethodName = "construct";
    private const int ConstructVersion = 1;
    private const int GrowVersion = 2;
    private const int CurrentVersion = GrowVersion;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static void Save(string path, SnowflakeSettings settings)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        File.WriteAllText(path, ToJson(settings));
    }

    public static void Save(string path, GrowthSettings settings)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        File.WriteAllText(path, ToJson(settings));
    }

    /// <summary>Opens a design of either method.</summary>
    public static SnowflakeDesign Open(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Read(File.ReadAllText(path));
    }

    /// <summary>Opens a constructed design.</summary>
    public static SnowflakeSettings Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return FromJson(File.ReadAllText(path));
    }

    public static string ToJson(SnowflakeSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var document = new Document
        {
            Format = FormatName,
            Version = ConstructVersion,
            Diameter = settings.Diameter,
            Thickness = settings.Thickness,
            MinFeature = settings.MinFeature,
            HubSize = settings.HubSize,
            ArmWidth = settings.ArmWidth,
            ArmTaper = settings.ArmTaper,
            Levels = settings.LevelCount,
            BranchRows = settings.BranchRowCount,
            BranchLength = settings.BranchLength,
            BranchWidth = settings.BranchWidth,
            BranchTaper = settings.BranchTaper,
            ChildScale = settings.ChildScale,
            CenterPlate = settings.CenterPlate,
            Lace = settings.Lace,
            Variation = settings.Variation,
            Seed = settings.Seed,
        };
        return JsonSerializer.Serialize(document, Options);
    }

    public static string ToJson(GrowthSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var document = new Document
        {
            Format = FormatName,
            Version = GrowVersion,
            Method = GrowMethodName,
            Diameter = settings.Diameter,
            Thickness = settings.Thickness,
            MinFeature = settings.MinFeature,
            Resolution = settings.ResolutionCells,
            Humidity = settings.Humidity,
            Faceting = settings.Faceting,
            AirChanges = settings.AirChangeCount,
            SecondAt = settings.SecondAt,
            SecondHumidity = settings.SecondHumidity,
            SecondFaceting = settings.SecondFaceting,
            ThirdAt = settings.ThirdAt,
            ThirdHumidity = settings.ThirdHumidity,
            ThirdFaceting = settings.ThirdFaceting,
            ChangeSpan = settings.ChangeSpan,
            NotchFill = settings.NotchFill,
            NotchDryness = settings.NotchDryness,
            Freezing = settings.Freezing,
            SurfaceMelting = settings.SurfaceMelting,
            IceMelting = settings.IceMelting,
            Noise = settings.Noise,
            Seed = settings.Seed,
        };
        return JsonSerializer.Serialize(document, Options);
    }

    /// <summary>Reads a constructed design.</summary>
    /// <exception cref="InvalidDataException">The text is not a constructed design this build can read.</exception>
    public static SnowflakeSettings FromJson(string json)
    {
        var design = Read(json);
        return design.Construct ?? throw new InvalidDataException("This design was grown. Open it in the Grow tab.");
    }

    /// <summary>Reads a design of either method.</summary>
    /// <exception cref="InvalidDataException">The text is not a snowflake design this build can read.</exception>
    public static SnowflakeDesign Read(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        Document? document;
        try
        {
            document = JsonSerializer.Deserialize<Document>(json, Options);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The file is not a valid snowflake design.", exception);
        }

        if (document == null || document.Format != FormatName)
            throw new InvalidDataException("The file is not a Snowflake Studio design.");
        if (document.Version is not int version || version < 1 || version > CurrentVersion)
        {
            throw new InvalidDataException(
                $"The design was saved in format version {document.Version?.ToString() ?? "unknown"}, which this build cannot read.");
        }

        return (document.Method ?? ConstructMethodName) switch
        {
            ConstructMethodName => SnowflakeDesign.Of(ReadConstruct(document)),
            GrowMethodName => SnowflakeDesign.Of(ReadGrow(document)),
            var other => throw new InvalidDataException($"The design uses the method \"{other}\", which this build does not know."),
        };
    }

    private static SnowflakeSettings ReadConstruct(Document document)
    {
        var settings = SnowflakeSettings.CreateDefault();
        if (document.Diameter is double diameter) settings.Diameter = diameter;
        if (document.Thickness is double thickness) settings.Thickness = thickness;
        if (document.MinFeature is double minFeature) settings.MinFeature = minFeature;
        if (document.HubSize is double hubSize) settings.HubSize = hubSize;
        if (document.ArmWidth is double armWidth) settings.ArmWidth = armWidth;
        if (document.ArmTaper is double armTaper) settings.ArmTaper = armTaper;
        if (document.Levels is double levels) settings.Levels = levels;
        if (document.BranchRows is double branchRows) settings.BranchRows = branchRows;
        if (document.BranchLength is double branchLength) settings.BranchLength = branchLength;
        if (document.BranchWidth is double branchWidth) settings.BranchWidth = branchWidth;
        if (document.BranchTaper is double branchTaper) settings.BranchTaper = branchTaper;
        if (document.ChildScale is double childScale) settings.ChildScale = childScale;
        if (document.CenterPlate is double centerPlate) settings.CenterPlate = centerPlate;
        if (document.Lace is double lace) settings.Lace = lace;
        if (document.Variation is double variation) settings.Variation = variation;
        if (document.Seed is int seed) settings.Seed = seed;
        return settings;
    }

    private static GrowthSettings ReadGrow(Document document)
    {
        var settings = GrowthSettings.CreateDefault();
        if (document.Diameter is double diameter) settings.Diameter = diameter;
        if (document.Thickness is double thickness) settings.Thickness = thickness;
        if (document.MinFeature is double minFeature) settings.MinFeature = minFeature;
        if (document.Resolution is double resolution) settings.Resolution = resolution;
        if (document.Humidity is double humidity) settings.Humidity = humidity;
        if (document.Faceting is double faceting) settings.Faceting = faceting;
        if (document.AirChanges is double airChanges) settings.AirChanges = airChanges;
        if (document.SecondAt is double secondAt) settings.SecondAt = secondAt;
        if (document.SecondHumidity is double secondHumidity) settings.SecondHumidity = secondHumidity;
        if (document.SecondFaceting is double secondFaceting) settings.SecondFaceting = secondFaceting;
        if (document.ThirdAt is double thirdAt) settings.ThirdAt = thirdAt;
        if (document.ThirdHumidity is double thirdHumidity) settings.ThirdHumidity = thirdHumidity;
        if (document.ThirdFaceting is double thirdFaceting) settings.ThirdFaceting = thirdFaceting;
        if (document.ChangeSpan is double changeSpan) settings.ChangeSpan = changeSpan;
        if (document.NotchFill is double notchFill) settings.NotchFill = notchFill;
        if (document.NotchDryness is double notchDryness) settings.NotchDryness = notchDryness;
        if (document.Freezing is double freezing) settings.Freezing = freezing;
        if (document.SurfaceMelting is double surfaceMelting) settings.SurfaceMelting = surfaceMelting;
        if (document.IceMelting is double iceMelting) settings.IceMelting = iceMelting;
        if (document.Noise is double noise) settings.Noise = noise;
        if (document.Seed is int seed) settings.Seed = seed;
        return settings;
    }

    /// <summary>On-disk shape. Every value is optional so partial or older files still load.</summary>
    private sealed class Document
    {
        public string? Format { get; set; }

        public int? Version { get; set; }

        /// <summary>"construct" or "grow". Absent in version 1 files, which are all constructed.</summary>
        public string? Method { get; set; }

        public double? Diameter { get; set; }

        public double? Thickness { get; set; }

        public double? MinFeature { get; set; }

        public double? HubSize { get; set; }

        public double? ArmWidth { get; set; }

        public double? ArmTaper { get; set; }

        public double? Levels { get; set; }

        public double? BranchRows { get; set; }

        public double? BranchLength { get; set; }

        public double? BranchWidth { get; set; }

        public double? BranchTaper { get; set; }

        public double? ChildScale { get; set; }

        public double? CenterPlate { get; set; }

        public double? Lace { get; set; }

        public double? Variation { get; set; }

        public double? Resolution { get; set; }

        public double? Humidity { get; set; }

        public double? Faceting { get; set; }

        public double? AirChanges { get; set; }

        public double? SecondAt { get; set; }

        public double? SecondHumidity { get; set; }

        public double? SecondFaceting { get; set; }

        public double? ThirdAt { get; set; }

        public double? ThirdHumidity { get; set; }

        public double? ThirdFaceting { get; set; }

        public double? ChangeSpan { get; set; }

        public double? NotchFill { get; set; }

        public double? NotchDryness { get; set; }

        public double? Freezing { get; set; }

        public double? SurfaceMelting { get; set; }

        public double? IceMelting { get; set; }

        public double? Noise { get; set; }

        public int? Seed { get; set; }
    }
}
