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
            var polygons = SnowflakeBuilder.Build(_settings);
            Viewport.Show(polygons, _settings.Seed);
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
        LevelsField.IsEnabled = branches;
        BranchLengthField.IsEnabled = branches;
        BranchAngleField.IsEnabled = branches;
        BranchWidthField.IsEnabled = branches;
        BranchTaperField.IsEnabled = branches;
        ChildScaleField.IsEnabled = branches && _settings.LevelCount >= 2;
    }

    private string DescribeFeature(double millimeters)
    {
        string size = millimeters.ToString("0.00", CultureInfo.InvariantCulture);
        string text = $"Narrowest stem is about {size} mm.";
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
        double diameter = _settings.Diameter;
        double thickness = _settings.Thickness;
        int symmetry = _settings.SymmetryCount;
        _settings.RandomizeShape();
        StatusText.Text = $"New pattern. Print size stayed at {diameter.ToString("0.0", CultureInfo.InvariantCulture)} mm by {thickness.ToString("0.00", CultureInfo.InvariantCulture)} mm, with {symmetry} arms.";
    }

    private void OnReset(object sender, RoutedEventArgs e)
    {
        _settings.ResetToDefaults();
        StatusText.Text = "Controls restored to their defaults.";
    }

    private void OnShuffleSeed(object sender, RoutedEventArgs e)
    {
        _settings.Seed = Random.Shared.Next(0, 1_000_000);
        StatusText.Text = _settings.Variation <= 0
            ? "Seed updated. Raise variation above zero to let the seed change the pattern."
            : $"Seed {_settings.Seed.ToString(CultureInfo.InvariantCulture)}.";
    }

    private async void OnExport(object sender, RoutedEventArgs e)
    {
        if (_exporting)
            return;

        var snapshot = _settings.Clone();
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
                var mesh = SnowflakeModel.BuildMesh(snapshot);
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

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control)
            return;

        if (e.Key == Key.E)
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
