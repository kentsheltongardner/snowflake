namespace Snowflake.Geometry.Growth;

/// <summary>
/// The Grow pipeline: <see cref="CrystalSimulation"/> grows the crystal, <see cref="CrystalOutline"/>
/// makes it printable at the export size, and <see cref="SnowflakeModel"/> extrudes it like any other outline.
/// The preview draws <see cref="BuildOutline"/>, and export extrudes that same outline.
/// </summary>
public static class GrowthModel
{
    public static GrownCrystal Grow(
        GrowthSettings settings,
        CancellationToken cancellation = default,
        Action<GrownCrystal>? onFrame = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return CrystalSimulation.Grow(settings.ToConditions(), cancellation, onFrame);
    }

    /// <summary>The printable plan-view shape, inside the unit circle with a tip on it.</summary>
    public static Outline BuildOutline(GrownCrystal crystal, GrowthSettings settings)
    {
        ArgumentNullException.ThrowIfNull(crystal);
        ArgumentNullException.ThrowIfNull(settings);
        var outline = CrystalOutline.Build(crystal, settings.MinFeature / (settings.Diameter * 0.5));
        if (outline.IsEmpty)
            throw new InvalidOperationException("The crystal collapsed to an empty shape.");
        return outline;
    }

    public static Outline BuildOutline(GrowthSettings settings, CancellationToken cancellation = default)
        => BuildOutline(Grow(settings, cancellation), settings);

    public static Mesh3D BuildMesh(Outline outline, GrowthSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return SnowflakeModel.BuildMesh(outline, settings.Diameter, settings.Thickness);
    }

    /// <summary>Width of one lattice cell at the export size, in millimeters.</summary>
    public static double CellSizeMm(GrowthSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        // A finished crystal reaches about FinishFraction of the lattice's corner distance, √3 cells per cell step.
        double reachInCells = settings.ResolutionCells * Math.Sqrt(3.0) * CrystalSimulation.FinishFraction;
        return settings.Diameter * 0.5 / reachInCells * Math.Sqrt(3.0);
    }
}
