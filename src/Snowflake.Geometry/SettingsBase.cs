using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Snowflake.Geometry;

/// <summary>
/// Change tracking shared by the Construct and Grow settings: clamped setters, property
/// notifications for binding, and one <see cref="Changed"/> event per edit or per batch.
/// </summary>
public abstract class SettingsBase : INotifyPropertyChanged
{
    private int _batch;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Fires once after a single edit, or once at the end of a batch such as Randomize.</summary>
    public event EventHandler? Changed;

    public void BeginUpdate() => _batch++;

    public void EndUpdate()
    {
        if (_batch == 0)
            return;
        _batch--;
        if (_batch == 0)
            Changed?.Invoke(this, EventArgs.Empty);
    }

    protected static double Lerp(Random random, double min, double max) => min + (max - min) * random.NextDouble();

    /// <summary>A value spread evenly on a logarithmic scale, for rates that span orders of magnitude.</summary>
    protected static double LogLerp(Random random, double min, double max)
        => Math.Exp(Math.Log(min) + (Math.Log(max) - Math.Log(min)) * random.NextDouble());

    protected bool Set(ref double field, double value, double min, double max, double step = 0, [CallerMemberName] string? name = null)
    {
        if (!double.IsFinite(value))
            return false;

        double snapped = Math.Clamp(value, min, max);
        if (step > 0)
            snapped = Math.Clamp(Math.Round(snapped / step) * step, min, max);

        if (field.Equals(snapped))
            return false;

        field = snapped;
        Notify(name);
        return true;
    }

    protected bool Set(ref int field, int value, int min, int max, [CallerMemberName] string? name = null)
    {
        int clamped = Math.Clamp(value, min, max);
        if (field == clamped)
            return false;
        field = clamped;
        Notify(name);
        return true;
    }

    protected void Notify([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        if (_batch == 0)
            Changed?.Invoke(this, EventArgs.Empty);
    }
}
