using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Media;
using Avalonia.Media.Transformation;

namespace TokenWidget.App.Shell;

/// <summary>All widget motion: opacity + transform transitions inside fixed windows (windows never move).</summary>
static class Motion
{
    /// <summary>Decelerate into place.</summary>
    public static readonly Easing Enter = new SplineEasing(0.2, 0.8, 0.2, 1);
    /// <summary>Even ease-in-out, so the whole exit is visible instead of snapping away in the first frames.</summary>
    public static readonly Easing Exit = new SplineEasing(0.4, 0, 0.2, 1);

    public static Transitions Make(int ms, int delayMs = 0, Easing? e = null) =>
    [
        new DoubleTransition { Property = Visual.OpacityProperty, Duration = TimeSpan.FromMilliseconds(ms), Delay = TimeSpan.FromMilliseconds(delayMs), Easing = e ?? Enter },
        new TransformOperationsTransition { Property = Visual.RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(ms), Delay = TimeSpan.FromMilliseconds(delayMs), Easing = e ?? Enter },
    ];

    public static ITransform T(string css) => TransformOperations.Parse(css);
}
