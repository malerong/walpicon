using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Walpicon.Controls;

public sealed class HeroIcons : Canvas
{
    public static readonly DependencyProperty HiddenIconsProperty = DependencyProperty.Register(
        nameof(HiddenIcons), typeof(bool), typeof(HeroIcons), new PropertyMetadata(false,
            (d, e) => ((HeroIcons)d).Transition((bool)e.NewValue)));
    public bool HiddenIcons { get => (bool)GetValue(HiddenIconsProperty); set => SetValue(HiddenIconsProperty, value); }

    private readonly TranslateTransform _slide = new();
    public HeroIcons() => RenderTransform = _slide;

    private void Transition(bool hidden)
    {
        var ms = IsLoaded ? 250 : 0;
        BeginAnimation(OpacityProperty, Motion.Fade(hidden ? 0 : 1, ms));
        _slide.BeginAnimation(TranslateTransform.YProperty, Motion.Fade(hidden ? 7 : 0, ms));
    }
}
