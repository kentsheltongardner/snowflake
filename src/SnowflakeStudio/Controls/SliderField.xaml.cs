using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SnowflakeStudio.Controls;

public partial class SliderField : UserControl
{
    private static readonly SolidColorBrush ErrorBrush;

    private bool _editing;
    private bool _syncingSlider;

    static SliderField()
    {
        ErrorBrush = new SolidColorBrush(Color.FromRgb(224, 122, 122));
        ErrorBrush.Freeze();
    }

    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label),
        typeof(string),
        typeof(SliderField),
        new PropertyMetadata(string.Empty, OnLabelChanged));

    public static readonly DependencyProperty SuffixProperty = DependencyProperty.Register(
        nameof(Suffix),
        typeof(string),
        typeof(SliderField),
        new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty FormatProperty = DependencyProperty.Register(
        nameof(Format),
        typeof(string),
        typeof(SliderField),
        new PropertyMetadata("0.00", OnValueChanged));

    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(
        nameof(Minimum),
        typeof(double),
        typeof(SliderField),
        new PropertyMetadata(0.0, OnRangeChanged));

    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum),
        typeof(double),
        typeof(SliderField),
        new PropertyMetadata(100.0, OnRangeChanged));

    public static readonly DependencyProperty TickProperty = DependencyProperty.Register(
        nameof(Tick),
        typeof(double),
        typeof(SliderField),
        new PropertyMetadata(0.0, OnRangeChanged));

    /// <summary>Spreads the slider evenly over orders of magnitude, for rates such as 0.001 to 0.1.</summary>
    public static readonly DependencyProperty IsLogarithmicProperty = DependencyProperty.Register(
        nameof(IsLogarithmic),
        typeof(bool),
        typeof(SliderField),
        new PropertyMetadata(false, OnRangeChanged));

    public static readonly DependencyProperty IsLockedProperty = DependencyProperty.Register(
        nameof(IsLocked),
        typeof(bool),
        typeof(SliderField),
        new PropertyMetadata(false));

    public static readonly DependencyProperty IsValueEnabledProperty = DependencyProperty.Register(
        nameof(IsValueEnabled),
        typeof(bool),
        typeof(SliderField),
        new PropertyMetadata(true, OnValueEnabledChanged));

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value),
        typeof(double),
        typeof(SliderField),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

    public SliderField()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            ConfigureSlider();
            WriteText();
            ApplyValueEnabled();
        };
    }

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string Suffix
    {
        get => (string)GetValue(SuffixProperty);
        set => SetValue(SuffixProperty, value);
    }

    public string Format
    {
        get => (string)GetValue(FormatProperty);
        set => SetValue(FormatProperty, value);
    }

    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public double Tick
    {
        get => (double)GetValue(TickProperty);
        set => SetValue(TickProperty, value);
    }

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public bool IsLogarithmic
    {
        get => (bool)GetValue(IsLogarithmicProperty);
        set => SetValue(IsLogarithmicProperty, value);
    }

    public bool IsLocked
    {
        get => (bool)GetValue(IsLockedProperty);
        set => SetValue(IsLockedProperty, value);
    }

    public bool IsValueEnabled
    {
        get => (bool)GetValue(IsValueEnabledProperty);
        set => SetValue(IsValueEnabledProperty, value);
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!IsEnabled || !IsValueEnabled)
            return;

        int notches = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift ? 5 : 1;
        if (IsLogarithmic)
        {
            double ratio = Math.Pow(Maximum / Minimum, notches / 80.0);
            Value = Math.Clamp(Math.Sign(e.Delta) > 0 ? Value * ratio : Value / ratio, Minimum, Maximum);
        }
        else
        {
            double span = Math.Max(Maximum - Minimum, 0.0001);
            double step = (Tick > 0 ? Tick : span / 80.0) * notches;
            Value = Math.Clamp(Value + Math.Sign(e.Delta) * step, Minimum, Maximum);
        }
        e.Handled = true;
    }

    private static void OnLabelChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is SliderField field)
            AutomationProperties.SetName(field, args.NewValue as string ?? string.Empty);
    }

    private static void OnValueChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is not SliderField field)
            return;
        field.SyncSlider();
        if (!field._editing)
            field.WriteText();
    }

    private static void OnRangeChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is SliderField field)
            field.ConfigureSlider();
    }

    private static void OnValueEnabledChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is SliderField field)
            field.ApplyValueEnabled();
    }

    private void ApplyValueEnabled()
    {
        if (ValueSlider == null || NumberBox == null)
            return;

        ValueSlider.IsEnabled = IsValueEnabled;
        NumberBox.IsEnabled = IsValueEnabled;
        ValueSlider.Opacity = IsValueEnabled ? 1 : 0.4;
        NumberBox.Opacity = IsValueEnabled ? 1 : 0.4;
    }

    private void ConfigureSlider()
    {
        if (ValueSlider == null)
            return;

        bool snaps = Tick > 0 && !IsLogarithmic;
        _syncingSlider = true;
        ValueSlider.Minimum = ToSlider(Minimum);
        ValueSlider.Maximum = ToSlider(Maximum);
        _syncingSlider = false;
        double span = Math.Max(ValueSlider.Maximum - ValueSlider.Minimum, snaps ? Tick : 1e-9);
        ValueSlider.TickFrequency = snaps ? Tick : span / 1000.0;
        ValueSlider.IsSnapToTickEnabled = snaps;
        ValueSlider.SmallChange = snaps ? Tick : span / 100.0;
        ValueSlider.LargeChange = snaps ? Tick * 2 : span / 10.0;
        SyncSlider();
    }

    /// <summary>Slider position for a value: the value itself, or its logarithm.</summary>
    private double ToSlider(double value) => IsLogarithmic ? Math.Log(Math.Max(value, 1e-12)) : value;

    private double FromSlider(double position) => IsLogarithmic ? Math.Exp(position) : position;

    private void SyncSlider()
    {
        if (ValueSlider == null)
            return;
        _syncingSlider = true;
        ValueSlider.Value = ToSlider(Value);
        _syncingSlider = false;
    }

    private void OnSliderValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncingSlider)
            return;
        double value = FromSlider(e.NewValue);
        if (Tick > 0)
            value = Math.Round(value / Tick) * Tick;
        Value = Math.Clamp(value, Minimum, Maximum);
    }

    private void WriteText()
    {
        if (NumberBox == null)
            return;

        string format = string.IsNullOrWhiteSpace(Format) ? "0.##" : Format;
        NumberBox.Text = Value.ToString(format, CultureInfo.InvariantCulture);
        NumberBox.ClearValue(BorderBrushProperty);
    }

    private void CommitText()
    {
        if (!double.TryParse(NumberBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
        {
            NumberBox.BorderBrush = ErrorBrush;
            WriteText();
            return;
        }

        if (Tick > 0)
            parsed = Math.Round(parsed / Tick) * Tick;
        Value = Math.Clamp(parsed, Minimum, Maximum);
        NumberBox.ClearValue(BorderBrushProperty);
        WriteText();
    }

    private void OnNumberGotFocus(object sender, RoutedEventArgs e)
    {
        _editing = true;
        NumberBox.Dispatcher.BeginInvoke(NumberBox.SelectAll);
    }

    private void OnNumberLostFocus(object sender, RoutedEventArgs e)
    {
        _editing = false;
        CommitText();
    }

    private void OnNumberKeyDown(object sender, KeyEventArgs e)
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
