using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Snowflake.Geometry;

namespace SnowflakeStudio.Views;

/// <summary>
/// Plan view of the flake, fitted so the pattern fills the pane.
/// Diameter and thickness are export settings and do not affect this view.
/// </summary>
public sealed class SnowflakeView : FrameworkElement
{
    private static readonly Brush BackgroundBrush;
    private static readonly Brush FaceBrush;
    private static readonly Brush MutedBrush;
    private static readonly Typeface CaptionFace = new("Segoe UI");

    private readonly (double X, double Y, double Radius, Brush Brush)[] _stars;
    private Outline? _outline;
    private string _caption = string.Empty;

    static SnowflakeView()
    {
        var background = new RadialGradientBrush
        {
            GradientOrigin = new Point(0.5, 0.42),
            Center = new Point(0.5, 0.48),
            RadiusX = 0.85,
            RadiusY = 0.85,
            GradientStops = new GradientStopCollection
            {
                new(Color.FromRgb(20, 46, 66), 0),
                new(Color.FromRgb(8, 16, 24), 1),
            },
        };
        background.Freeze();
        BackgroundBrush = background;

        var face = new RadialGradientBrush
        {
            GradientOrigin = new Point(0.38, 0.32),
            Center = new Point(0.46, 0.42),
            RadiusX = 0.75,
            RadiusY = 0.75,
            GradientStops = new GradientStopCollection
            {
                new(Color.FromRgb(255, 255, 255), 0),
                new(Color.FromRgb(226, 243, 250), 0.55),
                new(Color.FromRgb(176, 214, 230), 1),
            },
        };
        face.Freeze();
        FaceBrush = face;

        var muted = new SolidColorBrush(Color.FromRgb(147, 174, 192));
        muted.Freeze();
        MutedBrush = muted;
    }

    public SnowflakeView()
    {
        SnapsToDevicePixels = false;
        UseLayoutRounding = false;
        var random = new Random(11);
        _stars = new (double X, double Y, double Radius, Brush Brush)[64];
        for (int i = 0; i < _stars.Length; i++)
        {
            var brush = new SolidColorBrush(Color.FromArgb((byte)random.Next(50, 200), 232, 244, 250));
            brush.Freeze();
            _stars[i] = (
                random.NextDouble(),
                random.NextDouble(),
                random.NextDouble() < 0.8 ? random.NextDouble() * 1.05 + 0.35 : random.NextDouble() * 1.5 + 0.9,
                brush);
        }
    }

    /// <summary>Draws <paramref name="outline"/>, the same merged shape that export extrudes.</summary>
    /// <param name="caption">Short text for the top-right corner, such as the seed or growth progress.</param>
    public void Show(Outline? outline, string caption)
    {
        _outline = outline;
        _caption = caption ?? string.Empty;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext context)
    {
        base.OnRender(context);
        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 2 || height < 2)
            return;

        context.DrawRectangle(BackgroundBrush, null, new Rect(0, 0, width, height));
        foreach (var star in _stars)
            context.DrawEllipse(star.Brush, null, new Point(star.X * width, star.Y * height), star.Radius, star.Radius);

        var caption = Format(_caption, 12.5, MutedBrush);
        context.DrawText(caption, new Point(width - caption.Width - 16, 14));

        if (_outline == null || _outline.IsEmpty)
            return;

        // The pattern is normalized to a radius of 1. Fit that circle into the pane.
        const double margin = 28;
        double radiusPx = Math.Max(1, Math.Min(width, height) / 2.0 - margin);
        double cx = width / 2.0;
        double cy = height / 2.0;
        context.DrawGeometry(FaceBrush, null, BuildGeometry(_outline, cx, cy, radiusPx));
    }

    /// <summary>Outer loops wind one way and holes the other, so the nonzero rule leaves the holes open.</summary>
    private static StreamGeometry BuildGeometry(Outline outline, double cx, double cy, double radiusPx)
    {
        var geometry = new StreamGeometry { FillRule = FillRule.Nonzero };
        using (var sink = geometry.Open())
        {
            foreach (var polygon in outline.Contours)
            {
                var points = polygon.Points;
                if (points.Length < 3)
                    continue;

                sink.BeginFigure(Map(points[0], cx, cy, radiusPx), isFilled: true, isClosed: true);
                if (points.Length == 3)
                {
                    sink.LineTo(Map(points[1], cx, cy, radiusPx), isStroked: false, isSmoothJoin: true);
                    sink.LineTo(Map(points[2], cx, cy, radiusPx), isStroked: false, isSmoothJoin: true);
                    continue;
                }

                var rest = new Point[points.Length - 1];
                for (int i = 1; i < points.Length; i++)
                    rest[i - 1] = Map(points[i], cx, cy, radiusPx);
                sink.PolyLineTo(rest, isStroked: false, isSmoothJoin: true);
            }
        }

        geometry.Freeze();
        return geometry;
    }

    private static Point Map(Vec2 point, double cx, double cy, double scale)
        => new(cx + point.X * scale, cy - point.Y * scale);

    private FormattedText Format(string text, double size, Brush brush)
    {
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        return new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, CaptionFace, size, brush, dpi);
    }
}
