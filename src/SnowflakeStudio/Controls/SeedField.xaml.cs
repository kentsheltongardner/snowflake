using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace SnowflakeStudio.Controls;

/// <summary>A seed box with Shuffle and a lock. Typed seeds apply on Enter or when focus leaves.</summary>
public partial class SeedField : UserControl
{
    public static readonly DependencyProperty SeedProperty = DependencyProperty.Register(
        nameof(Seed),
        typeof(int),
        typeof(SeedField),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSeedChanged));

    public static readonly DependencyProperty IsLockedProperty = DependencyProperty.Register(
        nameof(IsLocked),
        typeof(bool),
        typeof(SeedField),
        new PropertyMetadata(false));

    public static readonly DependencyProperty ShuffleToolTipProperty = DependencyProperty.Register(
        nameof(ShuffleToolTip),
        typeof(string),
        typeof(SeedField),
        new PropertyMetadata("Pick a new seed."));

    private bool _editing;

    public SeedField()
    {
        InitializeComponent();
        Loaded += (_, _) => WriteText();
    }

    /// <summary>Raised after Shuffle, with whether the seed actually changed.</summary>
    public event EventHandler<bool>? Shuffled;

    public int Seed
    {
        get => (int)GetValue(SeedProperty);
        set => SetValue(SeedProperty, value);
    }

    public bool IsLocked
    {
        get => (bool)GetValue(IsLockedProperty);
        set => SetValue(IsLockedProperty, value);
    }

    public string ShuffleToolTip
    {
        get => (string)GetValue(ShuffleToolTipProperty);
        set => SetValue(ShuffleToolTipProperty, value);
    }

    /// <summary>Applies a seed that was typed but not yet confirmed, so Save writes what is on screen.</summary>
    public void Commit()
    {
        if (_editing)
            CommitText();
    }

    private static void OnSeedChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is SeedField field && !field._editing)
            field.WriteText();
    }

    private void WriteText()
    {
        SeedBox.Text = Seed.ToString(CultureInfo.InvariantCulture);
        SeedBox.ClearValue(BorderBrushProperty);
    }

    private void CommitText()
    {
        if (int.TryParse(SeedBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed))
            Seed = seed;
        _editing = false;
        WriteText();
    }

    private void OnShuffle(object sender, RoutedEventArgs e)
    {
        if (IsLocked)
        {
            Shuffled?.Invoke(this, false);
            return;
        }

        _editing = false;
        Seed = Random.Shared.Next(0, 1_000_000);
        Shuffled?.Invoke(this, true);
    }

    private void OnSeedGotFocus(object sender, RoutedEventArgs e)
    {
        _editing = true;
        SeedBox.Dispatcher.BeginInvoke(SeedBox.SelectAll);
    }

    private void OnSeedLostFocus(object sender, RoutedEventArgs e) => CommitText();

    private void OnSeedKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitText();
            Keyboard.ClearFocus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            _editing = false;
            WriteText();
            Keyboard.ClearFocus();
            e.Handled = true;
        }
    }
}
