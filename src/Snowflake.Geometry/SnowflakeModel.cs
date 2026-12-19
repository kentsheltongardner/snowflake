namespace Snowflake.Geometry;

/// <summary>
/// The pipeline from settings to printable solid:
/// <see cref="SnowflakeBuilder"/> lays out bars and plates, <see cref="Outline"/> merges them,
/// and <see cref="PrismExtruder"/> extrudes the merged outline.
/// The preview draws <see cref="BuildOutline"/>, and export extrudes that same outline.
/// </summary>
public static class SnowflakeModel
{
    /// <summary>The merged plan-view shape, inside the unit circle with a tip on it.</summary>
    public static Outline BuildOutline(SnowflakeSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        double minFeature = settings.MinFeature / (settings.Diameter * 0.5);
        var outline = Outline.Union(SnowflakeBuilder.Build(settings)).FillHolesNarrowerThan(minFeature);
        if (outline.IsEmpty)
            throw new InvalidOperationException("The snowflake collapsed to an empty shape.");
        return outline;
    }

    public static Mesh3D BuildMesh(SnowflakeSettings settings)
        => BuildMesh(BuildOutline(settings), settings);

    /// <summary>Extrudes an outline already built for <paramref name="settings"/>, at its print size.</summary>
    public static Mesh3D BuildMesh(Outline outline, SnowflakeSettings settings)
    {
        ArgumentNullException.ThrowIfNull(outline);
        ArgumentNullException.ThrowIfNull(settings);
        var mesh = PrismExtruder.Extrude(outline, settings.Diameter * 0.5, settings.Thickness);
        MeshValidation.EnsurePrintable(mesh, settings.Diameter, settings.Thickness);
        return mesh;
    }
}
