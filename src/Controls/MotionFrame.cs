using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Walpicon.Controls;

// Each template owns its brushes and transform. Nothing animates while idle.
public sealed class MotionFrame : Border
{
    private readonly ScaleTransform _scale = new();
    private readonly RadialGradientBrush _fill = Light(45, 205, 100);
    private readonly RadialGradientBrush _edge = Light(180, 155, 80);
    private readonly Pen _line;
    private static readonly DependencyProperty HoverProperty = DependencyProperty.Register(
        "Hover", typeof(double), typeof(MotionFrame),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    private static RadialGradientBrush Light(byte alpha, double rx, double ry) =>
        new(Color.FromArgb(alpha, 180, 211, 255), Color.FromArgb(0, 157, 181, 255))
        { MappingMode = BrushMappingMode.Absolute, RadiusX = rx, RadiusY = ry };

    public MotionFrame()
    {
        _line = new Pen(_edge, 1);
        RenderTransformOrigin = new Point(.5, .5);
        RenderTransform = _scale;
        Loaded += (_, _) =>
        {
            if (TemplatedParent is Control owner) owner.PreviewKeyDown += KeyPressed;
        };
        Unloaded += (_, _) =>
        {
            if (TemplatedParent is Control owner) owner.PreviewKeyDown -= KeyPressed;
        };
    }

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        if (!e.IsRepeat && e.Key is Key.Enter or Key.Space && ((Control)sender).IsKeyboardFocused)
            Motion.Press(_scale);
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e);
        // A nested delete button handles its own press without shrinking the entire row.
        if (TemplatedParent is ListBoxItem)
            for (var v = e.OriginalSource as Visual; v != null && v != this; v = VisualTreeHelper.GetParent(v) as Visual)
                if (v is ButtonBase) return;
        Motion.Press(_scale);
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        Aim(e.GetPosition(this));
        BeginAnimation(HoverProperty, Motion.Fade(1));
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Aim(e.GetPosition(this));
    }

    private void Aim(Point p) => _fill.Center = _fill.GradientOrigin = _edge.Center = _edge.GradientOrigin = p;

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        BeginAnimation(HoverProperty, Motion.Fade(0));
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double hover = (double)GetValue(HoverProperty);
        if (hover <= 0 || ActualWidth < 2 || ActualHeight < 2) return;
        double radius = Math.Max(0, CornerRadius.TopLeft - .5);
        dc.PushOpacity(hover);
        dc.DrawRoundedRectangle(_fill, _line, new Rect(.5, .5, ActualWidth - 1, ActualHeight - 1), radius, radius);
        dc.Pop();
    }
}
