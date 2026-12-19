using Snowflake.Geometry;

namespace Snowflake.Geometry.Tests;

public class SnowflakeFileTests
{
    [Fact]
    public void Saved_design_loads_back_identically()
    {
        var original = SnowflakeSettings.CreateDefault();
        original.RandomizeShape(new Random(42), new RandomizeOptions { LockDiameter = false, LockThickness = false });

        string path = Path.Combine(Path.GetTempPath(), $"snowflake-test-{Guid.NewGuid():N}{SnowflakeFile.Extension}");
        try
        {
            SnowflakeFile.Save(path, original);
            var loaded = SnowflakeFile.Load(path);

            Assert.Equal(SnowflakeFile.ToJson(original), SnowflakeFile.ToJson(loaded));
            var originalMesh = StlWriter.ToBytes(SnowflakeModel.BuildMesh(original), "");
            var loadedMesh = StlWriter.ToBytes(SnowflakeModel.BuildMesh(loaded), "");
            Assert.Equal(originalMesh, loadedMesh);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Missing_values_keep_defaults_and_out_of_range_values_are_clamped()
    {
        var loaded = SnowflakeFile.FromJson("""
            { "format": "SnowflakeStudio", "version": 1, "seed": 7, "armWidth": 5 }
            """);

        var defaults = SnowflakeSettings.CreateDefault();
        Assert.Equal(7, loaded.Seed);
        Assert.Equal(ParameterRanges.MaxArmWidth, loaded.ArmWidth);
        Assert.Equal(defaults.Diameter, loaded.Diameter);
        Assert.Equal(defaults.CenterPlate, loaded.CenterPlate);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{ "format": "SomethingElse", "version": 1 }""")]
    [InlineData("""{ "format": "SnowflakeStudio" }""")]
    [InlineData("""{ "format": "SnowflakeStudio", "version": 99 }""")]
    public void Foreign_or_newer_files_are_rejected(string json)
    {
        Assert.Throws<InvalidDataException>(() => SnowflakeFile.FromJson(json));
    }
}
