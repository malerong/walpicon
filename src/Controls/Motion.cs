using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Walpicon.Controls;

internal static class Motion
{
    internal static Duration Duration(int ms) =>
        new(TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? ms : 0));

    internal static DoubleAnimation Fade(double to, int ms = 200) =>
        new(to, Duration(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };

    internal static void Tint(SolidColorBrush brush, string color) =>
        brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(
            (Color)ColorConverter.ConvertFromString(color), Duration(240))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });

    internal static void Press(ScaleTransform scale)
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        var animation = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(0.97, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(100)),
            new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(360)),
            new BackEase { Amplitude = 1.25, EasingMode = EasingMode.EaseOut }));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }
}
