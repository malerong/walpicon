using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Walpicon.Controls;

public sealed class ProfileMap : Canvas
{
    public static readonly DependencyProperty HighlightProperty = DependencyProperty.Register(
        nameof(Highlight), typeof(bool), typeof(ProfileMap), new PropertyMetadata(false,
            (d, e) => ((ProfileMap)d).BeginAnimation(LightProperty, Motion.Fade((bool)e.NewValue ? 1 : 0))));
    public bool Highlight { get => (bool)GetValue(HighlightProperty); set => SetValue(HighlightProperty, value); }

    private static readonly DependencyProperty LightProperty = DependencyProperty.Register(
        "Light", typeof(double), typeof(ProfileMap),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly RadialGradientBrush _halo = new(Color.FromArgb(180, 92, 176, 255), Colors.Transparent);
    private readonly SolidColorBrush _dot = new(Color.FromRgb(161, 206, 255));
    private readonly Pen _layout = new(new SolidColorBrush(Color.FromArgb(105, 118, 144, 208)), .65);
    private Point[] _points = [];
    private Rect[] _screens = [];

    public ProfileMap()
    {
        DataContextChanged += (_, _) => Project();
        SizeChanged += (_, _) => Project();
    }

    // Cache the projected geometry. Hover only changes light intensity.
    private void Project()
    {
        if (DataContext is not ProfileRow row || ActualWidth < 6 || ActualHeight < 6) return;
        var data = row.Profile.Data;
        var d = data.Displays;
        int left = d.Min(s => s.X), top = d.Min(s => s.Y);
        double width = d.Max(s => (double)s.X + s.Width) - left;
        double height = d.Max(s => (double)s.Y + s.Height) - top;
        double scale = Math.Min((ActualWidth - 5) / width, (ActualHeight - 5) / height);
        double dx = (ActualWidth - width * scale) / 2, dy = (ActualHeight - height * scale) / 2;
        _screens = d.Select(s => new Rect(dx + ((double)s.X - left) * scale, dy + ((double)s.Y - top) * scale,
            s.Width * scale, s.Height * scale)).ToArray();
        // Explorer's virtual desktop starts at (0,0). Older signed layouts are primary-relative.
        double x0 = data.Icons.Any(i => i.X < -16) ? left : 0;
        double y0 = data.Icons.Any(i => i.Y < -16) ? top : 0;
        _points = data.Icons.Select(i => new Point(
            dx + Math.Clamp(i.X - x0, 0, width) * scale,
            dy + Math.Clamp(i.Y - y0, 0, height) * scale)).ToArray();
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double light = (double)GetValue(LightProperty);
        if (_screens.Length > 1)
            foreach (var r in _screens) dc.DrawRoundedRectangle(null, _layout, r, 1, 1);
        dc.PushOpacity(.42 + .58 * light);
        double glow = 1.95 + 1.15 * light;
        foreach (var p in _points) dc.DrawEllipse(_halo, null, p, glow, glow);
        dc.Pop();
        double radius = .80 + .16 * light;
        foreach (var p in _points) dc.DrawEllipse(_dot, null, p, radius, radius);
        if (light <= 0) return;
        dc.PushOpacity(light);
        foreach (var p in _points) dc.DrawEllipse(Brushes.White, null, p, radius, radius);
        dc.Pop();
    }
}
