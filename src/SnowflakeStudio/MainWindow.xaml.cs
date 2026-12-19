using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Snowflake.Geometry;
using Snowflake.Geometry.Growth;

namespace SnowflakeStudio;

/// <summary>
/// The editor. The Construct tab lays a flake out geometrically and rebuilds at once. The Grow tab
/// simulates a crystal on a background thread, showing it spread outward while it grows, then shows
/// the printable outline. Each tab keeps its own settings, and the buttons act on the tab in front.
/// </summary>
public partial class MainWindow : Window
{
    private static readonly SolidColorBrush MutedBrush;
    private static readonly SolidColorBrush WarnBrush;

    /// <summary>Pause after the last edit before growing, so dragging a slider does not start a run per pixel.</summary>
    private static readonly TimeSpan GrowDelay = TimeSpan.FromMilliseconds(120);

    /// <summary>Shortest time between live growth frames.</summary>
    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(50);

    private readonly SnowflakeSettings _construct;
    private readonly GrowthSettings _grow;

    /// <summary>The Construct outline on screen and the settings it was built from. Export extrudes this.</summary>
    private (SnowflakeSettings Settings, Outline Outline)? _constructShown;

    /// <summary>The finished Grow outline and the settings it was built from. Null while growing.</summary>
    private (GrowthSettings Settings, Outline Outline)? _growShown;

    /// <summary>The last finished crystal, reused when only print settings change.</summary>
    private (GrowthConditions Conditions, GrownCrystal Crystal)? _lastCrystal;

    private Outline? _growView;
    private string _growCaption = string.Empty;
    private string _growHint = string.Empty;
    private bool _growHintWarns;
    private CancellationTokenSource? _growRun;

    private string _designFolder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    private bool _exporting;

    static MainWindow()
    {
        MutedBrush = new SolidColorBrush(Color.FromRgb(147, 174, 192));
        MutedBrush.Freeze();
        WarnBrush = new SolidColorBrush(Color.FromRgb(232, 186, 114));
        WarnBrush.Freeze();
    }

    public MainWindow()
    {
        _construct = SnowflakeSettings.CreateDefault();
        _grow = GrowthSettings.CreateDefault();
        InitializeComponent();
        ConstructPanel.DataContext = _construct;
        GrowPanel.DataContext = _grow;
        _construct.Changed += (_, _) => RebuildConstruct();
        _grow.Changed += (_, _) => RebuildGrow();
        RebuildConstruct();
        RebuildGrow();
    }

    private DesignMethod Mode => ModeTabs.SelectedIndex == 1 ? DesignMethod.Grow : DesignMethod.Construct;

    private void OnModeChanged(object sender, SelectionChangedEventArgs e)
    {
        // Selection events from controls inside the tabs bubble up here too.
        if (!ReferenceEquals(e.OriginalSource, ModeTabs))
            return;
        ShowActive();
    }

    /// <summary>Puts the tab in front's flake and notes on screen.</summary>
    private void ShowActive()
    {
        if (Viewport == null || FeatureHint == null)
            return;

        if (Mode == DesignMethod.Construct)
        {
            Viewport.Show(_constructShown?.Outline, $"Seed {_construct.Seed}");
            double feature = SnowflakeBuilder.ApproximateThinnestFeatureMm(_construct);
            FeatureHint.Text = DescribeFeature(feature);
            FeatureHint.Foreground = feature < 0.6 || _construct.Thickness < 0.8 ? WarnBrush : MutedBrush;
        }
        else
        {
            Viewport.Show(_growView, _growCaption);
            FeatureHint.Text = _growHint;
            FeatureHint.Foreground = _growHintWarns ? WarnBrush : MutedBrush;
        }
    }

    private void RebuildConstruct()
    {
        try
        {
            _constructShown = null;
            var outline = SnowflakeModel.BuildOutline(_construct);
            _constructShown = (_construct.Clone(), outline);
            UpdateConstructFieldStates();
        }
        catch (Exception exception)
        {
            StatusText.Text = exception.Message;
        }

        if (Mode == DesignMethod.Construct)
            ShowActive();
    }

    /// <summary>
    /// Grows the crystal for the current Grow settings on a worker thread. A newer edit cancels an
    /// older run. If only print settings changed, the last crystal is reused and only its outline is rebuilt.
    /// </summary>
    private async void RebuildGrow()
    {
        _growRun?.Cancel();
        var run = new CancellationTokenSource();
        _growRun = run;
        _growShown = null;
        UpdateGrowFieldStates();

        var settings = _grow.Clone();
        var conditions = settings.ToConditions();
        var cached = _lastCrystal is { } last && last.Conditions == conditions ? last.Crystal : null;
        try
        {
            await Task.Delay(GrowDelay, run.Token);
            if (cached == null)
            {
                _growCaption = "Growing…";
                if (Mode == DesignMethod.Grow)
                    ShowActive();
            }

            var clock = Stopwatch.StartNew();
            var lastFrame = -FrameInterval;
            var (crystal, outline) = await Task.Run(() =>
            {
                var grown = cached ?? GrowthModel.Grow(settings, run.Token, frame =>
                {
                    if (clock.Elapsed - lastFrame < FrameInterval)
                        return;
                    lastFrame = clock.Elapsed;
                    var preview = CrystalOutline.Preview(frame);
                    Dispatcher.BeginInvoke(() => ShowGrowFrame(run, preview, frame));
                });
                run.Token.ThrowIfCancellationRequested();
                return (grown, GrowthModel.BuildOutline(grown, settings));
            }, run.Token);

            if (_growRun != run)
                return;
            _lastCrystal = (conditions, crystal);
            _growShown = (settings, outline);
            _growView = outline;
            _growCaption = crystal.IsFinished && crystal.Progress >= 1
                ? FormattableString.Invariant($"Grown in {crystal.Steps:N0} steps")
                : FormattableString.Invariant($"Stopped after {crystal.Steps:N0} steps");
            DescribeGrowth(settings, crystal);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception exception)
        {
            if (_growRun != run)
                return;
            _growView = null;
            _growCaption = string.Empty;
            StatusText.Text = exception.Message;
        }

        if (Mode == DesignMethod.Grow)
            ShowActive();
    }

    private void ShowGrowFrame(CancellationTokenSource run, Outline preview, GrownCrystal frame)
    {
        if (_growRun != run || run.IsCancellationRequested)
            return;
        _growView = preview;
        _growCaption = FormattableString.Invariant($"Growing… {frame.Progress * 100:0}%");
        if (Mode == DesignMethod.Grow)
            ShowActive();
    }

    private void DescribeGrowth(GrowthSettings settings, GrownCrystal crystal)
    {
        string cell = GrowthModel.CellSizeMm(settings).ToString("0.00", CultureInfo.InvariantCulture);
        string feature = settings.MinFeature.ToString("0.00", CultureInfo.InvariantCulture);
        _growHint = $"One cell is about {cell} mm at this size. Thinner parts are thickened to {feature} mm and narrower gaps are closed.";
        _growHintWarns = false;
        if (crystal.Progress < 1)
        {
            _growHint = "The air was too dry or melting too strong for the crystal to finish, so this is how far it got. Raise humidity or lower freezing and melting. " + _growHint;
            _growHintWarns = true;
        }

        if (settings.Thickness < 0.8)
        {
            _growHint += " Thickness under 0.8 mm is easy to break.";
            _growHintWarns = true;
        }
    }

    private void UpdateConstructFieldStates()
    {
        bool branches = _construct.BranchRowCount > 0;
        LevelsField.IsValueEnabled = branches;
        BranchLengthField.IsValueEnabled = branches;
        BranchWidthField.IsValueEnabled = branches;
        BranchTaperField.IsValueEnabled = branches;
        ChildScaleField.IsValueEnabled = branches && _construct.LevelCount >= 2;
        LaceField.IsValueEnabled = branches;
    }

    private void UpdateGrowFieldStates()
    {
        // An air the crystal never reaches has no effect, so its sliders dim.
        bool second = _grow.AirChangeCount >= 1;
        bool third = _grow.AirChangeCount >= 2;
        ChangeSpanField.IsValueEnabled = second;
        SecondAtField.IsValueEnabled = second;
        SecondHumidityField.IsValueEnabled = second;
        SecondFacetingField.IsValueEnabled = second;
        ThirdAtField.IsValueEnabled = third;
        ThirdHumidityField.IsValueEnabled = third;
        ThirdFacetingField.IsValueEnabled = third;
    }

    private string DescribeFeature(double millimeters)
    {
        string size = millimeters.ToString("0.00", CultureInfo.InvariantCulture);
        string gap = _construct.MinFeature.ToString("0.00", CultureInfo.InvariantCulture);
        string text = $"Narrowest bar is about {size} mm; gaps are at least {gap} mm.";
        if (millimeters < 0.45)
            text += " A 0.4 mm nozzle will likely skip it.";
        else if (millimeters < 0.8)
            text += " A tuned 0.4 mm nozzle can print it; resin holds it more easily.";
        if (_construct.Thickness < 0.8)
            text += " Thickness under 0.8 mm is easy to break.";
        return text;
    }

    private void OnRandomize(object sender, RoutedEventArgs e)
    {
        int locked;
        if (Mode == DesignMethod.Construct)
        {
            var options = ConstructLocks();
            _construct.RandomizeShape(options: options);
            locked = CountConstructLocks(options);
        }
        else
        {
            var options = GrowLocks();
            _grow.RandomizeShape(options: options);
            locked = options.Count;
        }

        StatusText.Text = locked == 0
            ? "New pattern. Every value was randomized."
            : $"New pattern. {locked} locked {(locked == 1 ? "value was" : "values were")} kept.";
    }

    private RandomizeOptions ConstructLocks() => new()
    {
        LockDiameter = DiameterField.IsLocked,
        LockThickness = ThicknessField.IsLocked,
        LockMinFeature = MinFeatureField.IsLocked,
        LockHubSize = HubField.IsLocked,
        LockArmWidth = ArmWidthField.IsLocked,
        LockArmTaper = ArmTaperField.IsLocked,
        LockLevels = LevelsField.IsLocked,
        LockBranchRows = BranchRowsField.IsLocked,
        LockBranchLength = BranchLengthField.IsLocked,
        LockBranchWidth = BranchWidthField.IsLocked,
        LockBranchTaper = BranchTaperField.IsLocked,
        LockChildScale = ChildScaleField.IsLocked,
        LockCenterPlate = CenterPlateField.IsLocked,
        LockLace = LaceField.IsLocked,
        LockVariation = VariationField.IsLocked,
        LockSeed = ConstructSeed.IsLocked,
    };

    private GrowthRandomizeOptions GrowLocks() => new()
    {
        LockDiameter = GrowDiameterField.IsLocked,
        LockThickness = GrowThicknessField.IsLocked,
        LockMinFeature = GrowMinFeatureField.IsLocked,
        LockResolution = ResolutionField.IsLocked,
        LockHumidity = HumidityField.IsLocked,
        LockFaceting = FacetingField.IsLocked,
        LockAirChanges = AirChangesField.IsLocked,
        LockSecondAt = SecondAtField.IsLocked,
        LockSecondHumidity = SecondHumidityField.IsLocked,
        LockSecondFaceting = SecondFacetingField.IsLocked,
        LockThirdAt = ThirdAtField.IsLocked,
        LockThirdHumidity = ThirdHumidityField.IsLocked,
        LockThirdFaceting = ThirdFacetingField.IsLocked,
        LockChangeSpan = ChangeSpanField.IsLocked,
        LockNotchFill = NotchFillField.IsLocked,
        LockNotchDryness = NotchDrynessField.IsLocked,
        LockFreezing = FreezingField.IsLocked,
        LockSurfaceMelting = SurfaceMeltingField.IsLocked,
        LockIceMelting = IceMeltingField.IsLocked,
        LockNoise = NoiseField.IsLocked,
        LockSeed = GrowSeed.IsLocked,
    };

    private static int CountConstructLocks(RandomizeOptions options)
    {
        bool[] flags =
        [
            options.LockDiameter,
            options.LockThickness,
            options.LockMinFeature,
            options.LockHubSize,
            options.LockArmWidth,
            options.LockArmTaper,
            options.LockLevels,
            options.LockBranchRows,
            options.LockBranchLength,
            options.LockBranchWidth,
            options.LockBranchTaper,
            options.LockChildScale,
            options.LockCenterPlate,
            options.LockLace,
            options.LockVariation,
            options.LockSeed,
        ];
        return flags.Count(flag => flag);
    }

    private void OnReset(object sender, RoutedEventArgs e)
    {
        if (Mode == DesignMethod.Construct)
            _construct.ResetToDefaults();
        else
            _grow.ResetToDefaults();
        StatusText.Text = "Values restored to their defaults. Locks were left as they are.";
    }

    private void OnConstructSeedShuffled(object? sender, bool changed)
    {
        StatusText.Text = !changed ? "Seed is locked, so Shuffle left it alone."
            : _construct.Variation <= 0 ? "Seed updated. Raise variation above zero to let the seed change the pattern."
            : $"Seed {_construct.Seed.ToString(CultureInfo.InvariantCulture)}.";
    }

    private void OnGrowSeedShuffled(object? sender, bool changed)
    {
        StatusText.Text = !changed ? "Seed is locked, so Shuffle left it alone."
            : _grow.Noise <= 0 ? "Seed updated. Raise noise above zero to let the seed change the crystal."
            : $"Seed {_grow.Seed.ToString(CultureInfo.InvariantCulture)}.";
    }

    private async void OnExport(object sender, RoutedEventArgs e)
    {
        if (_exporting)
            return;

        // Export the exact outline on screen.
        double diameter, thickness;
        string header, name;
        Func<Mesh3D> build;
        if (Mode == DesignMethod.Construct)
        {
            // If the last rebuild failed, build again so its error is shown.
            var snapshot = _constructShown?.Settings ?? _construct.Clone();
            var outline = _constructShown?.Outline;
            diameter = snapshot.Diameter;
            thickness = snapshot.Thickness;
            header = StlWriter.HeaderFor(snapshot);
            name = FormattableString.Invariant($"snowflake_{diameter:0.#}mm_{thickness:0.##}mm_seed{snapshot.Seed}.stl");
            build = () => SnowflakeModel.BuildMesh(outline ?? SnowflakeModel.BuildOutline(snapshot), snapshot);
        }
        else
        {
            if (_growShown is not { } shown)
            {
                StatusText.Text = "The crystal is still growing. Export when it has finished.";
                return;
            }

            diameter = shown.Settings.Diameter;
            thickness = shown.Settings.Thickness;
            header = StlWriter.HeaderFor(shown.Settings);
            name = FormattableString.Invariant($"grown_snowflake_{diameter:0.#}mm_{thickness:0.##}mm.stl");
            build = () => GrowthModel.BuildMesh(shown.Outline, shown.Settings);
        }

        var dialog = new SaveFileDialog
        {
            Filter = "STL mesh (*.stl)|*.stl",
            DefaultExt = ".stl",
            AddExtension = true,
            OverwritePrompt = true,
            Title = FormattableString.Invariant($"Export STL — {diameter:0.0} mm across, {thickness:0.00} mm thick"),
            FileName = name,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };

        if (dialog.ShowDialog(this) != true)
            return;

        _exporting = true;
        ExportButton.IsEnabled = false;
        string previousStatus = StatusText.Text;
        StatusText.Text = "Exporting…";
        string path = dialog.FileName;
        try
        {
            int triangles = await Task.Run(() =>
            {
                var mesh = build();
                File.WriteAllBytes(path, StlWriter.ToBytes(mesh, header));
                return mesh.Triangles.Length;
            });

            StatusText.Text = FormattableString.Invariant(
                $"Exported {triangles:N0} triangles to {Path.GetFileName(path)}. {diameter:0.0} mm across, {thickness:0.00} mm thick.");
        }
        catch (Exception exception)
        {
            StatusText.Text = previousStatus;
            MessageBox.Show(this, exception.Message, "Export STL", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _exporting = false;
            ExportButton.IsEnabled = true;
        }
    }

    private void OnSaveDesign(object sender, RoutedEventArgs e)
    {
        // A seed typed but not yet confirmed with Enter should still be saved.
        ConstructSeed.Commit();
        GrowSeed.Commit();

        bool grown = Mode == DesignMethod.Grow;
        var dialog = new SaveFileDialog
        {
            Filter = SnowflakeFile.DialogFilter,
            DefaultExt = SnowflakeFile.Extension,
            AddExtension = true,
            OverwritePrompt = true,
            Title = grown ? "Save grown snowflake design" : "Save snowflake design",
            FileName = grown
                ? FormattableString.Invariant($"grown_snowflake{SnowflakeFile.Extension}")
                : FormattableString.Invariant($"snowflake_seed{_construct.Seed}{SnowflakeFile.Extension}"),
            InitialDirectory = _designFolder,
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            if (grown)
                SnowflakeFile.Save(dialog.FileName, _grow);
            else
                SnowflakeFile.Save(dialog.FileName, _construct);
            _designFolder = Path.GetDirectoryName(dialog.FileName) ?? _designFolder;
            StatusText.Text = $"Saved the design to {Path.GetFileName(dialog.FileName)}.";
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, exception.Message, "Save design", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnLoadDesign(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = SnowflakeFile.DialogFilter,
            DefaultExt = SnowflakeFile.Extension,
            Title = "Load snowflake design",
            InitialDirectory = _designFolder,
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            // A design opens in the tab of the method that made it.
            var design = SnowflakeFile.Open(dialog.FileName);
            if (design.Grow is { } grow)
            {
                _grow.CopyFrom(grow);
                ModeTabs.SelectedIndex = 1;
            }
            else if (design.Construct is { } construct)
            {
                _construct.CopyFrom(construct);
                ModeTabs.SelectedIndex = 0;
            }

            _designFolder = Path.GetDirectoryName(dialog.FileName) ?? _designFolder;
            string tab = design.Method == DesignMethod.Grow ? "Grow" : "Construct";
            StatusText.Text = $"Loaded {Path.GetFileName(dialog.FileName)} into the {tab} tab. Locks were left as they are.";
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, exception.Message, "Load design", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control)
            return;

        if (e.Key == Key.S)
        {
            OnSaveDesign(this, e);
            e.Handled = true;
        }
        else if (e.Key == Key.O)
        {
            OnLoadDesign(this, e);
            e.Handled = true;
        }
        else if (e.Key == Key.E)
        {
            OnExport(this, e);
            e.Handled = true;
        }
        else if (e.Key == Key.R)
        {
            OnRandomize(this, e);
            e.Handled = true;
        }
    }
}
