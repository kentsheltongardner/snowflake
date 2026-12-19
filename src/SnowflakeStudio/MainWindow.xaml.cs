using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Snowflake.Geometry;

namespace SnowflakeStudio;

public partial class MainWindow : Window
{
    private static readonly SolidColorBrush MutedBrush;
    private static readonly SolidColorBrush WarnBrush;

    private readonly SnowflakeSettings _settings;

    /// <summary>The outline on screen and a copy of the settings it was built from. Export extrudes this.</summary>
    private (SnowflakeSettings Settings, Outline Outline)? _shown;
    private string _designFolder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    private bool _seedEditing;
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
        _settings = SnowflakeSettings.CreateDefault();
        DataContext = _settings;
        InitializeComponent();
        _settings.Changed += (_, _) => Rebuild();
        _settings.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(SnowflakeSettings.Seed))
                SyncSeedBox();
        };
        SyncSeedBox();
        Rebuild();
    }

    private void Rebuild()
    {
        try
        {
            _shown = null;
            var outline = SnowflakeModel.BuildOutline(_settings);
            _shown = (_settings.Clone(), outline);
            Viewport.Show(outline, _settings.Seed);
            double feature = SnowflakeBuilder.ApproximateThinnestFeatureMm(_settings);
            FeatureHint.Text = DescribeFeature(feature);
            FeatureHint.Foreground = feature < 0.6 || _settings.Thickness < 0.8 ? WarnBrush : MutedBrush;
            UpdateFieldStates();
        }
        catch (Exception exception)
        {
            StatusText.Text = exception.Message;
        }
    }

    private void UpdateFieldStates()
    {
        bool branches = _settings.BranchRowCount > 0;
        LevelsField.IsValueEnabled = branches;
        BranchLengthField.IsValueEnabled = branches;
        BranchWidthField.IsValueEnabled = branches;
        BranchTaperField.IsValueEnabled = branches;
        ChildScaleField.IsValueEnabled = branches && _settings.LevelCount >= 2;
        LaceField.IsValueEnabled = branches;
    }

    private string DescribeFeature(double millimeters)
    {
        string size = millimeters.ToString("0.00", CultureInfo.InvariantCulture);
        string gap = _settings.MinFeature.ToString("0.00", CultureInfo.InvariantCulture);
        string text = $"Narrowest bar is about {size} mm; gaps are at least {gap} mm.";
        if (millimeters < 0.45)
            text += " A 0.4 mm nozzle will likely skip it.";
        else if (millimeters < 0.8)
            text += " A tuned 0.4 mm nozzle can print it; resin holds it more easily.";
        if (_settings.Thickness < 0.8)
            text += " Thickness under 0.8 mm is easy to break.";
        return text;
    }

    private void OnRandomize(object sender, RoutedEventArgs e)
    {
        var options = CurrentLocks();
        _settings.RandomizeShape(options: options);
        int locked = CountLocks(options);
        StatusText.Text = locked == 0
            ? "New pattern. Every value was randomized."
            : $"New pattern. {locked} locked {(locked == 1 ? "value was" : "values were")} kept.";
    }

    private RandomizeOptions CurrentLocks() => new()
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
        LockSeed = SeedLock.IsChecked == true,
    };

    private static int CountLocks(RandomizeOptions options)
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
        int count = 0;
        foreach (bool flag in flags)
        {
            if (flag)
                count++;
        }

        return count;
    }

    private void OnReset(object sender, RoutedEventArgs e)
    {
        _settings.ResetToDefaults();
        StatusText.Text = "Values restored to their defaults. Locks were left as they are.";
    }

    private void OnShuffleSeed(object sender, RoutedEventArgs e)
    {
        if (SeedLock.IsChecked == true)
        {
            StatusText.Text = "Seed is locked, so Shuffle left it alone.";
            return;
        }

        _settings.Seed = Random.Shared.Next(0, 1_000_000);
        StatusText.Text = _settings.Variation <= 0
            ? "Seed updated. Raise variation above zero to let the seed change the pattern."
            : $"Seed {_settings.Seed.ToString(CultureInfo.InvariantCulture)}.";
    }

    private async void OnExport(object sender, RoutedEventArgs e)
    {
        if (_exporting)
            return;

        // Export the exact outline on screen. If the last rebuild failed, build again so its error is shown.
        var shown = _shown;
        var snapshot = shown?.Settings ?? _settings.Clone();
        var outline = shown?.Outline;
        var dialog = new SaveFileDialog
        {
            Filter = "STL mesh (*.stl)|*.stl",
            DefaultExt = ".stl",
            AddExtension = true,
            OverwritePrompt = true,
            Title = FormattableString.Invariant($"Export STL — {snapshot.Diameter:0.0} mm across, {snapshot.Thickness:0.00} mm thick"),
            FileName = FormattableString.Invariant($"snowflake_{snapshot.Diameter:0.#}mm_{snapshot.Thickness:0.##}mm_seed{snapshot.Seed}.stl"),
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
                var mesh = SnowflakeModel.BuildMesh(outline ?? SnowflakeModel.BuildOutline(snapshot), snapshot);
                var bytes = StlWriter.ToBytes(mesh, StlWriter.HeaderFor(snapshot));
                File.WriteAllBytes(path, bytes);
                return mesh.Triangles.Length;
            });

            StatusText.Text = FormattableString.Invariant(
                $"Exported {triangles:N0} triangles to {Path.GetFileName(path)}. {snapshot.Diameter:0.0} mm across, {snapshot.Thickness:0.00} mm thick.");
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
        // A seed typed but not yet committed with Enter should still be saved.
        if (_seedEditing)
            CommitSeed();

        var dialog = new SaveFileDialog
        {
            Filter = SnowflakeFile.DialogFilter,
            DefaultExt = SnowflakeFile.Extension,
            AddExtension = true,
            OverwritePrompt = true,
            Title = "Save snowflake design",
            FileName = FormattableString.Invariant($"snowflake_seed{_settings.Seed}{SnowflakeFile.Extension}"),
            InitialDirectory = _designFolder,
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            SnowflakeFile.Save(dialog.FileName, _settings);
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
            var loaded = SnowflakeFile.Load(dialog.FileName);
            _seedEditing = false;
            _settings.CopyFrom(loaded);
            SyncSeedBox();
            _designFolder = Path.GetDirectoryName(dialog.FileName) ?? _designFolder;
            StatusText.Text = $"Loaded {Path.GetFileName(dialog.FileName)}. Locks were left as they are.";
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

    private void SyncSeedBox()
    {
        if (_seedEditing || SeedBox == null)
            return;
        SeedBox.Text = _settings.Seed.ToString(CultureInfo.InvariantCulture);
        SeedBox.ClearValue(BorderBrushProperty);
    }

    private void CommitSeed()
    {
        if (int.TryParse(SeedBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed))
            _settings.Seed = seed;
        _seedEditing = false;
        SyncSeedBox();
    }

    private void OnSeedGotFocus(object sender, RoutedEventArgs e)
    {
        _seedEditing = true;
        SeedBox.Dispatcher.BeginInvoke(SeedBox.SelectAll);
    }

    private void OnSeedLostFocus(object sender, RoutedEventArgs e)
    {
        _seedEditing = false;
        CommitSeed();
    }

    private void OnSeedKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitSeed();
            Keyboard.ClearFocus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            _seedEditing = false;
            SyncSeedBox();
            Keyboard.ClearFocus();
            e.Handled = true;
        }
    }
}
