namespace Snowflake.Geometry;

/// <summary>Limits shared by the settings model and the sliders.</summary>
public static class ParameterRanges
{
    public const double MinDiameter = 15;
    public const double MaxDiameter = 250;
    public const double DefaultDiameter = 80;

    public const double MinThickness = 0.4;
    public const double MaxThickness = 20;
    public const double DefaultThickness = 3;

    public const double MinMinFeature = 0.4;
    public const double MaxMinFeature = 3;
    public const double DefaultMinFeature = 1.0;

    public const double MinHub = 0.04;
    public const double MaxHub = 0.28;
    public const double DefaultHub = 0.11;

    public const double MinArmWidth = 0.018;
    public const double MaxArmWidth = 0.14;
    public const double DefaultArmWidth = 0.042;

    public const double MinTaper = 0;
    public const double MaxTaper = 0.95;
    public const double DefaultArmTaper = 0.36;

    public const double MinLevels = 1;
    public const double MaxLevels = 3;
    public const double DefaultLevels = 2;

    public const double MinBranchRows = 0;
    public const double MaxBranchRows = 7;
    public const double DefaultBranchRows = 4;

    public const double MinBranchLength = 0.05;
    public const double MaxBranchLength = 0.75;
    public const double DefaultBranchLength = 0.53;

    public const double MinBranchWidth = 0.01;
    public const double MaxBranchWidth = 0.09;
    public const double DefaultBranchWidth = 0.054;

    public const double MinBranchTaper = 0;
    public const double MaxBranchTaper = 0.95;
    public const double DefaultBranchTaper = 0.11;

    public const double MinChildScale = 0.25;
    public const double MaxChildScale = 0.8;
    public const double DefaultChildScale = 0.5;

    public const double MinCenterPlate = 0;
    public const double MaxCenterPlate = 1;
    public const double DefaultCenterPlate = 0.84;

    public const double MinLace = 0;
    public const double MaxLace = 1;
    public const double DefaultLace = 0.49;

    public const double MinVariation = 0;
    public const double MaxVariation = 1;
    public const double DefaultVariation = 0.47;

    public const int MinSeed = 0;
    public const int MaxSeed = 999_999_999;
    public const int DefaultSeed = 428071;
}
