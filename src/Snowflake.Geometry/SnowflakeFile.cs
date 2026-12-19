using System.Text.Json;
using System.Text.Json.Serialization;

namespace Snowflake.Geometry;

/// <summary>
/// Saves and loads a snowflake design as a small JSON document.
/// A design is every setting, seed included; the same file always rebuilds the same flake.
/// </summary>
/// <remarks>
/// Values missing from a file keep their defaults and out-of-range values are clamped,
/// so a file from an older or newer build still opens as long as its version is understood.
/// </remarks>
public static class SnowflakeFile
{
    public const string Extension = ".snowflake";
    public const string DialogFilter = "Snowflake design (*.snowflake)|*.snowflake|All files (*.*)|*.*";

    private const string FormatName = "SnowflakeStudio";
    private const int CurrentVersion = 1;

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
            Version = CurrentVersion,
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

    /// <exception cref="InvalidDataException">The text is not a snowflake design this build can read.</exception>
    public static SnowflakeSettings FromJson(string json)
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

    /// <summary>On-disk shape. Every value is optional so partial or older files still load.</summary>
    private sealed class Document
    {
        public string? Format { get; set; }

        public int? Version { get; set; }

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

        public int? Seed { get; set; }
    }
}
