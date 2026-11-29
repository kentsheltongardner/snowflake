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

        double span = Math.Max(Maximum - Minimum, 0.0001);
        double step = Tick > 0 ? Tick : span / 80.0;
        if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
            step *= 5;

        Value = Math.Clamp(Value + Math.Sign(e.Delta) * step, Minimum, Maximum);
        e.Handled = true;
    }

    private static void OnLabelChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is SliderField field)
            AutomationProperties.SetName(field, args.NewValue as string ?? string.Empty);
    }

    private static void OnValueChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is SliderField field && !field._editing)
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

        double span = Math.Max(Maximum - Minimum, Tick > 0 ? Tick : 1);
        ValueSlider.TickFrequency = Tick > 0 ? Tick : 0.001;
        ValueSlider.IsSnapToTickEnabled = Tick > 0;
        ValueSlider.SmallChange = Tick > 0 ? Tick : span / 100.0;
        ValueSlider.LargeChange = Tick > 0 ? Tick * 2 : span / 10.0;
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
