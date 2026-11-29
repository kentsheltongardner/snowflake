namespace Snowflake.Geometry;

public static class SnowflakeModel
{
    public static Mesh3D BuildMesh(SnowflakeSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var polygons = SnowflakeBuilder.Build(settings);
        double radius = settings.Diameter * 0.5;
        var mesh = PrismExtruder.Extrude(polygons, radius, settings.Thickness);
        double measured = mesh.MaxPlanRadius();
        if (measured <= 1e-8)
            throw new InvalidOperationException("The snowflake collapsed to an empty shape.");

        // Correct tessellation drift so the printed major diameter matches the control.
        mesh = mesh.ScaledXy(radius / measured);
        MeshValidation.EnsurePrintable(mesh, settings.Diameter, settings.Thickness);
        return mesh;
    }
}
